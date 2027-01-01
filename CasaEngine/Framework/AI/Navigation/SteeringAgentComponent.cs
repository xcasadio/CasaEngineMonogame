using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using System.Diagnostics;

namespace CasaEngine.Framework.AI.Navigation;

public readonly struct SteeringNeighborSnapshot
{
    public SteeringNeighborSnapshot(Entity entity, Vector3 position, Vector3 velocity, Vector3 forward, float collisionRadius)
        : this(entity, position, velocity, forward, SteeringForceVector.Zero, SteeringForceVector.Zero, SteeringForceVector.Zero, false, collisionRadius)
    {
    }

    public SteeringNeighborSnapshot(Entity entity, Vector3 position, Vector3 velocity, Vector3 forward)
        : this(entity, position, velocity, forward, SteeringForceVector.Zero, SteeringForceVector.Zero, SteeringForceVector.Zero, false, 0.0f)
    {
    }

    public SteeringNeighborSnapshot(Entity entity, Vector3 position, Vector3 velocity, Vector3 forward, SteeringForceVector precisePosition, SteeringForceVector preciseVelocity, SteeringForceVector preciseHeading, float collisionRadius)
        : this(entity, position, velocity, forward, precisePosition, preciseVelocity, preciseHeading, true, collisionRadius)
    {
    }

    public SteeringNeighborSnapshot(Entity entity, Vector3 position, Vector3 velocity, Vector3 forward, SteeringForceVector precisePosition, SteeringForceVector preciseVelocity, SteeringForceVector preciseHeading)
        : this(entity, position, velocity, forward, precisePosition, preciseVelocity, preciseHeading, true, 0.0f)
    {
    }

    private SteeringNeighborSnapshot(Entity entity, Vector3 position, Vector3 velocity, Vector3 forward, SteeringForceVector precisePosition, SteeringForceVector preciseVelocity, SteeringForceVector preciseHeading, bool hasPreciseKinematics, float collisionRadius)
    {
        Entity = entity;
        Position = position;
        Velocity = velocity;
        Forward = forward;
        PrecisePosition = precisePosition;
        PreciseVelocity = preciseVelocity;
        PreciseHeading = preciseHeading;
        HasPreciseKinematics = hasPreciseKinematics;
        CollisionRadius = collisionRadius;
    }

    public Entity Entity { get; }

    public Vector3 Position { get; }

    public Vector3 Velocity { get; }

    public Vector3 Forward { get; }

    public SteeringForceVector PrecisePosition { get; }

    public SteeringForceVector PreciseVelocity { get; }

    public SteeringForceVector PreciseHeading { get; }

    public bool HasPreciseKinematics { get; }

    public float CollisionRadius { get; }
}

public sealed class SteeringAgentComponent : EntityComponent, IWorldSystemDrivenComponent
{
    // The force settings were chosen at 60 updates per second: the agent computes one command per sixtieth of a second,
    // whatever the update rate (ADR-0589).
    private const float StepInterval = 1f / 60f;
    private const int MaxStepsPerUpdate = 4;
    // Part of a step by which the accumulated time may fall short, so that rounding does not skip a step.
    private const float StepTolerance = 0.001f;

    private float _stepTime;
    private bool _hasStepped;

    private readonly List<SteeringBehaviorRuntime> _behaviors = [];
    private readonly List<Entity> _neighborCache = [];
    private readonly List<SteeringNeighborSnapshot> _neighborSnapshotCache = [];
    private readonly List<Entity> _boundedQueryCache = [];
    private readonly List<SteeringObstacleSnapshot> _obstacleQueryCache = [];
    private readonly List<SteeringWallSnapshot> _wallQueryCache = [];
    private readonly HashSet<Entity> _staticSpatialQueryDedupCache = [];
    private int _updateCount;
    private int _evaluationFrameId;
    private PhysicsBaseComponent _physicsComponent;
    private SceneComponent _sceneComponent;
    private bool _neighborCacheValid;
    private float _neighborCacheRadius;
    private Vector3 _neighborCacheOrigin;

    public SteeringAgentSettings Settings { get; } = new();

    public IReadOnlyList<SteeringBehaviorRuntime> Behaviors => _behaviors;

    public Vector3? TargetPosition { get; set; }

    public SteeringAgentKinematics Kinematics { get; private set; }

    public SteeringCommand CurrentCommand { get; private set; }

    public SteeringForceVector LastTotalForcePrecise { get; private set; }

    public Vector3 LastTotalForce { get; private set; }

    public SteeringForceVector LastDesiredVelocityPrecise { get; private set; }
    
    public Vector3 LastDesiredVelocity { get; private set; }

    public SteeringForceVector LastDesiredFacingPrecise { get; private set; } = new(1.0, 0.0, 0.0);

    public Vector3 LastDesiredFacing { get; private set; } = Vector3.Right;

    public int EvaluationFrameId => _evaluationFrameId;

    // True while the last update held no step: CurrentCommand is the one of an earlier update.
    internal bool KeptItsCommand { get; private set; }

    public override void Attach(Entity actor)
    {
        base.Attach(actor);
        ResolveDependencies();
        InvalidateNeighborCache();
        RefreshKinematics();
        CurrentCommand = SteeringCommand.None(Settings.OutputMode);
    }

    public override void InitializeWithWorld(Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        ResolveDependencies();
        InvalidateNeighborCache();
        RefreshKinematics();
    }

    // Driven by the motion system, and read by the steering index and neighbourhood service, only while active
    // (ADR-0256, ADR-0257).
    protected override void OnEnable()
    {
        base.OnEnable();
        _hasStepped = false;
        KeptItsCommand = false;
        Owner?.World?.CharacterMotion.Register(this);
        NotifyNeighborServicesOfActivityChange();
    }

    protected override void OnDisable()
    {
        KeptItsCommand = false;
        Owner?.World?.CharacterMotion.Unregister(this);
        NotifyNeighborServicesOfActivityChange();
        base.OnDisable();
    }

    private void NotifyNeighborServicesOfActivityChange()
    {
        Scene.World.WorldSpatialServices services = Owner?.World?.SpatialServices;
        (services?.SteeringIndex as UniformGridSteeringSpatialIndex)?.NotifyAgentActivityChanged();
        (services?.NeighborhoodService as UniformGridSteeringNeighborhoodService)?.NotifyAgentActivityChanged();
    }

    public override void Update(float elapsedTime)
    {
        bool capturePerformance = SteeringPerformanceDiagnostics.Enabled;
        long startTimestamp = capturePerformance ? Stopwatch.GetTimestamp() : 0L;

        try
        {
            InvalidateNeighborCache();
            RefreshKinematics();
            _evaluationFrameId++;
            int steps = TakeSteps(elapsedTime);
            KeptItsCommand = steps == 0;
            RunSteps(steps);
            _updateCount++;
        }
        finally
        {
            if (capturePerformance)
            {
                SteeringPerformanceDiagnostics.RecordAgentUpdate(
                    SteeringPerformanceDiagnostics.GetElapsedMilliseconds(startTimestamp));
            }
        }
    }

    // The whole steps that went by. The first update with elapsed time computes a command at once.
    private int TakeSteps(float elapsedTime)
    {
        if (elapsedTime <= 0.0f)
        {
            return 0;
        }

        _stepTime = _hasStepped ? _stepTime + elapsedTime : Math.Max(elapsedTime, StepInterval);
        _hasStepped = true;

        const float Due = StepInterval * (1f - StepTolerance);
        int steps = 0;
        while (steps < MaxStepsPerUpdate && _stepTime >= Due)
        {
            _stepTime -= StepInterval;
            steps++;
        }

        // The time beyond the steps of this update is dropped.
        if (_stepTime >= Due)
        {
            _stepTime = 0f;
        }

        return steps;
    }

    // Without a step, the command of the last one is kept.
    private void RunSteps(int steps)
    {
        for (int step = 0; step < steps; step++)
        {
            CurrentCommand = CalculateCommand(StepInterval);
            if (step < steps - 1)
            {
                EstimateNextStep(CurrentCommand);
            }
        }
    }

    // Between two steps of one update the body has not moved yet: the agent estimates the velocity and the position the
    // command would give it. The estimate stays in Kinematics and is never written to the body.
    private void EstimateNextStep(SteeringCommand command)
    {
        if (_physicsComponent == null || _physicsComponent.PhysicsType is not (PhysicsType.Kinetic or PhysicsType.Dynamic))
        {
            return;
        }

        SteeringPhysicsBridgeComponent bridge = Owner.GetComponent<SteeringPhysicsBridgeComponent>();

        // A character controller moves the entity from an intent: the velocity of the body does not follow the command.
        if (bridge == null && Owner.GetComponent<CharacterControllerComponent>() != null)
        {
            return;
        }

        // In its force mode the physics bridge integrates the force over the whole update: the force must be the one of
        // the velocity the body has now, so there is nothing to estimate.
        if (bridge != null && command.OutputMode == SteeringOutputMode.Force)
        {
            return;
        }

        Vector3 velocity = command.DesiredVelocity;
        if (bridge != null)
        {
            velocity.Z = 0.0f;
        }

        Vector3 forward = velocity.LengthSquared() > float.Epsilon ? Vector3.Normalize(velocity) : Kinematics.Forward;

        Kinematics = Kinematics with
        {
            Position = Kinematics.Position + velocity * StepInterval,
            Velocity = velocity,
            Forward = forward,
            Right = ResolveRight(forward),
        };
    }

    public void RegisterBehavior(SteeringBehaviorRuntime behavior)
    {
        for (int index = 0; index < _behaviors.Count; index++)
        {
            if (_behaviors[index].Name == behavior.Name)
            {
                _behaviors[index] = behavior;
                return;
            }
        }

        _behaviors.Add(behavior);
    }

    public bool RemoveBehavior(string name)
    {
        for (int index = 0; index < _behaviors.Count; index++)
        {
            if (_behaviors[index].Name == name)
            {
                _behaviors.RemoveAt(index);
                return true;
            }
        }

        return false;
    }

    public bool SetBehaviorEnabled(string name, bool enabled)
    {
        SteeringBehaviorRuntime behavior = GetBehavior(name);

        if (behavior == null)
        {
            return false;
        }

        behavior.IsEnabled = enabled;
        return true;
    }

    public bool SetBehaviorWeight(string name, float weight)
    {
        SteeringBehaviorRuntime behavior = GetBehavior(name);

        if (behavior == null)
        {
            return false;
        }

        behavior.Weight = weight;
        return true;
    }

    public SteeringBehaviorRuntime GetBehavior(string name)
    {
        for (int index = 0; index < _behaviors.Count; index++)
        {
            if (_behaviors[index].Name == name)
            {
                return _behaviors[index];
            }
        }

        return null;
    }

    public Entity FindEntity(string entityName)
    {
        if (Owner?.World == null || string.IsNullOrWhiteSpace(entityName))
        {
            return null;
        }

        for (int index = 0; index < Owner.World.Entities.Count; index++)
        {
            Entity entity = Owner.World.Entities[index];
            if (string.Equals(entity.Name, entityName, StringComparison.OrdinalIgnoreCase))
            {
                return entity;
            }
        }

        return null;
    }

    public IReadOnlyList<Entity> FindNeighborEntities(float radius)
    {
        if (Owner?.World == null || Owner == null)
        {
            return Array.Empty<Entity>();
        }

        EnsureNeighborCache(radius);
        return _neighborCache;
    }

    public IReadOnlyList<SteeringNeighborSnapshot> FindNeighborSnapshots(float radius)
    {
        if (Owner?.World == null || Owner == null)
        {
            return Array.Empty<SteeringNeighborSnapshot>();
        }

        EnsureNeighborCache(radius);
        return _neighborSnapshotCache;
    }

    public SteeringNeighborhoodAggregateContext GetNeighborhoodAggregate(in SteeringNeighborhoodAggregateQuery query)
    {
        if (Owner?.World == null || Owner == null)
        {
            return SteeringNeighborhoodAggregateContext.Empty;
        }

        return Owner.World.SpatialServices.NeighborhoodService.GetNeighborhoodAggregate(this, query);
    }

    private void EnsureNeighborCache(float radius)
    {
        if (Owner?.World == null || Owner == null)
        {
            _neighborCache.Clear();
            _neighborSnapshotCache.Clear();
            return;
        }

        if (_neighborCacheValid
            && Math.Abs(_neighborCacheRadius - radius) <= 0.01f
            && Vector3.DistanceSquared(_neighborCacheOrigin, Kinematics.Position) <= 0.0001f)
        {
            return;
        }

        bool capturePerformance = SteeringPerformanceDiagnostics.Enabled;
        long startTimestamp = capturePerformance ? Stopwatch.GetTimestamp() : 0L;

        _neighborCache.Clear();
        _neighborSnapshotCache.Clear();
        Owner.World.SpatialServices.SteeringIndex.QueryNeighbors(Owner, Kinematics.Position, radius, _neighborSnapshotCache, out int candidateCount, out int hitCount, out int windowCellCount, out int nonEmptyCellCount);
        for (int index = 0; index < _neighborSnapshotCache.Count; index++)
        {
            _neighborCache.Add(_neighborSnapshotCache[index].Entity);
        }

        _neighborCacheValid = true;
        _neighborCacheRadius = radius;
        _neighborCacheOrigin = Kinematics.Position;

        if (capturePerformance)
        {
            SteeringPerformanceDiagnostics.RecordNeighborQuery(
                SteeringPerformanceDiagnostics.GetElapsedMilliseconds(startTimestamp),
                candidateCount,
                hitCount,
                windowCellCount,
                nonEmptyCellCount);
        }
    }

    public IEnumerable<Entity> FindEntitiesByPredicate(Func<Entity, bool> predicate)
    {
        if (Owner?.World == null)
        {
            yield break;
        }

        for (int index = 0; index < Owner.World.Entities.Count; index++)
        {
            Entity entity = Owner.World.Entities[index];
            if (predicate(entity))
            {
                yield return entity;
            }
        }
    }

    public IReadOnlyList<Entity> FindEntitiesInBounds(BoundingBox bounds, Func<Entity, bool> filter)
    {
        if (Owner?.World == null)
        {
            return Array.Empty<Entity>();
        }

        _boundedQueryCache.Clear();
        Owner.World.QueryEntities(bounds, _boundedQueryCache, filter);
        return _boundedQueryCache;
    }

    public IReadOnlyList<SteeringObstacleSnapshot> FindObstacleSnapshotsInBounds(BoundingBox bounds)
    {
        if (Owner?.World == null)
        {
            return Array.Empty<SteeringObstacleSnapshot>();
        }

        Owner.World.SpatialServices.SteeringIndex.QueryObstacles(bounds, _obstacleQueryCache, _staticSpatialQueryDedupCache);
        return _obstacleQueryCache;
    }

    public IReadOnlyList<SteeringWallSnapshot> FindWallSnapshotsInBounds(BoundingBox bounds)
    {
        if (Owner?.World == null)
        {
            return Array.Empty<SteeringWallSnapshot>();
        }

        Owner.World.SpatialServices.SteeringIndex.QueryWalls(bounds, _wallQueryCache, _staticSpatialQueryDedupCache);
        return _wallQueryCache;
    }

    public bool TryGetEntityMotion(string entityName, out Vector3 position, out Vector3 velocity, out Vector3 forward)
    {
        return TryGetEntityMotion(FindEntity(entityName), out position, out velocity, out forward);
    }

    public bool TryGetEntityMotion(Entity entity, out Vector3 position, out Vector3 velocity, out Vector3 forward)
    {
        position = Vector3.Zero;
        velocity = Vector3.Zero;
        forward = Vector3.Right;

        if (entity == null)
        {
            return false;
        }

        SceneComponent sceneComponent = entity.RootComponent;
        PhysicsBaseComponent physicsComponent = entity.GetComponent<PhysicsBaseComponent>();

        if (sceneComponent == null)
        {
            return false;
        }

        position = sceneComponent.Position;
        ResolveEntityMotion(sceneComponent, physicsComponent, position, out velocity, out forward);
        return true;
    }

    internal static void ResolveEntityMotion(SceneComponent sceneComponent, PhysicsBaseComponent physicsComponent, Vector3 position, out Vector3 velocity, out Vector3 forward)
    {
        velocity = physicsComponent?.Velocity ?? Vector3.Zero;

        if (velocity.LengthSquared() > float.Epsilon)
        {
            forward = velocity;
        }
        else
        {
            forward = sceneComponent.WorldMatrixNoScale.Right;
        }

        if (forward.LengthSquared() <= float.Epsilon)
        {
            forward = Vector3.Right;
        }
        else
        {
            forward.Normalize();
        }
    }

    public bool TryGetCollisionRadius(Entity entity, out float radius)
    {
        return TryGetCollisionRadius(entity.GetComponent<CollisionComponent>(), out radius);
    }

    /// <summary>
    /// Radius of the first round fixture of a collision component: a sphere first, then a capsule.
    /// </summary>
    internal static bool TryGetCollisionRadius(CollisionComponent collisionComponent, out float radius)
    {
        radius = 0.0f;

        if (collisionComponent == null)
        {
            return false;
        }

        var fixtures = collisionComponent.Fixtures;

        for (int i = 0; i < fixtures.Count; i++)
        {
            if (fixtures[i].Shape is Sphere sphere)
            {
                radius = sphere.Radius;
                return true;
            }
        }

        for (int i = 0; i < fixtures.Count; i++)
        {
            if (fixtures[i].Shape is Capsule capsule)
            {
                radius = capsule.Radius;
                return true;
            }
        }

        return false;
    }

    public bool TryGetWallSegment(Entity entity, out Vector2 start, out Vector2 end)
    {
        start = Vector2.Zero;
        end = Vector2.Zero;

        if (TryGetWallProvider(entity, out ISteeringWallProvider wallProvider))
        {
            start = wallProvider.SteeringWallStart;
            end = wallProvider.SteeringWallEnd;
            return true;
        }

        return false;
    }

    public bool TryGetWallNormal(Entity entity, out Vector2 normal)
    {
        normal = Vector2.Zero;

        if (TryGetWallProvider(entity, out ISteeringWallProvider wallProvider))
        {
            normal = wallProvider.SteeringWallNormal;
            if (normal.LengthSquared() > float.Epsilon)
            {
                normal.Normalize();
                return true;
            }
        }

        return false;
    }

    public bool TryGetWallThickness(Entity entity, out float thickness)
    {
        thickness = 0.0f;

        if (TryGetWallProvider(entity, out ISteeringWallProvider wallProvider))
        {
            thickness = wallProvider.SteeringWallThickness;
            return true;
        }

        return false;
    }

    private static bool TryGetWallProvider(Entity entity, out ISteeringWallProvider wallProvider)
    {
        wallProvider = entity as ISteeringWallProvider ?? entity.GetComponent<ISteeringWallProvider>();
        return wallProvider != null;
    }

    public void RefreshKinematics()
    {
        ResolveDependencies();

        Vector3 position = _sceneComponent?.Position ?? Vector3.Zero;
        Vector3 velocity = _physicsComponent?.Velocity ?? Vector3.Zero;
        Vector3 forward = ResolveForward();
        Vector3 right = ResolveRight(forward);

        Kinematics = new SteeringAgentKinematics(
            position,
            velocity,
            forward,
            right,
            Settings.Mass,
            Settings.MaxSpeed,
            Settings.MaxForce,
            Settings.MaxTurnRate);
    }

    /// <summary>
    /// The command of one step of a sixtieth of a second from the current <see cref="Kinematics"/>:
    /// <see cref="Update"/> calls it once per step.
    /// </summary>
    public SteeringCommand CalculateCommand(float elapsedTime)
    {
        ResetBehaviorEvaluationState();

        SteeringForceVector totalForce = Settings.UsePrioritizedAccumulation
            ? CalculatePrioritizedForce(elapsedTime)
            : CalculateWeightedForce(elapsedTime);

        totalForce = totalForce.Truncate(Settings.MaxForce);

        SteeringForceVector desiredVelocity = totalForce;
        if (Settings.Mass > 0.0f)
        {
            SteeringForceVector acceleration = totalForce.Multiply(1.0 / Settings.Mass);
            desiredVelocity = new SteeringForceVector(
                Kinematics.Velocity.X + acceleration.X,
                Kinematics.Velocity.Y + acceleration.Y,
                Kinematics.Velocity.Z + acceleration.Z).Truncate(Settings.MaxSpeed);
        }
        else
        {
            desiredVelocity = desiredVelocity.Truncate(Settings.MaxSpeed);
        }

        double desiredVelocityLengthSquared = desiredVelocity.LengthSquared();
        SteeringForceVector desiredFacing = desiredVelocityLengthSquared > float.Epsilon
            ? desiredVelocity.Multiply(1.0 / Math.Sqrt(desiredVelocityLengthSquared))
            : new SteeringForceVector(Kinematics.Forward.X, Kinematics.Forward.Y, Kinematics.Forward.Z);

        LastTotalForcePrecise = totalForce;
        LastDesiredVelocityPrecise = desiredVelocity;
        LastDesiredFacingPrecise = desiredFacing;
        LastTotalForce = totalForce.ToVector3();
        LastDesiredVelocity = desiredVelocity.ToVector3();
        LastDesiredFacing = desiredFacing.ToVector3();

        return new SteeringCommand(LastTotalForce, LastDesiredVelocity, LastDesiredFacing, Settings.OutputMode);
    }

    private void ResetBehaviorEvaluationState()
    {
        for (int index = 0; index < _behaviors.Count; index++)
        {
            _behaviors[index].ResetEvaluationState();
        }
    }

    private SteeringForceVector CalculateWeightedForce(float elapsedTime)
    {
        double totalForceX = 0.0;
        double totalForceY = 0.0;
        double totalForceZ = 0.0;
        bool capturePerformance = SteeringPerformanceDiagnostics.Enabled;

        for (int index = 0; index < _behaviors.Count; index++)
        {
            SteeringBehaviorRuntime behavior = _behaviors[index];
            long behaviorStartTimestamp = capturePerformance ? Stopwatch.GetTimestamp() : 0L;
            SteeringForceVector behaviorForce = behavior.EvaluateAccurate(Kinematics, this, elapsedTime);
            if (capturePerformance)
            {
                SteeringPerformanceDiagnostics.RecordBehaviorEvaluation(
                    behavior.Name,
                    SteeringPerformanceDiagnostics.GetElapsedMilliseconds(behaviorStartTimestamp));
            }

            totalForceX += behaviorForce.X;
            totalForceY += behaviorForce.Y;
            totalForceZ += behaviorForce.Z;
        }

        return new SteeringForceVector(totalForceX, totalForceY, totalForceZ);
    }

    private SteeringForceVector CalculatePrioritizedForce(float elapsedTime)
    {
        double totalForceX = 0.0;
        double totalForceY = 0.0;
        double totalForceZ = 0.0;
        bool capturePerformance = SteeringPerformanceDiagnostics.Enabled;

        for (int index = 0; index < _behaviors.Count; index++)
        {
            SteeringBehaviorRuntime behavior = _behaviors[index];
            long behaviorStartTimestamp = capturePerformance ? Stopwatch.GetTimestamp() : 0L;
            SteeringForceVector behaviorForce = behavior.EvaluateAccurate(Kinematics, this, elapsedTime);
            if (capturePerformance)
            {
                SteeringPerformanceDiagnostics.RecordBehaviorEvaluation(
                    behavior.Name,
                    SteeringPerformanceDiagnostics.GetElapsedMilliseconds(behaviorStartTimestamp));
            }

            bool accumulated = TryAccumulateForce(ref totalForceX, ref totalForceY, ref totalForceZ, behaviorForce, Settings.MaxForce, behavior.Name);

            if (!accumulated)
            {
                break;
            }
        }

        return new SteeringForceVector(totalForceX, totalForceY, totalForceZ);
    }

    private static bool TryAccumulateForce(ref double runningTotalX, ref double runningTotalY, ref double runningTotalZ, SteeringForceVector forceToAdd, float maxForce, string behaviorName)
    {
        const double zeroForceTolerance = 1e-9;
        const double exhaustedRemainderTolerance = 1e-9;
        const double axisAlignedRatioTolerance = 0.022;
        const double negativeResidualSeparationXRatio = 0.93;
        const double nearExhaustedSeparationUpperXRatio = 0.945;

        double magnitudeSoFar = Math.Sqrt(runningTotalX * runningTotalX + runningTotalY * runningTotalY + runningTotalZ * runningTotalZ);
        double magnitudeRemaining = maxForce - magnitudeSoFar;

        double forceToAddX = forceToAdd.X;
        double forceToAddY = forceToAdd.Y;
        double forceToAddZ = forceToAdd.Z;
        double magnitudeToAdd = Math.Sqrt(forceToAddX * forceToAddX + forceToAddY * forceToAddY + forceToAddZ * forceToAddZ);
        if (magnitudeRemaining <= exhaustedRemainderTolerance)
        {
            if (magnitudeRemaining < -exhaustedRemainderTolerance || magnitudeToAdd > zeroForceTolerance)
            {
                return false;
            }

            if (behaviorName == "alignment" || behaviorName == "cohesion" || behaviorName == "wander")
            {
                return true;
            }

            if (behaviorName == "separation")
            {
                if (magnitudeRemaining < -exhaustedRemainderTolerance)
                {
                    return Math.Abs(runningTotalX) >= maxForce * negativeResidualSeparationXRatio;
                }

                double axisAlignedLimit = maxForce * axisAlignedRatioTolerance;
                return (magnitudeRemaining >= 0.0 &&
                        Math.Abs(runningTotalX) >= maxForce * negativeResidualSeparationXRatio &&
                        Math.Abs(runningTotalX) <= maxForce * nearExhaustedSeparationUpperXRatio) ||
                       Math.Abs(runningTotalX) <= axisAlignedLimit ||
                       Math.Abs(runningTotalY) <= axisAlignedLimit;
            }

            return false;
        }

        if (magnitudeToAdd <= zeroForceTolerance)
        {
            return true;
        }

        if (magnitudeToAdd < magnitudeRemaining)
        {
            runningTotalX += forceToAddX;
            runningTotalY += forceToAddY;
            runningTotalZ += forceToAddZ;
            return true;
        }

        double normalizedForceX = forceToAddX / magnitudeToAdd;
        double normalizedForceY = forceToAddY / magnitudeToAdd;
        double normalizedForceZ = forceToAddZ / magnitudeToAdd;
        runningTotalX += normalizedForceX * magnitudeRemaining;
        runningTotalY += normalizedForceY * magnitudeRemaining;
        runningTotalZ += normalizedForceZ * magnitudeRemaining;
        return true;
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        var block = element["settings"] as JObject;
        string owner = $"the settings of the steering agent '{element["name"]}'";
        if (NavigationSettingsJson.TryRead(block, "mass", owner, out float mass)) Settings.Mass = mass;
        if (NavigationSettingsJson.TryRead(block, "max_speed", owner, out float maxSpeed)) Settings.MaxSpeed = maxSpeed;
        if (NavigationSettingsJson.TryRead(block, "max_force", owner, out float maxForce)) Settings.MaxForce = maxForce;
        if (NavigationSettingsJson.TryRead(block, "max_turn_rate", owner, out float turnRate)) Settings.MaxTurnRate = turnRate;
        if (NavigationSettingsJson.TryRead(block, "output_mode", owner, out SteeringOutputMode mode)) Settings.OutputMode = mode;
        if (NavigationSettingsJson.TryRead(block, "use_prioritized_accumulation", owner, out bool prioritized)) Settings.UsePrioritizedAccumulation = prioritized;
        if (NavigationSettingsJson.TryRead(block, "neighborhood_participation_mask", owner, out uint mask)) Settings.NeighborhoodParticipationMask = mask;
    }

    // The target and the path points are fixed places of the scenery the entity leaves, which the game duplicates: they
    // go with it, like the destination of a MoveTo request (ADR-0323).
    internal override void OnEntityShifted(Vector3 offset)
    {
        TargetPosition += offset;

        for (int index = 0; index < _behaviors.Count; index++)
        {
            (_behaviors[index] as FollowPathSteeringBehaviorRuntime)?.ShiftWaypoints(offset);
        }
    }

    public override EntityComponent Clone()
    {
        SteeringAgentComponent clone = new();
        clone.Settings.Mass = Settings.Mass;
        clone.Settings.MaxSpeed = Settings.MaxSpeed;
        clone.Settings.MaxForce = Settings.MaxForce;
        clone.Settings.MaxTurnRate = Settings.MaxTurnRate;
        clone.Settings.OutputMode = Settings.OutputMode;
        clone.Settings.UsePrioritizedAccumulation = Settings.UsePrioritizedAccumulation;
        clone.Settings.NeighborhoodParticipationMask = Settings.NeighborhoodParticipationMask;
        clone.TargetPosition = TargetPosition;

        for (int index = 0; index < _behaviors.Count; index++)
        {
            clone.RegisterBehavior(_behaviors[index].Clone());
        }

        return clone;
    }

    private void ResolveDependencies()
    {
        if (Owner == null)
        {
            _physicsComponent = null;
            _sceneComponent = null;
            return;
        }

        _sceneComponent ??= Owner.RootComponent;

        _physicsComponent ??= Owner.GetComponent<PhysicsBaseComponent>();
    }

    private void InvalidateNeighborCache()
    {
        _neighborCache.Clear();
        _neighborSnapshotCache.Clear();
        _neighborCacheValid = false;
        _neighborCacheRadius = 0.0f;
        _neighborCacheOrigin = Vector3.Zero;
    }

    private Vector3 ResolveForward()
    {
        if (_physicsComponent?.Velocity.LengthSquared() > float.Epsilon)
        {
            return Vector3.Normalize(_physicsComponent.Velocity);
        }

        if (_sceneComponent != null)
        {
            Vector3 forward = _sceneComponent.WorldMatrixNoScale.Right;
            if (forward.LengthSquared() > float.Epsilon)
            {
                return Vector3.Normalize(forward);
            }
        }

        return Vector3.Right;
    }

    private static Vector3 ResolveRight(Vector3 forward)
    {
        Vector3 right = Vector3.Cross(Vector3.UnitZ, forward);

        if (right.LengthSquared() <= float.Epsilon)
        {
            return Vector3.Right;
        }

        return Vector3.Normalize(right);
    }
}