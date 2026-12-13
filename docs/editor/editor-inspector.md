# Editor inspector

> **Status:** Partial
> **Verified against:** `95cccdf8b`
> **Summary:** The component inspector of the entity panels and the material inspector show their properties in the MGUI inspector control: collapsible categories, search, one label column, a reset button, undo for every edit and saved folding; the other asset inspectors still use their own rows.
> **Code:** `CasaEngine.Editor/Inspector/`, `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`, `CasaEngine.Editor/Controls/ComponentEditors/`, `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs`, `CasaEngine/Core/Inspection/`

The editor shows the properties of the selected component and of the open material in `MGInspector`, the MGUI control modelled on the Unreal Details panel and the Unity Inspector (MGUI ADR-0042). Decision: [ADR-0308](../decisions/0308-the-editor-inspector-uses-the-mgui-inspector-control.md). The control itself (tree model, rows, editors, theme values) is described in `MGUI/Docs/controls-architecture.md`.

## What the user sees

- One category per section (Transform, Light, Camera, a material section…), folded and unfolded by a click on its header. Groups such as `Advanced` start folded.
- A search field above the rows: only the properties whose name contains the text stay, with their categories.
- One label column for every row, resized by dragging the splitter between labels and values.
- A reset button at the end of a row whose value differs from its default. In the material inspector, the button removes the material's own value, and the label of a value that the material sets itself is shown in bold.
- Every committed value is one entry of the editor history, undone and redone like any other edit; a value that does not change adds no entry. The entity panels write nothing while the history is suspended (Play).

## Entity panels

`EntityDetailsPanel` (world details and entity asset inspector) keeps one `MGInspector` for the selected component, under the component tree. The world and entity rows (script, game modes, visibility) are not in the control yet.

- `ComponentEditorBase.BuildTree()` builds the tree of a component; each editor fills it in `BuildInspector(InspectorBuilder)`. `AddGenericSection` adds the editable properties found by reflection, `CreateProperty<T>` a property made of delegates, `AddSection` a section that still has its own grid (Physics, StaticModel, SubMesh) as one row spanning the inspector.
- Edits go through `EditorInspectorValueWriter`, which executes one `EditorDelegateCommand` in the panel's history context.
- `EditorInspectorOptions` chooses the properties shown (same rules as before), reads their metadata and picks the editor: an asset selector for a `Guid` named `…AssetId`, a colour picker for a `Vector3` whose name contains `color` or `tint`.
- The values are refreshed every frame (`MGInspector.RefreshValues`, no allocation when nothing changed), so an undo or a change made elsewhere shows at once.
- `CutsceneBindingComponentEditor` (ADR-0313) edits a `CutsceneBindingComponent`: a `Cutscene` list of the cutscenes of the catalog, then a `Roles` category with one list per role the cutscene declares (the entity names of the world, children included, each once), then a `Play parameters` category with one number per parameter its actions read. Each change is one history entry; choosing another cutscene rebuilds the rows. Roles and parameters the cutscene no longer uses stay in the file and are listed, not removed.

## Material inspector

`MaterialAssetInspectorPanel` keeps loading, saving, history, preview and the remote commands; its content is an `MGInspector` with search, one category per section of `MaterialDefinitionEditorRegistry`.

- Each property is a `MaterialInspectorProperty<T>`: the effective value (the material's own, else its parent's, else the definition default); `CanResetToDefault` and `IsOverridden` are true while the material sets the value; a reset removes it (history entry `Reset …`).
- Editors (`MaterialInspectorEditors`): a slider for a number whose definition asks for one, a drop-down of the options of an enum, an asset selector narrowed to the asset kind of a texture, a colour picker for a colour and a `Vector3` with the `ColorPicker` hint, per-axis fields for vectors, a text field committed on Enter or focus loss (an empty text removes the override).
- The tooltip of a row gives the description of the property and what a reset returns to (the parent that sets the value, or the definition default), computed when the material is loaded.

## Metadata from the runtime

Three attributes of `CasaEngine.Core.Inspection` describe how a component property is shown. They reference neither MGUI nor the editor and change no serialized format.

| Attribute | Effect |
|---|---|
| `InspectorRange(min, max)` | The value is clamped to the range. |
| `InspectorStep(step)` | Stored in the metadata; no editor reads it yet. |
| `InspectorAdvanced` | The property goes to the folded `Advanced` group of its section. |

`System.ComponentModel` attributes are read as before: `Category`, `DisplayName`, `Description` (tooltip), `ReadOnly`, `Browsable(false)`.

## Saved state

`.casaeditor/inspector.editor.json` in the project folder keeps, per inspector key, the label column width and the folded categories and groups. The entity panels share one file: key `entity` for the width, `entity:<component type>` for the folding. It is written one second after the last change. The material inspector does not save its folding.

## Limits

- Not migrated: the world and entity rows of `EntityDetailsPanel`, the Physics, StaticModel and SubMesh sections (shown as one row each), and the Particle, Sprite, Sound, UIScreen, Animation2D, Cutscene and TileMap inspectors.
- No slider for `InspectorRange` and no step editing in the component inspector; no asset thumbnail in the asset selector.
- The Rotation row reads the orientation back through `GetYawPitchRoll`, which does not return the angles given to `CreateFromYawPitchRoll` (existing defect).
