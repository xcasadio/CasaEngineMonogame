# Architecture Editor Refacto Tasks — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/architecture-editor-refacto-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-01.md).

- **Sujet** : séparer le runtime `CasaEngine` de l'authoring éditeur (`CasaEngine.EditorServices`, `CasaEngine.Editor`), sans réécriture horizontale.
- **Période** : état observé le 2026-03-20 (seule date écrite dans le plan)
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune
- **Documents** : aucun

## Résultat

ARCH-EDIT-002 à 012 sont ✅ ; ARCH-EDIT-001 reste ⬜. `CasaEngine.csproj` ne référence plus `GizmoTools`, `AssetCatalog` est un registre runtime en lecture avec `EditorAssetCatalogService` pour les mutations, `AssetContentManager` et `ProjectSettingsHelper` sont runtime seuls, la sauvegarde authoring de `World`, `Entity`, assets et materials passe par `EditorWorldWriter`, `EditorEntityWriter`, `EditorEntityJsonSerializer`, `EditorAssetJsonSerializer`, `EditorJsonSaveHelper`, `IGameplayProxy.Save` est retiré et `rg "#if EDITOR" CasaEngine` ne retourne plus de branche active.

## Décisions

- E1 : périmètre sans `CasaEngine.EditorUI` ni grand rewrite ; sans ADR.
- E2 à E4 : `CasaEngine` runtime seul, `EditorServices` couche authoring, `Editor` composition root ; sans ADR.
- E5 : destination par défaut `EditorServices`, nouveau projet seulement si nécessaire ; sans ADR.
- E6 à E10 : retrait de `GizmoTools`, sélection hors de `World`, split `AssetCatalog`, `ProjectSettings` runtime, persistance authoring vers des serializers éditeur ; sans ADR.
- E11 et E12 : formats `.world`, `.entity`, `AssetInfos.json` conservés ; `Save` de persistance runtime légitime conservé ; sans ADR.
- E13 : `#if EDITOR` remplacés par `GameplayExecutionPolicy` et services ; sans ADR.
- E14 : conduite (une tâche, un commit, statut ⛔ si bloqué) ; sans ADR.

## Restes à faire et points ouverts

- ARCH-EDIT-001 (⬜) : sortir `GizmoComponent`, `AxisComponent`, `GridComponent` hors de `CasaEngine` (`CasaEngine/Framework/Game/Components/Editor/`).
