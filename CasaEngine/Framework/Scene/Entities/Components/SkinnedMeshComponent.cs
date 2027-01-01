using CasaEngine.Core.Logging;
using System.ComponentModel;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.RenderGroups;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

[DisplayName("Skinned Mesh")]
public class SkinnedMeshComponent : PrimitiveComponent, IRootMotionDeltaSource, ISkinnedMeshTextureRegionSource
{
    private SkinnedMeshRendererComponent _skinnedMeshRendererComponent;
    private SkinnedMesh _skinnedMesh;
    private SkinnedMeshAnimationRuntime _animationRuntime;
    private SkinnedMeshAnimationRuntime _indexedPoseRuntime;
    private int _indexedPoseVersion;
    private RiggedModelPoseProvider _legacyPoseProvider;

    // ADR-0444: plays the sounds of the animation events this component crosses; null while its clips carry none.
    private AnimationEventSoundPlayer _eventSoundPlayer;
    private SkinnedMeshRenderPose _renderPose;
    private Interpolation.SkinnedFadeRenderState _fadeRenderState;
    private Interpolation.SkinnedFlipbookRenderState _flipbookRenderState;

    // The held images of the drawn step, chosen at the submission and read by the renderer; null where the logic is drawn.
    private int[] _drawnFlipbookImages;
    private SkeletonPoseModel _anchorPose;
    private AnimationState _anchorState;
    private int _anchorGeneration;
    private int _anchorRevision;
    private float _anchorStateTime;
    private Interpolation.RenderInterpolationClock _renderPoseClock;
    private SkinnedMeshComponent _drawnJointXZSource;
    private SkeletonDefinition _drawnJointXZSkeleton;
    private int _drawnJointXZIndex;
    private readonly List<TwoBoneIkConstraint> _twoBoneIkConstraints = new();
    private readonly List<LookAtConstraint> _lookAtConstraints = new();
    private readonly List<BoneRotationConstraint> _boneRotationConstraints = new();
    // The author's choice (saved), and the mode in force, which a root motion bridge can change while the world runs.
    private RootMotionMode _rootMotionMode = RootMotionMode.Observe;
    private RootMotionMode _runningRootMotionMode = RootMotionMode.Observe;
    private SkinningModeSelection _skinningModeSelection = SkinningModeSelection.RiggedModelDefault;
    private FootLockController _footLockController;
    private FootLockContactsProvider _footLockContactsProvider;
    private bool[] _footLockContacts = Array.Empty<bool>();

    // ADR-0037: a SkinnedMesh loaded by asset id is a shared asset, held through a counted handle for as
    // long as this component references it. Given back in ReleaseSkinnedMeshHandle
    // (InitializeWithWorld's reset and Detach). A SkinnedMesh assigned directly by code, without an asset
    // id, has no handle here.
    private AssetHandle<SkinnedMesh> _skinnedMeshHandle;

    // ADR-0649: the cited .textureFlipbooks asset, held while the component is in a world.
    private Guid _textureFlipbooksAssetId;
    private AssetHandle<Animations.TextureFlipbooksAsset> _textureFlipbooksHandle;
    private int _footLockFirstConstraintIndex;
    private float _footLockPendingDeltaSeconds;
    private bool _footLockApplyConstraints = true;
    private float _animationPlaybackSpeed = 1f;
    private int _animationPlayGeneration;
    private float _tintAmount;
    private Vector3 _baseTintColor = Vector3.One;
    private float _baseTintAmount;
    private float _opacity = 1f;
    private float _dissolveAmount;
    private Vector3 _dissolveEdgeColor = Vector3.One;
    private float _dissolveEdgeWidth;
    private float _dissolveNoiseCells = SkinnedDissolve.DefaultNoiseCells;

    // Texture flipbooks (ADR-0450, ADR-0451): definitions and their playing states, one random generator per component, and the
    // model whose meshes the states point at.
    private readonly List<SkinnedMeshTextureFlipbook> _textureFlipbooks = new();
    private readonly List<TextureFlipbookPlayer> _textureFlipbookPlayers = new();
    private int? _textureFlipbookSeed;
    private Random _textureFlipbookRandom = new(Random.Shared.Next());
    private RiggedModel _textureFlipbookBoundModel;

    private Guid _skinnedMeshAssetId = Guid.Empty;
    // Between InitializeWithWorld and Detach, when a chosen asset can be loaded.
    private bool _isInWorld;

    /// <summary>
    /// The skinned mesh asset shown. Set on a component that is in a world, it loads at once (ADR-0533); outside a world it
    /// is loaded during <see cref="InitializeWithWorld"/>. <see cref="Guid.Empty"/> shows nothing.
    /// </summary>
    public Guid SkinnedMeshAssetId
    {
        get => _skinnedMeshAssetId;
        set => SelectSkinnedMeshAsset(value);
    }

    /// <summary>Rendering layer for this component.</summary>
    [Category("Rendering"), DisplayName("Render Layer"), DefaultValue(MeshRenderLayer.Default)]
    public MeshRenderLayer RenderLayer { get; set; }

    /// <summary>Background group priority; ignored for the default layer.</summary>
    [Category("Rendering"), DisplayName("Background Priority"), DefaultValue(0)]
    [Description("Background only. Higher priorities draw later.")]
    public int BackgroundPriority { get; set; }

    public SkinnedMesh SkinnedMesh
    {
        get => _skinnedMesh;
        set
        {
            if (ReferenceEquals(_skinnedMesh, value))
            {
                return;
            }

            InvalidateCameraAnchorPose();
            _skinnedMesh = value;
            EnsureAnimationRuntime();
        }
    }

    /// <summary>
    /// The author's choice of root motion mode: what the inspector shows and the world file keeps. It is not always the mode
    /// in force, which a root motion bridge can change while the world runs: read that one with
    /// <c>((IRootMotionDeltaSource)component).RootMotionMode</c> (<see cref="IRootMotionDeltaSource.RootMotionMode"/>).
    /// Setting this property puts the value in force too (ADR-0524).
    /// </summary>
    public RootMotionMode RootMotionMode
    {
        get => _rootMotionMode;
        set
        {
            _rootMotionMode = value;
            RunRootMotionMode(value);
        }
    }

    RootMotionMode IRootMotionDeltaSource.RootMotionMode
    {
        get => _animationRuntime?.RootMotionMode ?? _runningRootMotionMode;
        set => RunRootMotionMode(value);
    }

    private void RunRootMotionMode(RootMotionMode mode)
    {
        if ((_animationRuntime?.RootMotionMode ?? _runningRootMotionMode) != mode)
        {
            InvalidateCameraAnchorPose();
        }

        _runningRootMotionMode = mode;

        if (_animationRuntime != null)
        {
            _animationRuntime.RootMotionMode = mode;
        }
    }

    [DefaultValue(SkinningModeSelection.RiggedModelDefault)]
    public SkinningModeSelection SkinningModeSelection
    {
        get => _skinningModeSelection;
        set => _skinningModeSelection = value;
    }

    /// <summary>
    /// Optional per-component material override. When null, the renderer draws this
    /// component's meshes with its own default skinned material.
    /// Not serialized; set at runtime/authoring time (e.g. from a sample or tool).
    /// </summary>
    public LitDiffuseMaterial Material { get; set; }

    /// <summary>
    /// Optional lit-pbr material (ADR-0111). When not null the renderer draws this component with the PBR techniques of the
    /// skinning effect and <see cref="Material"/> is ignored: direct lights, received shadows, flat ambient and emissive, no
    /// image-based lighting, no normal map. A null <see cref="LitPbrMaterial.BaseColorTexture"/> takes the texture of the mesh.
    /// Not serialized; set at runtime/authoring time.
    /// </summary>
    public LitPbrMaterial PbrMaterial { get; set; }

    /// <summary>
    /// Colour the final colour of every pixel of this component tends to, by <see cref="TintAmount"/>
    /// (<c>lerp(colour, TintColor, TintAmount)</c>, ADR-0295). Default white. Not serialized, not shown in the editor grid.
    /// </summary>
    [Browsable(false)]
    public Vector3 TintColor { get; set; } = Vector3.One;

    /// <summary>
    /// How far the final colour goes towards <see cref="TintColor"/>, from 0 (no effect, the default) to 1 (the tint colour).
    /// Clamped to [0, 1]. The alpha is not touched. Not serialized, not shown in the editor grid.
    /// </summary>
    [Browsable(false)]
    public float TintAmount
    {
        get => _tintAmount;
        set => _tintAmount = Math.Clamp(value, 0f, 1f);
    }

    /// <summary>
    /// Colour the modulation colour of every pixel of this component tends to, by <see cref="BaseTintAmount"/>, before its product with
    /// the texture: <c>texel * lerp(m, BaseTintColor, BaseTintAmount)</c>, where <c>m</c> is the modulation colour the shader receives
    /// (ADR-0296). A display colour, the same value in every colour pipeline mode. Default white. Components are brought to 0 or more
    /// with no upper bound (a target above 1 brightens the texture); a NaN or infinite component becomes 0. Not serialized, not shown
    /// in the editor grid.
    /// </summary>
    [Browsable(false)]
    public Vector3 BaseTintColor
    {
        get => _baseTintColor;
        set => _baseTintColor = new Vector3(
            NormalizeBaseTintComponent(value.X),
            NormalizeBaseTintComponent(value.Y),
            NormalizeBaseTintComponent(value.Z));
    }

    /// <summary>
    /// How far the modulation colour goes towards <see cref="BaseTintColor"/>, from 0 (no effect, the default) to 1 (the target colour).
    /// Clamped to [0, 1]; a NaN becomes 0. The alpha is not touched. Not serialized, not shown in the editor grid.
    /// </summary>
    [Browsable(false)]
    public float BaseTintAmount
    {
        get => _baseTintAmount;
        set => _baseTintAmount = float.IsNaN(value) ? 0f : Math.Clamp(value, 0f, 1f);
    }

    private static float NormalizeBaseTintComponent(float value)
        => float.IsFinite(value) ? Math.Max(value, 0f) : 0f;

    /// <summary>
    /// When set, the <c>OPAQUE</c> and <c>MASK</c> primitives of this component are drawn in the transparent queue with this blend
    /// mode (ADR-0292 states); a primitive already <c>BLEND</c> in the asset keeps its own mode (ADR-0295). A blended component is
    /// left out of the depth prepass and does not cast shadows. Default null: no effect. Not serialized, not shown in the editor grid.
    /// </summary>
    [Browsable(false)]
    public RiggedMaterialBlendMode? BlendModeOverride
    {
        get => BlendOverride.Mode;
        set => BlendOverride = (value, false);
    }

    internal (RiggedMaterialBlendMode? Mode, bool UseNearestFadedSurface) BlendOverride { get; set; }

    /// <summary>The material values the logic posed, the ones drawn without a render clock (ADR-0378).</summary>
    internal SkinnedMaterialValues LogicMaterialValues => new(
        TintColor, _tintAmount, BlendOverride.Mode, BlendOverride.UseNearestFadedSurface, _opacity, _baseTintColor, _baseTintAmount, BlendLayering,
        Dissolve);

    /// <summary>The dissolve of this component (ADR-0386), as its five properties give it.</summary>
    public SkinnedDissolve Dissolve => new(_dissolveAmount, _dissolveEdgeColor, _dissolveEdgeWidth, _dissolveNoiseCells, DissolveSeed);

    /// <summary>
    /// How much of the body is dissolved, from 0 (nothing, the default) to 1 (the whole body): a value noise fixed to the body, read at the
    /// bind position, rejects the pixels under this amount in every pass that draws the surface (ADR-0386). Clamped to [0, 1]; a NaN
    /// becomes 0. Not serialized, not shown in the editor grid.
    /// </summary>
    [Browsable(false)]
    public float DissolveAmount
    {
        get => _dissolveAmount;
        set => _dissolveAmount = SkinnedDissolve.NormalizeUnit(value);
    }

    /// <summary>
    /// The colour of the edge band of the dissolve, a display colour that replaces the colour of the pixel, neither lit nor tinted
    /// (ADR-0386). Default white. Components are brought to 0 or more with no upper bound; a NaN or infinite component becomes 0. Not
    /// serialized, not shown in the editor grid.
    /// </summary>
    [Browsable(false)]
    public Vector3 DissolveEdgeColor
    {
        get => _dissolveEdgeColor;
        set => _dissolveEdgeColor = SkinnedDissolve.NormalizeColor(value);
    }

    /// <summary>
    /// The width of the edge band, in noise values: the pixels whose noise lies in [amount, amount + width) take the edge colour (ADR-0386).
    /// From 0 (no band, the default) to 1. Clamped to [0, 1]; a NaN becomes 0. Not serialized, not shown in the editor grid.
    /// </summary>
    [Browsable(false)]
    public float DissolveEdgeWidth
    {
        get => _dissolveEdgeWidth;
        set => _dissolveEdgeWidth = SkinnedDissolve.NormalizeUnit(value);
    }

    /// <summary>
    /// The size of the dissolve noise: its number of cells along the largest dimension of the bind box of the model, so the same value gives
    /// the same grain whatever the scale of the model (ADR-0386). Default 8. Not serialized, not shown in the editor grid.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a finite number above 0.</exception>
    [Browsable(false)]
    public float DissolveNoiseCells
    {
        get => _dissolveNoiseCells;
        set
        {
            SkinnedDissolve.ValidateNoiseCells(value);
            _dissolveNoiseCells = value;
        }
    }

    /// <summary>The seed of the dissolve noise: the same seed gives the same dissolve (ADR-0386). Default 0. Not serialized, not shown in the editor grid.</summary>
    [Browsable(false)]
    public uint DissolveSeed { get; set; }

    /// <summary>
    /// Opacity of the blended primitives of this component, from 0 to 1 (default 1). Clamped to [0, 1]. Multiplies the coverage of the
    /// blend, so for the additive and subtractive modes it weights the contribution. Has no effect on an opaque primitive while
    /// <see cref="BlendModeOverride"/> is null. Not serialized, not shown in the editor grid.
    /// </summary>
    [Browsable(false)]
    public float Opacity
    {
        get => _opacity;
        set => _opacity = Math.Clamp(value, 0f, 1f);
    }

    /// <summary>
    /// Which layers of the blended primitives of this component are blended (ADR-0316). <see cref="SkinnedBlendLayering.NearestLayer"/>
    /// writes the depth of the component's blended primitives before their colour, so only the nearest surface is blended: a
    /// translucent model has the same intensity everywhere instead of being stronger where it covers itself. Default
    /// <see cref="SkinnedBlendLayering.AllLayers"/>: no effect. Has no effect on a component without blended primitives. Not
    /// serialized, not shown in the editor grid.
    /// </summary>
    [Browsable(false)]
    public SkinnedBlendLayering BlendLayering { get; set; }

    /// <summary>
    /// The texture flipbooks of this component (ADR-0450, ADR-0425), in declaration order: the index of a flipbook is its
    /// position here. Read from <c>texture_flipbooks</c>; set by code with <see cref="AddTextureFlipbook"/>.
    /// </summary>
    [Browsable(false)]
    public IReadOnlyList<SkinnedMeshTextureFlipbook> TextureFlipbooks => _textureFlipbooks;

    /// <summary>
    /// The <c>.textureFlipbooks</c> asset whose list this component plays (ADR-0649), or empty. The asset is loaded when the
    /// component enters a world: before that, <see cref="TextureFlipbooks"/> is empty. Setting it drops the current list; a
    /// list set by code afterwards lasts for the session, and only the reference is saved.
    /// </summary>
    /// <exception cref="InvalidOperationException">In a world, the asset cannot be loaded; nothing changes.</exception>
    [Browsable(false)]
    public Guid TextureFlipbooksAssetId
    {
        get => _textureFlipbooksAssetId;
        set
        {
            if (value == _textureFlipbooksAssetId)
            {
                return;
            }

            var handle = _isInWorld && value != Guid.Empty ? AcquireTextureFlipbooks(Owner.World.Game.AssetContentManager, value) : null;
            _textureFlipbooksAssetId = value;
            ReleaseTextureFlipbooksHandle();
            ClearTextureFlipbooks();
            if (handle != null)
            {
                TakeTextureFlipbooks(handle);
                BindTextureFlipbooks();
            }
        }
    }

    /// <summary>
    /// Seed of the random generator that draws the holds of the flipbooks of this component (ADR-0451); null (the default)
    /// uses a seed drawn when the component was created. Setting it makes a new generator and draws the hold of every
    /// flipbook again, in declaration order, without changing their frame or time.
    /// </summary>
    [Browsable(false)]
    public int? TextureFlipbookSeed
    {
        get => _textureFlipbookSeed;
        set
        {
            _textureFlipbookSeed = value;
            _textureFlipbookRandom = new Random(value ?? Random.Shared.Next());
            for (int index = 0; index < _textureFlipbookPlayers.Count; index++)
            {
                _textureFlipbookPlayers[index].DrawHold(_textureFlipbookRandom);
            }
        }
    }

    public SkeletonDefinition SkeletonDefinition => _animationRuntime?.SkeletonDefinition ?? SkinnedMesh?.SkeletonDefinition;

    public SkeletonPoseModel CurrentModelPose => _animationRuntime?.ModelPose;

    /// <summary>
    /// Replaces this mesh's local X and Z only at submission, using a joint in its skinned spatial parent's
    /// model space. The caller resolves the joint index on the current skeleton before binding.
    /// </summary>
    public void BindDrawnJointXZ(SkinnedMeshComponent source, int jointIndex)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!IsDrawnJointSpatialParent(source))
        {
            throw new ArgumentException("The joint source must be the mesh's direct, unambiguous spatial parent.", nameof(source));
        }

        var skeleton = source.SkeletonDefinition;
        if (skeleton == null || (uint)jointIndex >= (uint)skeleton.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(jointIndex), jointIndex, "The joint must exist on the source skeleton.");
        }

        _drawnJointXZSource = source;
        _drawnJointXZSkeleton = skeleton;
        _drawnJointXZIndex = jointIndex;
    }

    /// <summary>Restores ordinary mesh placement at submission.</summary>
    public void ClearDrawnJointXZ()
    {
        _drawnJointXZSource = null;
        _drawnJointXZSkeleton = null;
        _drawnJointXZIndex = 0;
    }

    private bool IsDrawnJointSpatialParent(SkinnedMeshComponent source)
    {
        var owner = Owner;
        if (owner == null || source == this)
        {
            return false;
        }

        var parentRoot = owner.Parent?.RootComponent;
        return Parent != null
            ? parentRoot == null && Parent == source && source.Owner == owner
            : owner.RootComponent == this && SpatialParent == source && source.Owner == owner.Parent;
    }

    internal bool CanReadDrawnJoint(int jointIndex)
    {
        var clock = Owner?.RootComponent?.RenderInterpolationClock;
        return GetReadableJointPose(jointIndex) != null
            && (clock?.CaptureSkinnedPosesSynchronously != true || HasRenderPose(clock));
    }

    private SkeletonPoseModel GetReadableJointPose(int jointIndex)
    {
        var pose = CurrentModelPose;
        return pose != null && (uint)jointIndex < (uint)pose.Count
            && ReferenceEquals(_animationRuntime.RiggedModel, SkinnedMesh?.RiggedModel) ? pose : null;
    }

    private bool HasRenderPose(Interpolation.RenderInterpolationClock clock)
        => _renderPose != null && ReferenceEquals(_renderPoseClock, clock);

    /// <summary>
    /// Gets a joint's model-space transform by value, before the inverse bind transform is applied for skinning.
    /// Uses the same pose as the renderer inside the mesh's render scope and the current logic pose outside it.
    /// Returns false if the pose or joint is unavailable.
    /// </summary>
    public bool TryGetDrawnJoint(int jointIndex, out Matrix transform)
    {
        transform = default;
        var logicPose = GetReadableJointPose(jointIndex);
        if (logicPose == null)
        {
            return false;
        }

        var clock = Owner?.RootComponent?.RenderInterpolationClock;
        if (clock?.IsRenderScopeOpen != true)
        {
            transform = logicPose.GetTransform(jointIndex);
            return true;
        }

        if (!clock.CaptureSkinnedPosesSynchronously)
        {
            SyncRenderPose();
        }

        if (!HasRenderPose(clock))
        {
            return false;
        }

        transform = _renderPose.GetDrawnJoint(jointIndex);
        return true;
    }

    /// <summary>
    /// Gets the position of a joint in the world, placed by the mesh's world matrix as the skinned renderer places it, with the
    /// pose of <see cref="TryGetDrawnJoint"/>. Returns false when that pose or the joint is unavailable.
    /// </summary>
    internal bool TryGetDrawnJointPosition(int jointIndex, out Vector3 position)
    {
        if (!TryGetDrawnJoint(jointIndex, out var joint))
        {
            position = default;
            return false;
        }

        position = Vector3.Transform(joint.Translation, WorldMatrixWithScale);
        return true;
    }

    public IReadOnlyList<AnimationClip> AnimationClips => _animationRuntime?.AnimationClips ?? SkinnedMesh?.AnimationClips ?? Array.Empty<AnimationClip>();

    public IReadOnlyList<MorphTarget> MorphTargets => _animationRuntime?.MorphTargets ?? SkinnedMesh?.RiggedModel?.MorphTargets ?? Array.Empty<MorphTarget>();

    public IReadOnlyList<MorphClip> MorphClips => _animationRuntime?.MorphClips ?? SkinnedMesh?.RiggedModel?.MorphClips ?? Array.Empty<MorphClip>();

    public IReadOnlyList<TwoBoneIkConstraint> TwoBoneIkConstraints => _twoBoneIkConstraints;

    /// <summary>The controller attached with <see cref="AttachFootLock"/>, or null.</summary>
    public FootLockController FootLockController => _footLockController;

    /// <summary>
    /// When true (default), the attached foot lock's two-bone IK constraints are solved every
    /// frame. When false, the controller keeps tracking contacts/slide (its state and metrics stay
    /// live, e.g. for an A/B readout) but no constraint is pushed and the slots it owns are cleared.
    /// </summary>
    public bool FootLockApplyConstraints
    {
        get => _footLockApplyConstraints;
        set => _footLockApplyConstraints = value;
    }

    public IReadOnlyList<LookAtConstraint> LookAtConstraints => _lookAtConstraints;

    public IReadOnlyList<BoneRotationConstraint> BoneRotationConstraints => _boneRotationConstraints;

    /// <summary>Current playback time, in seconds, of the current animation state (or graph time when a graph is playing).</summary>
    public float AnimationTimeSeconds => _animationRuntime?.AnimationTimeSeconds ?? 0f;

    /// <summary>
    /// Playback speed of the animations played by this component. The component keeps the value: it applies to every
    /// animation played afterwards, survives <see cref="StopAnimation"/> and the recreation of the animation runtime, and is
    /// copied by the copy constructor. Setting it while an animation plays changes that animation's speed too. Not serialized.
    /// </summary>
    public float AnimationPlaybackSpeed
    {
        get => _animationPlaybackSpeed;
        set
        {
            if (_animationPlaybackSpeed != value)
            {
                _animationPlayGeneration++;
            }

            _animationPlaybackSpeed = value;
            ApplyPlaybackSpeedToRuntime();
        }
    }

    /// <summary>
    /// Index in <see cref="AnimationClips"/> of the clip of the current animation state, or -1 when no clip is current:
    /// nothing played yet, <see cref="StopAnimation"/> called, or an animation graph playing. During a cross-fade, the clip
    /// being faded out is still the current one.
    /// </summary>
    public int CurrentAnimationIndex
    {
        get
        {
            var currentState = _animationRuntime?.AnimationController.CurrentState;
            if (currentState == null)
            {
                return -1;
            }

            var clips = _animationRuntime.AnimationClips;
            for (var clipIndex = 0; clipIndex < clips.Count; clipIndex++)
            {
                if (ReferenceEquals(clips[clipIndex], currentState.Clip))
                {
                    return clipIndex;
                }
            }

            return -1;
        }
    }

    /// <summary>
    /// Counts the calls that took this component's animation over: it rises on each <see cref="PlayAnimation(string, bool)"/>
    /// that finds its clip, <see cref="PlayAnimation(int, bool)"/>, <see cref="CrossFadeToAnimation(int, float, bool)"/>,
    /// <see cref="CrossFadeToAnimation(int, float, AnimationCrossFadeSettings, bool)"/> (the other overloads call these),
    /// <see cref="PlayAnimationGraph"/>, <see cref="StopAnimation"/>, <see cref="PauseAnimation"/> and each change of
    /// <see cref="AnimationPlaybackSpeed"/> to another value. A caller that starts an animation notes the value
    /// after its own call, and any other value later means that another caller took the component. The component keeps the
    /// value across the recreation of its animation runtime. Not serialized, not copied by the copy constructor.
    /// </summary>
    [Browsable(false)]
    public int AnimationPlayGeneration => _animationPlayGeneration;

    /// <summary>
    /// True when the animation started by the last play call is over, so that nothing more of it will play: the current
    /// non-looping clip reached its end and is not being cross-faded out, or no clip or graph plays any more (stopped, or the
    /// runtime was recreated). A paused or looping animation is not over. While a cross-fade is in progress it is not over:
    /// the end reached by the clip being faded out does not count.
    /// </summary>
    internal bool HasAnimationEnded
    {
        get
        {
            var controller = _animationRuntime?.AnimationController;
            if (controller == null || controller.HasAnimationGraph || controller.CurrentState == null)
            {
                return true;
            }

            return controller.TargetState == null && controller.CurrentState.EndReached;
        }
    }

    /// <summary>True while an animation state or graph is playing (not paused, not stopped).</summary>
    public bool IsAnimationPlaying => _animationRuntime?.IsAnimationPlaying == true;

    /// <summary>True while a cross-fade or inertialization transition is in progress.</summary>
    public bool IsAnimationTransitioning => _animationRuntime?.IsAnimationTransitioning == true;

    /// <summary>
    /// Raised when the playback crosses a clip event. Not raised when the world's execution policy forbids game notifications
    /// (<see cref="GameplayExecutionPolicy.RaiseGameplayNotifications"/>); the sound of the event still plays.
    /// </summary>
    public event Action<AnimationEventKeyframe> AnimationEventTriggered;

    /// <summary>
    /// Raised once when the current non-looping animation reaches its end (see <see cref="AnimationController.AnimationFinished"/>).
    /// Not raised when the world's execution policy forbids game notifications (<see cref="GameplayExecutionPolicy.RaiseGameplayNotifications"/>),
    /// as for <see cref="AnimatedSpriteComponent"/>. A handler can start another animation.
    /// </summary>
    public event Action<AnimationClip> AnimationFinished;

    /// <summary>
    /// Raised once per turn of the current looping animation (see <see cref="AnimationController.AnimationLooped"/>), under the
    /// same execution policy rule as <see cref="AnimationFinished"/>.
    /// </summary>
    public event Action<AnimationClip> AnimationLooped;

    public SkinnedMeshComponent()
    {

    }

    public SkinnedMeshComponent(SkinnedMeshComponent other) : base(other)
    {
        _skinnedMeshAssetId = other.SkinnedMeshAssetId;
        RenderLayer = other.RenderLayer;
        BackgroundPriority = other.BackgroundPriority;
        _rootMotionMode = other._rootMotionMode;
        _runningRootMotionMode = other._runningRootMotionMode;
        _skinningModeSelection = other._skinningModeSelection;
        Material = other.Material;
        PbrMaterial = other.PbrMaterial;
        TintColor = other.TintColor;
        _tintAmount = other._tintAmount;
        _baseTintColor = other._baseTintColor;
        _baseTintAmount = other._baseTintAmount;
        BlendOverride = other.BlendOverride;
        _opacity = other._opacity;
        BlendLayering = other.BlendLayering;
        _dissolveAmount = other._dissolveAmount;
        _dissolveEdgeColor = other._dissolveEdgeColor;
        _dissolveEdgeWidth = other._dissolveEdgeWidth;
        _dissolveNoiseCells = other._dissolveNoiseCells;
        DissolveSeed = other.DissolveSeed;
        _animationPlaybackSpeed = other._animationPlaybackSpeed;
        TextureFlipbookSeed = other._textureFlipbookSeed;
        // A copy of a component that cites an asset takes the reference, not a second list (ADR-0649).
        _textureFlipbooksAssetId = other._textureFlipbooksAssetId;
        for (var flipbookIndex = 0; _textureFlipbooksAssetId == Guid.Empty && flipbookIndex < other._textureFlipbooks.Count; flipbookIndex++)
        {
            AddTextureFlipbook(other._textureFlipbooks[flipbookIndex]);
        }

        for (var constraintIndex = 0; constraintIndex < other._twoBoneIkConstraints.Count; constraintIndex++)
        {
            _twoBoneIkConstraints.Add(other._twoBoneIkConstraints[constraintIndex]);
        }

        for (var constraintIndex = 0; constraintIndex < other._lookAtConstraints.Count; constraintIndex++)
        {
            _lookAtConstraints.Add(other._lookAtConstraints[constraintIndex]);
        }

        for (var constraintIndex = 0; constraintIndex < other._boneRotationConstraints.Count; constraintIndex++)
        {
            _boneRotationConstraints.Add(other._boneRotationConstraints[constraintIndex]);
        }

        // The copy still carries the original owner until it is attached.
        _skinnedMesh = other.SkinnedMesh;
        EnsureAnimationRuntime(registerSynchronousPose: false);
    }

    /// <summary>
    /// Takes the current instance of the skinned mesh again (ADR-0515); the clip that was current starts over, paused if it was
    /// not playing. An animation graph is not restarted.
    /// </summary>
    internal void ReloadSkinnedMesh()
    {
        int index = CurrentAnimationIndex;
        string clipName = index >= 0 ? _animationRuntime.AnimationClips[index].Name : null;
        bool loop = _animationRuntime?.AnimationController.CurrentState?.Loop ?? true;
        bool playing = IsAnimationPlaying;

        DisableConstraintsOfMissingJoints(Owner.World.Game.AssetContentManager);
        InitializeWithWorld(Owner.World);

        if (clipName != null && PlayAnimation(clipName, loop) && !playing)
        {
            PauseAnimation();
        }
    }

    /// <summary>Forgets the skinned mesh and its animation, when it could not take a reloaded one (ADR-0515).</summary>
    internal void DropSkinnedMesh()
    {
        ClearDrawnJointXZ();
        ReleaseAnimationRuntime();
        ReleaseSkinnedMeshHandle();
        SkinnedMesh = null;
    }

    // A reloaded skeleton may be shorter: a constraint on a joint it lacks would throw at every pose.
    private void DisableConstraintsOfMissingJoints(Assets.AssetContentManager assetContentManager)
    {
        if (SkinnedMeshAssetId == Guid.Empty)
        {
            return;
        }

        using var mesh = assetContentManager.Acquire<SkinnedMesh>(SkinnedMeshAssetId);
        mesh.Asset.Initialize(assetContentManager);
        DisableConstraintsOfMissingJoints(mesh.Asset);
    }

    private void DisableConstraintsOfMissingJoints(SkinnedMesh mesh)
    {
        if (mesh.SkeletonDefinition is not { } skeleton)
        {
            return;
        }

        int count = skeleton.Count;
        for (var index = 0; index < _twoBoneIkConstraints.Count; index++)
        {
            var constraint = _twoBoneIkConstraints[index];
            if (constraint.Enabled
                && (constraint.RootJointIndex >= count || constraint.MidJointIndex >= count || constraint.EndJointIndex >= count))
            {
                _twoBoneIkConstraints[index] = constraint with { Enabled = false };
                LogDisabledConstraint("two bone IK", index, count);
            }
        }

        for (var index = 0; index < _lookAtConstraints.Count; index++)
        {
            var constraint = _lookAtConstraints[index];
            if (constraint.Enabled && constraint.JointIndex >= count)
            {
                _lookAtConstraints[index] = constraint with { Enabled = false };
                LogDisabledConstraint("look at", index, count);
            }
        }

        for (var index = 0; index < _boneRotationConstraints.Count; index++)
        {
            var constraint = _boneRotationConstraints[index];
            if (constraint.Enabled && constraint.JointIndex >= count)
            {
                _boneRotationConstraints[index] = constraint with { Enabled = false };
                LogDisabledConstraint("bone rotation", index, count);
            }
        }
    }

    private void LogDisabledConstraint(string kind, int index, int jointCount)
        => Logs.WriteError($"[SkinnedMeshComponent] '{Name}': {kind} constraint {index} is disabled, the new skeleton has {jointCount} joints.");

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        _skinnedMeshRendererComponent = Owner.World.Game.GetGameComponent<SkinnedMeshRendererComponent>();

        ReleaseSkinnedMeshHandle();
        _isInWorld = true;

        if (SkinnedMeshAssetId != Guid.Empty)
        {
            _skinnedMeshHandle = world.Game.AssetContentManager.Acquire<SkinnedMesh>(SkinnedMeshAssetId);
            SkinnedMesh = _skinnedMeshHandle.Asset;
            SkinnedMesh?.Initialize(Owner.World.Game.AssetContentManager);
        }

        // Only at the first entry: a component that enters again, as a model reload does, keeps its list and its playing
        // states (ADR-0648), and a list set by code before the entry stays (ADR-0649).
        if (_textureFlipbooksAssetId != Guid.Empty && _textureFlipbooksHandle == null && _textureFlipbooks.Count == 0)
        {
            TakeTextureFlipbooks(AcquireTextureFlipbooks(world.Game.AssetContentManager, _textureFlipbooksAssetId));
        }

        EnsureAnimationRuntime();

        // The children enter after the pose exists: a bone attachment under this mesh reads its bone at its entry (ADR-0413).
        base.InitializeWithWorld(world);

        PrepareSkinnedMesh(world);
    }

    // What the mesh just taken needs before it is updated and drawn.
    private void PrepareSkinnedMesh(CasaEngine.Framework.Scene.World.World world)
    {
        EnsureAnimationRuntime();
        _eventSoundPlayer?.Preload(world?.Game?.AudioSystemComponent?.Service);
        RegisterSynchronousRenderPose();
        BindTextureFlipbooks();
    }

    /// <summary>Why the last asset set on a component in a world was not taken (ADR-0533), or null when it was.</summary>
    [Browsable(false)]
    public string AssetRefusal { get; private set; }

    private void SelectSkinnedMeshAsset(Guid skinnedMeshAssetId)
    {
        if (skinnedMeshAssetId == _skinnedMeshAssetId)
        {
            return;
        }

        AssetRefusal = null;

        if (!_isInWorld)
        {
            _skinnedMeshAssetId = skinnedMeshAssetId;
            return;
        }

        if (skinnedMeshAssetId == Guid.Empty)
        {
            _skinnedMeshAssetId = skinnedMeshAssetId;
            DropSkinnedMesh();
            IsBoundingBoxDirty = true;
            return;
        }

        var world = Owner.World;
        var assetContentManager = world.Game.AssetContentManager;
        // Refused before it is loaded: an asset read as another type would stay in the cache under that type.
        var assetInfo = assetContentManager.FindAssetInfo(skinnedMeshAssetId);
        if (assetInfo != null && assetInfo.FileName?.EndsWith(Constants.FileNameExtensions.Model, StringComparison.OrdinalIgnoreCase) != true)
        {
            AssetRefusal = $"'{assetInfo.FileName}' is not a {Constants.FileNameExtensions.Model} asset";
            Logs.WriteError($"[SkinnedMeshComponent] '{Name}': {AssetRefusal}, the current skinned mesh is kept.");
            return;
        }

        AssetHandle<SkinnedMesh> handle = null;
        try
        {
            handle = assetContentManager.Acquire<SkinnedMesh>(skinnedMeshAssetId);
            handle.Asset.Initialize(assetContentManager);
            // Entering a world refuses such a model, so a component cannot be left holding it.
            var missingTexture = FindMissingFlipbookTexture(handle.Asset.RiggedModel, OwnTextureFlipbooks());
            if (missingTexture != null)
            {
                throw new InvalidDataException($"the texture flipbook of texture '{missingTexture}' names no mesh of the model");
            }
        }
        catch (Exception exception)
        {
            handle?.Dispose();
            AssetRefusal = $"the skinned mesh '{assetInfo?.FileName}' ({skinnedMeshAssetId}) cannot be used: {exception.Message}";
            Logs.WriteError($"[SkinnedMeshComponent] '{Name}': {AssetRefusal}. The current one is kept.");
            return;
        }

        _skinnedMeshAssetId = skinnedMeshAssetId;
        DisableConstraintsOfMissingJoints(handle.Asset);
        ClearDrawnJointXZ();
        ReleaseAnimationRuntime();
        var previous = _skinnedMeshHandle;
        _skinnedMeshHandle = handle;
        SkinnedMesh = handle.Asset;
        previous?.Dispose();
        PrepareSkinnedMesh(world);
        IsBoundingBoxDirty = true;
    }

    /// <summary>The voices of event sounds that follow a bone stop following it, and keep playing where they are (ADR-0444).</summary>
    protected override void OnDisable()
    {
        _eventSoundPlayer?.StopFollowing();
        base.OnDisable();
    }

    /// <summary>
    /// Gives back the hold on <see cref="SkinnedMesh"/>, if one was taken by <see cref="InitializeWithWorld"/> (ADR-0037),
    /// and the animation runtime (its morph vertex buffers and the subscriptions to its events); a re-entry builds it again.
    /// </summary>
    public override void Detach()
    {
        _isInWorld = false;
        ClearDrawnJointXZ();
        DetachFadeRendering();
        DetachFlipbookRendering();
        if (_textureFlipbooksHandle != null)
        {
            ReleaseTextureFlipbooksHandle();
            ClearTextureFlipbooks();
        }

        ReleaseSkinnedMeshHandle();
        ReleaseAnimationRuntime();
        base.Detach();
    }

    // Deferred clocks sync on update and draw; synchronous clocks sync only when the root seeds its snapshots.
    private void SyncRenderPose()
    {
        var clock = Owner?.RootComponent?.RenderInterpolationClock;
        if (ReferenceEquals(clock, _renderPoseClock)
            && (_renderPose == null ? clock == null || _animationRuntime == null : ReferenceEquals(_renderPose.Runtime, _animationRuntime)))
        {
            return;
        }

        ReleaseRenderPose();
        if (clock == null || _animationRuntime == null)
        {
            return;
        }

        _renderPose = new SkinnedMeshRenderPose(_animationRuntime, clock, this);
        _renderPoseClock = clock;
        clock.Attach(_renderPose);
    }

    /// <summary>
    /// Gives this mesh its render pose now when its root is on a clock and it has none yet, with the pose and the material values
    /// it has at this instant as the state before the step: what a writer changes next, in the same step, is drawn with that
    /// step (ADR-0463). A deferred pose would else take the changed values as its first state. A pose already there is left alone.
    /// </summary>
    internal void StartRenderPose()
    {
        if (Owner?.RootComponent?.RenderInterpolationClock is not { CaptureSkinnedPosesSynchronously: false })
        {
            return;
        }

        EnsureAnimationRuntime();
        SkinnedMeshRenderPose before = _renderPose;
        SyncRenderPose();
        if (!ReferenceEquals(before, _renderPose))
        {
            _renderPose?.ApplyPendingCapture();
        }
    }

    /// <summary>
    /// Draws the opacity and the blending of this mesh with the steps of <paramref name="clock"/>, and nothing else (ADR-0463).
    /// Returns false, and changes nothing, when they already are drawn on a clock.
    /// </summary>
    internal bool TryAttachFadeRendering(Interpolation.RenderInterpolationClock clock)
    {
        if (_fadeRenderState != null || Owner?.RootComponent?.RenderInterpolationClock != null)
        {
            return false;
        }

        _fadeRenderState = new Interpolation.SkinnedFadeRenderState(this, clock);
        clock.Attach(_fadeRenderState);
        return true;
    }

    /// <summary>Ends <see cref="TryAttachFadeRendering"/>: the opacity and the blending are drawn as those of the rest of the mesh.</summary>
    internal void DetachFadeRendering()
    {
        _fadeRenderState?.Clock.Detach(_fadeRenderState);
        _fadeRenderState = null;
    }

    /// <summary>
    /// Draws the held flipbook images of this mesh with the steps of <paramref name="clock"/>, and nothing else (ADR-0648).
    /// Returns false, and changes nothing, when they already are drawn on a clock.
    /// </summary>
    internal bool TryAttachFlipbookRendering(Interpolation.RenderInterpolationClock clock)
    {
        if (_flipbookRenderState != null || Owner?.RootComponent?.RenderInterpolationClock != null)
        {
            return false;
        }

        _flipbookRenderState = new Interpolation.SkinnedFlipbookRenderState(this, clock);
        clock.Attach(_flipbookRenderState);
        return true;
    }

    /// <summary>Ends <see cref="TryAttachFlipbookRendering"/>.</summary>
    internal void DetachFlipbookRendering()
    {
        _flipbookRenderState?.Clock.Detach(_flipbookRenderState);
        _flipbookRenderState = null;
        _drawnFlipbookImages = null;
    }

    /// <summary>The render pose was cut with its root (ADR-0379): its values are drawn, the ones of a fade included.</summary>
    internal void HandFadeOverToRenderPose()
    {
        if (_fadeRenderState != null)
        {
            _fadeRenderState.IsHandedOver = true;
        }

        if (_flipbookRenderState != null)
        {
            _flipbookRenderState.IsHandedOver = true;
        }
    }

    private void RegisterSynchronousRenderPose()
    {
        var root = Owner?.RootComponent;
        var clock = root?.RenderInterpolationClock;
        if (clock?.CaptureSkinnedPosesSynchronously == true && _animationRuntime != null
            && (!ReferenceEquals(clock, _renderPoseClock) || !ReferenceEquals(_renderPose?.Runtime, _animationRuntime)))
        {
            // The new skeleton has no past pose: start at a matching placement for the entire entity.
            root.ResetInterpolationState();
        }
    }

    internal void ReleaseSynchronousRenderPose()
    {
        if (_renderPoseClock?.CaptureSkinnedPosesSynchronously == true)
        {
            ReleaseRenderPose();
        }
    }

    private void ReleaseRenderPose()
    {
        if (_renderPose != null)
        {
            _renderPoseClock?.Detach(_renderPose);
        }

        _renderPose = null;
        _renderPoseClock = null;
    }

    private void ReleaseSkinnedMeshHandle()
    {
        _skinnedMeshHandle?.Dispose();
        _skinnedMeshHandle = null;
    }

    public override SkinnedMeshComponent Clone()
    {
        return new SkinnedMeshComponent(this);
    }

    public override void Update(float elapsedTime)
    {
        EnsureAnimationRuntime();
        // Consumed (and zeroed) by the foot-lock update inside the pose post-processing of this
        // runtime update; any extra pose refresh in the same frame (PlayAnimation, SeekAnimation...)
        // therefore advances the lock blends by 0 s.
        _footLockPendingDeltaSeconds = elapsedTime;
        _animationRuntime?.Update(elapsedTime);
        if (Owner?.RootComponent?.RenderInterpolationClock?.CaptureSkinnedPosesSynchronously != true)
        {
            SyncRenderPose();
        }

        // After the pose of this update is refreshed: a sound on a bone starts where this update put the bone (ADR-0444).
        _eventSoundPlayer?.Flush(this);
        MarkBoundingBoxDirtyWhenPoseChanged();
        BindTextureFlipbooks();
        AdvanceTextureFlipbooks(elapsedTime);

        base.Update(elapsedTime);
    }

    public override void Draw(float elapsedTime)
    {
        // The child components (a model under a bone attachment, ADR-0426) are drawn like those of any scene component.
        base.Draw(elapsedTime);
        Submit(shadowCasterOnly: false);
    }

    // Like Draw, this visits the children first (ADR-0426).
    internal override void SubmitShadowCasters()
    {
        base.SubmitShadowCasters();

        if (CastShadows && RenderLayer != MeshRenderLayer.Background)
        {
            Submit(shadowCasterOnly: true);
        }
    }

    // The colour submission and the shadow-only one share the pose and the values they read.
    private void Submit(bool shadowCasterOnly)
    {
        if (SkinnedMesh?.RiggedModel == null || _skinnedMeshRendererComponent == null)
        {
            return;
        }

        var clock = Owner?.RootComponent?.RenderInterpolationClock;
        bool synchronous = clock?.CaptureSkinnedPosesSynchronously == true;
        if (!synchronous)
        {
            SyncRenderPose();
        }

        ISkinnedMeshPoseProvider poseProvider = _renderPose != null && ReferenceEquals(_renderPoseClock, clock)
            && ReferenceEquals(_renderPose.Runtime.RiggedModel, SkinnedMesh.RiggedModel) ? _renderPose : null;
        if (poseProvider == null && synchronous && clock.IsRenderScopeOpen)
        {
            // A logic palette cannot be paired with the root's historical transform.
            return;
        }

        // On a render clock the material values are those of the drawn step, captured with the pose (ADR-0378).
        SkinnedMaterialValues values = poseProvider != null && _renderPose.TryGetDrawnMaterialValues(out SkinnedMaterialValues drawn)
            ? drawn
            : LogicMaterialValues;
        if (_fadeRenderState != null)
        {
            values = _fadeRenderState.Apply(in values);
        }

        // The held flipbook images follow the same step (ADR-0648); the shadow reads the same ones.
        _drawnFlipbookImages = _flipbookRenderState?.Drawn() ?? (poseProvider != null ? _renderPose.GetDrawnFlipbookImages() : null);
        poseProvider ??= GetPoseProvider(SkinnedMesh.RiggedModel);
        // Both paths cut the shadow with the frame the flipbooks show (ADR-0462).
        ISkinnedMeshTextureRegionSource textureRegions = _textureFlipbookPlayers.Count > 0 ? this : null;
        if (shadowCasterOnly)
        {
            _skinnedMeshRendererComponent.AddShadowCaster(
                SkinnedMesh.RiggedModel,
                GetSubmissionWorldMatrix(),
                poseProvider,
                SkinningModeSelection,
                Material,
                PbrMaterial,
                values.BlendModeOverride,
                values.Opacity,
                values.Dissolve,
                textureRegions);
            return;
        }

        // The tint of the render group comes after the base tint of the component (ADR-0436 D3).
        RenderGroupTint groupTint = Owner?.World?.RuntimeSystems.RenderGroups.GetDrawnTint(Owner) ?? RenderGroupTint.None;
        if (!groupTint.IsNone)
        {
            RenderGroupTint tint = new RenderGroupTint(values.BaseTintColor, values.BaseTintAmount).Then(groupTint);
            values = values with { BaseTintColor = tint.Color, BaseTintAmount = tint.Amount };
        }

        _skinnedMeshRendererComponent.AddMesh(
            SkinnedMesh.RiggedModel,
            GetSubmissionWorldMatrix(),
            poseProvider,
            SkinningModeSelection,
            CastShadows,
            ReceiveShadows,
            Material,
            PbrMaterial,
            values.TintColor,
            values.TintAmount,
            values.BlendModeOverride,
            values.Opacity,
            values.BaseTintColor,
            values.BaseTintAmount,
            values.BlendLayering,
            values.UseNearestFadedSurface,
            RenderLayer,
            BackgroundPriority,
            values.Dissolve,
            GetCameraOcclusion(),
            Owner?.CameraOccluder,
            textureRegions,
            Lighting);
    }

    private Matrix GetSubmissionWorldMatrix()
    {
        var source = _drawnJointXZSource;
        if (source == null || !IsDrawnJointSpatialParent(source)
            || source.Owner.RootComponent?.RenderInterpolationClock is not { IsEnabled: true, IsRenderScopeOpen: true }
            || !ReferenceEquals(_drawnJointXZSkeleton, source.SkeletonDefinition)
            || !source.TryGetDrawnJoint(_drawnJointXZIndex, out var joint))
        {
            return WorldMatrixWithScale;
        }

        var local = GetLocalMatrixWithScale();
        local.M41 = joint.M41;
        local.M43 = joint.M43;
        return ComposeWorldMatrixWithScale(local);
    }

    /// <summary>
    /// The world bounds of the mesh in its current pose: the skinning boxes of each mesh moved by the skinning palette
    /// (<see cref="SkinnedMeshBounds"/>), or its bind-space extent for a mesh without vertices.
    /// </summary>
    public override BoundingBox GetBoundingBox()
    {
        var riggedModel = SkinnedMesh?.RiggedModel;
        if (riggedModel?.Meshes != null)
        {
            bool hasBounds = false;
            BoundingBox bounds = default;
            var poseProvider = GetPoseProvider(riggedModel);
            var palette = poseProvider?.SkinningPalette;

            for (var meshIndex = 0; meshIndex < riggedModel.Meshes.Length; meshIndex++)
            {
                var mesh = riggedModel.Meshes[meshIndex];
                var meshNodeTransform = poseProvider?.GetMeshNodeTransform(mesh) ?? riggedModel.GetMeshNodeTransform(mesh);
                var meshWorld = WorldMatrixWithScale * meshNodeTransform;
                var jointBoxes = riggedModel.GetSkinnedJointBoxes(meshIndex);
                if (jointBoxes != null && jointBoxes.Length > 0)
                {
                    SkinnedMeshBounds.Expand(jointBoxes, palette, meshWorld, ref bounds, ref hasBounds);
                    continue;
                }

                var meshBounds = new BoundingBox(mesh.Min, mesh.Max).Transform(meshWorld);

                if (!hasBounds)
                {
                    bounds = meshBounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.ExpandBy(meshBounds);
                }
            }

            if (hasBounds)
            {
                return bounds;
            }
        }

        return base.GetBoundingBox();
    }

    /// <summary>
    /// The distance at which <paramref name="ray"/> meets the mesh in its pose, by its joint boxes
    /// (<see cref="SkinnedMeshBounds.Intersect"/>); null when it misses, or when no mesh is loaded.
    /// </summary>
    internal float? IntersectDrawnBounds(in Ray ray)
    {
        var riggedModel = SkinnedMesh?.RiggedModel;
        if (riggedModel?.Meshes == null)
        {
            return null;
        }

        var poseProvider = GetPoseProvider(riggedModel);
        var palette = poseProvider?.SkinningPalette;
        float nearest = float.MaxValue;
        for (var meshIndex = 0; meshIndex < riggedModel.Meshes.Length; meshIndex++)
        {
            var mesh = riggedModel.Meshes[meshIndex];
            var meshWorld = WorldMatrixWithScale * (poseProvider?.GetMeshNodeTransform(mesh) ?? riggedModel.GetMeshNodeTransform(mesh));
            var jointBoxes = riggedModel.GetSkinnedJointBoxes(meshIndex);
            if (jointBoxes != null && jointBoxes.Length > 0)
            {
                SkinnedMeshBounds.Intersect(jointBoxes, palette, meshWorld, in ray, ref nearest);
                continue;
            }

            var box = new BoundingBox(mesh.Min, mesh.Max).Transform(meshWorld);
            if (box.Contains(ray.Position) == ContainmentType.Disjoint && ray.Intersects(box) is { } distance && distance < nearest)
            {
                nearest = distance;
            }
        }

        return nearest < float.MaxValue ? nearest : null;
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        RenderLayer = MeshRenderLayerJson.ReadLayer(element, nameof(SkinnedMeshComponent));
        BackgroundPriority = MeshRenderLayerJson.ReadPriority(element, nameof(SkinnedMeshComponent));

        if (element.ContainsKey("skinned_mesh_id"))
        {
            SkinnedMeshAssetId = element["skinned_mesh_id"].GetGuid();
        }

        if (element.ContainsKey("skinning_mode_selection"))
        {
            var skinningModeSelection = element["skinning_mode_selection"];
            if (skinningModeSelection != null)
            {
                if (skinningModeSelection.Type == JTokenType.Integer)
                {
                    var selectionValue = skinningModeSelection.Value<int>();
                    if (Enum.IsDefined(typeof(SkinningModeSelection), selectionValue))
                    {
                        SkinningModeSelection = (SkinningModeSelection)selectionValue;
                    }
                }
                else if (Enum.TryParse<SkinningModeSelection>(skinningModeSelection.ToString(), true, out var parsedSelection))
                {
                    SkinningModeSelection = parsedSelection;
                }
            }
        }

        if (element.ContainsKey("root_motion_mode"))
        {
            RootMotionMode = ReadRootMotionMode(element["root_motion_mode"]);
        }

        SkinnedMeshTextureFlipbookJsonSerializer.Load(this, element);
    }

    private static RootMotionMode ReadRootMotionMode(JToken token)
    {
        if (token.Type == JTokenType.String)
        {
            var name = token.Value<string>();
            foreach (var candidate in Enum.GetValues<RootMotionMode>())
            {
                if (string.Equals(candidate.ToString(), name, StringComparison.Ordinal))
                {
                    return candidate;
                }
            }
        }

        throw new InvalidDataException(
            $"{nameof(SkinnedMeshComponent)}: 'root_motion_mode' must be one of {string.Join(", ", Enum.GetNames<RootMotionMode>())}, not '{token}'.");
    }

    /// <summary>
    /// Adds a texture flipbook and returns its index. It plays at once when <see cref="SkinnedMeshTextureFlipbook.AutoStart"/>
    /// is true, from its first frame, with a hold drawn from the generator of this component. Its texture name is checked
    /// against the meshes of the model when the model is bound (initialization, or the next update).
    /// </summary>
    public int AddTextureFlipbook(SkinnedMeshTextureFlipbook flipbook)
    {
        ArgumentNullException.ThrowIfNull(flipbook);

        var player = new TextureFlipbookPlayer(flipbook);
        player.Restart(_textureFlipbookRandom);
        _textureFlipbooks.Add(flipbook);
        _textureFlipbookPlayers.Add(player);
        _textureFlipbookBoundModel = null;
        TextureFlipbookListVersion++;
        return _textureFlipbooks.Count - 1;
    }

    /// <summary>
    /// Replaces the whole list of texture flipbooks and binds it to the meshes of the model at once, so a world that is not
    /// updated shows it (ADR-0648). Every playing state starts over and no image is held.
    /// </summary>
    /// <exception cref="ArgumentException">A flipbook names a texture the model does not have; nothing changes.</exception>
    public void SetTextureFlipbooks(IReadOnlyList<SkinnedMeshTextureFlipbook> flipbooks)
    {
        ArgumentNullException.ThrowIfNull(flipbooks);

        // A copy: the argument may be the list of this component, which is cleared below.
        var replacement = new SkinnedMeshTextureFlipbook[flipbooks.Count];
        for (int index = 0; index < replacement.Length; index++)
        {
            replacement[index] = flipbooks[index] ?? throw new ArgumentException($"Flipbook {index} is null.", nameof(flipbooks));
        }

        var missingTexture = FindMissingFlipbookTexture(SkinnedMesh?.RiggedModel, replacement);
        if (missingTexture != null)
        {
            throw new ArgumentException(
                $"Skinned mesh component '{Name}' of entity '{Owner?.Name}': the texture flipbook of texture '{missingTexture}' names no mesh of the model.",
                nameof(flipbooks));
        }

        ClearTextureFlipbooks();
        for (int index = 0; index < replacement.Length; index++)
        {
            AddTextureFlipbook(replacement[index]);
        }

        BindTextureFlipbooks();
    }

    /// <summary>Removes every texture flipbook of this component.</summary>
    public void ClearTextureFlipbooks()
    {
        _textureFlipbooks.Clear();
        _textureFlipbookPlayers.Clear();
        _textureFlipbookBoundModel = null;
        TextureFlipbookListVersion++;
        _drawnFlipbookImages = null;
    }

    /// <summary>Changes each time the list of flipbooks changes, so that images kept by step are not applied to another list.</summary>
    internal int TextureFlipbookListVersion { get; private set; }

    /// <summary>Writes the image each flipbook holds (-1 for none) into <paramref name="destination"/>.</summary>
    internal void CopyHeldTextureFlipbookImages(int[] destination)
    {
        for (int index = 0; index < destination.Length; index++)
        {
            destination[index] = _textureFlipbookPlayers[index].HeldImage;
        }
    }

    /// <summary>The index of the first flipbook of <paramref name="textureName"/> (ordinal), or -1.</summary>
    public int FindTextureFlipbook(string textureName)
    {
        for (int index = 0; index < _textureFlipbooks.Count; index++)
        {
            if (string.Equals(_textureFlipbooks[index].TextureName, textureName, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// Shows the image named <paramref name="imageName"/> of the flipbook at <paramref name="index"/> and holds it over the
    /// sequence, which neither advances nor draws a hold, until <see cref="PlayTextureFlipbook"/> or
    /// <see cref="RestartTextureFlipbook"/> (ADR-0648).
    /// </summary>
    /// <exception cref="ArgumentException">The flipbook has no image of this name; the shown image does not change.</exception>
    public void ShowTextureFlipbookImage(int index, string imageName)
    {
        var player = GetTextureFlipbookPlayer(index);
        int image = player.Definition.FindImage(imageName);
        if (image < 0)
        {
            var names = new string[player.Definition.Images.Count];
            for (int known = 0; known < names.Length; known++)
            {
                names[known] = player.Definition.Images[known].Name;
            }

            throw new ArgumentException(
                $"Skinned mesh component '{Name}' of entity '{Owner?.Name}': the texture flipbook of texture '{player.Definition.TextureName}' has no image named '{imageName}' (its images: {string.Join(", ", names)}).",
                nameof(imageName));
        }

        player.HeldImage = image;
    }

    /// <summary>The name of the image held by the flipbook at <paramref name="index"/>, or null.</summary>
    public string GetTextureFlipbookImage(int index)
    {
        var player = GetTextureFlipbookPlayer(index);
        return player.HeldImage < 0 ? null : player.Definition.Images[player.HeldImage].Name;
    }

    /// <summary>
    /// Removes the held image and starts, or resumes from its current frame, the sequence of the flipbook at
    /// <paramref name="index"/>.
    /// </summary>
    public void PlayTextureFlipbook(int index)
    {
        var player = GetTextureFlipbookPlayer(index);
        player.HeldImage = -1;
        if (!player.IsPlaying && player.Definition.Mode == TextureFlipbookMode.Once
            && player.TimeSeconds >= player.Definition.FramesSeconds)
        {
            // A finished Once flipbook plays again from its start.
            player.Restart(_textureFlipbookRandom);
        }

        player.IsPlaying = true;
    }

    /// <summary>Stops the sequence of the flipbook at <paramref name="index"/> on its current frame; a held image stays.</summary>
    public void StopTextureFlipbook(int index)
    {
        GetTextureFlipbookPlayer(index).IsPlaying = false;
    }

    /// <summary>
    /// Removes the held image and brings the flipbook at <paramref name="index"/> back to its first frame, with a time of 0
    /// and a new hold. Whether its sequence plays does not change.
    /// </summary>
    public void RestartTextureFlipbook(int index)
    {
        var player = GetTextureFlipbookPlayer(index);
        player.HeldImage = -1;
        player.Restart(_textureFlipbookRandom);
    }

    /// <summary>The index of the frame of the sequence of the flipbook at <paramref name="index"/>, -1 when it has no frame.</summary>
    public int GetTextureFlipbookFrame(int index) => GetTextureFlipbookPlayer(index).Frame;

    /// <summary>True while the sequence of the flipbook at <paramref name="index"/> advances; false while an image is held.</summary>
    public bool IsTextureFlipbookPlaying(int index)
    {
        var player = GetTextureFlipbookPlayer(index);
        return player.IsPlaying && player.HeldImage < 0;
    }

    /// <summary>The hold drawn for the current cycle of the flipbook at <paramref name="index"/>, in seconds.</summary>
    public double GetTextureFlipbookHoldSeconds(int index) => GetTextureFlipbookPlayer(index).HoldSeconds;

    private TextureFlipbookPlayer GetTextureFlipbookPlayer(int index)
    {
        if ((uint)index >= (uint)_textureFlipbookPlayers.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"The component has {_textureFlipbookPlayers.Count} texture flipbooks.");
        }

        return _textureFlipbookPlayers[index];
    }

    private void AdvanceTextureFlipbooks(float elapsedTime)
    {
        for (int index = 0; index < _textureFlipbookPlayers.Count; index++)
        {
            _textureFlipbookPlayers[index].Advance(elapsedTime, _textureFlipbookRandom);
        }
    }

    /// <summary>
    /// Points every flipbook at the meshes of the current model whose texture name is its own, once per model. A flipbook
    /// whose texture names no mesh throws an <see cref="InvalidDataException"/>, once: the model stays bound, the flipbook
    /// keeps no mesh.
    /// </summary>
    private void BindTextureFlipbooks()
    {
        var riggedModel = SkinnedMesh?.RiggedModel;
        if (_textureFlipbookPlayers.Count == 0 || ReferenceEquals(riggedModel, _textureFlipbookBoundModel))
        {
            return;
        }

        _textureFlipbookBoundModel = riggedModel;
        var meshes = riggedModel?.Meshes ?? Array.Empty<RiggedModel.RiggedModelMesh>();
        string missingTexture = null;
        bool hasAssetFlipbook = false;
        bool assetTextureFound = false;
        for (int index = 0; index < _textureFlipbookPlayers.Count; index++)
        {
            var player = _textureFlipbookPlayers[index];
            var matches = new List<RiggedModel.RiggedModelMesh>();
            for (int meshIndex = 0; meshIndex < meshes.Length; meshIndex++)
            {
                if (string.Equals(meshes[meshIndex].TextureName, player.Definition.TextureName, StringComparison.Ordinal))
                {
                    matches.Add(meshes[meshIndex]);
                }
            }

            player.Meshes = matches.ToArray();
            if (player.FromAsset)
            {
                // A texture of a shared asset that this model lacks shows nothing on it (ADR-0649).
                hasAssetFlipbook = true;
                assetTextureFound |= matches.Count > 0;
            }
            else if (riggedModel != null && matches.Count == 0)
            {
                missingTexture ??= player.Definition.TextureName;
            }
        }

        if (riggedModel != null && hasAssetFlipbook && !assetTextureFound)
        {
            Logs.WriteWarning(
                $"[SkinnedMeshComponent] '{Name}' of entity '{Owner?.Name}': the model has none of the textures of the texture flipbooks asset '{_textureFlipbooksHandle?.Asset.Name}' ({_textureFlipbooksAssetId}).");
        }

        if (missingTexture != null)
        {
            throw new InvalidDataException(
                $"Skinned mesh component '{Name}' of entity '{Owner?.Name}': the texture flipbook of texture '{missingTexture}' names no mesh of the model (a mesh's TextureName is its material name, or its mesh name when the material has none).");
        }
    }

    // The flipbooks this component must find in its model: those of a shared asset may name a texture it lacks (ADR-0649).
    private IReadOnlyList<SkinnedMeshTextureFlipbook> OwnTextureFlipbooks()
    {
        var own = new List<SkinnedMeshTextureFlipbook>();
        for (int index = 0; index < _textureFlipbookPlayers.Count; index++)
        {
            if (!_textureFlipbookPlayers[index].FromAsset)
            {
                own.Add(_textureFlipbooks[index]);
            }
        }

        return own;
    }

    private AssetHandle<Animations.TextureFlipbooksAsset> AcquireTextureFlipbooks(Assets.AssetContentManager assetContentManager, Guid id)
    {
        try
        {
            return assetContentManager.Acquire<Animations.TextureFlipbooksAsset>(id);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"Skinned mesh component '{Name}' of entity '{Owner?.Name}': the texture flipbooks asset '{id}' cannot be loaded: {exception.Message}",
                exception);
        }
    }

    private void TakeTextureFlipbooks(AssetHandle<Animations.TextureFlipbooksAsset> handle)
    {
        _textureFlipbooksHandle = handle;
        var flipbooks = handle.Asset.Flipbooks;
        for (int index = 0; index < flipbooks.Count; index++)
        {
            AddTextureFlipbook(flipbooks[index]);
            _textureFlipbookPlayers[^1].FromAsset = true;
        }
    }

    // The cached asset was replaced (ADR-0649): take the new list. Playing states start over and no image stays held.
    internal void RefreshTextureFlipbooksAsset()
    {
        if (!_isInWorld || _textureFlipbooksAssetId == Guid.Empty)
        {
            return;
        }

        var handle = AcquireTextureFlipbooks(Owner.World.Game.AssetContentManager, _textureFlipbooksAssetId);
        if (ReferenceEquals(handle.Asset, _textureFlipbooksHandle?.Asset))
        {
            handle.Dispose();
            return;
        }

        ReleaseTextureFlipbooksHandle();
        ClearTextureFlipbooks();
        TakeTextureFlipbooks(handle);
        BindTextureFlipbooks();
    }

    private void ReleaseTextureFlipbooksHandle()
    {
        _textureFlipbooksHandle?.Dispose();
        _textureFlipbooksHandle = null;
    }

    // The texture of the first flipbook that no mesh of the model has, or null.
    private static string FindMissingFlipbookTexture(RiggedModel riggedModel, IReadOnlyList<SkinnedMeshTextureFlipbook> flipbooks)
    {
        if (riggedModel == null)
        {
            return null;
        }

        var meshes = riggedModel.Meshes ?? Array.Empty<RiggedModel.RiggedModelMesh>();
        for (int index = 0; index < flipbooks.Count; index++)
        {
            var textureName = flipbooks[index].TextureName;
            if (!Array.Exists(meshes, mesh => string.Equals(mesh.TextureName, textureName, StringComparison.Ordinal)))
            {
                return textureName;
            }
        }

        return null;
    }

    /// <summary>
    /// The region of <paramref name="mesh"/> that shows a frame now, in texels: false when no flipbook of this component applies
    /// to it. Reads the state, allocates nothing.
    /// </summary>
    bool ISkinnedMeshTextureRegionSource.TryGetTextureFlipbookRegion(RiggedModel.RiggedModelMesh mesh, out Rectangle source, out Point frameOrigin)
        => TryGetTextureFlipbookRegion(mesh, out source, out frameOrigin);

    internal bool TryGetTextureFlipbookRegion(RiggedModel.RiggedModelMesh mesh, out Rectangle source, out Point frameOrigin)
    {
        for (int index = 0; index < _textureFlipbookPlayers.Count; index++)
        {
            var player = _textureFlipbookPlayers[index];
            var meshes = player.Meshes;
            for (int meshIndex = 0; meshIndex < meshes.Length; meshIndex++)
            {
                if (ReferenceEquals(meshes[meshIndex], mesh))
                {
                    // Inside a render scope, the image of the drawn step; the sequence keeps its own rate.
                    int heldImage = _drawnFlipbookImages != null && index < _drawnFlipbookImages.Length
                        ? _drawnFlipbookImages[index]
                        : player.HeldImage;
                    if (heldImage >= 0)
                    {
                        source = player.Definition.Source;
                        frameOrigin = player.Definition.Images[heldImage].Origin;
                        return true;
                    }

                    // Without a frame there is nothing to show: the texture of the model stays, and no later flipbook takes the mesh.
                    if (!player.HasFrames)
                    {
                        source = default;
                        frameOrigin = default;
                        return false;
                    }

                    source = player.Definition.Source;
                    frameOrigin = player.Definition.Frames[player.Frame].Origin;
                    return true;
                }
            }
        }

        source = default;
        frameOrigin = default;
        return false;
    }

    public bool PlayAnimation(string animationName)
    {
        return PlayAnimation(animationName, loop: true);
    }

    /// <summary>
    /// Plays the named animation at <see cref="AnimationPlaybackSpeed"/>. A non-looping animation holds its last pose and
    /// <see cref="IsAnimationPlaying"/> becomes false. Returns false when no animation has this name.
    /// </summary>
    public bool PlayAnimation(string animationName, bool loop)
    {
        EnsureAnimationRuntime();
        if (_animationRuntime?.PlayAnimation(animationName, loop) != true)
        {
            return false;
        }

        _animationPlayGeneration++;

        ApplyPlaybackSpeedToRuntime();
        return true;
    }

    public void PlayAnimation(int animationIndex)
    {
        PlayAnimation(animationIndex, loop: true);
    }

    /// <summary>
    /// Plays the animation at <paramref name="animationIndex"/> at <see cref="AnimationPlaybackSpeed"/>. A non-looping
    /// animation holds its last pose and <see cref="IsAnimationPlaying"/> becomes false.
    /// </summary>
    public void PlayAnimation(int animationIndex, bool loop)
    {
        EnsureAnimationRuntime();
        _animationRuntime?.PlayAnimation(animationIndex, loop);
        _animationPlayGeneration++;
        ApplyPlaybackSpeedToRuntime();
    }

    public void CrossFadeToAnimation(int animationIndex, float durationSeconds)
    {
        CrossFadeToAnimation(animationIndex, durationSeconds, loop: true);
    }

    public void CrossFadeToAnimation(int animationIndex, float durationSeconds, AnimationCrossFadeSettings settings)
    {
        CrossFadeToAnimation(animationIndex, durationSeconds, settings, loop: true);
    }

    /// <summary>Cross-fades to the animation at <paramref name="animationIndex"/>, looping or holding its last pose.</summary>
    public void CrossFadeToAnimation(int animationIndex, float durationSeconds, bool loop)
    {
        EnsureAnimationRuntime();
        _animationRuntime?.CrossFadeToAnimation(animationIndex, durationSeconds, loop);
        _animationPlayGeneration++;
        ApplyPlaybackSpeedToRuntime();
    }

    /// <summary>Cross-fades with the given transition settings to the animation at <paramref name="animationIndex"/>, looping or holding its last pose.</summary>
    public void CrossFadeToAnimation(int animationIndex, float durationSeconds, AnimationCrossFadeSettings settings, bool loop)
    {
        EnsureAnimationRuntime();
        _animationRuntime?.CrossFadeToAnimation(animationIndex, durationSeconds, settings, loop);
        _animationPlayGeneration++;
        ApplyPlaybackSpeedToRuntime();
    }

    public void PlayAnimationGraph(IAnimationGraphNode graphRoot)
    {
        EnsureAnimationRuntime();
        _animationRuntime?.PlayAnimationGraph(graphRoot);
        _animationPlayGeneration++;
    }

    public void StopAnimation()
    {
        EnsureAnimationRuntime();
        _animationRuntime?.StopAnimation();
        _animationPlayGeneration++;
    }

    public void PauseAnimation()
    {
        _animationPlayGeneration++;
        EnsureAnimationRuntime();
        _animationRuntime?.PauseAnimation();
    }

    public void ResumeAnimation()
    {
        InvalidateCameraAnchorPose();
        EnsureAnimationRuntime();
        _animationRuntime?.ResumeAnimation();
    }

    public void SeekAnimation(float timeSeconds)
    {
        InvalidateCameraAnchorPose();
        EnsureAnimationRuntime();
        _animationRuntime?.SeekAnimation(timeSeconds);
    }

    /// <summary>
    /// Gives the time at which the pose of the next step committed on the clock of the entity root is sampled, on the clip of
    /// the current state (looped or clamped as it plays), instead of the logic pose (ADR-0350). For a driver whose logic time
    /// is not the time to draw, such as a director on a game-driven clock. Set before the commit of its step; used for that
    /// step only; the animation state does not change. Ignored when the root is not attached to a clock, when the current
    /// state is replaced before the step is captured, during a cross-fade, with an animation graph or an enabled layer, where
    /// the logic pose is drawn. Joints only: morph weights stay at the logic time.
    /// </summary>
    public void SetRenderAnimationTime(float seconds)
    {
        if (Owner?.RootComponent?.RenderInterpolationClock?.CaptureSkinnedPosesSynchronously != true)
        {
            SyncRenderPose();
        }
        _renderPose?.SetRenderAnimationTime(seconds);
    }

    /// <summary>
    /// Notes on the render pose that a gesture of no duration placed the root of the entity in this step (ADR-0379): the
    /// pose judges at the capture of the step whether it compensates the jump of the root, and is then cut with it. Does
    /// nothing when the mesh has no render pose on <paramref name="clock"/>, or not yet: its first pose starts from a reset.
    /// </summary>
    internal void NotePlacement(Interpolation.RenderInterpolationClock clock, in Core.Math.RenderTransformSample rootPrevious, in Core.Math.RenderTransformSample rootCurrent,
        in Core.Math.RenderTransformSample rootPlaced, in Matrix meshToRoot)
    {
        if (HasRenderPose(clock) && ReferenceEquals(_renderPose.Runtime, _animationRuntime))
        {
            _renderPose.NotePlacement(rootPrevious, rootCurrent, rootPlaced, meshToRoot);
        }
    }

    /// <summary>Applies the capture of a step still waiting for the first drawing when it judges a placement (ADR-0379).</summary>
    internal void ApplyPendingPlacementCapture(Interpolation.RenderInterpolationClock clock)
    {
        if (HasRenderPose(clock) && _renderPose.HasPendingPlacement)
        {
            _renderPose.ApplyPendingCapture();
        }
    }

    /// <summary>Draws the skeleton at the pose of the current frame until the next step (ADR-0350); called on a reset of the root.</summary>
    internal void ResetRenderPose()
    {
        if (Owner?.RootComponent?.RenderInterpolationClock?.CaptureSkinnedPosesSynchronously == true)
        {
            SyncRenderPose();
        }

        _renderPose?.Reset();
    }

    /// <summary>
    /// Plays the current clip up to <paramref name="timeSeconds"/>, as one step of <paramref name="elapsedSeconds"/>, with its
    /// event keyframes and its looped and finished signals: the pose a cutscene director on a game-driven clock gives a
    /// paused clip at each step (ADR-0304). Does not change <see cref="AnimationPlayGeneration"/>.
    /// </summary>
    internal void DriveAnimation(float timeSeconds, float elapsedSeconds)
    {
        EnsureAnimationRuntime();
        _animationRuntime?.DriveAnimation(timeSeconds, elapsedSeconds);
        _eventSoundPlayer?.Flush(this);
    }

    internal AnimationState CurrentAnimationState => _animationRuntime?.AnimationController.CurrentState;
    internal int CameraAnchorRevision => _anchorRevision;

    internal SkeletonPoseModel CameraAnchorPose => StepStartAnchorPose ?? CurrentModelPose;

    internal SkeletonPoseModel StepStartAnchorPose
    {
        get
        {
            if (_anchorState == null || _animationRuntime == null || _anchorGeneration != _animationPlayGeneration
                || _anchorState.IsPlaying || _anchorState.TimeSeconds != _anchorStateTime
                || !_animationRuntime.CanSampleAnchorPose(_anchorState) || HasAnchorPostProcessing())
            {
                _anchorState = null;
                return null;
            }

            return _anchorPose;
        }
    }

    internal void SampleCameraAnchorPose(AnimationState expectedState, int generation, int revision, float stateTime, float sampleTime)
    {
        _anchorState = null;
        var runtime = _animationRuntime;
        if (runtime == null || generation != _animationPlayGeneration || revision != _anchorRevision || expectedState == null
            || expectedState.IsPlaying || expectedState.TimeSeconds != stateTime
            || !runtime.CanSampleAnchorPose(expectedState) || HasAnchorPostProcessing())
        {
            return;
        }

        _anchorPose ??= new SkeletonPoseModel(runtime.SkeletonDefinition);
        if (runtime.TrySampleAnchorPose(expectedState, sampleTime, _anchorPose))
        {
            _anchorState = expectedState;
            _anchorGeneration = generation;
            _anchorStateTime = stateTime;
        }
    }

    private void InvalidateCameraAnchorPose()
    {
        _anchorState = null;
        _anchorRevision++;
    }

    private bool HasAnchorPostProcessing()
    {
        if (_footLockController != null)
        {
            return true;
        }

        for (int index = 0; index < _twoBoneIkConstraints.Count; index++)
        {
            if (_twoBoneIkConstraints[index].Enabled && _twoBoneIkConstraints[index].Weight > 0f)
            {
                return true;
            }
        }

        for (int index = 0; index < _lookAtConstraints.Count; index++)
        {
            if (_lookAtConstraints[index].Enabled && _lookAtConstraints[index].Weight > 0f)
            {
                return true;
            }
        }

        for (int index = 0; index < _boneRotationConstraints.Count; index++)
        {
            if (_boneRotationConstraints[index].Enabled && _boneRotationConstraints[index].Weight > 0f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Advances the animation by a fixed delta even while paused. Used to single-step
    /// the playback (equivalent to advancing the mixer by one step).
    /// </summary>
    public void AdvanceAnimation(float deltaSeconds)
    {
        InvalidateCameraAnchorPose();
        EnsureAnimationRuntime();
        _animationRuntime?.AdvanceAnimation(deltaSeconds);
        _eventSoundPlayer?.Flush(this);
    }

    public void SetAnimationLayer(
        int layerIndex,
        AnimationClip clip,
        BoneMask mask = null,
        float weight = 1f,
        AnimationLayerBlendMode blendMode = AnimationLayerBlendMode.Override,
        bool loop = true,
        float speed = 1f)
    {
        InvalidateCameraAnchorPose();
        EnsureAnimationRuntime();
        _animationRuntime?.SetAnimationLayer(layerIndex, clip, mask, weight, blendMode, loop, speed);
    }

    public void ClearAnimationLayer(int layerIndex)
    {
        InvalidateCameraAnchorPose();
        EnsureAnimationRuntime();
        _animationRuntime?.ClearAnimationLayer(layerIndex);
    }

    public void SetAnimationLayerWeight(int layerIndex, float weight)
    {
        InvalidateCameraAnchorPose();
        EnsureAnimationRuntime();
        _animationRuntime?.SetAnimationLayerWeight(layerIndex, weight);
    }

    public void SetTwoBoneIkConstraint(int constraintIndex, TwoBoneIkConstraint constraint)
    {
        if (constraintIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(constraintIndex));
        }

        InvalidateCameraAnchorPose();
        while (_twoBoneIkConstraints.Count <= constraintIndex)
        {
            _twoBoneIkConstraints.Add(default);
        }

        _twoBoneIkConstraints[constraintIndex] = constraint;
    }

    public void ClearTwoBoneIkConstraint(int constraintIndex)
    {
        if (constraintIndex < 0 || constraintIndex >= _twoBoneIkConstraints.Count)
        {
            return;
        }

        InvalidateCameraAnchorPose();
        _twoBoneIkConstraints[constraintIndex] = default;
    }

    public void ClearTwoBoneIkConstraints()
    {
        InvalidateCameraAnchorPose();
        _twoBoneIkConstraints.Clear();
    }

    /// <summary>
    /// Solves <paramref name="controller"/> against this component's current world matrix and
    /// pushes the resulting per-foot two-bone IK constraints, starting at
    /// <paramref name="firstConstraintIndex"/>. Call <see cref="FootLockController.Update"/> first
    /// (see its call-order contract) with this frame's animated pose before calling this method.
    /// Prefer <see cref="AttachFootLock"/>, which honours that contract automatically: after
    /// <see cref="Update"/>, <see cref="CurrentModelPose"/> already holds the post-IK pose.
    /// </summary>
    public void ApplyFootLock(FootLockController controller, int firstConstraintIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(controller);

        if (firstConstraintIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(firstConstraintIndex));
        }

        Span<TwoBoneIkConstraint> constraints = stackalloc TwoBoneIkConstraint[controller.FeetCount];
        controller.FillConstraints(WorldMatrixWithScale, constraints);

        for (var footIndex = 0; footIndex < constraints.Length; footIndex++)
        {
            SetTwoBoneIkConstraint(firstConstraintIndex + footIndex, constraints[footIndex]);
        }
    }

    /// <summary>
    /// Attaches a <see cref="Animations.FootLockController"/> driven by this component. From then
    /// on, every time the animation runtime refreshes its pose, the component honours the
    /// controller's call-order contract itself: inside the runtime's pose post-processing — when
    /// <see cref="CurrentModelPose"/> still holds the pure animated pose, before any constraint is
    /// solved — it asks <paramref name="contactsProvider"/> for this frame's contact flags, calls
    /// <see cref="FootLockController.Update"/> with that pose, this component's
    /// <see cref="SceneComponent.WorldMatrixWithScale"/> and the elapsed time given to
    /// <see cref="Update"/>, then writes the resulting constraints to the slots starting at
    /// <paramref name="firstConstraintIndex"/> so they are solved in the same frame.
    /// <para/>
    /// This is the recommended way to run a foot lock on a component: reading
    /// <see cref="CurrentModelPose"/> after <see cref="Update"/> yields the post-IK pose, and
    /// feeding that back into <see cref="FootLockController.Update"/> makes the lock chase its own
    /// output (slide measured at ~0, vertical target frozen at the pinned height).
    /// </summary>
    public void AttachFootLock(FootLockController controller, FootLockContactsProvider contactsProvider, int firstConstraintIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(contactsProvider);

        if (firstConstraintIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(firstConstraintIndex));
        }

        InvalidateCameraAnchorPose();
        DetachFootLock();

        _footLockController = controller;
        _footLockContactsProvider = contactsProvider;
        _footLockFirstConstraintIndex = firstConstraintIndex;
        if (_footLockContacts.Length != controller.FeetCount)
        {
            _footLockContacts = new bool[controller.FeetCount];
        }
    }

    /// <summary>Detaches the foot lock attached with <see cref="AttachFootLock"/> and clears the constraint slots it owned. No-op when none is attached.</summary>
    public void DetachFootLock()
    {
        if (_footLockController == null)
        {
            return;
        }

        ClearFootLockConstraints();
        _footLockController = null;
        _footLockContactsProvider = null;
    }

    /// <summary>
    /// The pins of an attached foot lock are world positions, so they travel with the entity (ADR-0323) instead of staying
    /// behind and being released by the maximum lock distance on the next update.
    /// </summary>
    internal override void OnEntityShifted(Vector3 offset)
    {
        base.OnEntityShifted(offset);
        _footLockController?.TranslateLockedPositions(offset);
    }

    private void UpdateAttachedFootLock(SkeletonPoseModel animatedModelPose)
    {
        var controller = _footLockController;
        if (controller == null)
        {
            return;
        }

        var deltaSeconds = _footLockPendingDeltaSeconds;
        _footLockPendingDeltaSeconds = 0f;

        Array.Clear(_footLockContacts);
        _footLockContactsProvider(_footLockContacts);

        var entityWorld = WorldMatrixWithScale;
        controller.Update(deltaSeconds, animatedModelPose, entityWorld, _footLockContacts);

        if (!_footLockApplyConstraints)
        {
            ClearFootLockConstraints();
            return;
        }

        Span<TwoBoneIkConstraint> constraints = stackalloc TwoBoneIkConstraint[controller.FeetCount];
        controller.FillConstraints(entityWorld, constraints);

        for (var footIndex = 0; footIndex < constraints.Length; footIndex++)
        {
            SetTwoBoneIkConstraint(_footLockFirstConstraintIndex + footIndex, constraints[footIndex]);
        }
    }

    private void ClearFootLockConstraints()
    {
        var feetCount = _footLockController?.FeetCount ?? 0;
        for (var footIndex = 0; footIndex < feetCount; footIndex++)
        {
            ClearTwoBoneIkConstraint(_footLockFirstConstraintIndex + footIndex);
        }
    }

    public void SetLookAtConstraint(int constraintIndex, LookAtConstraint constraint)
    {
        if (constraintIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(constraintIndex));
        }

        InvalidateCameraAnchorPose();
        while (_lookAtConstraints.Count <= constraintIndex)
        {
            _lookAtConstraints.Add(default);
        }

        _lookAtConstraints[constraintIndex] = constraint;
    }

    public void ClearLookAtConstraint(int constraintIndex)
    {
        if (constraintIndex < 0 || constraintIndex >= _lookAtConstraints.Count)
        {
            return;
        }

        InvalidateCameraAnchorPose();
        _lookAtConstraints[constraintIndex] = default;
    }

    public void ClearLookAtConstraints()
    {
        InvalidateCameraAnchorPose();
        _lookAtConstraints.Clear();
    }

    public void SetBoneRotationConstraint(int constraintIndex, BoneRotationConstraint constraint)
    {
        if (constraintIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(constraintIndex));
        }

        InvalidateCameraAnchorPose();
        while (_boneRotationConstraints.Count <= constraintIndex)
        {
            _boneRotationConstraints.Add(default);
        }

        _boneRotationConstraints[constraintIndex] = constraint;
    }

    public void ClearBoneRotationConstraint(int constraintIndex)
    {
        if (constraintIndex < 0 || constraintIndex >= _boneRotationConstraints.Count)
        {
            return;
        }

        InvalidateCameraAnchorPose();
        _boneRotationConstraints[constraintIndex] = default;
    }

    public void ClearBoneRotationConstraints()
    {
        InvalidateCameraAnchorPose();
        _boneRotationConstraints.Clear();
    }

    public RootMotionDelta ConsumeRootMotionDelta()
    {
        EnsureAnimationRuntime();
        return _animationRuntime?.ConsumeRootMotionDelta() ?? RootMotionDelta.Identity;
    }

    private static bool HasSameClips(IReadOnlyList<AnimationClip> first, IReadOnlyList<AnimationClip> second)
    {
        if (first.Count != second.Count)
        {
            return false;
        }

        for (var clipIndex = 0; clipIndex < first.Count; clipIndex++)
        {
            if (!ReferenceEquals(first[clipIndex], second[clipIndex]))
            {
                return false;
            }
        }

        return true;
    }

    private void EnsureAnimationRuntime(bool registerSynchronousPose = true)
    {
        var riggedModel = SkinnedMesh?.RiggedModel;
        var skeletonDefinition = SkinnedMesh?.SkeletonDefinition;
        if (riggedModel == null || skeletonDefinition == null)
        {
            ReleaseAnimationRuntime();
            return;
        }

        if (_animationRuntime != null
            && ReferenceEquals(_animationRuntime.RiggedModel, riggedModel)
            && ReferenceEquals(_animationRuntime.SkeletonDefinition, skeletonDefinition)
            && HasSameClips(_animationRuntime.AnimationClips, SkinnedMesh.AnimationClips)
            && _animationRuntime.MorphClips.Count == riggedModel.MorphClips.Count)
        {
            return;
        }

        ReleaseAnimationRuntime();

        _animationRuntime = new SkinnedMeshAnimationRuntime(riggedModel, skeletonDefinition, SkinnedMesh.AnimationClips)
        {
            RootMotionMode = _runningRootMotionMode,
        };
        _animationRuntime.AnimationEventTriggered += OnAnimationRuntimeAnimationEventTriggered;
        _animationRuntime.AnimationFinished += OnAnimationRuntimeAnimationFinished;
        _animationRuntime.AnimationLooped += OnAnimationRuntimeAnimationLooped;
        _animationRuntime.PosePostProcessing += OnAnimationRuntimePosePostProcessing;

        var eventSoundPlayer = new AnimationEventSoundPlayer(_animationRuntime.AnimationClips);
        if (eventSoundPlayer.HasSounds)
        {
            _eventSoundPlayer = eventSoundPlayer;
            _eventSoundPlayer.Preload(Owner?.World?.Game?.AudioSystemComponent?.Service);
        }

        if (registerSynchronousPose)
        {
            RegisterSynchronousRenderPose();
        }
    }

    // The posed bounds (GetBoundingBox) follow the skinning palette: a world re-indexes the entity only when its bounds are
    // marked, so a pose that changed since the last update, by playback or by a call between updates, marks them once.
    private void MarkBoundingBoxDirtyWhenPoseChanged()
    {
        if (ReferenceEquals(_animationRuntime, _indexedPoseRuntime)
            && (_animationRuntime == null || _animationRuntime.PoseVersion == _indexedPoseVersion))
        {
            return;
        }

        _indexedPoseRuntime = _animationRuntime;
        _indexedPoseVersion = _animationRuntime?.PoseVersion ?? 0;
        IsBoundingBoxDirty = true;
    }

    private void ApplyPlaybackSpeedToRuntime()
    {
        if (_animationRuntime != null)
        {
            _animationRuntime.AnimationPlaybackSpeed = _animationPlaybackSpeed;
        }
    }

    private void ReleaseAnimationRuntime()
    {
        _anchorState = null;
        _anchorPose = null;
        ReleaseRenderPose();
        if (_animationRuntime == null)
        {
            return;
        }

        _animationRuntime.AnimationEventTriggered -= OnAnimationRuntimeAnimationEventTriggered;
        _animationRuntime.AnimationFinished -= OnAnimationRuntimeAnimationFinished;
        _animationRuntime.AnimationLooped -= OnAnimationRuntimeAnimationLooped;
        _animationRuntime.PosePostProcessing -= OnAnimationRuntimePosePostProcessing;
        _animationRuntime.Dispose();
        _animationRuntime = null;

        _eventSoundPlayer?.StopFollowing();
        _eventSoundPlayer = null;
    }

    private ISkinnedMeshPoseProvider GetPoseProvider(RiggedModel riggedModel)
    {
        if (_animationRuntime != null && ReferenceEquals(_animationRuntime.RiggedModel, riggedModel))
        {
            return _animationRuntime;
        }

        if (_legacyPoseProvider == null || !ReferenceEquals(_legacyPoseProvider.RiggedModel, riggedModel))
        {
            _legacyPoseProvider = new RiggedModelPoseProvider(riggedModel);
        }

        return _legacyPoseProvider;
    }

    private void OnAnimationRuntimeAnimationEventTriggered(AnimationEventKeyframe eventKeyframe)
    {
        _eventSoundPlayer?.Enqueue(eventKeyframe.Sound);
        if (RaisesGameplayNotifications)
        {
            AnimationEventTriggered?.Invoke(eventKeyframe);
        }
    }

    private void OnAnimationRuntimeAnimationFinished(AnimationClip clip)
    {
        if (RaisesGameplayNotifications)
        {
            AnimationFinished?.Invoke(clip);
        }
    }

    private void OnAnimationRuntimeAnimationLooped(AnimationClip clip)
    {
        if (RaisesGameplayNotifications)
        {
            AnimationLooped?.Invoke(clip);
        }
    }

    /// <summary>
    /// True unless the world's execution policy says the engine must not call game code from its notifications
    /// (<see cref="GameplayExecutionPolicy.RaiseGameplayNotifications"/>). No world or no policy notifies as always.
    /// </summary>
    private bool RaisesGameplayNotifications => Owner?.World?.ExecutionPolicy?.RaiseGameplayNotifications != false;

    private void OnAnimationRuntimePosePostProcessing(SkeletonPoseLocal localPose, SkeletonPoseModel modelPose)
    {
        // modelPose is the pure animated pose here (constraints have not run yet): exactly what the
        // foot lock must observe. Its constraints are written before the solve loop below.
        UpdateAttachedFootLock(modelPose);

        for (var constraintIndex = 0; constraintIndex < _twoBoneIkConstraints.Count; constraintIndex++)
        {
            var constraint = _twoBoneIkConstraints[constraintIndex];
            if (!constraint.Enabled || constraint.Weight <= 0f)
            {
                continue;
            }

            IkSolverTwoBone.Solve(localPose, modelPose, constraint);
        }

        for (var constraintIndex = 0; constraintIndex < _lookAtConstraints.Count; constraintIndex++)
        {
            var constraint = _lookAtConstraints[constraintIndex];
            if (!constraint.Enabled || constraint.Weight <= 0f)
            {
                continue;
            }

            IkSolverLookAt.Solve(localPose, modelPose, constraint);
        }

        for (var constraintIndex = 0; constraintIndex < _boneRotationConstraints.Count; constraintIndex++)
        {
            var constraint = _boneRotationConstraints[constraintIndex];
            if (!constraint.Enabled || constraint.Weight <= 0f)
            {
                continue;
            }

            SimpleBoneConstraintSolver.Apply(localPose, modelPose, constraint);
        }
    }
}
