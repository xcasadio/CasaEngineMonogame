using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.AI.Navigation;

public sealed class CharacterControllerNavigationDriverComponent : EntityComponent, IWorldSystemDrivenComponent
{
    private const float CompletionEpsilon = 0.0001f;
    private readonly List<Vector3> _waypoints = [];
    private CharacterControllerComponent _controller;
    private Entity _targetEntity;
    //  The controller the order in progress was given to, null without an order.
    private CharacterControllerComponent _orderController;
    private bool _hasTargetEntity;

    [SerializedProperty("auto_set_control_mode")]
    public bool AutoSetControlMode { get; set; } = true;

    [SerializedProperty("control_mode")]
    public CharacterControlMode ControlMode { get; set; } = CharacterControlMode.AI;

    [SerializedProperty("restore_control_mode_on_complete")]
    public bool RestoreControlModeOnComplete { get; set; } = true;

    public float StoppingDistance { get; private set; } = 0.1f;

    public bool IsMoving { get; private set; }

    public bool HasReachedDestination { get; private set; }

    public int CurrentWaypointIndex { get; private set; }

    public IReadOnlyList<Vector3> Waypoints => _waypoints;

    public Vector2 LastMoveIntent { get; private set; }

    public CharacterControllerComponent Controller => _controller;

    public Entity TargetEntity => _targetEntity;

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

    // A removed driver drives nothing any more: its order ends and the character stops.
    public override void Detach()
    {
        if (IsMoving)
        {
            Cancel();
        }

        base.Detach();
    }

    public override void InitializeWithWorld(Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        ResolveController();
    }

    public void MoveTo(Vector3 destination, float stoppingDistance = 0.1f)
    {
        _waypoints.Clear();
        _waypoints.Add(destination);
        _hasTargetEntity = false;
        _targetEntity = null;
        BeginNavigation(stoppingDistance);
    }

    public void SetPath(IReadOnlyList<Vector3> waypoints, float stoppingDistance = 0.1f)
    {
        ArgumentNullException.ThrowIfNull(waypoints);

        _waypoints.Clear();
        for (int index = 0; index < waypoints.Count; index++)
        {
            _waypoints.Add(waypoints[index]);
        }

        _hasTargetEntity = false;
        _targetEntity = null;
        BeginNavigation(stoppingDistance);
    }

    public void FollowTarget(Entity targetEntity, float stoppingDistance = 0.1f)
    {
        ArgumentNullException.ThrowIfNull(targetEntity);

        _waypoints.Clear();
        _targetEntity = targetEntity;
        _hasTargetEntity = true;
        BeginNavigation(stoppingDistance);
    }

    public void Cancel()
    {
        Complete(reachedDestination: false);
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
            Complete(reachedDestination: false);
            return false;
        }

        Vector2 intent;
        bool isIntermediateWaypoint;
        while (true)
        {
            if (!TryGetCurrentTarget(out Vector3 targetPosition))
            {
                Complete(reachedDestination: false);
                return false;
            }

            Vector3 position = _controller.Owner.RootComponent.Position;
            Vector3 toTarget = targetPosition - position;
            _controller.GetMotionAxes(out _, out Vector3 horizontal1, out Vector3 horizontal2);
            intent = new Vector2(Vector3.Dot(toTarget, horizontal1), -Vector3.Dot(toTarget, horizontal2));
            float stoppingDistance = Math.Max(StoppingDistance, CompletionEpsilon);
            isIntermediateWaypoint = !_hasTargetEntity && CurrentWaypointIndex < _waypoints.Count - 1;

            // An intermediate waypoint is crossed at full speed, so it also counts as reached once the agent has gone
            // past it: without this, an agent that steps over the stopping radius would turn back toward it.
            bool reached = intent.LengthSquared() <= stoppingDistance * stoppingDistance
                || (isIntermediateWaypoint && HasPassedCurrentWaypoint(toTarget));
            if (!reached)
            {
                break;
            }

            if (isIntermediateWaypoint)
            {
                CurrentWaypointIndex++;
                continue;
            }

            Complete(reachedDestination: true);
            return false;
        }

        // Only the last waypoint (or a followed entity) keeps an intent proportional to the remaining distance, which
        // slows the agent down on arrival. Slowing down at every intermediate waypoint makes the motion jerky.
        if (isIntermediateWaypoint || intent.LengthSquared() > 1f)
        {
            intent.Normalize();
        }

        LastMoveIntent = intent;
        command = new CharacterMotionCommand(
            _controller,
            intent,
            ControlMode,
            CharacterMotionAuthority.Navigation,
            AutoSetControlMode);
        return true;
    }

    // The waypoints aim at scenery that a group shift duplicates (ADR-0323): they move with the entity. A followed entity is
    // read again at each step. A path asked from a navigation agent is replaced when the agent asks it again.
    internal override void OnEntityShifted(Vector3 offset)
    {
        if (!IsMoving || _hasTargetEntity)
        {
            return;
        }

        for (int index = 0; index < _waypoints.Count; index++)
        {
            _waypoints[index] += offset;
        }
    }

    public override EntityComponent Clone()
    {
        return new CharacterControllerNavigationDriverComponent
        {
            AutoSetControlMode = AutoSetControlMode,
            ControlMode = ControlMode,
            RestoreControlModeOnComplete = RestoreControlModeOnComplete,
        };
    }

    private void BeginNavigation(float stoppingDistance)
    {
        if (stoppingDistance < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(stoppingDistance));
        }

        ResolveController();
        if (_controller == null)
        {
            throw new InvalidOperationException("Navigation driver requires a CharacterControllerComponent on the owner entity.");
        }

        if (!_hasTargetEntity && _waypoints.Count == 0)
        {
            Complete(reachedDestination: true);
            return;
        }

        StoppingDistance = stoppingDistance;
        CurrentWaypointIndex = 0;
        LastMoveIntent = Vector2.Zero;
        HasReachedDestination = false;
        IsMoving = true;
        // An order that replaces one in progress is the same order for the controller.
        if (!ReferenceEquals(_orderController, _controller))
        {
            EndOrder();
            _orderController = _controller;
            _controller.BeginMotionOrder();
        }

        if (AutoSetControlMode)
        {
            _controller.SetControlMode(ControlMode);
        }
    }

    private void Complete(bool reachedDestination)
    {
        IsMoving = false;
        HasReachedDestination = reachedDestination;
        LastMoveIntent = Vector2.Zero;

        _controller?.Stop();
        EndOrder();
    }

    private void EndOrder()
    {
        if (_orderController != null && _orderController.EndMotionOrder(out CharacterControlMode mode) && RestoreControlModeOnComplete)
        {
            _orderController.SetControlMode(mode);
        }

        _orderController = null;
    }

    private bool TryGetCurrentTarget(out Vector3 targetPosition)
    {
        targetPosition = Vector3.Zero;
        if (_hasTargetEntity)
        {
            if (_targetEntity?.RootComponent == null)
            {
                return false;
            }

            targetPosition = _targetEntity.RootComponent.Position;
            return true;
        }

        if (CurrentWaypointIndex < 0 || CurrentWaypointIndex >= _waypoints.Count)
        {
            return false;
        }

        targetPosition = _waypoints[CurrentWaypointIndex];
        return true;
    }

    // True when the agent is on the far side of the current waypoint, seen along the segment that leads to it (the
    // horizontal components of the world only, like the move intent). The first waypoint has no incoming segment.
    private bool HasPassedCurrentWaypoint(Vector3 toTarget)
    {
        if (CurrentWaypointIndex <= 0)
        {
            return false;
        }

        Vector3 segment = _waypoints[CurrentWaypointIndex] - _waypoints[CurrentWaypointIndex - 1];
        _controller.GetMotionAxes(out _, out Vector3 horizontal1, out Vector3 horizontal2);
        return Vector3.Dot(segment, horizontal1) * Vector3.Dot(toTarget, horizontal1)
            + Vector3.Dot(segment, horizontal2) * Vector3.Dot(toTarget, horizontal2) <= 0f;
    }

    private void ResolveController()
    {
        _controller = Owner?.GetComponent<CharacterControllerComponent>();
    }
}