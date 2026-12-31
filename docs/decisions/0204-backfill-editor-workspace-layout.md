# ADR-0204: Editor workspaces with per-mode layouts, decisions of the plan (backfill)

- **Status**: Superseded by [ADR-0197](0197-backfill-editor-contextual-panels.md)
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/editor-workspace-layout-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/editor-workspace-layout-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-04.md`

## Context

The plan adds editing workspaces (World, UIScreen) with a default layout and a per-mode layout persistence in the `CasaEngine.Editor` shell. All tasks 1.1 to 5.3 are done, validated by a targeted `dotnet build` of `CasaEngine.Editor.csproj`; the startup, UIScreen opening, World and UIScreen round trip and separate persistence scenarios of task 5.3 were not run. The merge is not stated. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: A single shell and editing workspaces with a default layout and a layout persistence per mode; the shell keeps the window, the menu bar, the status bar, the `MGDockHost` and the common panels; panels are classified into three scopes `Common`, `World`, `UIScreen`; the active document drives the active workspace.
- **E2**: Types introduced: `EditorWorkspaceId` (or equivalent enum), `EditorPanelScope`, `EditorPanelDescriptor`, `IEditorWorkspace`, centralised panel registry (id, title, scope, content factory, document or tool type), `WorldEditorWorkspace`, `EditorWorkspaceManager` (active workspace, load and save of the layout before switching), explicit contexts `UIScreenWorkspaceContext` and `WorldWorkspaceContext`.
- **E3**: Default layouts: World = `Entities` on the left, `World Viewport` in the centre, `Details` on the right; UIScreen = `Screen Hierarchy` and `Screen Toolbox` on the left, UI preview in the centre, `Screen Inspector` on the right; `Content Browser` and `Logs` (common panels) at the bottom in both; no UIScreen panel in the World layout and vice versa.
- **E4**: Persistence: one JSON layout file per workspace (at least `world` and `uiscreen`), save, load and reset per workspace, fallback to the default layout of the workspace and reading of the old global layout as World layout (legacy fallback).
- **E5**: The active document is the source of truth of the mode: automatic switch to `UIScreen` when a UI screen becomes active, return to `World` when a World document becomes active again, known document tabs preserved; opening a project activates the World workspace; `Save Layout`, `Load Layout`, `Reset Layout` act on the active workspace.
- **E6**: Robustness: fallback for an unavailable panel kept, tool panels incompatible with the restored workspace removed automatically after loading, with an explicit log.

## Consequences

- The layout is held per workspace (`world`, `uiscreen`) and the active document selects the workspace.
- The old global layout is read as the World layout (legacy fallback).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/editor-workspace-layout-tasks.md`.
