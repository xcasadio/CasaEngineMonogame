# ADR-0189: Contextual editor panels and global selection, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/editor-contextual-panels-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/editor-contextual-panels-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-04.md`

## Context

The plan replaces the layout specific to each editor type with a single docking shell and contextual panels `Hierarchy`, `Inspector` and `Toolbox` fed by a global context. All tasks 1.1 to 5.3 are done and the `CasaEngine.Editor.csproj` Debug build succeeded; the merge is not stated. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: A single persistent docking shell; the layout of the `MGDockHost` no longer depends on the type of the active editor: left `Hierarchy` and `Toolbox`, centre documents, right `Inspector`, bottom `Content Browser` and `Output`. Reason: the previous model made the shell unstable and `Game1` mixed layout, selection and business context.
- **E2**: Global context `EditorContextService` (active document, type, active selection, counter), with the types `EditorDocumentKind`, `EditorSelectionKind`, `EditorDocumentContext`, `EditorSelectionState`; each editor keeps its local logic and publishes its state.
- **E3**: Semantic panels `Hierarchy`, `Inspector`, `Toolbox` as contextual hosts: a panel role, a contextual panel definition, a `ContextualDockPanelHost` host that chooses the view according to the type of the active document.
- **E4**: `EditorShellLayoutBuilder`: one stable default layout, `World Viewport` as default document; removal of `EditorWorkspaceManager`, of the per-workspace layouts and of the multi-layout persistence (a single shell layout).
- **E5**: Views plugged in: `Hierarchy` = `EntitiesPanel` (world), `UIScreenHierarchyPanel` (screen), minimal material view; `Inspector` = `EntityDetailsPanel`, `UIScreenInspectorPanel`, `MaterialInspectorView`; `Toolbox` = `UIScreenToolboxPanel` (screen) and an empty state for the other documents.
- **E6**: Global selection: projection of `EditorSelection`, of `UIScreenSelectionService` and of the active material asset into `EditorContextService`; multi-selection exposed by a simple counter in `EditorSelectionState`, shown in the summary of the world hierarchy panel, without a complex multi-selection UI.
- **E7**: Semantic panel ids: `Entities` becomes `Hierarchy`, `Details` becomes `Inspector`; dynamic documents kept for screen and material.
- **E8**: Adding a new editor = declaring a document type, publishing its active context, registering its views for `Hierarchy`, `Inspector` and/or `Toolbox`.

## Consequences

- The `MGDockHost` layout is one shell layout independent of the active editor type; per-workspace layouts and multi-layout persistence no longer exist.
- Panel ids `Entities` and `Details` are replaced by `Hierarchy` and `Inspector`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/editor-contextual-panels-tasks.md`.
