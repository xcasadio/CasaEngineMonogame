# ADR-0224: New pure MonoGame editor on MGUI, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan undated, only the regression fix of T2.5 is dated 2026-03-13)
- **Source**: `docs/tasks/archive/new-editor-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/new-editor-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-08.md`

## Context

The plan replaces the WPF editor (`CasaEngine.EditorUI`) with a pure MonoGame editor using MGUI, project `CasaEngine.Editor`: project, Content Browser, logs, world viewport, entities, details. The 23 tasks (1.1 to 4.5) are done; the manual "To test" items have no status noted in the plan. The summary states no branch or merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: Replace the WPF editor (`CasaEngine.EditorUI`) with a new pure MonoGame editor using MGUI, target project `CasaEngine.Editor`; features: project opening and creation, Content Browser, log panel, World viewport, entity list, entity details.
- **E3**: T1.1, audit: MGUI provides all the standard controls needed; four controls to create in `CasaEngine.Editor`: `NumericField` (`MGTextBox` + up/down buttons + wheel), `Vector3Editor` (3 `NumericField`), `AssetSelector` (label + Browse button + selection window), `ColorEditor` (preview + `MGGridColorPicker` popup); file dialogs through `System.Windows.Forms`.
- **E4**: T2.1: `Game1` initializes `MainRenderer` and `MGDesktop` (pattern of `MGUI.Samples/Game1.cs`), `MGDockHost` as main layout, `MGMenuBar` (File, Edit, Windows, Help), resizable 1600x900 "CasaEngine Editor" window.
- **E5**: T2.2: modal `MGWindow` at startup (Open Project, Create Project, recent projects through `mostRecentProjects.json`, Launch); loading through `ProjectSettingsHelper.Load(fileName)`; persistence of recent projects.
- **E6**: T2.3: Content Browser in two columns (`MGTreeView` of folders, `MGListBox` of content), fed by `AssetCatalog.AssetInfos` (same logic as `ContentBrowserViewModel`), subscribed to `AssetAdded`, `AssetRemoved`, `AssetCleared` and `ProjectSettingsHelper.ProjectLoaded`, context menus.
- **E7**: T2.4: `LoggerEditor : ILogger` stores the entries (`DateTime`, `LogVerbosity`, `Message`) and is registered in `Logs` at startup; panel with verbosity filter, Clear, colors per severity (Trace gray, Debug green, Info white, Warning orange or yellow, Error red), auto-scroll.
- **E8**: T2.5, regression fix of 2026-03-13: the panel used a local `RenderTarget2D` and a direct `World.Draw()`, outside the rendering pipeline; the new editor hosts a minimal `CasaEngineGame` shared with the main MonoGame `GraphicsDevice`, and the viewport creates a real `RenderView` on `RenderTargetSurface`, synchronized with the `World` by `GameManager.SetWorldToLoad(...)`; editor camera (middle-click rotation, Shift + middle-click pan, wheel zoom), `GizmoTool`, raycast picking.
- **E9**: T2.6 and T2.7: `EntitiesPanel` (tree of entities and sub-entities, search by name, Add menu, Delete, Rename, Duplicate, double-click = camera focus) and `EntityDetailsPanel` (editable name, Add Component top-level or child of `SceneComponent`, component tree, minimal generic editing of the properties `bool`, `string`, numeric, `Vector3`, `Guid`, `Enum`, `Color`).
- **E10**: T2.8: `ComponentEditorRegistry` and `ComponentEditorBase` with `MGExpander` + `MGGrid` sections, dedicated editors for `SceneComponent` (transform), `StaticModelComponent`, `CameraComponent` and `PhysicsBaseComponent`, generic fallback by reflection; `CameraComponent` exposes editable near and far properties for the editor layer.
- **E11**: T3.1: `World` raises its add, remove and clear notifications consistently, without an editor compilation symbol; alias `EntitiesCleared` in addition to `EntitiesClear`; relay of child entity additions and removals through `EntityAdded` and `EntityRemoved`.
- **E12**: T3.2: `Entity` exposes `ComponentAdded`, `ComponentRemoved`, `ChildAdded`, `ChildRemoved` without an editor compilation symbol, plus a new `NameChanged` event (old and new names).
- **E13**: T3.3: `AssetCatalog` publicly exposes `AssetAdded`, `AssetRemoved`, `AssetRenamed`, `AssetCleared`; `Load()` first clears the current state; `AssetInfo` carries `RelativeFileName` and an `AssetType` category derived from the file if not provided; save and load preserve `name`, `file_name` and `asset_type`.
- **E14**: T3.4: verification, without engine patch: `RenderPipeline` applies an arbitrary surface per view then restores the initial target; `RenderTargetSurface` (`EnsureSize` and `RequestResize`, `ViewportRect`); editor camera independent of the runtime; the gizmo consumes `ActiveCamera` and `ActiveSurface`.
- **E15**: T4.1: default layout: `WorldViewportPanel` in the center, `EntitiesPanel` top right, `EntityDetailsPanel` bottom right, `Logs` and `ContentBrowser` as tabs at the bottom; `Windows` menu: Save Layout, Load Layout, Reset Layout through the MGUI dock JSON (`DockLayoutSerializer`); panel content factories centralized.
- **E16**: T4.2: `EditorSelection` singleton (`SelectedEntity`, `SelectedComponent`, dedicated events); `Game1` relays the selection through it, no more direct synchronization between panels; a project or world change starts from a clean selection.
- **E17**: T4.3: the launcher is shown once at startup and from `File -> Open Project` and `File -> New Project`; `Game1` initializes the `DockHost` and the panels only after `ProjectLoaded`, refreshes the Content Browser, loads `ProjectSettings.FirstWorldLoaded` and updates the window title.
- **E18**: T4.4: status bar outside `MGDockHost` with toggle buttons `Content Browser` and `Logs` (`ShowDockable` and `RemovePanel`) and project, FPS, entity count info.
- **E19**: T4.5: layout saved under `.casaeditor/layout.json` in the project folder, restored automatically on opening, fallback to the default layout if the file is missing or the JSON is invalid, unknown panel restored by an explicit fallback content.

## Consequences

- The editor layout is persisted in `.casaeditor/layout.json` in the project folder (E19), while `docs/editor/editor-workspace-layouts.md` cites `.casaeditor/layout.editor.json` (a discrepancy the plan summary notes).
- Selection goes through the `EditorSelection` singleton rather than direct synchronization between panels (E16).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/new-editor-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E13, the catalogue events.** `AssetAdded`, `AssetRemoved`, `AssetRenamed` and `AssetCleared` are on `EditorAssetCatalogService`, not on `AssetCatalog`.
- **E19, the layout file.** The layout is saved as `.casaeditor/layout.editor.json` in the project folder.
- **E10 and E15** were changed by later records: the inspector by [ADR-0308](0308-the-editor-inspector-uses-the-mgui-inspector-control.md) and [ADR-0315](0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md), the layout by [ADR-0197](0197-backfill-editor-contextual-panels.md).
