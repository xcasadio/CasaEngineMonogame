# ADR-0215: Allocation-free full MGUI desktop frame, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated prepared 2026-10-06, questions settled 2026-11-14, execution and acceptance 2026-11-15)
- **Source**: `docs/tasks/archive/mgui-desktop-frame-nonalloc-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/mgui-desktop-frame-nonalloc-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-06.md`

## Context

The plan covers a full MGUI desktop frame (`MGDesktop.Update` then `MGDesktop.Draw`), at rest and during a slider drag, without allocation, in the MGUI test runtime and on the real CasaEngine renderer. All tasks are done and accepted on 2026-11-15; the summary does not state a merge, while the triage report writes that it was merged on 2026-11-15 into `main` (engine) and `develop` (MGUI), not pushed. Other decisions of the plan are recorded in ADR-0097. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **D3**: (Q2) Window order (b): a stable sort without allocation at each frame, in a reused list; no cache to invalidate. Done by `MGDesktop.FillUpdateOrder` and `FillDrawOrder` (`internal static`, two passes, one list kept per site, a new list in case of re-entrance); equivalent to the old LINQ (`Reverse().OrderByDescending(IsTopmost)` for `Update`, `OrderBy(IsTopmost)` for `Draw`).
- **E5**: T1.2: four `internal virtual` methods of `MGElement.Update` (`BeginUpdateInternal`, `BeginUpdateContentsInternal`, `EndUpdateContentsInternal`, `EndUpdateInternal`), overridden by `MGWindow` and `MGOverlayHost` instead of subscribing to their own events; gamepad loop (`UIFocusNavigationService`) on an array; order of nested windows by `MGDesktop.FillUpdateOrder`; `MGOverlayHost.GetVisualTreeChildren` returns the base list without an inactive overlay.
- **E7**: T1.3, deviation decided in the main session: `Containers/MGContentHost.cs` (base class of the containers, D2) added to the files of T1.3 and T1.4; `MGSingleContentHost` draws `Content` directly when the runtime type does not override `GetChildren`, otherwise the original loop; answer computed once per type (reflection, static cache); code added at the end of the file in `partial` declarations (the `ResolvedPilotWriteSitesTests` test pins line 338); no public or protected member added.
- **E8**: T1.4: `MGMultiContentHost` walks `_Children` by index when the type does not override `GetChildren`. Behavior difference accepted, error case only: a child that adds or removes children of its parent during its own `Draw` no longer raises `InvalidOperationException`; no test written.
- **E9**: T1.5: `MGElement.EndingDrawInternal` (`internal virtual`, before `OnEndingDraw`) overridden by `MGGrid`; `MGGrid` walks the selection only if its mode is not `None`; `MGDockTabGroup`, `MGDockTabItem` and `MGDockDropIndicators` draw their children without an iterator; `MGDockHost` reads Tab first, then Ctrl and Shift only if Tab was just pressed; the private `DrawChild` keeps the text `child?.Draw(DA);` searched by `ControlTemplateInfrastructureTests.cs:184` and `:208`, test not modified.
- **E10**: T2.1: `MGGrid` keeps its dimension arrays (a nested pass takes new ones), stable insertion sort on the same keys, a mask instead of `HasFlag`, `_CellBounds` rebuilt only if a cell changes bounds; `MGElement` keeps up to 8 recent `ClipDefinition` (`ReuseRectangleClipDefinition`). Behavior differences: same dictionary instance in `CellBounds` if the bounds are unchanged; an element retains up to 8 more `ClipDefinition`.
- **E12**: T3.2: engine backend on the model of T3.1 (`CasaDrawTransaction`, `CasaClipManager`: reusable scissor slots, shared resolution for the null clip, three-parameter overload without an array); `CasaStencilClipExecutor.cs` and `CasaMaskClipExecutor.cs` not modified; SHA-256 reference pixels pinned per machine.
- **E20**: Acceptance of 2026-11-15: `MGTextBox` and `MGGridColorPicker` keep their clip name (MGUI `a1b77c9e`).

## Consequences

- Window update and draw order is computed without allocation by `MGDesktop.FillUpdateOrder` and `FillDrawOrder`, with no cache to invalidate.
- The behavior differences stated in E8 and E10 are accepted by the plan (E8 with no test written).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/mgui-desktop-frame-nonalloc-tasks.md`.
