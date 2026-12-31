# ADR-0222: Editor migration to one runtime and N viewports, decisions of the plan (backfill)

- **Status**: Superseded by [ADR-0224](0224-backfill-new-editor.md)
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/multi-view-editor-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/multi-view-editor-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-08.md`

## Context

The plan replaces the editor tabs that each host a complete `CasaEngineGame` with a single `CasaEngineGame` and N `RenderView`, displayed by light WPF controls. PR 1 to 7 are done for the most part; PR 8 to 10 (singletons, performance, tests) only carry unchecked lines. The summary states no period, branch or merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: Target direction: a single `CasaEngineGame` with a single `GraphicsDevice`, a single set of renderers and a single `AssetContentManager`; N `RenderView` in the `ViewManager`, each with its `RenderTargetSurface`, its `Camera` and its `World`; each WPF tab is a light control that displays the `RenderTarget2D` texture of its view and sends its inputs to the `InputRouter`; per-view data (camera, gizmo, grid, tools) is carried by an `EditorViewContext` attached to each `RenderView`.
- **E4**: PR 1: enable `D3D11Host.UseASingleSharedGraphicsDevice` in the editor; `_staticGraphicsDevice` created once, released by the last `D3D11Host` (`_referenceCount` counting); back-buffer size fix: `OnRenderSizeChanged` no longer modifies the shared `PresentationParameters`, `CasaEngineGame.ScreenSizeWidth` and `ScreenSizeHeight` store their own size (`_screenSizeWidth` and `_screenSizeHeight`, updated by `OnScreenResized`).
- **E5**: PR 2: `EditorViewContext` owns and manages the lifecycle of its `RenderTargetSurface` (disposed in `Dispose()`); `EditorViewType`; `RenderView.Tag` (`object?`) carries the context and the constructor of `EditorViewContext` places the instance there; gizmo, grid and axis extracted in PR 5.
- **E6**: PR 3: `EngineHost` (inherits from `WpfGame`, static `Instance` property, owns the single `CasaEngineGame`, input and physics in editor mode); `EditorViewDefinition`; `RegisterEditorView` creates the world (empty if null), the camera entity (3D ArcBall or `Camera3dIn2dAxis` in 2D), `RenderTargetSurface`, `ViewDefinition`, `EditorViewContext` (Gizmo, Grid, Axis optional) and returns the `ViewId`; the single game loop is `WpfGame.Render()` -> `Update()` + `Draw()` -> `FrameReady` event; `CanRender` blocks rendering until initialized.
- **E7**: PR 4: `ViewportControl` inherits from `D3D11Host` (not `Image`, because `D3D11Image` is `internal`) and implements `IViewHost`; `Render(GameTime)` blits `RenderTargetSurface.Texture` through `SpriteBatch` into the back-buffer of `D3D11Host`; `ViewManager.HookViewHost` and `UnhookViewHost` added for a deferred wiring of the host; resize: `NotifyResized()` -> `Resized`, `RequestResize` (debounce), `Camera.OnScreenResized`, `Invalidate`.
- **E8**: PR 5: `GizmoComponent`, `GridComponent`, `AxisComponent` become per view (`ActiveCamera`, `DrawForView`, `Visible = false` to inhibit global rendering, `EditorViewPipeline` actions wired in `EngineHost.RegisterEditorView`); fix of the `Dispose()` of `GridComponent` (`Game.RemoveGameComponent<GridComponent>()` removed all instances, replaced by `base.Dispose(disposing)`).
- **E9**: PR 6: `WpfKeyboard` and `WpfMouse` accept `D3D11Host` instead of `WpfGame`; `FocusOnMouseOver` moved from `WpfGame` to `D3D11Host`; each `ViewportControl` creates its own `WpfKeyboard` and `WpfMouse`; `MouseEnter` calls `ViewManager.SetActive(view)`.
- **E11**: PR 7: the five tabs (`World`, `Entity`, `Sprite`, `Animation2d`, `TileMap`) migrate to `*ViewportControl` + `EngineHost`; the existing ViewModels (`WorldEditorViewModel`) stay on the WPF side and communicate with the engine through the `EditorViewContext`; `Sprite` view without gizmo or grid, 2D camera (`Camera3dIn2dAxisComponent`); the old `GameEditor*` hierarchy is removed.
- **E12**: PR 8 (planned, not done): `GameSettings` (`static class`), `AssetCatalog` and `EngineEnvironment.ProjectPath` stay static, acceptable with a single open project; to be documented; `GameSettings` meant to become a `ProjectContext` if multi-project is ever supported; `RenderTargetPool.Shared` owned by the single `CasaEngineGame`, with an assertion on double initialization.

## Consequences

- The editor runs one `CasaEngineGame` and one `GraphicsDevice`, with per-view data in `EditorViewContext` (E1).
- `GameSettings`, `AssetCatalog` and `EngineEnvironment.ProjectPath` stay static with a single open project; this decision of PR 8 was planned and not done (E12).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/multi-view-editor-tasks.md`.
