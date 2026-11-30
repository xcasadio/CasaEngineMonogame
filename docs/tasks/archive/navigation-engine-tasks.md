# Plan agent IA - Navigation Engine V1 — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/navigation-engine-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-08.md).

- **Sujet** : noyau de navigation V1 sur grilles de tilemap : primitives, grille, pathfinder A*, intégration au driver du character controller, debug draw.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune produite par le plan ; l'[ADR-0023](../../decisions/0023-navigation-v1-on-tilemap-grids.md) (écrite après coup à partir de `docs/engine/navigation-engine-features.md`) porte les mêmes choix.
- **Documents** : [navigation-engine-features.md](../../engine/navigation-engine-features.md) (source du plan).

## Résultat

T0 à T6 ✅ : `NavigationLayerMask`, `NavigationAgentSettings`, `NavigationQuery`, `NavigationPath`, `NavigationGrid2D` construit depuis `TileMapData` et une couche `navigation.role=grid`, `GridPathfinder2D` (A*, 4 ou 8 directions, sans corner cutting diagonal, coûts de cellule), intégration par `CharacterControllerNavigationDriverComponent.SetPath(...)`, aides de debug draw (`Renderer2DComponent`, `Line3dRendererComponent`). Validation finale : 95 tests ciblés sans échec, build de `CasaEngine.MonoGame.sln` réussi (warnings existants hors navigation).

## Décisions

- E1, E9 : règles d'exécution et validation finale : sans ADR (conduite de chantier).
- E2, E3, E4, E7 : pas de `PathPlanner<T>` en V1, pas de `Move(...)` direct, propriétés `navigation.*` des couches et tuiles, debug draw léger sur les renderers existants : ADR-0023.
- E5, E6, E8 : règles du pathfinder (4/8 directions, corner cutting, coûts), pas de `MoveTo` ni de `CharacterControlMode.Navigation`, correction du clamp de `Line3dRendererComponent` : sans ADR (architecture/format/API/backend).

## Restes à faire et points ouverts

- Aucune tâche non ✅ ; aucun point ouvert.
- `PathPlanner<T>` reste legacy, à réparer séparément.
- État de la validation graphique du debug draw (T5) non détaillé dans le plan.
