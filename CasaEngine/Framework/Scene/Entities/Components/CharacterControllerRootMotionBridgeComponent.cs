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

    public bool ForceApplyRootMotionMode { get; set; } = true;

    /// <summary>
    /// Whether the root motion turns the entity. When false the entity keeps its orientation, and the move goes the way it faces.
    /// </summary>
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

        if (rootMotionDelta.Translation.LengthSquared() > 0f)
        {
            // The delta is in the frame of the character (ADR-0495).
            Quaternion orientation = _controller.Owner?.RootComponent?.Orientation ?? Quaternion.Identity;
            LastAppliedDisplacement = _controller.Move(Vector3.Transform(rootMotionDelta.Translation, orientation));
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
        };
    }

    private void ResolveDependencies()
    {
        _controller = Owner?.GetComponent<CharacterControllerComponent>();
        _rootMotionSource = Owner?.GetComponent<IRootMotionDeltaSource>();
    }
}