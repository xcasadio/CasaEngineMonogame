# Plan de refactor — Drag & Drop d'assets vers Entity (Architecture extensible) — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/drag-n-drop-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-04.md).

- **Sujet** : remplacer le `if/else` de `GameEditorWorldControl.OnDrop()` par une architecture Strategy / Registry de handlers de drop d'assets, réutilisable par tout contrôle cible.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : aucun.

## Résultat

Les onze tâches sont cochées. Fichiers sous `CasaEngine.EditorUI/DragAndDrop/` : `IAssetDropHandler`, `AssetDropHandlerRegistry` (singleton `Instance`), `AssetDropHelper`, `DragAndDropConfiguration` (`RegisterAllHandlers`), handlers `EntityAssetDropHandler`, `StaticModelAssetDropHandler`, `SpriteAssetDropHandler`, `Animation2dAssetDropHandler`. Chemin toolbox unifié par `IToolboxDropHandler`, `ToolboxDropHandlerRegistry`, `EmptyEntityToolboxHandler`, `PlayerStartToolboxHandler`. `GameEditorWorldControl` délègue au helper, avec feedback `DragOver` (Copy ou None).

## Décisions

- E1 : architecture Strategy / Registry, un handler par type d'asset (sans ADR).
- E2 à E4 : contrat `IAssetDropHandler`, registry singleton `Instance`, `CreateEntity` n'ajoute pas au monde (sans ADR).
- E5 à E7 : quatre handlers d'assets, feedback `DragOver`, `AssetDropHelper` (sans ADR).
- E8, E9 : chemin toolbox unifié, initialisation centralisée par `DragAndDropConfiguration.RegisterAllHandlers()` (sans ADR).
- E10 à E12 : non-objectifs, règle de livraison, ordre d'exécution (conduite de chantier, sans ADR).

## Restes à faire et points ouverts

- Types d'assets non gérés au drop : `.material`, `.model`, `.texture`, `.skeletonAnim`, `.tileMap`, `.screen`.
- Undo/redo du drop : « sera ajouté ensuite » (non-objectif).
- Preview 3D pendant le drag (ghost entity) : non-objectif.
