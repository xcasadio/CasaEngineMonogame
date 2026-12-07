# Editor — Contextual Tool Panels per Asset Type — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/editor-contextual-tool-panels-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-04.md).

- **Sujet** : n'afficher le panneau « Animation2D Timeline » dans le dock que lorsque l'asset ouvert est une animation 2D, par un registre générique de panneaux par type de document.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : aucun.

## Résultat

Tâches T1 à T6 ✅. `ContextualToolPanelRegistry` (type de document vers ids de panneaux), `SyncContextualToolPanels()` et `EnsureContextualToolPanelPresent/Absent(panelId)` dans `GameEditor`, abonnement à `EditorContextService.ActiveDocumentChanged`, ajout sans voler le focus, suppression par `DockOperation.RemovePanel` puis `RebuildVisualTree()`, vue spécialisée détachée au retrait et garde de ré-entrance.

## Décisions

- E1 à E3 : panneau non pertinent retiré du dock, registre générique, apparition sans voler le focus (sans ADR).
- E4 : seul « Animation2D Timeline » concerné aujourd'hui (conduite de chantier, sans ADR).
- E5 à E7 : synchro générique, câblage et suppression, données obsolètes et ré-entrance (sans ADR).
- E8 : pas de changement d'API publique ni de format de sérialisation (sans ADR).

## Restes à faire et points ouverts

- Aucun.
