# Models editor

> **Status:** Implemented
> **Verified against:** `b254d97dd`; the undo of a material change against `00311ce71` + this change (tests, not tried in the editor); the refusal of a component under a generated Sub Mesh against `96cb93a06` + this change (tests, not tried in the editor)
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The "Static model" document of the editor: how a `.staticModel` opens with a 3D preview in a document tab and a "Meshes" inspector, how the material of each mesh or sub-mesh is set, saved, reloaded and undone, and what the other model assets (`.model`, `.glb`, `.gltf`) get in the editor.
> **Code:** `CasaEngine.Editor/Controls/StaticModelAssetDocumentPanel.cs`, `CasaEngine.Editor/Controls/ModelPreviewViewport.cs`, `CasaEngine.Editor/Controls/GltfModelPreview.cs`, `CasaEngine.Editor/Controls/ComponentEditors/StaticModelComponentEditor.cs`, `CasaEngine.Editor/Controls/ComponentEditors/StaticModelSubMeshComponentEditor.cs`, `CasaEngine.EditorServices/StaticModels/StaticModelAssetDocument.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenStaticModelAsset`)

The model concepts (static model, sub-mesh, material slot, skinned mesh) are in [the engine guide](../engine/models.md). The import of a model file is in [the assets editor guide](assets-editor.md). The editing of the clips of a skinned mesh is in [the skeletal animation editor guide](skeletal-animation-editor.md).

## Objective

The "Static model" document shows a `.staticModel` asset in a 3D view and lets you choose, for each mesh and each sub-mesh, the material asset that is drawn. It does not change the geometry: vertices, indices, nodes and the other keys of the file are saved as they were read.

## Prerequisites

- A project open in the editor, with the asset in its folder. The document opens from the full path of the file; the preview needs the editor runtime. Without it, the panel shows "The 3D preview needs the editor runtime, which is not available." in place of the view.
- To pick a material, the project catalogue must list at least one `material` asset.
- A `.staticModel` is made by the import of a model file (see [the assets editor guide](assets-editor.md)); the editor has no command that creates an empty one.

## Access

- Double-click a `.staticModel` file in the Content Browser (`ContentBrowserPanel.FileOpened` raises `TryOpenEditorAsset`, which routes the extension `.staticModel` to `TryOpenStaticModelAsset`).
- Start the editor with `--open-asset <relative path>` (for example `--open-asset Models/box.staticModel`).
- The remote command `asset.open` does not open a `.staticModel` (its list is material, particle, UI screen, sound and entity assets, see [the remote control guide](editor-remote-control.md)).

There is one panel per file. Opening a file that is already open brings its tab to the front and keeps the unsaved changes: the open document is not replaced by the file (`LoadAsset` is called only for a new panel). The tab title is the file name without its extension, followed by ` *` while the document has unsaved changes. A file that cannot be read is not opened, and the reason is written as a warning in the log.

### Automation

Two start-up options of the editor (`CasaEngine.Editor/EditorAutomationOptions.cs`) work on a document opened by `--open-asset`:

- `--set-static-model-material <mesh index>=<material id>` assigns the material of a mesh of the opened `.staticModel`, saves it, and reports in the diagnostics the id read back from the saved file (`GameEditor.TryApplyAutomationStaticModelEdit`); the file is restored byte for byte at the end of the run (`RestoreAutomationEditedFilesIfNeeded`), so the option checks the save path and does not change the project. It is also listed in [the asset documents guide](asset-documents.md).
- `--document-undo-smoke` edits the opened document (a static model among others), undoes, redoes, reloads and closes it, and reports each step in the diagnostics.

Neither option was launched for this document.

## Interface

The document is spread over three places (ADR-0307: [a viewable asset opens in the standard viewport with its details in the inspector](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md)):

- A document tab, named after the file, that holds the 3D view of the model.
- The **Inspector** panel, which shows the details of the document: the name of the model in bold, the path of the file relative to the project (for example `Models\box.staticModel`), a status line, the buttons **Save** and **Reload**, then a search box and the property list.
- The **Hierarchy** panel, which says "No hierarchy is available for the active editor." while this document is active.

An empty document shows "No static model asset loaded.".

## Panels

| Panel | What it shows for this document |
| --- | --- |
| Document tab (file name) | The preview world in the standard viewport (`WorldViewportPanel` with the preview world of `ModelPreviewViewport`). A click on the model selects it (`EnablePreviewSelection`); the model cannot be moved (`EnablePreviewGizmo` is off). The model is framed when the document opens. The lights of the preview have no icon and no helper. |
| Inspector | The header, the status line, **Save**, **Reload**, the search box and the "Meshes" category. A mesh with morph targets shows their number (**Morph shapes**), and a model with morph clips has a "Morph clips" category that lists them with their duration; both are read-only, and the preview shows the base shape. |
| Hierarchy | Empty, with a message (see above). |

The model is scaled and centred so that its largest side is 2 units long. A mesh that has no material asset is drawn with a neutral grey material called "Preview Neutral" (diffuse colour 205, 205, 212), under a fixed neutral lighting rig.

## Actions

| Action | What it does |
| --- | --- |
| **Save** (button) | Writes the `.staticModel` file (`EditorAssetWriterService.SaveAsset`, source `StaticModelEditorPanel`) and clears the modified state. Status: `Saved <path>`; on a failure `Cannot save <path>: <message>`. |
| **Reload** (button) | Reads the file again, replaces the document, clears the undo history of the document. Status: `Reloaded <path>`. |
| Set or reset a material | See "Editable properties". |
| Close the tab | If the document is modified, the editor asks "Save changes to '<name>' before closing?" (title "Close Static Model"); see "Saving". Closing releases the vertex and index buffers of the preview. |

## Editable properties

The inspector has a single category, **Meshes**. When the model has no mesh it shows "This model has no mesh.".

For each mesh a group named `Mesh <index>  <name>` (or `Mesh <index>` when the mesh has no name) holds:

| Label | Editable | Meaning |
| --- | --- | --- |
| Vertices | no | Number of vertices of the mesh. |
| Indices | no | Number of indices of the mesh. |
| Material | yes | The material asset of the mesh (`material_asset_id`). An asset selector limited to the catalogued `material` assets. The default, and the target of the reset, is no material (an empty id). |

A mesh that has sub-meshes also has one group per sub-mesh, named `Sub-mesh <index>  <slot name>` (or `Sub-mesh <index>`), with the read-only **Primitives** (the primitive count) and its own editable **Material**.

The search box filters the property list. Setting a material never changes the geometry. If the material cannot be set (the asset cannot be applied), the status line reads `Cannot set the material: <reason>`.

In the world editor, the `Static Model` component of an entity has its own inspector: the category **Model** (the property **Model Asset**), and the category **Materials** (collapsed by default) with one group per slot, an **Override** picker (limited to material assets; a cleared picker removes the override) and a **Material** summary (`Default: <material>` or `Override: <material> | Default: <material>`). Overrides stored for slots that no longer exist are listed under the groups ("Stored overrides without a matching slot are kept for reimport compatibility: ..."). A `Sub Mesh` component shows **Mesh** (read-only) and a **Materials** category with the same groups as the parent, for the slots of its own mesh only: an **Override** picker, with its reset to the material of the model, and the **Material** summary. A choice made there is kept by the parent `Static Model` component and is one entry of the world history, refused while the game runs ([ADR-0538](../decisions/0538-a-sub-mesh-sets-the-material-its-model-keeps.md)). Undo of a material change or reset, from the Inspector or from the remote command `component.material_override`, gives back the override as it was, the `material_instance` settings written in the file included; redo applies the change again. An override made of settings only, without a material, is removed by `component.material_override` without `material`; the Inspector offers no reset for it, since its picker already shows the material of the model. Two nodes of the model that draw the same mesh share its slots, so a choice on one applies to both. The fallback texture, the material index of the imported file and the sub-material count are not shown; they stay in the `.staticModel`. A `Sub Mesh` that was not generated by a model says its material cannot be chosen. When a model is reimported, the component tree and the Inspector of the entity that uses it are built again, in the world and in the entity editor: the selection goes to the `Sub Mesh` of the same name, else to the `Static Model`. A `Skinned Mesh` component has no dedicated inspector: it uses the transform editor (the transform, then a generic "Properties" section). These component inspectors belong to the world editor guide ([world-and-entities-editor.md](world-and-entities-editor.md)); they are cited here because they edit the same slots.

The `Sub Mesh` components under a `Static Model` are built from its model and are not saved, so no component can be added under them (Inspector or remote control): add it to the `Static Model` ([editor-message-boxes.md](editor-message-boxes.md)).

## Workflow

1. Double-click `Models/box.staticModel` in the Content Browser. A tab named `box` opens, and the Inspector shows `Models\box.staticModel`.
2. In the Inspector, open **Meshes**, then `Mesh 0  Mesh`. The counts of vertices and indices are shown (24 and 36 for this file).
3. Pick a catalogued material in **Material**. The status line reads `Mesh 0 material = <name (id)> (not saved)`, the preview redraws, and the tab title gets ` *`.
4. Press **Save**. The status line reads `Saved <path>`.
5. To go back to the file as saved, press **Reload**.

Steps 3 to 5 were read from the code and covered by the tests of the panel; they were not performed by hand in the editor (see Limitations).

## Shortcuts

The panel binds no key of its own. The shortcuts of the editor shell apply while the document is active (`GameEditor.cs`, keyboard handling in the update loop). The model is selected by a click in the view (`EnablePreviewSelection`), and the view then handles the frame key of the standard viewport, described in [the viewport camera controls](viewport-camera-controls.md).

| Shortcut | Effect |
| --- | --- |
| Ctrl+Z | Undo (`ExecuteUndo`). |
| Ctrl+Shift+Z or Ctrl+Y | Redo (`ExecuteRedo`). |
| Ctrl+S | Save the project, which writes every modified document, this one included (`SaveCurrentProject`, then `SaveDirtyStaticModelDocuments`). |
| F (the key at the QWERTY position of F, view focused, Ctrl not held, right button up) | Frame the selected model again (`ViewportCameraNavigation.ReadKeys` reports `FocusPressed`, `EditorViewportCameraController` passes it unless the view is not focused, and `WorldViewportPanel` frames the selected entity). It does nothing before the model is selected. |

## Saving

- **Save** writes only this document. The geometry is saved as it was read; only `material_asset_id` of the meshes and sub-meshes can differ.
- File > Save and Ctrl+S save the project and, with it, every modified static model document (`SaveDirtyStaticModelDocuments`); an unmodified document is not written (`TrySaveStaticModelDocument`).
- Closing a modified document asks "Save changes to '<name>' before closing?" with Save, Don't Save and Cancel. Quitting the editor or opening another project lists every modified document, this one as `Static Model: <name>`, and asks to save them first.
- A save marks the document as unmodified and removes ` *` from the tab title.

## Undo and redo

A material change is one entry in the history of the document (`DocumentInspectorHistory`, context kind `StaticModel`). The label of the entry is `Material of mesh <mesh index>`, also for a sub-mesh. Edit > Undo and Edit > Redo, and the shortcuts above, act on the history of the active document. **Reload** clears the history; **Save** marks it as saved (`DocumentInspectorHistory.MarkSaved`).

The remote command `history.undo` does not take a static model context (its contexts are the world and the material, particle, UI screen and entity assets); the undo of this document was not run through it.

## Limitations

- Only the material of a mesh or sub-mesh is editable. The geometry, the nodes, the tangents and the vertex colours are not.
- There is no way to create, rename, import or reimport a model from the document; see [the assets editor guide](assets-editor.md). A model is reimported from the Content Browser; an open model document shows the new geometry unless it has unsaved changes.
- A `.model` file (a skinned mesh) has no document: double-clicking it opens no editing panel. A `.glb` or `.gltf` file opens in a read-only preview that draws the model as the game does ([ADR-0290](../decisions/0290-the-gltf-preview-draws-the-model-the-runtime-loads.md)). That preview inherits the limits of the skinned renderer: the base colour factor and the maps of a glTF material are not drawn (D10, see [the review](../audits/retrodoc-review-models.md)).
- The vertex and index buffers of the model are not released by `StaticModel.Dispose`; the panel releases them itself when the document closes (D5, see [the review](../audits/retrodoc-review-models.md)).
- Two start-up options of the editor reach this document (see Automation): `--set-static-model-material` and `--document-undo-smoke`. They exist in the code and were not launched for this document. The material picker and the close question have no automation. All of these were read from the code. `manual check missing`.
- The label `Material of mesh <index>` is the one of a sub-mesh change too: it names the mesh and not the sub-mesh.

## Screenshots

![The Static model document open on Models/box.staticModel](../images/editor/models-static-model-document.png)

![The Inspector of the Sub Mesh of an entity: the Mesh row, and in Materials its slot with the Override picker and the Material line](../images/editor/models-sub-mesh-material.png)

The capture shows the editor window with the tab `box` next to `World Viewport`; in the Inspector the model name, the path `Models\box.staticModel`, the buttons Save and Reload, the search box, and the category Meshes with `Mesh 0  Mesh` open (Vertices 24, Indices 36, Material None); in the view a lit grey cube on the grid. The Hierarchy panel shows the message that no hierarchy is available. The capture was taken on a temporary copy of `Projects/WalkMeshSample`.

Not captured: the document with a material set, the material picker open, and the "Save changes before closing" question. The picker and the question have no automation; the option `--set-static-model-material` sets and saves a material, then restores the file at the end of the run (see Automation), but it was not launched for this document.

## Links

- [Models engine guide](../engine/models.md)
- [Models architecture](../architecture/models.md)
- [Assets editor guide](assets-editor.md) (import of a model file)
- [Skeletal animation editor guide](skeletal-animation-editor.md)
- [World and entities editor guide](world-and-entities-editor.md)
- [Editor remote control](editor-remote-control.md)
- [Review of the models system](../audits/retrodoc-review-models.md)
- ADR-0307: [a viewable asset opens in the standard viewport](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md)
