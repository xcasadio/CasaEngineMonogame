# World editing architecture

> **Status:** Implemented
> **Verified against:** `93c158860`; the graphics states of `Gizmo.Draw` against `913573d87` + this change; the writers reading private state through `internal` members against `161dcbefc` + this change (tests); the display of names against `79c51372d` + this change (tests, editor); the dock panel titles against `109f31013` + this change (MGUI tests); the gizmo on a bone attachment and the entity it holds against `551a0447a` + this change (tests); the rebuild of the Hierarchy once per frame against `b95e86bec` + this change (tests); the row-by-row update of the Hierarchy, with and without a filter, against `a0896def1` + this change (tests); the row-by-row update of the entity asset hierarchy against `fbd313746` + this change (tests); the viewport selection and the objects a click can take against `c5570e411` + this change (tests); the click on what is drawn against `6244bf06c` + this change (tests); the repeated click against `2bf22974f` + this change (tests)
> **Verification:** code, build, tests, manual check missing
> **Summary:** How the editor edits a world: the shared selection, the write path that turns every edit into a history entry, the Hierarchy, the Inspector, the world viewport with its cameras, picking and gizmo, the asset drops, and what reaches the world file on save.
> **Code:** `CasaEngine.Editor/EditorSelection.cs`, `CasaEngine.Editor/Runtime/EditorWorldOperations.cs`, `CasaEngine.EditorServices/EditorWorldEditingService.cs`, `CasaEngine.EditorServices/EntityWorldPlacement.cs`, `CasaEngine.Editor/Controls/EntitiesPanel.cs`, `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`, `CasaEngine.Editor/Controls/ComponentEditors/`, `CasaEngine.Editor/Inspector/EditorInspectorValueWriter.cs`, `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs`, `CasaEngine.Editor/Runtime/ViewportEntityPicker.cs`, `CasaEngine.Editor/Runtime/EditorViewportGizmoInput.cs`, `CasaEngine.Editor/Runtime/EditorViewportCameraController.cs`, `CasaEngine.Editor/Runtime/EditorViewport2dCameraController.cs`, `CasaEngine.Editor/Runtime/EditorCameraPilotSession.cs`, `CasaEngine.Editor/Runtime/DebugTools/TransformGizmoComponent.cs`, `CasaEngine.Editor/Runtime/DebugTools/GizmoTransformableAdapter.cs`, `CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs`, `GizmoTool/` (`Gizmo`, `ITransformable`, `TransformationEventArgs`), `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, `CasaEngine.Editor/GameEditor.cs`

This document describes how the pieces fit and where each duty lives. The usage guides are [the entity asset editor guide](../editor/world-and-entities-editor.md), [the 2D viewport](../editor/editor-2d-viewport.md), [the camera controls](../editor/viewport-camera-controls.md), [the viewport cameras](../editor/world-viewport-cameras.md) and [the hidden entities and up axis](../editor/world-viewport-hidden-entities-and-up-axis.md). The guide of the world editing tool is [world-editing.md](../editor/world-editing.md) and the walkthrough is [first-world-in-the-editor.md](../tutorials/first-world-in-the-editor.md). The review of the system is [retrodoc-review-world-editing.md](../audits/retrodoc-review-world-editing.md); the identifiers D1 to D25 and X1 to X8 below refer to it. The runtime side of worlds and entities is [world-and-entities.md](world-and-entities.md); the history is [editor-history.md](../editor/editor-history.md); the input routing is [editor-input-routing-architecture.md](../editor/editor-input-routing-architecture.md).

What was not verified: no editor was started for this document, so the visual behaviour of the panels, the viewport and the gizmo is not observed; D8 and D9 are deduced from the code, as in the review. Not read: `Gizmo.cs` lines 30-163 and 200-330 (geometry construction), `GizmoRay.cs`, `Geometry.cs`, the renderers of `Runtime/Overlays/`, `GridComponent` beyond `DrawForView2d` and `DrawLines`, `EditorViewportCameraController` lines 1-225, and the remote commands beyond their calls to `EditorWorldOperations`. The tests that ran green (see the report) do not prove the editor behaviour described here.

## Solutions and projects

Proof: `CasaEngine.Editor/CasaEngine.Editor.csproj`, `CasaEngine.EditorServices/CasaEngine.EditorServices.csproj`, `GizmoTool/GizmoTools.csproj`, `CasaEngine.Editor.MonoGame.sln`.

| Project | What it holds for world editing |
| --- | --- |
| `CasaEngine.Editor` (editor solution `CasaEngine.Editor.MonoGame.sln`) | The panels (`WorldViewportPanel`, `EntitiesPanel`, `EntityDetailsPanel`), the component editors, the Inspector adapters, the camera and gizmo controllers (`Runtime/`), `EditorWorldOperations`, `EditorSelection`, the history service, the remote commands. |
| `CasaEngine.EditorServices` | Editing logic without UI: `EditorWorldEditingService` (leave and enter a world), `EntityWorldPlacement`, `EditorEntityJsonSerializer` (the world file writer). |
| `GizmoTool` (assembly `GizmoTools`) | The gizmo library: `Gizmo`, `ITransformable`, `GizmoMode`, `GizmoAxis`, `PivotType`, `TransformSpace`, `TransformationEventArgs`. Only the editor solution lists it; only `CasaEngine.Editor.csproj` references it. The file headers of `Gizmo.cs` and `ITransformable.cs` say it is adapted from an XNA component licensed under Ms-PL (see [D20](../audits/retrodoc-review-world-editing.md): no licence text or mention was found under `Licences/`). |
| `CasaEngine` (engine) | The data the editor edits: `World`, `Entity`, `SceneComponent`, `EntityReference`, the camera components, `ViewportCameraNavigation`, the `InputRouter`. |

## Runtime and editor boundary

- Saving a world is editor tooling: the writer (`EditorEntityJsonSerializer`, `EditorWorldWriter`) is in `CasaEngine.EditorServices`; the runtime loads a world (`EntityReference.Load`) and does not write it (AGENTS.md section 9.9).
- The edit logic is split on that line. `EditorWorldEditingService` and `EntityWorldPlacement` (leave a world, enter it with the right flags) are in `CasaEngine.EditorServices`; `EditorWorldOperations`, which adds the history entry, is `internal` to `CasaEngine.Editor` and visible to the tests (`InternalsVisibleTo.Tests.cs`) and to `CasaEngine.SimpleEditor` (`CasaEngine.Editor/InternalsVisibleTo.SimpleEditor.cs`; no project of that name exists in the repository, [D26 of the editor shell review](../audits/retrodoc-review-editor-shell.md)).
- The navigation maths of the 3D view is in the engine, not in the editor: `ViewportCameraNavigation` and `ViewportUpAxis` (`CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs`) are shared with the demos' arc-ball camera; `EditorViewportCameraController` is the editor side that feeds them.
- `TransformGizmoComponent` and `GizmoTransformableAdapter` live in `CasaEngine.Editor` but carry the namespace `CasaEngine.Framework.Application.Components.DebugTools`, and `OverlayViewPipeline` carries `CasaEngine.Framework.Rendering`: these are namespaces of runtime types, so the namespace does not tell that they belong to the editor ([review, section 5](../audits/retrodoc-review-world-editing.md)).
- `OverlayViewPipeline` (`CasaEngine.Editor/Runtime/Rendering/`) reaches the editor-only grid, gizmo and overlays through injected delegates, so the pipeline class itself does not depend on them (its own comment).
- Ownership of the transform: while the world is edited, the gizmo writes `Position`, `Orientation` and `Scale` of the selected `ITransformableObject` (a `SceneComponent`) directly. No physics step runs in the edited world, so a change of a local transform also reaches the descendants there: their boxes are marked stale and their physics components place their bodies again ([ADR-0442](../decisions/0442-the-editor-preview-tells-descendants-that-a-parent-moved.md)); where physics components are updated (a game, a Play) nothing is added. During a Play the history is suspended and edits are refused (see [Errors](#errors)).

## Dependencies

```mermaid
flowchart LR
  Hier[EntitiesPanel<br/>Hierarchy] --> Ops[EditorWorldOperations]
  Insp[EntityDetailsPanel<br/>Inspector] --> Ops
  Insp --> CE[ComponentEditorBase<br/>+ EditorInspectorValueWriter]
  Remote[Remote commands<br/>EditorRemoteEditCommands] --> Ops
  VP[WorldViewportPanel] --> Place[EntityWorldPlacement]
  VP --> GC[EditorViewportGizmoController]
  GC --> TG[TransformGizmoComponent]
  TG --> Gz[Gizmo - GizmoTools]
  Ops --> Place
  Place --> WES[EditorWorldEditingService]
  Ops --> Hist[EditorHistoryService]
  CE --> Hist
  GC --> Hist
  VP --> Hist
  WES --> World[World / Entity]
  Hier -. events .-> GE[GameEditor]
  Insp -. events .-> GE
  VP -. events .-> GE
  GE --> Sel[EditorSelection]
  Sel -. events .-> GE
```

- Callers of `EditorWorldOperations` (searched with `rg`; the graph tools were not used): `EntitiesPanel` (add, duplicate, delete, rename), `EntityDetailsPanel` (`AddComponent`, `SetEntityVisibleInGame`), and the remote commands (`EditorRemoteEditCommands`, `EditorRemoteEntityAssetCommands`, `EditorRemoteMaterialCommands`, `EditorRemoteParticleCommands`, `EditorRemoteReadCommands`, `EditorRemoteWorldModel`).
- `WorldViewportPanel` does not call `EditorWorldOperations`: it writes the history itself for drops and deletions (see [Patterns in use](#patterns-in-use)).
- `GizmoTools` depends on MonoGame and `FontStashSharp.MonoGame` (`GizmoTools.csproj`); no `.cs` file of `GizmoTool/` mentions FontStash ([D16](../audits/retrodoc-review-world-editing.md)).

## Responsibilities

| Type | Duty |
| --- | --- |
| `EditorSelection` (`Current`, singleton) | Holds the selected world, entity and component, and raises `WorldSelectionChanged`, `SelectionChanged`, `ComponentSelectionChanged` when one of them changes. |
| `GameEditor` | Wires the panels to `EditorSelection` and rebroadcasts a change to the three views (`RefreshWorldSelectionViews`); owns the update order, the shortcuts and `SaveCurrentProject`. |
| `EditorWorldOperations` | The world edits of the Hierarchy, the Inspector and the remote commands, each one as one history entry: add, duplicate, delete, rename, reparent, visibility, add and remove component, set property, material override, particle drop. |
| `EditorWorldEditingService`, `EntityWorldPlacement` | Make an entity leave or enter a world, and give back the enabled and visible flags it had ([ADR-0252](../decisions/0252-the-editor-enters-an-entity-before-restoring-its-flags.md)). |
| `EntitiesPanel` | The Hierarchy tree of the current world; builds the entities and calls the operations. |
| `EntityDetailsPanel` | The Inspector: the world tree, the entity tree, or the editor of the selected component; the Add Component dialog. |
| `ComponentEditorRegistry`, `ComponentEditorBase` and its subclasses | One editor per component family; each builds an `InspectorTree` for the `MGInspector` control ([ADR-0308](../decisions/0308-the-editor-inspector-uses-the-mgui-inspector-control.md)). |
| `EditorInspectorValueWriter` | Writes a value committed in an `MGInspector` through the history. |
| `WorldViewportPanel` | The view: toolbar, render view and surface, cameras, overlays, input per frame, asset drops, delete of the gizmo selection. |
| `EditorViewportCameraController`, `EditorViewport2dCameraController` | The navigation of the 3D and 2D cameras. |
| `EditorCameraPilotSession` | The "look through" session of a camera of the world. |
| `EditorViewportGizmoController` | Between the view and the gizmo: the objects a click can take, selection, mode and space, drag sessions and their history entries. |
| `TransformGizmoComponent`, `GizmoTransformableAdapter` | The only bridges between `GizmoTools` and the world's `ITransformableObject`. |
| `Gizmo` | Handles, their hit tests, the selection, the ray of the pointer, drag maths, snapping; raises translate, rotate and scale events, and the delete event when the host asks (`RequestDeleteSelection`). |

## Entry points

- `GameEditor.GetOrCreateWorldViewportContent` creates the `WorldViewportPanel` (called at start-up after the dock layout is loaded or reset), sets `ShowGizmoToolbar` and `AllowsHiddenEntities` and subscribes the panel events (see [the editor shell architecture](editor-shell.md)). The panel ids are `panel_world_viewport`, `panel_hierarchy` and `panel_inspector` (`EditorPanelIds`).
- `GameEditor` creates the Hierarchy (`EntitiesPanel`, `panel_hierarchy`) and the Inspector (`EntityDetailsPanel`, `panel_inspector`) and subscribes their events.
- `WorldViewportPanel.EnsureRenderViewCreated` creates, lazily, the camera entity `EditorViewportCamera`, the `EditorCameraPilotSession`, the `RenderTargetSurface`, the render view (named "World Viewport") and the gizmo.
- Remote: the commands `entity.*`, `component.*` (including `component.material_override`), `property.set` and `particle.drop` reach `EditorWorldOperations` through the classes listed under [Dependencies](#dependencies) ([editor-remote-control.md](../editor/editor-remote-control.md)).

## Lifecycles

### Selection

1. The user selects in the Hierarchy: `GameEditor.OnEntitiesPanelSelectionChanged` calls `EditorSelection.SetSelectedEntity`. In the viewport, a pick raises `WorldViewportPanel.SelectedEntityChanged`, and `GameEditor.OnViewportSelectedEntityChanged` does the same call, except when the editor runs an automation (`_automationOptions.HasAutomation`: the call is skipped). In the Inspector, `EntityDetailsPanel.SelectedComponentChanged` leads to `EditorSelection.SetSelectedComponent`.
2. `EditorSelection` compares world, entity and component, updates its three properties and raises the events that changed.
3. `GameEditor.OnEditorSelectionChanged`, `OnEditorWorldSelectionChanged` and `OnEditorComponentSelectionChanged` call `RefreshWorldSelectionViews`: `EntitiesPanel.SetSelectionState`, `EntityDetailsPanel.SyncSelection`, then (outside automation) `WorldViewportPanel.SetSelectedEntity` and `SetSelectedComponent`. A re-entrancy flag (`_isSynchronizingSelection`) stops the loop.
4. The viewport hands the selected root component to the gizmo (`EditorViewportGizmoController.SetSelectedTransformable`), which clears the gizmo selection and adds the new one, with `_suppressSelectionChanged` set so that this update does not come back as a pick. When the object given is already the primary one, the first of the gizmo selection, the selection and a move in progress are left as they are: the editor gives it back after each command, undo and redo, so a multiple selection stays. The controller notes a primary object chosen in the viewport before announcing it. The editor gives the entity, then its component, so a selection whose primary object is a sub-component is still reduced to that component after a command.

The selection the Hierarchy and the Inspector see is one entity. The gizmo can hold several (Ctrl or Shift click in 3D; Ctrl in 2D); the controller reports only the first entity of the gizmo selection (`OnGizmoSelectionChanged`), and the Hierarchy summary counts one (`GetWorldSelectionCount`). The delete request, however, takes every entity of the gizmo selection ([D14](../audits/retrodoc-review-world-editing.md)).

The events of the world do not reset the viewport selection. An entity that enters changes nothing: the panel does not listen to it, and the next click reads it in the world ([ADR-0591](../decisions/0591-the-viewport-reads-the-world-at-the-click.md)). An entity that leaves takes what it owns out of the selection (`EditorViewportGizmoController.OnEntityLeftWorld`), cancelling a move that held it; the world raises one event per entity of a removed tree, so a selected child leaves with its parent. When the leaving entity is the primary one, the first of the selection, or when the world is cleared (`OnWorldEntityRemoved`, `OnWorldEntitiesCleared`), the whole selection is cleared and the panel reports `null`; `EntitiesPanel` does the same for a root. The Hierarchy only notes an entity that entered or left the world; `EntitiesPanel.Update` applies the notes once per frame and changes only the rows of those entities (ADR-0595): the rows of the entities that left first, then a row at the end of its parent for each entered entity still in the world, so an entity that entered and left in the same frame gets none. The other rows are the same objects, and the open folders and the scroll position stay. The selected row is touched only when its entity leaves or the selection changes: a selection asked while notes wait is applied, revealed and scrolled to after them. Each application reads the visibility of every row again, because the game code may hide an entity without an event. With a filter typed, an entered entity gets a row only when it or a descendant matches, with the parents that lead to it, at the place the world gives it among the siblings shown; a parent that loses its last matching child, and does not match itself, leaves with it. A selected entity without a row, such as one the filter hides, clears the selection of the tree and builds nothing. A renamed entity is noted too: `Update` writes the name it has into its row and builds nothing; with a filter the row, and the parents that only lead to it, enter or leave with the name. A change of visibility in the Inspector dims or restores the names without building a row (`EntitiesPanel.RefreshRowOpacities`). Only a typed filter, another world, a cleared world and `Refresh` build the whole tree again. The context menu brings the tree up to date at once, because it reads it (`EnsureTreeUpToDate`). A change of world is shown at once (`AttachCurrentWorld`, also used by `GameEditor.RefreshWorldHierarchyView`). The operations also pass a selection callback (the parent after a delete, the entity after an add) that runs inside the command, on execute, undo and redo.

The hierarchy of an entity asset (`EntityAssetHierarchyPanel`) follows the same rule and applies each event at once, because it has no frame update and a gesture touches few entities (ADR-0595): a child added under an entity of the asset builds its rows at the end of the parent row, a removed child takes its rows with it, and a rename changes the text of one row. Setting the same document with the same root entity again, which `GameEditor.RefreshEntityAssetViews` does after each history command, only brings the selection up to date: it builds no row. Another document, or a reloaded root entity, builds the tree again. The tree scrolls to the selection only when the selected row changes.

### Entity enters and leaves a world

`EditorWorldEditingService.LeaveWorld` reads the flags (`EntityActivationFlags.Of`), then `DetachEntity` destroys the entity and removes it from its parent or from the world. `EnterWorld` clears the destroyed mark, adds the entity under its parent (`parent.AddChild`) or in the world's list with a new `EntityReference`, then applies the given flags, so the components are initialised before activation reaches them. `EntityWorldPlacement` remembers the flags at the last exit and gives them back on each later entry; the first entry of a never-exited entity keeps its own flags.

An entity that comes back to the world list gets a new `EntityReference` without an asset id, and goes last in the list. For an entity that referenced an asset, undoing a delete, or moving it to another parent and back, turns it into an inline entity: the next save writes it in full and the link to the `.entity` file is lost ([D2](../audits/retrodoc-review-world-editing.md)).

### Inspector

`EntityDetailsPanel.SyncSelection` compares world, entity and component, commits a value typed but not validated (`CommitPendingEdit`), detaches and attaches the entity observers, rebuilds the component tree, then `ApplyComponentSelection` and `RebuildPropertyEditors`. `RebuildPropertyEditors` shows one of three trees: the world tree (no entity selected), the entity tree (entity without component), or the tree of the editor that `ComponentEditorRegistry.Create` returns for the component.

### Viewport view

`WorldViewportPanel.CreateContent` builds the UI; `EnsureRenderViewCreated` builds the camera, surface, render view and gizmo on first use; `SynchronizeRenderViewWorld` follows `GameManager.CurrentWorld` (or the override world of a preview, or a fallback world) and calls `AttachWorld`, `SynchronizeUpAxis` and `_gizmoController.ResetWorld` when the world changes; `Dispose` ends the pilot, detaches the world and the controller events and disposes the views. The 2D camera is created on first use (`Ensure2dCameraCreated`).

### Camera pilot

`BeginCameraPilot` asks `EditorCameraPilotSession.TryBegin` (eligibility: a perspective camera that is the root component of an entity in the world, without parent, without `OrbitCameraComponent`, enabled in the hierarchy, with a valid viewport and depth range); on success the gizmo is suspended (`IsSuspended`) and the render view takes the piloted camera. The editor camera keeps navigating; its pose is copied to the piloted camera only during a mouse gesture. A gesture is one history entry named "Pilot Camera" (`RecordGesture`); nothing is written when the session starts or ends, and the field of view is never touched. Switching to 2D, replacing the world, or Escape ends the session.

## Update and render order

Update, in `GameEditor.Update` (order read in the code): shortcuts (Ctrl+Z, Ctrl+Shift+Z, Ctrl+Y, Ctrl+D, Ctrl+C, Ctrl+X, Ctrl+V, Ctrl+S, F5, Shift+F5, only when the editor shell does not capture the keyboard); then the MGUI desktop update (`_desktop.Update()`); then the remote commands (`_remoteControl?.Pump()`, so queued commands run on the main thread, before the runtime and the panels); then the runtime host (`_editorRuntime?.UpdateHost`); then `EntitiesPanel.Update`, which builds a changed Hierarchy tree; then `EntityDetailsPanel.Update`, which calls `MGInspector.RefreshValues` whenever the tree is not empty, so a gizmo drag, an undo or a remote edit shows at once; then `WorldViewportPanel.UpdateInput`.

Inside `WorldViewportPanel.UpdateInput` (comment of the code: ADR-0089, plan P8):

1. input routing: keyboard focus and pointer ownership (`InputRouter`, `IsPointerInputRoutedToView`, the foreign-press filter); a modal or a Play changes what the view receives;
2. the camera pilot is updated (it may end here);
3. the camera controller runs, with the handle the gizmo hovered on the previous frame (`IsHoveringHandle`), so a left press on a handle does not start a camera gesture; in 3D it returns a `ViewportNavigationResult` (focus request, click state); F frames the selection;
4. the gizmo input runs (`UpdateGizmoInput`) unless a camera is piloted or a preview forbids it: modes, snap, pick, `Gizmo.Update`, then the commit of a drag.

Render, through `OverlayViewPipeline.RenderView`: opaque world draw (`World.Draw(in frame, true)` when hidden entities are shown), grid, gizmo (`RenderGizmosAction` set by `EditorViewportGizmoController.EnsureInitialized`), axis, vector overlays (light, camera frustum, particle and hidden-entity wire boxes), selection outline, UI overlay (light and camera icons). The panel installs the grid, axis and overlay delegates in `EnsureEditorOverlays`. The selection outline pass has no delegate: `OverlayViewPipeline.RenderSelectionOutlineAction` is declared and invoked, but nothing assigns it and no class derives from the pipeline, so no selection outline is drawn; only the selection box of the gizmo marks the selection ([D24](../audits/retrodoc-review-world-editing.md)).

`Gizmo.Draw` sets `RasterizerState`, `DepthStencilState` and `BlendState` for its own drawing and gives back the three states it found (`GizmoDrawStateGpuTests`). The passes drawn after it (axis, vector and UI overlays, read for this point) set their own states. `GridComponent.DrawLines` gives back the states it changes too.

## Data flows

### Write path

```mermaid
sequenceDiagram
  participant UI as Hierarchy / Inspector / Remote
  participant Ops as EditorWorldOperations
  participant H as EditorHistoryService.Current
  participant W as EditorWorldEditingService
  participant E as World / Entity
  UI->>Ops: AddEntity, DeleteEntity, RenameEntity, SetProperty...
  Ops->>H: Execute(context, EditorDelegateCommand(execute, undo))
  H->>E: execute (through W for enter and leave)
  H-->>UI: select callback (inside execute, undo, redo)
```

`EditorWorldOperations` is the one write path shared by the Hierarchy, the Inspector and the remote commands (its class comment names the panels and the remote commands, ADR-0092). Each public method builds an `EditorDelegateCommand` (description, execute action, undo action) and calls `EditorHistoryService.Current.Execute` with the context given by the caller; the callers in the panels use the world context (`EditorHistoryContextKind.World`, panel id `EditorPanelIds.WorldViewport`), and an entity asset panel passes its own. Methods that can find nothing to do return `false` without an entry: `SetEntityVisibleInGame`, `RenameEntity`, `SetProperty`, `SetMaterialOverride`, and `TryReparentEntity` and `TryRemoveComponent`, which also return an error text.

| Operation | Description of the entry | Notes |
| --- | --- | --- |
| `AddEntity` | "Add Entity" | the entity enters through `EntityWorldPlacement` |
| `DuplicateEntity` | "Duplicate Entity" | the clone is built by the caller |
| `DeleteEntity` | "Delete Entity" | selects the parent, undo selects the entity |
| `SetEntityVisibleInGame` | "Change Entity Visibility" | writes `Entity.IsVisible` |
| `TryReparentEntity` | "Reparent Entity" | refuses a cycle, a destroyed parent, an unchanged parent; redo checks again |
| `SetMaterialOverride` | "Edit Static Model Material" | |
| `DropParticleAsset` | "Update Particle System Component" or "Add Particle System Component" | |
| `RenameEntity` | "Rename Entity" | |
| `AddComponent` | "Add Component" | placements `List`, `Root`, `Child` |
| `TryRemoveComponent` | "Remove Component" | refused for a scene component with children |
| `SetProperty` | the caller's description | by `PropertyDescriptor`; used by `property.set` |

The write path is not complete: the Inspector's own value changes go through `ComponentEditorBase.ApplyValueChange` and `EditorInspectorValueWriter.Write`, the gizmo drag through `EditorViewportGizmoController`, the pilot through `EditorCameraPilotSession.RecordGesture`, the drops and the viewport delete through `WorldViewportPanel.ExecuteWorldCommand`, and the Inspector's rename, world and entity-policy rows through `EntityDetailsPanel.ExecuteHistoryCommand`. All of them end in `EditorHistoryService.Current.Execute`.

Removing a component and reparenting an entity: the Inspector offers "Add Component" only; `TryRemoveComponent` and `TryReparentEntity` are called by the remote commands only ([D15](../audits/retrodoc-review-world-editing.md)). The Hierarchy accepts a `.particle` dropped on an entity but not an entity dropped on another one.

The Hierarchy "Add Entity" button and context menu create the new entity under the selected entity (`EntitiesPanel.AddEntity(_selectedEntity)`), and the duplicate of a child keeps its parent. The world writer does not write children, so such an entity shows in the Hierarchy and the viewport and is gone after a reload ([D5](../audits/retrodoc-review-world-editing.md); cause in [D18 of the world and entities review](../audits/retrodoc-review-world-and-entities.md)).

Renaming from the Inspector name field does not go through `EditorWorldOperations.RenameEntity`: `OnEntityNameChanged` runs on every text change and adds one "Rename Entity" entry per character, each rebuilding the Hierarchy tree ([D10](../audits/retrodoc-review-world-editing.md), [X4](../audits/retrodoc-review-world-editing.md)).

### Inspector flow

`ComponentEditorRegistry.Create` walks an ordered table and takes the first registration the component is an instance of: `StaticModelComponent`, `StaticModelSubMeshComponent`, `LightComponent`, `CutsceneBindingComponent`, `CameraComponent`, `PhysicsBaseComponent`, `SceneComponent` (`TransformComponentEditor`), then `EntityComponent` (`GenericComponentEditor`). The last entry accepts every component, so the fallback after the loop is never reached ([D16](../audits/retrodoc-review-world-editing.md)). `GenericComponentEditor` shows the editable properties of the component or the text "No editable properties are available yet for this component."

An editor builds an `InspectorTree` (`ComponentEditorBase.BuildTree`, `BuildInspector`). Generic sections come from `InspectorReflection.AddProperties` and `EditorInspectorOptions`; delegate properties come from `CreateProperty`. A write goes: the control commits a value, `EditorInspectorValueWriter.Write` (or `ApplyValueChange`) compares old and new (equal: no entry, returns true), asks `EditorHistoryService.RefuseWhileSuspended` (a Play: the write is refused and a warning logged), then executes an `EditorDelegateCommand` whose execute and undo call `apply(new)` and `apply(old)` and then the optional `afterApply` callback. Nothing is validated by the editor in general: a value outside a sensible range is written as typed (the camera editor sets minimum bounds on the near and far planes but has no near-below-far check, [D19](../audits/retrodoc-review-world-editing.md)); the cutscene binding editor refuses a non-finite parameter.

Add Component: `ShowAddComponentDialog` lists `BuildAddableComponentTypes` (types resolved by `ElementFactory`, rebuilt at each call so that a reloaded script assembly is not offered); `AddComponent` chooses the placement (child of the selected scene component, root of an entity without root, otherwise the component list) and calls `EditorWorldOperations.AddComponent`. The remote `component.add` uses another list, `EditorWorldOperations.ComponentTypes`, built once from all loaded assemblies ([X1](../audits/retrodoc-review-world-editing.md)).

A name typed by the author (asset, file, entity, component, node, track, bus) is data, not markup. `MGTextBlock` analyses inline formatting by default, and so do the string overloads of `SetContent` and `AddButton`: where one of these shows such a name, the editor passes it through `FTTokenizer.EscapeMarkdown` (MGUI), which escapes `[` with a backslash. What is not analysed takes the raw name, since an escape would show: a text block created with `AllowsInlineFormatting` false (the camera preview label), a tooltip of an `MGInspector` row, a text box and a message box. A status sink that escapes its whole message takes messages that are not escaped yet. A name ending with a backslash would escape the closing tag written after it, so a name that ends the text has none (`EditorMarkup.Bold`, the lines of the Logs panel); a name followed by more text inside tags keeps them, and that case is not handled.

The titles of the dock panels take the raw name too: MGUI draws `DockPanelNode.Title` as written wherever it shows it (tab, hidden panel, panel menus, floating window), so the editor escapes nothing there (MGUI ADR-0057).

### Viewport and picking

What a click can take is read in the world at the click and not kept ([ADR-0591](../decisions/0591-the-viewport-reads-the-world-at-the-click.md), [ADR-0592](../decisions/0592-a-viewport-click-selects-what-is-drawn-under-the-pointer.md)). `EditorViewportGizmoController.PickSelection` gives the click, in this order, to a hovered gizmo axis, to a component handle, then to the list of `ReadObjectsUnderPointer`: the entities of the camera and light icons of the last drawn frame that the pointer touches, the closest first (`EditorOverlayIconPicker.PickAll`), then those of `ViewportEntityPicker.Pick`, nearest first along the ray of `Gizmo.GetPointerRay`, each entity once, as its `RootComponent`. The picker walks entities and child entities, leaving out a hidden entity and its subtree when `PicksHiddenEntities` is off. An entity that draws something (`EditorDrawnBounds.DrawsSomething`) is met by the triangles of its static model parts (`StaticModelPartPicker.IntersectPart`), the joint boxes of a skinned mesh, the quad of a sprite (`EditorDrawnBounds.Intersect`) or the box of another drawn component; one that draws nothing, by the box of each of its scene components. A box holding the origin of the ray is ignored. Each drawn component is a hit, and an entity is listed once, by its first one. Hits whose distances differ only by rounding are ordered as drawn (`EditorDrawnBounds.RankOf`, `EditorDrawRank`), then the last of the world first; sprites are compared by `SpriteDrawSort.Compare`, the rule the sprite renderer sorts its queue by. The translucent sprites ahead of the first opaque hit, which write no depth, are then put in that order whatever their distances (`SortSpritesInFront`). A static model or skinned mesh of the `Background` layer comes after everything else, by descending background priority; `StaticModelPartPicker` follows the same rule. `ApplyClick` changes the selection and one announcement follows. A plain click gives the entry of the list that `ViewportClickCycle` names: the first, or the one after the object the click before gave while that object is still selected alone, the pointer stays closer than `ClickThresholdPixels` to the first click of the series and the view and projection matrices are unchanged. The controller resets the series on a modified click, a gizmo or handle drag, Escape, the Delete key, a selection given from outside (other than the primary object given back), a restore, an entity leaving and a world reset. 3D views pick on the released click and 2D views on the press (`EditorViewportGizmoInput.ReadSelection`). In 2D views, Alt+click removes the first selected object of the list and adds nothing; in 3D views Alt is not read for the selection (`RemoveFromSelection` is false). A disabled entity and its subtree are never taken: the picker leaves them out, as `AddRoots` does for an icon of the last drawn frame ([D23](../audits/retrodoc-review-world-editing.md)). The handles and the gizmo of a disabled entity selected in the Hierarchy still take the press.

Gizmo modes: W, E, R and 4 select translate, rotate, non-uniform scale and uniform scale (`EditorViewportGizmoInput.ReadModeKey`; W, E, R are ignored while Ctrl or the right button is held, 4 is not); O toggles local and world space; I toggles snap; P cycles the pivot (`Gizmo.NextPivotType`); Escape cancels a drag in progress, else clears the selection; Shift enables the precision mode (scale 0.1). Snap values are fixed in `Gizmo` (translation 5, rotation 30 degrees, scale 0.5) with no setting in the editor. Local space applies to translation only: the handles of rotation and of both scales are aligned on the world axes, and the scale delta is added to `Scale`, which writes the local scale ([D13](../audits/retrodoc-review-world-editing.md)).

Drag: `EditorViewportGizmoController.Update` on a left press with a hovered handle opens a `ManipulationSession` (a snapshot of the local position, orientation and scale of each selected component, so that undo and redo do not read a parent that is not restored yet); `Gizmo.Update` then writes the deltas each frame through `TransformGizmoComponent` (`Position += delta`, `RotationHelper`, `Scale`) and `GizmoTransformableAdapter`, skipping a component placed under another selected one (parent component, else the bone attachment the entity names, else the root of the parent entity, at any level; read through `EditorSpatialParent`), which already follows it; on the left release `CommitManipulationIfNeeded` compares the snapshots and, if something changed, executes one `EditorDelegateCommand` ("Move Entity", "Rotate Entity", "Scale Entity", or the same with "N Entities") whose undo and redo re-apply the snapshots. The entries are written once, at the release; the poses are already changed when the entry is created.

Drag maths: `Gizmo.StartDrag` chooses the plane of a translation or a scale and `GizmoDragPlane` keeps it to the release, with the axes and the position of the press. It is the usual plane of the handle while the view is far enough from its edge: 10 degrees for a plane handle, 20 degrees for an axis. Below 20 degrees an axis takes the plane that faces the camera the most, so that it follows the hand; a plane still below 10 degrees is measured tilted to 10 degrees. The line of a pixel stays at 5 degrees or more from the plane, so the object stops before the horizon ([ADR-0433](../decisions/0433-gizmo-drags-stay-in-proportion-at-grazing-angles.md), `GizmoGrazingAngleTests`).

A drag in progress is an interactive edit of the history ([ADR-0441](../decisions/0441-gizmo-drags-are-cancellable-edits.md)): `BeginManipulationIfNeeded` opens it with `EditorHistoryService.BeginInteractiveEdit` (a refusal, during a Play, moves nothing) and the commit closes it before executing its command. Cancelling it (`CancelManipulation`, or the history itself: undo, redo, another command, a suspension, a save, the start of Play) restores the local poses of the press, records nothing and closes `ViewportLeftButtonGate` until the button is released. The controller cancels it on Escape, on a selection change, when the view loses both the pointer and the keyboard (a modal window) and when the button is released while the view does not have the pointer. The gizmo controller never captures the mouse and a 2D view captures only the middle button: a drag that leaves a 2D view waits, and goes on when the pointer comes back with the button still down ([D8](../audits/retrodoc-review-world-editing.md)). `RemoteDispatcher` suspends it (poses of the press) before any command that is not read-only, so that the command does not read provisional values, then cancels it when the command is accepted and resumes it when it is refused; `history.undo` and `history.redo` are excepted and apply the rule of the history themselves.

The Delete key is read by `EditorViewportGizmoController.Update` through `EditorViewportGizmoInput.ReadDeleteKey`: a new press, with the keyboard focus on the view and no gizmo handle held with the left button, so a held key deletes once and a drag is never retargeted to the parent. In the frames that skip the gizmo update (Play, pilot, preview without a gizmo), `TrackKeyboard` keeps the last keyboard state. The controller then calls `Gizmo.RequestDeleteSelection`, which raises `DeleteSelectionEvent`; `Gizmo.Update` does not read the key. `WorldViewportPanel` turns the deletion off while a preview world is shown (`AllowDeleteSelection`), which includes the view of the entity asset editor.

Delete from the viewport (`WorldViewportPanel.DeleteEntities`) is separate from `EditorWorldOperations.DeleteEntity`, and supports several entities in one entry ([X3](../audits/retrodoc-review-world-editing.md)). It is ignored while a preview world is shown.

Shortcuts for duplicate, copy, cut and paste: `GameEditor.ExecuteDuplicate`, `ExecuteCopy`, `ExecuteCut` and `ExecutePaste` act on the cutscene or on the last active UI screen only. After a UI-screen node was selected and the world activated, Ctrl+D, Ctrl+X and Ctrl+V change the UI screen document, not the world; no shortcut copies, cuts, pastes or duplicates an entity ([D9](../audits/retrodoc-review-world-editing.md)). The entity duplicate exists in the Hierarchy menu only.

### Asset drop

`WorldViewportPanel.OnViewportDrop` calls `DropAssets` with the dragged Content Browser items; `CanDropAssets` refuses when a preview world is shown, no world is loaded, the catalog is not loaded, or no item resolves. Accepted extensions: the static model, entity and particle extensions (`IsSupportedDropExtension`). `TryResolveDroppableAsset` converts the file path to an `AssetInfo` through `AssetCatalog` (`GetByFileName` with both separators, a `Content\` prefix trim, and a full scan of `AssetCatalog.AssetInfos`).

- One `.particle` dropped while an entity is selected goes to that entity (`DropParticleAssetOnEntity`: update or add a particle system component).
- Otherwise each item creates an entity: `CreateStaticModelEntity` (a `StaticModelComponent` as root), `CreateParticleEntity`, or `CreateEntityAssetEntity` (`EntityReference.CreateFromAssetInfo`). The entities are placed from the camera target (the 2D target in a 2D view), 2.5 units apart along the right axis of the 3D orbit camera (`GetDropSpawnPosition`); in a 2D view that axis comes from the hidden 3D orbit, and the 2D units are pixels ([D25](../audits/retrodoc-review-world-editing.md)).
- One command, "Drop Asset Entity" or "Drop N Asset Entities", enters them all through `EntityWorldPlacement`; undo leaves them in reverse order and restores the previous selection.

For an `.entity` file, only the entity is kept; the reference created by `CreateFromAssetInfo` is dropped and the placement makes a reference without asset id, so the dropped instance is saved inline ([D3](../audits/retrodoc-review-world-editing.md), a question: no rule tells whether it should keep its reference).

## Memory and ownership

- `EditorSelection.Current` is a process-wide singleton (`private` constructor, static `Current`). Events are not removed by the editor.
- `EntitiesPanel` subscribes to the static `EditorProjectAuthoringService.ProjectLoaded` and never unsubscribes; the class has no `Dispose` ([review, point 7](../audits/retrodoc-review-world-editing.md)). It subscribes to `World.EntityAdded`, `EntityRemoved`, `EntitiesClear` (`WorldViewportPanel` uses `EntitiesCleared`; `World` raises both after the lists are cleared, `EntitiesClear` first) and to `Entity.NameChanged` of each entity, and unsubscribes when the world changes.
- `WorldViewportPanel` owns its render view, surface (from `RenderTargetPool`), cameras, overlay renderers, grid and axis components, the camera preview and the pilot session; `Dispose` ends the pilot, detaches the world and controller events, unsubscribes the preferences and disposes the views. It does not own an overlay that a caller sets (`SetPostUiOverlay`).
- `EditorViewportGizmoController` owns the `TransformGizmoComponent`, which it creates, adds to the game components (in its constructor) and removes and disposes in `Dispose`. `TransformGizmoComponent` keeps a dictionary of `GizmoTransformableAdapter` per `ITransformableObject`; It holds the adapters of the selected objects only: each change of the selection refills it, and the adapters of the other candidates live for the time of a click.
- A click walks the world and builds the list of what is under the pointer (`ReadObjectsUnderPointer`): allocation and work proportional to the world, per click, not per frame and not per world event. `TransformGizmoComponent.CurrentSelection` builds a new list at each read.
- The hidden-entity collector reuses its list; `GridComponent` builds its 2D vertex array once per tile size.
- `ManipulationSession` and the snapshot lists are allocated at the start and at the end of a drag.

## Threading

No threading was found in `WorldViewportPanel`, `EntitiesPanel`, `EntityDetailsPanel`, `EditorWorldOperations`, the viewport and gizmo controllers, `EditorCameraPilotSession`, `TransformGizmoComponent`, `Gizmo`, `EditorWorldEditingService` or the component editors (`rg` for `Task`, `Thread`, `lock`, `async`: no match). The remote server queues incoming calls in a `ConcurrentQueue` (`RemoteDispatcher`); the queued calls are run by `_remoteControl?.Pump()` in `GameEditor.Update`, so `EditorWorldOperations` is reached on the main thread (see [editor-remote-control.md](../editor/editor-remote-control.md)).

## Events

| Event | Raised by | Subscribers |
| --- | --- | --- |
| `EditorSelection.SelectionChanged`, `ComponentSelectionChanged`, `WorldSelectionChanged` | `EditorSelection` | `GameEditor` (`OnEditorSelectionChanged`, `OnEditorComponentSelectionChanged`, `OnEditorWorldSelectionChanged`) |
| `EntitiesPanel.SelectedEntityChanged`, `EntityDoubleClicked` | the Hierarchy | `GameEditor` (`OnEntitiesPanelSelectionChanged`; the double click calls `WorldViewportPanel.FocusEntity`) |
| `EntityDetailsPanel.SelectedComponentChanged`, `EntityVisibilityChanged` | the Inspector | `GameEditor` (selection; the visibility of the Hierarchy rows) |
| `WorldViewportPanel.SelectedEntityChanged`, `PlayRequested`, `StopRequested`, `PauseToggleRequested` | the view | `GameEditor` |
| `EditorViewportGizmoController.SelectedEntityChanged`, `DeleteEntitiesRequested`, `ActiveModeChanged`, `ActiveSpaceChanged` | the controller | `WorldViewportPanel` |
| `TransformGizmoComponent.SelectionChanged`, `DeleteSelectionEvent`, `CopyTriggered` | the gizmo component | the controller, for the first two; `CopyTriggered` has no subscriber ([D16](../audits/retrodoc-review-world-editing.md)) |
| `Gizmo.TranslateEvent`, `RotateEvent`, `ScaleEvent`, `SelectionChanged`, `DeleteSelectionEvent`, `CopyTriggered`, `GizmoModeChangedEvent`, `TransformSpaceChangedEvent` | `Gizmo` | `TransformGizmoComponent`, `EditorViewportGizmoController` |
| `World.EntityAdded`, `EntityRemoved` | the world | `WorldViewportPanel`, `EntitiesPanel` |
| `World.EntitiesClear` | the world | `EntitiesPanel` |
| `World.EntitiesCleared` | the world | `WorldViewportPanel` |
| `EditorPreferencesStore.Changed` | the preferences | `WorldViewportPanel` (`ApplyPreferences`) |

Each translate, rotate or scale event allocates a `TransformationEventArgs` (a class holding a `ValueType`, so a `Vector3` or `Matrix` is boxed) for every selected component and every frame in which the mouse moves during a drag ([D7](../audits/retrodoc-review-world-editing.md)).

## Serialization

The world file is written by `EditorEntityJsonSerializer.SaveWorld`; `EditorAssetJsonSerializer` calls it for a `World`, and `EditorProjectAuthoringService.SaveProject` calls `EditorWorldWriter.SaveWorld` for the current world (the chain between the two was not read). The format is the world format described in [world-and-entities.md](world-and-entities.md); this section lists what the editing tools change and what reaches the file.

- The list of entity references is read through the `internal` property `World.EntityReferences`.
- For each reference, the pose of the entity root is first copied into the reference (`InitialLocalTransform.CopyFrom`).
- A reference without asset id (`AssetId == Guid.Empty`) is written in full: `SaveEntity` writes the base object, the policies, `is_visible` only when false, the root component, the components, `script_class_name` and the script state. Children are not written.
- A reference with an asset id writes `asset_id`, the name of the reference and `initial_local_transform` only. Every edit made through the Hierarchy or the Inspector acts on the `Entity`, not on the reference, so for such an entity the renaming, the added components and the changed properties are not written and are lost at the next load, without a message. The sample worlds contain such references: 4 in `CasaEngine.Demos/Content/EditorWorld/EditorWorld.world` and 4 in `Projects/SampleProject/DefaultWorld.world` ([D1](../audits/retrodoc-review-world-editing.md), counted by the review with `jq`).
- World level: `script_class_name`, the script state, `space_policy`, `character_motion_fixed_step` (only when positive), the player startup settings and gameplay mode ids, `environment`, `startup_cutscene_asset_id` (when set), the demo-world flag (when set), `virtual_resolution` (when declared).
- `GameEditor.SaveCurrentProject` refuses during a Play and when no project is loaded; it writes the dirty asset documents, the game modes edited from the world inspector, then `EditorProjectAuthoringService.SaveProject(world)` and the catalog, and marks the world history saved only if the game modes were written (otherwise it logs that the world stays modified). `SaveProject` throws `InvalidOperationException` when neither the world nor the project settings (`FirstWorldLoaded`) give a file name. `SaveCurrentProject` runs the save through `TryPersistWorld`, which reports that exception, `IOException` and `UnauthorizedAccessException` in a `Save Project` box and in the log and returns `false`; the world history is then not marked saved. Other exceptions are not caught.
- The viewport state of the 2D view is a companion file, `viewport.editor.json` ([editor-2d-viewport.md](../editor/editor-2d-viewport.md)).

Parent and child positions: the gizmo reads and writes `Position`, `Orientation` and `Scale` of a `SceneComponent`, and the review of the world and entities reported that the properties did not agree with the matrices under a parent. `Position` and `Orientation` now compose like the matrices ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)); `Scale` is the drawn length of each axis, signed; a sheared shape has no exact scale.

## Asset pipeline

- The Content Browser drag gives `ContentItem`s; `AssetCatalog` resolves them to `AssetInfo` (see [Data flows, Asset drop](#asset-drop)). The resolution is written twice: `WorldViewportPanel` and `EntitiesPanel` each have `TryGetProjectRelativePath` and `NormalizeAssetPath`, and the viewport also trims a `Content\` prefix, so a file can be accepted by the viewport and refused by the Hierarchy ([X6](../audits/retrodoc-review-world-editing.md)).
- `EntityReference.CreateFromAssetInfo` loads the entity asset through `AssetContentManager` (`_editorRuntime.AssetContentManager`) and clones it.
- The pickable-icon lists and the overlays use the objects of the world, not the catalog.

## Errors

- The operations use `ArgumentNullException.ThrowIfNull` for programming errors. `AddComponent` throws `ArgumentException` for an invalid placement. `TryReparentEntity` and `TryRemoveComponent` return `false` with an error message; reparenting during undo or redo logs a warning ("Reparent of ... skipped") instead of throwing.
- While the history is suspended (a Play), `EditorHistoryService.Execute` refuses the command after a warning in the log (`RefuseWhileSuspended`). The `EditorWorldOperations` methods return `true` or nothing without checking this: the caller is not told that nothing was applied ([D22](../audits/retrodoc-review-world-editing.md)). The remote commands refuse earlier with the reason `PlayModeActive` (`EditorRemoteEditCommands`, `EditorRemoteMaterialCommands`, `EditorRemoteParticleCommands`, `EditorRemoteEntityAssetCommands`), and the "Visible in game" check box guards too (`EntityDetailsPanel`). The Hierarchy actions of `EntitiesPanel` and `EntityDetailsPanel.AddComponent` do not guard: their only visible effect is the warning in the log. The Inspector value writer and `ComponentEditorBase.CreateProperty` ask `RefuseWhileSuspended` first and return `false`.
- A Play-time or world-switch change of the selected entity world: `EntitiesPanel` clears the selection of its tree when the entity is not in the shown world.
- `Gizmo.Draw` throws `InvalidOperationException` when the view or projection is the identity ([D6](../audits/retrodoc-review-world-editing.md)), in the draw path.
- `WorldViewportPanel.EnsureRenderViewCreated` throws `InvalidOperationException` when the view manager cannot create the render view.
- A viewport state file that cannot be read is logged as a warning ([editor-2d-viewport.md](../editor/editor-2d-viewport.md)).
- An unknown `space_policy` name gives a Y up view and one warning in the log (`ViewportUpAxisResolver`).

## Extension points

- A new component editor: subclass `ComponentEditorBase` (`BuildInspector`) and add a row to the ordered table of `ComponentEditorRegistry`, before the entries it should win over.
- A new Inspector value editor: `EntityDetailsPanel.CreateInspectorRegistry` builds the `InspectorEditorRegistry` (see [editor-inspector.md](../editor/editor-inspector.md)).
- A new world operation: add a method to `EditorWorldOperations` that builds an `EditorDelegateCommand`, so the Hierarchy, the Inspector and the remote commands can share it.
- A new asset type droppable in the viewport: `IsSupportedDropExtension`, `CreateEntityForDroppedAsset` in `WorldViewportPanel`. ADR-0196 names an `IAssetDropHandler`; no such class exists in the code ([D3](../audits/retrodoc-review-world-editing.md)).
- A new editor overlay: the delegates of `OverlayViewPipeline` (`RenderGridAction`, `RenderVectorOverlayAction`, `RenderUIOverlayAction`...), installed in `WorldViewportPanel.EnsureEditorOverlays`.
- A new gizmo behaviour: `Gizmo` is a closed library with public properties for mode, space, pivot, snap values, `ConstrainToXYPlane` and `PrecisionModeEnabled`.

## Performance constraints

Hot paths here: `WorldViewportPanel.UpdateInput`, `EditorViewportGizmoController.Update`, `Gizmo.Update` and `Draw`, `EntityDetailsPanel.Update`, overlay collectors and renderers.

- `EntityDetailsPanel.Update` refreshes the visible rows each frame (`MGInspector.RefreshValues`, commented as allocation-free when nothing changed).
- `EditorViewportGizmoController.IsHoveringHandle` avoids `CurrentSelection` for that reason (comment in the code); `BeginManipulationIfNeeded` reads it at the start of each drag.
- A drag allocates per frame: a `TransformationEventArgs` and a boxed value per selected component ([D7](../audits/retrodoc-review-world-editing.md)), which AGENTS.md section 9.3 forbids on hot paths.
- The 2D grid vertices are built once; the camera and 3D grid use a fixed array per up axis (`BuildLines`).
- On the Hierarchy a rename changes the text of one row, and an addition or removal changes only its rows, with or without a filter (ADR-0595).
- The pilot closure allocation is kept out of the per-frame method (comment of `RecordGesture`).
- The GPU state: see [Update and render order](#update-and-render-order) ([D6](../audits/retrodoc-review-world-editing.md)).
- Rotation at the gizmo multiplies the mouse distance by the frame duration, so the same gesture rotates less at a higher frame rate ([D12](../audits/retrodoc-review-world-editing.md)).
- Not read: `Runtime/Overlays/` renderers, `GridComponent` beyond `DrawForView2d` and `DrawLines`, the allocations of the overlays and of the grid.

## Patterns in use

- Command pattern with delegates: `EditorDelegateCommand(description, execute, undo)` for every edit, in `EditorHistoryService`.
- Placement object: `EntityWorldPlacement` remembers where an entity enters and the flags it had at its last exit.
- Adapter: `GizmoTransformableAdapter` makes an `ITransformableObject` an `ITransformable` for `GizmoTools`.
- Ordered registry: `ComponentEditorRegistry`.
- Pure input rules extracted for tests: `EditorViewportGizmoInput`, `HiddenEntitiesViewRules`, `ViewportUpAxisResolver`, `EditorViewportViewStateSerializer`.
- Injected delegates: `OverlayViewPipeline` actions.
- Selection mirrored in three places, kept in step by a re-entrancy flag (`GameEditor._isSynchronizingSelection`) and a suppress flag (`EditorViewportGizmoController._suppressSelectionChanged`).

Duplicates listed by [the review](../audits/retrodoc-review-world-editing.md), as facts:

- X1: two lists of addable components (`EntityDetailsPanel.BuildAddableComponentTypes` and `EditorWorldOperations.CreateComponentTypeLookup`); the second is built once and can keep types of an unloaded script assembly.
- X2: dropping a `.particle` on an entity exists three times (`EntitiesPanel`, `WorldViewportPanel`, `EditorWorldOperations.DropParticleAsset`).
- X3: delete of entities exists twice (`WorldViewportPanel.DeleteEntities`, `EditorWorldOperations.DeleteEntity`).
- X4: rename exists twice (`EntityDetailsPanel.OnEntityNameChanged`, `EditorWorldOperations.RenameEntity`).
- X5: the material override of a slot is written twice (`StaticModelComponentEditor`, `EditorWorldOperations.SetMaterialOverride`).
- X6: the resolution of a dropped file to an asset is written twice (`EntitiesPanel`, `WorldViewportPanel`).
- X7: the entity tree is built by `EntitiesPanel` and by `EntityAssetHierarchyPanel`.
- X8: "compare, then a command that sets the new value and returns the old one" is written six times (`ComponentEditorBase.ApplyValueChange`, `EditorInspectorValueWriter.Write`, `EntityDetailsPanel.ApplyWorldEnvironmentChange`, `ApplyEntityPolicyChange`, `CreateWorldAssetProperty`, `EditorWorldOperations.SetProperty`).
- C1 and C2 (two Euler conversions; three unique-name rules) are candidates in the review.

## Related ADRs

- [ADR-0089](../decisions/0089-viewport-camera-navigation-follows-unreal.md): viewport camera navigation, gizmo keys and selection rules.
- [ADR-0091](../decisions/0091-editor-user-preferences-file.md): the preferences file the view follows.
- [ADR-0092](../decisions/0092-editor-remote-control-for-tools-and-ai-agents.md) and [ADR-0093](../decisions/0093-editor-remote-control-covers-assets-panels-and-automation.md): the remote control and the shared world operations.
- [ADR-0148](../decisions/0148-camera-behaviours-are-components-that-pose-a-simple-camera.md) and [ADR-0149](../decisions/0149-the-old-camera-classes-are-removed-and-their-data-is-migrated-once.md): the camera components the editor camera uses.
- [ADR-0196](../decisions/0196-backfill-drag-n-drop.md): drag and drop (status Proposed; names classes that do not exist, see [D3](../audits/retrodoc-review-world-editing.md)).
- [ADR-0248](../decisions/0248-every-way-an-entity-leaves-a-world-detaches-its-components.md), [ADR-0250](../decisions/0250-a-components-re-entry-into-a-world-is-safe-and-the-engine-enters-a-component-once.md), [ADR-0252](../decisions/0252-the-editor-enters-an-entity-before-restoring-its-flags.md): leaving and entering a world.
- [ADR-0272](../decisions/0272-the-editor-viewport-draws-hidden-entities-without-changing-them.md) and [ADR-0273](../decisions/0273-the-editor-viewport-follows-the-up-axis-of-the-worlds-space-policy.md): hidden entities and up axis.
- [ADR-0275](../decisions/0275-the-editor-viewport-scales-its-fly-speed-and-its-grid-with-the-camera-distance.md) and [ADR-0276](../decisions/0276-the-editor-viewport-shows-the-cameras-of-the-world-previews-and-pilots-the-selected-one.md): fly speed and grid scale; camera icons, preview and pilot.
- [ADR-0308](../decisions/0308-the-editor-inspector-uses-the-mgui-inspector-control.md) and [ADR-0318](../decisions/0318-inspector-open-points-of-the-adoption.md): the Inspector control and its adoption.
