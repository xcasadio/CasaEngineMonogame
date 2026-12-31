using System.ComponentModel;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

[Browsable(false)]
[DisplayName("Character controller move-to driver")]
public sealed class CharacterControllerMoveToDriverComponent : EntityComponent, IWorldSystemDrivenComponent
{
    private const float CompletionEpsilon = 0.0001f;
    private CharacterControllerComponent _controller;
    //  The controller the order in progress was given to, null without an order.
    private CharacterControllerComponent _orderController;
    private float _elapsedSeconds;
    private CharacterControlMode _controlMode = CharacterControlMode.Cutscene;

    public Vector3 Destination { get; private set; }

    public float StoppingDistance { get; private set; } = 0.1f;

    public float TimeoutSeconds { get; private set; }

    public bool IsMoving { get; private set; }

    public bool HasReachedDestination { get; private set; }

    public bool HasTimedOut { get; private set; }

    public CharacterControllerComponent Controller => _controller;

    public override void Attach(Entity actor)
    {
        base.Attach(actor);
        ResolveController();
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
        ResolveController();
    }

    public void MoveTo(
        Vector3 destination,
        float stoppingDistance = 0.1f,
        float timeoutSeconds = 0f,
        CharacterControlMode controlMode = CharacterControlMode.Cutscene)
    {
        if (stoppingDistance < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(stoppingDistance));
        }

        if (timeoutSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
        }

        ResolveController();
        if (_controller == null)
        {
            throw new InvalidOperationException("Move-to driver requires a CharacterControllerComponent on the owner entity.");
        }

        if (_controller.Owner?.RootComponent == null)
        {
            throw new InvalidOperationException("Move-to driver requires the controlled entity to have a root component.");
        }

        Destination = destination;
        StoppingDistance = stoppingDistance;
        TimeoutSeconds = timeoutSeconds;
        _elapsedSeconds = 0f;
        HasReachedDestination = false;
        HasTimedOut = false;
        IsMoving = true;
        // An order that replaces one in progress is the same order for the controller.
        if (!ReferenceEquals(_orderController, _controller))
        {
            EndOrder();
            _orderController = _controller;
            _controller.BeginMotionOrder();
        }

        _controlMode = controlMode;
        _controller.SetControlMode(controlMode);
    }

    public void Cancel()
    {
        Complete(reachedDestination: false, timedOut: false);
    }

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);

        if (TryBuildMotionCommand(elapsedTime, out CharacterMotionCommand command))
        {
            command.Apply();
        }
    }

    public bool TryBuildMotionCommand(float elapsedTime, out CharacterMotionCommand command)
    {
        command = default;

        if (!IsMoving)
        {
            return false;
        }

        ResolveController();
        if (_controller?.Owner?.RootComponent == null)
        {
            Complete(reachedDestination: false, timedOut: false);
            return false;
        }

        if (TimeoutSeconds > 0f)
        {
            _elapsedSeconds += Math.Max(0f, elapsedTime);
            if (_elapsedSeconds >= TimeoutSeconds)
            {
                Complete(reachedDestination: false, timedOut: true);
                return false;
            }
        }

        var position = _controller.Owner.RootComponent.Position;
        var toDestination = Destination - position;
        _controller.GetMotionAxes(out _, out var horizontal1, out var horizontal2);
        var planarDelta = new Vector2(Vector3.Dot(toDestination, horizontal1), -Vector3.Dot(toDestination, horizontal2));
        var stoppingDistance = Math.Max(StoppingDistance, CompletionEpsilon);

        if (planarDelta.LengthSquared() <= stoppingDistance * stoppingDistance)
        {
            Complete(reachedDestination: true, timedOut: false);
            return false;
        }

        if (planarDelta.LengthSquared() > 1f)
        {
            planarDelta.Normalize();
        }

        command = new CharacterMotionCommand(
            _controller,
            planarDelta,
            _controlMode,
            CharacterMotionAuthority.Cutscene);
        return true;
    }

    // The destination aims at scenery that a group shift duplicates (ADR-0323): it moves with the entity.
    internal override void OnEntityShifted(Vector3 offset)
    {
        if (IsMoving)
        {
            Destination += offset;
        }
    }

    public override CharacterControllerMoveToDriverComponent Clone()
    {
        return new CharacterControllerMoveToDriverComponent();
    }

    private void Complete(bool reachedDestination, bool timedOut)
    {
        IsMoving = false;
        HasReachedDestination = reachedDestination;
        HasTimedOut = timedOut;

        _controller?.Stop();
        EndOrder();
    }

    private void EndOrder()
    {
        if (_orderController != null && _orderController.EndMotionOrder(out var mode))
        {
            _orderController.SetControlMode(mode);
        }

        _orderController = null;
    }

    // A removed driver drives nothing any more: its order ends and the character stops.
    public override void Detach()
    {
        if (IsMoving)
        {
            Cancel();
        }

        base.Detach();
    }

    private void ResolveController()
    {
        _controller = Owner?.GetComponent<CharacterControllerComponent>();
    }
}