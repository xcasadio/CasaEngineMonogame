# Asset documents without a dedicated editor

> **Status:** Implemented
> **Verified against:** `14837dac0` for the `.texture` section and the three passages on the front 2D view; the glTF model preview against `chantier/glb-preview-runtime` (ADR-0290). Not re-read since `6d3557a9`: the read-only preview, the glTF preview, `.staticModel`, `.skeletonAnim`, the world writer, the automation options, `.sprite` outside the view, and Limits.
> **Verification:** code, manual check missing
> **Summary:** The read-only preview tab for media and unknown files, the `.texture`, `.staticModel` and `.skeletonAnim` documents, the offline world writer, and the automation options that edit them.
> **Code:** `CasaEngine.EditorServices/AssetPreview`, `AssetPreviewPanel`, `GltfModelPreview`, `TextureAssetDocumentPanel`, `TexturePreviewWorld`, `StaticModelAssetDocumentPanel`, `AnimationClipPreviewPanel`, `EditorWorldWriter`

Decisions: see [ADR-0120](../decisions/0120-preview-and-edit-documents-for-assets-without-one.md), [ADR-0290](../decisions/0290-the-gltf-preview-draws-the-model-the-runtime-loads.md) for the glTF model preview, and [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md) for the standard viewport and the Inspector.

The import of files into the project and the catalog entry of a `.texture` are in [assets-editor.md](assets-editor.md).

Opening an asset (double-click in the content browser, or `--open-asset <relative path>` in the automation) goes through the routes of `GameEditor`. Three documents cover the files that have no dedicated editor.

## Read-only preview

Any file whose extension has no document and is not an engine asset format (`Constants.FileNameExtensions`) opens in a read-only preview tab, one per file (`panel_asset_preview_<hash>`).

| Kind | Extensions | Shows |
|---|---|---|
| Image | `png`, `jpg`, `jpeg`, `bmp`, `gif`, `tga` | in the Inspector: size, bit depth, colour type; in the tab: the picture in the standard front 2D viewport |
| Cube map | `dds` | in the Inspector: size, mip count, FourCC, the order of the faces; in the tab: the six faces side by side (three per row) in the standard front 2D viewport |
| Audio | `wav`, `ogg` | format, rate, channels, bits, duration in the Inspector; Play, Stop and the waveform in the tab, Play and Stop on the editor bus (the file must be catalogued) |
| Bitmap font | `fnt` | in the Inspector: face, size, line height, pages, character count, the page list and a sample text drawn with the font; in the tab: the page images stacked in the standard front 2D viewport |
| Model | `gltf`, `glb` | in the Inspector: mesh, material, image and node counts; in the tab: the model in 3D in the standard viewport, as the runtime draws it (see below) |
| Text | any other UTF-8 file without NUL byte in its first 8 KiB | encoding, line count, the first 400 lines |
| Binary | any other file | size; a grayscale view (in the standard front 2D viewport, details in the Inspector) when the size is a square number of bytes (a height map) |

- The parts without UI are in `CasaEngine.EditorServices/AssetPreview`: `AssetPreviewClassifier` (kind of a file), `AssetPreviewReader` (headers), `AssetPreviewGrayscale` (square byte maps).
- The UI is `CasaEngine.Editor/Controls/AssetPreviewPanel.cs`. A model is shown in a `WorldViewportPanel` over the preview world that `ModelPreviewViewport` builds (ADR-0307); an image, the six faces of a cube map, the pages of a bitmap font and a square binary map are shown as flat quads, one world unit per pixel, in a front 2D `WorldViewportPanel` over the preview world of `TexturePreviewWorld` (the mouse wheel zooms, by a factor of 1.1 per step; a middle button drag pans it and F frames it again; framed when the tab opens). Audio puts its details in the Inspector and keeps Play, Stop and the waveform (`WaveformEnvelopeSource`, as in the `.sound` document) in the tab; a single audio preview plays at a time in the editor (`EditorAudioPreviewPlayer`). Text, the other binary files and the collision mesh view keep their details in the tab.
- While a preview tab is the active document (`EditorDocumentKind.AssetPreview`), the Inspector shows its details for a model, an image, a cube map, a bitmap font and a square binary map (file name, the lines read from the file, the status line, the font sample and page list or the face order) and a short note for the other kinds; the Hierarchy has nothing to show.
- The tab owns what it loads (textures, model, font, audio voice) and releases it when it closes.

### glTF model preview

The 3D view of a `.gltf` or `.glb` shows the model as a game draws it (ADR-0290), in the standard viewport (ADR-0307): the editor camera and its controls ([viewport-camera-controls.md](viewport-camera-controls.md)), the grid, and the framing of the model when the tab opens. A click selects the model, so F frames it again; the model cannot be moved.

- `GltfModelPreview.Load` reads the file with `ModelLoader`, the loader the asset manager registers for `RiggedModel`, with the editor's asset content manager. The vertex colours (`COLOR_0`), the embedded and external images (PNG or JPEG), the skeleton and the animations are read as in a game.
- `GltfModelPreview.CreateComponent` wraps the model in a `SkinnedMesh` (`SetRiggedModel`, no handle taken) drawn by a `SkinnedMeshComponent`, with no material set by the preview: the default rendering of the skinned renderer applies, as for an entity on a `.model` that names the file without a material.
- The model is shown in its bind pose; no animation is played. The view keeps the neutral lighting of the previews.
- A file the runtime loader refuses (for example a required extension it does not support, or an image that is neither PNG nor JPEG) shows "The runtime cannot load this model (see the logs)." in the Inspector and no view; there is no fallback.
- The tab owns the `RiggedModel` and disposes it when it closes, after the viewport and the preview world.
- The `.staticModel` document below still reads its own asset, and the editor import into a `.staticModel` reads the file with the runtime reader and converts it (`RiggedModelToStaticModelConverter`, ADR-0298; tooling gets the same read, with no asset written, from `EditorAssetImportService.ReadStaticModel`, ADR-0320); it keeps the vertex colours in `colors` and writes each embedded PNG or JPEG image next to the model as `<model>-image-<index>.png` or `.jpg`, imported as a `.texture` like an external image (ADR-0299).
- Tests: `CasaEngine.Tests/Editor/GltfModelPreviewTests.cs` (the model read, the component, a refused file) and `GltfModelPreviewRuntimeParityGpuTests.cs` (the preview draws the same pixels as a game entity on a `.model` of the same file).

## `.texture`

`TextureAssetDocumentPanel` edits a `Texture` asset (ADR-0307). The tab is the linked image (`texture_asset_id`) drawn as a quad, one world unit per pixel, in the standard front 2D viewport (the mouse wheel zooms, by a factor of 1.1 per step; a middle button drag pans it and F frames it again; the image is framed when the tab opens), on the preview world that `TexturePreviewWorld` builds with an `EditorTexturePreviewComponent`. The texture name, file, status line, Save, Reload, the image file and the sampler fields are in the Inspector while the tab is the active document (`EditorDocumentKind.Texture`):

- the image is previewed;
- the sampler is edited: `texture_filter`, `address_u`, `address_v`, `address_w`, `max_anisotropy` (1 to 16). Every change builds a new `SamplerState`; the other sampler fields are kept;
- the fields the panel does not edit are kept on save, including the optional `generate_mipmaps` (ADR-0124, `docs/engine/texture-mipmaps.md`), which is set in the file;
- Save writes the file through `EditorAssetWriterService`; File > Save saves every modified texture document; Reload reads the file again. A modified document shows `*` in its tab title.
- On a document with unsaved changes, Reload first asks: **Discard changes** reads the file again and drops the changes and the history of the tab, **Cancel** (also Enter and Escape) keeps them. Without unsaved changes it reads the file at once. The same holds for the Reload button of the sound, static model, visual effect and animation clip documents.
- A modified texture document asks "save before losing changes?" when its tab is closed, when the editor quits and when another project is opened (`docs/editor/editor-message-boxes.md`).

The logic without UI is `CasaEngine.EditorServices/Textures/TextureAssetDocument.cs`.

## `.staticModel`

`StaticModelAssetDocumentPanel` shows a `StaticModel` asset in 3D and assigns its materials (ADR-0307). The tab is the model in the standard viewport (editor camera and its controls, grid, framing of the model when the tab opens; a click selects the model, so F frames it again; the model cannot be moved), on the preview world that `ModelPreviewViewport` builds. The model name, file, status line, Save, Reload and the rows below are in the Inspector while the tab is the active document (`EditorDocumentKind.StaticModel`):

- one row per mesh and per sub-mesh, with its material name and id, a picker restricted to `material` assets, and None to clear it;
- saving changes the material ids and writes vertices, indices, nodes and the other fields back unchanged. A mesh without slot metadata gets the values the loader fills in (`slot_name`, `material_slot_index`, `StaticModelMaterialSlots.EnsureMetadata`);
- Save, Reload, the save with File > Save and the `*` follow the texture document, and so does the question asked before the changes are lost.

The logic without UI is `CasaEngine.EditorServices/StaticModels/StaticModelAssetDocument.cs`.

A mesh may carry a `tangents` array next to `vertices`: one `{ "x", "y", "z", "w" }` entry per vertex, in the same order, written only for a mesh that has tangents. A mesh without it has no tangents and is drawn without its normal map. Decisions: see ADR-0123.

A mesh may also carry a `colors` array: one `[r, g, b, a]` entry of bytes (0-255, a display colour) per vertex, in the order of `vertices`, written only for a mesh that has vertex colours. With it, the vertex buffer gets a `Color` element (`VertexPositionNormalTextureColor`, or `VertexPositionNormalTextureTangentColor` with tangents) and the `_VertexColor` techniques of `LitForward.fx` and `LitPbr.fx` multiply the base colour by it, alpha included; shadow and depth passes ignore it. A count other than the vertex count, or an entry that is not four bytes, is reported with the mesh name and the mesh loads without vertex colours. A mesh without `colors` loads and draws as before. Decisions: see ADR-0299.

## `.skeletonAnim`

`AnimationClipPreviewPanel` plays an animation clip on a `.model` of the catalogue with the same skeleton (the first that lists the clip, otherwise the first one), in the standard viewport (ADR-0307). The events of the clip are saved by the tab, and only they (ADR-0557). The tab has `Mode: Clip` / `Mode: Blend`, Root Motion and, in the blend mode, Blend Weight above the view (ADR-0558); the source, the preview mesh and the status are in the Inspector (`EditorDocumentKind.AnimationClip`), and the playback, the time and the duration are in the bar of the Clip Timeline. Blend mixes the clip with the default clip of the model, or with its first other clip. The events are edited in the Events track of the Clip Timeline; the Inspector shows the selected event, with its sound and its surfaces, or the clip. The speaker button of the bar plays their sounds in this preview ([skeletal-animation-editor.md](skeletal-animation-editor.md)).

- The clip is played as an animation graph on the `SkinnedMeshComponent` of the preview entity, which animates through its own runtime, not through the `AnimationController` of the rigged model.
- The character is shown at scale 1, as an entity of a world shows it. The view frames the posed joints, with a margin, when the tab opens and on F (`WorldViewportPanel.FocusBoundsOverride`).
- Sample: `Projects/SkinnedAnimationSample` (a soldier and four clips).

## Writing a world from code

An entity object may contain an ordered `children` array of entity objects. This is separate from the `children_component` array on a scene component:

```json
{
  "name": "Rig",
  "root_component": { "name": "Root", "children_component": [] },
  "children": [{ "name": "Lamp", "root_component": "null", "components": [] }]
}
```

These are fragments: an actual entity and component contain their other required fields. Leaf entities omit `children`; older files without it remain valid. The same entity structure is used for inline world entities. The editor refuses changes inside referenced branches and moving a reference under another entity: edit the source `.entity` instead. A referenced root can be duplicated as another reference or removed with its reference preserved by undo.

The editor checks a referenced instance against its loaded state before saving the world, starting Play, or reloading scripts. If an edit cannot be saved in the world, a message names the affected entity; undo the edit and change the source asset instead. Saving the source asset does not prevent these operations. The next world load uses the updated source asset.

A tool that builds entities in code, without a running game, writes a `.world` file with `EditorWorldWriter.SaveWorld(World world, IReadOnlyList<Entity> entities)` (`CasaEngine.EditorServices`). It writes `world.FileName` under `EngineEnvironment.ProjectPath` in the format `SaveWorld(World)` writes: the same world-level keys in the same order, and one inline entity reference (empty `asset_id`) per entity, in list order. The file loads with `World.Load` and the editor saves it back unchanged.

- The entities are neither initialized nor added to the world, so entities whose components need the game to initialize (for example a `StaticModelComponent`) can be written offline. The world and the entities are left untouched.
- The world must hold no entity references yet: otherwise `InvalidOperationException`. A null world, list or entity throws `ArgumentNullException`.
- The caller sets the ids and names of the world, entities and components; a component without an id constructor gets a random id.
- Only inline entities are written; a reference to an `.entity` asset is not supported by this overload.

## Automation

| Option | Effect |
|---|---|
| `--set-texture-sampler <key>=<value>` | edits the opened `.texture`, saves it, and reports `Automation texture edit: <key>=<value read back from the saved file>` |
| `--set-static-model-material <mesh index>=<material id>` | assigns the material of a mesh of the opened `.staticModel`, saves it, and reports the id read back from the saved file; the file is restored at the end of the run (next bullet) |
| `--animation-clip-blend` | switches the opened `.skeletonAnim` to `Mode: Blend` once, and reports `Animation clip blend: blend: done` (or `refused` without a second clip); nothing is saved |

- The edited file is snapshotted as bytes and restored byte for byte at the end of the run, when the diagnostics file has been written (`GameEditor.RunAutomation`), and the asset is reloaded. This holds with `--keep-open` too: the file is back to its original bytes while the editor stays open.
- `--keep-open` keeps the editor open after the run and sets no exit code from the outcome ([remote control guide](editor-remote-control.md), D12 of [the review](../audits/retrodoc-review-remote-control-and-automation.md)).
- An invalid key, value, index or id writes `[Automation] Failed to update ...`, and the run exits with code 1 (without `--keep-open`).
- A malformed option, with no `=` or an empty side, is ignored when the arguments are parsed, like `--set-material-property` and `--set-particle-property`: the diagnostics then report `<none>` for that edit.
- Example: `CasaEngine.Editor.exe --project <project.json> --open-asset UI/Sprites/Ui.Menu.ButtonsTexture.texture --set-texture-sampler address_u=Wrap --diagnostics-out diag.txt`.

## `.sprite`

The `.sprite` document (ADR-0307) shows the sprite in the standard front 2D viewport (the mouse wheel zooms, by a factor of 1.1 per step; a middle button drag pans it and F frames it again), on the preview world of an `EditorSpritePreviewComponent`, framed when the tab opens and when the sprite is reloaded (not on each edit of a field). Two check boxes above the view, "Collisions" and "Hotspot", switch on the outlines of the collision shapes and the cross of the hotspot, which `EditorSpriteOverlayRenderer` draws on the MGUI layer of the viewport (`WorldViewportPanel.SetUiOverlay`), placed from the front 2D camera (`WorldViewportPanel.TryGetFront2dView`). The texture rectangle, origin, sockets and collisions are edited in the Inspector.

## Files changed by another program

Entity asset documents and read-only previews watch their file while their tab is open, and compare its content, not its date ([ADR-0627](../decisions/0627-a-file-changed-elsewhere-is-read-again-or-asked-about.md)). A write made by the editor is not an external change.

- A preview reads the file again. A bitmap font watches its descriptor only, not its page images.
- An unmodified entity document reads the file again; its undo history is cleared.
- A modified entity document keeps its edits and logs a warning. File > Save, and the save questions of closing, ask "Asset changed on disk" (Yes / No, default "No"). Without a Yes the file is not written: under automation, under remote control (`project.save` names the document) and after a "No".

UI screen documents follow the same rule with their own question.

## Save errors

When the world or the project file cannot be saved, whatever the error, the editor shows a message and keeps the world modified; it does not close. Only an out-of-memory or stack-overflow error is not caught.

## Limits

- The tile map (own view and painting tools) and the UI screen designer keep their own views, and the audio (`wav`, `ogg`, `.sound`, `.audioMixer`), text and non-square binary previews have no world to show, so they are not in the standard viewport (ADR-0307).
- An engine asset format without a document (`.model`, `.skeleton`, `.retargetProfile`, `.environment`, `.gameMode`, `.gameplayMode`, `.tileset`, `.buttonsMapping`, `.dialogue`, `.shader`) does not open; the automation reports it with exit code 1.
- A dock layout saved with one of these tabs restores it as "Panel unavailable".
