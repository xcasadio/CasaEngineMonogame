# Editor inspector

> **Status:** Implemented
> **Verified against:** `25266f447`
> **Summary:** Every view of the contextual Inspector dock (14 views) shows its properties in the MGUI inspector control: collapsible categories, search, one label column, a reset button, an error message under a row and saved folding. Every value committed from the Inspector of a document is one entry of the editor history.
> **Code:** `CasaEngine.Editor/Inspector/`, `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`, `CasaEngine.Editor/Controls/ComponentEditors/`, `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/TileMapInspectorPanel.cs`, `CasaEngine.Editor/Controls/AssetPreviewPanel.cs`, `CasaEngine.Editor/Controls/TextureAssetDocumentPanel.cs`, `CasaEngine.Editor/Controls/StaticModelAssetDocumentPanel.cs`, `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs`, `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/SpriteAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/CutsceneDetailsPanel.cs`, `CasaEngine.Editor/Controls/UIScreenInspectorPanel.cs`, `CasaEngine.Editor/GameEditor.DocumentUndoSmoke.cs`, `CasaEngine/Core/Inspection/`

The editor shows the properties of the selected object in `MGInspector`, the MGUI control modelled on the Unreal Details panel and the Unity Inspector (MGUI ADR-0042). Decisions: [ADR-0308](../decisions/0308-the-editor-inspector-uses-the-mgui-inspector-control.md) and [ADR-0314](../decisions/0314-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md); the error message of a row is MGUI ADR-0045 (`MGUI/Docs/decisions/0045-a-property-row-shows-an-error-message-under-its-value.md`). The control itself (tree model, rows, editors, theme values) is described in `MGUI/Docs/controls-architecture.md`.

## What the user sees

- One category per section (Transform, Light, Camera, a material section...), folded and unfolded by a click on its header. Groups such as `Advanced` start folded.
- A search field above the rows: only the properties whose name contains the text stay, with their categories.
- One label column for every row, resized by dragging the splitter between labels and values.
- A reset button at the end of a row whose value differs from its default. In the material inspector, the button removes the material's own value, and the label of a value that the material sets itself is shown in bold.
- An error message under a property when its value is refused (for example the cutscene and UI screen rows).
- Every Inspector view uses the control. Document headers (title, source path, status) and the Save / Reload bars stay above it; content that is not a property (curve and gradient editors, add and remove buttons, cutscene roles, messages) is an element of the host in a custom row of its category.
- Every committed value is one entry of the editor history; a value that does not change adds no entry.

## The 14 views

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
| AnimationClip | `AnimationClipPreviewPanel` | `animationclip` | `DocumentInspectorHistory` (playback settings) |
| Sound | `SoundAssetInspectorPanel` | `sound` | `DocumentInspectorHistory`, snapshot form |
| Sprite | `SpriteAssetInspectorPanel` | `sprite` | `DocumentInspectorHistory`, snapshot form |
| Particle | `ParticleAssetInspectorPanel` | `particle` | `ApplyChange`: serialized snapshots before and after |
| Animation2D | `Animation2dAssetInspectorPanel` | `animation2d` | `ExecuteHistoryMutation` |
| Cutscene | `CutsceneDetailsPanel` (history in `CutsceneAssetInspectorPanel`) | `cutscene` | cutscene document `SetProperty`, recorded by the cutscene panel |
| UIScreen | `UIScreenInspectorPanel` | `uiscreen` | `UICommandStack` |

Notes: the Physics, StaticModel and SubMesh component sections are rows of the control, not a separate grid. `CutsceneBindingComponentEditor` (ADR-0313) edits the cutscene of a `CutsceneBindingComponent` with a list of cutscenes, one list per role and one number per play parameter.

## Undo and redo

- One entry per committed value, none when the value is unchanged. Adding, removing or reordering a list item is one entry.
- The modified mark of a document follows its history and its save point (`EditorDirtyStateService`): an undo back to the saved state leaves the document unmodified. A write that goes through the history sets no panel-local flag; only an untracked change (no history context, or the history suspended by Play) marks the flag of the panel as before.
- The Sound document has its own history context kind, `EditorHistoryContextKind.Sound`, and a modified state in the dirty-state service.
- The AnimationClip playback settings (loop, root motion, speed, blend weight) are recorded although they are not saved in the asset: the modified state of the `AnimationClip` context changes, but no tab title or close prompt reads it.
- Remote control writes on these documents take the same path as the panel (for example `EditorRemoteParticleCommands`, `--set-texture-sampler`, `--set-static-model-material`).
- `ReloadFromDisk` clears the history of the document; the Sprite panel still refuses to reload a modified document unless `discardChanges` is true.
- Automation flag `--document-undo-smoke`, with `--open-asset` on a Sound, Texture, StaticModel or Sprite file (`GameEditor.DocumentUndoSmoke.cs`). It edits, undoes, redoes, reloads and closes the document, and writes to the diagnostics file lines of the form `[Automation] Document undo smoke kind=<kind> step=edit dirty=True`, then `step=undo restored=True dirty=False`, `step=redo dirty=True`, `step=save dirty=False` (Sound only), `step=reload undo=False dirty=False` and `step=close context=False`. It does not handle the Particle (use `--particle-undo-redo-smoke`).

## Shared pieces

- `DocumentInspectorHistory` (`CasaEngine.Editor/Inspector/`): runs a change as one entry of the history in the context of the document. Snapshot form (serialized document before and after, no entry when equal) or value form (value before and after). It reports `DocumentChangeOutcome` (`Unchanged`, recorded, `Untracked`) and calls the owner's `changed` callback after a change, an undo and a redo.
- `DocumentInspectorSettings`: `Attach` applies the remembered folding and label column width of a key, `RememberLabelColumnWidth` stores the width.
- `EditorSliderValueEditor`: editor chosen by the key `slider` (`EditorInspectorOptions.SliderEditorKey`), used by the material inspector and the AnimationClip speed and blend weight.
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

`.casaeditor/inspector.editor.json` in the project folder keeps, per inspector key, the label column width and the folded categories and groups. The material inspector saves nothing. The keys are: `entity` (width shared by the component rows), `entity:world`, `entity:entity`, `entity:<component type>`, `tilemap`, `assetpreview`, `texture`, `staticmodel`, `animationclip`, `sound`, `sprite`, `particle`, `animation2d`, `cutscene` and `uiscreen`. It is written one second after the last change.

## Limits

- Numbers and texts are committed on Enter or when the field loses focus, not on each keystroke; a write refused during Play leaves the displayed value as it is.
- A slider writes on each move, so a drag records one history entry per intermediate value (the history does not merge entries).
- Cutscene: the `+` / `-` buttons and the empty "no value" text are gone (the reset button replaces them); a non-numeric text is refused without message by the number editor; a nullable value that is absent shows its default value.
- UI screen: choosing the asset that the name already designates writes nothing.
- Sound: "Max distance" has no reset to its start value (no limit); the row shows 100000 with the note "no limit" while the asset keeps `float.MaxValue`. `RefreshBusChoices` rebuilds the tree.
- Sprite: the history title of an origin edit from a row is "Set X", from the smoke "Set Origin X".
- Animation2D: the part values (name, sprite, position, rotation, draw order, visible, flips) are now history entries ("Update part ..."); a negative event time is refused with the status "Invalid event time.".
- Particle: a burst time is bounded by the emitter duration at write time.
- The environment and shadow properties of the world have a reset (value of a new `WorldEnvironmentSettings`), which the old rows did not have.
- No slider for `InspectorRange` and no step editing in the component inspector; no asset thumbnail in the asset selector.
- The Rotation row reads the orientation back through `GetYawPitchRoll`, which does not return the angles given to `CreateFromYawPitchRoll` (existing defect).
