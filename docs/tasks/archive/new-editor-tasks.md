# Plan d'implémentation — Nouvel éditeur CasaEngine.Editor (MGUI) — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/new-editor-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-08.md).

- **Sujet** : remplacer l'éditeur WPF (`CasaEngine.EditorUI`) par un éditeur MonoGame pur utilisant MGUI, projet `CasaEngine.Editor` : projet, Content Browser, logs, viewport du monde, entités, détails.
- **Période** : seul le correctif de régression de T2.5 est daté (2026-03-13) ; le reste n'est pas précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : aucun.

## Résultat

Les 23 tâches (1.1 à 4.5) sont ✅. Contrôles `NumericField`, `Vector3Editor`, `AssetSelector`, `ColorEditor` ; `Game1` avec `MGDesktop`, `MGDockHost` et `MGMenuBar` ; `ProjectLauncherPanel`, `ContentBrowserPanel`, `LogsPanel` (avec `LoggerEditor`), `WorldViewportPanel` (vraie `RenderView` sur `RenderTargetSurface`), `EntitiesPanel`, `EntityDetailsPanel`, `ComponentEditors/` (`ComponentEditorRegistry`) ; événements du moteur sur `World`, `Entity`, `AssetCatalog` ; layout principal, `EditorSelection`, démarrage par le launcher, barre de statut, layout persisté dans `.casaeditor/layout.json`.

## Décisions

- E1, E3 à E19 : remplacement de l'éditeur WPF, quatre contrôles custom, structure de `Game1`, launcher, panneaux, rendu du viewport par le pipeline du moteur, événements et données du moteur, layout, sélection centralisée, barre de statut, persistance du layout : sans ADR (architecture/format/API).
- E2 : conventions (code en anglais, un commit atomique par tâche, livrable Résumé, Attendu, À tester) : sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- Aucune tâche non ✅ ; aucun point ouvert ni hors périmètre dans le plan.
- Les rubriques « À tester » (vérifications manuelles) n'ont pas de statut noté dans le plan.
- `.casaeditor/layout.json` (T4.5) : `docs/editor/editor-workspace-layouts.md` cite `.casaeditor/layout.editor.json` (source : ce document).
