# ViewManager v2 — Tâches d'évolution (éditeur + split screen) — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/viewmanager-v2-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : faire évoluer le `ViewManager` multi-view (PR 7 à PR 14) pour l'éditeur et le split screen : View/Host/Presenter, pooling de RT, isolation d'état GPU, pipeline par vue, picking, UpdateMode, API d'événements et d'input.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : aucun.

## Résultat

Toutes les cases des PR 7 à 14 et de la checklist d'acceptation sont cochées. `ViewId`, `ViewDefinition`, `IViewHost` (`BackBufferHost`, `RenderTargetHost`), `IViewPresenter` (`BackBufferPresenter`, `TexturePresenter`, `PresentMode`), `RenderTargetPool` et resize debounced (`RequestResize`), `GraphicsStateGuard`, `IViewRenderPipeline` (`DefaultViewPipeline`, `EditorViewPipeline`, `PreviewPipeline`), `PickingBuffer`, `DebugOverlay`, `ViewUpdateMode` et `ResolutionScale`, événements du `ViewManager`, `ScreenToView`, `ViewToWorldRay`, `CaptureInput`/`ReleaseInput`, et la demo `ViewManagerSandbox`. Builds Debug et Editor Debug OK d'après la checklist.

## Décisions

- E1, E22, E23 : exigence de compilation par PR et ordre des priorités, demo sandbox, critères par PR, sans ADR.
- E2 à E5 : `ViewId`, `IViewHost`, `IViewPresenter` et letterboxing dans le presenter, dictionnaire du `ViewManager`, sans ADR.
- E6 à E8 : pool de RT, debounce du resize, formalisation de la propriété et du dispose, sans ADR.
- E9 à E11 : snapshot et guard d'état GPU, intégration dans `RenderPipeline`, convention de propreté, sans ADR.
- E12 à E15 : pipeline par vue, picking buffer, stratégie du depth buffer (depth-only pass préféré), overlay de debug, sans ADR.
- E16 à E18 : `UpdateMode`, `ResolutionScale`, sémantique `Enabled`/`IsVisible`/`IsActive`, sans ADR.
- E19 à E21 : événements, `ScreenToView`/`ViewToWorldRay`/capture d'input, refactor de `GameEditorWorld.cs` et `GizmoComponent`, sans ADR.

## Restes à faire et points ouverts

- `EditorViewPipeline` placeholder, `PreviewPipeline` et `DepthPass` en stub, sans implémentation complète.
- Aucun point ouvert nommé.
