# AI navigation and steering

> **Status:** Partial
> **Verified against:** `b26a2a1c8`; the fields of the navigation and steering components against `47f7e5677` + this change; the force and the wander of the steering over the elapsed time against `c8eb3e76f + this change` (tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How to send a character along a path found on a navigation grid: the grid, the grid pathfinder, the navigation agent and its driver, the cutscene `NavigateTo` action. The steering code is driven by the world's motion system and steering index, but no engine, demo or sample code creates a steering agent or registers a behaviour on one. The page says so and does not teach it.
> **Code:** `CasaEngine/Framework/AI/Navigation/` (`NavigationGrid2D`, `NavigationGridCell`, `NavigationLayerMask`, `NavigationQuery`, `NavigationAgentSettings`, `NavigationPath`, `GridPathfinder2D`, `NavigationAgentComponent`, `CharacterControllerNavigationDriverComponent`, `NavigationDebugDraw2D`, `NavigationDebugDraw3D`, `NavigationDebugDrawBudget`), `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs` (`TryStartNavigateTo`), `CasaEngine.Demos/Demos/CutsceneNavigateToDemo.cs`

![The NavigateTo demo: the red cube between the blue start marker and the yellow destination marker](../images/engine/ai-navigation-cutscene-navigate-to.png)

## Objective

A game that wants a character to walk to a place, around blocked cells, gives the character a navigation agent and a destination. The agent asks a grid for a path, a driver turns that path into moves for the character controller, and the controller does the actual walking. Navigation does not move the character itself: it finds where to go, and the [character controller](character-motion.md) resolves the ground and the walls.

What is in use today is the 2D grid route. The rest of the folder (the steering behaviours) has no caller; see [Code that has no caller](#code-that-has-no-caller). How the parts fit together is in [the architecture page](../architecture/ai-navigation.md). The proposals for a 3D navigation mesh, off-mesh links and later versions are in [navigation-engine-features-design-notes.md](navigation-engine-features-design-notes.md) and are not built. The decision behind the grid is [ADR-0023](../decisions/0023-navigation-v1-on-tilemap-grids.md).

## Concepts

- **Navigation grid.** `NavigationGrid2D` is a rectangle of `NavigationGridCell` of one `CellSize`, placed at `Origin`. It lies in the X/Z plane: cell `(x, y)` has its centre at `Origin + ((x + 0.5) * CellSize, 0, (y + 0.5) * CellSize)`. A new grid has every cell blocked.
- **Cell.** `NavigationGridCell` has `IsWalkable`, a `Cost` (finite and above 0) and the `NavigationLayerMask` it belongs to. `CanEnter(layerMask)` is true when the cell is walkable and shares a layer with the mask.
- **Layer mask.** The flags of `NavigationLayerMask`: `Ground`, `Water`, `Flying`, `Door`, `Dangerous`, plus `None` and `All`.
- **Query.** `NavigationQuery` says how a search may move: `LayerMask` (`All` by default), `AllowDiagonalMovement` (false by default), `PreventDiagonalCornerCutting` (true by default). It also carries a `NavigationAgentSettings` (`Radius`, `Height`, `MaxSpeed`, `LayerMask`) that no search reads (see [Limitations](#limitations)).
- **Path.** `NavigationPath` is a list of `Vector3` points. A path found on the grid goes through the centre of each cell it crosses.
- **Pathfinder.** `GridPathfinder2D` runs A* on the grid. `NavigationGrid2D.TryFindPath` calls its shared instance.
- **Navigation agent.** `NavigationAgentComponent` holds the map, the query, the destination and the state of the request.
- **Driver.** `CharacterControllerNavigationDriverComponent` walks a list of points: it turns the distance to the current point into a move intent for the character controller.
- **Character controller.** `CharacterControllerComponent` (see [character-motion.md](character-motion.md)) moves the entity.

## Features

In use, or covered by a test:

- Build a grid cell by cell, or from a tile map layer that carries `navigation.*` properties (`NavigationGrid2D.TryCreateFromTileMap`).
- Find a path between two world positions or two cells, with cell costs, layer masks, 4 or 8 neighbours and corner-cutting control (`GridPathfinder2D.TryFindPath`).
- Ask an entity to walk to a destination (`NavigationAgentComponent.MoveTo`), cancel it (`Cancel`), and read its state (`HasDestination`, `HasPath`, `ReachedDestination`, `IsPathRequestPending`).
- Walk a list of points, a single point or a followed entity without a grid (`CharacterControllerNavigationDriverComponent.SetPath`, `MoveTo`, `FollowTarget`).
- Play the `NavigateTo` action of a cutscene (described in [cutscenes.md](cutscenes.md); the fields of the action are in [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md)).
- Draw a grid and a path as debug primitives with a per-frame budget (`NavigationDebugDraw2D`, `NavigationDebugDraw3D`, `NavigationDebugDrawBudget`). Only the clipping and the budget are tested; nothing in the repository calls the drawing methods.

## Prerequisites

- A `CharacterControllerComponent` on the entity that walks, and a root component that the controller moves. The controller moves the root component and the driver reads its position (`Owner.RootComponent`).
- A `CharacterControllerNavigationDriverComponent` on the same entity as the `NavigationAgentComponent`.
- A `NavigationGrid2D` built by your code, and set on `NavigationAgentComponent.NavigationMap`. No component, asset or file carries the map (see [Configuration](#configuration)).
- A world: the agent and the driver register with `World.CharacterMotion` when they become active, so nothing moves on an entity that is not in an active world.

## Configuration

### Tile map layer

`NavigationGrid2D.TryCreateFromTileMap(tileMapData, tileSets, cellSize, out grid)` reads the properties below. A second overload takes a single `TileSetData`. It returns `false` when no layer has `navigation.role` equal to `grid` (case ignored); the first such layer is used, and nothing is guessed from a layer name or a tile picture. A property that is present but malformed makes it throw.

| Level | Key | Meaning |
|---|---|---|
| Layer (`TileMapLayerData.CustomProperties`) | `navigation.role` | `grid` marks the layer the grid is built from. |
| Layer | `navigation.defaultWalkable` | Walkable state of an empty cell. Default `false`. |
| Layer | `navigation.defaultCost` | Cost of a cell whose tile has none. Default `1`. |
| Tile (`TileData.CustomProperties`) | `navigation.walkable` | `true` or `false`. Without it, the tile is walkable unless its `CollisionType` is `Blocked`. |
| Tile | `navigation.cost` | Cost of crossing the tile. |
| Tile | `navigation.layers` | Layers the tile belongs to, names separated by `,`, `;` or `\|` (for example `Ground,Water`). Empty or absent means `All`. |

An empty cell is walkable according to `navigation.defaultWalkable`, with the default cost and all layers. The grid has the size of the map; `cellSize` is the size of a cell in world units. A grid built this way always has its origin at (0, 0, 0): the position of the tile map is not read, `Origin` cannot be changed afterwards, and map row `y` runs along +Z (D30 of [the review](../audits/retrodoc-review-ai-navigation.md); see [Limitations](#limitations)).

The keys are the constants of `NavigationGrid2D` (`NavigationRoleProperty`, `DefaultWalkableProperty`, `DefaultCostProperty`, `WalkableProperty`, `CostProperty`, `LayersProperty`). The tests `NavigationGrid2D_BuildsWalkabilityFromNavigationLayer` and `NavigationGrid2D_UsesTileNavigationPropertiesBeforeCollisionFallback` build a grid this way. The tile map itself is described in [tilemaps.md](tilemaps.md).

### Components

The navigation components are configured by properties set in code:

| Component | Properties (default) |
|---|---|
| `NavigationAgentComponent` | `NavigationMap`, `Query` (a new `NavigationQuery`), `StoppingDistance` (0.1), `AutoRequestPathOnUpdate` (true) |
| `CharacterControllerNavigationDriverComponent` | `AutoSetControlMode` (true), `ControlMode` (`CharacterControlMode.AI`), `RestoreControlModeOnComplete` (true) |

The components are not read from a world or entity file with these values. See [Limitations](#limitations).

## Required components

For the navigation agent to move a character, the same entity carries three components, and a root component that moves:

| Component | Role |
|---|---|
| `NavigationAgentComponent` | Holds the destination, asks the grid for a path and gives it to the driver. |
| `CharacterControllerNavigationDriverComponent` | Follows the points of the path. |
| `CharacterControllerComponent` | Moves the entity. |

The three are looked up on the owner entity by type, so they must be on the same entity. The order in which they are added does not matter: the tests `WorldSystem_NavigationAgentFeedsDriverBeforeControllerRegardlessOfInsertionOrder` and `WorldSystem_NavigationDriverMovesRegardlessOfComponentInsertionOrder` add them in different orders. The `NavigateTo` cutscene action checks that all three exist, and that the map is set, before it starts.

## Visible lifecycle

1. The game calls `NavigationAgentComponent.MoveTo(destination)`. The agent records the destination and marks a path request; nothing is searched yet.
2. In the next step of the world's character motion system, the agent runs first. With `AutoRequestPathOnUpdate` true it calls `RequestPath()`: the search starts from the position of the entity's root component and ends at the destination. If a path is found, it is stored in `CurrentPath` and given to the driver (`SetPath` with `StoppingDistance`).
3. The driver switches the controller to its `ControlMode` (`AI` by default), then at each step turns the distance to the current point into a move intent. An intermediate point counts as reached when the entity is within the stopping distance of it, or has gone past it. The last point keeps an intent proportional to the remaining distance, so the entity slows down on arrival.
4. When the driver reaches the last point, it stops the controller and, with `RestoreControlModeOnComplete`, puts the previous control mode back. The agent then sets `ReachedDestination` to true and clears `HasDestination` and `HasPath`.
5. `Cancel()` drops the request and the path, and cancels the driver.

Several paths can follow one another on the same entity: a path ordered while another is being walked keeps the control mode of before the first one, which is the one restored at the end.

## C# usage

Namespaces: `CasaEngine.Framework.AI.Navigation` for the navigation types, `CasaEngine.Framework.Scene.Entities.Components` for `CharacterControllerComponent`.

This is how `CutsceneNavigateToDemo` builds its grid (`CutsceneNavigateToDemo.CreateNavigationGrid`) and its walking entity (`CutsceneNavigateToDemo.CreateHero`, the lines that add the components):

```csharp
// 7 by 3 cells of size 1, from GridOrigin = (-3, 0, -1). Every cell is walkable on the Ground layer.
var grid = new NavigationGrid2D(7, 3, 1f, GridOrigin);
for (int y = 0; y < grid.Height; y++)
{
    for (int x = 0; x < grid.Width; x++)
    {
        grid.SetCell(x, y, new NavigationGridCell(true, 1f, NavigationLayerMask.Ground));
    }
}

// On the entity that walks (the root component is what the controller moves):
entity.AddComponent(new NavigationAgentComponent
{
    NavigationMap = grid,
    Query = new NavigationQuery { LayerMask = NavigationLayerMask.Ground },
    StoppingDistance = 0.12f,
});
entity.AddComponent(new CharacterControllerNavigationDriverComponent());
entity.AddComponent(new CharacterControllerComponent
{
    Settings = new CharacterControllerSettings
    {
        MaxHorizontalSpeed = 3.5f,
        Acceleration = 18f,
        Deceleration = 24f,
        Gravity = 0f,
        GroundSnapDistance = 0f,
    }
});
```

To send the entity to a place, once it is in a world, from code:

```csharp
navigationAgent.MoveTo(new Vector3(2.5f, 0f, 0.5f));
```

This call is the one `NavigationDriverIntegration_ConvertsPathToMoveIntent` and `WorldSystem_NavigationAgentFeedsDriverBeforeControllerRegardlessOfInsertionOrder` make (`CharacterControllerNavigationBridgeTests`); the demo reaches it through the `NavigateTo` action. The game then reads `HasPath` and `ReachedDestination` on the agent.

To search without moving anything, `GridPathfinder2D.Shared.TryFindPath(grid, new Point(0, 0), new Point(2, 0), query, out NavigationPath? path)` returns `false` and a `null` path when there is no route (test `GridPathfinder2D_ReturnsFalseWhenGoalIsUnreachable`). The overload on `Vector3` positions returns `false` when the start or the goal is outside the grid.

To follow a list of points or an entity without a grid, call `SetPath`, `MoveTo` or `FollowTarget` on the driver (tests `NavigationDriver_SetPathAdvancesWaypoints`, `NavigationDriver_MoveToTakesAiAuthorityAndRestoresWhenReached`, `NavigationDriver_FollowTargetUpdatesIntentTowardTargetPosition`). The grid and component snippet is copied from the demo, the `MoveTo` line from the test.

## Verified examples

- **Demo `Cutscene NavigateTo demo`** (`CasaEngine.Demos/Demos/CutsceneNavigateToDemo.cs`). Started on 2026-12-23 from a temporary copy of the built `CasaEngine.Demos` output, with `CASAENGINE_START_DEMO="Cutscene NavigateTo demo"` and the screenshot variables of `docs/images/README.md`. At 1.5 s the red cube is between the blue start marker and the yellow destination marker; at 2.5 s it stands on the destination. In this demo every cell is walkable, so the path is a straight run (the demo's own comment says so); no detour around a blocked cell was run.
- **Tests.** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.AI.Navigation"`: 25 passed, 0 failed. They cover the grid, cell costs, the pathfinder, the debug draw clipping and budget, the driver and the agent in a world, and the steering index. A second run with `--filter "FullyQualifiedName~MotionAndSteeringRegistrationTests|FullyQualifiedName~NavigateTo"`: 79 passed, 0 failed; it includes the cutscene tests `Play_NavigateToActionCompletesViaNavigationAgent`, `Play_NavigateToActionFailsWhenNavigationMapIsMissing`, `Stop_CancelsNavigateToAndRestoresControlMode` and `WorldClear_CancelsActiveNavigateTo`.
- **Not run:** a path that goes around a blocked cell with a character controller walking on a real ground; a tile map grid in a running game; the debug draw on screen.

## Editor integration

There is no navigation tool, panel or asset type in the editor. The inspector has its own section builders for the Steering Agent and the Navigation Agent, which show their settings and path query; the other navigation and steering components use the generic section ([editor inspector](../editor/editor-inspector.md)). The generic add-component list offers every `EntityComponent` that has a parameterless constructor and is not marked `[Browsable(false)]` (`EntityDetailsPanel.BuildAddableComponentTypes`), and none of the navigation or steering components is marked; so they appear in it. What they keep when the world is saved is in [Limitations](#limitations). This was read in the code; the editor was not opened for this page.

## Constraints

- **Plane and units.** The grid is in the X/Z plane, Y is ignored when a position is looked up, and the driver builds its intent from the horizontal axes of the world (X and Z with Y up, X and Y with Z up), while the grid itself stays in X/Z. The steering bridge reads the steering plane X/Y when `SteeringUsesXYPlane` is true, and the horizontal plane of the world when it is false. Cell size and the stopping distance are in world units; the demo uses cells of 1 and a stopping distance of 0.12.
- **Map and query on the component.** An agent without `NavigationMap` has no path: `RequestPath()` returns `false` and drops the destination.
- **Layers.** A search enters a cell only if the query's `LayerMask` and the cell's layers share a flag. A grid created by `new NavigationGrid2D(...)` blocks every cell until you set it.
- **Authority.** The driver's moves carry `CharacterMotionAuthority.Navigation` (60). When several sources submit a move to the same controller in a step, the one with the higher authority wins (`CharacterMotionSystem.Submit`); `Player` (80), `Script` (90) and `Cutscene` (100) are above it. No engine code emits `Player` or `Script`; today only the `MoveTo` of a cutscene (`Cutscene`) can take precedence over navigation. See [the architecture page](../architecture/ai-navigation.md).
- **No automatic repath.** The path is searched once per `MoveTo`. Nothing watches the grid afterwards.
- **No dynamic obstacles on the navigation grid.** The grid cells are read at the time of the search.
- **Steering obstacles may move.** `SteeringObstacleComponent` and `SteeringWallComponent` can be moved or resized: the spatial index compares them once per world update and reads them again when one changed, so agents avoid the new place from the next update on.

## Limitations

The defects below come from [the review](../audits/retrodoc-review-ai-navigation.md); none is corrected by this page.

- **Settings are saved, the map and behaviours are not.** `NavigationAgentComponent`, `CharacterControllerNavigationDriverComponent` and the steering components write their settings ([ADR-0491](../decisions/0491-navigation-and-steering-components-save-their-settings.md)), but not `NavigationMap`, the steering behaviours or the destination of an agent. A navigation agent still gets its map from code, so a `NavigateTo` action needs an agent that code has configured.
- **The path starts at the centre of the first cell and ends at the centre of the last (D20, open question).** The agent first walks to the centre of its own cell, possibly backwards, then stops at the centre of the arrival cell, not on the requested destination: `ReachedDestination` becomes true within half a cell of it. The test `GridPathfinder2D_PrefersLowerTotalCostOverShortestCellCount` expects the centre of the start cell as the first point. Whether the agent should replace the first and last points is not decided.
- **The end of a navigation.** When the driver stops without reaching the destination (cancelled, character controller or root gone, followed entity without root), or when no path is found, the agent has neither a path nor a destination and is not arrived; a `NavigateTo` then ends with the reason `Cancelled`. A failed `RequestPath()` drops the destination and stops the walk toward the former one: call `MoveTo` again to retry. An order given in the same update is kept. The navigation also ends this way when the entity leaves the world, or when the driver the agent walks with, or the agent itself, is removed; the character stops ([ADR-0593](../decisions/0593-a-disabled-character-pauses-its-orders-and-the-last-order-gives-the-mode-back.md)). An agent that never had a driver keeps its path.
- **A disabled entity pauses its navigation.** The walk waits and goes on when the entity is enabled again, as a `MoveTo` does. A cutscene `NavigateTo` on a character left disabled keeps waiting, until its `TimeoutSeconds` if it has one.
- **Another order on the driver (D19).** When other code calls `MoveTo` on the driver while the agent has a path, the agent takes the driver's arrival for its own.
- **A cost below 1 can give a non-optimal path (D21).** The estimate assumes a minimum cell cost of 1, but a cell may have any positive cost (`navigation.cost` of 0.5, for example).
- **The query's `AgentSettings` is not read (D22).** `Radius`, `Height`, `MaxSpeed` and the second `LayerMask` have no effect on a search: the agent keeps no margin from walls, and only `NavigationQuery.LayerMask` is used.
- **A `NavigateTo` failure is not logged (D6 of [the cutscene review](../audits/retrodoc-review-cutscenes.md)).** See [cutscenes.md](cutscenes.md).
- **Steering and navigation use different axes (D18, open question).** Steering works in X/Y, navigation in X/Z; the two cannot be mixed on one entity without conversion, and how the controller reads a steering intent in a world with Y up was not checked. See [the architecture page](../architecture/ai-navigation.md).
- **A grid built from a tile map is always at the world origin (D30, open question).** `NavigationGrid2D.TryCreateFromTileMap` (both overloads) takes no origin and does not read the position of the map; the grid is created with `Origin` at `Vector3.Zero`, which has no setter, and map row `y` becomes world Z. A map placed elsewhere than (0, 0, 0) gives paths that are shifted. `cellSize` is free and is not compared with the tile size. Only tests call the method (`NavigationGrid2DTests`). Whether the grid should follow the map was not decided. See [the review](../audits/retrodoc-review-ai-navigation.md).
- **Not checked.** A grid built from a tile map in a running game; the inspector of these components on screen; any run of the steering code.

### Code that has no caller

These parts of `CasaEngine/Framework/AI/` exist and compile, but nothing in the engine, the demos or the samples creates a steering agent or registers a behaviour. For the 14 behaviours, `rg -w` on each name, tests and demos included, finds only the file that defines it. The steering components below are different: the motion system and the world's steering index drive them once they are on an entity.

- **The 14 steering behaviours** (`SeekSteeringBehaviorRuntime`, `FleeSteeringBehaviorRuntime`, `ArriveSteeringBehaviorRuntime`, `PursuitSteeringBehaviorRuntime`, `EvadeSteeringBehaviorRuntime`, `InterposeSteeringBehaviorRuntime`, `OffsetPursuitSteeringBehaviorRuntime`, `WanderSteeringBehaviorRuntime`, `AlignmentSteeringBehaviorRuntime`, `CohesionSteeringBehaviorRuntime`, `SeparationSteeringBehaviorRuntime`, `FollowPathSteeringBehaviorRuntime`, `ObstacleAvoidanceSteeringBehaviorRuntime`, `WallAvoidanceSteeringBehaviorRuntime`). `SteeringAgentComponent` runs behaviours that you register on it and produces a `CurrentCommand` once per 1/60 s of elapsed time (four times at most in one update, the last one kept in between), whose desired velocity adds the force, divided by the mass, to the velocity, so an agent approaches and stops alike from 15 to 144 updates per second, within 0.3 unit or 5 % of 60 (`SteeringFrameRateTests`), and as before at 60. Two things still depend on the rate: `Seek` and `Pursuit` never stop, so where they are in their back and forth over a still target differs; and with the physics bridge in force mode, which integrates per frame as before, a very slow approach can arrive seconds apart (5 s for `FollowPath` between 15 and 60). the `IdleBrakingFactor` of the physics bridge is what remains of the velocity after 1/60 s; a velocity the game gives the body (a recoil, a hit) is kept at every rate, because the bridge does not write an already given command again in desired velocity mode (the command of the next step still starts from that velocity); `WanderSteeringBehaviorRuntime` draws its new direction once per 1/60 s of elapsed time, four times at most in one update, so it wanders the same way at every rate ([ADR-0589](../decisions/0589-sixty-updates-per-second-is-the-reference-of-per-update-settings.md)); the engine registers none, no demo or sample does, and two tests register a test class, `ConstantSteeringBehavior`. Their output is untested. They are not documented here as a feature.
- **Steering components** `SteeringObstacleComponent`, `SteeringWallComponent`, `SteeringPhysicsBridgeComponent` and `CharacterControllerSteeringBridgeComponent`: no engine, demo or sample code creates them; only tests do. Placed on an entity (the editor's add-component list offers them), they are driven: `CharacterMotionSystem` updates the agent and the two bridges (`UpdateSteeringAgents`, `UpdateSteeringPhysicsBridges`, `UpdateSteeringBridges`), and every world's `UniformGridSteeringSpatialIndex` reads each `SteeringAgentComponent` at each update and takes the obstacle and wall components as providers. They save their settings. A wall stands where its entity is drawn, with its points at the length authored on them ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)).
- **`SteeringPerformanceDiagnostics`** is never switched on (D24).

The grid pathfinder does not depend on any of these.

The older steering stack (`Steeringbehaviors`, `MovingObject` and their behaviours) and the older graph and search stack, with its path planner, are deleted ([ADR-0465](../decisions/0465-remove-the-ai-code-nobody-calls.md)).

## Performance

- **Cost of a search.** Each `TryFindPath` allocates three arrays of the size of the grid, a priority queue and a list (D28). It runs on a request, not on every frame: `RequestPath` is called once per `MoveTo`. A big grid costs time and memory at each request, even for a short trip.
- **Steering.** Every world rebuilds two neighbour structures at each update, even without a steering agent (D13). See [the architecture page](../architecture/ai-navigation.md).
- **Debug draw.** `NavigationDebugDraw2D.DrawGrid` stops at the primitive budget (2048 by default); call `ResetFrameBudget()` each frame.

## Common errors

| Mistake | What the code does |
|---|---|
| A grid, cell size or cell cost that is zero, negative or not finite | `ArgumentOutOfRangeException` from `NavigationGrid2D` or `NavigationGridCell`. |
| A cell index outside the grid | `ArgumentOutOfRangeException` with the cell and the grid size (`GetCellIndex`, `GetCell`, `SetCell`, `GetWorldPosition`). |
| `SetPath`, `MoveTo` or `FollowTarget` on an entity without `CharacterControllerComponent` | `InvalidOperationException`: "Navigation driver requires a CharacterControllerComponent on the owner entity." |
| A negative stopping distance on the driver | `ArgumentOutOfRangeException`. |
| A `navigation.*` tile map property that does not parse, an unknown layer name, a tileset index out of range, a tile id not in its tileset | `InvalidOperationException` naming the key, layer or tile id (no map name). |
| Start or goal outside the grid, on a blocked cell, or no route | `TryFindPath` returns `false` with a `null` path; the agent sets `HasPath` to false. |
| `NavigateTo` on an entity that lacks the agent, the map, the driver or the controller | The play fails with a message naming the missing part. See [cutscenes.md](cutscenes.md). |
| No grid on the agent | `RequestPath()` returns `false`, no message. |

In a running game, the `draw.navigation` debug tool draws the path of each agent ([debug-tools.md](debug-tools.md#debug-drawings-of-the-engine)).

## Links

- Architecture: [ai-navigation.md](../architecture/ai-navigation.md).
- Review: [retrodoc-review-ai-navigation.md](../audits/retrodoc-review-ai-navigation.md).
- Related guides: [character-motion.md](character-motion.md) (the controller and the authority of commands), [cutscenes.md](cutscenes.md) (the `NavigateTo` action), [tilemaps.md](tilemaps.md) (the tile map the grid can be built from), [navigation-engine-features.md](navigation-engine-features.md) (reference of the grid types), [navigation-engine-features-design-notes.md](navigation-engine-features-design-notes.md) (proposals that are not built).
- ADR: [ADR-0023](../decisions/0023-navigation-v1-on-tilemap-grids.md), [ADR-0256](../decisions/0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md), [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md).
