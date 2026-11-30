# Multi-View Editor — Migration vers une architecture "un runtime, N viewports" — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/multi-view-editor-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-08.md).

- **Sujet** : remplacer les onglets éditeur qui hébergent chacun un `CasaEngineGame` complet par un seul `CasaEngineGame` et N `RenderView`, affichées par des contrôles WPF légers.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : aucun.

## Résultat

PR 1 à 7 faites pour l'essentiel (59 lignes `✅`) : `D3D11Host.UseASingleSharedGraphicsDevice` activé ; `EditorViewContext`, `EditorViewType`, `RenderView.Tag` ; `EngineHost` et `EditorViewDefinition` (`RegisterEditorView`, `UnregisterEditorView`) ; `ViewportControl : D3D11Host, IViewHost` avec `ViewManager.HookViewHost` ; `GizmoComponent`, `GridComponent`, `AxisComponent` par vue (`DrawForView`) ; `WpfKeyboard` et `WpfMouse` acceptant `D3D11Host` ; les cinq onglets migrés vers des `*ViewportControl` et l'ancienne hiérarchie `GameEditor*` supprimée. Les PR 8 à 10 (singletons, performance, tests) ne portent que des lignes `⬜`.

## Décisions

- E1 : un seul `CasaEngineGame`, un seul `GraphicsDevice`, N `RenderView`, onglets WPF légers, données par vue dans `EditorViewContext` : sans ADR (architecture).
- E4 à E9, E11 : périmètre des PR 1 à 7 (appareil partagé et correctif de taille, `EditorViewContext`, `EngineHost`, `ViewportControl`, composants par vue, entrées par vue, migration des onglets) : sans ADR (architecture).
- E12 : `GameSettings`, `AssetCatalog`, `EngineEnvironment.ProjectPath` restent statiques (un seul projet ouvert) : sans ADR (architecture), non fait.
- E2, E3, E10 : règles de conduite (compiler en `Debug` et `DebugEditor`, ordre moteur vers WPF, bridge d'entrées différé à PR 6) : sans ADR (conduite de chantier).

## Restes à faire et points ouverts

51 lignes `⬜` (références du plan) :

- PR 1.1 : test de deux `D3D11Host` partageant le même `GraphicsDevice.Handle` ; PR 1.2 : vérifier tous les `GameEditor` avec un device partagé.
- PR 2.2 (3 lignes, « sera fait en PR 5 ») : `GizmoComponent`, `GridComponent`, `AxisComponent` sans `GameComponent` global, sans `GraphicsDevice.Clear()` ni état global.
- PR 4.2 (3 lignes) : `InputRouter.SetActiveView(viewId)` au survol, `Focusable = true` dans `Initialize()`, refactoring de `WpfKeyboard` et `WpfMouse` (fait ensuite en PR 6.1) ; PR 4.3 : optimisation OnDemand du blit.
- PR 5.4 (2 lignes) : debug view physique par vue (World seulement), via le `RenderFrame`.
- PR 6.1 : `InputRouter.InjectMouseState` et `InjectKeyboardState` ; PR 6.2 : `InputRouter.CaptureInput(viewId)` et focus clavier de la seule vue focusée ; PR 6.3 (3 lignes) : navigation caméra par vue, migration de `GameEditor2d.Update()` et de la navigation 3D.
- PR 8.1 à 8.4 (7 lignes) : pool `RenderTargetPool.Shared` possédé par l'unique jeu avec assertion de double initialisation ; documenter `GameSettings`, `AssetCatalog`, `EngineEnvironment.ProjectPath`.
- PR 9.1 à 9.4 (11 lignes) : `UpdateMode` par vue, visibilité des onglets, partage d'assets, mesures mémoire GPU et framerate.
- PR 10.1 à 10.3 (16 lignes) : tests manuels, tests de régression, tests de stress.
- Critères de fin des PR 8, 9, 10 marqués `✅` avec toutes leurs lignes `⬜` ; `WpfGame` « supprimé ou gardé » sans dire lequel : état non précisé dans le plan.
