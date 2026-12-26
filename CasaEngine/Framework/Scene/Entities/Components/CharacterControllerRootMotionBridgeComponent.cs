using CasaEngine.Core.Serialization;
using System.ComponentModel;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

[DisplayName("Character controller root motion bridge")]
public sealed class CharacterControllerRootMotionBridgeComponent : EntityComponent, IWorldSystemDrivenComponent
{
    private CharacterControllerComponent _controller;
    private IRootMotionDeltaSource _rootMotionSource;
    private bool _isForcing;

    [SerializedProperty("force_apply_root_motion_mode")]
    public bool ForceApplyRootMotionMode { get; set; } = true;

    /// <summary>
    /// Whether the root motion turns the entity. When false, the default, the entity keeps the orientation the game gives it and the
    /// path of the clip is turned by that orientation: a turn of the clip does not turn the entity.
    /// </summary>
    [SerializedProperty("apply_rotation")]
    public bool ApplyRotation { get; set; }

    public CharacterControllerComponent Controller => _controller;

    public IRootMotionDeltaSource RootMotionSource => _rootMotionSource;

    public RootMotionDelta LastConsumedRootMotionDelta { get; private set; } = RootMotionDelta.Identity;

    public Vector3 LastAppliedDisplacement { get; private set; }

    public override void Attach(Entity actor)
    {
        base.Attach(actor);
        ResolveDependencies();
    }

    // The motion system drives this component only while it is active (ADR-0256, ADR-0257).
    protected override void OnEnable()
    {
        base.OnEnable();
        Owner?.World?.CharacterMotion.Register(this);
    }

    protected override void OnDisable()
    {
        Owner?.World?.CharacterMotion.Unregister(this);
        base.OnDisable();
    }

    public override void InitializeWithWorld(Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        ResolveDependencies();
    }

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);

        ResolveDependencies();
        if (_controller == null || _rootMotionSource == null)
        {
            LastConsumedRootMotionDelta = RootMotionDelta.Identity;
            LastAppliedDisplacement = Vector3.Zero;
            return;
        }

        if (ForceApplyRootMotionMode)
        {
            _rootMotionSource.RootMotionMode = RootMotionMode.Apply;
            _isForcing = true;
        }
        else if (_isForcing)
        {
            // The mode the author chose comes back in force: it is what the inspector shows and the file keeps (ADR-0524).
            _isForcing = false;
            if (_rootMotionSource is SkinnedMeshComponent mesh)
            {
                mesh.RootMotionMode = mesh.RootMotionMode;
            }
        }

        ApplyRootMotionDelta(_rootMotionSource.ConsumeRootMotionDelta());
    }

    public Vector3 ApplyRootMotionDelta(RootMotionDelta rootMotionDelta)
    {
        LastConsumedRootMotionDelta = rootMotionDelta;
        LastAppliedDisplacement = Vector3.Zero;

        if (_controller == null)
        {
            ResolveDependencies();
        }

        if (_controller == null)
        {
            return Vector3.Zero;
        }

        // With the rotation the move is in the frame of the character; without it, in the frame of the model (ADR-0495).
        Vector3 translation = ApplyRotation ? rootMotionDelta.Translation : rootMotionDelta.ModelTranslation;
        if (translation.LengthSquared() > 0f)
        {
            Quaternion orientation = _controller.Owner?.RootComponent?.Orientation ?? Quaternion.Identity;
            LastAppliedDisplacement = _controller.Move(Vector3.Transform(translation, orientation));
        }

        if (ApplyRotation && rootMotionDelta.Rotation != Quaternion.Identity && _controller.Owner?.RootComponent != null)
        {
            _controller.Owner.RootComponent.Orientation = Quaternion.Normalize(_controller.Owner.RootComponent.Orientation * rootMotionDelta.Rotation);
        }

        return LastAppliedDisplacement;
    }

    public override CharacterControllerRootMotionBridgeComponent Clone()
    {
        return new CharacterControllerRootMotionBridgeComponent
        {
            ForceApplyRootMotionMode = ForceApplyRootMotionMode,
            ApplyRotation = ApplyRotation,
            // A copy made while the bridge forces holds the forced mode: it has to know so, to give the chosen one back.
            _isForcing = _isForcing,
        };
    }

    private void ResolveDependencies()
    {
        _controller = Owner?.GetComponent<CharacterControllerComponent>();
        _rootMotionSource = Owner?.GetComponent<IRootMotionDeltaSource>();
    }
}