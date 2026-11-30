# Plan agent IA - Visualisateur Sprite et thumbnails Sprite — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/sprite-viewer-and-thumbnails-plan.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : visualisateur de sprite ouvert au double-clic sur un `.sprite`, avec inspector éditable de tout `SpriteData` et thumbnails Sprite rendus par le moteur.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : aucun.

## Résultat

Toutes les tâches SPRITE-* (ANALYSE-000, SCOPE-001 à 004, ARCH-OBS-001, ARCH-001, DOC-002, CB-003, VIEW-004, INSPECT-005, CONTEXT-006, SAVE-007, THUMB-008, THUMB-009, AUTO-010, TEST-011) sont ✅. Le routage d'ouverture des documents d'asset de `GameEditor` est centralisé ; `EditorDocumentKind.Sprite`, `EditorHistoryContextKind.Sprite`, `EditorPanelIds.SpriteAssetDocumentPrefix` et `ContentItemType.Sprite` sont ajoutés ; `ThumbnailCache` supporte `Sprite` avec un renderer dédié dans `ContentBrowser/Services/` ; diagnostics d'automation `AppendSpriteDiagnostics(...)`. Validation : build de `CasaEngine.Editor`, `dotnet test ... --filter ContentBrowser`, smokes `--open-asset Spritesheets/ryu_0_0.sprite` et `--activate-panel contentbrowser --content-folder Spritesheets` (diagnostics sous `artifacts/validation/`).

## Décisions

- E1 : l'inspector édite tout `SpriteData`, sans ADR.
- E2, E3 : vrai thumbnail rendu par le moteur, recadré au plus près, jamais par crop bitmap, sans stockage disque, sans ADR.
- E4 : la sauvegarde d'un `.sprite` rafraîchit les worlds ouverts, sans ADR.
- E5, E6 : routage d'ouverture centralisé par une description déclarative de document avant l'ajout de `Sprite`, sans ADR.
- E7 à E10, E12 : type de document `Sprite`, classification dédiée dans le Content Browser, viewer par le rendu 2D moteur, édition en mémoire et sauvegarde, rechargement ciblé, sans ADR.
- E11 : `Hierarchy` et `Toolbox` volontairement vides, sans ADR.
- E13, E14 : renderer de thumbnail dédié, GPU sur le thread principal, invalidation sur `AssetSaved` et génération lazy, sans ADR.
- E15 : snapshot d'automation et diagnostics du viewer, sans ADR.
- E16, E17 : règles d'exécution et ordre recommandé, sans ADR.

## Restes à faire et points ouverts

- SPRITE-SCOPE-004 (hot-reload des worlds ouverts) : décision validée, mais aucune tâche ne la livre explicitement et la validation réalisée n'en parle pas ; état non précisé dans le plan.
- Règle de cadrage serré des thumbnails : à définir par SPRITE-THUMB-008, non écrite dans le plan.
- SPRITE-INSPECT-005 : édition pilotée par automation « si un hook est ajouté », non précisé dans le plan.
