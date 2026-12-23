# Revue du système S25 — IA : navigation et steering

- Date : 2026-12-23
- Commit lu : `2a93da157`
- Objet : audit de revue du système S25, IA : navigation et steering, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.47). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S25 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `dc7a886f7`. Lecture seule, sans build ni test.

**Lu en entier :**
- `CasaEngine/Framework/AI/Navigation/` (51 fichiers, racine), tous lus en entier sauf `SteeringPerformanceDiagnostics.cs` (voir plus bas) : `SteeringAgentComponent.cs` (782 lignes), `NavigationAgentComponent.cs` (148), `CharacterControllerNavigationDriverComponent.cs` (282), `CharacterControllerSteeringBridgeComponent.cs` (157), `SteeringPhysicsBridgeComponent.cs` (183), `GridPathfinder2D.cs` (201), `NavigationGrid2D.cs` (251), `NavigationGridCell.cs` (28), `NavigationPath.cs` (36), `NavigationQuery.cs` (27), `NavigationLayerMask.cs` (12), `NavigationAgentSettings.cs` (22), `NavigationEdge.cs` (38), `NavigationDebugDraw2D.cs` (96), `NavigationDebugDraw3D.cs` (51), `NavigationDebugDrawBudget.cs` (35), `UniformGridSteeringSpatialIndex.cs` (412), `UniformGridSteeringNeighborhoodService.cs` (316), `SteeringNeighborhoodFrame2D.cs` (118), `SteeringNeighborhoodCellGrid2D.cs` (112), `SteeringNeighborhoodAggregate.cs` (39), `SteeringSpatialSnapshots.cs` (41), `SteeringObstacleComponent.cs` (40), `SteeringWallComponent.cs` (76), `SteeringAgentSettings.cs` (31), `SteeringAgentKinematics.cs` (15), `SteeringBehaviorRuntime.cs` (62), `SteeringCommand.cs` (14), `SteeringForceVector.cs` (41), `SteeringOutputMode.cs` (6), `MovingObject.cs` (103), les cinq interfaces `ISteering*.cs` (7 à 14 lignes), et les quatorze comportements `*SteeringBehaviorRuntime.cs` (Seek 36, Flee 47, Arrive 50, Pursuit 57, Evade 53, Interpose 57, OffsetPursuit 64, Wander 61, Alignment 59, Cohesion 77, Separation 59, FollowPath 83, ObstacleAvoidance 122, WallAvoidance 374).
- `CasaEngine/Framework/AI/Navigation/SteeringsBehaviors/` (12 fichiers, 713 lignes en tout pour le dossier avec la racine comptée à part) : `Arrive.cs` (53), `Evade.cs` (35), `Flee.cs` (49), `Interpose.cs` (48), `Pursuit.cs` (105), `Seek.cs` (30), `SteeringBehavior.cs` (105), `SteeringBehaviors.cs` (113), `SumAlgorithms.cs` (45), `SumMethod.cs` (7), `WallAvoidance.cs` (48), `Wander.cs` (95).
- `CasaEngine/Framework/AI/Graphs/` (11 fichiers, 713 lignes) : tous en entier (`Graph.cs` 261, `GraphBuilder.cs` 134, `Edge.cs` 85, `WeightedEdge.cs` 49, `AnnotatedEdge.cs` 25, `EdgeInformation.cs` 5, `Node.cs` 54, `NavigationNode.cs` 38, `SpacePartitionNode.cs` 32, `Heuristics.cs` 28, `HeuristicMethod.cs` 2).
- `CasaEngine/Framework/AI/Pathfinding/` (12 fichiers, 1482 lignes) : `AStarSearch.cs` (228), `DijkstraSearch.cs` (209), `DepthFirstSearch.cs` (180), `GraphSearchAlgorithm.cs` (93), `IGraphSearchAlgorithm.cs` (27), `PathManager.cs` (151), `PathPlanner.cs` (326), `PathSmoothAlgorithms.cs` (65), `PathSmoother.cs` (5), `SearchState.cs` (9), `Visibility.cs` (7) en entier ; `WidthFirstSearch.cs` (182) lu par différence ligne à ligne avec `DepthFirstSearch.cs` (`diff` après renommage) et par ses lignes 31-61, 105, 118-134, 159-175.
- La fiche S25 (`docs/audits/retrodoc-audit-systems.md:863-889`) ; la consigne commune ; `AGENTS.md` §9.

**Lu en partie :**
- `SteeringPerformanceDiagnostics.cs` (666) : lignes 89-198, 310-540 ; le reste par `rg` sur `public static`, `Enabled`, LINQ et `new`.
- `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs:165-369` (pas fixe, ordre des appels, commentaire sur le pas).
- `CasaEngine/Framework/Scene/World/World.cs:885-910` ; `CasaEngine/Framework/Scene/Entities/Components/EntityComponent.cs:285-304` ; `PhysicsBaseComponent.cs:42-55, 357-366` ; `CasaEngine/Framework/Common/ObjectBase.cs:55-62` ; `CasaEngine/Framework/Assets/ElementFactory.cs:315-332` ; `Entity.cs:1340-1356` ; `EntityPolicyResolver.cs:120-137` ; `BepuPhysicsEngine.cs:410-423`.
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:225-369, 722-725` (sauvegarde des composants) ; `CasaEngine.Editor/Controls/EntityDetailsPanel.cs:1524-1543` (types de composants ajoutables).
- `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:60-95, 1204-1251, 2024-2079` ; `NavigateToCutsceneActionData.cs` (16, en entier) ; `openspec/specs/cutscene-actions/spec.md:176-185`.
- `CasaEngine.Demos/Demos/CutsceneNavigateToDemo.cs` par `rg` (lignes 21-261) ; `CasaEngine.Tests/AI/Navigation/CharacterControllerNavigationBridgeTests.cs:14-35` ; `GridPathfinder2DTests.cs:18-24` ; noms des tests des six fichiers de `CasaEngine.Tests/AI/Navigation/`.
- Audits cités : `retrodoc-review-character-motion.md` (D2, D3, P4, X1), `retrodoc-review-physics-and-collision.md` (D13, D17, ligne 42), `retrodoc-review-cutscenes.md` (D6, X4) ; ADR-0257 par mots-clés.
- `git log` sur `SteeringAgentComponent.cs` et `SteeringPerformanceDiagnostics.cs` ; `git show --stat 5a1c7793c`.

## 1. Défauts de code

Note générale : `AI/Graphs/`, `AI/Pathfinding/` et `AI/Navigation/SteeringsBehaviors/` n'ont aucun appelant hors de leurs propres fichiers (voir §4, point 2). Les défauts de ce code sont latents. Comme dans `retrodoc-review-physics-and-collision.md` (D1), leur gravité suit la nature du défaut, avec la mention « aucun appelant ».

### D1 — Le constructeur de `Steeringbehaviors` s'affecte le paramètre à lui-même : `owner` reste null
- Gravité : bloquant (plantage certain à l'usage ; aucun appelant)
- Fichier : `CasaEngine/Framework/AI/Navigation/SteeringsBehaviors/SteeringBehaviors.cs:14, 41, 111`
- Symbole : `Steeringbehaviors..ctor`, `RegisterBehavior<T>`, `Calculate`
- Preuve : `owner = owner;` (ligne 14) ; `return sumAlgorithm(behaviors).Truncate(owner.MaxForce);` (ligne 111).
- Faits : le champ `owner` n'est jamais affecté. `Calculate` lève `NullReferenceException`. `RegisterBehavior<T>` passe `owner` null au constructeur de chaque comportement (ligne 41), dont `Calculate` déréférence `owner.Position`.
- Hypothèses : aucune.

### D2 — `Pursuit.IgnoreX`, `IgnoreY` et `IgnoreZ` s'appellent eux-mêmes
- Gravité : bloquant (dépassement de pile à la première lecture ou écriture ; aucun appelant)
- Fichier : `CasaEngine/Framework/AI/Navigation/SteeringsBehaviors/Pursuit.cs:18-46`
- Symbole : `Pursuit.IgnoreX`, `IgnoreY`, `IgnoreZ`
- Preuve : `get => IgnoreX; set { IgnoreX = value; IgnoreX = value; }` (lignes 20-25), même forme pour Y et Z.
- Faits : récursion infinie, donc `StackOverflowException`, qui termine le processus.
- Hypothèses : l'intention était de relayer vers `base` et vers le `Seek` interne.

### D3 — `PathPlanner.GetNowPathOf…ToPosition` cherche de la source vers la source
- Gravité : bloquant (résultat faux ; aucun appelant)
- Fichier : `CasaEngine/Framework/AI/Pathfinding/PathPlanner.cs:158, 194`
- Symbole : `GetNowPathOfPositionsToPosition`, `GetNowPathOfEdgesToPosition`
- Preuve : `search.Initialize(closestNodeToEntity, closestNodeToEntity);` aux deux lignes. `closestNodeTodestination` est calculé (lignes 151 et 187) mais jamais utilisé.
- Faits : la recherche finit aussitôt sur la source. Le chemin rendu ne contient que la source puis `destination` ajoutée en fin (ligne 92), ce qui revient à une ligne droite.
- Hypothèses : aucune.

### D4 — `PathPlanner` confond l'indice dans une liste et l'indice de nœud
- Gravité : bloquant (résultat faux ; aucun appelant)
- Fichier : `PathPlanner.cs:247, 262-265`
- Symbole : `ClosestNodeToPosition`, `NodesToPositions`
- Preuve : `closestNode = i;` où `i` indexe `neighbours`, la liste filtrée rendue par `GetNeighbourNodes` (ligne 231) ; `path.Add(graph.GetNode(i).Position);` au lieu de `nodes[i]` (ligne 264).
- Faits :
  - `NodesToPositions` rend les positions des nœuds 0, 1, 2… du graphe, et non celles du chemin.
  - `ClosestNodeToPosition` ne rend le bon nœud que si `GetNeighbourNodes` ne filtre rien. C'est le cas de `NavigationNode.IsNeighbour`, qui rend toujours `true` (`NavigationNode.cs:24-34`). Ce n'est pas le cas de `SpacePartitionNode` (`SpacePartitionNode.cs:17-26`).
  - Toute méthode de `PathPlanner` appelle d'abord `MovingObject.CanMoveBetween`, qui atteint `BepuPhysicsEngine.WorldRayCast`, lequel lève `NotImplementedException` (`BepuPhysicsEngine.cs:420-423`). C'est le défaut D13 de `retrodoc-review-physics-and-collision.md`, qui cite déjà ces appelants. `PathPlanner` est donc inutilisable aujourd'hui.
- Hypothèses : aucune.

### D5 — `PathSmoothPrecise` supprime l'arête qu'il vient d'allonger
- Gravité : bloquant (résultat faux ; aucun appelant)
- Fichier : `CasaEngine/Framework/AI/Pathfinding/PathSmoothAlgorithms.cs:51-54`
- Symbole : `PathSmoothAlgorithms.PathSmoothPrecise`
- Preuve : `path[i].End = path[j].End; path.RemoveRange(i, j - i);`
- Faits : `RemoveRange(i, j - i)` retire les arêtes i à j-1, donc l'arête i qui vient de recevoir la fin de j. L'arête j reste, avec son ancien début. Le chemin lissé perd le raccourci et garde un segment intermédiaire. `PathSmoothQuick` (lignes 22-26) retire bien `j`, ce qui est cohérent.
- Hypothèses : l'intention était `RemoveRange(i + 1, j - i)`.

### D6 — Le budget de temps de `PathManager` est toujours nul : la boucle tourne jusqu'à la fin de toutes les recherches
- Gravité : bloquant (le budget annoncé est ignoré, gel possible ; aucun appelant)
- Fichier : `CasaEngine/Framework/AI/Pathfinding/PathManager.cs:123, 148`
- Symbole : `PathManager<T>.UpdateWithTime`
- Preuve : `initialTime = DateTime.Today.Ticks;` puis `elapsedTime = DateTime.Today.Ticks - initialTime;`.
- Faits : `DateTime.Today` est la date du jour à minuit, constante dans la journée. `elapsedTime` vaut 0, donc `elapsedTime < AllocatedTime` reste vrai tant qu'il reste des requêtes. `AllocatedTimeForUpdate` n'a aucun effet de borne.
- Hypothèses : aucune.

### D7 — `Graph` : orientation inversée et suppression de nœud qui casse les indices
- Gravité : bloquant (résultat faux ; aucun appelant)
- Fichier : `CasaEngine/Framework/AI/Graphs/Graph.cs:162-173, 219-244, 116, 142`
- Symbole : `Graph<T,TK>.AddEdge`, `RemoveEdge`, `RemoveNode`, `GetNode`, `GetEdgesFromNode`
- Preuve :
  - `//If the graph is a digraph, add the reversed edge` puis `if (Digraph) { … Edges[edge.End].Add(reverseEdge); }` (lignes 162-171), hors du test `IsNodeActive` des lignes 154-160 ;
  - `Edges.RemoveAt(nodeIndex); Nodes.Remove(node);` (224-225), sans renuméroter `Node.Index` ni les `Start`/`End` des arêtes restantes ;
  - `if (index < 0 || index > Nodes.Count)` (116, 142).
- Faits :
  - Un graphe orienté (« digraph ») reçoit des arêtes inverses, un graphe non orienté n'en reçoit pas : c'est l'inverse de l'usage. `GraphBuilder` crée `new Graph<T, TK>(true)` (`GraphBuilder.cs:61`) mais ajoute ses arêtes par `edges.Add` (108), sans passer par `AddEdge`.
  - L'arête inverse est ajoutée même si un nœud est inactif.
  - Après `RemoveNode`, toutes les arêtes qui visent un nœud d'indice supérieur pointent un nœud décalé ; un nœud absent donne `IndexOf` = -1 puis `RemoveAt(-1)`, qui lève.
  - `GetNode(Nodes.Count)` passe le test et lève `ArgumentOutOfRangeException` au lieu de l'exception du message.
- Hypothèses : aucune.

### D8 — `WidthFirstSearch` marque visité le nœud courant au lieu du voisin mis en file
- Gravité : bloquant (résultat faux ; aucun appelant)
- Fichier : `CasaEngine/Framework/AI/Pathfinding/WidthFirstSearch.cs:131-134, 172-175, 118, 159`
- Symbole : `WidthFirstSearch.Search`, `CycleOnce`
- Preuve : `if (Visited[nodeEdges[i].End] == Visibility.Unvisited) { … Enqueue(nodeEdges[i]); Visited[next.End] = Visibility.Visited; }` ; `Route[next.End] = next.Start;` à chaque sortie de file.
- Faits : un nœud atteint par deux voisins est mis en file deux fois. Chaque sortie réécrit `Route` pour ce nœud. Le chemin rendu peut ne plus être le plus court en nombre d'arêtes, qui est la raison d'être d'un parcours en largeur, et la file grossit sans borne utile.
- Hypothèses : l'intention était `Visited[nodeEdges[i].End]`.

### D9 — L'heuristique « euclidienne » rend la distance au carré
- Gravité : bloquant (A* rend un chemin non optimal ; aucun appelant)
- Fichier : `CasaEngine/Framework/AI/Graphs/Heuristics.cs:14`
- Symbole : `Heuristics<T,TK>.EuclideanDistance`
- Preuve : `return (graph.GetNode(node1).Position - graph.GetNode(node2).Position).LengthSquared();`
- Faits : au-delà d'une unité, le carré surestime le coût restant. A* (`AStarSearch.cs:136-144`) n'est alors plus garanti optimal.
- Hypothèses : aucune.

### D10 — `DepthFirstSearch` et `WidthFirstSearch` rendent un chemin sans la source, et null en cas d'échec
- Gravité : mineur (contrat différent des autres implémentations de `IGraphSearchAlgorithm`)
- Fichier : `DepthFirstSearch.cs:33-47, 60-73` ; `WidthFirstSearch.cs:31-44, 58-61`
- Symbole : `PathOfNodes`, `PathOfEdges`
- Preuve : `while (node != Source) { path.Insert(0, node); node = Route[node]; }` ; `return null;`. `AStarSearch.cs:47-56` et `DijkstraSearch.cs:41-47` insèrent la source et rendent une liste vide.
- Faits : avec DFS ou BFS, `PathOfEdges` manque l'arête qui part de la source, et un appelant qui ne teste pas null plante. `PathPlanner.PathOfEdges` (`PathPlanner.cs:106-110`) lit `pathNodes.Count` sans test de null.
- Hypothèses : aucune.

### D11 — Alignment, Cohesion et Separation parcourent les voisins par `foreach` sur une interface : un énumérateur alloué par évaluation
- Gravité : majeur (`AGENTS.md` §9.3, « `foreach` sur un type qui alloue » dans un chemin chaud)
- Fichier : `AlignmentSteeringBehaviorRuntime.cs:27`, `CohesionSteeringBehaviorRuntime.cs:29`, `SeparationSteeringBehaviorRuntime.cs:27` ; `SteeringAgentComponent.cs:264-273`
- Symbole : `Calculate` des trois comportements ; `SteeringAgentComponent.FindNeighborSnapshots`
- Preuve : `foreach (SteeringNeighborSnapshot neighbor in agent.FindNeighborSnapshots(NeighborRadius))`, où le type rendu est `IReadOnlyList<SteeringNeighborSnapshot>`.
- Faits : `foreach` sur `IReadOnlyList<T>` passe par `IEnumerable<T>.GetEnumerator()`, qui boxe l'énumérateur de `List<T>`. Une allocation par comportement, par agent, par pas du système de mouvement. Les autres comportements (`ObstacleAvoidance`, `WallAvoidance`) utilisent une boucle `for` (lignes 47 et 45).
- Hypothèses : aucune.

### D12 — L'index de voisinage recrée une liste par cellule occupée à chaque update du monde
- Gravité : majeur (`AGENTS.md` §9.3, liste temporaire par frame)
- Fichier : `CasaEngine/Framework/AI/Navigation/UniformGridSteeringSpatialIndex.cs:164, 217-221` ; appelé par `World.cs:899`
- Symbole : `UniformGridSteeringSpatialIndex.RebuildNeighborIndex`
- Preuve : `_neighborCells.Clear();` puis `cellSnapshots = []; _neighborCells.Add(cellKey, cellSnapshots);`.
- Faits : `Clear` jette les listes de cellules ; chaque update du monde (`PrepareForWorldUpdate`, `World.cs:899`) réalloue une `List<SteeringNeighborSnapshot>` par cellule occupée, plus ses croissances. Le service voisin, lui, réutilise ses tableaux (`SteeringNeighborhoodFrame2D.EnsureCapacity`, `SteeringNeighborhoodCellGrid2D.EnsureCapacity`).
- Hypothèses : aucune.

### D13 — Deux structures de voisinage reconstruites à chaque update, dont une sans appelant de production
- Gravité : mineur
- Fichier : `World.cs:899-900` ; `UniformGridSteeringSpatialIndex.cs:168-208` ; `UniformGridSteeringNeighborhoodService.cs:106-192, 72, 88` ; `SteeringAgentComponent.cs:275-283`
- Symbole : `PrepareForWorldUpdate` des deux services ; `UniformGridSteeringNeighborhoodService.GetNeighborhoodAggregate` ; `SteeringNeighborhoodAggregateContext`
- Preuve :
  - `SpatialServices.SteeringIndex.PrepareForWorldUpdate(); SpatialServices.NeighborhoodService.PrepareForWorldUpdate();` ;
  - chaque reconstruction parcourt `_world.Entities` et appelle `GetComponent<SteeringAgentComponent>()` puis d'autres `GetComponent` ;
  - `GetNeighborhoodAggregate` fait `new SteeringNeighborhoodAggregateContext(...)` (une classe, `SteeringNeighborhoodAggregate.cs:24`) à chaque requête, même en cache (ligne 72).
- Faits :
  - `rg "GetNeighborhoodAggregate"` hors du dossier : seuls les tests (`MotionAndSteeringRegistrationTests.cs:667-678`) l'appellent. `SteeringAgentComponent.GetNeighborhoodAggregate` n'a aucun appelant.
  - Le coût de parcours de toutes les entités est payé à chaque update, deux fois, même dans un monde sans agent de steering.
- Hypothèses : le service d'agrégat est une version plus rapide de Separation/Alignment/Cohesion qui n'a pas été branchée (voir X2).

### D14 — Les comportements retrouvent leur cible par nom à chaque évaluation
- Gravité : mineur (`AGENTS.md` §9.3, coût linéaire par frame, sans allocation)
- Fichier : `SteeringAgentComponent.cs:234-251, 378-405` ; `PursuitSteeringBehaviorRuntime.cs:18`, `EvadeSteeringBehaviorRuntime.cs:20`, `InterposeSteeringBehaviorRuntime.cs:22-23`, `OffsetPursuitSteeringBehaviorRuntime.cs:22`
- Symbole : `SteeringAgentComponent.FindEntity`, `TryGetEntityMotion(string, …)`
- Preuve : `for (int index = 0; index < Owner.World.Entities.Count; index++) … string.Equals(entity.Name, entityName, StringComparison.OrdinalIgnoreCase)`.
- Faits : chaque évaluation parcourt toutes les entités du monde par comparaison de chaînes, puis fait `GetComponent<PhysicsBaseComponent>()`. Interpose le fait deux fois. Un nom en double rend la première entité trouvée.
- Hypothèses : aucune.

### D15 — Les composants de navigation et de steering ne sauvegardent ni ne relisent leur état
- Gravité : majeur (`AGENTS.md` §9.7 ; l'éditeur propose ces composants à l'ajout, et leurs réglages ne survivent pas à une sauvegarde)
- Fichier : `EditorEntityJsonSerializer.cs:237-242, 340-342, 365-369` ; `ObjectBase.cs:58-62` ; `EntityComponent.cs:298-301` ; `EntityDetailsPanel.cs:1524-1543`
- Symbole : les huit composants du dossier (`SteeringAgentComponent`, `SteeringObstacleComponent`, `SteeringWallComponent`, `SteeringPhysicsBridgeComponent`, `CharacterControllerSteeringBridgeComponent`, `NavigationAgentComponent`, `CharacterControllerNavigationDriverComponent` ; `MovingObject` est abstrait)
- Preuve :
  - aucun d'eux ne surcharge `Load` (`rg "override void (Load|Save)"` sur les trois dossiers : aucun résultat) ni ne porte `[SerializedProperty]` (`rg`) ;
  - la sauvegarde tombe dans `default: SaveEntityComponent(component, node);`, qui écrit `SaveObjectBase` et `"type"` ;
  - `ObjectBase.Load` relit `id` et `name` ;
  - `BuildAddableComponentTypes` propose tout type dérivé d'`EntityComponent` avec constructeur sans paramètre et sans `[Browsable(false)]`.
- Faits :
  - Clés écrites : `id`, `name`, `type`. Clés lues : `id`, `name` (et `type` par `ElementFactory.LoadComponent`). La lecture et l'écriture sont symétriques, mais vides.
  - Sont perdus à la sauvegarde : `Settings` et les comportements d'un agent de steering, `Radius` d'un obstacle (rechargé à 0), `LocalStart`, `LocalEnd` et `Thickness` d'un mur (rechargé en segment nul), `NavigationMap`, `Query` et `StoppingDistance` d'un agent de navigation, les options des ponts et du pilote.
  - `NavigationMap` (`NavigationGrid2D`) n'a aucune forme sérialisée : une action de cutscene `NavigateTo` exige un agent configuré par code (`CutsceneActionCoroutineFactory.cs:1223-1227`).
- Hypothèses : que l'inspecteur de l'éditeur permette de modifier ces propriétés n'a pas été vérifié. Si c'est le cas, la perte est visible par l'auteur ; sinon, ces composants ajoutés depuis l'éditeur sont inertes.

### D16 — L'index des obstacles et des murs n'est pas mis à jour quand ils bougent ou changent de taille
- Gravité : mineur
- Fichier : `UniformGridSteeringSpatialIndex.cs:24, 243-276, 278-307` ; `SteeringObstacleComponent.cs:18, 33` ; `SteeringWallComponent.cs:60-87`
- Symbole : `RebuildStaticIndexIfNeeded`, `_staticIndexDirty`
- Preuve : `_staticIndexDirty` n'est mis à vrai que dans `RegisterProvider` et `RemoveRegistration` ; la reconstruction lit une seule fois `Provider.SteeringObstaclePosition`, `SteeringObstacleRadius`, `SteeringWallStart`…
- Faits : après le premier calcul, un obstacle déplacé (sa position vient de `Owner.RootComponent.Position`), un `Radius` modifié ou un mur tourné restent à l'ancienne place dans les requêtes, jusqu'à ce qu'un autre fournisseur s'inscrive ou se retire.
- Hypothèses : les noms (`_staticIndexDirty`, `RebuildStaticIndexIfNeeded`) indiquent que les obstacles sont voulus statiques ; rien ne le documente ni ne l'impose (setters publics, position lue sur l'entité).

### D17 — Deux navigations qui se chevauchent sur le même pilote rendent un mauvais mode de contrôle
- Gravité : mineur
- Fichier : `CharacterControllerNavigationDriverComponent.cs:192-223, 225-241`
- Symbole : `CharacterControllerNavigationDriverComponent.BeginNavigation`, `Complete`
- Preuve : `_previousControlMode = _controller.ControlMode; _hasPreviousControlMode = true;` sans tester `IsMoving`, puis `_controller.SetControlMode(_previousControlMode);` à la fin.
- Faits : un second `MoveTo`, `SetPath` ou `FollowTarget` pendant un déplacement mémorise `AI` (posé par le premier) au lieu du mode d'origine. À la fin, le contrôleur reste en `AI`. C'est le même défaut que D3 de `retrodoc-review-character-motion.md`, sur un troisième pilote que cet audit n'a pas lu (sa ligne 32 le déclare hors de son périmètre).
- Hypothèses : `NavigationAgentComponent.RequestPath` appelle `SetPath` à chaque nouveau chemin (ligne 104), donc deux `MoveTo` successifs de l'agent suffisent.

### D18 — Deux conventions d'axes dans le même système : steering en X/Y (Z haut), navigation en X/Z (Y haut)
- Gravité : mineur (même nature que D2 de `retrodoc-review-character-motion.md`)
- Fichier :
  - navigation : `CharacterControllerNavigationDriverComponent.cs:142, 276` ; `NavigationGrid2D.cs:132, 137-138` ; `NavigationDebugDraw2D.cs:42-43, 95` ;
  - steering : `SteeringAgentComponent.cs:774` ; `SteeringPhysicsBridgeComponent.cs:64, 109, 120, 151` ; `ObstacleAvoidanceSteeringBehaviorRuntime.cs:21, 52` ; `OffsetPursuitSteeringBehaviorRuntime.cs:28, 38` ; `WallAvoidanceSteeringBehaviorRuntime.cs:42-43, 357` ; `UniformGridSteeringSpatialIndex.cs:131-134, 214-215` ; `SteeringObstacleComponent.cs:33` ; `SteeringWallComponent.cs:114-115` ;
  - pont : `CharacterControllerSteeringBridgeComponent.cs:17, 98-100`.
- Symbole : voir les fichiers
- Preuve :
  - navigation : `intent = new Vector2(toTarget.X, -toTarget.Z);` ; `Origin + new Vector3((x + 0.5f) * CellSize, 0f, (y + 0.5f) * CellSize)` ;
  - steering : `Vector3.Cross(Vector3.UnitZ, forward)` ; `desiredVelocity.Z = 0.0f;` ; `Quaternion.CreateFromAxisAngle(Vector3.UnitZ, …)` ; `Matrix.CreateRotationZ(angle)` ;
  - pont : `SteeringUsesXYPlane = true` puis `new Vector2(desiredVelocity.X, -desiredVelocity.Y)`.
- Faits :
  - Le steering travaille dans le plan X/Y, la navigation dans le plan X/Z ; aucun des deux ne lit les axes du contrôleur (`GetMotionAxes`, cité par D2 de l'audit de mouvement).
  - `SteeringPhysicsBridgeComponent` met à zéro la composante Z de la vitesse d'un corps : dans un monde Y vers le haut (gravité par défaut `(0, -9.87, 0)`, D8 de `retrodoc-review-physics-and-collision.md`), il supprime un axe horizontal et réécrit la composante verticale à chaque pas.
  - Les valeurs par défaut des comportements sont en pixels (`SlowingDistance = 120`, `ThreatDistance = 240`, `DefaultCellSize = 96`), celles de la navigation en mètres (`NavigationAgentSettings.Radius = 0.35f`, la démo utilise des cellules de 1).
- Hypothèses : le steering vient d'un usage 2D vu de dessus. Le test `SteeringBridge_ConvertsAgentDesiredVelocityToControllerIntent` (`CharacterControllerNavigationBridgeTests.cs:30`) fige l'intention `(0.5, -0.25)` pour une vitesse `(0.5, 0.25, 0)` ; le sens qu'en tire le contrôleur dans un monde Y vers le haut n'a pas été vérifié.

### D19 — Un agent de navigation dont le pilote s'arrête sans arriver reste « en chemin » : un `NavigateTo` sans délai attend sans fin
- Gravité : mineur
- Fichier : `NavigationAgentComponent.cs:110-126` ; `CharacterControllerNavigationDriverComponent.cs:124-128, 134-138` ; `CutsceneActionCoroutineFactory.cs:2046-2076` ; `NavigateToCutsceneActionData.cs:15`
- Symbole : `NavigationAgentComponent.Update`, `NavigateToCutsceneInstruction.IsCompleted`
- Preuve :
  - l'agent ne sort de l'état « chemin » que si `!_driver.IsMoving && _driver.HasReachedDestination` (ligne 120) ;
  - le pilote fait `Complete(reachedDestination: false)` quand le contrôleur ou sa racine disparaît (124-128), ou quand la cible suivie n'a plus de racine (134-138) ;
  - l'instruction de cutscene ne finit que si `ReachedDestination`, si l'agent n'a plus ni destination ni chemin, ou au délai ; `TimeoutSeconds` vaut 0 par défaut, et 0 désactive le délai (ligne 2063).
- Faits : dans ces cas, `HasPath` et `HasDestination` restent vrais et `ReachedDestination` faux : l'agent n'est ni arrivé ni annulé, et la cutscene reste sur l'action. Il en va de même si un autre code appelle `MoveTo` sur le pilote : l'agent prend alors l'arrivée du pilote pour la sienne.
- Hypothèses : aucune. L'absence de journal à l'échec d'un `NavigateTo` est déjà D6 de `retrodoc-review-cutscenes.md`.

### D20 — Le chemin de grille commence au centre de la case de départ et finit au centre de la case d'arrivée
- Gravité : question
- Fichier : `GridPathfinder2D.cs:139-161` ; `NavigationAgentComponent.cs:90-105` ; `CharacterControllerNavigationDriverComponent.cs:146-149, 268-273`
- Symbole : `GridPathfinder2D.BuildPath`, `NavigationAgentComponent.RequestPath`
- Preuve : `path.AddPoint(grid.GetWorldPosition(cell.X, cell.Y));` pour toutes les cases, de la case de départ à la case d'arrivée ; `Destination` n'est pas ajoutée ; `HasPassedCurrentWaypoint` rend `false` pour le premier point ; le test `GridPathfinder2D_PrefersLowerTotalCostOverShortestCellCount` attend `path.Points[0] = (0.5, 0, 0.5)`, centre de la case de départ (`GridPathfinder2DTests.cs:20`).
- Faits : l'agent marche d'abord vers le centre de sa propre case, éventuellement à reculons (jusqu'à une demi-diagonale de case), puis s'arrête au centre de la case d'arrivée et non sur `Destination`. `ReachedDestination` devient vrai à une demi-case près de la destination demandée.
- Hypothèses : le test montre que les points de centre sont voulus pour le chercheur ; la question est de savoir si l'agent doit remplacer le premier et le dernier point par sa position et par `Destination`.

### D21 — L'heuristique de grille suppose un coût de case minimal de 1, alors qu'un coût plus petit est accepté
- Gravité : mineur (chemin non optimal pour une grille à coûts inférieurs à 1)
- Fichier : `GridPathfinder2D.cs:108, 164-176` ; `NavigationGridCell.cs:9` ; `NavigationGrid2D.cs:189-190`
- Symbole : `GridPathfinder2D.EstimateCost`, `NavigationGridCell..ctor`
- Preuve : `float stepCost = grid.GetCell(neighborX, neighborY).Cost * GetMovementCost(offset);` ; `return diagonalSteps * DiagonalCost + straightSteps;` ; le constructeur de cellule refuse seulement `cost <= 0f`.
- Faits : avec `navigation.cost` à 0,5, l'heuristique surestime le coût restant ; A* peut alors rendre un chemin plus cher que l'optimal.
- Hypothèses : aucune.

### D22 — `NavigationQuery.AgentSettings` n'est lu par personne, dont un second masque de couches
- Gravité : mineur
- Fichier : `NavigationQuery.cs:5, 7` ; `NavigationAgentSettings.cs:3-14`
- Symbole : `NavigationQuery.AgentSettings`, `NavigationAgentSettings.Radius`, `Height`, `MaxSpeed`, `LayerMask`
- Preuve : `rg "AgentSettings"` : seules la déclaration et `Clone` (ligne 22) l'utilisent.
- Faits : le rayon et la hauteur de l'agent n'entrent pas dans la recherche (aucune marge aux murs). `AgentSettings.LayerMask` coexiste avec `Query.LayerMask`, seul lu par `CanEnter` (ligne 15).
- Hypothèses : aucune.

### D23 — L'accumulation priorisée dépend du nom des comportements et de rapports numériques non expliqués
- Gravité : mineur
- Fichier : `SteeringAgentComponent.cs:644-687`
- Symbole : `SteeringAgentComponent.TryAccumulateForce`
- Preuve : `if (behaviorName == "alignment" || behaviorName == "cohesion" || behaviorName == "wander") return true;` ; `if (behaviorName == "separation") { … negativeResidualSeparationXRatio = 0.93 … nearExhaustedSeparationUpperXRatio = 0.945 … axisAlignedRatioTolerance = 0.022 …`.
- Faits :
  - Renommer un comportement (le nom est un paramètre du constructeur) change le résultat de l'accumulation.
  - Pour `separation`, la décision dépend des seules composantes X et Y de la force cumulée, par rapport à des fractions de `MaxForce` ; aucun commentaire ne dit d'où viennent ces valeurs.
- Hypothèses : ces règles ont été calées pour reproduire une trace de référence. Le commit qui a ajouté ce code s'intitule « fix(steering): restore buckland runtime behavior » (`5a1c7793c`, 151 lignes ajoutées dans ce fichier). À confirmer par l'auteur.

### D24 — Le diagnostic de performance du steering n'est jamais activé
- Gravité : mineur
- Fichier : `SteeringPerformanceDiagnostics.cs:317, 326-358, 393-396, 453-458, 600-625`
- Symbole : `SteeringPerformanceDiagnostics.SetEnabled`, `BeginFrame`, `CompleteFrame`, `RecordVehicleScriptUpdate`, `RecordVehicleScriptDraw`, `RecordBridgeUpdate`, `RecordSharedBehaviorPhase`
- Preuve : `rg "SteeringPerformanceDiagnostics\.(SetEnabled|BeginFrame|CompleteFrame|LatestSnapshot|RecordVehicle|RecordBridge|RecordSharedBehaviorPhase|Reset)"` sur tout le dépôt : aucun résultat.
- Faits :
  - `Enabled` vaut toujours false : tous les appels `Record*` des agents et des index sortent à la première ligne. Les 666 lignes n'ont aucun effet.
  - Les métriques « VehicleScript » n'ont aucun producteur dans le dépôt.
  - S'il était activé, `CompleteFrame` ferait du LINQ (`Concat`, `Distinct`, `ToArray`, `Where`, `OrderByDescending`) et une allocation de tableau par frame. C'est un état global statique mutable (`AGENTS.md` §9.2).
- Hypothèses : le consommateur (« vehicle script ») est hors de ce dépôt.

### D25 — Code mort et bouchons dans l'ancienne famille de steering
- Gravité : mineur
- Fichier et symbole :
  - `SumAlgorithms.cs:28-44` : `WeightedRunningSumWithPrioritization` et `PrioritizedDithering` rendent `Vector3.Zero` sans rien calculer.
  - `SteeringBehavior.cs:79-82, 99-102` : `if (ignoreZ) { vector.Y = 0; }`, l'axe Z n'est jamais filtré.
  - `MovingObject.cs:84-87` : le paramètre `type` du constructeur n'est pas utilisé ; `CanMoveBetween` et `NearBodyWorldRayCast` (95-103) atteignent les méthodes qui lèvent `NotImplementedException` (D13 de `retrodoc-review-physics-and-collision.md`).
  - `NavigationNode.cs:24-34` : `IsNeighbour` rend toujours `true`, le filtre est en commentaire (`//return !Jad.Physics.WorldRayCast(...)`).
  - `WallAvoidance.cs:13` : `new Vector3[3]` à chaque calcul ; lignes 26-29, `owner.Position = position;` réécrit la position avec elle-même.
  - `Seek.cs:25` : `Vector3.Normalize` d'un vecteur nul quand la cible est atteinte, donc NaN.
- Preuve : les lignes citées ; `rg` : aucun type dérivé de `MovingObject` (`rg ": MovingObject"`), aucun appelant de `Steeringbehaviors`.
- Faits : rien de ce code n'est atteint.
- Hypothèses : aucune.

### D26 — Wander tire au hasard sans graine : le comportement n'est pas reproductible
- Gravité : mineur
- Fichier : `WanderSteeringBehaviorRuntime.cs:7, 13, 31-32` ; `SteeringsBehaviors/Wander.cs:18, 26`
- Symbole : `WanderSteeringBehaviorRuntime._random`, `Wander.generator`
- Preuve : `private readonly Random _random = new();` ; `generator = new Random();`.
- Faits : deux exécutions identiques donnent des trajectoires différentes ; `Clone` crée un nouveau générateur et un nouveau point de départ (ligne 13). Rien ne permet d'injecter une graine.
- Hypothèses : sans conséquence si aucun test ni rejeu n'en dépend.

### D27 — Qui pilote le transform d'un agent de steering n'est pas défini quand deux ponts coexistent
- Gravité : question (`AGENTS.md` §9.6, « clarifier qui pilote le transform »)
- Fichier : `SteeringPhysicsBridgeComponent.cs:57-72, 151` ; `CharacterControllerSteeringBridgeComponent.cs:60-71` ; `PhysicsBaseComponent.cs:357-366` ; `CharacterMotionSystem.cs:246-254`
- Symbole : `SteeringPhysicsBridgeComponent.Update`, `CharacterControllerSteeringBridgeComponent.TryBuildMotionCommand`
- Preuve :
  - le pont physique écrit `_physicsComponent.Velocity`, appelle `AdvanceKinematic` (qui déplace `Parent.LocalTransform.Position`) et écrit `_sceneComponent.LocalOrientation` ;
  - le pont contrôleur soumet une intention au contrôleur, avec l'autorité `Steering` ;
  - le système appelle les deux dans le même pas (`UpdateSteeringPhysicsBridges` puis `UpdateSteeringBridges`).
- Faits :
  - Rien n'empêche une entité de porter les deux ponts : le corps cinématique et le contrôleur déplacent alors chacun l'entité.
  - Le pont physique écrit l'orientation de la racine comme un angle monde dans `LocalOrientation`, sans tenir compte d'un parent.
  - `AdvanceKinematic` ajoute la vitesse dans le repère local du parent : déjà relevé par `retrodoc-review-physics-and-collision.md` (ligne 42, sous D34 de `retrodoc-review-sprites.md`).
  - Le steering lui-même ne touche jamais le transform : il produit `CurrentCommand` (`SteeringAgentComponent.cs:154`), lu par l'un ou l'autre pont.
- Hypothèses : les deux ponts sont exclusifs par intention ; ce n'est écrit nulle part.

### D28 — Chaque recherche sur grille alloue trois tableaux de la taille de la grille
- Gravité : mineur
- Fichier : `GridPathfinder2D.cs:41-55, 141, 154`
- Symbole : `GridPathfinder2D.TryFindPath`, `BuildPath`
- Preuve : `int[] cameFrom = new int[nodeCount]; float[] costs = new float[nodeCount]; bool[] closed = new bool[nodeCount];` ; `var open = new PriorityQueue<int, float>();` ; `var reversedCells = new List<int>();` ; `new NavigationPath()`.
- Faits : la recherche n'a lieu qu'à la demande de chemin (`NavigationAgentComponent.RequestPath`, verrouillée par `_needsPath`), pas à chaque frame. Le coût est en O(largeur × hauteur) par demande, même pour un trajet court. `GridPathfinder2D.Shared` (ligne 10) est sans état, et ne pourrait donc pas réutiliser ces tampons tel quel.
- Hypothèses : aucune.

### D29 — `GraphBuilder` relie aussi les cases interdites, au coût `float.MaxValue`
- Gravité : mineur (aucun appelant)
- Fichier : `GraphBuilder.cs:98-108`
- Symbole : `GraphBuilder.NavGraphFromMatrixFile`
- Preuve : `if (weights[yPos + i, xPos + j] == -1) { edge.Cost = float.MaxValue; }` puis `edges.Add(edge);`.
- Faits : une case interdite reste atteignable. Quand c'est le seul passage, Dijkstra et A* rendent `CompletedAndFound` avec un chemin qui la traverse. Le fichier est lu par `StreamReader` et lève `Exception` générique, sans nom de fichier dans le message.
- Hypothèses : aucune.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Recherche `rg -i "psx|playstation|decompil"` sur les trois dossiers : aucun résultat. Les seules provenances nommées sont un portage de bibliothèque d'IA, sans lien avec la PSX :
- le commit `5a1c7793c` « fix(steering): restore buckland runtime behavior » (2026-03-26) touche les comportements runtime, `SteeringAgentComponent` et `SteeringPhysicsBridgeComponent` (`git show --stat`). « Buckland » est le nom d'un auteur de livre d'IA de jeu ; le fait établi est le mot dans le message de commit ;
- `NavigationNode.cs:34` cite `Jad.Physics.WorldRayCast` en commentaire, nom d'une ancienne bibliothèque.

Le pas fixe du système de mouvement, qui pilote ces agents, est déjà P4 de `retrodoc-review-character-motion.md`.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — La vitesse désirée du steering change d'un incrément par update, et non avec le temps écoulé
- Fichiers : `SteeringAgentComponent.cs:541-577` ; `SteeringPhysicsBridgeComponent.cs:58-61` ; `CharacterControllerSteeringBridgeComponent.cs:97`
- Symboles : `SteeringAgentComponent.CalculateCommand`, `SteeringPhysicsBridgeComponent.Update`, `CharacterControllerSteeringBridgeComponent.TryBuildCommand`
- Preuve :
  - `desiredVelocity = new SteeringForceVector(Kinematics.Velocity.X + totalForce.X / Settings.Mass, …)` : `elapsedTime` n'intervient pas ;
  - le pont physique en mode `DesiredVelocity` prend cette vitesse telle quelle ; en mode `Force` (défaut, `SteeringAgentSettings.cs:13`) il intègre `force / mass * elapsedTime` (ligne 107) ;
  - le pont contrôleur lit toujours `command.DesiredVelocity`, quel que soit `OutputMode`.
- Ce que la feature reproduit : l'intégration « vitesse += force / masse » d'une boucle à pas constant.
- Pourquoi c'est un soupçon : aucune source ne nomme la PSX ni la décompilation. Le commit « restore buckland runtime behavior » indique un portage d'une bibliothèque d'IA. Avec le système en mode variable (`FixedTimeStep` 0, `CharacterMotionSystem.cs:179-183`), l'accélération dépend du nombre de frames, ce qui va contre la règle du dépôt : tout avance avec le temps écoulé. Le commentaire du système (`CharacterMotionSystem.cs:216-218`) affirme que les agents de steering « only ever accumulate `elapsedTime` linearly », ce que ce calcul contredit.
- Systèmes qui en dépendent : S25, S06 (contrôleur), S05 (corps physique).
- Piste : demander si l'intégration par update est voulue (reproduction d'une référence) ou s'il faut y faire entrer le pas.

### H2 — Wander borne le pas à 16 ms au minimum
- Fichiers : `WanderSteeringBehaviorRuntime.cs:29`
- Symbole : `WanderSteeringBehaviorRuntime.Calculate`
- Preuve : `float jitter = Math.Max(0.0f, JitterPerSecond) * Math.Max(elapsedTime, 0.016f);`
- Ce que la feature reproduit : un tremblement au moins égal à celui d'une frame à 60 Hz.
- Pourquoi c'est un soupçon : aucune source ne nomme la PSX. Au-dessus de 60 images par seconde, ou en pas fixe plus court, le tremblement par seconde augmente avec la fréquence, contre la règle du temps écoulé.
- Systèmes qui en dépendent : S25.
- Piste : demander l'origine de la valeur 0,016.

### H3 — L'ancienne famille de steering et `PathManager` avancent d'un pas par appel
- Fichiers : `SteeringsBehaviors/Wander.cs:76-94` ; `SteeringBehavior.cs:66` ; `PathManager.cs:84-115`
- Symboles : `SteeringBehavior.Calculate()` (sans paramètre de temps), `Wander.Calculate`, `PathManager<T>.UpdateWithCycles`
- Preuve : `public abstract Vector3 Calculate();` ; `wanderTarget += new Vector3(jitter * …)` à chaque appel ; `while (elapsedCycles < AllocatedCycles …)` par `Update`.
- Ce que la feature reproduit : des comportements et une recherche découpée en cycles à chaque tick.
- Pourquoi c'est un soupçon : aucune source ne nomme la PSX. Le budget en cycles par update est une technique de recherche découpée dans le temps ; le budget en temps est cassé (D6). Contre la règle du temps écoulé pour le tremblement de Wander. Aucun appelant.
- Systèmes qui en dépendent : aucun (code mort).
- Piste : à confirmer par l'auteur, ou à traiter avec le retrait de l'ancienne famille (X1).

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Deux familles de comportements de steering
- Fichiers et symboles : A = `SteeringBehaviorRuntime` et ses quatorze sous-classes, agrégées par `SteeringAgentComponent` ; B = `SteeringsBehaviors/SteeringBehavior` et ses huit sous-classes (`Seek`, `Flee`, `Arrive`, `Pursuit`, `Evade`, `Interpose`, `WallAvoidance`, `Wander`), agrégées par `Steeringbehaviors` et `SumAlgorithms`, sur `MovingObject`.
- Preuve :
  - Seek : `Vector3.Normalize(toTarget) * kinematics.MaxSpeed; return desiredVelocity - kinematics.Velocity;` (`SeekSteeringBehaviorRuntime.cs:26-27`) contre `Vector3.Normalize(targetPosition - …) * owner.MaxSpeed; force = desiredVelocity - …Velocity` (`Seek.cs:25-26`) ;
  - Pursuit : même test `relativeHeading < -0.95f && Vector3.Dot(toEvader, …) > 0.0f` (`PursuitSteeringBehaviorRuntime.cs:27`, `Pursuit.cs:68`) ;
  - Flee : même constante `AlwaysFlee = -1.0f` (`FleeSteeringBehaviorRuntime.cs:7`, `Flee.cs:7`) ;
  - registre par nom et somme pondérée dans les deux agrégateurs (`SteeringAgentComponent.cs:167-232, 587-612` ; `SteeringBehaviors.cs:26-107`, `SumAlgorithms.cs:11-26`).
- Ce qu'ils font en commun : les mêmes comportements de Reynolds, la même somme pondérée.
- Divergence : A porte en plus OffsetPursuit, Alignment, Cohesion, Separation, FollowPath, ObstacleAvoidance, l'accumulation priorisée et l'index spatial ; B lit les murs par rayon physique (non implémenté) et filtre les axes.
- Qui appelle A : aucun code de production ne construit un des quatorze comportements (`rg -w` sur chaque nom de classe, tests compris : aucun résultat hors de son fichier). Seul un test enregistre un comportement, une classe de test `ConstantSteeringBehavior` (`CharacterControllerNavigationBridgeTests.cs:21, 239, 332`). Qui appelle B : personne (`rg`, CodeGraph).
- Systèmes qui en dépendent : S25 seul.
- Piste : B est mort et défectueux (D1, D2, D25) ; candidat au retrait, à confirmer par l'auteur.

### X2 — Deux grilles de voisinage reconstruites à chaque update, sur les mêmes agents
- Fichiers et symboles : A = `UniformGridSteeringSpatialIndex` (cellules `Dictionary<long, List<SteeringNeighborSnapshot>>`, `QueryNeighbors`) ; B = `UniformGridSteeringNeighborhoodService` avec `SteeringNeighborhoodFrame2D` et `SteeringNeighborhoodCellGrid2D` (tableaux par champ, `GetNeighborhoodAggregate`).
- Preuve :
  - même `DefaultCellSize = 96.0f` (`UniformGridSteeringSpatialIndex.cs:10`, `UniformGridSteeringNeighborhoodService.cs:12`) ;
  - même extraction d'un participant, copiée : fournisseur précis, sinon `ResolveEntityMotion`, puis `TryGetCollisionRadius` (`UniformGridSteeringSpatialIndex.cs:183-208` contre `UniformGridSteeringNeighborhoodService.cs:128-164`) ;
  - même `CombineCellKey` en trois endroits (`UniformGridSteeringSpatialIndex.cs:409-412`, `SteeringNeighborhoodCellGrid2D.cs:109-112` avec `^` au lieu de `|`, équivalents ici) ;
  - le test de rayon `radius + CollisionRadius` est le même (`UniformGridSteeringSpatialIndex.cs:133`, `UniformGridSteeringNeighborhoodService.cs:263`) ;
  - B calcule en un passage la séparation, le cap moyen et le centre, que Separation, Alignment et Cohesion recalculent chacun sur les voisins de A.
- Ce qu'ils font en commun : le voisinage 2D des agents actifs, par cellules.
- Qui appelle A : `SteeringAgentComponent.EnsureNeighborCache` (ligne 306), appelé par `FindNeighborEntities`/`FindNeighborSnapshots`, donc par Alignment, Cohesion et Separation ; `World.cs:899`. Qui appelle B : `World.cs:900` (reconstruction) et les tests ; aucune requête de production (D13).
- Systèmes qui en dépendent : S25, `WorldSpatialServices` (S01 ou monde).
- Piste : garder une seule grille, à trancher par l'auteur.

### X3 — Deux piles de recherche de chemin, avec deux files de priorité
- Fichiers et symboles : A = `GridPathfinder2D` sur `NavigationGrid2D`, file `System.Collections.Generic.PriorityQueue<int, float>` ; B = `Graph<T,TK>` construit par `GraphBuilder.NavGraphFromMatrixFile` (une grille lue d'un fichier), recherché par `AStarSearch`/`DijkstraSearch` sur `CasaEngine.Core.Collections.IndexedPriorityQueue<double>`, planifié par `PathPlanner`/`PathManager`.
- Preuve : `var open = new PriorityQueue<int, float>();` (`GridPathfinder2D.cs:55`) ; `Queue = new IndexedPriorityQueue<double>(FCosts);` (`AStarSearch.cs:105`) ; grille à 8 voisins dans les deux (`GridPathfinder2D.cs:183-196`, `GraphBuilder.cs:80-110`).
- Ce qu'ils font en commun : A* sur une grille de coûts à 8 voisins.
- Qui appelle A : `NavigationGrid2D.TryFindPath` (ligne 153) ← `NavigationAgentComponent.RequestPath` (ligne 90) ← `CutsceneActionCoroutineFactory.TryStartNavigateTo` (ligne 1243), `CutsceneNavigateToDemo`, et les tests `GridPathfinder2DTests`. Qui appelle B : personne hors de `AI/Graphs` et `AI/Pathfinding` (`rg -F` sur chaque type ; CodeGraph : `PathPlanner` n'a pour appelant que `PathManager`).
- Systèmes qui en dépendent : S25, S22 (cutscenes) par A.
- Piste : B est mort et défectueux (D3 à D10, D29). `IndexedPriorityQueue` (hors périmètre) a un test (`CollectionBehaviorTests.cs`) mais aucun appelant de production en dehors de B.

### X4 — Les quatre algorithmes de graphe se recopient
- Fichiers et symboles : `AStarSearch`, `DijkstraSearch`, `DepthFirstSearch`, `WidthFirstSearch`.
- Preuve :
  - dans chacun, `Search()` est la boucle de `CycleOnce()` recopiée (`AStarSearch.cs:112-167` contre `169-227`, `DijkstraSearch.cs:106-154` contre `156-208`, `DepthFirstSearch.cs:106-140` contre `142-179`) ;
  - `DijkstraSearch` est `AStarSearch` avec l'heuristique nulle, que `Heuristics.DjisktraDistance` fournit déjà (`Heuristics.cs:25-28`, `return 0;`) ;
  - `DepthFirstSearch` et `WidthFirstSearch` ne diffèrent que par `Stack`/`Queue`, les commentaires et la ligne `Visited` (sortie de `diff` après renommage, D8).
- Qui appelle : personne (X3).
- Systèmes qui en dépendent : aucun.
- Piste : à traiter avec X3.

### X5 — Un troisième pilote « aller vers un point » sur le contrôleur de personnage
- Fichiers et symboles : `CharacterControllerNavigationDriverComponent`, à côté de `CharacterMotionSystem.CharacterMoveToRequest` et de `CharacterControllerMoveToDriverComponent` (X1 de `retrodoc-review-character-motion.md`, qui ne cite pas ce troisième).
- Preuve : `private const float CompletionEpsilon = 0.0001f;` (ligne 10) ; `Math.Max(StoppingDistance, CompletionEpsilon)` (143) ; mémorisation et restitution de `_previousControlMode` (216-217, 234-237) ; `_controller.Stop()` à la fin (233) ; normalisation de l'intention au-delà de 1 (167-170). Mêmes éléments que ceux listés par X1 de l'audit de mouvement.
- Divergence : ce pilote suit une liste de points et accepte un point dépassé ; il émet `CharacterMotionAuthority.Navigation` ; il garde le plan X/Z figé (D18) et le défaut de mode (D17).
- Qui appelle : `CharacterMotionSystem.UpdateNavigationDrivers` (`CharacterMotionSystem.cs:348-357`) ; `NavigationAgentComponent.RequestPath` (`SetPath`, ligne 104) ; `NavigationAgentComponent.Cancel` ; tests `CharacterControllerNavigationBridgeTests`.
- Systèmes qui en dépendent : S25, S06, S22.
- Piste : un seul pilote de suivi de points, à trancher par l'auteur.

### X6 — La rampe d'arrivée et le seek recopiés dans plusieurs comportements runtime
- Fichiers et symboles : `ArriveSteeringBehaviorRuntime.cs:35-39`, `InterposeSteeringBehaviorRuntime.cs:42-45`, `OffsetPursuitSteeringBehaviorRuntime.cs:49-52`, `FollowPathSteeringBehaviorRuntime.cs:59-65` (rampe) ; `SeekSteeringBehaviorRuntime.cs:26-27`, `PursuitSteeringBehaviorRuntime.cs:38-48` (méthode `Seek` privée), `CohesionSteeringBehaviorRuntime.cs:58-59`, `FleeSteeringBehaviorRuntime.cs:36-37`, `EvadeSteeringBehaviorRuntime.cs:41-42` (seek ou flee).
- Preuve : `float rampedSpeed = kinematics.MaxSpeed * (distance / …); float clippedSpeed = Math.Min(rampedSpeed, kinematics.MaxSpeed); Vector3 desiredVelocity = toTarget * (clippedSpeed / distance); return desiredVelocity - kinematics.Velocity;` dans les quatre ; FollowPath fige en plus `slowingDistance = 120.0f` (ligne 61) au lieu d'une propriété.
- Qui appelle : personne en production (X1).
- Systèmes qui en dépendent : S25.
- Piste : une aide partagée de rampe et de seek.

### 3.2 Candidats

### C1 — `SteeringPhysicsBridgeComponent.WrapAngle` et `MathHelper.WrapAngle`
- Fichiers et symboles : `SteeringPhysicsBridgeComponent.cs:170-183` (`WrapAngle`, boucles `while` de ±2π).
- Preuve : la méthode privée ramène un angle dans [-π, π].
- Ce qu'ils font en commun : MonoGame (API XNA) expose `MathHelper.WrapAngle` pour le même besoin. Ce fait vient de l'API publique de MonoGame, non relue dans ce dépôt ; `rg "MathHelper.WrapAngle"` dans `CasaEngine/` ne trouve aucun usage.
- Qui appelle : `ApplyOrientation` (ligne 147).
- Systèmes qui en dépendent : S25.
- Piste : vérifier l'API de la version de MonoGame utilisée.

### C2 — `SteeringForceVector.Truncate` et `Geometry3D.Truncate`
- Fichiers et symboles : `SteeringForceVector.cs:20-32` (double) ; `CasaEngine/Core/Math/Extensions/Geometry3D.cs:172` (`Vector3`, float, non relu au-delà de la signature).
- Preuve : même nom, même rôle (bornage de la longueur).
- Qui appelle : `SteeringAgentComponent.CalculateCommand` (549, 557, 561) pour le premier ; `SteeringPhysicsBridgeComponent.cs:60, 108` et `Steeringbehaviors.Calculate` pour le second.
- Systèmes qui en dépendent : S25.
- Piste : la version double sert la précision des kinématiques précises (`ISteeringPreciseKinematicsProvider`) ; à confirmer.

### C3 — Trois jeux de limites de mouvement pour un même agent
- Fichiers et symboles : `SteeringAgentSettings` (`Mass`, `MaxSpeed`, `MaxForce`, `MaxTurnRate`) ; `MovingObject` (`mass`, `maxSpeed`, `maxForce`, `maxTurnRate`, `MovingObject.cs:15-18`) ; `NavigationAgentSettings.MaxSpeed` (non lu, D22) ; `PhysicsBaseComponent._maxSpeed`, `_maxForce`, `_maxTurnRate` (D17 de `retrodoc-review-physics-and-collision.md`).
- Preuve : les champs cités.
- Qui appelle : seul `SteeringAgentSettings` est lu (`SteeringAgentComponent.cs:530-538`, ponts).
- Systèmes qui en dépendent : S25, S05.
- Piste : les trois autres sont des restes.

### C4 — Trois représentations d'un chemin
- Fichiers et symboles : `NavigationPath` (liste de points et `CurrentPointIndex`) ; la copie `_waypoints` et `CurrentWaypointIndex` du pilote (`CharacterControllerNavigationDriverComponent.cs:11, 30`) ; `List<NavigationEdge>` de l'ancienne pile (`PathPlanner.PathOfEdges`) ; `FollowPathSteeringBehaviorRuntime._waypoints`.
- Preuve : `NavigationPath.CurrentPointIndex` et `IsFinished` (`NavigationPath.cs:9-27`) ne sont lus par aucun code du moteur (`rg` hors tests : `NavigationPrimitivesTests` seulement) ; le pilote recopie `path.Points` (ligne 79-82) et tient son propre indice.
- Qui appelle : voir X3, X5.
- Systèmes qui en dépendent : S25.
- Piste : à trancher par l'auteur.

## 4. Réponses aux points de la fiche S25

1. **Périmètre en fichiers** : confirmé, 51 + 12 dans `AI/Navigation/`, 11 dans `AI/Graphs/`, 12 dans `AI/Pathfinding/` (`fd -e cs`), soit 86. Lecture : `AI/Navigation/` en entier sauf `SteeringPerformanceDiagnostics.cs` (en partie) ; `AI/Graphs/` en entier ; `AI/Pathfinding/` en entier, `WidthFirstSearch.cs` par différence avec `DepthFirstSearch.cs`. Aucun fichier non lu.
2. **Ce qui est réellement appelé** (outil : `rg -w` puis `rg -F` sur chaque nom de type dans tout le dépôt, `bin/` et `obj/` exclus ; CodeGraph pour `PathPlanner`, `Steeringbehaviors`, `SeekSteeringBehaviorRuntime`, `GetNeighborhoodAggregate`) :
   - Comportements runtime : les quatorze (`Seek`, `Flee`, `Arrive`, `Pursuit`, `Evade`, `Interpose`, `OffsetPursuit`, `Wander`, `Alignment`, `Cohesion`, `Separation`, `FollowPath`, `ObstacleAvoidance`, `WallAvoidance`) n'ont aucun appelant hors de leur fichier, ni en production ni en test. `SteeringAgentComponent` est appelé par `CharacterMotionSystem` (enregistrement et update), `EntityPolicyResolver.cs:132`, et les tests (avec un comportement de test).
   - Ancienne famille : `Steeringbehaviors`, `SumAlgorithms` et les huit comportements : aucun appelant. `MovingObject` : aucune classe dérivée.
   - Recherche de chemin : `GridPathfinder2D` est appelé par `NavigationGrid2D.TryFindPath` ← `NavigationAgentComponent.RequestPath` ← action `NavigateTo`, démo `CutsceneNavigateToDemo`, tests. `AStarSearch`, `DijkstraSearch`, `DepthFirstSearch`, `WidthFirstSearch`, `PathPlanner`, `PathManager`, `PathSmoothAlgorithms` : aucun appelant hors de leurs dossiers.
   - Graphes : `Graph<T,TK>`, `GraphBuilder`, `Heuristics`, `NavigationNode`, `SpacePartitionNode`, `AnnotatedEdge`, `WeightedEdge`, `Edge` : aucun appelant hors de `AI/Graphs` et `AI/Pathfinding`. `NavigationGrid2D` (la seule grille vivante) est appelée par la démo, les cutscenes et les tests.
   - Composants : `SteeringObstacleComponent` et `SteeringWallComponent` : tests seulement. `SteeringPhysicsBridgeComponent` et `CharacterControllerSteeringBridgeComponent` : `CharacterMotionSystem`, tests. `NavigationAgentComponent` et `CharacterControllerNavigationDriverComponent` : `CharacterMotionSystem`, cutscenes, démo, tests.
   - Débogage : `NavigationDebugDraw2D` et `NavigationDebugDrawBudget` : tests seulement ; `NavigationDebugDraw3D` : aucun appelant. Aucun dessin de debug pour les obstacles, les murs ou les forces de steering.
   - `SteeringPerformanceDiagnostics` : jamais activé (D24).
3. **`SteeringAgentComponent` (ligne 63), exécute les comportements et produit `CurrentCommand`** : confirmé (`Update`, lignes 144-165). Il ne pilote pas le transform : il lit la position de la racine et la vitesse du composant physique (`RefreshKinematics`, 521-539). Le transform est piloté soit par `SteeringPhysicsBridgeComponent` (vitesse du corps, `AdvanceKinematic` pour un corps cinématique, orientation écrite directement), soit par `CharacterControllerSteeringBridgeComponent` (intention soumise au contrôleur, autorité `Steering`, appliquée par `CharacterMotionSystem.ApplyCommands`). Voir D27. Lien avec le mouvement de personnage : D2 (plan X/Z), D3 (mode de contrôle) et X1 de `retrodoc-review-character-motion.md` s'appliquent au pilote de navigation (D17, D18, X5) ; le pas fixe (P4 de cet audit) cadence agents et ponts. Pas de temps : `elapsedTime` du pas du système de mouvement, variable par défaut ou fixe (`CharacterMotionSystem.cs:179-199`), transmis à `Update` ; il n'entre pas dans la vitesse désirée (H1).
4. **`SteeringBehaviorRuntime` et sous-classes** : confirmé ; les sous-classes sont lues, aucune n'a d'appelant (point 2).
5. **`UniformGridSteeringNeighborhoodService`, cache par agent `AgentCacheBucket`** : confirmé (lignes 14-24, 64-76), sur `ConditionalWeakTable`. Le service n'est requis par aucun code de production (D13, X2).
6. **`GridPathfinder2D.TryFindPath`, `PriorityQueue<int, float>`, `1.41421356f`, `EstimateCost`** : confirmé et lu en entier. Défauts : D20, D21, D28.
7. **`NavigationGrid2D`, contenu non lu** : lu. Plan X/Z, origine `Origin`, cellules bloquées par défaut, construction depuis une couche de tuiles marquée `navigation.role = grid` (lignes 60-90). Les erreurs de données lèvent `InvalidOperationException` avec la clé ou l'identifiant de tuile, mais sans nom de carte (lignes 180, 186, 207, 222, 244).
8. **`NavigationAgentComponent` s'enregistre dans `World.CharacterMotion`** : confirmé (lignes 39-49). Défauts : D19, D20, D22.
9. **`GraphSearchAlgorithm`, `AStarSearch`** : lus ; aucun appelant (X3) ; défauts D9, D10.
10. **`Graph<T,TK>`, non lu** : lu ; D7.
11. **`PathManager<T>`, non lu** : lu ; singleton statique par type d'arête, budget en cycles ou en temps ; D6, H3.
12. **Composants exposés** : confirmé, huit types dont `MovingObject` abstrait. Sérialisation : D15.
13. **Outil d'éditeur associé : rien** : confirmé pour un outil dédié (`rg` dans `CasaEngine.Editor` et `CasaEngine.EditorServices` sur les noms du système : aucun résultat). Les sept composants concrets sont pourtant proposés par la liste d'ajout générique (D15).
14. **Démos, samples et tests** : démo `CutsceneNavigateToDemo` confirmée (grille 7 × 3 de cellules de 1, `NavigationLayerMask.Ground`). Tests : six fichiers dans `CasaEngine.Tests/AI/Navigation/` (grille, chercheur, primitives, debug draw, index statique, ponts et pilote), plus `MotionAndSteeringRegistrationTests` et `EntityComponentLifecycleApiTests` dans `CasaEngine.Tests/Application/`. Aucun test d'un comportement de steering réel, du service d'agrégat au-delà du comptage de voisins, ni des graphes et algorithmes de `AI/Graphs`/`AI/Pathfinding` (`rg` sur leurs noms dans `CasaEngine.Tests` : aucun résultat).
15. **« Fonctionnalité partielle : aucun relevé »** : contredit. `SumAlgorithms.WeightedRunningSumWithPrioritization` et `PrioritizedDithering` sont des bouchons, `NavigationNode.IsNeighbour` est neutralisé, les rayons de `MovingObject` atteignent `NotImplementedException`, `NavigationQuery.AgentSettings` n'est pas lu (D22, D25).
16. **Mentions PSX : rien** : confirmé (point 2.1). Provenance nommée : un portage d'une bibliothèque d'IA (commit `5a1c7793c`), pas la PSX.
17. **Usages de frames non cherchés par E4** : cherchés. `_evaluationFrameId` est un compteur d'update qui sert de clé de cache, sans effet sur le calcul. Les avancements par update sont H1, H2, H3.
18. **Doublon candidat Seek runtime / `SteeringsBehaviors/Seek` (et Arrive, Evade, Flee, Interpose, Pursuit, WallAvoidance, Wander)** : confirmé, X1. Le calcul est le même pour Seek, Flee et Pursuit ; Arrive runtime ajoute une tolérance d'arrivée ; WallAvoidance runtime lit des segments indexés au lieu de rayons physiques ; Wander runtime travaille dans le plan X/Y au lieu de trois axes.
19. **Doublon candidat `Steeringbehaviors` / `SteeringBehavior`** : écarté comme doublon. `SteeringBehavior` est la classe de base d'un comportement, `Steeringbehaviors` son agrégateur (registre, activation, somme). Le vrai doublon est `Steeringbehaviors` contre `SteeringAgentComponent` (X1).
20. **Doublon candidat `GridPathfinder2D` / `AStarSearch`, appelants non vérifiés** : confirmé et vérifié, X3. Le premier sert la navigation, le second n'a aucun appelant.
21. **Limites de lecture de la fiche** : levées ; tous les fichiers de `AI/Graphs/`, `AI/Pathfinding/` et les `*SteeringBehaviorRuntime` sont lus ; `SteeringAgentSettings`, `NavigationLayerMask`, `NavigationGrid2D`, `NavigationPath`, `Steeringbehaviors` et `SumAlgorithms` sont lus.
22. **Points de la consigne** : navigation sur grille sans lien avec la physique ni le walk mesh. `NavigationGrid2D` ne lit ni collision ni maillage de marche (`rg "WalkMesh|IPhysicsWorld|Collision"` dans `NavigationGrid2D.cs` et `GridPathfinder2D.cs` : seul `TileCollisionType` sert de valeur par défaut, ligne 189). Le contrôleur qui exécute le chemin applique, lui, ses collisions (S06). Action `NavigateTo` : exige agent, carte, pilote et contrôleur, puis demande le chemin aussitôt (`CutsceneActionCoroutineFactory.cs:1204-1251`) ; D19 s'ajoute à D6 et X4 de `retrodoc-review-cutscenes.md`. Chemins chauds : D11, D12, D13, D14 ; la recherche sur grille alloue par demande (D28) ; aucun LINQ ni lambda capturante dans l'update des agents (les lambdas de `UniformGridSteeringSpatialIndex.cs:51-67, 151, 159` sont `static`, les fonctions locales de `WallAvoidanceSteeringBehaviorRuntime.cs:216-260` ne sont pas converties en délégué) ; le lissage de chemin n'existe que dans l'ancienne pile (D5).

## 5. Rattachements (P21)

- `NavigationEdge` (`AI/Navigation/NavigationEdge.cs`) : ses seuls utilisateurs sont `PathPlanner`, `PathSmoother` et `PathSmoothAlgorithms` (`rg`). Il irait mieux dans `AI/Pathfinding/`.
- `MovingObject` et `AI/Navigation/SteeringsBehaviors/` : ils forment, avec `AI/Graphs/` et `AI/Pathfinding/`, une ancienne pile autonome (`PathPlanner` prend un `MovingObject`). Ils iraient ensemble, séparés du steering runtime.
- `CharacterControllerNavigationDriverComponent` et `CharacterControllerSteeringBridgeComponent` : ce sont des pilotes du contrôleur de personnage, enregistrés et appelés par `CharacterMotionSystem` (S06). Leur place en S25 se tient par leur source de données, mais leurs défauts sont ceux des pilotes de S06 (X5).
- `SteeringPerformanceDiagnostics` : ses métriques « VehicleScript » (lignes 130-135, 600-625) visent un consommateur absent du dépôt.
- `IndexedPriorityQueue` (`CasaEngine/Core/Collections/`) : hors périmètre, utilisé seulement par `AStarSearch` et `DijkstraSearch` en dehors des tests.

## 6. Limites de lecture

- `SteeringPerformanceDiagnostics.cs` : lignes 1-88, 199-309 et 541-666 non lues ligne à ligne, seulement par `rg`. Comme rien n'active le diagnostic (D24), c'est sans effet sur le reste.
- `WidthFirstSearch.cs` : lu par `diff` contre `DepthFirstSearch.cs` et par ses lignes citées.
- `CasaEngine/Core/Collections/IndexedPriorityQueue.cs` et `Geometry3D.Truncate` : non relus (hors périmètre).
- L'inspecteur de l'éditeur n'a pas été lu : que les propriétés des composants de navigation y soient modifiables n'est pas vérifié (D15).
- `CharacterControllerComponent` n'a pas été relu : le sens de l'intention produite par `CharacterControllerSteeringBridgeComponent` dans un monde Y vers le haut n'est pas vérifié (D18).
- L'absence d'appelant repose sur `rg` (tout le dépôt) et, pour quatre symboles, sur CodeGraph ; Serena n'a pas été utilisé. Un appelant par réflexion ou dans un dépôt externe (les métriques « VehicleScript ») n'est pas exclu.
- `MathHelper.WrapAngle` (C1) : fait tiré de l'API publique de MonoGame, non vérifié dans les sources de la version utilisée.
- Aucun build, test, démo ni éditeur lancé, conformément à la consigne.

## 7. Décompte

- Défauts (D) : 29 (9 bloquants, tous latents dans du code sans appelant ; 3 majeurs ; 15 mineurs ; 2 questions)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 3
- Doublons constatés (X) : 6
- Doublons candidats (C) : 4
- Défaut ajouté le 2026-12-23, partie 8 (D30) : 1 (1 question)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.48), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `eddd3b224`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D30 — La grille construite depuis une tile map est toujours à l'origine du monde
- Gravité : question (la grille ne suit pas une carte posée ailleurs qu'en (0, 0, 0) ; que ce soit voulu ne se tranche pas par le code)
- Fichier : `CasaEngine/Framework/AI/Navigation/NavigationGrid2D.cs:76`
- Symbole : `NavigationGrid2D.TryCreateFromTileMap`, `NavigationGrid2D.Origin`
- Preuve : `grid = new NavigationGrid2D(tileMapData.MapSize.Width, tileMapData.MapSize.Height, cellSize);`, constructeur qui pose `Vector3.Zero` (lignes 19-21) ; `public Vector3 Origin { get; }` sans setter (ligne 58) ; `GetWorldPosition` place la ligne y de la carte sur l'axe Z (ligne 132).
- Faits : aucune des deux surcharges ne lit la position de la carte ni ne prend d'origine, et l'origine ne peut pas être changée après coup. Une carte posée ailleurs qu'à l'origine donne des chemins décalés. `cellSize` est libre et n'est pas comparé à la taille des tuiles. Seuls les tests appellent la méthode (`NavigationGrid2DTests.cs:18, 36`).
- Hypothèses : le guide des tile maps parle d'une plage Z des couches dessinées (`docs/engine/tilemaps.md:236`), ce qui suggère des cartes dessinées dans le plan X/Y, alors que la grille est en X/Z. Non vérifié.
