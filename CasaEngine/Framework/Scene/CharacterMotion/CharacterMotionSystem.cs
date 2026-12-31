using CasaEngine.Core.Time;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using GameWorld = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.Scene.CharacterMotion;

public sealed class CharacterMotionSystem : IWorldSystem, ICharacterMotionService
{
    private const float CompletionEpsilon = 0.0001f;
    private const int DefaultMaxStepsPerFrame = 4;

    private readonly GameWorld _world;
    private float _fixedStepAccumulator;
    private readonly List<CharacterControllerComponent> _controllers = [];
    private readonly List<NavigationAgentComponent> _navigationAgents = [];
    private readonly List<SteeringAgentComponent> _steeringAgents = [];
    private readonly List<SteeringPhysicsBridgeComponent> _steeringPhysicsBridges = [];
    private readonly List<CharacterControllerMoveToDriverComponent> _legacyMoveToDrivers = [];
    private readonly List<CharacterControllerNavigationDriverComponent> _navigationDrivers = [];
    private readonly List<CharacterControllerSteeringBridgeComponent> _steeringBridges = [];
    private readonly List<CharacterControllerRootMotionBridgeComponent> _rootMotionBridges = [];
    private readonly List<CharacterControllerAnimationBridgeComponent> _animationBridges = [];
    private readonly List<CharacterMoveToRequest> _moveToRequests = [];
    private readonly Dictionary<CharacterControllerComponent, CharacterMotionCommand> _commands = [];

    public CharacterMotionSystem(GameWorld world)
    {
        // The system listens to nothing: the components it drives register in OnEnable and withdraw in OnDisable
        // (ADR-0257), so it drives exactly the active ones (ADR-0256). It keeps the world for the evaluation of the trigger
        // segments, after the controllers.
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
    }

    /// <summary>
    /// Fixed-step duration in seconds for character motion integration. <c>0</c> (the default)
    /// disables fixed-step mode entirely: <see cref="Update"/> then runs exactly today's
    /// variable-step path, unchanged and at no added cost (see M-1 in
    /// <c>docs/plan-moteur-character-motion.md</c> in the parent repository - opt-in, default
    /// unchanged, so no existing consumer regresses). When set to a positive value, <see cref="Update"/>
    /// accumulates real elapsed time and runs that many whole steps of this duration, carrying the
    /// remainder forward across frames (never discarding it, except when <see cref="MaxStepsPerFrame"/>
    /// is hit - see that property).
    /// </summary>
    public float FixedTimeStep { get; set; }

    /// <summary>
    /// Maximum number of fixed steps <see cref="Update"/> will run in a single call once
    /// <see cref="FixedTimeStep"/> is enabled (ignored while it is <c>0</c>). Defaults to 4. Caps a
    /// runaway accumulation (e.g. after a debugger pause or a long load) instead of running an
    /// unbounded number of steps in one frame; the accumulator is reset to zero when the cap is hit,
    /// so the unrun remainder is dropped rather than carried into future frames (the same
    /// spiral-of-death guard as <c>AlundraLogicClock.TicksThisFrame</c> in the parent repository).
    /// </summary>
    public int MaxStepsPerFrame { get; set; } = DefaultMaxStepsPerFrame;

    /// <summary>
    /// Cumulative count of fixed steps executed by this system since construction. Only advances
    /// while <see cref="FixedTimeStep"/> is enabled; stays at <c>0</c> in the default (disabled) mode.
    /// Exposed purely for testability - it lets a test drive frames until a specific number of fixed
    /// steps has run, rather than relying on wall-clock duration (which is exactly what a floating-point
    /// boundary can make ambiguous: see the M1 acceptance notes in
    /// <c>docs/plan-moteur-character-motion.md</c>).
    /// </summary>
    public long ExecutedFixedStepCount { get; private set; }

    /// <summary>
    /// How late the step that runs now is on the end of the current <see cref="Update"/>, in seconds: the time the fixed-step
    /// accumulator still holds after this step (the steps after it in the same update, and the remainder carried to the next
    /// one). Valid during <see cref="BeforeStep"/> and <see cref="AfterStep"/>; 0 outside a step and in the variable-step mode,
    /// where a step ends with its frame. When <see cref="MaxStepsPerFrame"/> is reached the remainder is dropped, so only the
    /// steps still to run count. A game that draws its characters interpolated validates the step of its clock in
    /// <see cref="AfterStep"/> with <c>clock.Commit(CurrentStepLateSeconds)</c> (ADR-0350).
    /// </summary>
    public float CurrentStepLateSeconds { get; private set; }

    /// <summary>
    /// Called once per step, at the start of the step, before any motion is computed: the place for a game to run its scripts
    /// before the movement. The argument is the duration of the step in seconds. In the variable-step mode (<see cref="FixedTimeStep"/>
    /// is 0) a step is a whole frame. Raising it allocates nothing.
    /// </summary>
    public event Action<float> BeforeStep;

    /// <summary>
    /// Called once per step, at the end of the step, after the controllers and the animation bridges were updated and the
    /// completed requests removed: the place for a game to read the results of the movement. The argument is the duration of
    /// the step in seconds. Raising it allocates nothing.
    /// </summary>
    public event Action<float> AfterStep;

    public ICharacterMotionHandle MoveTo(Entity entity, Vector3 destination, CharacterMoveToOptions options, object owner = null)
    {
        ArgumentNullException.ThrowIfNull(entity);
        options.Validate();

        CharacterControllerComponent controller = entity.GetComponent<CharacterControllerComponent>()
            ?? throw new InvalidOperationException($"MoveTo target entity '{entity.Name}' has no CharacterControllerComponent.");

        if (entity.RootComponent == null)
        {
            throw new InvalidOperationException($"MoveTo target entity '{entity.Name}' has no root component.");
        }

        var request = new CharacterMoveToRequest(this, owner, entity, controller, destination, null, options);
        _moveToRequests.Add(request);
        request.Begin();
        return request;
    }

    /// <summary>
    /// Moves <paramref name="entity"/> toward <paramref name="target"/>, whose position is read again at each step, so the
    /// request follows a target that moves. It ends, without arrival, when the target has no root component any more.
    /// </summary>
    public ICharacterMotionHandle MoveTo(Entity entity, Entity target, CharacterMoveToOptions options, object owner = null)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(target);
        options.Validate();

        CharacterControllerComponent controller = entity.GetComponent<CharacterControllerComponent>()
            ?? throw new InvalidOperationException($"MoveTo target entity '{entity.Name}' has no CharacterControllerComponent.");

        if (entity.RootComponent == null)
        {
            throw new InvalidOperationException($"MoveTo target entity '{entity.Name}' has no root component.");
        }

        if (target.RootComponent == null)
        {
            throw new InvalidOperationException($"MoveTo followed entity '{target.Name}' has no root component.");
        }

        var request = new CharacterMoveToRequest(this, owner, entity, controller, target.RootComponent.Position, target, options);
        _moveToRequests.Add(request);
        request.Begin();
        return request;
    }

    /// <summary>
    /// A group of entities was translated by <paramref name="offset"/> (<c>World.ShiftEntities</c>, ADR-0323): the destination
    /// of each request in progress of a shifted entity is translated with it, because the scenery it aims at is duplicated. A
    /// request that follows another entity is left alone: it reads the position of its target again at each step.
    /// </summary>
    internal void ShiftMoveToRequests(HashSet<Entity> shiftedEntities, Vector3 offset)
    {
        for (int index = 0; index < _moveToRequests.Count; index++)
        {
            CharacterMoveToRequest request = _moveToRequests[index];
            if (request.IsActive && shiftedEntities.Contains(request.Entity))
            {
                request.Shift(offset);
            }
        }
    }

    public void Cancel(ICharacterMotionHandle handle)
    {
        if (handle is CharacterMoveToRequest request)
        {
            request.Cancel();
        }
    }

    public void CancelOwner(object owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        for (int index = 0; index < _moveToRequests.Count; index++)
        {
            CharacterMoveToRequest request = _moveToRequests[index];
            if (ReferenceEquals(request.Owner, owner))
            {
                request.Cancel();
            }
        }
    }

    public bool HasRequestsFor(object owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        for (int index = 0; index < _moveToRequests.Count; index++)
        {
            CharacterMoveToRequest request = _moveToRequests[index];
            if (request.IsActive && ReferenceEquals(request.Owner, owner))
            {
                return true;
            }
        }

        return false;
    }

    public void Update(FrameTime frameTime)
    {
        // ADR-0531: a world whose physics components are not updated (the one edited in the editor) moves no character:
        // gravity would otherwise move what is being authored, and be saved.
        if (_world.ExecutionPolicy is { UpdatePhysicsComponents: false })
        {
            return;
        }

        float elapsedTime = frameTime.DeltaTime;
        if (elapsedTime <= 0f)
        {
            return;
        }

        if (FixedTimeStep <= 0f)
        {
            RunStep(elapsedTime);
            return;
        }

        // Fixed-step mode (opt-in, M-1): accumulate real time and run whole steps of
        // FixedTimeStep, carrying the remainder forward - never zeroing it except when
        // MaxStepsPerFrame is hit below. This is the same accumulate/carry shape as
        // AlundraLogicClock.TicksThisFrame in the parent repository, applied here to the
        // character motion system itself instead of to a game-specific script clock.
        _fixedStepAccumulator += elapsedTime;

        // Reaching the cap drops the remainder: the last step run is then the one at the end of this update.
        bool reachesCap = _fixedStepAccumulator >= FixedTimeStep * MaxStepsPerFrame;
        int stepsThisFrame = 0;
        while (_fixedStepAccumulator >= FixedTimeStep && stepsThisFrame < MaxStepsPerFrame)
        {
            _fixedStepAccumulator -= FixedTimeStep;
            CurrentStepLateSeconds = reachesCap
                ? (MaxStepsPerFrame - 1 - stepsThisFrame) * FixedTimeStep
                : MathF.Max(0f, _fixedStepAccumulator);
            try
            {
                RunStep(FixedTimeStep);
            }
            finally
            {
                CurrentStepLateSeconds = 0f;
            }

            stepsThisFrame++;
            ExecutedFixedStepCount++;
        }

        if (stepsThisFrame >= MaxStepsPerFrame)
        {
            _fixedStepAccumulator = 0f;
        }
    }

    // Runs the same sequence as before fixed-step mode existed, once per step, whether that step
    // is the whole (variable) frame delta in disabled mode or one FixedTimeStep slice in enabled
    // mode. See this system's per-step-vs-per-frame decision, documented on Update above the
    // fixed-step loop.
    //
    // Per-step-vs-per-frame decision (bounded choice left to the implementor by the plan): every
    // agent/driver here runs ONCE PER FIXED STEP (one step = one full simulation frame), not once
    // per real frame. Checked each one against running N times at dt=FixedTimeStep instead of once
    // at dt=elapsedTime:
    //  - navigation/steering agents and the managed MoveTo/legacy/navigation drivers only ever
    //    accumulate `elapsedTime` linearly (arrival tests, timeouts, path progress) - running them
    //    N times at dt each sums to the same total elapsed time as running once at N*dt, so they are
    //    insensitive to the split.
    //  - the navigation agent latches its path request rather than re-issuing it every call, so
    //    repeated per-step calls do not re-trigger pathfinding.
    //  - SteeringPhysicsBridgeComponent integrates a physics body; integrating N sub-steps at a
    //    smaller fixed dt is strictly more accurate than one larger variable step, not less.
    //  - the root-motion bridge consumes the frame's animation-driven delta on its first call and
    //    reports zero afterwards, so extra per-step calls within the same frame are harmless no-ops
    //    for it.
    // No component inspected depends on being called exactly once per rendered frame with the full
    // frame delta, so per-step execution (the plan's proposed default) is used, with no per-frame-only
    // exception carved out.
    //
    // P3 deviation (documented and accepted, see the plan's M1 entry): the steering spatial index
    // (UniformGridSteeringSpatialIndex) is rebuilt once per World.UpdateSequence, and Bepu bodies are
    // stepped by PhysicsSystemComponent outside World.Update - both happen once per rendered frame,
    // not once per fixed step. Under fixed-step mode, the extra sub-steps of a frame therefore see a
    // steering index and physics bodies that are up to one step stale. Accepted because it is opt-in
    // and has no effect on a world without steering agents or physics-driven ground (e.g. the 389
    // intro, whose ground comes from an ICollisionField); revisit if a game enables fixed-step mode
    // together with steering agents or moving rigid platforms.
    private void RunStep(float elapsedTime)
    {
        BeforeStep?.Invoke(elapsedTime);

        _commands.Clear();

        UpdateNavigationAgents(elapsedTime);
        UpdateSteeringAgents(elapsedTime);
        UpdateSteeringPhysicsBridges(elapsedTime);
        UpdateManagedMoveToRequests(elapsedTime);
        UpdateLegacyMoveToDrivers(elapsedTime);
        UpdateNavigationDrivers(elapsedTime);
        UpdateSteeringBridges(elapsedTime);
        UpdateRootMotionBridges(elapsedTime);
        ApplyCommands();
        UpdateControllers(elapsedTime);
        _world.SegmentTriggers.Evaluate(_controllers);
        _world.GroundRegions.Evaluate(_controllers);
        UpdateAnimationBridges(elapsedTime);
        RemoveCompletedMoveToRequests();

        AfterStep?.Invoke(elapsedTime);
    }

    public void Clear()
    {
        for (int index = 0; index < _moveToRequests.Count; index++)
        {
            _moveToRequests[index].Cancel();
        }

        _fixedStepAccumulator = 0f;

        for (int index = 0; index < _controllers.Count; index++)
        {
            _controllers[index].GroundRegionMemberships.Clear();
        }

        _controllers.Clear();
        _navigationAgents.Clear();
        _steeringAgents.Clear();
        _steeringPhysicsBridges.Clear();
        _legacyMoveToDrivers.Clear();
        _navigationDrivers.Clear();
        _steeringBridges.Clear();
        _rootMotionBridges.Clear();
        _animationBridges.Clear();
        _moveToRequests.Clear();
        _commands.Clear();
    }

    private void Submit(CharacterMotionCommand command)
    {
        if (_commands.TryGetValue(command.Controller, out CharacterMotionCommand existing)
            && existing.Authority >= command.Authority)
        {
            return;
        }

        _commands[command.Controller] = command;
    }

    private void UpdateNavigationAgents(float elapsedTime)
    {
        for (int index = 0; index < _navigationAgents.Count; index++)
        {
            _navigationAgents[index].Update(elapsedTime);
        }
    }

    private void UpdateSteeringAgents(float elapsedTime)
    {
        for (int index = 0; index < _steeringAgents.Count; index++)
        {
            _steeringAgents[index].Update(elapsedTime);
        }
    }

    private void UpdateSteeringPhysicsBridges(float elapsedTime)
    {
        for (int index = 0; index < _steeringPhysicsBridges.Count; index++)
        {
            _steeringPhysicsBridges[index].Update(elapsedTime);
        }
    }

    private void UpdateManagedMoveToRequests(float elapsedTime)
    {
        for (int index = 0; index < _moveToRequests.Count; index++)
        {
            CharacterMoveToRequest request = _moveToRequests[index];
            if (request.TryBuildCommand(elapsedTime, out CharacterMotionCommand command))
            {
                Submit(command);
            }
        }
    }

    private void UpdateLegacyMoveToDrivers(float elapsedTime)
    {
        for (int index = 0; index < _legacyMoveToDrivers.Count; index++)
        {
            if (_legacyMoveToDrivers[index].TryBuildMotionCommand(elapsedTime, out CharacterMotionCommand command))
            {
                Submit(command);
            }
        }
    }

    private void UpdateNavigationDrivers(float elapsedTime)
    {
        for (int index = 0; index < _navigationDrivers.Count; index++)
        {
            if (_navigationDrivers[index].TryBuildMotionCommand(elapsedTime, out CharacterMotionCommand command))
            {
                Submit(command);
            }
        }
    }

    private void UpdateSteeringBridges(float elapsedTime)
    {
        for (int index = 0; index < _steeringBridges.Count; index++)
        {
            if (_steeringBridges[index].TryBuildMotionCommand(elapsedTime, out CharacterMotionCommand command))
            {
                Submit(command);
            }
        }
    }

    private void UpdateRootMotionBridges(float elapsedTime)
    {
        for (int index = 0; index < _rootMotionBridges.Count; index++)
        {
            _rootMotionBridges[index].Update(elapsedTime);
        }
    }

    private void ApplyCommands()
    {
        foreach (KeyValuePair<CharacterControllerComponent, CharacterMotionCommand> pair in _commands)
        {
            pair.Value.Apply();
        }
    }

    private void UpdateControllers(float elapsedTime)
    {
        for (int index = 0; index < _controllers.Count; index++)
        {
            _controllers[index].Update(elapsedTime);
        }
    }

    private void UpdateAnimationBridges(float elapsedTime)
    {
        for (int index = 0; index < _animationBridges.Count; index++)
        {
            _animationBridges[index].Update(elapsedTime);
        }
    }

    //  The mode to give back that a request in progress on this controller holds: that of before the first of them.
    private bool TryGetModeBeforeActiveRequest(CharacterControllerComponent controller, out CharacterControlMode mode)
    {
        for (int index = 0; index < _moveToRequests.Count; index++)
        {
            if (_moveToRequests[index].TryGetPreviousMode(controller, out mode))
            {
                return true;
            }
        }

        mode = default;
        return false;
    }

    private void RemoveCompletedMoveToRequests()
    {
        for (int index = _moveToRequests.Count - 1; index >= 0; index--)
        {
            if (!_moveToRequests[index].IsActive)
            {
                _moveToRequests.RemoveAt(index);
            }
        }
    }

    /// <summary>
    /// Registers a driven component, called by the component in its <c>OnEnable</c> (ADR-0257): the system drives only
    /// what is registered, that is the active components. Idempotent.
    /// </summary>
    internal void Register(EntityComponent component)
    {
        RegisterComponent(component);
    }

    /// <summary>
    /// Withdraws a driven component, called by the component in its <c>OnDisable</c>. Idempotent, and a no-op once the
    /// system was cleared: <c>World.Clear</c> clears the runtime systems before the entities leave, so the components
    /// withdraw from an empty system.
    /// </summary>
    internal void Unregister(EntityComponent component)
    {
        UnregisterComponent(component);
    }

    private void RegisterComponent(EntityComponent component)
    {
        switch (component)
        {
            case CharacterControllerComponent controller:
                AddUnique(_controllers, controller);
                break;
            case NavigationAgentComponent navigationAgent:
                AddUnique(_navigationAgents, navigationAgent);
                break;
            case SteeringAgentComponent steeringAgent:
                AddUnique(_steeringAgents, steeringAgent);
                break;
            case SteeringPhysicsBridgeComponent steeringPhysicsBridge:
                AddUnique(_steeringPhysicsBridges, steeringPhysicsBridge);
                break;
            case CharacterControllerMoveToDriverComponent moveToDriver:
                AddUnique(_legacyMoveToDrivers, moveToDriver);
                break;
            case CharacterControllerNavigationDriverComponent navigationDriver:
                AddUnique(_navigationDrivers, navigationDriver);
                break;
            case CharacterControllerSteeringBridgeComponent steeringBridge:
                AddUnique(_steeringBridges, steeringBridge);
                break;
            case CharacterControllerRootMotionBridgeComponent rootMotionBridge:
                AddUnique(_rootMotionBridges, rootMotionBridge);
                break;
            case CharacterControllerAnimationBridgeComponent animationBridge:
                AddUnique(_animationBridges, animationBridge);
                break;
        }
    }

    private void UnregisterComponent(EntityComponent component)
    {
        switch (component)
        {
            case CharacterControllerComponent controller:
                _controllers.Remove(controller);
                controller.GroundRegionMemberships.Clear();
                break;
            case NavigationAgentComponent navigationAgent:
                _navigationAgents.Remove(navigationAgent);
                break;
            case SteeringAgentComponent steeringAgent:
                _steeringAgents.Remove(steeringAgent);
                break;
            case SteeringPhysicsBridgeComponent steeringPhysicsBridge:
                _steeringPhysicsBridges.Remove(steeringPhysicsBridge);
                break;
            case CharacterControllerMoveToDriverComponent moveToDriver:
                _legacyMoveToDrivers.Remove(moveToDriver);
                break;
            case CharacterControllerNavigationDriverComponent navigationDriver:
                _navigationDrivers.Remove(navigationDriver);
                break;
            case CharacterControllerSteeringBridgeComponent steeringBridge:
                _steeringBridges.Remove(steeringBridge);
                break;
            case CharacterControllerRootMotionBridgeComponent rootMotionBridge:
                _rootMotionBridges.Remove(rootMotionBridge);
                break;
            case CharacterControllerAnimationBridgeComponent animationBridge:
                _animationBridges.Remove(animationBridge);
                break;
        }
    }

    private static void AddUnique<T>(List<T> components, T component)
        where T : class
    {
        for (int index = 0; index < components.Count; index++)
        {
            if (ReferenceEquals(components[index], component))
            {
                return;
            }
        }

        components.Add(component);
    }

    private sealed class CharacterMoveToRequest : ICharacterMotionHandle
    {
        private readonly CharacterMotionSystem _system;
        private readonly Entity _entity;
        private readonly CharacterControllerComponent _controller;
        private readonly CharacterMoveToOptions _options;
        private readonly Entity _followedEntity;
        private CharacterControlMode _previousControlMode;
        private float _elapsedSeconds;
        private bool _hasPreviousControlMode;

        public CharacterMoveToRequest(
            CharacterMotionSystem system,
            object owner,
            Entity entity,
            CharacterControllerComponent controller,
            Vector3 destination,
            Entity followedEntity,
            CharacterMoveToOptions options)
        {
            _system = system;
            Owner = owner;
            _entity = entity;
            _controller = controller;
            Destination = destination;
            _followedEntity = followedEntity;
            _options = options;
        }

        public object Owner { get; }

        public Entity Entity => _entity;

        /// <summary>Translates the fixed destination of the request; one that follows an entity reads it again at each step.</summary>
        public void Shift(Vector3 offset)
        {
            if (_followedEntity == null)
            {
                Destination += offset;
            }
        }

        /// <summary>The point the request goes to: the one given at the start, or the last position read of the followed entity.</summary>
        public Vector3 Destination { get; private set; }

        public bool IsActive { get; private set; }

        public bool HasCompleted { get; private set; }

        public bool HasReachedDestination { get; private set; }

        public bool HasTimedOut { get; private set; }

        public bool TryGetPreviousMode(CharacterControllerComponent controller, out CharacterControlMode mode)
        {
            mode = _previousControlMode;
            return IsActive && ReferenceEquals(_controller, controller);
        }

        public void Begin()
        {
            _elapsedSeconds = 0f;
            HasCompleted = false;
            HasReachedDestination = false;
            HasTimedOut = false;
            // A request that joins another one on the same controller gives back the mode of before the first one, not the
            // mode that one set.
            _previousControlMode = _system.TryGetModeBeforeActiveRequest(_controller, out CharacterControlMode modeBefore)
                ? modeBefore
                : _controller.ControlMode;
            _hasPreviousControlMode = true;
            IsActive = true;
            _controller.SetControlMode(_options.ControlMode);
        }

        public void Cancel()
        {
            Complete(reachedDestination: false, timedOut: false);
        }

        public bool TryBuildCommand(float elapsedTime, out CharacterMotionCommand command)
        {
            command = default;
            if (!IsActive)
            {
                return false;
            }

            if (_controller.Owner?.RootComponent == null)
            {
                Complete(reachedDestination: false, timedOut: false);
                return false;
            }

            if (_options.TimeoutSeconds > 0f)
            {
                _elapsedSeconds += Math.Max(0f, elapsedTime);
                if (_elapsedSeconds >= _options.TimeoutSeconds)
                {
                    Complete(reachedDestination: false, timedOut: true);
                    return false;
                }
            }

            // A request is not driven while its controller is inactive (disabled entity or parent, ADR-0256): it waits,
            // its timeout still counts, and it ends by itself when the controller leaves the world (no owner above).
            if (!_controller.IsActiveInWorld)
            {
                return false;
            }

            if (_followedEntity != null)
            {
                if (_followedEntity.RootComponent == null)
                {
                    Complete(reachedDestination: false, timedOut: false);
                    return false;
                }

                Destination = _followedEntity.RootComponent.Position;
            }

            // The intent maps (x, y) onto (h1, -h2): the horizontal axes are those the controller moves on (those of the field
            // ones in the heading mode, else those of the simulation space policy), so that this is (X, -Z) in a Y-up world.
            _controller.GetMotionAxes(out _, out Vector3 horizontal1, out Vector3 horizontal2);
            Vector3 position = _entity.RootComponent!.Position;
            Vector3 toDestination = Destination - position;
            Vector2 intent = new(Vector3.Dot(toDestination, horizontal1), -Vector3.Dot(toDestination, horizontal2));
            float stoppingDistance = _options.ArrivalRadius > 0f
                ? _options.ArrivalRadius + (_followedEntity?.GetComponent<SolidCylinderComponent>()?.Radius ?? 0f)
                : Math.Max(_options.StoppingDistance, CompletionEpsilon);

            if (intent.LengthSquared() <= stoppingDistance * stoppingDistance)
            {
                Complete(reachedDestination: true, timedOut: false);
                return false;
            }

            if (_options.JumpToTargetWithinStep && _controller.IsOnWalkMeshWorld)
            {
                float step = _controller.Settings.MaxHorizontalSpeed * Math.Max(0f, elapsedTime);
                if (intent.LengthSquared() <= step * step && _controller.TryJumpOnWalkMesh(Destination))
                {
                    Complete(reachedDestination: true, timedOut: false);
                    return false;
                }

                intent.Normalize();
            }
            else if (intent.LengthSquared() > 1f)
            {
                intent.Normalize();
            }

            command = new CharacterMotionCommand(
                _controller,
                intent,
                _options.ControlMode,
                CharacterMotionAuthority.Cutscene);
            return true;
        }

        private void Complete(bool reachedDestination, bool timedOut)
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
            HasCompleted = true;
            HasReachedDestination = reachedDestination;
            HasTimedOut = timedOut;
            _controller.Stop();

            if (_hasPreviousControlMode)
            {
                _controller.SetControlMode(_previousControlMode);
            }

            _hasPreviousControlMode = false;
        }
    }
}