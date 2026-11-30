# Plan d'implémentation — Layouts par mode d'édition pour CasaEngine.Editor — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/editor-workspace-layout-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-04.md).

- **Sujet** : workspaces d'édition (World, UIScreen) avec un layout par défaut et une persistance de layout par mode dans le shell de `CasaEngine.Editor`.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : [editor-workspace-layouts.md](../../editor/editor-workspace-layouts.md) (documentation développeur ajoutée par la tâche 5.3).

## Résultat

Toutes les tâches 1.1 à 5.3 sont ✅, commits `5e45a4b2` à `874760f0` notés sous les tâches. Types `EditorWorkspaceId`, `EditorPanelScope`, `EditorPanelDescriptor`, `IEditorWorkspace`, registre de panneaux, `WorldEditorWorkspace`, `EditorWorkspaceManager`, `UIScreenWorkspaceContext`, `WorldWorkspaceContext` ; layouts par défaut World et UIScreen, un fichier de layout par workspace avec repli sur l'ancien layout global, bascule selon le document actif, panneaux incompatibles retirés au chargement. Validation par `dotnet build` ciblé de `CasaEngine.Editor.csproj`.

## Décisions

- E1 à E6 : shell unique et workspaces, types et registre, layouts par défaut, persistance par workspace, document actif pilote le mode, robustesse de la restauration (sans ADR).
- E7, E8 : méthode (commit atomique, extraction incrémentale, ids stables) et validation par build ciblé (conduite de chantier, sans ADR).

## Restes à faire et points ouverts

- Tâches 1.2 et 5.3 : `Commit : PENDING`, hash non noté dans le plan.
- Tâche 5.3 : scénarios de démarrage, ouverture d'un UIScreen, aller-retour World et UIScreen et persistance distincte non exécutés (build ciblé seulement) ; critères d'acceptation sans vérification manuelle notée.
- Suite (source : `editor-contextual-panels-tasks.md`) : `EditorWorkspaceManager` et les layouts par workspace sont ensuite supprimés au profit d'un shell unique.
