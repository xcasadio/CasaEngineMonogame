# Editor inspector

> **Status:** Implemented
> **Verified against:** `354bcf49c`; the fields of the navigation and steering components against `47f7e5677` + this change; the asset picker against `d5899ecae` + this change; texture flipbooks against `d3107dd65 with the change add-held-flipbook-image`; the asset field of a narrow Inspector against `9b0d075d4` + this change; narrow rows and cut names against `9b0d075d4` + this change; rounded numbers and the splitter double-click against `0655d5558` + this change; decimal commas against `26ae6dd8d` + this change; colour picking against `80130b30f` + this change
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** Every view of the contextual Inspector dock (15 views) shows its properties in the MGUI inspector control: collapsible categories, search, one label column, a reset button, an error message under a row and saved folding. Every value committed from the Inspector of a document is one entry of the editor history.
> **Code:** `CasaEngine.Editor/Inspector/`, `CasaEngine.Editor/Controls/AssetSelector.cs`, `CasaEngine.Editor/Controls/EditorListDialog.cs`, `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`, `CasaEngine.Editor/Controls/ComponentEditors/`, `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/TileMapInspectorPanel.cs`, `CasaEngine.Editor/Controls/AssetPreviewPanel.cs`, `CasaEngine.Editor/Controls/TextureAssetDocumentPanel.cs`, `CasaEngine.Editor/Controls/StaticModelAssetDocumentPanel.cs`, `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs`, `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/SpriteAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/CutsceneDetailsPanel.cs`, `CasaEngine.Editor/Controls/UIScreenInspectorPanel.cs`, `CasaEngine.Editor/GameEditor.DocumentUndoSmoke.cs`, `CasaEngine/Core/Inspection/`

The editor shows the properties of the selected object in `MGInspector`, the MGUI control modelled on the Unreal Details panel and the Unity Inspector (MGUI ADR-0042). Decisions: [ADR-0308](../decisions/0308-the-editor-inspector-uses-the-mgui-inspector-control.md) and [ADR-0315](../decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md), with its open points in [ADR-0318](../decisions/0318-inspector-open-points-of-the-adoption.md); the error message of a row is MGUI ADR-0045 (`MGUI/Docs/decisions/0045-a-property-row-shows-an-error-message-under-its-value.md`), the message of an unreadable number MGUI ADR-0046 (`MGUI/Docs/decisions/0046-a-row-shows-why-a-typed-number-was-not-applied.md`). The control itself (tree model, rows, editors, theme values) is described in `MGUI/Docs/controls-architecture.md`.

## What the user sees

- One category per section (Transform, Light, Camera, a material section...), folded and unfolded by a click on its header. Groups such as `Advanced` start folded.
- A search field above the rows: only the properties whose name contains the text stay, with their categories.
- One label column for every row, resized by dragging the splitter between labels and values. A double-click on the splitter fits the column to the longest name of the rows that are unfolded and match the search, scrolled into view or not, within the same bounds ([MGUI ADR-0075](../../MGUI/Docs/decisions/0075-the-inspector-rounds-numbers-at-rest-and-fits-its-label-column.md)).
- A number with a fraction is rounded at rest to six significant digits (`45` for `45.000004`) and shown whole while its field has the focus. The display never changes the value: leaving the field without typing writes nothing.
- A vector row (2, 3 or 4 axes) takes two levels when an axis has no room for about five characters right of the name: the name on top, the values below on the full width, the splitter staying on the name line, invisible there until the pointer is over it (MGUI ADR-0074, `MGUI/Docs/decisions/0074-an-inspector-vector-row-takes-two-levels-when-narrow.md`). There is no setting, colours and single values other than sliders keep one line (a slider takes two levels too, see below), and no row changes shape while the splitter is dragged. Seen in the editor at three Inspector widths.
- A decimal typed with a comma (`1,5`) is read as `1.5` in every decimal field of the editor: the Inspector, the keys of curves and gradients, the effect parameters and send levels of the audio mixer, the editor preferences, the decimal properties of a UI screen and the time box of a timeline; it is shown and saved with a point. An integer field refuses every comma: `1,5` is not read as `15`, nor `1,500` as `1500` (MGUI ADR-0053 for the reading; `CasaEngine.Editor/Inspector/EditorNumberText.cs`). A text that holds several numbers (vector, colour, margin) keeps the comma as the separator of the numbers. The value beside an Inspector slider has a point too; the sliders of game screens keep the culture of the PC.
- A name that does not fit ends with "…" and its tooltip shows it in full, followed by the description when the property has one. Seen in the editor through input replay: the column narrowed by dragging the splitter of a stacked row, then the tooltips of two cut names.
- A reset button at the end of a row whose value differs from its default. In the material inspector, the button removes the material's own value, and the label of a value that the material sets itself is meant to be bold. The control builds that label as `[b]<name>[/b]` in a text block that does not read inline formatting, so the editor shows the tags as text (D21 of [the materials review](../audits/retrodoc-review-materials-and-shaders.md), a defect of the MGUI submodule: `InspectorRow`, `_OverriddenLabelText`). The cutscene rows set the same flag (`IsOverridden`), so the same display applies to a cutscene value that has a reset.
- An error message under a property when its value is refused (for example the cutscene and UI screen rows), and "'<text>' is not a number." under a number or vector row whose typed text is not a number (MGUI ADR-0046).
- Every Inspector view uses the control. Document headers (title, source path, status) and the Save / Reload bars stay above it; content that is not a property (curve and gradient editors, add and remove buttons, the role rows of the cutscene document, messages) is an element of the host in a custom row of its category.
- Every committed value is one entry of the editor history; a value that does not change adds no entry.

## Choosing a colour

A click on a colour field opens its picker, whole on the screen, in the Inspector of every document and component, the keys of gradients and effects included (MGUI ADR-0080, `MGUI/Docs/decisions/0080-color-field-live-preview.md`; `CasaEngine.Editor/Inspector/EditorColorPicks.cs`).

- The object shows the colour while it is chosen. Nothing is written to a file before a save.
- A click outside the picker or Enter keeps the colour; Escape puts the previous one back. A drag that starts in the picker and ends outside it leaves it open. Over a 3D or 2D view, that click only closes the picker: it neither selects nor deselects there.
- Everything chosen between the opening and the closing is one undo entry. A pick that is cancelled or ends on its first colour makes none.
- The picker shows no text row: the hexadecimal text is in the field beside it.
- Saving (Ctrl+S or `project.save`), starting Play, changing the selection, closing the panel, leaving its tab and quitting keep the colour and close the picker.
- Ctrl+Z and Ctrl+Y do nothing once a colour has been chosen in the open picker; before that they act on the entry that precedes.
- A remote command that changes something (`input.replay` aside) keeps the colour and closes the picker before it runs, so a cancelled pick never takes it back.

## The asset field

An asset row shows the name of the asset and a browse button. In a narrow panel the button stays whole: the name ends with "…" and its tooltip shows it in full; `None` and `Unknown (...)` are cut the same way. A read-only field greys its browse button and its name, and the tooltip still shows. Seen in the editor at two narrow widths; the tooltip is covered by tests, not hovered by hand. Limit: when the value column is narrower than the button itself (an Inspector under about 220 px with the default label column), the button is cut.

## The asset picker

The browse button of an asset row opens `Select Asset` (`AssetSelector`, built on `EditorListDialog`):

- The filter has the focus. An asset stays listed when its name contains every word typed, separated by spaces, whatever the case. The order stays alphabetical. When nothing matches, the window says `No result` and `Select` is disabled.
- At the opening, the current asset is selected and the list is scrolled to it; after a change of the filter, the first name is selected.
- Up and Down move the selection while the filter keeps the focus. Enter, a double-click or `Select` take the selected asset; a click selects it and leaves the focus in the filter.
- The cross, Escape and `Cancel` keep the value ([editor-message-boxes.md](editor-message-boxes.md)).
- The list is read from the catalogue when the window opens.

![The asset picker filtered on "ryu idle"](../images/editor/editor-inspector-asset-picker.png)

The picture shows the filter. The keys, the clicks and the scrolling are covered by tests, not tried by hand in the editor.

## The 15 views

Every panel of the table creates an `MGInspector` (the World, Entity and Component views share `EntityDetailsPanel`, which the entity-asset Inspector also uses). No Inspector view of the editor builds its own rows. Not seen in the running editor: the views were not opened in this pass.

| View | Panel | Settings key | History path |
|---|---|---|---|
| World | `EntityDetailsPanel` | `entity:world` | `ExecuteHistoryCommand` (`EditorDelegateCommand`, world context) |
| Entity | `EntityDetailsPanel` | `entity:entity` | `ExecuteHistoryCommand` |
| Component (inside the entity panels) | `EntityDetailsPanel`, `ComponentEditors/` | `entity:<component type>`; width under `entity` | `EditorInspectorValueWriter` |
| Material | `MaterialAssetInspectorPanel` | none (folding and width not saved) | `EditorDelegateCommand` in the Material context |
| TileMap | `TileMapInspectorPanel` | `tilemap` | none: read-only properties |
| AssetPreview | `AssetPreviewPanel` | `assetpreview` | none: read-only properties |
| Texture | `TextureAssetDocumentPanel` | `texture` | `DocumentInspectorHistory`, value form |
| StaticModel | `StaticModelAssetDocumentPanel` | `staticmodel` | `DocumentInspectorHistory`, value form |
| AnimationClip | `AnimationClipPreviewPanel` | `animationclip` | `DocumentInspectorHistory` (one entry per written field of an event, [ADR-0557](../decisions/0557-the-events-of-a-skeletal-clip-are-edited-in-its-timeline.md)) |
| Sound | `SoundAssetInspectorPanel` | `sound` | `DocumentInspectorHistory`, snapshot form |
| TextureFlipbooks | `TextureFlipbooksAssetInspectorPanel` | `textureflipbooks` | `DocumentInspectorHistory`, snapshot form |
| Sprite | `SpriteAssetInspectorPanel` | `sprite` | `DocumentInspectorHistory`, snapshot form |
| Particle | `ParticleAssetInspectorPanel` | `particle` | `ApplyChange`: serialized snapshots before and after |
| Animation2D | `Animation2dAssetInspectorPanel` | `animation2d` | `ExecuteHistoryMutation` |
| Cutscene | `CutsceneDetailsPanel` (history in `CutsceneAssetInspectorPanel`) | `cutscene` | cutscene document `SetProperty`, recorded by the cutscene panel |
| UIScreen | `UIScreenInspectorPanel` | `uiscreen` | `UICommandStack` |

The Skinned Mesh component (`SkinnedMeshComponentEditor`, [ADR-0649](../decisions/0649-texture-flipbooks-can-be-shared-by-an-asset.md)) adds a "Texture Flipbooks" category: the `.textureFlipbooks` asset it cites, `Fixed seed` and `Seed`, then `Open asset`, or `Make asset from list` for a list written in the world. Choosing an asset drops that list in the same history entry; undo gives it back.

Notes: the Physics, StaticModel and SubMesh component sections are rows of the control, not a separate grid. `CutsceneBindingComponentEditor` (ADR-0313) edits the cutscene of a `CutsceneBindingComponent` and its roles as properties shown by `CutsceneChoiceValueEditor` ("(none)", the choices, a stored value that is none of them marked "(missing)" and kept), and one number per play parameter, then a "Companions" category (ADR-0383): one group per companion cutscene, with its cutscene, its `Start seconds` and Up, Down and Remove buttons, and an "Add companion" button. Each change of the list is one history entry.

The Steering Agent component shows its `Settings` in a "Steering" category (the neighbourhood participation mask included), and the Navigation Agent shows its `Query` in "Path query" and the query's agent size in "Path agent". A `Vector2` property is edited as two numbers (the ends of a Steering Wall, for example). A layer mask is a list of single values: a mask that combines several layers shows an empty list, and choosing a value replaces the combination.

## Undo and redo

- One entry per committed value, none when the value is unchanged. Adding, removing or reordering a list item is one entry.
- A slider drag is one gesture of the history (`EditorHistoryService.BeginGesture` / `EndGesture`, opened by `EditorSliderValueEditor` on a thumb drag): the whole drag is one entry per context. A click on the track is one entry. A transaction stays open during the drag, so undo waits for its end.
- The modified mark of a document follows its history and its save point (`EditorDirtyStateService`): an undo back to the saved state leaves the document unmodified. The Animation2D history snapshots do not carry the panel's own flag: edit, save, undo then redo leaves the document unmodified (`Animation2dAssetInspectorPanel.IsModified` is the flag or the history).
- During Play the history is suspended. An Inspector write refused for that reason logs `Edit command '<description>' ignored: the editor history is suspended during a play session.`, whether the history or the property refuses it (`EditorHistoryService.RefuseWhileSuspended`). A document written through `DocumentInspectorHistory` (Sound, Sprite, StaticModel, Texture) is changed without an entry and logs nothing. A write that goes through the history sets no panel-local flag; only an untracked change (no history context, or the history suspended by Play) marks the flag of the panel as before.
- The Sound document has its own history context kind, `EditorHistoryContextKind.Sound`, and a modified state in the dirty-state service.
- The preview settings of the animation clip (Root Motion, Blend Weight) are in the toolbar of its document, not in the Inspector, and are not recorded ([ADR-0558](../decisions/0558-the-clip-preview-settings-are-view-settings-above-the-viewport.md)).
- Remote control writes on these documents take the same path as the panel (for example `EditorRemoteParticleCommands`, `--set-texture-sampler`, `--set-static-model-material`).
- `ReloadFromDisk` clears the history of the document; the Sprite panel still refuses to reload a modified document unless `discardChanges` is true.
- Automation flag `--document-undo-smoke`, with `--open-asset` on a Sound, Texture, StaticModel or Sprite file (`GameEditor.DocumentUndoSmoke.cs`). It edits, undoes, redoes, reloads and closes the document, and writes to the diagnostics file lines of the form `[Automation] Document undo smoke kind=<kind> step=edit dirty=True`, then `step=undo restored=True dirty=False`, `step=redo dirty=True`, `step=save dirty=False` (Sound only), `step=reload undo=False dirty=False` and `step=close context=False`. It does not handle the Particle (use `--particle-undo-redo-smoke`).

## Shared pieces

- `DocumentInspectorHistory` (`CasaEngine.Editor/Inspector/`): runs a change as one entry of the history in the context of the document. Snapshot form (serialized document before and after, no entry when equal) or value form (value before and after). It reports `DocumentChangeOutcome` (`Unchanged`, recorded, `Untracked`) and calls the owner's `changed` callback after a change, an undo and a redo.
- `DocumentInspectorSettings`: `Attach` applies the remembered folding and label column width of a key, `RememberLabelColumnWidth` stores the width.
- `EditorSliderValueEditor`: editor chosen by the key `slider` (`EditorInspectorOptions.SliderEditorKey`), used by the material inspector and the AnimationClip speed and blend weight. A thumb drag is one history gesture.
- The value of a slider is written beside its track, never under the thumb (MGUI ADR-0077). When the value column has no room for the value and a track of 60 pixels, the row puts the name above the slider (MGUI ADR-0074). A colour field takes the colours of the text fields of the theme.
- `EditorOptionalNumberValueEditor<T>`: registered for `float?`, `int?` and `byte?`. It shows empty while the value is null; an empty text validated clears it, a text that is not a number shows MGUI ADR-0046's message. Used by the optional Number, Integer and Byte properties of a cutscene action.
- `LightingLayersValueEditor`: registered for `LightingLayers`, the mask of a light or a model ([light-component.md](../engine/light-component.md#lighting-layers)). A button shows the layers that are set (`Default`, `1, 3`, `All`, `None`) and opens sixteen check boxes under it, on as many columns as fit; each box ticked or unticked is one entry of the history.
- `EditorOptionalColorValueEditor`: registered for `Color?`, the ambient of a model. A check box, and the colour while it is ticked; unticking it gives back the ambient of the world.
- Asset editors, chosen by key: `asset` (a `Guid` named `...AssetId`), `asset:<type>` (`EntityDetailsPanel.GetAssetEditorKey`), `particle-texture`, `static-model-material`, `sound-audio-file`, `animation2d-sprite`, `material-texture`.
- Other value editors: `script` (`ScriptValueEditor`), `IntChoiceValueEditor` (an `int` in a short list, for the shadow resolution and filter taps), `cutscene-choice` (`CutsceneChoiceValueEditor`), `sound-bus` (`SoundBusValueEditor`), `material-enum`.

## Metadata from the runtime

Three attributes of `CasaEngine.Core.Inspection` describe how a component property is shown. They reference neither MGUI nor the editor and change no serialized format.

| Attribute | Effect |
|---|---|
| `InspectorRange(min, max)` | The value is clamped to the range. |
| `InspectorStep(step)` | Stored in the metadata; no editor reads it yet. |
| `InspectorAdvanced` | The property goes to the folded `Advanced` group of its section. |

`System.ComponentModel` attributes are read as before: `Category`, `DisplayName`, `Description` (tooltip), `ReadOnly`, `Browsable(false)`.

## Saved state

`.casaeditor/inspector.editor.json` in the project folder keeps, per inspector key, the label column width and the folded categories and groups. The material inspector saves nothing. The keys are: `entity` (width shared by the component rows), `entity:world`, `entity:entity`, `entity:<component type>`, `tilemap`, `assetpreview`, `texture`, `staticmodel`, `animationclip`, `sound`, `sprite`, `particle`, `animation2d`, `cutscene` and `uiscreen`. It is written by the editor one second after the last change (`EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue`, called by `GameEditor.Update`, whether an entity panel is open or not), and when the editor closes (`OnExiting`).

## Limits

- Numbers and texts are committed on Enter or when the field loses focus, not on each keystroke; a write refused during Play leaves the displayed value as it is. The message of an unreadable number stays until the next applied value, also when the user types the shown value again.
- The slider and the colour picker have a gesture; dragging a vector records one entry per committed value.
- Cutscene: no `+` / `-` buttons (the reset button clears a value); an optional number without value shows empty; the other optional kinds (flag, enumeration, colour, vector) show their default value while unset. Loading another cutscene first writes the value being typed, to the cutscene it was typed for.
- UI screen: choosing the asset that the name already designates writes nothing (intended: the value does not change).
- Entity panel: the world and entity categories are shown only while no component is selected (intended: the component takes the panel).
- Sound: "Max distance" has a "No limit" check box (`float.MaxValue`, the default of a sound); unchecking it writes 100000, and the number is enabled only without "No limit". `RefreshBusChoices` lists the buses again in the bound bus editor without rebuilding the tree.
- Sprite: the history title of an origin edit from a row is "Set X", from the smoke "Set Origin X".
- Animation2D: the part values (name, sprite, position, rotation, draw order, visible, flips) are now history entries ("Update part ..."); a negative event time is refused with the status "Invalid event time.".
- Particle: a burst time is bounded by the emitter duration at write time.
- The environment and shadow properties of the world have a reset (value of a new `WorldEnvironmentSettings`), which the old rows did not have.
- No slider for `InspectorRange` and no step editing in the component inspector; no asset thumbnail in the asset selector.
- The Rotation row reads the orientation back through `GetYawPitchRoll`, so it shows the pitch in [-π/2, π/2]: a pitch typed beyond that range is read back as other angles of the same rotation, and at ±π/2 the roll reads 0.
