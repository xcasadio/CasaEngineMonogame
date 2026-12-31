# ADR-0176: MGUI screen editor implementation, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan dated undated)
- **Source**: `docs/tasks/archive/SCREEN_EDITOR_IMPLEMENTATION_TASKS.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/SCREEN_EDITOR_IMPLEMENTATION_TASKS.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan covers the MGUI screen editor integrated in CasaEngine (document model, XAML serialization, preview, hierarchy, inspector, toolbox, undo/redo, design surface). The summary says tasks 0.1 to 12.3 (phases 0 to 12) are all done; the merge is not stated in the plan (the commit log is in the original plan). Other decisions of the plan are recorded in ADR-0016. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E5**: Layers: Screen Asset, Screen Document Model, XAML Serializer/Parser, Runtime Preview Adapter, Editor Services, Editor UI (0.3); responsibilities Document / Runtime Preview / Editor UI / Serialization / Commands preserved.
- **E6**: New asset type `UIScreenAsset` (1.1); UI screen asset integrated into the asset system.
- **E7**: Selection by `DocumentNodeId` through `UIScreenSelectionService`, shared by hierarchy, inspector and preview (5.1).
- **E8**: Inspector driven by property descriptors (name, category, type, default, editable) rather than coded control by control (6.1).
- **E9**: Central registry of editable controls and insertion rules per parent (7.1, 7.4).
- **E10**: All modifications (properties, add/remove/reparent) go through an execute/undo/redo command stack stored in the session (8.1 to 8.3).
- **E11**: Explicit design-time mode (global flag) and mocked data for the preview (11.1, 11.2).

## Consequences

- Editing operations are constrained to the command stack of the session, and selection to `DocumentNodeId` values.
- The inspector and the toolbox are fed by descriptors and by a registry instead of per-control code.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/SCREEN_EDITOR_IMPLEMENTATION_TASKS.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E10, where the history lives.** The undo stacks are not stored in the session: `GameEditor` creates a `UICommandStack` over the editor history, one per screen panel. `UIScreenEditorSession` has no stack and only the tests use it.
- **E10, reparenting is not implemented.** `MoveChildCommand` reorders a node inside its parent; no command moves a node to another parent. This stays to be done.
