# Navigation des personnages dans CasaEngine

> **Status:** Partial
> **Verified against:** `7bb760f7`
> **Summary:** Describes the built V1 navigation core (TileMap navigation grid, grid A* pathfinder, navigation agent, controller driver, debug draw); NavMesh 3D, off-mesh links, V2 and V3 features are design only.
> **Code:** `CasaEngine/Framework/AI/Navigation/` (`NavigationGrid2D`, `GridPathfinder2D`, `NavigationAgentComponent`, `CharacterControllerNavigationDriverComponent`), `CasaEngine/Framework/AI/Pathfinding/`

Decisions d'origine : [ADR-0023](../decisions/0023-navigation-v1-on-tilemap-grids.md). Le panorama des moteurs, la V1 telle que proposee, la V2 et la V3 (NavMesh 3D, off-mesh links, navigation polygons, platformer, crowd, etc.) sont dans [navigation-engine-features-design-notes.md](navigation-engine-features-design-notes.md).

Principe : la navigation (calculer un chemin) est separee du deplacement (`CharacterControllerComponent`) et de l'animation. La navigation ne pilote pas le controller par `Move(...)` : elle produit un chemin qu'un driver convertit en intention `Vector2` pour `SetMoveIntent`.

```text
NavigationGrid2D
    -> GridPathfinder2D
    -> NavigationPath
    -> CharacterControllerNavigationDriverComponent.SetPath(...)
    -> CharacterControllerComponent.SetMoveIntent(Vector2)
    -> CharacterControllerComponent.Update(...)
```

## Types (V1 construite)

Tous sous `CasaEngine/Framework/AI/Navigation/`.

| Type | Role |
|---|---|
| `NavigationGrid2D` | Grille de `NavigationGridCell` (`Width`, `Height`, `CellSize`, `Origin`). Une cellule est a la position `Origin + ((x + 0.5) * CellSize, 0, (y + 0.5) * CellSize)` : la grille est dans le plan X/Z (`GetWorldPosition`, `TryGetCellFromWorld`, `ProjectToNavigation`). Toutes les cellules sont bloquees a la creation. `TryFindPath` delegue a `GridPathfinder2D.Shared`. |
| `NavigationGridCell` | Struct : `IsWalkable`, `Cost` (fini et strictement positif, sinon `ArgumentOutOfRangeException`), `Layers` ; `CanEnter(layerMask)`. |
| `NavigationLayerMask` | Flags : `None`, `Ground`, `Water`, `Flying`, `Door`, `Dangerous`, `All`. |
| `NavigationQuery` | `AgentSettings`, `LayerMask` (`All` par defaut), `AllowDiagonalMovement` (false), `PreventDiagonalCornerCutting` (true), `CanEnter(cell)`, `Clone()`. |
| `NavigationAgentSettings` | `Radius` (0.35), `Height` (1.8), `MaxSpeed` (3), `LayerMask`. |
| `NavigationPath` | `Points` (liste de `Vector3`), `CurrentPointIndex`, `IsFinished`, `Clear`, `AddPoint`. |
| `GridPathfinder2D` | A* de grille (`TryFindPath` sur positions monde ou sur cellules `Point`). Cout par cellule = cout de la cellule d'arrivee, diagonale multipliee par 1,41421356, heuristique octile (diagonales) ou Manhattan (4 voisins). Echoue (renvoie `false`, pas de chemin partiel) si depart ou arrivee est hors grille ou non marchable pour la requete. Les diagonales qui coupent un coin d'obstacle sont refusees quand `PreventDiagonalCornerCutting` est vrai. |
| `NavigationAgentComponent` | `EntityComponent` / `IWorldSystemDrivenComponent` : `NavigationMap`, `Query`, `Destination`, `CurrentPath`, `StoppingDistance` (0.1), `AutoRequestPathOnUpdate` (true), `HasDestination`, `HasPath`, `ReachedDestination`, `IsPathRequestPending`. `MoveTo(destination)` marque une requete, `RequestPath()` calcule le chemin sur la grille et l'envoie au driver (`SetPath`), `Cancel()` annule aussi le driver. Il est mis a jour par `CharacterMotionSystem` (`UpdateNavigationAgents`). Pas de repath automatique, pas d'obstacles dynamiques. |
| `CharacterControllerNavigationDriverComponent` | Suit des waypoints (`MoveTo`, `SetPath`, `FollowTarget`, `Cancel`) et produit une `CharacterMotionCommand` d'intention (`TryBuildMotionCommand`) : l'intention est le vecteur vers la cible dans (X, -Z), normalisee aux waypoints intermediaires et proportionnelle a la distance restante au dernier waypoint (ralentissement a l'arrivee). Un waypoint intermediaire est aussi atteint quand il est depasse. `AutoSetControlMode` (true), `ControlMode` (`AI`), `RestoreControlModeOnComplete` (true), `IsMoving`, `HasReachedDestination`, `CurrentWaypointIndex`, `Waypoints`, `LastMoveIntent`. |
| `CharacterControllerSteeringBridgeComponent` | Integration a utiliser quand la source du mouvement est un `SteeringAgentComponent` plutot qu'un chemin de grille. |
| `NavigationDebugDraw2D`, `NavigationDebugDraw3D`, `NavigationDebugDrawBudget` | Adaptateurs fins au-dessus de `Renderer2DComponent` et `Line3dRendererComponent`, avec un budget de primitives par frame (2048 par defaut, `ResetFrameBudget`). 2D : `DrawGrid(grid, visibleCells, query, walkableColor, blockedColor)` (cellules visibles clippees sur la grille), `DrawPath`. 3D : `DrawPath`, `DrawLink`. |

`NavigationEdge` (depart, arrivee, `EdgeInformation`) est un type du chemin legacy (`PathPlanner`), pas de la grille.

## Donnees de navigation d'une TileMap

`NavigationGrid2D.TryCreateFromTileMap(tileMapData, tileSets, cellSize, out grid)` (surcharge a un seul `TileSetData` aussi) construit la grille depuis `TileMapData` sans nouveau format d'asset. Elle renvoie `false` si aucune couche n'est marquee `navigation.role=grid` (insensible a la casse) ; la couche de navigation est explicite, rien n'est deduit du nom ou de l'apparence des tiles. Une propriete mal formee, un tileset source hors limites ou un tile introuvable levent `InvalidOperationException`.

| Niveau | Propriete | Role |
|---|---|---|
| `TileMapLayerData.CustomProperties` | `navigation.role=grid` | Identifie la couche utilisee (la premiere trouvee). |
| `TileMapLayerData.CustomProperties` | `navigation.defaultWalkable` (defaut `false`) | Marche par defaut des cellules vides. |
| `TileMapLayerData.CustomProperties` | `navigation.defaultCost` (defaut 1) | Cout par defaut quand le tile n'en definit pas. |
| `TileData.CustomProperties` | `navigation.walkable` | Autorise ou interdit le passage ; sans cette propriete, le tile est marchable sauf si `TileData.CollisionType` vaut `Blocked`. |
| `TileData.CustomProperties` | `navigation.cost` | Cout de traversee du tile. |
| `TileData.CustomProperties` | `navigation.layers` (ex. `Ground,Water`, separateurs `,` `;` `\|`) | Masque des couches autorisees ; vide ou absent = `All`. |

Une cellule vide est marchable selon `navigation.defaultWalkable`, avec le cout par defaut et toutes les couches.

## Integration cutscene

`CutsceneActionCoroutineFactory` fournit l'action NavigateTo, resolue par `NavigationAgentComponent` et `CharacterControllerNavigationDriverComponent`. Demo : `CasaEngine.Demos/Demos/CutsceneNavigateToDemo.cs`.

## Pathfinding legacy

`AStarSearch<T, TK>`, `DijkstraSearch`, `PathPlanner<T>`, `PathManager<T>`, `PathSmoother` (`CasaEngine/Framework/AI/Pathfinding/`) restent comme briques generiques sur `Graph<T, TK>` ; la grille V1 ne les utilise pas. Defauts constates dans le code :

- `PathPlanner<T>` : deux methodes initialisent la recherche avec le noeud de l'entite comme source et comme cible (`search.Initialize(closestNodeToEntity, closestNodeToEntity)`) au lieu du noeud de destination ; `NodesToPositions` lit `graph.GetNode(i)` au lieu du noeud liste ; `ClosestNodeToPosition` renvoie l'index local dans la liste des voisins.
- `AStarSearch<T, TK>` alloue des listes a chaque `Initialize` et reconstruit le chemin par `Insert(0, ...)`.
- `PathManager<T>.UpdateWithTime` mesure le temps avec `DateTime.Today.Ticks`, qui ne reflete pas le temps ecoule dans la frame.

## Tests

`CasaEngine.Tests/AI/Navigation/` : `NavigationGrid2DTests`, `GridPathfinder2DTests`, `NavigationDebugDrawTests`, `CharacterControllerNavigationBridgeTests` ; `CasaEngine.Tests/Cutscenes/CutsceneDirectorTests.cs` pour NavigateTo.
