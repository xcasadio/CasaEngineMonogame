# Entity asset editor

> **Status:** Implemented
> **Verified against:** `766750000`; the Character controller section against `60094b11c`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The document tab that opens a `.entity` asset: a preview viewport, a one-entity Hierarchy, the Inspector with its Add Component dialog, saving, undo, and the remote commands that edit the same panel.
> **Code:** `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs`, `CasaEngine.Editor/Controls/EntityAssetHierarchyPanel.cs`, `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenEntityAsset`, `SaveDirtyEntityAssetEditors`, `TrySaveEntityDocument`), `CasaEngine.Editor/Remote/EditorRemoteEntityAssetCommands.cs`, `CasaEngine.Editor/Runtime/EditorWorldOperations.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`

An entity asset opened here is an `Entity` read from a `.entity` file. This guide covers the document itself. Editing entities inside a world (the world Hierarchy, the details of a world entity, gizmos in the world viewport) belongs to the world editor and is not described here. For the runtime side of entities and components, see [the engine guide](../engine/world-and-entities.md).

Four limits of this tool come from [the review](../audits/retrodoc-review-world-and-entities.md) and are listed under [Limitations](#limitations): a load error is swallowed (D6), child entities are not saved (D18), the preview runs the instance that is saved (D19), and a panel can stay registered without a tab (D20).

## Objective

Open one entity asset on its own, look at it in a preview world, and change what it contains: its name, its components and their properties, its script and its visibility. The change is written back to the `.entity` file.

## Prerequisites

- A project open in the editor, with the asset in its catalog. A `.entity` file that is not catalogued still opens, with the entity's own id as asset id (`EntityAssetEditorPanel.TryLoadAsset`).
- The editor is not in Play mode: the remote commands refuse an entity asset during play (`EditorRemoteEntityAssetCommands`).
- No menu creates a `.entity` file. The only creation path found in the editor code is the remote command `entity_asset.create`, which writes an entity with a name and no component.

## Access

- Double-click a `.entity` file in the Content Browser, where it is listed with the type label `Prefab` (`ContentItem`, `ContentItemDisplay`). The open goes through `GameEditor.TryOpenEditorAsset`, whose route for the `.entity` extension is `TryOpenEntityAsset`; [asset-documents.md](asset-documents.md) describes the double-click for all asset routes.
- Start the editor with `--open-asset <relative path>` or call `asset.open` through [the remote control](editor-remote-control.md).
- One tab per asset: its panel id is `panel_entity_asset_` followed by the asset id without dashes (`EditorPanelIds.EntityAssetDocumentPrefix`). Opening an asset that already has a panel only activates it: `TryOpenEntityAsset` loads the file into the panel only when it creates the panel, so unsaved changes stay.
- The tab is added to the document group of the dock. The editor's diagnostics buffer gets `[Editor] Opened entity asset='<name>', panel='<panel id>'`.
- On open, a catalogued asset takes its name, id and file name from the asset catalog; the name stored in the file is overwritten by the catalog name.

## Interface

![The entity asset document of character_link: the preview viewport in the middle, the one-entity Hierarchy on the left, the Inspector with the component tree on the right](../images/editor/world-and-entities-entity-asset.png)

The capture shows `character_link` of `RPGDemo`, opened with `entity_asset.get`: the left dock holds the `Hierarchy` tab with one entry and the line `1 entity`; the centre shows the tab `character_link` next to `World Viewport`, with the sprite, its collision shapes and a gizmo in a 3D view; the right dock holds `Inspector` with the entity name box, the component tree (`Animated Sprite`, `Collision`, `2D Depth Sortable`) and, under it, the property area with the `Script` and `Entity` categories. In this capture the label of the name box is cut to `Entit`, and the `Script` value is cut to `CasaEng`.

The Hierarchy and the Inspector are contextual panels: when an entity document is the active document, they show this document's content (`GameEditor` registers a Hierarchy and an Inspector definition for `EditorDocumentKind.Entity`).

## Panels

| Panel | What it shows | Code |
|---|---|---|
| Document tab (title: the entity name) | A viewport on a preview world named `EntityAssetPreviewWorld`: default lights, a neutral preview environment, the loaded entity. The world updates continuously. Only the lights, cameras and particles of the entity have an icon or a helper, not the default lights. A gizmo appears on the selected scene component (or on the root component when none is selected); there is none for a selected component that is not a `SceneComponent`. A click in the viewport does not pick what is under the pointer: it selects the root entity of the asset, and only when there is no gizmo and the selected entity is a child. | `EntityAssetEditorPanel`, `PreviewWorldDriver`, `WorldViewportPanel` |
| `Hierarchy` | A tree of the loaded entity and its children, an entry per entity (its name, or `Entity` when the name is blank), and a summary line `1 entity` or `<n> entities`; `No entity loaded` when the document has none. Selecting an entry selects that entity in the document; selecting in the viewport selects the entry. Expanded entries are remembered. | `EntityAssetHierarchyPanel` |
| `Inspector` | The same details panel as for a world entity: a name box (label `Entity`), an add-component button, the component tree, then the properties of the selected component or, with none selected, the entity categories. See [editor-inspector.md](editor-inspector.md). | `EntityDetailsPanel` |

The title of the tab is the entity name, followed by ` *` while the document is modified (`GameEditor.GetEntityDocumentTitle`).

## Actions

- **Select an entity or a component.** Click an entry of the Hierarchy or of the component tree; a click in the viewport does not pick an entity (see the Document tab above). A component that does not belong to the loaded entity tree is refused.
- **Rename the entity.** Type in the name box of the Inspector. An empty name is ignored. The history entry is `Rename Entity`.
- **Add a component.** Click the add-component button, to the right of the name box (an icon; a `+` when the icon is missing). The dialog `Add Component` shows the line `Choose the type of component to add.`, a list of component type names, and the buttons `Add` and `Cancel`. The list holds the component types the editor can create, by display name, sorted alphabetically (`EntityDetailsPanel.BuildAddableComponentTypes`); the list is rebuilt at every opening. The new component is named with a unique name, and gets its place from what is selected:
  - a `SceneComponent` while a `SceneComponent` is selected becomes its child;
  - a `SceneComponent` while the entity has no root becomes the root;
  - any other case, including a `SceneComponent` when a root exists and no scene component is selected, goes into the component list of the entity.
  The history entry is `Add Component`, and the new component is selected.
- **Remove a component.** No button, menu or key does it in the editor: the only caller of the removal for an entity asset in the editor code is the remote command `entity_asset.remove_component`. The removal is refused for a `SceneComponent` that still has children. The history entry is `Remove Component`.
- **Edit a property.** Change the value of a row in the Inspector; see [Editable properties](#editable-properties).
- **Change the script.** The `Script` row of the Inspector sets the script class name of the entity (history `Change Entity Script`). A name that does not resolve shows a message under the row.
- **Save.** See [Saving](#saving).

### Remote commands

Six commands of [the remote control](editor-remote-control.md) work on the open panel of an entity asset. All refuse in Play mode. Except `entity_asset.create`, they name the asset by id or by relative file and open the asset first if it is not open (`entity_asset.get` opens it, and loading it runs the project code of its components and script in the preview world).

| Command | Effect |
|---|---|
| `entity_asset.create` | Creates `<folder>/<name>.entity`, an empty entity with no component, and adds it to the catalog. Never overwrites. Not undoable. Does not open it. |
| `entity_asset.get` | Opens the asset and reads its entity: id, name, components with their editable properties, and whether the panel is modified. |
| `entity_asset.set_property` | Sets an editable property of a component. Undoable. |
| `entity_asset.add_component` | Adds a component of a type from `component.types`. With `parent_component_id` a `SceneComponent` becomes its child; without it a `SceneComponent` becomes the root, refused if there is one; other types go in the list. Undoable. |
| `entity_asset.remove_component` | Removes a component; refused for a scene component with children. Undoable. |
| `entity_asset.save` | Saves from the open panel; `written` is false when nothing was modified. |

A command refuses when the open panel holds another file than the one named, or when another kind of panel is registered under the same id. When the file cannot be opened, the message is `'<file>' could not be opened: see logs.read.`

## Editable properties

The Inspector offers, for the entity:

| Category | Rows (labels on screen) |
|---|---|
| `Script` | `Script` |
| `Entity` | `Visible in game`, `Policy Source`, `Mobility`, `Tick Policy`, `Spatial Policy`, `Render Policy`, and the read-only `Effective runtime policy` |

`Mobility`, `Tick Policy`, `Spatial Policy` and `Render Policy` are enabled only when `Policy Source` is set to `Explicit`; the note in the category says so. `Visible in game` is the entity's `is_visible`: the file stores it only when the entity starts hidden.

For a selected component, the rows come from its own editor and from the shared property inspector; their labels, ranges and defaults are those of [editor-inspector.md](editor-inspector.md), not repeated here. Over the remote commands, the editable properties of a component are listed by `entity_asset.get` and set by `entity_asset.set_property`; the value types are numbers, booleans, strings, `[x,y,z]` vectors, `[r,g,b(,a)]` colours, GUID strings and enum names.

### Character controller

![The Inspector of a character controller: the Movement category with the movement mode Flying, the control mode and the speeds](../images/editor/world-and-entities-character-controller.png)

A `Character controller` component, in a world or in an entity asset, shows all its settings (`CharacterControllerComponentEditor`). What each one does is in [character-controller-features.md](../engine/character-controller-features.md#settings-charactercontrollersettings) and, for the flight, in [character-motion.md](../engine/character-motion.md#flying-mode).

| Category | Rows |
|---|---|
| `Movement` | `Movement Mode` (`Walking` or `Flying`), `Control Mode`, the walking speeds, gravity, the jump, slopes and steps |
| `Flying` | `Max Speed`, `Acceleration`, `Deceleration`, `Dash Exit Speed` |
| `Dash` | `Dash Speed`, `Dash Duration`, `Dash Cooldown`: for the walk and the flight |
| `Collision` | the capsule, the contact margin, the collision profile |
| `Collision Field` | how the character walks on the field of the world, with a `Heading Mode` group |
| `Properties` | the other editable properties of the component |

- Each change is one history entry, and the arrow at the end of a row gives the default back.
- A value the engine would refuse at load, such as a radius of 0 or a negative speed, is refused: the component keeps the old one and the reason is written under the row.
- The remote commands do not reach these settings: `entity.get` and `property.set` only know the properties of the component itself.

## Workflow

1. Double-click a `.entity` file in the Content Browser. The tab opens and the Hierarchy and the Inspector show the entity.
2. Select a component in the component tree of the Inspector and change a property. The tab title gets ` *`.
3. Optional: add a component with the add-component button, `Add Component`, `Add`.
4. Save with `File > Save` or `Ctrl+S`. The ` *` disappears from the tab.
5. Undo with `Edit > Undo` or `Ctrl+Z` while the document is active, if a change was wrong.

Steps 2 to 5 were exercised through the remote commands (see [Saving](#saving) and [Undo and redo](#undo-and-redo)), not with the pointer: the dialog and the menus were read from the code only.

## Shortcuts

Editor-wide shortcuts found in `GameEditor.cs`; none is specific to the entity document.

| Shortcut | Action | Code |
|---|---|---|
| `Ctrl+S` | Same save as `File > Save` | `GameEditor.cs`, the `Keys.S` branch of the shortcut handler |
| `Ctrl+Z` | Undo | `Keys.Z` branch, `ExecuteUndo` |
| `Ctrl+Y`, `Ctrl+Shift+Z` | Redo | `ExecuteRedo` |

## Saving

- `File > Save` (and `Ctrl+S`) is `SaveCurrentProject`. It refuses in Play mode (a warning in the log) and without a loaded project, then saves every modified document, among them every entity panel (`SaveDirtyEntityAssetEditors`), then the project and the world. There is no save button on the entity tab and no per-document save item.
- For each entity panel, `TrySaveEntityDocument` writes only when the document is modified; an unmodified document is reported saved without a write. The write is `EditorAssetWriterService.SaveAsset` of the loaded entity at its relative path. After a successful write the history context is marked saved, the title loses ` *` and the log gets `Entity asset saved: <relative path>`. A failed write logs the exception and shows a warning.
- The file is rewritten from the loaded entity (`EditorEntityJsonSerializer.SaveEntity`): `id`, `name`, the entity policies, `is_visible` (only when hidden), `root_component`, `components`, `script_class_name` and the script state. Keys the loader does not read are not kept; see [Limitations](#limitations).
- Closing the tab of a modified entity asks `Save changes to '<name>' before closing?` with `Save`, `Don't Save` and `Cancel`; quitting the editor or opening another project asks the same for every modified document ([editor-message-boxes.md](editor-message-boxes.md)).
- Checked on a copy of `RPGDemo`: after `entity_asset.set_property` and an added component, `entity_asset.save` answered `written: true`; the file on disk then differed from the original by the edited value, the new component, the policy keys that `SaveEntity` always writes, the added `script` key and the missing `flow_graph` key (see [Limitations](#limitations)).

## Undo and redo

Each entity document has its own history, of kind `Entity`, whose id is the panel id. `Ctrl+Z`, `Ctrl+Y` and the `Edit` menu act on the history of the active document ([editor-history.md](editor-history.md)). Entries seen in the code: `Add Component`, `Remove Component`, `Rename Entity`, and one entry per property edit. The remote command `history.undo` with `context` set to the asset id acts on the same stack.

Checked through the remote control: `entity_asset.set_property` on `SortingLayer` of the `2D Depth Sortable` component made the panel `modified` and put ` *` on the tab title; `history.undo` answered with the description `Edit 2D Depth Sortable SortingLayer` and the panel was no longer modified; `history.redo` replayed it. A removed component came back with `history.undo`. Opening the asset, selecting, and creating the asset are not undoable.

## Limitations

- A `.entity` file that cannot be loaded does not open and nothing tells why. `EntityAssetEditorPanel.TryLoadAsset` catches every exception and returns false; `TryOpenEntityAsset` returns false without a message. The remote message says `see logs.read`, but no entry is written on this path: on a copy of `RPGDemo` with a file holding `{ not json`, `asset.open` answered that message and `logs.read` held no entry about the failure. This is defect D6 of [the review](../audits/retrodoc-review-world-and-entities.md).
- Child entities are shown by the Hierarchy but never saved or loaded: `SaveEntity` writes no children and no `IsEnabled`, and a loaded `.entity` has no children. D18 of [the review](../audits/retrodoc-review-world-and-entities.md).
- The preview world updates the same entity instance that is saved: the entity of the asset is added to the preview world and updated every frame. A component that changes its serialized state when it enters a world or updates can write that state into the file. D19 of [the review](../audits/retrodoc-review-world-and-entities.md); not observed.
- If the tab cannot be created, `TryOpenEntityAsset` returns false after registering the panel, and the panel stays registered with its entity and preview world; `File > Save` still visits it. D20 of [the review](../audits/retrodoc-review-world-and-entities.md).
- A `SceneComponent` added from the dialog while a root exists and no scene component is selected goes into the entity's component list. The list is not the scene tree: the engine does not draw a non-primitive `SceneComponent` that is only in the list. D10 of [the review](../audits/retrodoc-review-world-and-entities.md).
- The world scale read by the gizmo and by `Scale` of a component is the drawn length of each axis; a child turned under a parent with a non-uniform scale can have its axes sheared, which three numbers do not describe ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)). The preview gizmo reads it.
- Saving drops a key of the file that no code reads: the original `Entities/character_link.entity` of `RPGDemo` holds a `flow_graph` key, which is absent after a save, and `rg "flow_graph"` finds it in no C# file of `CasaEngine`, `CasaEngine.EditorServices` or `CasaEngine.Editor`. D21 of [the review](../audits/retrodoc-review-world-and-entities.md).
- There is no way in the editor to remove a component, and no Reload for an entity document: `EntityAssetEditorPanel.ReloadFromDisk` exists and has no caller (D22 of [the review](../audits/retrodoc-review-world-and-entities.md)). A file changed outside the editor is not read again while the tab is open.
- No menu or button creates an entity asset (see [Prerequisites](#prerequisites)).
- Not verified with the pointer: the double-click open, the `Add Component` dialog, `Ctrl+S`, `Ctrl+Z`, the questions on close and quit, and the viewport gizmo. They come from the code; the checks above went through the remote control.

## Screenshots

| File | Shows |
|---|---|
| [world-and-entities-entity-asset.png](../images/editor/world-and-entities-entity-asset.png) | The entity asset document of `character_link`, in a temporary copy of `RPGDemo`: the tab, the Hierarchy with `1 entity`, the Inspector with its component tree. Replaying the row of `docs/images/README.md` takes it again. |
| [world-and-entities-character-controller.png](../images/editor/world-and-entities-character-controller.png) | The Inspector on the character controller of `player`, in a temporary copy of `WalkMeshSample` set to `Flying`. |

Not taken: the `Add Component` dialog, which the remote control does not reach (manual screenshot to take).

## Links

- [Entity asset guide of the engine](../engine/world-and-entities.md) and [architecture of the system](../architecture/world-and-entities.md)
- [editor-inspector.md](editor-inspector.md), [editor-history.md](editor-history.md), [editor-remote-control.md](editor-remote-control.md), [asset-documents.md](asset-documents.md), [editor-message-boxes.md](editor-message-boxes.md)
- Decisions: [ADR-0145](../decisions/0145-editor-remote-control-edits-entity-assets.md) (remote commands on entity assets), [ADR-0143](../decisions/0143-every-modified-document-asks-before-its-changes-are-lost.md) (the question before changes are lost), [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md) (the standard viewport)
- [Review of the world-and-entities system](../audits/retrodoc-review-world-and-entities.md)
