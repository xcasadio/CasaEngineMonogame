# AI navigation and steering architecture

> **Status:** Partial
> **Verified against:** `eddd3b224`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How the three parts of `CasaEngine/Framework/AI/Navigation/`, `Graphs/` and `Pathfinding/` are built and how little links them: the grid route that the engine uses, the steering route that only tests exercise, and an older graph and search stack with no caller. Who moves an agent, in what order it is updated, what is rebuilt every frame, and what the components save.
> **Code:** `CasaEngine/Framework/AI/Navigation/` (grid: `NavigationGrid2D`, `GridPathfinder2D`, `NavigationAgentComponent`, `CharacterControllerNavigationDriverComponent`; steering: `SteeringAgentComponent`, `SteeringBehaviorRuntime`, `SteeringPhysicsBridgeComponent`, `CharacterControllerSteeringBridgeComponent`, `UniformGridSteeringSpatialIndex`, `UniformGridSteeringNeighborhoodService`; older: `SteeringsBehaviors/`, `MovingObject`), `CasaEngine/Framework/AI/Graphs/`, `CasaEngine/Framework/AI/Pathfinding/`, `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs`, `CasaEngine/Framework/Scene/World/WorldSpatialServices.cs`, `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`

Points that were not checked by hand are named in [Verified examples](../engine/ai-navigation.md#verified-examples) of the guide: the editor was not opened, the inspector, a grid built from a tile map in a running game, the debug draw on screen, and a detour around a blocked cell. The meaning of the steering intent (D18) was not checked either.

This document describes the system S25 of the retrodocumentation audit as the code stands. How to use the grid route is in [the engine guide](../engine/ai-navigation.md). There is no OpenSpec spec for this system. The defects quoted (D, X and C numbers) come from [the review](../audits/retrodoc-review-ai-navigation.md); each was checked again against the code for this document, and nothing is corrected by it. The three folders are called below the grid route, the steering route and the older stack.

## Solutions and projects

All the code is in the runtime project `CasaEngine/CasaEngine.csproj`, which both `CasaEngine.MonoGame.sln` and `CasaEngine.Editor.MonoGame.sln` contain.

| Folder (under `CasaEngine/Framework/AI/`) | What it holds | Who calls it |
|---|---|---|
| `Navigation/`, grid route | `NavigationGrid2D`, `NavigationGridCell`, `NavigationLayerMask`, `NavigationQuery`, `NavigationAgentSettings`, `NavigationPath`, `GridPathfinder2D`, `NavigationAgentComponent`, `CharacterControllerNavigationDriverComponent`, the three `NavigationDebugDraw*` types | `CharacterMotionSystem`, the cutscene `NavigateTo` action, `CutsceneNavigateToDemo`, tests |
| `Navigation/`, steering route | `SteeringAgentComponent`, `SteeringBehaviorRuntime` and its 14 subclasses, `SteeringAgentSettings`, `SteeringCommand`, `SteeringForceVector`, `SteeringObstacleComponent`, `SteeringWallComponent`, the two bridges, `UniformGridSteeringSpatialIndex`, `UniformGridSteeringNeighborhoodService`, the `ISteering*` interfaces, `SteeringPerformanceDiagnostics` | `CharacterMotionSystem` and `World` call the agent, the bridges and the two services; the 14 behaviours have no caller |
| `Navigation/SteeringsBehaviors/`, `MovingObject`, `Graphs/`, `Pathfinding/`, older stack | `Steeringbehaviors`, `SumAlgorithms` and eight behaviours on `MovingObject`; `Graph<T, TK>`, `GraphBuilder`, `Heuristics`; `AStarSearch`, `DijkstraSearch`, `DepthFirstSearch`, `WidthFirstSearch`, `PathPlanner`, `PathManager`, `PathSmoothAlgorithms` | no caller outside the three folders |
| `CasaEngine.Tests/AI/Navigation/`, `CasaEngine.Tests/Application/` | six test files in the first folder; `MotionAndSteeringRegistrationTests` and `EntityComponentLifecycleApiTests` in the second | |
| `CasaEngine.Demos` | `Demos/CutsceneNavigateToDemo.cs` | |

The uses were searched with `rg -w` on each type name over the whole repository, `bin/` and `obj/` excluded; the review gives the same result. A caller by reflection is not excluded by `rg`.

`CasaEngine/Framework/AI/Algorithms/` (evolutionary and probability code) is another system and is not covered.

## Runtime and editor boundary

Everything is runtime. No file of `CasaEngine.Editor` or `CasaEngine.EditorServices` names a navigation or steering type (`rg` on the type names of the three routes). The editor reaches these components only through generic code:

- The add-component list (`EntityDetailsPanel.BuildAddableComponentTypes`) offers every `EntityComponent` with a parameterless constructor and without `[Browsable(false)]`. None of the components of the system is marked (`rg Browsable` in `AI/` finds nothing), so the seven concrete ones are offered. `MovingObject` is abstract.
- The save goes through the default branch of `EditorEntityJsonSerializer.SaveComponentCore` (`SaveEntityComponent`), which writes `id`, `name` and `type` only (see [Serialization](#serialization)).

## Dependencies

Uses:

- Scene: `Entity`, `EntityComponent`, `SceneComponent`, `World`, `CharacterControllerComponent`, `PhysicsBaseComponent`, `CollisionComponent`, `CharacterMotionCommand`, `CharacterMotionAuthority`.
- Tile maps: `TileMapData`, `TileMapLayerData`, `TileSetData`, `TileData` (`NavigationGrid2D.TryCreateFromTileMap`).
- Rendering: `Renderer2DComponent` (`NavigationDebugDraw2D`), `Line3dRendererComponent` (`NavigationDebugDraw3D`).
- `CasaEngine.Core.Collections.IndexedPriorityQueue` (`AStarSearch`, `DijkstraSearch`).
- .NET `System.Collections.Generic.PriorityQueue<int, float>` (`GridPathfinder2D`).

Used by:

- `CharacterMotionSystem` (`CasaEngine/Framework/Scene/CharacterMotion/`): registers and updates the agents, drivers and bridges.
- `World`: `WorldSpatialServices.CreateDefault` builds a `UniformGridSteeringSpatialIndex` and a `UniformGridSteeringNeighborhoodService` for every world, and `World.Update` prepares both.
- `EntityPolicyResolver`: gives `SteeringAgentComponent` and `SteeringPhysicsBridgeComponent` the `DynamicDefault` policy.
- `CutsceneActionCoroutineFactory` and `CutsceneDirector`: the `NavigateTo` action.

The review used CodeGraph for four symbols; for this document the evidence is the `rg` described above, and neither CodeGraph nor Serena was used. The graph and `rg` can miss a call by reflection.

## Responsibilities

| Type | Duty |
|---|---|
| `NavigationGrid2D` | Owns the cells and the grid-to-world mapping in the X/Z plane; builds itself from a tile map; `TryFindPath` delegates to `GridPathfinder2D.Shared`. |
| `GridPathfinder2D` | A* on the grid. Stateless: `Shared` is one instance. |
| `NavigationAgentComponent` | Holds the destination and the request state, asks the grid for a path, passes it to the driver, and reports arrival from the driver's state. |
| `CharacterControllerNavigationDriverComponent` | Follows a list of points, or an entity, and builds a `CharacterMotionCommand` with the authority `Navigation`. Copies the points into its own list. |
| `SteeringAgentComponent` | Evaluates its registered `SteeringBehaviorRuntime` objects each step and stores the result in `CurrentCommand`. Never writes the transform. |
| `SteeringPhysicsBridgeComponent` | Reads `CurrentCommand` and writes the velocity of the `PhysicsBaseComponent`, advances a kinematic body and sets the orientation. |
| `CharacterControllerSteeringBridgeComponent` | Reads `CurrentCommand` and builds a `CharacterMotionCommand` with the authority `Steering`. |
| `SteeringObstacleComponent`, `SteeringWallComponent` | Provide a circle and a segment to the steering index (`ISteeringObstacleProvider`, `ISteeringWallProvider`). |
| `UniformGridSteeringSpatialIndex` | World-level grid of agent snapshots, rebuilt each update, plus a list of static obstacles and walls. |
| `UniformGridSteeringNeighborhoodService` | A second world-level grid, with per-agent aggregate answers cached in a `ConditionalWeakTable`. |
| `CharacterMotionSystem` | Holds the lists of registered components and runs them in a fixed order. Owned by `World.RuntimeSystems`. |
| `SteeringPerformanceDiagnostics` | Static counters; never switched on (D24). |

## Entry points

- **Grid route.** `new NavigationGrid2D(...)` or `NavigationGrid2D.TryCreateFromTileMap`, then `NavigationAgentComponent.MoveTo`. Either the game calls it, or the cutscene action does: `CutsceneActionCoroutineFactory.TryStartNavigateTo` sets `StoppingDistance`, calls `MoveTo`, then `RequestPath()` at once.
- **Registration.** Each of the five driven components calls `Owner.World.CharacterMotion.Register(this)` in `OnEnable` and `Unregister(this)` in `OnDisable` ([ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md)): `NavigationAgentComponent`, `CharacterControllerNavigationDriverComponent`, `SteeringAgentComponent`, `SteeringPhysicsBridgeComponent`, `CharacterControllerSteeringBridgeComponent`.
- **Steering providers.** `SteeringObstacleComponent` and `SteeringWallComponent` call `UniformGridSteeringSpatialIndex.Of(Owner)?.RegisterProvider(...)` when they become active. `SteeringAgentComponent` tells both world services when it becomes active or inactive (`NotifyNeighborServicesOfActivityChange`).
- **Steering behaviours.** A game calls `SteeringAgentComponent.RegisterBehavior`. The engine registers none.

## Lifecycles

- **Grid.** Created by game code, never disposed. Cells are mutable through `SetCell`; a path already given to a driver keeps the points it had.
- **Agent.** `Attach` and `InitializeWithWorld` look up the driver (`ResolveDriver`); the lookup is repeated in `RequestPath`, `Update` and `Cancel`. `Clear()` of the motion system empties the registration lists.
- **Request.** `MoveTo` sets `_needsPath`. `RequestPath()` clears it, so a request is made once. States: no destination; destination with a pending request; path; reached or failed.
- **Driver.** `SetPath`, `MoveTo` and `FollowTarget` call `BeginNavigation`, which throws if the entity has no controller, memorises the control mode and sets the driver's mode. `Complete` stops the controller and restores the mode if asked.
- **Cutscene.** `CutsceneDirector` keeps the agents of its active `NavigateTo` actions and cancels them when the play stops or the world clears.
- **Steering agent.** `Update` invalidates its neighbour cache, refreshes its kinematics from the root component and the `PhysicsBaseComponent`, and computes `CurrentCommand`.

## Update and render order

`World.Update` calls, in this order (`World.cs`, `WorldRuntimeSystems.cs`, `CharacterMotionSystem.cs`):

1. `InternalAddEntities`.
2. `SpatialServices.SteeringIndex.PrepareForWorldUpdate()` then `SpatialServices.NeighborhoodService.PrepareForWorldUpdate()`: both rebuild from `_world.Entities`.
3. `RuntimeSystems.Update`: the coroutine manager and cutscene directors first, so a `NavigateTo` that starts here has its path before the motion step; then `CharacterMotion.Update`.
4. In each step of the motion system (`RunStep`): `UpdateNavigationAgents`, `UpdateSteeringAgents`, `UpdateSteeringPhysicsBridges`, `UpdateManagedMoveToRequests`, `UpdateLegacyMoveToDrivers`, `UpdateNavigationDrivers`, `UpdateSteeringBridges`, `UpdateRootMotionBridges`, `ApplyCommands`, `UpdateControllers`, then the segment triggers, the ground regions and the animation bridges.

`Entity.Update` skips a component that implements the empty marker interface `IWorldSystemDrivenComponent` when the entity has a world; the five driven components implement it, so the motion system is the only caller of their `Update`. The order is the one of `RunStep`, not the order in which components were added to the entity (tests `WorldSystem_NavigationAgentFeedsDriverBeforeControllerRegardlessOfInsertionOrder`, `WorldSystem_SteeringBridgeReadsCurrentAgentCommandRegardlessOfInsertionOrder`).

The motion system runs `RunStep` once per step: once with the frame time, or, when `FixedTimeStep` is above 0, once per fixed slice. The steering index and the neighbourhood service are rebuilt once per `World.Update`, not once per step; a comment in `CharacterMotionSystem` records that, under fixed steps, the extra steps of a frame see an index up to one step old.

Nothing here draws. The debug draw adapters add primitives to a `Renderer2DComponent` or a `Line3dRendererComponent` when the caller invokes them, and nothing in the repository does.

The diagram omits the other steps of `RunStep` listed above.

```mermaid
flowchart TD
    subgraph WorldUpdate["World.Update"]
        A["PrepareForWorldUpdate: steering index, neighbourhood service"] --> B["Coroutines and cutscenes (NavigateTo: MoveTo and RequestPath)"]
        B --> C["CharacterMotion.RunStep"]
    end
    C --> N1["NavigationAgent.Update (RequestPath)"]
    N1 --> S1["SteeringAgent.Update (CurrentCommand)"]
    S1 --> S2["SteeringPhysicsBridge.Update (velocity, AdvanceKinematic)"]
    S2 --> D1["NavigationDriver.TryBuildMotionCommand"]
    D1 --> S3["SteeringBridge.TryBuildMotionCommand"]
    S3 --> AC["ApplyCommands (highest authority per controller)"]
    AC --> CC["CharacterController.Update (moves the root component)"]
```

## Data flows

**Grid route.**

1. `NavigationAgentComponent.MoveTo(destination)` records the destination.
2. `RequestPath()` takes `Owner.RootComponent.Position` as the start and calls `NavigationMap.TryFindPath(start, destination, Query, out path)`.
3. `GridPathfinder2D.TryFindPath` converts both positions to cells (`TryGetCellFromWorld`, X and Z), runs A* with a `PriorityQueue<int, float>`, and `BuildPath` returns the centres of the cells from the start cell to the goal cell (D20).
4. The agent calls `driver.SetPath(path.Points, StoppingDistance)`; the driver copies the points.
5. Each step, `TryBuildMotionCommand` computes `intent = (toTarget.X, -toTarget.Z)`, normalised at an intermediate point or when longer than 1, and returns a `CharacterMotionCommand` with `CharacterMotionAuthority.Navigation`.
6. `CharacterMotionSystem.Submit` keeps, per controller, the command of the highest authority (`Steering` 50, `Navigation` 60, `Player` 80, `Script` 90, `Cutscene` 100; an equal one does not replace the first).
7. `ApplyCommands` calls `CharacterControllerComponent.SetControlMode` and `SetMoveIntent`; the controller moves the root component (see [character-motion.md](character-motion.md)).
8. The agent reads `driver.IsMoving` and `driver.HasReachedDestination` and sets `ReachedDestination`.

**Steering route.** The agent reads the root component's position, the `PhysicsBaseComponent` velocity and the neighbour, obstacle and wall snapshots; it sums the weighted forces of its behaviours (with an optional prioritised accumulation, `Settings.UsePrioritizedAccumulation`, off by default) and stores `CurrentCommand`. Either bridge then reads that command.

**Who drives the transform.** The rule of `AGENTS.md` section 9.6 is that one source is named for each entity. The code gives the answer for the grid route: the driver submits an intent, and the controller is the only writer of the position. For the steering route it gives two writers:

- `SteeringPhysicsBridgeComponent` writes `PhysicsBaseComponent.Velocity`, calls `AdvanceKinematic`, which moves `Parent.LocalTransform.Position`, and writes `LocalOrientation` of the root scene component.
- `CharacterControllerSteeringBridgeComponent` submits an intent to the controller.

Nothing prevents an entity from carrying both (D27, open question: the code does not say they are exclusive); the motion system calls both in the same step (`UpdateSteeringPhysicsBridges`, then `UpdateSteeringBridges`). The steering agent itself writes nothing.

The two routes also use different planes: steering in X/Y (`SteeringUsesXYPlane` is true by default in the controller bridge, and the physics bridge zeroes the Z component), navigation in X/Z (D18, open question: how the controller reads a steering intent in a world with Y up was not checked). The default values of steering are in pixels (`SlowingDistance` 120, `DefaultCellSize` 96), those of navigation in metres (`Radius` 0.35).

## Memory and ownership

- The grid owns its cell array (`NavigationGridCell` is a readonly struct). A path is a `NavigationPath` created per search; the agent holds `CurrentPath`, the driver holds a copy in `_waypoints` (C4).
- Per search, `GridPathfinder2D` allocates three arrays of the grid's size, a priority queue and a list (D28). `Shared` has no state to reuse.
- The neighbourhood service reuses its arrays (`SteeringNeighborhoodFrame2D.EnsureCapacity`, `SteeringNeighborhoodCellGrid2D.EnsureCapacity`); its aggregate answers allocate one `SteeringNeighborhoodAggregateContext` per request, cached per agent in a `ConditionalWeakTable`.
- The steering index clears its cell dictionary and creates a new list for each occupied cell at each update (D12).
- Alignment, Cohesion and Separation iterate neighbours with `foreach` over `IReadOnlyList<SteeringNeighborSnapshot>`, which boxes the enumerator (D11). `SteeringAgentComponent` keeps per-agent lists for its queries (`_neighborCache`, `_boundedQueryCache`, `_obstacleQueryCache`, `_wallQueryCache`) and reuses them.
- Obstacles and walls registered in the index are read once when the static index is built; moving one, or changing its size, does not update the index until another provider registers or withdraws (D16, open question about whether they are meant to be static).
- No disposal: none of these types holds a native resource.

## Threading

No threading found: `rg` for `Thread`, `Task`, `lock` and `Parallel` in the three folders finds nothing. The components are updated by the motion system on the update thread.

## Events

None declared in the three folders (`rg "\bevent\b"` finds only a commented line in `AI/Algorithms/`, outside this system). Registration is by `OnEnable` and `OnDisable`, not by subscription ([ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md)). The cutscene director follows a `NavigateTo` through the state of the agent that it polls each step (`NavigateToCutsceneInstruction.IsCompleted`), not through an event.

## Serialization

The agent, driver, steering and bridge components have no serialization of their own: no `Load` override and no `[SerializedProperty]` in the folder. The editor serializer writes `id`, `name` and `type` (`SaveEntityComponent`), and `ObjectBase.Load` reads back `id` and `name`. What is lost on a save and reload (D15): `Settings` and the behaviours of a steering agent, `Radius` of an obstacle, `LocalStart`, `LocalEnd` and `Thickness` of a wall, `NavigationMap`, `Query` and `StoppingDistance` of a navigation agent, the options of the bridges and the driver. A `NavigationGrid2D` has no serialized form either, so a `NavigateTo` action needs an agent that code has configured. The grid is built from the tile map layer keys `navigation.*` (listed in [the engine guide](../engine/ai-navigation.md#configuration)); it is always created with its origin at (0, 0, 0), whatever the position of the map (D30: `NavigationGrid2D.TryCreateFromTileMap` takes no origin and `Origin` has no setter; see [the review](../audits/retrodoc-review-ai-navigation.md)). Whether the editor inspector lets an author edit these properties was not checked.

## Asset pipeline

The system has no asset type. The grid comes from `TileMapData` and `TileSetData` already loaded by the tile map system (see [tilemaps.md](../engine/tilemaps.md)); the cutscene asset that holds a `NavigateTo` action is loaded by the cutscene system (see [cutscenes.md](cutscenes.md)).

## Errors

- Constructors and setters check their arguments and throw `ArgumentOutOfRangeException` (grid size, cell size, cell cost, cell index, path index, debug budget) or `ArgumentNullException`.
- A tile map property that does not parse, an unknown layer name, an out-of-range tileset index and a missing tile id throw `InvalidOperationException` with the key or the id, but not the map name.
- The driver throws `InvalidOperationException` from `BeginNavigation` when the entity has no controller.
- A failed search is a return value: `TryFindPath` returns `false`, `RequestPath()` returns `false` and clears the path. No message is logged: the folders contain no logging call. For `NavigateTo`, the cutscene factory builds the failure reason ([the cutscene review](../audits/retrodoc-review-cutscenes.md), D6, notes that it is not logged).
- A driver that stops without arriving leaves the agent waiting (D19); two overlapping walks leave the controller in `AI` mode (D17).
- In the older stack: `Steeringbehaviors.owner` is never assigned (D1), `Pursuit.IgnoreX`, `IgnoreY` and `IgnoreZ` call themselves (D2), and `WorldRayCast` throws `NotImplementedException` (D4). Nothing calls it.

## Extension points

- `SteeringBehaviorRuntime` is public and abstract (`Calculate`, `Clone`); `SteeringAgentComponent.RegisterBehavior` accepts any subclass. Two tests do so, with the test class `ConstantSteeringBehavior` (`CharacterControllerNavigationBridgeTests`).
- `ISteeringObstacleProvider`, `ISteeringWallProvider` and `ISteeringPreciseKinematicsProvider` let a component supply obstacles, walls or precise kinematics.
- `World(Func<World, WorldSpatialServices>)` takes a factory, and `WorldSpatialServices` holds `ISteeringSpatialIndex2D` and `ISteeringNeighborhoodService2D`: another implementation can replace the two uniform grids for one world. Two places cast to the default classes: `UniformGridSteeringSpatialIndex.Of` (obstacle and wall registration) and `SteeringAgentComponent.NotifyNeighborServicesOfActivityChange`; with another implementation they register or notify nothing.
- `NavigationQuery` and `NavigationLayerMask` select the cells a search may enter.
- `IGraphSearchAlgorithm` and `GraphSearchAlgorithm<T, TK>` are the extension points of the older stack; nothing uses them.

## Performance constraints

The rules of `AGENTS.md` section 9.3 against what the code does:

- Followed: the motion system loops with `for`; the lambdas of the steering index are `static`; the neighbourhood service reuses its arrays; a path request happens once per `MoveTo`, not per frame.
- Not followed in a hot path: D11 (`foreach` on an interface in three behaviours, no caller today), D12 (a list per occupied cell per update), D13 (two neighbour structures rebuilt every update, by scanning all entities with `GetComponent`, even in a world without steering agent; one has no production query), D14 (a target found by name each evaluation), D28 (three grid-sized arrays per search).
- `SteeringPerformanceDiagnostics` is a static mutable class (`AGENTS.md` section 9.2) that is never enabled (D24). If enabled, its `CompleteFrame` uses LINQ.

## Patterns in use

- **Marker interface for system-driven components:** `IWorldSystemDrivenComponent` (`EntityComponent.cs`), consumed by `Entity.Update`.
- **Registration in `OnEnable` and `OnDisable`** with the motion system and the steering index.
- **Command with authority:** `CharacterMotionCommand` and `CharacterMotionAuthority` (the drivers submit, the system selects).
- **Provider interfaces and immutable snapshots** (`ISteeringObstacleProvider`, `SteeringNeighborSnapshot`) between components and the index.
- **A per-agent cache keyed by an update counter** (`_evaluationFrameId`, `InvalidateNeighborCache`), which only decides whether a cached result is reused.

Duplicates the review found, stated as facts:

- Two families of steering behaviours (X1): `SteeringBehaviorRuntime` and its 14 subclasses, against `SteeringBehavior` and eight subclasses on `MovingObject`. The older family is called by nobody.
- Two world-level neighbour grids on the same agents (X2): the index rebuilds from `World.Update`, and the service, whose aggregate query is called only by tests.
- Two search stacks (X3): `GridPathfinder2D` with `PriorityQueue<int, float>`, and `Graph<T, TK>` with `IndexedPriorityQueue<double>`. Only the first has a caller.
- Four graph algorithms that copy each other's loop (X4).
- Three drivers that walk to a point on the character controller (X5): `CharacterControllerNavigationDriverComponent`, `CharacterMotionSystem.CharacterMoveToRequest` and `CharacterControllerMoveToDriverComponent`. The second and third belong to [character-motion.md](character-motion.md).
- The arrival ramp and the seek formula copied across the steering behaviours (X6).
- Candidates (C1 to C4, not confirmed): a private `WrapAngle` in `SteeringPhysicsBridgeComponent`, two `Truncate` methods, three sets of speed and force limits on one agent (`SteeringAgentSettings`, `MovingObject`, `NavigationAgentSettings`), three representations of a path.

Provenance. The steering agent, its behaviours and the physics bridge are touched by the commit `5a1c7793c` (2026-03-26), whose message is "fix(steering): restore buckland runtime behavior". `git show --stat` lists the 14 files it changed: seven behaviour files (Alignment, Cohesion, ObstacleAvoidance, OffsetPursuit, Separation, WallAvoidance, Wander), `SteeringAgentComponent` (151 lines changed), `SteeringAgentSettings`, `SteeringPhysicsBridgeComponent`, `PhysicsBaseComponent`, two octree files and `World.cs`. `rg -i buckland` over the code (documents and `bin/obj` excluded) finds no match: the name is in the message of this commit only. No source file says what the code was restored from. In the same file, `SteeringAgentComponent.TryAccumulateForce` tests behaviour names (`"alignment"`, `"cohesion"`, `"wander"`, `"separation"`) and uses the fixed ratios 0.93, 0.945 and 0.022 with no comment (D23, minor): the accumulation is used only when `UsePrioritizedAccumulation` is true, which it is not by default. A comment in `NavigationNode.IsNeighbour` of the older stack names `Jad.Physics.WorldRayCast`, in code that was disabled. The code does not tell more than that.

The review also notes that three placements would fit better elsewhere (`NavigationEdge`, which only the older search uses, in `Pathfinding/`; `MovingObject` and `SteeringsBehaviors/` with `Graphs/` and `Pathfinding/`; the two controller drivers with the character motion system). Nothing is moved by this document.

## Related ADRs

- [ADR-0023](../decisions/0023-navigation-v1-on-tilemap-grids.md): navigation V1 on tile map grids.
- [ADR-0223](../decisions/0223-backfill-navigation-engine.md): decisions of the navigation plan (backfill).
- [ADR-0256](../decisions/0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md): an inactive component is not updated.
- [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md): components register in `OnEnable` and `OnDisable`.
- [ADR-0251](../decisions/0251-a-failed-entry-leaves-the-world-as-it-was.md) and [ADR-0253](../decisions/0253-the-engine-clears-the-current-world-when-the-game-closes.md): world entry and clear, which the steering index and the motion system follow.
