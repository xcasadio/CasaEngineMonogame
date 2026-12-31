using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using GameWorld = CasaEngine.Framework.Scene.World.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.AI.Navigation;

public sealed class UniformGridSteeringSpatialIndex : ISteeringSpatialIndex2D
{
    public const float DefaultCellSize = 96.0f;

    private readonly record struct ObstacleProviderRegistration(Entity Owner, ISteeringObstacleProvider Provider);

    private readonly record struct WallProviderRegistration(Entity Owner, ISteeringWallProvider Provider);

    private readonly GameWorld _world;
    private readonly float _cellSize;
    private readonly Dictionary<long, List<SteeringNeighborSnapshot>> _neighborCells = [];
    private readonly Stack<List<SteeringNeighborSnapshot>> _freeNeighborCells = [];
    private readonly Dictionary<long, List<SteeringObstacleSnapshot>> _obstacleCells = [];
    private readonly Dictionary<long, List<SteeringWallSnapshot>> _wallCells = [];
    private readonly List<ObstacleProviderRegistration> _obstacleProviders = [];
    private readonly List<WallProviderRegistration> _wallProviders = [];
    private readonly Stack<List<SteeringObstacleSnapshot>> _freeObstacleCells = [];
    private readonly Stack<List<SteeringWallSnapshot>> _freeWallCells = [];

    // What the static grids were built from, in the order of the registrations.
    private readonly List<SteeringObstacleSnapshot> _builtObstacles = [];
    private readonly List<SteeringWallSnapshot> _builtWalls = [];

    private bool _staticIndexDirty = true;
    private int _checkedUpdateSequence = -1;
    private int _builtNeighborUpdateSequence = -1;

    public UniformGridSteeringSpatialIndex(GameWorld world, float cellSize = DefaultCellSize)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _cellSize = cellSize > 1.0f ? cellSize : DefaultCellSize;

        // The index listens to nothing (ADR-0257): the obstacle and wall providers register in OnEnable and withdraw in
        // OnDisable, and an agent tells it when it becomes active or inactive; so a disabled provider or agent is never
        // in a query, and clearing a world, which disables everything, empties the index.
    }

    /// <summary>The index of the world of <paramref name="owner"/>, or null when it has none or is not the uniform grid.</summary>
    internal static UniformGridSteeringSpatialIndex Of(Entity owner)
    {
        return owner?.World?.SpatialServices?.SteeringIndex as UniformGridSteeringSpatialIndex;
    }

    /// <summary>
    /// Registers an obstacle or wall provider (a component implementing <see cref="ISteeringObstacleProvider"/> or
    /// <see cref="ISteeringWallProvider"/>), called by the component in its <c>OnEnable</c>. Idempotent.
    /// </summary>
    internal void RegisterProvider(Entity owner, EntityComponent provider)
    {
        if (provider is ISteeringObstacleProvider obstacleProvider)
        {
            RegisterProvider(_obstacleProviders, new ObstacleProviderRegistration(owner, obstacleProvider), static registration => registration.Provider, ref _staticIndexDirty);
        }

        if (provider is ISteeringWallProvider wallProvider)
        {
            RegisterProvider(_wallProviders, new WallProviderRegistration(owner, wallProvider), static registration => registration.Provider, ref _staticIndexDirty);
        }
    }

    /// <summary>
    /// Withdraws a provider, called by the component in its <c>OnDisable</c>. Idempotent; nothing happens for a component
    /// that is not registered.
    /// </summary>
    internal void UnregisterProvider(EntityComponent provider)
    {
        RemoveRegistration(_obstacleProviders, provider, static registration => registration.Provider, ref _staticIndexDirty);
        RemoveRegistration(_wallProviders, provider, static registration => registration.Provider, ref _staticIndexDirty);
    }

    /// <summary>
    /// Told by a steering agent when it becomes active or inactive: the neighbour grid is rebuilt by the next query, which
    /// reads the active agents only (an agent is not stored here, the grid is rebuilt from the world every update).
    /// </summary>
    internal void NotifyAgentActivityChanged()
    {
        _builtNeighborUpdateSequence = -1;
    }

    public void PrepareForWorldUpdate()
    {
        RebuildNeighborIndex();
    }

    public void QueryNeighbors(Entity owner, Vector3 origin, float radius, List<SteeringNeighborSnapshot> results, out int candidateCount, out int hitCount, out int windowCellCount, out int nonEmptyCellCount)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(results);

        if (_builtNeighborUpdateSequence != _world.UpdateSequence)
        {
            RebuildNeighborIndex();
        }

        results.Clear();
        candidateCount = 0;
        hitCount = 0;
        windowCellCount = 0;
        nonEmptyCellCount = 0;

        float minX = origin.X - radius;
        float maxX = origin.X + radius;
        float minY = origin.Y - radius;
        float maxY = origin.Y + radius;
        int minCellX = ToCell(minX);
        int maxCellX = ToCell(maxX);
        int minCellY = ToCell(minY);
        int maxCellY = ToCell(maxY);
        windowCellCount = (maxCellX - minCellX + 1) * (maxCellY - minCellY + 1);

        for (int cellX = minCellX; cellX <= maxCellX; cellX++)
        {
            for (int cellY = minCellY; cellY <= maxCellY; cellY++)
            {
                if (!_neighborCells.TryGetValue(CombineCellKey(cellX, cellY), out List<SteeringNeighborSnapshot> cellSnapshots))
                {
                    continue;
                }

                nonEmptyCellCount++;

                for (int snapshotIndex = 0; snapshotIndex < cellSnapshots.Count; snapshotIndex++)
                {
                    SteeringNeighborSnapshot snapshot = cellSnapshots[snapshotIndex];
                    if (ReferenceEquals(snapshot.Entity, owner))
                    {
                        continue;
                    }

                    candidateCount++;

                    float dx = snapshot.Position.X - origin.X;
                    float dy = snapshot.Position.Y - origin.Y;
                    float effectiveRadius = radius + snapshot.CollisionRadius;
                    if (dx * dx + dy * dy >= effectiveRadius * effectiveRadius)
                    {
                        continue;
                    }

                    results.Add(snapshot);
                    hitCount++;
                }
            }
        }
    }

    public void QueryObstacles(BoundingBox bounds, List<SteeringObstacleSnapshot> results, HashSet<Entity> deduplicationSet)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(deduplicationSet);
        RebuildStaticIndexIfNeeded();
        Query(_obstacleCells, bounds, results, deduplicationSet, static snapshot => snapshot.Entity, static (list, snapshot) => list.Add(snapshot));
    }

    public void QueryWalls(BoundingBox bounds, List<SteeringWallSnapshot> results, HashSet<Entity> deduplicationSet)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(deduplicationSet);
        RebuildStaticIndexIfNeeded();
        Query(_wallCells, bounds, results, deduplicationSet, static snapshot => snapshot.Entity, static (list, snapshot) => list.Add(snapshot));
    }

    private void RebuildNeighborIndex()
    {
        ReleaseNeighborCells();
        int activeAgentCount = 0;
        int maxCellOccupancy = 0;

        for (int entityIndex = 0; entityIndex < _world.Entities.Count; entityIndex++)
        {
            Entity entity = _world.Entities[entityIndex];
            SteeringAgentComponent agent = entity.GetComponent<SteeringAgentComponent>();
            if (agent == null || !agent.IsActiveInWorld)
            {
                continue;
            }

            SceneComponent sceneComponent = entity.RootComponent;
            if (sceneComponent == null)
            {
                continue;
            }

            Vector3 position = sceneComponent.Position;
            Vector3 velocity;
            Vector3 forward;
            SteeringForceVector precisePosition = SteeringForceVector.Zero;
            SteeringForceVector preciseVelocity = SteeringForceVector.Zero;
            SteeringForceVector preciseHeading = SteeringForceVector.Zero;
            bool hasPreciseKinematics = false;

            if (entity.GetComponent<ISteeringPreciseKinematicsProvider>() is ISteeringPreciseKinematicsProvider preciseKinematicsProvider)
            {
                precisePosition = preciseKinematicsProvider.SteeringPrecisePosition;
                preciseVelocity = preciseKinematicsProvider.SteeringPreciseVelocity;
                preciseHeading = preciseKinematicsProvider.SteeringPreciseHeading;
                position = precisePosition.ToVector3();
                velocity = preciseVelocity.ToVector3();
                forward = preciseHeading.ToVector3();
                hasPreciseKinematics = true;
            }
            else
            {
                PhysicsBaseComponent physicsComponent = entity.GetComponent<PhysicsBaseComponent>();
                SteeringAgentComponent.ResolveEntityMotion(sceneComponent, physicsComponent, position, out velocity, out forward);
            }

            float collisionRadius = 0.0f;
            SteeringAgentComponent.TryGetCollisionRadius(entity.GetComponent<CollisionComponent>(), out collisionRadius);

            SteeringNeighborSnapshot snapshot = hasPreciseKinematics
                ? new SteeringNeighborSnapshot(entity, position, velocity, forward, precisePosition, preciseVelocity, preciseHeading, collisionRadius)
                : new SteeringNeighborSnapshot(entity, position, velocity, forward, collisionRadius);

            int cellX = ToCell(position.X);
            int cellY = ToCell(position.Y);
            long cellKey = CombineCellKey(cellX, cellY);
            if (!_neighborCells.TryGetValue(cellKey, out List<SteeringNeighborSnapshot> cellSnapshots))
            {
                if (!_freeNeighborCells.TryPop(out cellSnapshots))
                {
                    cellSnapshots = [];
                }

                _neighborCells.Add(cellKey, cellSnapshots);
            }

            cellSnapshots.Add(snapshot);
            activeAgentCount++;
            if (cellSnapshots.Count > maxCellOccupancy)
            {
                maxCellOccupancy = cellSnapshots.Count;
            }
        }

        double averageOccupancy = _neighborCells.Count > 0
            ? (double)activeAgentCount / _neighborCells.Count
            : 0.0;

        SteeringPerformanceDiagnostics.RecordNeighborGridBuild(
            _neighborCells.Count,
            averageOccupancy,
            maxCellOccupancy);

        _builtNeighborUpdateSequence = _world.UpdateSequence;
    }

    // Only the occupied cells stay in the dictionary; the lists of the previous update are emptied and used again.
    private void ReleaseNeighborCells()
    {
        foreach (KeyValuePair<long, List<SteeringNeighborSnapshot>> cell in _neighborCells)
        {
            cell.Value.Clear();
            _freeNeighborCells.Push(cell.Value);
        }

        _neighborCells.Clear();
    }

    private void RebuildStaticIndexIfNeeded()
    {
        // A provider moves without telling: once per world update, the providers are compared with what was read of them.
        if (!_staticIndexDirty && _checkedUpdateSequence != _world.UpdateSequence)
        {
            _staticIndexDirty = HasAProviderChanged();
        }

        _checkedUpdateSequence = _world.UpdateSequence;

        if (!_staticIndexDirty)
        {
            return;
        }

        ReleaseCells(_obstacleCells, _freeObstacleCells);
        ReleaseCells(_wallCells, _freeWallCells);
        _builtObstacles.Clear();
        _builtWalls.Clear();

        for (int registrationIndex = 0; registrationIndex < _obstacleProviders.Count; registrationIndex++)
        {
            SteeringObstacleSnapshot snapshot = ReadObstacle(_obstacleProviders[registrationIndex]);
            _builtObstacles.Add(snapshot);
            Add(_obstacleCells, _freeObstacleCells, CreateBounds(snapshot.Position, snapshot.Radius), snapshot);
        }

        for (int registrationIndex = 0; registrationIndex < _wallProviders.Count; registrationIndex++)
        {
            SteeringWallSnapshot snapshot = ReadWall(_wallProviders[registrationIndex]);
            _builtWalls.Add(snapshot);
            Add(_wallCells, _freeWallCells, CreateBounds(snapshot.Start, snapshot.End, snapshot.Thickness * 0.5f), snapshot);
        }

        _staticIndexDirty = false;
    }

    // Only called while the index is not dirty: the built snapshots are then those of the registrations, in order.
    private bool HasAProviderChanged()
    {
        for (int index = 0; index < _obstacleProviders.Count; index++)
        {
            SteeringObstacleSnapshot current = ReadObstacle(_obstacleProviders[index]);
            SteeringObstacleSnapshot built = _builtObstacles[index];
            if (current.Position != built.Position || current.Radius != built.Radius)
            {
                return true;
            }
        }

        for (int index = 0; index < _wallProviders.Count; index++)
        {
            SteeringWallSnapshot current = ReadWall(_wallProviders[index]);
            SteeringWallSnapshot built = _builtWalls[index];
            if (current.Start != built.Start || current.End != built.End
                || current.Normal != built.Normal || current.Thickness != built.Thickness)
            {
                return true;
            }
        }

        return false;
    }

    private static SteeringObstacleSnapshot ReadObstacle(ObstacleProviderRegistration registration)
    {
        return new SteeringObstacleSnapshot(
            registration.Owner,
            registration.Provider.SteeringObstaclePosition,
            registration.Provider.SteeringObstacleRadius);
    }

    private static SteeringWallSnapshot ReadWall(WallProviderRegistration registration)
    {
        return new SteeringWallSnapshot(
            registration.Owner,
            registration.Provider.SteeringWallStart,
            registration.Provider.SteeringWallEnd,
            registration.Provider.SteeringWallNormal,
            registration.Provider.SteeringWallThickness);
    }

    private static void ReleaseCells<T>(Dictionary<long, List<T>> cells, Stack<List<T>> freeCells)
    {
        foreach (KeyValuePair<long, List<T>> cell in cells)
        {
            cell.Value.Clear();
            freeCells.Push(cell.Value);
        }

        cells.Clear();
    }

    private static void RegisterProvider<TRegistration, TProvider>(List<TRegistration> registrations, TRegistration registration, Func<TRegistration, TProvider> providerSelector, ref bool isDirty)
        where TProvider : class
    {
        TProvider provider = providerSelector(registration);
        for (int index = 0; index < registrations.Count; index++)
        {
            if (ReferenceEquals(providerSelector(registrations[index]), provider))
            {
                return;
            }
        }

        registrations.Add(registration);
        isDirty = true;
    }

    private static void RemoveRegistration<TRegistration, TProvider>(List<TRegistration> registrations, object providerHost, Func<TRegistration, TProvider> providerSelector, ref bool isDirty)
        where TProvider : class
    {
        for (int index = registrations.Count - 1; index >= 0; index--)
        {
            if (!ReferenceEquals(providerSelector(registrations[index]), providerHost))
            {
                continue;
            }

            registrations.RemoveAt(index);
            isDirty = true;
        }
    }

    private void Query<T>(Dictionary<long, List<T>> cells, BoundingBox bounds, List<T> results, HashSet<Entity> deduplicationSet, Func<T, Entity> entitySelector, Action<List<T>, T> addResult)
    {
        results.Clear();
        deduplicationSet.Clear();

        int minCellX = ToCell(bounds.Min.X);
        int maxCellX = ToCell(bounds.Max.X);
        int minCellY = ToCell(bounds.Min.Y);
        int maxCellY = ToCell(bounds.Max.Y);

        for (int cellX = minCellX; cellX <= maxCellX; cellX++)
        {
            for (int cellY = minCellY; cellY <= maxCellY; cellY++)
            {
                if (!cells.TryGetValue(CombineCellKey(cellX, cellY), out List<T> cellItems))
                {
                    continue;
                }

                for (int index = 0; index < cellItems.Count; index++)
                {
                    T item = cellItems[index];
                    if (!deduplicationSet.Add(entitySelector(item)))
                    {
                        continue;
                    }

                    addResult(results, item);
                }
            }
        }
    }

    private void Add<T>(Dictionary<long, List<T>> cells, Stack<List<T>> freeCells, BoundingBox bounds, T snapshot)
    {
        int minCellX = ToCell(bounds.Min.X);
        int maxCellX = ToCell(bounds.Max.X);
        int minCellY = ToCell(bounds.Min.Y);
        int maxCellY = ToCell(bounds.Max.Y);

        for (int cellX = minCellX; cellX <= maxCellX; cellX++)
        {
            for (int cellY = minCellY; cellY <= maxCellY; cellY++)
            {
                long key = CombineCellKey(cellX, cellY);
                if (!cells.TryGetValue(key, out List<T> cellItems))
                {
                    if (!freeCells.TryPop(out cellItems))
                    {
                        cellItems = [];
                    }

                    cells.Add(key, cellItems);
                }

                cellItems.Add(snapshot);
            }
        }
    }

    private static BoundingBox CreateBounds(Vector2 position, float radius)
    {
        Vector3 extent = new(radius, radius, Math.Max(1.0f, radius));
        Vector3 center = new(position, 0.0f);
        return new BoundingBox(center - extent, center + extent);
    }

    private static BoundingBox CreateBounds(Vector2 start, Vector2 end, float padding)
    {
        float minX = MathF.Min(start.X, end.X) - padding;
        float minY = MathF.Min(start.Y, end.Y) - padding;
        float maxX = MathF.Max(start.X, end.X) + padding;
        float maxY = MathF.Max(start.Y, end.Y) + padding;
        return new BoundingBox(new Vector3(minX, minY, -padding), new Vector3(maxX, maxY, padding));
    }

    private int ToCell(float coordinate)
    {
        return (int)MathF.Floor(coordinate / _cellSize);
    }

    private static long CombineCellKey(int cellX, int cellY)
    {
        return ((long)cellX << 32) | (uint)cellY;
    }
}