# Materials editor

> **Status:** Implemented
> **Verified against:** `de39d5746`; the texture holds of the material preview against `0db646e96` with the change that releases them; the reports of a missing reference and of an unreadable material (D4) against `c1abd55e7` + this change; the reload of the cached models, the view worlds and the sleeping worlds against `de27566ca` + the change that adds it (tests, not tried in the editor); the shape list against the change that adds it (build; in the editor: the list is shown, another shape was picked in the graph preview only); the materials of a project type against the change that adds them (tests; in the editor on a copy of `MaterialGraphSample`, 2027-01-02: parameter rows, animated preview, a parameter added to the file)
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The document of a `.material` asset: a lit preview of the material on a sphere, and an Inspector that lists the properties of the material definition and edits them with undo, redo and save. Also how a material is set on the slot of a static model component, and the `material.*` remote commands.
> **Code:** `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/MaterialPreviewViewport.cs`, `CasaEngine.Editor/Controls/MaterialHierarchyPanel.cs`, `CasaEngine.Editor/Controls/MaterialInspectorView.cs`, `CasaEngine.Editor/Inspector/MaterialInspectorProperties.cs`, `CasaEngine.EditorServices/Materials/MaterialDefinitionEditorRegistry.cs`, `CasaEngine.Editor/Controls/ComponentEditors/StaticModelComponentEditor.cs`, `CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenMaterialAsset`, `TrySaveMaterialDocument`, `OnEditorAssetSaved`), `CasaEngine.Editor/GameEditor.Remote.cs`

## Objective

Edit one material asset without leaving the editor. A material is a [definition](../engine/materials-workflow.md) (Lit Diffuse, Unlit Texture or Lit PBR) plus the values the asset sets for the properties of that definition. The tool shows the material on a sphere lit by a small light rig, lists the properties of the definition grouped in sections, and writes only the values you set. How the engine compiles and draws a material is in the [engine guide](../engine/materials-and-shaders.md), the [materials workflow](../engine/materials-workflow.md) and the [sources of truth](../engine/materials-sources-of-truth.md); this guide covers the editor side.

## Prerequisites

- A project is open in the editor.
- A `.material` file of the project. The file must hold `definition_id` and every key of its `properties` object must be a property of that definition; otherwise the editor does not open it (see "Limitations").
- Saving needs a loaded project and no running Play session (`GameEditor.SaveCurrentProject`).
- There is no "New Material" command on a folder. A material of a project type is created from its `.matdef` file (see "Materials of a project type"). Another `.material` comes from the import of a model (`EditorAssetImportService` writes one per imported material), from a texture dropped on a model part (see [world-editing.md](world-editing.md)), from a copy of an existing file, or from the remote command `material.create` (see "Actions").

## Access

- Content Browser: double-click a `.material` file, or use its Open action. Both raise the file-opened event; `GameEditor.TryOpenEditorAsset` routes the `.material` extension to `TryOpenMaterialAsset` (`ContentBrowserPanel.OnOpenItemRequested`, `GameEditor.OnContentBrowserFileOpened`).
- Remote control: `asset.open` and `material.get` open the same document (see "Actions"). Start-up options `--open-asset` and `--set-material-property` also exist; they are described in [editor-remote-control.md](editor-remote-control.md).

Opening a material that is already open activates its tab. The file is read again but the result is dropped, so unsaved changes stay (`TryOpenMaterialAsset` loads the file into the panel only when it creates the panel). The remote `asset.open` does the same without reading the file (`GameEditor.Remote.cs`, `OpenAsset`).

If the file cannot be read, nothing opens and the log says the file and the cause.

## Interface

The material opens as a document tab in the central dock group, titled with the name of the asset and followed by ` *` when the document is modified (`GameEditor.GetMaterialDocumentTitle`). The Hierarchy, Toolbox and Inspector tabs of the shell follow the active document.

- Central tab: a world viewport on a preview world. It shows one sphere on a grey background, with the viewport's own overlay lines and arrows drawn over it.
- Right side, **Inspector** tab: three lines of text, then the property inspector. The first line is the name of the material in bold. The second is `Definition: <definition name>`, followed by ` | Parent: <parent name>` when the material has a parent, or ` | Parent: unresolved` when the parent cannot be read. The third is the status line: `Asset: <path>` when the document is loaded or back at its saved state, `Modified <path>` after an edit, `Saved <path>` after a save, and `Failed to update '<property display name>': <reason>` when an edit throws (`MaterialAssetInspectorPanel`; see also "Saving"). Under them, a **Search** box and the sections of the definition. Each section is a collapsible category (**Surface**, **Normals**, **PBR**, **Emission**).
- Left side, **Hierarchy** tab: the name of the material, `Asset: <path>`, and "Materials do not expose a hierarchy tree. Use Inspector to edit the active material.".
- Left side, **Toolbox** tab: "No contextual tools are available for the active editor.".

![The unlit material player-material: the Inspector with its Surface section on the right, a yellow sphere in the preview in the middle](../images/editor/materials-and-shaders-unlit-material.png)

## Panels

| Panel | What it shows for a material | Code |
|---|---|---|
| Document tab (material name) | The preview world with the sphere. | `GameEditor.GetOrCreateMaterialViewportPanel`, `MaterialPreviewViewport` |
| Inspector | Name, definition, status line, search box, property sections. Without an active material it reads "No material selected.". The panel itself, before a material is loaded, reads "Material Inspector", "No material loaded." and "Open a .material asset from the Content Browser.". | `MaterialInspectorView`, `MaterialAssetInspectorPanel.CreateContent` |
| Hierarchy | The text above. | `MaterialHierarchyPanel` |
| Toolbox | The text above. | `GameEditor.GetOrCreateToolboxContent` |

### The preview

The preview world is named `MaterialPreviewWorld` and holds one entity, `MaterialPreviewEntity`, with a sphere, and three lights from `PreviewWorldLightRig.AddDefaultLights`: a directional light, a point light and a spot light, called `PreviewDirectionalLight`, `PreviewPointLight` and `PreviewSpotLight` in the log. The view draws no icon and no helper for them. The background is a solid dark grey with no environment (`PreviewEnvironmentFactory.CreateNeutralPreview`, called by `GameEditor.GetOrCreateMaterialViewportPanel` with a dim grey). The preview has its own physics world, so it does not touch the physics of the edited world ([ADR-0211](../decisions/0211-backfill-material-preview-physics-isolation.md); the automation snapshot of the panel reports it).

The preview is rebuilt from the material asset in memory, not from the file: a change in the Inspector shows at once, before any save (`MaterialPreviewViewport.RefreshMaterialAsset`, called by `MaterialAssetInspectorPanel.RefreshEditedProperty`). It opens on a sphere; the list in the Inspector, under the status line, changes it to a cube or a plane (`MaterialPreviewViewport.CreateShapeSelector`). The choice is not saved.

If the material cannot be compiled, the sphere takes the "missing material" fallback, the exception goes to the log, and the reason is kept in the panel's automation snapshot only: no message appears on screen (`MaterialPreviewViewport.RefreshMaterial`).

![The lit PBR material DemoPbr after an edit: the tab shows an asterisk, the status line reads "Modified", a dark brown sphere with one highlight, and the three sections Surface, Normals and PBR in the Inspector](../images/editor/materials-and-shaders-pbr-modified.png)

In the capture the bold label of a row that the material overrides reads `[b]Base Color Fa` or `[b]Metallic[/b]`: the markup is shown as text (see "Limitations").

## Actions

| Action | Where | Effect |
|---|---|---|
| Edit a value | A row of the Inspector | Sets the value in the material asset; the row's label is the property's display name. One history entry. |
| Reset button | End of a row whose value the material sets itself | Removes the value from the material. The row then shows the value of the parent material when a parent sets it, else the default of the definition. One history entry. |
| Pick a texture | The browse button of a texture row | Opens the `Select Asset` window: the catalogued assets of the kind the property asks for, narrowed by a filter, with **Select** and **Cancel** (`AssetSelector`); see [editor-inspector.md](editor-inspector.md), "The asset picker". |
| Search | The **Search** box | The search box of the Inspector control, described in [editor-inspector.md](editor-inspector.md). |
| Collapse a section | The arrow of a section | The folding of the Inspector control, see the same document. |

A row shows its value even when the material does not set it: the value comes from the parent material, else from the definition. The tooltip of a label says which one: "Inherited from <parent> unless overridden." or "Definition default unless overridden.", after the description of the property (`MaterialAssetInspectorPanel.BuildPropertyToolTip`).

There is no way in the Inspector to set a texture row back to "None" except the reset button, and the picker has no empty entry.

### Remote commands

The `material.*` commands of [editor-remote-control.md](editor-remote-control.md) act on the same panel (`EditorRemoteMaterialCommands`, `GameEditor.Remote.cs`). An asset is named by its catalog id or its project-relative file. All of them but `material.get` are refused while a Play session runs (`play_mode_active`).

| Command | Does |
|---|---|
| `material.create` | Creates `<folder>/<name>.material` from a definition (default `lit-diffuse`; others: `unlit-texture`, `lit-pbr`) with no property set, adds it to the catalog and saves the catalog. Never overwrites a file nor reuses a catalogued name. Does not open it. `definition` also takes the asset id or the project file of a `.matdef`. |
| `material.get` | Opens the material in its panel, then lists each property of the definition: `key`, `display_name`, `type` (the number of `MaterialPropertyType`: 0 Float, 1 Integer, 2 Boolean, 3 Color, 4 Vector2, 5 Vector3, 6 Vector4, 7 Texture, 8 Enum, 9 String), `value` as text, `is_local` (the material sets it), `min_value`, `max_value` and `options`. Opening the panel changes the interface although the command is declared read-only (see "Limitations", D13). |
| `material.set_property` | Sets one property through the panel history, as an edit in the Inspector does. The value is checked first: finite numbers inside the bounds of the definition, an enum value among the options, a catalogued texture (a `.dds` for the reflection cube map), text of 4096 characters at most. |
| `material.save` | Saves one open material (see "Saving"). |
| `component.material_override` | Sets, or clears with `null`, the material of a slot of a static model component. See "Editable properties". |

Replayed on the copy: `material.set_property` with `metallic` 1.5 answered `'metallic' must be within [0, 1].`; an unknown property answered `Property 'nope' not found.`; `base_color` with `"abc"` answered `Unable to parse 'abc' for property 'base_color'.` All three refused with the reason `invalid_argument`.

## Materials of a project type

A `.matdef` file declares a material type ([material-definitions.md](../engine/material-definitions.md)). The file must be in the asset catalog.

- **Create Material**, on a `.matdef` file of the Content Browser, writes a `.material` of that type next to it and opens it. It never writes over a file, and it can be undone. For a `Transparent` or `Additive` surface, `cast_shadows` is written as `false`.
- The Inspector shows one section, **Parameters**, with the settings in the order of the file, their names and their bounds. Edits, resets, undo and save work as for the other materials.
- The states the type fixes (`surface`, `two_sided`) are written after the name of the definition, as **Set by the type**; they are changed in the file.
- In the preview, the time of the material advances, so an animated effect moves.
- A `.matdef` saved while the project is open is read again: the rows and the views follow ([material-hot-reload-flow.md](../engine/material-hot-reload-flow.md)).

## Editable properties

The Inspector lists the properties of the definition of the material, in the order of the definition, in four sections. A property goes to a section by a rule on its key, tried in this order: contains `uv` is UV; contains `normal`, `tangent` or `height` is Normals; contains `emissive`, `ambient` or `emission` is Emission; contains `alpha` or `opacity` is Surface; contains `specular`, `roughness`, `metal`, `reflection` or `occlusion` is PBR; any other key goes by the group of its definition (Surface and Textures to Surface, Lighting to PBR, Rendering and Advanced to Advanced) (`MaterialDefinitionEditorRegistry.GetCategory`). A section with no property is not shown. The sections UV and Advanced exist in the code, but no built-in definition puts a property in them.

A texture row is an asset selector filtered by the kind of the property; a colour row is a colour field with a hex value; a number with both a minimum and a maximum is a slider with the step of the definition; a number with at most one bound is a text field (`MaterialAssetInspectorPanel.AddProperty`, `MaterialDefinitionEditorRegistry.GetEditorControlHint`). The bounds and the step come from the definition. What the control does with a typed value outside the bounds is described in [editor-inspector.md](editor-inspector.md); the remote command refuses it.

A new material has no property set: every row shows the default of its column below. The reset button of a row returns to the parent value or to that default.

### Unlit Texture

| Row label | Section | Control | Range | Default |
|---|---|---|---|---|
| Base Color | Surface | Texture (`texture`) | | None |
| Tint Color | Surface | Colour | | white |
| Alpha | Surface | Slider, step 0.01 | 0 to 1 | 1 |
| Alpha Cutoff | Surface | Slider, step 0.01 | 0 to 1 | 0.5 |

### Lit Diffuse

| Row label | Section | Control | Range | Default |
|---|---|---|---|---|
| Base Color | Surface | Texture (`texture`) | | None |
| Diffuse Color | Surface | Colour | | white |
| Alpha Cutoff | Surface | Slider, step 0.01 | 0 to 1 | 0.5 |
| Detail Texture | Surface | Texture (`texture`) | | None |
| Detail Tiling | Surface | Number | 0 and above | 1 |
| Normal Map | Normals | Texture (`texture`) | | None |
| Reflection Cubemap | PBR | Texture (`dds`) | | None |
| Specular Color | PBR | Colour (three components) | | 0.5, 0.5, 0.5 |
| Specular Power | PBR | Slider, step 1 | 0 to 128 | 16 |
| Scene Reflection Cube | PBR | Check box | | off |
| Reflection Add Amount | PBR | Slider, step 0.01 | 0 to 2 | 1 |
| Reflection Multiply Base | PBR | Slider, step 0.01 | 0 to 2 | 1 |
| Reflection Multiply Factor | PBR | Slider, step 0.01 | 0 to 2 | 0 |
| Ambient Color | Emission | Colour (three components) | | 0, 0, 0 |
| Emissive Color | Emission | Colour (three components) | | 0, 0, 0 |

### Lit PBR

| Row label | Section | Control | Range | Default |
|---|---|---|---|---|
| Base Color | Surface | Texture (`texture`) | | None |
| Detail Texture | Surface | Texture (`texture`) | | None |
| Detail Tiling | Surface | Number | 0 and above | 1 |
| Base Color Factor | Surface | Colour | | white |
| Alpha Cutoff | Surface | Slider, step 0.01 | 0 to 1 | 0.5 |
| Normal Map | Normals | Texture (`texture`) | | None |
| Normal Scale | Normals | Number | 0 and above | 1 |
| Metallic Roughness | PBR | Texture (`texture`) | | None |
| Occlusion | PBR | Texture (`texture`) | | None |
| Metallic | PBR | Slider, step 0.01 | 0 to 1 | 0 |
| Roughness | PBR | Slider, step 0.01 | 0 to 1 | 0.5 |
| Occlusion Strength | PBR | Slider, step 0.01 | 0 to 1 | 1 |
| Clear Coat | PBR | Slider, step 0.01 | 0 to 1 | 0 |
| Clear Coat Roughness | PBR | Slider, step 0.01 | 0 to 1 | 0.1 |
| Emissive | Emission | Texture (`texture`) | | None |
| Emissive Color | Emission | Colour (three components) | | 0, 0, 0 |
| Emissive Shadow Factor | Emission | Slider, step 0.01 | 0 to 1 | 0 |
| Ambient Color | Emission | Colour (three components) | | 0, 0, 0 |

The names, ranges and defaults come from `BuiltInMaterialDefinitions`; the sections follow from the rule above. The capture above shows the Surface, Normals and the start of the PBR section of Lit PBR with the labels and controls of this table; the Emission section and the end of PBR were below the visible part of the Inspector and were read from the code only. What each property does to the rendering is in the [materials workflow](../engine/materials-workflow.md) and in the description of each property, which is the text of its tooltip.

The Inspector does not edit the other fields of the `.material` file: the parent material, the shader, the render queue, the transparency flag, the shadow flags and the blend, depth, rasterizer and sampler states (see "Limitations", D9). They are edited in the JSON.

### Material override on a static model component

A material can also be set on a slot of a static model, in the world, without a `.material` document. Select an entity, select its **Static Model** component in the component tree of the Inspector: the **Materials** category (folded when the Inspector opens) holds one group per material slot, named after the slot, or `Slot <n>` when the slot has no name (`<n>` counts from 1, whereas the `slot` argument of the remote command counts from 0). Each group has two rows:

- **Override**: an asset selector of the catalogued materials. Choosing a material sets the override; the reset button (the default is no override) clears it.
- **Material**: a read-only line, `Default: <asset> (slot default)` or `Default: <asset> (mesh default)`, with `Override: <asset> | ` in front when an override is set; `Default: <texture> (generated LitDiffuseMaterial)` when the mesh has only a texture; `Default: <missing material>` when the model gives none.

While the model is not loaded the category reads "Mesh and material metadata become available once the static model is loaded in the world."; a model without slot reads "This static model does not expose any material slot.". Overrides stored for a slot that no longer exists are kept and listed in a line that starts with "Stored overrides without a matching slot are kept for reimport compatibility:" (`StaticModelComponentEditor`).

The same rows appear on each generated `Sub Mesh` component, for the slots of its mesh, and write the same overrides ([models-editor.md](models-editor.md)). Each change is one entry of the world history, labelled `Edit <component name> <slot label>`. The remote command `component.material_override` does the same for slot `slot` (from 0); it was replayed on the player entity of the copy, where it answered `changed: true`, refused slot 5 ("Slot 5 does not exist: the model has 1 material slot(s)."), answered `changed: false` for a repeated value, and its undo was labelled `Edit Static Model Material`.

![The Static Model component of the player entity selected: Transform, Model, the folded Materials category and Properties](../images/editor/materials-and-shaders-static-model-materials.png)

The capture shows the **Materials** category folded, as it opens; the remote control has no command to unfold it, so the slot rows were not seen on screen.

## Workflow

1. Open the `.material` from the Content Browser. The tab, the Inspector and the preview appear.
2. Read `Definition:` and, if any, `Parent:` under the name.
3. Change the rows. The preview follows each change. A row that the material now sets shows a reset button.
4. Use `Edit > Undo` or `Ctrl+Z` to step back, `Edit > Redo` or `Ctrl+Y` to step forward.
5. Save with `File > Save` or `Ctrl+S`. The ` *` leaves the tab title and the status line reads `Saved <path>`.
6. To use the material, set it on a slot of a static model component (see above), or reference it from a model asset.

Replayed through the remote control on a copy of `Projects/WalkMeshSample` outside the repository, not by clicks: `asset.open` of `Models/player.material`; `material.create` of a Lit PBR material; three `material.set_property` calls; `history.undo` and `history.redo`; `material.save`; a refused `panel.close` of the modified tab. Not replayed: every click, drag and typed value in the Inspector, the picker window, the Edit menu and the shortcuts (see "Limitations").

## Shortcuts

The tool has no shortcut of its own. It uses the editor-wide ones, handled in `GameEditor.Update`:

| Shortcut | Action |
|---|---|
| `Ctrl+Z` | Undo |
| `Ctrl+Shift+Z`, `Ctrl+Y` | Redo |
| `Ctrl+S` | Same as `File > Save` |

They are ignored while the editor shell captures the keyboard (for example while a text field is being typed in).

## Saving

`File > Save` and `Ctrl+S` run `GameEditor.SaveCurrentProject`, which saves every modified document, among them every modified material (`SaveDirtyMaterialInspectors`, then `TrySaveMaterialDocument`), then the project and the catalog. There is no per-material save command in the menu. The remote command `material.save` saves one material and answers `{"saved": true}`; when the panel is not modified it writes nothing and still answers true (`MaterialAssetInspectorPanel.TrySaveLoadedAsset`).

What is written: the `.material` file, at the path it was opened from, through `EditorAssetWriterService.SaveDocument`. The file holds the header fields of the asset (`id`, `name`, `definition_id`, `shader_asset_id`, `is_transparent`, `queue`, `cast_shadows`, `receive_shadows` and the four state names) and a `properties` object with **only the properties the material sets**. On the copy, a new Lit PBR material saved with `base_color`, `metallic` and `roughness` set had a `properties` object of exactly those three keys; before the save its `properties` was `{}`. The status line reads `Saved <path>` (`Failed to save <path>: <reason>` on an error, the exception goes to the log and the document stays modified; `Already saved <path>` when nothing was to write).

A modified material tab asks "Save changes to '<name>' before closing?" (title `Close Material`) when it is closed, and the material is listed in the questions asked when the editor quits or opens another project. The dialogs are described in [editor-message-boxes.md](editor-message-boxes.md). The remote `panel.close` refuses a modified panel (`unsaved_changes`): replayed.

A save raises the asset-saved event, handled by `GameEditor.OnEditorAssetSaved` for a `.material` file:

- a save made by the material panel itself reloads no panel: `RefreshSavedMaterialInspectorPanels` returns at once for that source, and the editor keeps one panel per material asset. For a `.material` written by another source, an open panel on that file, when it is not modified, reads the file again and clears its history, and a modified one keeps its changes and shows `Unsaved changes kept for <path>` (`RefreshSavedMaterialInspectorPanels`, `MaterialAssetInspectorPanel.ReloadFromDisk`);
- the material is reloaded in the editor's runtime, which refreshes the static model components that use it in the current world and in the worlds of the views, the preview of the entity editor among them, and the cached models; an edit world asleep during Play takes it when Play stops (`CasaEngineGame.ReloadMaterialAsset`); the counts go to the diagnostics buffer as `[Editor] Reloaded material asset=... refreshedStaticModelComponents=...`. After the replayed save that line was read with `refreshedStaticModelComponents=0`: no component used the new material. The refresh of a component that does use it was not seen. The path is described in [material-hot-reload-flow.md](../engine/material-hot-reload-flow.md).

Before a save, the edit reaches the preview only: `RefreshEditedProperty` refreshes the Inspector and the preview, and the reload of the runtime is done by the save handler `OnEditorAssetSaved`. This was read in the code; the components of the world were not looked at before a save.

## Undo and redo

Each change made outside a Play session is one entry of the editor history, in the history context of the material tab (kind `Material`; see [editor-history.md](editor-history.md)). The entry is labelled `Set <row label>`, or `Reset <row label>` for the reset button, and the Edit menu shows `Undo` or `Redo` followed by that label (`GameEditor.BuildHistoryMenuLabel`). Replayed: `history.undo` after setting Roughness answered `Set Roughness`, the row went back to its default, and `history.redo` put 0.35 back.

- A slider drag is one gesture of the history, so one entry ([editor-inspector.md](editor-inspector.md)).
- A change that leaves the value as it was records no entry.
- Undo and redo rebuild the Inspector values and the preview. The tab shows ` *` while the history is not at its saved point or the text of the asset differs from the saved text (`GameEditor.IsMaterialDocumentModified`, `UpdateDirtyStateFromCurrentMaterial`).
- During a Play session the history is suspended and an Inspector edit is refused with a warning in the log (`EditorHistoryService.Execute`, `RefuseWhileSuspended`); this was read in the code, not run.
- Closing the tab drops its history.
- `history.undo` and `history.redo` take `context` = the id of the material (the asset id) to act on a material panel; an unknown context is refused.
- The static model override is in the world history, not in the one of the material tab.

## Limitations

- **D4 (corrected).** A material that cannot be read does not open, and the log says the file and the cause; nothing shows on screen outside the log.
- **D8.** One value the definition does not accept makes the whole file unreadable: the loader throws on an unknown property or an out-of-range value. The remote `material.set_property` compares an enum option exactly, the runtime ignores the case. See [the review](../audits/retrodoc-review-materials-and-shaders.md).
- **D7.** A file of the old format, with a `type` key and no `definition_id`, passes the first check of the editor (`TryLoadMaterialAsset` accepts either key) but the loader then throws (`MaterialAssetJsonSerializer.Load`), so it does not open. See [the review](../audits/retrodoc-review-materials-and-shaders.md).
- **D9.** The Inspector shows only the properties of the definition. The parent material, the shader, the queue, the transparency and shadow flags and the blend, depth, rasterizer and sampler states cannot be changed in this tool; they are kept as they are when the material is saved. See [the review](../audits/retrodoc-review-materials-and-shaders.md).
- **D13.** `material.get` is declared read-only but opens, or brings forward, the material panel (`EditorRemoteMaterialCommands.OpenMaterial`). Replayed: after the panel of `follower.material` had been closed, `material.get` made it appear in the panel list. See [the review](../audits/retrodoc-review-materials-and-shaders.md).
- **D21.** The label of a row that the material overrides is drawn with its markup: `[b]Metallic[/b]` instead of a bold `Metallic`, cut to the width of the label column. The label of a property row is created without inline formatting, and the overridden form is a bold string that needs it (`MGUI/MGUI.Core/UI/Inspector/InspectorRow.cs`, constructor and `Refresh`). The defect is in the `MGUI/` submodule, not in CasaEngine. [editor-inspector.md](editor-inspector.md) says the label is shown in bold. See [the review](../audits/retrodoc-review-materials-and-shaders.md).
- **D23.** The preview has no control for its lights, and none for the camera was tried. See [the review](../audits/retrodoc-review-materials-and-shaders.md).
- Only the two documents that the capture shows were seen on screen (a Unlit Texture and a Lit PBR material). The sections Emission, UV and Advanced, the unfolded **Materials** category of a static model, and the `Select Asset` window were read in the code and not seen.
- `manual check missing`: clicks, slider drags, typed values and the colour picker in the Inspector; the Edit menu and the shortcuts; the question on close; the double-click in the Content Browser; the effect of a save on a static model component that uses the material; an edit during Play. A manual session should confirm them.

## Screenshots

All four were taken by automation on a copy of `Projects/WalkMeshSample` outside the repository, with the editor started by `--remote`; each row is in [../images/README.md](../images/README.md).

- `materials-and-shaders-unlit-material.png`: the document of `player-material` (Unlit Texture), just opened. The Inspector shows **Surface** with Base Color (`player-texture`), Tint Color (`#FFFFFFFF`), Alpha and Alpha Cutoff; the Hierarchy tab is open on the left. The Base Color label reads `[b]Base Color[/b` because the material sets that texture. The sliders print their value over the track, in the decimal comma of the machine's culture. Labels that are too long are cut (see the next capture).
- `materials-and-shaders-pbr-modified.png`: a Lit PBR material named `DemoPbr` with `base_color`, `roughness` and `metallic` set. The tab reads `DemoPbr *`, the status line `Modified Models\DemoPbr.material`, the sphere is dark brown with one highlight. Labels cut by the column: `Base Color Fa`, `Metallic Roughne`, `Occlusion Streng`, `Clear Coat Rough`. The lines over the sphere belong to the viewport.
- `materials-and-shaders-pbr-saved-toolbox.png`: the same material after `material.save`: the tab reads `DemoPbr`, the status line `Saved Models\DemoPbr.material`, and the **Toolbox** tab is open on the left with its message.
- `materials-and-shaders-static-model-materials.png`: the Inspector of the player's **Static Model** component (see "Editable properties").

The Emission section, the unfolded **Materials** category of a static model and the `Select Asset` window are out of reach of the automation: they are captures to do by hand.

## Links

- Engine guide: [materials-and-shaders.md](../engine/materials-and-shaders.md), [materials-workflow.md](../engine/materials-workflow.md), [materials-sources-of-truth.md](../engine/materials-sources-of-truth.md), [material-hot-reload-flow.md](../engine/material-hot-reload-flow.md)
- Architecture: [materials-and-shaders.md](../architecture/materials-and-shaders.md)
- Tutorial: [materials.md](../tutorials/materials.md)
- Editor history: [editor-history.md](editor-history.md)
- Inspector control (search, reset button, folding, slider gesture): [editor-inspector.md](editor-inspector.md)
- Editor workspace and panels: [editor-workspace-layouts.md](editor-workspace-layouts.md)
- Save questions on close, quit and project change: [editor-message-boxes.md](editor-message-boxes.md)
- Remote control and start-up options: [editor-remote-control.md](editor-remote-control.md)
- Review of the system: [retrodoc-review-materials-and-shaders.md](../audits/retrodoc-review-materials-and-shaders.md)
- ADR: [ADR-0093](../decisions/0093-editor-remote-control-covers-assets-panels-and-automation.md), [ADR-0200](../decisions/0200-backfill-editor-material.md), [ADR-0210](../decisions/0210-backfill-material-inspector-stability.md), [ADR-0211](../decisions/0211-backfill-material-preview-physics-isolation.md), [ADR-0239](../decisions/0239-backfill-staticmodel-component-material-overrides.md)
