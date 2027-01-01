# ADR-0244: ViewManager v2 multi-view evolution, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/viewmanager-v2-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/viewmanager-v2-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan evolved the multi-view `ViewManager` (PR 7 to PR 14) for the editor and split screen: View/Host/Presenter, RT pooling, GPU state isolation, per-view pipeline, picking, UpdateMode, events and input API. All the boxes of PR 7 to 14 and of the acceptance checklist are ticked (including `ViewId`, `ViewDefinition`, `IViewHost`, `IViewPresenter`, `RenderTargetPool`, `GraphicsStateGuard`, `IViewRenderPipeline`, `PickingBuffer`, `DebugOverlay`, `ViewUpdateMode` and the demo `ViewManagerSandbox`). The summary does not state a period or a merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E2**: PR 7.1: type `ViewId` (struct `IEquatable<ViewId>` around an `int` or `Guid`), a unique `ViewId` per `RenderView`, `TryGetView`, `CreateView(ViewDefinition)` (`World`, `CameraComponent`, `IRenderSurface`, `ClearColor`, `Name`), `Add`/`Remove` kept.
- **E3**: PR 7.2: `IViewHost` in `CasaEngine/Framework/Rendering/`, with `BackBufferHost` and `RenderTargetHost`; the Host is responsible for the resize of the `IRenderSurface`; contract: the Host owns the surface, the `ViewManager` owns the View.
- **E4**: PR 7.3: `IViewPresenter`, `BackBufferPresenter` (backbuffer rectangle, `PresentMode`), `TexturePresenter` (exposes the `Texture2D` for MGUI/WPF); letterboxing in `BackBufferPresenter` and not in the camera.
- **E5**: PR 7.4: `ViewManager` maintains a dictionary `ViewId` to `RenderView`; optional link `RenderView.Host` and `RenderView.Presenter`; `RenderPipeline` uses the Presenter for the final display if present.
- **E6**: PR 8.1: `RenderTargetPool` (`Acquire`, `Release` without dispose, `Trim` of the RT unused for more than N seconds, `DisposeAll`), strategy by bucket `(width, height, format)` or "closest fit"; `RenderTargetSurface.EnsureSize()` acquires from the pool and gives the old RT back to the pool; pool owned by the `GameManager` or the `RenderPipeline` (`RenderTargetPool.Shared` in the checklist).
- **E7**: PR 8.2: debounced resize by `RequestResize(w, h)` (pending dimensions and date, effective resize in `EnsureSize()` after N ms, for example 100 to 200 ms, or in a `Draw()`), rendering in the old RT meanwhile; simple and sufficient alternative: a `_resizeDirty` flag consumed at the next `Draw()`.
- **E8**: PR 8.3: `ViewManager.Remove(view)` and `Clear()` do not dispose the surfaces; `IViewHost.Dispose()` disposes its surface and gives the RT back to the pool; `RenderTargetPool.DisposeAll()` called in `Game.UnloadContent()` or `Dispose()`; `Debug.Assert`/logs if an RT is collected without returning to the pool; counter of active RT accessible.
- **E9**: PR 9.1: `GraphicsStateSnapshot` (struct: `RenderTargetBinding[]`, `Viewport`, `ScissorRectangle`, `BlendState`, `DepthStencilState`, `RasterizerState`, `SamplerState[0..3]`) and `GraphicsStateGuard` (struct `IDisposable`, `using` pattern), static alternative `Capture(gd)`/`Restore(gd, snapshot)`.
- **E10**: PR 9.2: `RenderPipeline.Render()` wraps each view in a `GraphicsStateGuard`; dirty state check after each Flush in Debug only; option `RenderPipeline.ValidateStatePerView` that logs the differences.
- **E11**: PR 9.3: cleanliness convention (each `IViewFlushableRenderer.Flush()` leaves the device clean, or the guard takes care of it) and assertions in Debug if a renderer leaves a bound RT or a non-default `BlendState`.
- **E12**: PR 10: `IViewRenderPipeline` and nullable `RenderView.Pipeline` (the default is used if null); `DefaultViewPipeline` extracted from `RenderPipeline.Render()` (Clear, `World.Draw`, Flush of the renderers); `EditorViewPipeline` (Clear, World.Draw, Flush, RenderGrid, RenderGizmos, RenderSelectionOutline, RenderUIOverlay, with the existing components `GizmoComponent`, `GridComponent`, `AxisComponent`, extensible slots `RenderOpaque`/`RenderTransparent`/`RenderOverlays`/`PostProcess`, in `CasaEngine.EditorUI` or `CasaEngine` under `#if EDITOR`); `PreviewPipeline` stub for the inspector mesh/material preview.
- **E13**: PR 11.1: `PickingBuffer` (auxiliary RT of the view size, format `Color`, `Render` with an "ID" shader by unique color derived from the entity ID, `Pick(screenX, screenY)`, `EnsureSize` through the pool) and "EntityId" effect (vertex MVP, pixel `float4(r, g, b, 1)`), integrated into `EditorViewPipeline`.
- **E14**: PR 11.2: depth buffer access strategy: option B preferred (rendering the depth into a separate RT by a depth-only pass) against option A (`PreserveContents` and GPU to CPU read, slow); `DepthPass` stub in the editor pipeline, for the selection outline and the occlusion of gizmos.
- **E15**: PR 11.3: `DebugOverlay.Draw(SpriteBatch, RenderView, Rectangle)` (FPS, draw calls if accessible, number of active RT, view resolution), enabled per view by `RenderView.ShowDebugOverlay`, integrated after the rendering of each view.
- **E16**: PR 12.1: `ViewUpdateMode { RealTime, OnDemand, Throttled }`, `RenderView.UpdateMode` (default `RealTime`), `TargetFrameRate`, `Invalidate()`; `OnDemand` renders if the `_isDirty` flag is set, `Throttled` renders if `elapsed >= 1/TargetFrameRate`; a view that is not rendered keeps its last RT (no clear).
- **E17**: PR 12.2: `RenderView.ResolutionScale` (float, default 1.0, bounded 0.25 to 2.0), internal RT at `(Width × Scale, Height × Scale)`, the Presenter scales.
- **E18**: PR 12.3: semantics `Enabled = false` (the view does not logically exist), `IsVisible = false` (exists but hidden, state kept, no rendering), `IsActive` (receives the inputs, only one at a time); `RenderPipeline` skips the `!Enabled` and `!IsVisible` views.
- **E19**: PR 13.1: events `ViewAdded`, `ViewRemoved`, `ViewResized` (width, height), `ViewInvalidated` on `ViewManager`, raised by `Add()`, `Remove()` and by the Host resize.
- **E20**: PR 13.2: `ScreenToView(Point)` (views tested in reverse order, the last one is on top), `ViewToWorldRay(view, localPoint)` through `RayHelper.CalculateRayFromScreenCoordinate()`, input capture `CaptureInput(view)`/`ReleaseInput()` for the gizmo drag.
- **E21**: PR 13.3: `GameEditorWorld.cs` uses `ScreenToView` and `ViewToWorldRay` instead of `ActiveView.Camera`; `GizmoComponent` uses the input capture.

## Consequences

- Ownership is fixed: the Host owns the surface and the `ViewManager` owns the View; `ViewManager.Remove(view)` and `Clear()` do not dispose the surfaces.
- Several choices are given with alternatives (RT pool strategy by bucket or "closest fit", debounced resize or `_resizeDirty` flag, depth option B preferred over A); the plan states them as such.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/viewmanager-v2-tasks.md`.

## Amendment (2027-01-01): what was applied, renamed or abandoned

- **E8, applied.** `CasaEngineGame.Dispose(bool)` calls `RenderTargetPool.DisposeAll()` after the render pipeline is disposed; `GameEditor.Dispose(bool)` does the same for the hosted runtime, which is never disposed. Targets still acquired are left to their owners: in the editor, the world view and the thumbnail renderers are not disposed by `GameEditor.Dispose`, so their targets are not released by this call; the graphics device frees them at close. Test: `CasaEngine.Tests/Application/GameCloseReleasesRenderTargetPoolGpuTests.cs` (the game's path; the editor's call is not tested).
- **E9.** `GraphicsStateSnapshot` captures the samplers 0 to 2.
- **E10, applied.** `RenderPipeline.ValidateStatePerView` exists in Debug builds only; nothing in the repository sets it.
- **E12.** The editor pipeline is `OverlayViewPipeline` (`CasaEngine.Editor/Runtime/Rendering/`), formerly `EditorViewPipeline`. `PreviewPipeline` is abandoned (removed by commit `9d73f9460`).
- **E13, E14, abandoned.** No `PickingBuffer`, no "EntityId" effect and no `DepthPass` in the editor pipeline (`PickingBuffer` removed by commit `9d73f9460`).
- **E4.** `BackBufferPresenter` and `PresentMode` are removed by [ADR-0502](0502-the-unused-back-buffer-presenter-is-removed.md).
