# Character navigation in CasaEngine

> **Status:** Partial
> **Verified against:** `eddd3b224`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** Reference of the built V1 navigation core (TileMap navigation grid, grid A* pathfinder, navigation agent, controller driver, debug draw); NavMesh 3D, off-mesh links, V2 and V3 features are design only. The usage guide is [ai-navigation.md](ai-navigation.md).
> **Code:** `CasaEngine/Framework/AI/Navigation/` (`NavigationGrid2D`, `GridPathfinder2D`, `NavigationAgentComponent`, `CharacterControllerNavigationDriverComponent`), `CasaEngine/Framework/AI/Pathfinding/`

Original decisions: [ADR-0023](../decisions/0023-navigation-v1-on-tilemap-grids.md). The survey of other engines, V1 as it was proposed, V2 and V3 (3D NavMesh, off-mesh links, navigation polygons, platformer, crowd and so on) are in [navigation-engine-features-design-notes.md](navigation-engine-features-design-notes.md). How to use the grid route is in [ai-navigation.md](ai-navigation.md), how it is built in [the architecture page](../architecture/ai-navigation.md), and the defects found by the review in [retrodoc-review-ai-navigation.md](../audits/retrodoc-review-ai-navigation.md).

Principle: navigation (computing a path) is separate from movement (`CharacterControllerComponent`) and from animation. Navigation does not drive the controller through `Move(...)` (`CharacterControllerComponent.Move`), and does not move it by itself: it produces a path that a driver turns into a move intent `Vector2` for the controller. The driver builds a `CharacterMotionCommand` with the authority `Navigation`; `CharacterMotionSystem` keeps the command of the highest authority per controller and applies it (`SetControlMode`, `SetMoveIntent`) before the controllers update.

```text
NavigationGrid2D
    -> GridPathfinder2D
    -> NavigationPath
    -> NavigationAgentComponent.RequestPath() -> CharacterControllerNavigationDriverComponent.SetPath(...)
    -> CharacterMotionCommand (authority Navigation), selected by CharacterMotionSystem
    -> CharacterControllerComponent.SetMoveIntent(Vector2)
    -> CharacterControllerComponent.Update(...)
```

## Types (V1 built)

All under `CasaEngine/Framework/AI/Navigation/`.

| Type | Role |
|---|---|
| `NavigationGrid2D` | Grid of `NavigationGridCell` (`Width`, `Height`, `CellSize`, `Origin`). A cell is at the position `Origin + ((x + 0.5) * CellSize, 0, (y + 0.5) * CellSize)`: the grid lies in the X/Z plane (`GetWorldPosition`, `TryGetCellFromWorld`, `ProjectToNavigation`). Every cell is blocked at creation. `TryFindPath` delegates to `GridPathfinder2D.Shared`. |
| `NavigationGridCell` | Readonly struct: `IsWalkable`, `Cost` (finite and strictly positive, otherwise `ArgumentOutOfRangeException`), `Layers`; `CanEnter(layerMask)`. |
| `NavigationLayerMask` | Flags: `None`, `Ground`, `Water`, `Flying`, `Door`, `Dangerous`, `All`. |
| `NavigationQuery` | `AgentSettings` (not read by any search), `LayerMask` (`All` by default), `AllowDiagonalMovement` (false), `PreventDiagonalCornerCutting` (true), `CanEnter(cell)`, `Clone()`. |
| `NavigationAgentSettings` | `Radius` (0.35), `Height` (1.8), `MaxSpeed` (3), `LayerMask`. No search reads them (D22). |
| `NavigationPath` | `Points` (list of `Vector3`), `CurrentPointIndex`, `IsFinished`, `Clear`, `AddPoint`. The driver does not read `CurrentPointIndex`: it copies the points and keeps its own index. |
| `GridPathfinder2D` | Grid A* (`TryFindPath` on world positions or on `Point` cells). Cost of a step = cost of the destination cell, multiplied by 1.41421356 on a diagonal; heuristic octile (diagonals) or Manhattan (4 neighbours). Returns `false` (no partial path) if the start or the goal is outside the grid or not walkable for the query, or if there is no route. Diagonals that cut a corner of an obstacle are refused when `PreventDiagonalCornerCutting` is true. The returned path goes through the centre of each cell, from the start cell to the goal cell. |
| `NavigationAgentComponent` | `EntityComponent` and `IWorldSystemDrivenComponent`: `NavigationMap`, `Query`, `Destination`, `CurrentPath`, `StoppingDistance` (0.1), `AutoRequestPathOnUpdate` (true), `HasDestination`, `HasPath`, `ReachedDestination`, `IsPathRequestPending`. `MoveTo(destination)` marks a request, `RequestPath()` computes the path on the grid and sends it to the driver (`SetPath`), `Cancel()` also cancels the driver. It is updated by `CharacterMotionSystem` (`UpdateNavigationAgents`) while it is active. No automatic repath, no dynamic obstacles. |
| `CharacterControllerNavigationDriverComponent` | Follows waypoints (`MoveTo`, `SetPath`, `FollowTarget`, `Cancel`) and produces a `CharacterMotionCommand` of intent (`TryBuildMotionCommand`): the intent is the vector to the target in (X, -Z), normalised at intermediate waypoints and proportional to the remaining distance at the last waypoint (slowing down on arrival). An intermediate waypoint also counts as reached when it has been passed. `AutoSetControlMode` (true), `ControlMode` (`AI`), `RestoreControlModeOnComplete` (true), `IsMoving`, `HasReachedDestination`, `CurrentWaypointIndex`, `Waypoints`, `LastMoveIntent`. |
| `CharacterControllerSteeringBridgeComponent` | Bridge from a `SteeringAgentComponent` to the controller. Not part of the grid route: no engine code adds a behaviour to a steering agent (see [ai-navigation.md](ai-navigation.md#code-that-has-no-caller)). |
| `NavigationDebugDraw2D`, `NavigationDebugDraw3D`, `NavigationDebugDrawBudget` | Thin adapters over `Renderer2DComponent` and `Line3dRendererComponent`, with a primitive budget per frame (2048 by default, `ResetFrameBudget`). 2D: `DrawGrid(grid, visibleCells, query, walkableColor, blockedColor)` (visible cells clipped to the grid), `DrawPath`. 3D: `DrawPath`, `DrawLink`. Nothing in the repository calls the drawing methods; the tests cover the clipping and the budget only. |

`NavigationEdge` (start, end, `EdgeInformation`) is a type of the older path code (`PathPlanner`), not of the grid.

## Navigation data of a TileMap

`NavigationGrid2D.TryCreateFromTileMap(tileMapData, tileSets, cellSize, out grid)` (an overload takes a single `TileSetData`) builds the grid from `TileMapData` without a new asset format. It returns `false` if no layer is marked `navigation.role=grid` (case-insensitive); the navigation layer is explicit, nothing is inferred from a layer name or the look of the tiles. A malformed property, a source tileset out of range or a missing tile throws `InvalidOperationException`.

| Level | Property | Role |
|---|---|---|
| `TileMapLayerData.CustomProperties` | `navigation.role=grid` | Identifies the layer used (the first one found). |
| `TileMapLayerData.CustomProperties` | `navigation.defaultWalkable` (default `false`) | Default walkability of empty cells. |
| `TileMapLayerData.CustomProperties` | `navigation.defaultCost` (default 1) | Default cost when the tile has none. |
| `TileData.CustomProperties` | `navigation.walkable` | Allows or forbids passage; without it the tile is walkable unless `TileData.CollisionType` is `Blocked`. |
| `TileData.CustomProperties` | `navigation.cost` | Cost of crossing the tile. |
| `TileData.CustomProperties` | `navigation.layers` (for example `Ground,Water`, separators `,` `;` `\|`) | Mask of the allowed layers; empty or absent means `All`. |

An empty cell is walkable according to `navigation.defaultWalkable`, with the default cost and all layers.

The grid is always created with its origin at (0, 0, 0): the position of the tile map is not read, `Origin` has no setter, and map row `y` runs along +Z (D30, see [the engine guide](ai-navigation.md#limitations) and [the review](../audits/retrodoc-review-ai-navigation.md)).

## Cutscene integration

`CutsceneActionCoroutineFactory` provides the `NavigateTo` action. It needs, on the target entity, a `NavigationAgentComponent` with its map set, a `CharacterControllerNavigationDriverComponent` and a `CharacterControllerComponent`, then calls `MoveTo` and `RequestPath()` at once. The action is described in [cutscenes.md](cutscenes.md). Demo: `CasaEngine.Demos/Demos/CutsceneNavigateToDemo.cs`.

## Older pathfinding

`AStarSearch<T, TK>`, `DijkstraSearch`, `PathPlanner<T>`, `PathManager<T>` and `PathSmoother` (`CasaEngine/Framework/AI/Pathfinding/`, with `Graph<T, TK>` in `AI/Graphs/`) are generic building blocks that the V1 grid does not use. Nothing in the repository calls them either: `rg -w` on each name over tests and demos finds only their own folders. Defects found in the code, from [the review](../audits/retrodoc-review-ai-navigation.md):

- `PathPlanner<T>`: two methods initialise the search with the entity's node as both source and target (`search.Initialize(closestNodeToEntity, closestNodeToEntity)`) instead of the destination node (D3); `NodesToPositions` reads `graph.GetNode(i)` instead of the listed node, and `ClosestNodeToPosition` returns the index in the neighbours list instead of the node index (D4).
- `AStarSearch<T, TK>` allocates lists on each `Initialize` and builds the path with `Insert(0, ...)`.
- `PathManager<T>.UpdateWithTime` measures time with `DateTime.Today.Ticks`, which does not move during the day, so the time budget never stops the loop (D6).

## Limits

Defects of the grid route are listed in the [engine guide](ai-navigation.md#limitations) (D15, D17, D19 to D22, D28). Not checked for this page: the debug draw on screen, a grid built from a tile map in a running game, and a path that goes around blocked cells with a controller on a real ground (the demo's grid has no blocked cell).

## Tests

`CasaEngine.Tests/AI/Navigation/`: `NavigationGrid2DTests`, `GridPathfinder2DTests`, `NavigationPrimitivesTests`, `NavigationDebugDrawTests`, `CharacterControllerNavigationBridgeTests`, `SteeringSpatialIndexClearTests`; `CasaEngine.Tests/Cutscenes/CutsceneDirectorTests.cs` for `NavigateTo`. Run on 2026-12-23: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.AI.Navigation"` gave 25 passed, 0 failed.
