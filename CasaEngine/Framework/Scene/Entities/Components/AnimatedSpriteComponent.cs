using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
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
    private HashSet<(string, string)> _warnedCollisionProfiles;
    // Sprites of the current animation already reported missing: the parts are queued at each frame.
    private readonly HashSet<Guid> _reportedMissingSprites = new();
    private readonly List<List<ColliderFixture>> _fixtureGroups = new();
    private Animation2dCompositionSampler _activeCollisionSampler;
    private List<PhysicsBody> _activeCollisionBodies;

    // The mirror the active bodies are built for (bit 0: X, bit 1: Y); each keyframe keeps one set of bodies per mirror.
    private int _activeCollisionMirror;
    private const int CollisionMirrorCount = 4;

    // Stored as the active keyframe while its bodies wait for a size, so that the next update tries again.
    private const int AwaitingSizeKeyframe = -2;
    private int _activeCollisionKeyframeIndex = -1;

    private readonly List<Guid> _animationAssetIds = new();

    //Animations handed to AddAnimation instead of being named by an asset id. InitializeWithWorld
    //rebuilds Animations from scratch for the world the component enters, so it has to re-register
    //these too: nothing else remembers them, and dropping them left the component with no animation
    //at all - and so with a null CurrentAnimation - for every caller that builds its sprite in code.
    private readonly List<Animation2d> _animationsAddedByCode = new();
    private readonly Dictionary<Guid, Sprite> _spriteById = new();
    private readonly Dictionary<Guid, SpriteData> _spriteDataById = new();

    // ADR-0037: sprite data and animation data are shared assets, held through counted handles for as
    // long as this component references them, and given back in ReleaseSpriteHandles /
    // ReleaseAnimationDataHandles (InitializeWithWorld's reset and Detach). Each Sprite in _spriteById
    // holds its own sheet texture handle and is disposed alongside its sprite data handle.
    private readonly Dictionary<Guid, AssetHandle<SpriteData>> _spriteDataHandleById = new();
    private readonly List<AssetHandle<Animation2dData>> _animationDataHandles = new();

    private readonly List<Guid> _spriteIdsToResolve = new();
    private readonly Dictionary<Animation2d, Animation2dCompositionSampler> _compositionSamplerByAnimation = new();

    private AssetContentManager _assetContentManager;
    private IPhysicsWorld _physicsWorldContext;
    private SpriteRendererComponent _spriteRenderer;
    private DepthSortable2DComponent _depthSortable2DComponent;

    public Color Color { get; set; }
    public SpriteEffects SpriteEffect { get; set; }
    public Animation2d CurrentAnimation { get; private set; }
    public bool IsPlaybackPaused { get; set; }
    public float CurrentAnimationTimeSeconds => _currentCompositionSampler?.CurrentTime ?? 0f;
    private Animation2dCompositionSampler _currentCompositionSampler;
    private Guid _currentSpriteId;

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

    [Browsable(false)]
    public PhysicsType PhysicsType => PhysicsType.Kinetic;

    [Browsable(false)]
    public HashSet<Collision> Collisions { get; } = new();

    /// <summary>
    /// Opt-in of the animation driven physics volumes: when false this component activates no collision
    /// fixture set of the timeline of its animations.
    /// </summary>
    [SerializedProperty("create_physics_for_each_frame")]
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
        CreatePhysicsForEachFrame = other.CreatePhysicsForEachFrame;
        CurrentAnimation = other.CurrentAnimation;
        Animations.AddRange(other.Animations);
        _animationAssetIds.AddRange(other._animationAssetIds);
        _animationsAddedByCode.AddRange(other._animationsAddedByCode);
    }

    public void SetCurrentAnimation(Animation2d anim, bool forceReset)
    {
        if (ReferenceEquals(CurrentAnimation, anim))
        {
            if (forceReset)
            {
                CurrentAnimation.Reset();
                _currentCompositionSampler?.Reset();
                ResetLogicalClock();
                UpdateCurrentSprite();
                UpdateCollisionTimeline();
            }

            return;
        }

        CurrentAnimation = anim;
        _reportedMissingSprites.Clear();
        CurrentAnimation.Reset();
        _compositionSamplerByAnimation.TryGetValue(CurrentAnimation, out _currentCompositionSampler);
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

    public bool SetCurrentAnimation(string name, bool forceReset)
    {
        foreach (var anim in Animations)
        {
            if (anim.Animation2dData.Name == name)
            {
                SetCurrentAnimation(anim, forceReset);
                return true;
            }
        }

        return false;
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
        _compositionSamplerByAnimation.Clear();
        _currentCompositionSampler = null;
        //CurrentAnimation is one of the animations just dropped: keeping it would make the
        //SetCurrentAnimation below take its same-animation shortcut and leave the sampler unbound.
        CurrentAnimation = null;
        _reportedMissingSprites.Clear();
        _currentSpriteId = Guid.Empty;
        ReleaseSpriteHandles();
        ReleaseAnimationDataHandles();

        foreach (var assetId in _animationAssetIds)
        {
            try
            {
                var animationDataHandle = Owner.World.Game.AssetContentManager.Acquire<Animation2dData>(assetId);
                _animationDataHandles.Add(animationDataHandle);
                RegisterAnimation(new Animation2d(animationDataHandle.Asset));
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // The rest of the entity still starts, like with a missing sprite.
                Logs.WriteError($"The entity '{Owner.Name}' starts without its animation {assetId}: {exception.Message}");
            }
        }

        foreach (var animation2d in _animationsAddedByCode)
        {
            RegisterAnimation(animation2d);
        }

        if (Animations.Count > 0)
        {
            SetCurrentAnimation(0, true);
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
        return CurrentAnimation != null && owner.World?.ExecutionPolicy?.UpdateAnimatedSprites == true;
    }

    public override void Update(float elapsedTime)
    {
        // A policy that stops the sprites stops this one, not the components below it.
        if (Owner.World.ExecutionPolicy.UpdateAnimatedSprites)
        {
            UpdateAnimation(elapsedTime);
        }

        base.Update(elapsedTime);
    }

    private void UpdateAnimation(float elapsedTime)
    {
        if (CurrentAnimation != null && !IsPlaybackPaused)
        {
            var wasFinished = _currentCompositionSampler?.IsFinished == true;
            var animation = CurrentAnimation;
            var isFinished = _currentCompositionSampler?.Update(elapsedTime) == true;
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

        else if (_activeCollisionKeyframeIndex == AwaitingSizeKeyframe)
        {
            UpdateCollisionTimeline();
        }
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

    /// <summary>Current tick of the logical clock: ticks since the last reset, modulo the duration for a Loop or a PingPong.</summary>
    public int LogicalTick => _logicalTick;

    /// <summary>
    /// Duration of the current animation in logical ticks: 0 when the duration is not positive, when the clock
    /// is off or when there is no animation, else the duration times the rate rounded to the nearest tick (at least 1),
    /// twice that for a PingPong, whose loop is forward and back.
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

        _logicalIsLoop = _currentCompositionSampler.AnimationType != AnimationType.Once;
        var durationSeconds = _currentCompositionSampler.DurationSeconds;
        _logicalDurationTicks = durationSeconds <= 0f
            ? 0
            : Math.Max(1, (int)Math.Round((double)durationSeconds * _logicalTickRate, MidpointRounding.AwayFromZero));

        // One loop of a PingPong is forward and back, twice the same number of ticks: its turn falls on a tick.
        if (_currentCompositionSampler.AnimationType == AnimationType.PingPong)
        {
            _logicalDurationTicks *= 2;
        }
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
            if (_currentCompositionSampler != null && _currentCompositionSampler.RuntimeState.PartCount > 0)
            {
                DrawComposedAnimation();
            }
        }
    }

    public void AddAnimation(Animation2d animation2d)
    {
        _animationsAddedByCode.Add(animation2d);
        RegisterAnimation(animation2d);
    }

    /// <summary>
    /// Puts one animation in <see cref="Animations"/> with the composition sampler and the sprites it
    /// needs. Shared by <see cref="AddAnimation"/> and by the rebuild of
    /// <see cref="InitializeWithWorld"/> so that an animation is registered the same way whether it
    /// came from an asset id or from code.
    /// </summary>
    private void RegisterAnimation(Animation2d animation2d)
    {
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

        IsBoundingBoxDirty = true;
        if (wasCurrentSprite)
        {
            UpdateCurrentSprite();
        }

        return true;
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
        // One negative scale of the two the parts are placed with winds their quads the other way (ADR-0457).
        var scale = new Vector2(Scale.X, Scale.Y);
        _spriteRenderer.SubmissionTwoSided = scale.X * scale.Y < 0f;
        try
        {
            QueueParts(scale);
        }
        finally
        {
            _spriteRenderer.SubmissionTwoSided = false;
        }
    }

    private void QueueParts(Vector2 scale)
    {
        var runtimeState = _currentCompositionSampler.RuntimeState;
        var position = new Vector2(Position.X, Position.Y);

        // All parts of a composed animation share the entity's own sort coordinate (built once
        // here, from the component's world position, not from any per-part position); DrawOrder
        // (via BuildPartSortKey's LocalSortOffset) is what arbitrates draw order within the entity.
        var baseSortKey = BuildComposedAnimationBaseSortKey();

        // The quad is scaled before it is turned: under a single mirror the angle of a part is reversed to mirror it too
        // (ADR-0458).
        var rotationSign = scale.X * scale.Y < 0f ? -1f : 1f;

        for (var drawIndex = 0; drawIndex < runtimeState.DrawPartIndices.Count; drawIndex++)
        {
            var part = runtimeState.Parts[runtimeState.DrawPartIndices[drawIndex]];
            if (!part.Visible)
            {
                continue;
            }

            if (!_spriteById.TryGetValue(part.SpriteId, out var sprite))
            {
                // A part without a sprite is normal; a named sprite that cannot be found is said once.
                if (part.SpriteId != Guid.Empty && _reportedMissingSprites.Add(part.SpriteId))
                {
                    Logs.WriteError($"AnimatedSpriteComponent : the sprite of the composed part '{part.PartId}' doesn't exist '{part.SpriteId}'");
                }

                continue;
            }

            var partPosition = new Vector2(
                position.X + part.Position.X * scale.X,
                position.Y + part.Position.Y * scale.Y);
            if (part.HasCorners)
            {
                DrawCornerQuad(sprite, part, partPosition, scale, baseSortKey);
                continue;
            }

            var spriteEffects = GetPartSpriteEffects(part);

            if (_depthSortable2DComponent != null)
            {
                var sortKey = BuildPartSortKey(baseSortKey, part);
                // ADR-0051: a sprite that carries a PSX semi-transparency mode is queued as two disjoint passes.
                // The zOrder path below stays opaque.
                _spriteRenderer.DrawSprite(sprite, partPosition, part.Rotation * rotationSign, scale, Color, Position.Z, sortKey,
                    spriteEffects, sprite.SpriteData.PsxSemiTransparency);
                continue;
            }

            var zOrder = Position.Z - part.DrawOrder * 0.0001f - part.SourceIndex * 0.000001f;
            _spriteRenderer.DrawSprite(sprite, partPosition, part.Rotation * rotationSign, scale, Color, zOrder, spriteEffects);
        }
    }

    /// <summary>
    /// Draws a part whose corner track is active as a free PSX quad (E19.g G2b-2, ADR-0069): the source window of the sprite moved
    /// by the source offset, the four corners = the part position plus the corners times the entity scale, same sort key, z and PSX
    /// mode as a rectangle part (the zOrder path stays opaque). The corners carry the whole geometry: the rotation and the flips of
    /// the part and the <see cref="SpriteEffect"/> of the component are ignored for this part.
    /// </summary>
    private void DrawCornerQuad(Sprite sprite, Animation2dPartRuntimeState part, Vector2 partPosition, Vector2 scale, in RenderSortKey2D baseSortKey)
    {
        var window = sprite.SpriteData.PositionInTexture;
        window.Offset(part.CornerSourceOffset);
        var topLeft = partPosition + part.CornerTopLeft * scale;
        var topRight = partPosition + part.CornerTopRight * scale;
        var bottomLeft = partPosition + part.CornerBottomLeft * scale;
        var bottomRight = partPosition + part.CornerBottomRight * scale;

        if (_depthSortable2DComponent != null)
        {
            var sortKey = BuildPartSortKey(baseSortKey, part);
            _spriteRenderer.DrawPsxQuad(sprite.Texture.Resource, window, topLeft, topRight, bottomLeft, bottomRight, Color, Position.Z,
                in sortKey, sprite.SpriteData.PsxSemiTransparency);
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

    internal override void OnMovedByPhysics()
    {
        base.OnMovedByPhysics();

        if (Owner.World.ExecutionPolicy.UpdateAnimatedSprites)
        {
            UpdateActiveCollisionBodyTransforms(refreshAabb: true);
        }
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

        var hasKeyframe = sampler != null && keyframeIndex >= 0;
        var mirror = hasKeyframe ? GetCollisionMirror() : _activeCollisionMirror;

        if (ReferenceEquals(sampler, _activeCollisionSampler) && keyframeIndex == _activeCollisionKeyframeIndex
            && mirror == _activeCollisionMirror)
        {
            UpdateActiveCollisionBodyTransforms(refreshAabb: true);
            return;
        }

        RemoveActiveCollisionBodies();

        _activeCollisionSampler = sampler;
        _activeCollisionKeyframeIndex = keyframeIndex;
        _activeCollisionMirror = mirror;
        _activeCollisionBodies = hasKeyframe ? GetOrCreateCollisionBodies(sampler, keyframeIndex, mirror) : null;
        if (hasKeyframe && _activeCollisionBodies == null)
        {
            _activeCollisionKeyframeIndex = AwaitingSizeKeyframe;
        }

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

    // A size under this is zero.
    private const float NullBodyScale = 1e-6f;

    private bool HasCollisionSize()
    {
        var scale = GetLogicalLocalScale();
        return MathF.Abs(scale.X) > NullBodyScale && MathF.Abs(scale.Y) > NullBodyScale && MathF.Abs(scale.Z) > NullBodyScale;
    }

    // The volumes are mirrored as the image is, by the signs of the scale the parts are drawn with. They are read without the
    // size of the parents or of a bone, which may be zero. Without a size of its own, the bodies stay as they are.
    private int GetCollisionMirror()
    {
        if (!HasCollisionSize())
        {
            return _activeCollisionMirror;
        }

        var signs = SpriteCollisionHelper.GetMirrorSigns(LocalScale) * SpriteCollisionHelper.GetParentMirrorSigns(this);
        return (signs.X < 0f ? 1 : 0) | (signs.Y < 0f ? 2 : 0);
    }

    /// <summary>The pooled bodies of a keyframe under a mirror; null while they cannot be built for lack of a size.</summary>
    private List<PhysicsBody> GetOrCreateCollisionBodies(Animation2dCompositionSampler sampler, int keyframeIndex, int mirror)
    {
        if (!_collisionBodiesBySampler.TryGetValue(sampler, out var bodiesByKeyframe))
        {
            bodiesByKeyframe = new List<PhysicsBody>[sampler.CollisionKeyframes.Count * CollisionMirrorCount];
            _collisionBodiesBySampler.Add(sampler, bodiesByKeyframe);
        }

        var index = keyframeIndex * CollisionMirrorCount + mirror;
        var bodies = bodiesByKeyframe[index];
        if (bodies == null && HasCollisionSize())
        {
            bodies = CreateCollisionBodies(sampler.CollisionKeyframes[keyframeIndex], mirror);
            bodiesByKeyframe[index] = bodies;
        }

        return bodies;
    }

    private List<PhysicsBody> CreateCollisionBodies(Animation2dCollisionKeyframeData collisionKeyframe, int mirror)
    {
        BuildFixtureGroups(collisionKeyframe.Fixtures);
        if (mirror != 0)
        {
            MirrorFixtureGroups((mirror & 1) != 0 ? -1f : 1f, (mirror & 2) != 0 ? -1f : 1f);
        }

        var collisionProfiles = GameSettings.PhysicsEngineSettings.CollisionProfiles;
        var worldMatrix = GetLogicalWorldMatrix();
        var scale = GetLogicalLocalScale();
        var localScale = new Vector3(MathF.Abs(scale.X), MathF.Abs(scale.Y), MathF.Abs(scale.Z));
        var bodies = new List<PhysicsBody>(_fixtureGroupProfileIds.Count);

        for (int i = 0; i < _fixtureGroupProfileIds.Count; i++)
        {
            int profileId = _fixtureGroupProfileIds[i];
            bodies.Add(_physicsWorldContext.CreateGhostObject(worldMatrix, this, _fixtureGroups[i], localScale,
                profileId, collisionProfiles.GetProfile(profileId).DebugColor));
        }

        return bodies;
    }

    private void MirrorFixtureGroups(float signX, float signY)
    {
        for (var groupIndex = 0; groupIndex < _fixtureGroupProfileIds.Count; groupIndex++)
        {
            var group = _fixtureGroups[groupIndex];
            for (var i = 0; i < group.Count; i++)
            {
                group[i] = group[i].Mirrored(signX, signY, 1f);
            }
        }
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

            int profileId = CollisionProfileIds.Trigger;
            if (!string.IsNullOrEmpty(fixture.ProfileName)
                && !collisionProfiles.TryGetProfileId(fixture.ProfileName, out profileId))
            {
                profileId = CollisionProfileIds.Trigger;
                WarnUnknownCollisionProfile(fixture.ProfileName);
            }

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

    // Once per animation and profile name: the bodies of every keyframe that names it are built on their own.
    private void WarnUnknownCollisionProfile(string profileName)
    {
        string animationName = CurrentAnimation?.Animation2dData?.Name;
        _warnedCollisionProfiles ??= new HashSet<(string, string)>();
        if (_warnedCollisionProfiles.Add((animationName, profileName)))
        {
            Logs.WriteWarning(
                $"AnimatedSpriteComponent : animation '{animationName}' names the unknown collision profile '{profileName}'; its volumes are triggers.");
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
            return GetBodyWorld(this);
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
            return GetBodyWorld(root);
        }

        var position = Position;
        if (projection != null)
        {
            // Under another space, an offset below the projection is in render axes, which are not the logical ones.
            if (RenderProjectionComponent.ChangesSpace(_physicsWorldContext.SpacePolicy))
            {
                return GetBodyWorld(root);
            }

            // Takes back the move of the projection: the pixel snap, or a place not updated yet.
            position += root.Position - projection.Position;
        }

        return Matrix.CreateTranslation(position);
    }

    // The fixtures carry the mirror of the component; under a mirroring parent the body turns as the drawn matrix does.
    private static Matrix GetBodyWorld(SceneComponent component)
    {
        var world = component.PhysicsWorldMatrix;
        if (component.SpatialParent == null)
        {
            return world;
        }

        // The mirrors to take back are those the matrix carries, which are not all those of the scale the image is drawn with
        // under an attachment in world space.
        var signs = SpriteCollisionHelper.GetMirrorSigns(component.LocalScale)
            * SpriteCollisionHelper.GetParentMirrorSigns(component);
        var drawnWorld = component.WorldMatrixWithScale;
        if (!SpriteCollisionHelper.TryGetMirroredParentOrientation(component, in drawnWorld, signs.X, signs.Y,
                out var orientation))
        {
            return world;
        }

        orientation.Translation = world.Translation;
        return orientation;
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
    }

    public override BoundingBox GetBoundingBox()
    {
        return TryGetComposedLocalBounds(out var composedBounds)
            ? composedBounds.Transform(WorldMatrixWithScale)
            : GetDefaultBoundingBox();
    }

    /// <summary>The bounds of the parts of the current pose, in the space of this component.</summary>
    internal bool TryGetComposedLocalBounds(out BoundingBox bounds)
    {
        bounds = default;
        return _currentCompositionSampler != null
            && _currentCompositionSampler.RuntimeState.PartCount > 0
            && Animation2dBoundsCalculator.TryCalculateLocalBounds(_currentCompositionSampler.RuntimeState, _spriteDataById, out bounds);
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

        string owner = $"animated sprite component '{Name}'";
        Color = element.ReadOptional("color", owner, token => token.GetColor(), Color);
        SpriteEffect = element.ReadOptionalEnum("sprite_effect", owner, SpriteEffect);

        _animationAssetIds.Clear();
        foreach (var animationNode in element.ReadOptionalList("animations", owner))
        {
            _animationAssetIds.Add(animationNode.GetGuid());
        }
    }

    public List<Guid> AnimationAssetIds => _animationAssetIds;

}