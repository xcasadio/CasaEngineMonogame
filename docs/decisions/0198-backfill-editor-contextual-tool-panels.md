# ADR-0198: Contextual tool panels per asset type, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/editor-contextual-tool-panels-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/editor-contextual-tool-panels-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-04.md`

## Context

The plan shows the "Animation2D Timeline" panel in the dock only when the opened asset is a 2D animation, through a generic registry of panels per document type. Tasks T1 to T6 are done; the merge is not stated. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: (Validated decision 1) A specialised panel that is not relevant is removed from the dock and added back when it becomes relevant again.
- **E2**: (Validated decision 2) Generic reusable mechanism: registry `EditorDocumentKind` to panels, `ContextualToolPanelRegistry` (mapping to panel ids, reusable data and policy, without UI dependency).
- **E3**: (Validated decision 3) On opening, the panel appears without stealing focus: capture `group.ActivePanelId`, `AddPanel(node, -1)`, restore the active tab, then `RebuildVisualTree()`.
- **E5**: Integration in `GameEditor`: `SyncContextualToolPanels()` and helpers `EnsureContextualToolPanelPresent/Absent(panelId)` generalise `EnsureAnimation2dTimelineDockPanel()`; for each managed panel, present if relevant for `ActiveDocument.Kind`, otherwise absent.
- **E6**: Wiring: `SyncContextualToolPanels()` replaces the load and reset calls; subscription to `EditorContextService.ActiveDocumentChanged` to resynchronise at each asset change. Removal: `LayoutModel.FindPanelById`, `DockOperation.RemovePanel`, `RebuildVisualTree()` (the panels of a loaded layout are not in `MGDockHost._panelRegistry`).
- **E7**: Stale data and re-entrance: detach the specialised view (`_animation2dTimelinePanel.SetInspectorPanel(null)`) when the panel is removed; re-entrance guard on the synchronisation.
- **E8**: No public API regression and no serialization format change.

## Consequences

- Specialised panels are present in the dock only while relevant to `ActiveDocument.Kind`, driven by `ContextualToolPanelRegistry` and `SyncContextualToolPanels()`.
- Public APIs and the serialization format are constrained to stay unchanged.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/editor-contextual-tool-panels-tasks.md`.
