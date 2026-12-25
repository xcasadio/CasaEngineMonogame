using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Inspection;
using CasaEngine.Core.Serialization;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Physics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

[DisplayName("Animated Sprite")]
public class AnimatedSpriteComponent : SceneComponent, ICollideableComponent, IComponentDrawable, IBoundingBoxable, IConditionalEntityUpdateSource
{
    public event EventHandler<Animation2d> AnimationFinished;

    /// <summary>
    /// Raised once per turn of a Loop animation, by the logical clock when it is active
    /// (<see cref="SetLogicalTickRate"/>), by the real-time update otherwise.
    /// </summary>
    public event EventHandler<Animation2d> AnimationLooped;
    public event EventHandler<AnimationEventAsset> AnimationEventTriggered;

    //Ghost bodies of the collision timeline, built once per (animation, collision keyframe) and pooled:
    //a keyframe change only removes the outgoing bodies and re-adds the incoming ones.
    private readonly Dictionary<Animation2dCompositionSampler, List<PhysicsBody>[]> _collisionBodiesBySampler = new();
    private readonly List<int> _fixtureGroupProfileIds = new();
    private readonly List<List<ColliderFixture>> _fixtureGroups = new();
    private Animation2dCompositionSampler _activeCollisionSampler;
    private List<PhysicsBody> _activeCollisionBodies;
    private int _activeCollisionKeyframeIndex = -1;

    private readonly List<Guid> _animationAssetIds = new();

    //Animations handed to AddAnimation instead of being named by an asset id. InitializeWithWorld
    //rebuilds Animations from scratch for the world the component enters, so it has to re-register
    //these too: nothing else remembers them, and dropping them left the component with no animation
    //at all - and so with a null CurrentAnimation - for every caller that builds its sprite in code.
    private readonly List<Animation2d> _animationsAddedByCode = new();
    private readonly List<Guid> _directionalAnimationAssetIds = new();
    private readonly List<DirectionalAnimation2d> _directionalAnimationsAddedByCode = new();
    private readonly List<DirectionalAnimation2d> _directionalAnimations = new();
    private readonly Dictionary<Guid, Sprite> _spriteById = new();
    private readonly Dictionary<Guid, SpriteData> _spriteDataById = new();

    // ADR-0037: sprite data and animation data are shared assets, held through counted handles for as
    // long as this component references them, and given back in ReleaseSpriteHandles /
    // ReleaseAnimationDataHandles (InitializeWithWorld's reset and Detach). Each Sprite in _spriteById
    // holds its own sheet texture handle and is disposed alongside its sprite data handle.
    private readonly Dictionary<Guid, AssetHandle<SpriteData>> _spriteDataHandleById = new();
    private readonly List<AssetHandle<Animation2dData>> _animationDataHandles = new();
    private readonly List<AssetHandle<DirectionalAnimation2dData>> _directionalAnimationDataHandles = new();

    private readonly List<Guid> _spriteIdsToResolve = new();
    private readonly Dictionary<Animation2d, Animation2dCompositionSampler> _compositionSamplerByAnimation = new();

    private readonly Dictionary<DirectionalAnimation2d, DirectionalViews> _viewsByDirectionalAnimation = new();
    private DirectionalViews _currentDirectionalViews;

    private AssetContentManager _assetContentManager;
    private IPhysicsWorld _physicsWorldContext;
    private SpriteRendererComponent _spriteRenderer;
    private DepthSortable2DComponent _depthSortable2DComponent;

    private SpriteTint _tint;

    public Color Color { get; set; }

    /// <summary>True while a tint started by <see cref="StartTint"/> has not ended nor been stopped.</summary>
    [Browsable(false)]
    public bool IsTinting => _tint.IsActive;

    public SpriteEffects SpriteEffect { get; set; }

    /// <summary>
    /// How the sprite is turned when it is drawn (ADR-0467). <see cref="SpriteOrientationMode.World"/> by default: the sprite
    /// follows the whole world transform of its component, as a static sprite does (ADR-0484). The modes that face the camera are
    /// computed for each view, when it is drawn, and change neither the transform of the component nor the collisions of the
    /// animation.
    /// </summary>
    public SpriteOrientationMode OrientationMode
    {
        get => _orientationMode;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown sprite orientation mode.");
            }

            if (_orientationMode != value)
            {
                _orientationMode = value;
                IsBoundingBoxDirty = true;
            }
        }
    }

    private SpriteOrientationMode _orientationMode = SpriteOrientationMode.World;

    /// <summary>
    /// How much nearer to the camera the sprite is for the depth test, in units of the world; 0 by default (ADR-0470). Its picture
    /// on the screen, its transform, its bounds and its sort order do not change. It lets a sprite show whole although its picture
    /// goes below the ground, and it covers any object that stands less than this distance in front of it. The offset is reduced
    /// when it would take the sprite past the near plane of the camera. It has no effect in the
    /// <see cref="SpriteOrientationMode.Planar"/> mode.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, infinite or not a number.</exception>
    [InspectorRange(0.0, float.MaxValue)]
    [InspectorStep(0.1)]
    public float DepthOffset
    {
        get => _depthOffset;
        set => _depthOffset = SpriteOrientation.IsValidDepthOffset(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The depth offset of a sprite is a finite distance, 0 or more.");
    }

    private float _depthOffset;

    /// <summary>
    /// How the whole sprite is blended with what is already drawn, as for a <see cref="StaticSpriteComponent"/>.
    /// <see cref="SpriteBlendMode.Opaque"/> by default. Any other mode replaces the per-texel semi-transparency
    /// (<see cref="SpritePsxSemiTransparency"/>) of the sprites of the animation. The mode alone neither changes the order nor
    /// stops the sprite from writing depth: an effect that blends over the scene also needs <see cref="Translucent"/>.
    /// </summary>
    public SpriteBlendMode BlendMode { get; set; } = SpriteBlendMode.Opaque;

    /// <summary>
    /// A sprite that blends over what lies behind it (ADR-0170): it is drawn after the sprites that are not, the farthest
    /// first, and tests depth without writing it. False by default. No effect on a sprite sorted by a sort key.
    /// </summary>
    public bool Translucent { get; set; }

    /// <summary>
    /// The animation being played. While a directional animation plays, it is the one of its first direction, whatever the
    /// direction shown.
    /// </summary>
    public Animation2d CurrentAnimation { get; private set; }

    /// <summary>The directional animation being played, or null while a plain animation plays.</summary>
    [Browsable(false)]
    public DirectionalAnimation2d CurrentDirectionalAnimation { get; private set; }

    public bool IsPlaybackPaused { get; set; }
    public float CurrentAnimationTimeSeconds => _currentCompositionSampler?.CurrentTime ?? 0f;
    private Animation2dCompositionSampler _currentCompositionSampler;
    private Guid _currentSpriteId;

    /// <summary>
    /// How fast the current playback advances, 1 by default. Set by <see cref="PlayAnimation"/> for that playback only: the next
    /// animation started, or restarted, plays at 1 again.
    /// </summary>
    [Browsable(false)]
    public float PlaybackSpeed { get; private set; } = 1f;

    /// <summary>True when the current playback repeats: what <see cref="PlayAnimation"/> asked for, or else the asset.</summary>
    [Browsable(false)]
    public bool IsCurrentAnimationLooping => _currentCompositionSampler?.IsLooping == true;

    /// <summary>True once the current playback, which does not repeat, has reached its end.</summary>
    [Browsable(false)]
    public bool IsCurrentAnimationFinished => _currentCompositionSampler?.IsFinished == true;

    /// <summary>
    /// Counts the playbacks started or restarted on this component. Whoever waits for the end of a playback compares it to know
    /// that another caller took the component.
    /// </summary>
    [Browsable(false)]
    public int AnimationPlayGeneration { get; private set; }

    //Logical clock of the animation ends (see SetLogicalTickRate): value fields only, nothing is allocated by an advance.
    private int _logicalTickRate;
    private int _logicalTick;
    private int _logicalDurationTicks;
    private bool _logicalIsLoop;
    private bool _logicalEndReached;
    private int _completedLoopCount;
    private int _logicalResetVersion;

    public Animation2dCompositionRuntimeState CurrentCompositionState => _currentCompositionSampler?.RuntimeState;
    public List<Animation2d> Animations { get; } = new();

    /// <summary>The directional animations this component can play, by the name of their set.</summary>
    [Browsable(false)]
    public IReadOnlyList<DirectionalAnimation2d> DirectionalAnimations => _directionalAnimations;

    [Browsable(false)]
    public PhysicsType PhysicsType => PhysicsType.Kinetic;

    [Browsable(false)]
    public HashSet<Collision> Collisions { get; } = new();

    /// <summary>
    /// Opt-in of the animation driven physics volumes: when false this component activates no collision
    /// fixture set of the timeline of its animations.
    /// </summary>
    public bool CreatePhysicsForEachFrame { get; set; } = true;

    public AnimatedSpriteComponent()
    {
        Color = Color.White;
        SpriteEffect = SpriteEffects.None;
    }

    /// <summary>Additive constructor for callers assigning a deterministic id (see <see cref="ObjectBase(Guid)"/>).</summary>
    public AnimatedSpriteComponent(Guid id) : base(id)
    {
        Color = Color.White;
        SpriteEffect = SpriteEffects.None;
    }

    public AnimatedSpriteComponent(AnimatedSpriteComponent other) : base(other)
    {
        Color = other.Color;
        SpriteEffect = other.SpriteEffect;
        _orientationMode = other._orientationMode;
        _depthOffset = other._depthOffset;
        BlendMode = other.BlendMode;
        Translucent = other.Translucent;
        CurrentAnimation = other.CurrentAnimation;
        CurrentDirectionalAnimation = other.CurrentDirectionalAnimation;
        Animations.AddRange(other.Animations);
        _animationAssetIds.AddRange(other._animationAssetIds);
        _animationsAddedByCode.AddRange(other._animationsAddedByCode);
        _directionalAnimations.AddRange(other._directionalAnimations);
        _directionalAnimationAssetIds.AddRange(other._directionalAnimationAssetIds);
        _directionalAnimationsAddedByCode.AddRange(other._directionalAnimationsAddedByCode);
    }

    public void SetCurrentAnimation(Animation2d anim, bool forceReset)
    {
        //The first direction of a directional animation may be this very animation: playing it alone is still a change.
        var isCurrent = CurrentDirectionalAnimation == null
            && CurrentAnimation != null
            && CurrentAnimation.Animation2dData.Name == anim.Animation2dData.Name;
        SetCurrentAnimation(anim, null, isCurrent, forceReset);
    }

    /// <summary>
    /// Plays one of <see cref="DirectionalAnimations"/>. When it is already the current one, it goes on, unless
    /// <paramref name="forceReset"/> sends it back to its start.
    /// </summary>
    public void SetCurrentAnimation(DirectionalAnimation2d directionalAnimation, bool forceReset)
    {
        ArgumentNullException.ThrowIfNull(directionalAnimation);
        SetCurrentAnimation(directionalAnimation.LeadAnimation, directionalAnimation,
            ReferenceEquals(CurrentDirectionalAnimation, directionalAnimation), forceReset);
    }

    /// <summary>
    /// Changes <see cref="Color"/> linearly from its current value to the target over the duration in seconds of the time
    /// received by <see cref="Update"/>, whether an animation plays, is paused or is missing. The target is set exactly at the end;
    /// a duration of 0 sets it at once. Replaces a tint in progress.
    /// </summary>
    public void StartTint(Color target, float duration)
    {
        Color = _tint.Start(Color, target, duration);
    }

    /// <summary>Stops the tint in progress, if any, on the current colour.</summary>
    public void StopTint()
    {
        _tint.Stop();
    }

    private void SetCurrentAnimation(Animation2d anim, DirectionalAnimation2d directionalAnimation, bool isCurrent, bool forceReset)
    {
        if (isCurrent)
        {
            if (forceReset)
            {
                CurrentAnimation.Reset();
                ResetPlaybackOptions();
                _currentCompositionSampler?.Reset();
                ResetLogicalClock();
                UpdateCurrentSprite();
                UpdateCollisionTimeline();
            }

            return;
        }

        CurrentAnimation = anim;
        CurrentDirectionalAnimation = directionalAnimation;
        _currentDirectionalViews = directionalAnimation != null ? _viewsByDirectionalAnimation.GetValueOrDefault(directionalAnimation) : null;
        IsBoundingBoxDirty = true;
        CurrentAnimation.Reset();
        _compositionSamplerByAnimation.TryGetValue(CurrentAnimation, out _currentCompositionSampler);
        ResetPlaybackOptions();
        _currentCompositionSampler?.Reset();
        ResetLogicalClock();

        _currentSpriteId = Guid.Empty;
        UpdateCurrentSprite();
        UpdateCollisionTimeline();
    }

    public void SetCurrentAnimation(int index, bool forceReset)
    {
        SetCurrentAnimation(Animations[index], forceReset);
    }

    /// <summary>
    /// Plays the animation, or else the directional animation, of this name. Returns false when the component has neither.
    /// </summary>
    public bool SetCurrentAnimation(string name, bool forceReset)
    {
        if (!TryFindAnimation(name, out var animation, out var directionalAnimation))
        {
            return false;
        }

        if (directionalAnimation != null)
        {
            SetCurrentAnimation(directionalAnimation, forceReset);
        }
        else
        {
            SetCurrentAnimation(animation, forceReset);
        }

        return true;
    }

    /// <summary>
    /// Starts the animation, or else the directional animation, of this name, from <paramref name="startSeconds"/> even when it
    /// is already the current one, and resumes a paused playback. The options hold for this playback only. Returns false, and
    /// changes nothing, when the component has no animation of this name.
    /// </summary>
    /// <param name="loop">True repeats it, false plays it once and holds its last image, null follows the asset.</param>
    /// <param name="speed">How fast it advances, greater than 0.</param>
    /// <param name="startSeconds">
    /// Where it starts, in seconds of the animation: modulo its duration when it repeats, at most its end otherwise. The events
    /// before the start are not raised.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// An option is given while the logical clock is on (<see cref="SetLogicalTickRate"/>): that clock follows the asset alone.
    /// </exception>
    public bool PlayAnimation(string name, bool? loop = null, float speed = 1f, float startSeconds = 0f)
    {
        if (!(speed > 0f) || float.IsInfinity(speed))
        {
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "The speed must be a finite number greater than 0.");
        }

        if (!(startSeconds >= 0f) || float.IsInfinity(startSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds), startSeconds, "The start must be a finite number of at least 0.");
        }

        if (_logicalTickRate != 0 && (loop != null || speed != 1f || startSeconds != 0f))
        {
            throw new InvalidOperationException("An animation cannot be played with a loop, a speed or a start while the logical tick clock is on.");
        }

        if (!SetCurrentAnimation(name, true))
        {
            return false;
        }

        IsPlaybackPaused = false;
        PlaybackSpeed = speed;
        if (_currentCompositionSampler == null)
        {
            return true;
        }

        _currentCompositionSampler.LoopOverride = loop;
        if (startSeconds > 0f)
        {
            var duration = _currentCompositionSampler.DurationSeconds;
            var wraps = _currentCompositionSampler.IsLooping && duration > 0f;
            SeekCurrentAnimation(wraps ? startSeconds % duration : startSeconds);
        }

        return true;
    }

    /// <summary>
    /// Whether the animation, or else the directional animation, of this name repeats by its asset, and how long one turn lasts.
    /// Returns false when the component has neither.
    /// </summary>
    internal bool TryGetAssetPlayback(string name, out bool loops, out float durationSeconds)
    {
        loops = false;
        durationSeconds = 0f;
        if (!TryFindAnimation(name, out var animation, out var directionalAnimation))
        {
            return false;
        }

        var data = (directionalAnimation?.LeadAnimation ?? animation).Animation2dData;
        loops = data.AnimationType == AnimationType.Loop;
        durationSeconds = data.GetDurationSeconds();
        return true;
    }

    private bool TryFindAnimation(string name, out Animation2d animation, out DirectionalAnimation2d directionalAnimation)
    {
        animation = null;
        directionalAnimation = null;
        foreach (var candidate in Animations)
        {
            if (candidate.Animation2dData.Name == name)
            {
                animation = candidate;
                return true;
            }
        }

        foreach (var candidate in _directionalAnimations)
        {
            if (candidate.DirectionalAnimation2dData.Name == name)
            {
                directionalAnimation = candidate;
                return true;
            }
        }

        return false;
    }

    //The options of a playback end with it, so those of a cutscene never reach the animations the game plays afterwards.
    private void ResetPlaybackOptions()
    {
        AnimationPlayGeneration++;
        PlaybackSpeed = 1f;
        if (_currentCompositionSampler != null)
        {
            _currentCompositionSampler.LoopOverride = null;
        }
    }

    protected override void InitializePrivate()
    {
        base.InitializePrivate();
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);

        _spriteRenderer = Owner.World.Game.GetGameComponent<SpriteRendererComponent>();
        _depthSortable2DComponent = Owner.GetComponent<DepthSortable2DComponent>();
        _assetContentManager = Owner.World.Game.AssetContentManager;

        //The pooled bodies belong to the world this component leaves, so they go before the new context.
        DestroyCollisionBodies();
        _physicsWorldContext = Owner.World.PhysicsWorld;

        Animations.Clear();
        _directionalAnimations.Clear();
        _compositionSamplerByAnimation.Clear();
        _currentCompositionSampler = null;
        _viewsByDirectionalAnimation.Clear();
        _currentDirectionalViews = null;
        //CurrentAnimation is one of the animations just dropped: keeping it would make the
        //SetCurrentAnimation below take its same-name shortcut and leave the sampler unbound.
        CurrentAnimation = null;
        CurrentDirectionalAnimation = null;
        _currentSpriteId = Guid.Empty;
        ReleaseSpriteHandles();
        ReleaseAnimationDataHandles();

        foreach (var assetId in _animationAssetIds)
        {
            var animationDataHandle = Owner.World.Game.AssetContentManager.Acquire<Animation2dData>(assetId);
            _animationDataHandles.Add(animationDataHandle);
            RegisterAnimation(new Animation2d(animationDataHandle.Asset));
        }

        foreach (var animation2d in _animationsAddedByCode)
        {
            RegisterAnimation(animation2d);
        }

        foreach (var assetId in _directionalAnimationAssetIds)
        {
            RegisterDirectionalAnimation(AcquireDirectionalAnimation(assetId));
        }

        foreach (var directionalAnimation in _directionalAnimationsAddedByCode)
        {
            RegisterDirectionalAnimation(directionalAnimation);
        }

        if (Animations.Count > 0)
        {
            SetCurrentAnimation(0, true);
        }
        else if (_directionalAnimations.Count > 0)
        {
            SetCurrentAnimation(_directionalAnimations[0], true);
        }
        else
        {
            ResetLogicalClock();
        }
    }

    public override AnimatedSpriteComponent Clone()
    {
        return new AnimatedSpriteComponent(this);
    }

    public bool ShouldUpdateWhenConditional(Entity owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return (CurrentAnimation != null || _tint.IsActive) && owner.World?.ExecutionPolicy?.UpdateAnimatedSprites == true;
    }

    public override void Update(float elapsedTime)
    {
        if (!Owner.World.ExecutionPolicy.UpdateAnimatedSprites)
        {
            return;
        }

        if (_tint.IsActive)
        {
            Color = _tint.Advance(elapsedTime);
        }

        if (CurrentAnimation != null && !IsPlaybackPaused)
        {
            var wasFinished = _currentCompositionSampler?.IsFinished == true;
            var animation = CurrentAnimation;
            var isFinished = _currentCompositionSampler?.Update(elapsedTime * PlaybackSpeed) == true;
            var loopTurns = _currentCompositionSampler?.LastUpdateLoopTurns ?? 0;
            IsBoundingBoxDirty = true;
            UpdateCurrentSprite();
            UpdateCollisionTimeline();

            //With the logical clock active it alone raises the ends of the animation.
            if (_logicalTickRate == 0)
            {
                if (!wasFinished && isFinished)
                {
                    if (RaisesGameplayNotifications)
                    {
                        AnimationFinished?.Invoke(this, CurrentAnimation);
                    }
                }

                for (var turn = 0; turn < loopTurns && ReferenceEquals(CurrentAnimation, animation); turn++)
                {
                    if (RaisesGameplayNotifications)
                    {
                        AnimationLooped?.Invoke(this, animation);
                    }
                }
            }
        }

        base.Update(elapsedTime);
    }

    public bool SeekCurrentAnimation(float timeSeconds)
    {
        if (_currentCompositionSampler == null)
        {
            return false;
        }

        _currentCompositionSampler.Seek(timeSeconds);
        SeekLogicalClock(timeSeconds);
        IsBoundingBoxDirty = true;
        UpdateCurrentSprite();
        UpdateCollisionTimeline();
        return true;
    }

    /// <summary>Ticks per second of the logical clock of the animation ends; 0 when the clock is off (default).</summary>
    public int LogicalTickRate => _logicalTickRate;

    /// <summary>Current tick of the logical clock: ticks since the last reset, modulo the duration for a Loop.</summary>
    public int LogicalTick => _logicalTick;

    /// <summary>
    /// Duration of the current animation in logical ticks: 0 when the duration is not positive, when the clock
    /// is off or when there is no animation, else the duration times the rate rounded to the nearest tick (at least 1).
    /// </summary>
    public int LogicalDurationTicks => _logicalDurationTicks;

    /// <summary>True once the logical clock has raised, or been seeked to, the end of a Once animation.</summary>
    public bool IsLogicalEndReached => _logicalEndReached;

    /// <summary>Loop turns completed by the logical clock since its last reset.</summary>
    public int CompletedLoopCount => _completedLoopCount;

    /// <summary>
    /// Turns the logical clock of the animation ends on (rate &gt; 0) or off (0, the default). When it is on,
    /// only <see cref="AdvanceLogicalTicks"/> raises <see cref="AnimationFinished"/> and <see cref="AnimationLooped"/>,
    /// at the exact tick; the real-time update keeps driving the images, the collisions and the authored events.
    /// The same rate does nothing; another rate resets the clock.
    /// </summary>
    public void SetLogicalTickRate(int ticksPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticksPerSecond);

        if (ticksPerSecond == _logicalTickRate)
        {
            return;
        }

        _logicalTickRate = ticksPerSecond;
        ResetLogicalClock();
    }

    /// <summary>
    /// Advances the logical clock by <paramref name="ticks"/> ticks and raises <see cref="AnimationFinished"/> /
    /// <see cref="AnimationLooped"/> synchronously. Returns the number of ticks applied: fewer than requested when
    /// a handler changed the animation (the remaining ticks are dropped). Does nothing without a current animation.
    /// </summary>
    /// <exception cref="InvalidOperationException">The clock is off (rate 0).</exception>
    public int AdvanceLogicalTicks(int ticks)
    {
        if (_logicalTickRate == 0)
        {
            throw new InvalidOperationException("The logical tick clock is off: call SetLogicalTickRate with a positive rate first.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(ticks);

        if (ticks == 0 || CurrentAnimation == null || _currentCompositionSampler == null)
        {
            return 0;
        }

        var resetVersion = _logicalResetVersion;

        for (var applied = 0; applied < ticks; applied++)
        {
            if (_logicalIsLoop)
            {
                if (_logicalDurationTicks == 0)
                {
                    return ticks;
                }

                _logicalTick++;
                if (_logicalTick < _logicalDurationTicks)
                {
                    continue;
                }

                _logicalTick = 0;
                _completedLoopCount++;
                if (RaisesGameplayNotifications)
                {
                    AnimationLooped?.Invoke(this, CurrentAnimation);
                }
            }
            else
            {
                if (_logicalEndReached)
                {
                    return ticks;
                }

                if (_logicalDurationTicks > 0)
                {
                    _logicalTick++;
                    if (_logicalTick < _logicalDurationTicks)
                    {
                        continue;
                    }
                }

                _logicalEndReached = true;
                if (RaisesGameplayNotifications)
                {
                    AnimationFinished?.Invoke(this, CurrentAnimation);
                }
            }

            if (resetVersion != _logicalResetVersion)
            {
                return applied + 1;
            }
        }

        return ticks;
    }

    private void ResetLogicalClock()
    {
        _logicalTick = 0;
        _logicalEndReached = false;
        _completedLoopCount = 0;
        _logicalResetVersion++;
        _logicalDurationTicks = 0;
        _logicalIsLoop = false;

        if (_logicalTickRate == 0 || CurrentAnimation == null || _currentCompositionSampler == null)
        {
            return;
        }

        _logicalIsLoop = _currentCompositionSampler.AnimationType == AnimationType.Loop;
        var durationSeconds = _currentCompositionSampler.DurationSeconds;
        _logicalDurationTicks = durationSeconds <= 0f
            ? 0
            : Math.Max(1, (int)Math.Round((double)durationSeconds * _logicalTickRate, MidpointRounding.AwayFromZero));
    }

    /// <summary>Re-aligns the logical tick on a seek, without any event.</summary>
    private void SeekLogicalClock(float timeSeconds)
    {
        if (_logicalTickRate == 0)
        {
            return;
        }

        var ticks = Math.Round(Math.Max(0.0, timeSeconds) * _logicalTickRate, MidpointRounding.AwayFromZero);
        var tick = ticks >= int.MaxValue ? int.MaxValue : (int)ticks;

        if (_logicalIsLoop)
        {
            _logicalTick = _logicalDurationTicks > 0 ? tick % _logicalDurationTicks : 0;
        }
        else
        {
            _logicalTick = Math.Min(tick, _logicalDurationTicks);
            _logicalEndReached = _logicalDurationTicks > 0 && tick >= _logicalDurationTicks;
        }
    }

    // Draw does not draw the children, so the shadow walk does not visit them either.
    internal override void SubmitShadowCasters()
    {
    }

    public override void Draw(float elapsedTime)
    {
        if (CurrentAnimation != null)
        {
            if (_currentCompositionSampler != null)
            {
                if (_orientationMode == SpriteOrientationMode.Planar)
                {
                    DrawComposedAnimation();
                }
                else
                {
                    SubmitOriented(_spriteRenderer.GraphicsDevice.ScissorRectangle);
                }
            }
        }
    }

    /// <summary>
    /// The parts to draw in the current view: those of the current animation or, for a directional animation, those of the
    /// direction nearest to the camera of the view, at the same time. Without a view, the first direction.
    /// </summary>
    /// <param name="mirrored">True when the whole composition is mirrored around the origin of the sprite.</param>
    internal Animation2dCompositionRuntimeState SampleDisplayedState(out bool mirrored)
    {
        mirrored = false;
        if (_currentDirectionalViews == null)
        {
            return _currentCompositionSampler.RuntimeState;
        }

        var directions = CurrentDirectionalAnimation.DirectionalAnimation2dData.Directions;
        if (Owner?.World?.CurrentRenderFrame is not { } frame)
        {
            mirrored = directions[0].FlipX;
            return _currentCompositionSampler.RuntimeState;
        }

        var angle = DirectionalSpriteView.ComputeAngleDegrees(WorldMatrixNoScale, WorldMatrixWithScale.Translation, new ViewBasis(frame.View),
            frame.Projection, Owner.World.VerticalAxis);
        var index = DirectionalAnimation2dAngles.FindNearest(directions, angle);
        mirrored = directions[index].FlipX;
        if (index == 0)
        {
            return _currentCompositionSampler.RuntimeState;
        }

        var sampler = _currentDirectionalViews.Samplers[index];
        var time = ClampToLastImage(sampler, _currentCompositionSampler.CurrentTime);
        if (sampler.CurrentTime != time)
        {
            sampler.Seek(time);
        }

        return sampler.RuntimeState;
    }

    //A direction shorter than the first one stays on its last image instead of starting again. A loop never shows the keys set
    //exactly at its duration, so its last image is the one just before.
    private static float ClampToLastImage(Animation2dCompositionSampler sampler, float time)
    {
        var duration = sampler.DurationSeconds;
        if (duration <= 0f)
        {
            return 0f;
        }

        return MathF.Min(time, sampler.AnimationType == AnimationType.Loop ? MathF.BitDecrement(duration) : duration);
    }

    public void AddAnimation(Animation2d animation2d)
    {
        RegisterAnimation(animation2d);
        _animationsAddedByCode.Add(animation2d);
    }

    /// <summary>Adds a directional animation built in code, as <see cref="AddAnimation"/> does for a plain one.</summary>
    /// <exception cref="InvalidOperationException">Its name is already the one of another animation of this component.</exception>
    public void AddDirectionalAnimation(DirectionalAnimation2d directionalAnimation)
    {
        ArgumentNullException.ThrowIfNull(directionalAnimation);
        RegisterDirectionalAnimation(directionalAnimation);
        _directionalAnimationsAddedByCode.Add(directionalAnimation);
    }

    private DirectionalAnimation2d AcquireDirectionalAnimation(Guid assetId)
    {
        var dataHandle = _assetContentManager.Acquire<DirectionalAnimation2dData>(assetId);
        _directionalAnimationDataHandles.Add(dataHandle);

        var animations = new List<Animation2dData>(dataHandle.Asset.Directions.Count);
        foreach (var direction in dataHandle.Asset.Directions)
        {
            var animationDataHandle = _assetContentManager.Acquire<Animation2dData>(direction.AnimationId);
            _animationDataHandles.Add(animationDataHandle);
            animations.Add(animationDataHandle.Asset);
        }

        return new DirectionalAnimation2d(dataHandle.Asset, animations);
    }

    private void RegisterDirectionalAnimation(DirectionalAnimation2d directionalAnimation)
    {
        var name = directionalAnimation.DirectionalAnimation2dData.Name;
        foreach (var animation in Animations)
        {
            ThrowIfSameName(animation.Animation2dData.Name, name);
        }

        foreach (var other in _directionalAnimations)
        {
            ThrowIfSameName(other.DirectionalAnimation2dData.Name, name);
        }

        _directionalAnimations.Add(directionalAnimation);
        RegisterCompositionSampler(directionalAnimation.LeadAnimation);

        _viewsByDirectionalAnimation[directionalAnimation] = new DirectionalViews(directionalAnimation);
        directionalAnimation.ReportTimingDifferences();
        if (_assetContentManager != null)
        {
            foreach (var animation in directionalAnimation.Animations)
            {
                CacheAnimationSprites(animation);
            }
        }
    }

    //Animations are played by name, so a directional animation shares its name with nothing. Two plain animations may share
    //theirs: the first one plays, as it always did.
    private void ThrowIfSameName(string name, string otherName)
    {
        if (name == otherName)
        {
            throw new InvalidOperationException(
                $"AnimatedSpriteComponent '{Name}': two animations are named '{name}', and at least one of them is directional.");
        }
    }

    /// <summary>
    /// Puts one animation in <see cref="Animations"/> with the composition sampler and the sprites it
    /// needs. Shared by <see cref="AddAnimation"/> and by the rebuild of
    /// <see cref="InitializeWithWorld"/> so that an animation is registered the same way whether it
    /// came from an asset id or from code.
    /// </summary>
    private void RegisterAnimation(Animation2d animation2d)
    {
        foreach (var directionalAnimation in _directionalAnimations)
        {
            ThrowIfSameName(directionalAnimation.DirectionalAnimation2dData.Name, animation2d.Animation2dData.Name);
        }

        animation2d.Initialize();
        Animations.Add(animation2d);
        RegisterCompositionSampler(animation2d);
        if (_assetContentManager != null)
        {
            CacheAnimationSprites(animation2d.Animation2dData);
        }
    }

    public bool ReloadSpriteAsset(Guid spriteAssetId, SpriteData spriteData)
    {
        ArgumentNullException.ThrowIfNull(spriteData);

        if (spriteAssetId == Guid.Empty
            || _assetContentManager == null
            || (!_spriteById.ContainsKey(spriteAssetId) && !_spriteDataById.ContainsKey(spriteAssetId)))
        {
            return false;
        }

        bool wasCurrentSprite = _currentSpriteId == spriteAssetId;

        // spriteData is supplied directly by the reload service, not resolved through Acquire here: give
        // back whatever sprite data hold this component took itself, so it does not keep pinning a stale
        // instance the manager may have already replaced.
        if (_spriteDataHandleById.Remove(spriteAssetId, out var staleDataHandle))
        {
            staleDataHandle.Dispose();
        }
        _spriteDataById[spriteAssetId] = spriteData;

        if (_spriteById.Remove(spriteAssetId, out var staleSprite))
        {
            staleSprite.Dispose();
        }
        _spriteById[spriteAssetId] = Sprite.Create(spriteData, _assetContentManager);

        ResetDirectionalBounds();
        if (wasCurrentSprite)
        {
            UpdateCurrentSprite();
        }

        return true;
    }

    /// <summary>Forgets the bounds of the directional animations: the size of a sprite changed.</summary>
    internal void ResetDirectionalBounds()
    {
        foreach (var views in _viewsByDirectionalAnimation.Values)
        {
            views.Radius = null;
        }

        IsBoundingBoxDirty = true;
    }

    private void RegisterCompositionSampler(Animation2d animation2d)
    {
        if (!_compositionSamplerByAnimation.ContainsKey(animation2d))
        {
            var sampler = new Animation2dCompositionSampler(Animation2dCompositionAdapter.Create(animation2d.Animation2dData));
            sampler.AnimationEventTriggered += OnAnimationEventTriggered;
            _compositionSamplerByAnimation.Add(animation2d, sampler);
        }
    }

    private void DrawComposedAnimation()
    {
        var runtimeState = SampleDisplayedState(out var mirrored);
        var position = new Vector2(Position.X, Position.Y);
        var scale = new Vector2(Scale.X, Scale.Y);

        // All parts of a composed animation share the entity's own sort coordinate (built once
        // here, from the component's world position, not from any per-part position); DrawOrder
        // (via BuildPartSortKey's LocalSortOffset) is what arbitrates draw order within the entity.
        var baseSortKey = BuildComposedAnimationBaseSortKey();
        var firstEntry = _spriteRenderer.QueuedCount;

        for (var drawIndex = 0; drawIndex < runtimeState.DrawPartIndices.Count; drawIndex++)
        {
            var part = runtimeState.Parts[runtimeState.DrawPartIndices[drawIndex]];
            if (!part.Visible)
            {
                continue;
            }

            if (!_spriteById.TryGetValue(part.SpriteId, out var sprite))
            {
                Logs.WriteError($"AnimatedSpriteComponent : the sprite of the composed part '{part.PartId}' doesn't exist '{part.SpriteId}'");
                continue;
            }

            if (part.HasCorners)
            {
                DrawCornerQuad(sprite, part, mirrored, position, scale, baseSortKey);
                continue;
            }

            GetPartPlacement(sprite, part, mirrored, out var localPosition, out var rotation, out var spriteEffects);
            var partPosition = new Vector2(
                position.X + localPosition.X * scale.X,
                position.Y + localPosition.Y * scale.Y);

            if (_depthSortable2DComponent != null)
            {
                var sortKey = BuildPartSortKey(baseSortKey, part);
                // ADR-0051: a sprite that carries a PSX semi-transparency mode is queued as two disjoint passes.
                // The zOrder path below stays opaque.
                _spriteRenderer.DrawSprite(sprite, partPosition, rotation, scale, Color, Position.Z, sortKey,
                    spriteEffects, GetPsxSemiTransparency(sprite));
                continue;
            }

            var zOrder = Position.Z - part.DrawOrder * 0.0001f - part.SourceIndex * 0.000001f;
            _spriteRenderer.DrawSprite(sprite, partPosition, rotation, scale, Color, zOrder, spriteEffects);
        }

        ApplyBlending(firstEntry);
    }

    /// <summary>
    /// Queues the parts in the plane of the sprite, for every mode but <see cref="SpriteOrientationMode.Planar"/> (ADR-0467).
    /// The parts keep in the plane the place, the rotation, the flips and the corners they have in the planar mode. They share
    /// one sort value, and each one is a very small step nearer to the viewer than the one before it, so that the draw order
    /// holds at every angle.
    /// </summary>
    internal void SubmitOriented(Rectangle scissorRectangle)
    {
        var runtimeState = SampleDisplayedState(out var mirrored);
        var frame = Owner?.World?.CurrentRenderFrame;
        var plane = SpriteOrientation.ComputePlane(_orientationMode, this, in frame);
        var sortZ = plane.Translation.Z;
        var baseSortKey = BuildComposedAnimationBaseSortKey();
        var depthStep = default(SpriteDepthStep);
        var depthOffset = default(SpriteDepthOffset);
        var firstEntry = _spriteRenderer.QueuedCount;
        var twoSided = SpriteOrientation.FacesCamera(_orientationMode);
        var drawsCorners = true;
        if (frame is { } view)
        {
            var basis = new ViewBasis(view.View);
            depthStep = new SpriteDepthStep(in basis, view.Projection, plane.Translation);
            drawsCorners = twoSided || SpriteOrientation.IsSeenFromTheFront(in plane, in basis, view.Projection);
            if (_depthOffset > 0f && Animation2dBoundsCalculator.TryCalculateRadius(runtimeState, _spriteDataById, Vector2.One, out var radius))
            {
                depthOffset = SpriteDepthOffset.Create(in plane, _depthOffset, radius, runtimeState.DrawPartIndices.Count, in basis, view.Projection);
            }
        }

        var rank = 0;
        for (var drawIndex = 0; drawIndex < runtimeState.DrawPartIndices.Count; drawIndex++)
        {
            var part = runtimeState.Parts[runtimeState.DrawPartIndices[drawIndex]];
            if (!part.Visible)
            {
                continue;
            }

            if (!_spriteById.TryGetValue(part.SpriteId, out var sprite))
            {
                Logs.WriteError($"AnimatedSpriteComponent : the sprite of the composed part '{part.PartId}' doesn't exist '{part.SpriteId}'");
                continue;
            }

            var partPlane = frame.HasValue ? depthStep.Apply(in plane, rank) : plane;
            rank++;

            if (part.HasCorners)
            {
                //  The renderer draws a quad on both sides, since its corners may mirror it: in the world mode, the plane decides.
                if (drawsCorners)
                {
                    SubmitCornerQuad(sprite, part, mirrored, in partPlane, sortZ, in baseSortKey, scissorRectangle);
                }

                continue;
            }

            GetPartPlacement(sprite, part, mirrored, out var partPosition, out var rotation, out var spriteEffects);
            if (_depthSortable2DComponent != null)
            {
                var sortKey = BuildPartSortKey(baseSortKey, part);
                _spriteRenderer.DrawSprite(sprite, partPosition, rotation, spriteEffects, in partPlane, Color,
                    in sortKey, GetPsxSemiTransparency(sprite), scissorRectangle, drawDebug: true, twoSided);
                continue;
            }

            _spriteRenderer.DrawSprite(sprite, partPosition, rotation, spriteEffects, in partPlane, Color, sortZ,
                part.DrawOrder, scissorRectangle, drawDebug: true, twoSided);
        }

        if (!depthOffset.IsNone)
        {
            _spriteRenderer.BringNearer(firstEntry, in depthOffset);
        }

        ApplyBlending(firstEntry);
    }

    private void ApplyBlending(int firstEntry)
    {
        if (BlendMode != SpriteBlendMode.Opaque || Translucent)
        {
            _spriteRenderer.SetBlending(firstEntry, BlendMode, Translucent);
        }
    }

    //  A blend mode is for the whole sprite: it replaces the mode that some texels of a sprite carry.
    private SpritePsxSemiTransparency GetPsxSemiTransparency(Sprite sprite)
        => BlendMode == SpriteBlendMode.Opaque ? sprite.SpriteData.PsxSemiTransparency : SpritePsxSemiTransparency.None;

    private void SubmitCornerQuad(Sprite sprite, Animation2dPartRuntimeState part, bool mirrored, in Matrix plane, float sortZ,
        in RenderSortKey2D baseSortKey, Rectangle scissorRectangle)
    {
        var window = sprite.SpriteData.PositionInTexture;
        window.Offset(part.CornerSourceOffset);
        var texelOffset = SpriteOrientation.ComputeCornerTexelOffset(part.CornerTopLeft, part.CornerTopRight, part.CornerBottomLeft,
            part.CornerBottomRight);
        var topLeft = Vector3.Transform(new Vector3(MirrorX(part.Position + part.CornerTopLeft, mirrored), 0f), plane);
        var topRight = Vector3.Transform(new Vector3(MirrorX(part.Position + part.CornerTopRight, mirrored), 0f), plane);
        var bottomLeft = Vector3.Transform(new Vector3(MirrorX(part.Position + part.CornerBottomLeft, mirrored), 0f), plane);
        var bottomRight = Vector3.Transform(new Vector3(MirrorX(part.Position + part.CornerBottomRight, mirrored), 0f), plane);

        if (_depthSortable2DComponent != null)
        {
            var sortKey = BuildPartSortKey(baseSortKey, part);
            _spriteRenderer.DrawQuad(sprite.Texture.Resource, window, texelOffset, topLeft, topRight, bottomLeft, bottomRight, Color,
                in sortKey, GetPsxSemiTransparency(sprite), scissorRectangle);
            return;
        }

        _spriteRenderer.DrawQuad(sprite.Texture.Resource, window, texelOffset, topLeft, topRight, bottomLeft, bottomRight, Color, sortZ,
            part.DrawOrder, scissorRectangle);
    }

    /// <summary>
    /// Draws a part whose corner track is active as a free PSX quad (E19.g G2b-2, ADR-0069): the source window of the sprite moved
    /// by the source offset, the four corners = the part position plus the corners times the entity scale, same sort key, z and PSX
    /// mode as a rectangle part (the zOrder path stays opaque). The corners carry the whole geometry: the rotation and the flips of
    /// the part and the <see cref="SpriteEffect"/> of the component are ignored for this part.
    /// </summary>
    private void DrawCornerQuad(Sprite sprite, Animation2dPartRuntimeState part, bool mirrored, Vector2 position, Vector2 scale,
        in RenderSortKey2D baseSortKey)
    {
        var window = sprite.SpriteData.PositionInTexture;
        window.Offset(part.CornerSourceOffset);
        if (mirrored)
        {
            window.Offset(GetMirroredWindowOffset(part));
        }

        var topLeft = position + MirrorX(part.Position + part.CornerTopLeft, mirrored) * scale;
        var topRight = position + MirrorX(part.Position + part.CornerTopRight, mirrored) * scale;
        var bottomLeft = position + MirrorX(part.Position + part.CornerBottomLeft, mirrored) * scale;
        var bottomRight = position + MirrorX(part.Position + part.CornerBottomRight, mirrored) * scale;

        if (_depthSortable2DComponent != null)
        {
            var sortKey = BuildPartSortKey(baseSortKey, part);
            _spriteRenderer.DrawPsxQuad(sprite.Texture.Resource, window, topLeft, topRight, bottomLeft, bottomRight, Color, Position.Z,
                in sortKey, GetPsxSemiTransparency(sprite));
            return;
        }

        var zOrder = Position.Z - part.DrawOrder * 0.0001f - part.SourceIndex * 0.000001f;
        _spriteRenderer.DrawPsxQuad(sprite.Texture.Resource, window, topLeft, topRight, bottomLeft, bottomRight, Color, zOrder,
            SpritePsxSemiTransparency.None);
    }

    /// <summary>
    /// The single sort key every part of the current composed animation is derived from, built once
    /// per draw call from the component's own world <see cref="Position"/> (never from a per-part
    /// position). Internal (rather than private) so <c>CasaEngine.Tests</c> can exercise this exact
    /// production computation instead of re-implementing it.
    /// </summary>
    internal RenderSortKey2D BuildComposedAnimationBaseSortKey()
    {
        return _depthSortable2DComponent != null
            ? _depthSortable2DComponent.BuildSortKey(Position, Owner.World.CurrentRenderFrame)
            : default;
    }

    private static Vector2 MirrorX(Vector2 point, bool mirrored) => mirrored ? new Vector2(-point.X, point.Y) : point;

    /// <summary>
    /// What to give the renderer to draw a rectangle part, mirrored or not around the origin of the sprite. The renderer turns
    /// and flips a rectangle about its centre, so the centre is what changes side: the origin of the image counts.
    /// </summary>
    private void GetPartPlacement(Sprite sprite, Animation2dPartRuntimeState part, bool mirrored, out Vector2 position,
        out float rotation, out SpriteEffects effects)
    {
        position = part.Position;
        rotation = part.Rotation;
        effects = GetPartSpriteEffects(part);
        if (mirrored)
        {
            position.X = 2f * sprite.SpriteData.Origin.X - sprite.SpriteData.PositionInTexture.Width - position.X;
            rotation = -rotation;
            effects ^= SpriteEffects.FlipHorizontally;
        }
    }

    /// <summary>
    /// How far the window of a part with corners moves, in texels, when the part is mirrored: an axis that runs to the left or to
    /// the top names its window one texel back (ADR-0068), and the mirror changes the side to which an axis runs.
    /// </summary>
    private static Point GetMirroredWindowOffset(Animation2dPartRuntimeState part)
    {
        var offset = SpriteOrientation.ComputeCornerTexelOffset(part.CornerTopLeft, part.CornerTopRight, part.CornerBottomLeft,
            part.CornerBottomRight);
        var mirroredOffset = SpriteOrientation.ComputeCornerTexelOffset(MirrorX(part.CornerTopLeft, true), MirrorX(part.CornerTopRight, true),
            MirrorX(part.CornerBottomLeft, true), MirrorX(part.CornerBottomRight, true));
        return new Point((int)MathF.Round(offset.X - mirroredOffset.X), (int)MathF.Round(offset.Y - mirroredOffset.Y));
    }

    private SpriteEffects GetPartSpriteEffects(Animation2dPartRuntimeState part)
    {
        var spriteEffects = SpriteEffect;
        if (part.FlipX)
        {
            spriteEffects |= SpriteEffects.FlipHorizontally;
        }

        if (part.FlipY)
        {
            spriteEffects |= SpriteEffects.FlipVertically;
        }

        return spriteEffects;
    }

    /// <summary>
    /// Derives one part's sort key from the shared <see cref="BuildComposedAnimationBaseSortKey"/> key:
    /// same <see cref="RenderSortKey2D.SortCoordinate"/> for every part of the entity, <c>DrawOrder</c>
    /// (via <see cref="RenderSortKey2D.LocalSortOffset"/>) and <c>SourceIndex</c> arbitrate within it.
    /// Internal so <c>CasaEngine.Tests</c> can call it directly instead of reflecting into it.
    /// </summary>
    internal static RenderSortKey2D BuildPartSortKey(RenderSortKey2D baseSortKey, Animation2dPartRuntimeState part)
    {
        return new RenderSortKey2D(
            baseSortKey.RenderPass,
            baseSortKey.SortingLayer,
            baseSortKey.OrderInLayer,
            baseSortKey.Elevation,
            baseSortKey.SortCoordinate,
            baseSortKey.LocalSortOffset + part.DrawOrder,
            baseSortKey.StableId + part.SourceIndex);
    }

    private void CacheAnimationSprites(Animation2dData animation2dData)
    {
        _spriteIdsToResolve.Clear();
        Animation2dSpriteReferenceCollector.Collect(animation2dData, _spriteIdsToResolve);

        foreach (var spriteId in _spriteIdsToResolve)
        {
            ResolveSprite(spriteId);
        }
    }

    private Sprite ResolveSprite(Guid spriteId)
    {
        if (_spriteById.TryGetValue(spriteId, out var sprite))
        {
            return sprite;
        }

        AssetHandle<SpriteData> spriteDataHandle;
        try
        {
            spriteDataHandle = _assetContentManager.Acquire<SpriteData>(spriteId);
        }
        catch (InvalidOperationException exception)
        {
            Logs.WriteError($"AnimatedSpriteComponent : can't resolve sprite '{spriteId}' ({exception.Message})");
            return null;
        }

        var spriteData = spriteDataHandle.Asset;
        sprite = Sprite.Create(spriteData, _assetContentManager);
        _spriteById.Add(spriteId, sprite);
        _spriteDataById[spriteId] = spriteData;
        _spriteDataHandleById[spriteId] = spriteDataHandle;
        return sprite;
    }

    /// <summary>
    /// Tracks the sprite drawn first by the current animation. It drives the bounding box only:
    /// collision volumes come from the collision timeline of the animation, never from the sprite.
    /// </summary>
    private void UpdateCurrentSprite()
    {
        var spriteId = Guid.Empty;
        var runtimeState = _currentCompositionSampler?.RuntimeState;

        if (runtimeState != null)
        {
            for (var drawIndex = 0; drawIndex < runtimeState.DrawPartIndices.Count; drawIndex++)
            {
                var part = runtimeState.Parts[runtimeState.DrawPartIndices[drawIndex]];
                if (part.Visible && part.SpriteId != Guid.Empty)
                {
                    spriteId = part.SpriteId;
                    break;
                }
            }
        }

        if (_currentSpriteId == spriteId)
        {
            return;
        }

        _currentSpriteId = spriteId;
        IsBoundingBoxDirty = true;
    }

    /// <summary>
    /// Activates the collision fixture set of the current animation time. The bodies of a set are built
    /// once and pooled: a keyframe change removes the outgoing bodies from the world and re-adds the
    /// incoming ones, so the steady state allocates nothing.
    /// </summary>
    private void UpdateCollisionTimeline()
    {
        if (_physicsWorldContext == null)
        {
            return;
        }

        //An inactive component never owns active collision bodies (ADR-0257): OnDisable destroyed them, and this method can
        //still be reached while inactive (a seek, an animation change) and must not resurrect them; OnEnable samples again.
        var sampler = CreatePhysicsForEachFrame && IsActiveInWorld ? _currentCompositionSampler : null;
        int keyframeIndex = sampler?.CurrentCollisionKeyframeIndex ?? -1;

        if (ReferenceEquals(sampler, _activeCollisionSampler) && keyframeIndex == _activeCollisionKeyframeIndex)
        {
            UpdateActiveCollisionBodyTransforms(refreshAabb: true);
            return;
        }

        RemoveActiveCollisionBodies();

        _activeCollisionSampler = sampler;
        _activeCollisionKeyframeIndex = keyframeIndex;
        _activeCollisionBodies = sampler != null && keyframeIndex >= 0
            ? GetOrCreateCollisionBodies(sampler, keyframeIndex)
            : null;

        UpdateActiveCollisionBodyTransforms(refreshAabb: false);
        AddActiveCollisionBodies();
    }

    /// <summary>
    /// Places the active bodies where this component is drawn, in the space the world simulates and never in the space
    /// a <see cref="RenderProjectionComponent"/> renders in (see <see cref="GetLogicalWorldMatrix"/>).
    /// </summary>
    private void UpdateActiveCollisionBodyTransforms(bool refreshAabb)
    {
        if (_activeCollisionBodies == null || _activeCollisionBodies.Count == 0)
        {
            return;
        }

        var worldMatrix = GetLogicalWorldMatrix();

        for (int i = 0; i < _activeCollisionBodies.Count; i++)
        {
            var body = _activeCollisionBodies[i];
            body.WorldTransform = worldMatrix;

            if (refreshAabb)
            {
                _physicsWorldContext.RefreshBodyAabb(body);
            }
        }
    }

    private void AddActiveCollisionBodies()
    {
        if (_activeCollisionBodies == null)
        {
            return;
        }

        for (int i = 0; i < _activeCollisionBodies.Count; i++)
        {
            _physicsWorldContext.AddCollisionObject(_activeCollisionBodies[i]);
        }
    }

    private void RemoveActiveCollisionBodies()
    {
        if (_activeCollisionBodies == null)
        {
            return;
        }

        for (int i = 0; i < _activeCollisionBodies.Count; i++)
        {
            _physicsWorldContext.RemoveCollisionObject(_activeCollisionBodies[i]);
        }

        _physicsWorldContext.ClearCollisionDataFrom(this);
        _activeCollisionBodies = null;
    }

    private List<PhysicsBody> GetOrCreateCollisionBodies(Animation2dCompositionSampler sampler, int keyframeIndex)
    {
        if (!_collisionBodiesBySampler.TryGetValue(sampler, out var bodiesByKeyframe))
        {
            bodiesByKeyframe = new List<PhysicsBody>[sampler.CollisionKeyframes.Count];
            _collisionBodiesBySampler.Add(sampler, bodiesByKeyframe);
        }

        var bodies = bodiesByKeyframe[keyframeIndex];
        if (bodies == null)
        {
            bodies = CreateCollisionBodies(sampler.CollisionKeyframes[keyframeIndex]);
            bodiesByKeyframe[keyframeIndex] = bodies;
        }

        return bodies;
    }

    private List<PhysicsBody> CreateCollisionBodies(Animation2dCollisionKeyframeData collisionKeyframe)
    {
        BuildFixtureGroups(collisionKeyframe.Fixtures);

        var collisionProfiles = GameSettings.PhysicsEngineSettings.CollisionProfiles;
        var worldMatrix = GetLogicalWorldMatrix();
        var localScale = GetLogicalLocalScale();
        var bodies = new List<PhysicsBody>(_fixtureGroupProfileIds.Count);

        for (int i = 0; i < _fixtureGroupProfileIds.Count; i++)
        {
            int profileId = _fixtureGroupProfileIds[i];
            bodies.Add(_physicsWorldContext.CreateGhostObject(worldMatrix, this, _fixtureGroups[i], localScale,
                profileId, collisionProfiles.GetProfile(profileId).DebugColor));
        }

        return bodies;
    }

    /// <summary>
    /// Splits the fixtures of a keyframe per resolved collision profile, keeping the fixture order inside
    /// each group. A fixture naming no profile is a trigger, like an authored sprite volume.
    /// </summary>
    private void BuildFixtureGroups(List<ColliderFixture> fixtures)
    {
        for (int i = 0; i < _fixtureGroups.Count; i++)
        {
            _fixtureGroups[i].Clear();
        }

        _fixtureGroupProfileIds.Clear();

        var collisionProfiles = GameSettings.PhysicsEngineSettings.CollisionProfiles;

        for (int i = 0; i < fixtures.Count; i++)
        {
            var fixture = fixtures[i];
            if (fixture.Shape == null)
            {
                throw new InvalidOperationException(
                    $"Collider fixture {i} of a collision keyframe of '{CurrentAnimation?.Animation2dData?.Name}' has no shape.");
            }

            int profileId = string.IsNullOrEmpty(fixture.ProfileName)
                ? CollisionProfileIds.Trigger
                : collisionProfiles.GetProfileId(fixture.ProfileName);

            int groupIndex = _fixtureGroupProfileIds.IndexOf(profileId);
            if (groupIndex < 0)
            {
                groupIndex = _fixtureGroupProfileIds.Count;
                _fixtureGroupProfileIds.Add(profileId);

                if (_fixtureGroups.Count <= groupIndex)
                {
                    _fixtureGroups.Add(new List<ColliderFixture>());
                }
            }

            _fixtureGroups[groupIndex].Add(fixture);
        }
    }

    private void DestroyCollisionBodies()
    {
        if (_physicsWorldContext != null)
        {
            foreach (var bodiesByKeyframe in _collisionBodiesBySampler.Values)
            {
                for (int i = 0; i < bodiesByKeyframe.Length; i++)
                {
                    var bodies = bodiesByKeyframe[i];
                    if (bodies == null)
                    {
                        continue;
                    }

                    for (int bodyIndex = 0; bodyIndex < bodies.Count; bodyIndex++)
                    {
                        _physicsWorldContext.RemoveCollisionObject(bodies[bodyIndex]);
                        bodies[bodyIndex].Dispose();
                    }
                }
            }

            _physicsWorldContext.ClearCollisionDataFrom(this);
        }

        _collisionBodiesBySampler.Clear();
        _activeCollisionBodies = null;
        _activeCollisionSampler = null;
        _activeCollisionKeyframeIndex = -1;
    }

    /// <summary>
    /// The pose of the collision bodies (ADR-0432). On the root: its place and rotation. Under the root: the drawn place of
    /// this component without any rotation, since the image of an animated sprite never turns with its component. What a
    /// render projection above it moves is taken back; a projection that renders in another space leaves the bodies on the
    /// entity root, as does a component that is not in the tree of the root. Allocation free.
    /// </summary>
    private Matrix GetLogicalWorldMatrix()
    {
        var root = Owner?.RootComponent;
        if (root == null || ReferenceEquals(root, this))
        {
            return PhysicsWorldMatrix;
        }

        // The nearest projection places itself absolutely: what is above it does not move this component.
        RenderProjectionComponent projection = null;
        var ancestor = Parent;
        while (ancestor != null && !ReferenceEquals(ancestor, root))
        {
            projection ??= ancestor as RenderProjectionComponent;
            ancestor = ancestor.Parent;
        }

        if (ancestor == null)
        {
            return root.PhysicsWorldMatrix;
        }

        var position = Position;
        if (projection != null)
        {
            // Under another space, an offset below the projection is in render axes, which are not the logical ones.
            if (RenderProjectionComponent.ChangesSpace(_physicsWorldContext.SpacePolicy))
            {
                return root.PhysicsWorldMatrix;
            }

            // Takes back the move of the projection: the pixel snap, or a place not updated yet.
            position += root.Position - projection.Position;
        }

        return Matrix.CreateTranslation(position);
    }

    private Vector3 GetLogicalLocalScale()
    {
        var root = Owner?.RootComponent;
        return root != null ? root.LocalScale : LocalScale;
    }

    /// <summary>
    /// True unless the world's execution policy says the engine must not call game code from its notifications
    /// (<see cref="GameplayExecutionPolicy.RaiseGameplayNotifications"/>). No world or no policy notifies as always.
    /// </summary>
    private bool RaisesGameplayNotifications => Owner?.World?.ExecutionPolicy?.RaiseGameplayNotifications != false;

    private void OnAnimationEventTriggered(AnimationEventAsset animationEvent)
    {
        if (RaisesGameplayNotifications)
        {
            AnimationEventTriggered?.Invoke(this, animationEvent);
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        UpdateCollisionTimeline();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        DestroyCollisionBodies();
    }

    public override void Detach()
    {
        DestroyCollisionBodies();
        ReleaseSpriteHandles();
        ReleaseAnimationDataHandles();
        base.Detach();
    }

    /// <summary>Disposes every held sprite (and its sprite data hold), and clears the lookup tables.</summary>
    private void ReleaseSpriteHandles()
    {
        foreach (var sprite in _spriteById.Values)
        {
            sprite.Dispose();
        }
        _spriteById.Clear();

        foreach (var handle in _spriteDataHandleById.Values)
        {
            handle.Dispose();
        }
        _spriteDataHandleById.Clear();
        _spriteDataById.Clear();
    }

    /// <summary>Gives back every animation data hold taken in <see cref="InitializeWithWorld"/>.</summary>
    private void ReleaseAnimationDataHandles()
    {
        for (var index = 0; index < _animationDataHandles.Count; index++)
        {
            _animationDataHandles[index].Dispose();
        }
        _animationDataHandles.Clear();

        for (var index = 0; index < _directionalAnimationDataHandles.Count; index++)
        {
            _directionalAnimationDataHandles[index].Dispose();
        }
        _directionalAnimationDataHandles.Clear();
    }

    public override BoundingBox GetBoundingBox()
    {
        var min = Vector3.One * int.MaxValue;
        var max = Vector3.One * int.MinValue;

        if (_currentDirectionalViews != null)
        {
            return GetDirectionalBoundingBox(_currentDirectionalViews);
        }

        if (SpriteOrientation.FacesCamera(_orientationMode)
            && _currentCompositionSampler != null
            && Animation2dBoundsCalculator.TryCalculateRadius(_currentCompositionSampler.RuntimeState, _spriteDataById, new Vector2(Scale.X, Scale.Y), out var radius))
        {
            return SpriteOrientation.ComputeFacingBounds(this, radius);
        }

        if (_currentCompositionSampler != null
            && _currentCompositionSampler.RuntimeState.PartCount > 0
            && Animation2dBoundsCalculator.TryCalculateLocalBounds(_currentCompositionSampler.RuntimeState, _spriteDataById, out var composedBounds))
        {
            return composedBounds.Transform(WorldMatrixWithScale);
        }
        return GetDefaultBoundingBox();
    }

    /// <summary>
    /// The bounds of a directional animation hold every direction at every time, turned any way: they are asked before the view,
    /// so the direction, is known. They are wide, but depend neither on the camera nor on the time.
    /// </summary>
    private BoundingBox GetDirectionalBoundingBox(DirectionalViews views)
    {
        var radius = views.Radius ??= Animation2dBoundsCalculator.CalculateRadius(CurrentDirectionalAnimation, _spriteDataById);
        if (radius <= 0f)
        {
            return GetDefaultBoundingBox();
        }

        Vector3 centre;
        if (_orientationMode == SpriteOrientationMode.World)
        {
            var world = WorldMatrixWithScale;
            centre = world.Translation;
            radius *= GetLargestStretch(new Vector3(world.M11, world.M12, world.M13), new Vector3(world.M21, world.M22, world.M23));
        }
        else
        {
            //The planar mode draws from Position, the modes that face the camera from the matrix.
            centre = _orientationMode == SpriteOrientationMode.Planar ? Position : WorldMatrixWithScale.Translation;
            radius *= MathF.Max(MathF.Abs(Scale.X), MathF.Abs(Scale.Y));
        }

        return new BoundingBox(centre - new Vector3(radius), centre + new Vector3(radius));
    }

    //The largest length a unit vector of the plane of the sprite takes in the world. Rotated parents with uneven scales may shear
    //the axes, so the longer of the two is not enough.
    private static float GetLargestStretch(Vector3 axisX, Vector3 axisY)
    {
        var squaredX = axisX.LengthSquared();
        var squaredY = axisY.LengthSquared();
        var halfDifference = (squaredX - squaredY) * 0.5f;
        var dot = Vector3.Dot(axisX, axisY);
        return MathF.Sqrt((squaredX + squaredY) * 0.5f + MathF.Sqrt(halfDifference * halfDifference + dot * dot));
    }

    private BoundingBox GetDefaultBoundingBox()
    {
        const float length = 0.5f;
        var min = Vector3.One * -length;
        var max = Vector3.One * length;
        return new BoundingBox(min, max).Transform(WorldMatrixWithScale);
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        Color = element["color"].GetColor();
        SpriteEffect = element["sprite_effect"].GetEnum<SpriteEffects>();
        OrientationMode = element.ContainsKey("orientation_mode")
            ? SpriteOrientation.ReadMode(element["orientation_mode"], nameof(AnimatedSpriteComponent), Enum.GetValues<SpriteOrientationMode>())
            : SpriteOrientationMode.World;
        DepthOffset = SpriteOrientation.ReadDepthOffset(element, nameof(AnimatedSpriteComponent));
        BlendMode = SpriteBlending.ReadBlendMode(element, nameof(AnimatedSpriteComponent));
        Translucent = SpriteBlending.ReadTranslucent(element, nameof(AnimatedSpriteComponent));

        foreach (var animationNode in element["animations"])
        {
            _animationAssetIds.Add(animationNode.GetGuid());
        }

        if (element.ContainsKey("directional_animations"))
        {
            if (element["directional_animations"] is not JArray directionalAnimationsNode)
            {
                throw new InvalidDataException($"{nameof(AnimatedSpriteComponent)}: 'directional_animations' is not a list of ids.");
            }

            foreach (var directionalAnimationNode in directionalAnimationsNode)
            {
                _directionalAnimationAssetIds.Add(directionalAnimationNode.GetGuid());
            }
        }
    }

    public List<Guid> AnimationAssetIds => _animationAssetIds;

    /// <summary>The <c>.directionalAnim2d</c> assets loaded when the component enters a world.</summary>
    public List<Guid> DirectionalAnimationAssetIds => _directionalAnimationAssetIds;

    /// <summary>What this component needs to draw the directions of a directional animation.</summary>
    private sealed class DirectionalViews
    {
        public DirectionalViews(DirectionalAnimation2d directionalAnimation)
        {
            Samplers = new Animation2dCompositionSampler[directionalAnimation.Animations.Count];
            for (var index = 1; index < Samplers.Length; index++)
            {
                Samplers[index] = new Animation2dCompositionSampler(Animation2dCompositionAdapter.Create(directionalAnimation.Animations[index]));
            }
        }

        /// <summary>
        /// One sampler per direction but the first, which shows the current sampler of the component. They are used while drawing
        /// only, raise no event and own no collision body.
        /// </summary>
        public Animation2dCompositionSampler[] Samplers { get; }

        /// <summary>Distance from the origin to the farthest corner of every direction, before any scale; null until asked.</summary>
        public float? Radius { get; set; }
    }

}