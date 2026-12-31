# ADR-0217: Continuing allocation-free MGUI drawing, controls and text, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-15 (request, decisions D1 to D12) to 2026-11-17 (closing); phase 5 decided on 2026-11-16)
- **Source**: `docs/tasks/archive/mgui-nonalloc-suite-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/mgui-nonalloc-suite-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-07.md`

## Context

The plan covers removing the per-frame allocations that remain in an MGUI interface drawn by the engine: the drawing API, the controls (grid, dock, lists, tree, tabs, menus, text input, mouse and keyboard input) and the text. All tasks are done; phases 0 to 4 and T5.1 to T5.3 were fast-forward merged on 2026-11-16 and T5.4 to T5.10 on 2026-11-17, into `develop` (MGUI) and `main` (engine), not pushed. The plan produced no ADR in `docs/decisions`. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **D10**: The historical text code (`FTTokenizer`, `FTParser`, `MGTextRun.ParseRuns`, `ForceLegacyTextPath`) stays: public API and reference of the differential tests; its known costs are not fixed, D9 taking it out of the block's execution path.
- **D17**: (O9) The `FillPolygon` of both backends no longer copies its vertices when the caller passes an array or an indexable list; if `PrimitiveDrawing.DrawSolidPolygon` itself allocates, the fact is measured and written and the task stops there: no replacement of MonoGame.Extended in this phase.
- **E14**: T2.1 `MGGrid`: internal `struct` enumerator `GridSelection.Cells` (public enumeration unchanged); the search for the automatic focus target (`UIFocusNavigationService.GetFirstAutoFocusCandidate`) replaced by a single walk that keeps the first candidate in the same order (tab index, top, left, first encountered); `GetFocusableElements` unchanged.
- **E15**: T2.2 `MGDockHost`: `MGDockSplitterBar.SyncVisualParts` keeps its brush with its color (intended effect: the accent part no longer notifies a background change at each frame); children drawn directly in `MGDockSplitContainer`, `MGDockAutoHideStrip`, `MGDockAutoHideDrawer` and `MGDockPreviewOverlay`; tree walk by kept lists (`CollectVisibleTabGroups`, `CollectSplitContainers`, internal `MGElement.AddChildrenTo`), set of forbidden zones kept, `GetDocumentArea` through `DockLayoutModel.FindVisibleDocumentArea`; the test double `GraphTestTextEngine` keeps its `ResolvedFont` per specification.
- **E16**: T2.4 `MGScrollViewer`: subscription to `OnBeginUpdateContents` replaced by the `BeginUpdateContentsInternal` hook that `MGWindow` already uses; name and `ClipDefinition` of the viewport kept as long as the bounds are the same; ring of recent clips of an element raised from 8 to 16 (`MGElement.cs`).
- **E17**: T2.5 lists: subscription to `OnBeginUpdate` of `MGListBox` replaced by the `BeginUpdateInternal` hook; `Enum.HasFlag` on `GridLinesVisibility` replaced by the file's bit test (`MGGrid.cs`); `MGListView.cs` unchanged.
- **E18**: T2.6 `MGTreeView`: `UISymbolDrawing.DrawFilledTriangleArrow` writes its three vertices into a per-thread kept buffer, read by the draw context during the call (checked in both backends and the doubles); `GetTriangleArrowVertices` keeps its signature; `MGTreeView.cs` and `MGTreeViewItem.cs` unchanged.
- **E19**: T2.7 `MGTabControl`: the list of `GetVisualTreeChildren` is kept per argument combination and rechecked at each call against the tabs and the selection; a returned list is never modified, a new one replaces it when the content changes.
- **E20**: T2.8 menus: `EndDrawInternal` hook added to `MGElement` (twin of `EndingDrawInternal`, called before `OnEndDraw`) and `MGWindow.AddEndDrawSubmenuHost` in place of the `OnEndDraw` subscriptions; `BeginUpdateContentsInternal` for the menu; `MGSingleContentHost` keeps a one-element list; `EventArgs<VisualState>` shared per pair of states (144); `EventArgs<Rectangle>` of `OnLayoutBoundsChanged` reused when the rectangles are the same. Contracts changed, with no effect found in the two repositories: the arguments of `VisualStateChanged` and `OnLayoutBoundsChanged` may be the same instance from one raise to the next; the submenu of a menu hosted by another window is drawn by the hook, before any subscriber of that window's `OnEndDraw`. `MGMenuBar.cs` unchanged.
- **E21**: T2.9 `MGTextBox`: removal of about 580 bytes per key (reads of `IsControlDown` by `IsAnyPressed(params Keys[])`, insertion and deletion `StringBuilder` replaced by `string.Concat` of `Span`, LINQ and boxed enumerators of `TextRenderInfo` replaced by indexed loops with a kept advance buffer); typing keeps a measured remainder (3296 bytes) asserted exactly by the test.
- **E22**: T3.1: `DrawPlainLines` draws the underline itself through `DrawUnderline`, at the same rectangle as the historical loop; a text background would always go to the historical loop; `PlainTextLayout.cs` unchanged; same draw calls as `ForceLegacyTextPath` on 12 672 cases.
- **E23**: T3.2: the block keeps a `TextRevealRun`, cancels it, reconfigures it and restarts it (O5: the animation engine restarts an instance); a new instance is still created in three cases (first time, during the animation engine's tick, instance still active in another desktop's engine); internal addition `UIAnimationManager.IsTicking`; difference to know: a restart raises `Cancelled` then `Started` on the same instance.
- **E35**: T5.6: `PrimitiveDrawing.DrawSolidPolygon` (MonoGame.Extended 6.1.1) itself allocates, zero is not reached, only the copy around it is removed (D17); an array is passed as is, an `IReadOnlyList<Vector2>` is copied into a buffer kept per length (up to 256 vertices, new array beyond), `Any()` and `ToArray()` only for another enumeration; `DrawSolidPolygon` neither modifies nor keeps the received array (GPU test in both repositories); callers rewritten without LINQ with per-thread kept buffers (`MGRatingControl` star and diamond, `MGHighlightBorderBrush` progress polygon, `MGDockedBorderBrush` eight corner triangles); `IShapeRenderer2D.cs` and `CasaAposShapeRenderer2D.cs` not touched; no ADR (no API or behavior changes); test `FillPolygonCallerJournalTests`.

## Consequences

- MonoGame.Extended `PrimitiveDrawing.DrawSolidPolygon` is not replaced in this plan; the plan states that zero allocation is not reached for it (D17, E35).
- Several contracts change as stated in E20, with no effect found in the two repositories (arguments of `VisualStateChanged` and `OnLayoutBoundsChanged` possibly the same instance from one raise to the next).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/mgui-nonalloc-suite-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E17 covers the drawing and the measure, not every call.** `MGGrid.CheckIfOuterPaddingChanged` still calls `Enum.HasFlag` four times; it runs when a property of the grid lines changes (MGUI commit `04ab87fa`).
