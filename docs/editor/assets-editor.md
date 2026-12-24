# Assets editor: import and the texture document

> **Status:** Implemented
> **Verified against:** `14837dac0`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How content gets into a project (importing files, what each kind of source produces, how the catalog is saved) and the `.texture` document: opening it, viewing the image, editing the sampler, saving, reloading and undoing.
> **Code:** `CasaEngine.EditorServices/EditorAssetImportService.cs`, `EditorAssetCatalogService.cs`, `EditorAssetWriterService.cs`, `Textures/TextureAssetDocument.cs`, `CasaEngine.Editor/Controls/TextureAssetDocumentPanel.cs`, `TexturePreviewWorld.cs`, `CasaEngine.Editor/Runtime/EditorTexturePreviewComponent.cs`, `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs` (`Import`, `TryImportOperation`), `CasaEngine.Editor/Controls/ContentBrowserPanel.cs` (`OnImportRequested`), `CasaEngine.Editor/GameEditor.cs` (`TryOpenTextureAsset`, `SaveCurrentProject`)

## Objective

Two jobs for someone who makes content. First, bring files that were made elsewhere (images, models, Tiled maps) into the project, so that they are in the asset catalog and usable by id. Second, open a `.texture` asset (the wrapper of an image that carries its sampler state), look at the image and change how it is sampled. The data and the loading rules are in the [engine guide](../engine/assets.md).

The Content Browser (browsing, renaming, moving, deleting, thumbnails) has its own page, [content-browser.md](content-browser.md); this guide only names it where the import starts there.

## Prerequisites

- A project is open in the editor. The import writes under the project folder and into its `AssetInfos.json`; the document edits a file of the project.
- The Content Browser panel is visible (it is part of the default layout: it shows in the screenshot below).
- For the document: a `.texture` file in the catalog. A `.texture` is made by the import of a model or of a Tiled map (below); a project can also bring its own.

## Access

### Import

- **Menu.** In the Content Browser, in the Grid view (the default), left-click the empty area of the content view to clear the selection, then right-click that empty area and choose "Import File...". The menu depends on the selection (`ContentBrowserPanel.OnAssetListRightClick`), not on what is under the pointer: while an item is selected (a `.texture` that was just opened by double-click stays selected), the menu is the item menu. The command is not in the menu of an item (that menu has Open, Rename, Duplicate, Copy, Cut, Copy Path, Show in Explorer, Properties, Delete).
- **File dialog.** Title "Import files into the Content Browser", several files at once. Filters: "Supported assets" (`*.tmx;*.tmj;*.png;*.jpg;*.jpeg;*.bmp;*.fbx`), "Tiled maps" (`*.tmx;*.tmj`), "All files (*.*)". The first filter is a hint, not a limit: choose "All files" to import a `.glb`, a `.gltf`, a `.tga`, a `.wav` or any other file.
- **Drag and drop.** Drop files from the operating system onto a folder of the Content Browser, or onto its content view (the current folder is then the target). A dropped folder is copied with its content; the files inside it are not registered (see the limitations, D22).

The files go into the folder shown by the Content Browser (menu) or the folder dropped on.

### The texture document

- **Double-click** a `.texture` file in the Content Browser. The editor routes the file by its extension (`GameEditor`, route `TryOpenTextureAsset`).
- **Start-up option** `--open-asset <relative path>` (the way the screenshot below was taken). The remote `asset.open` command refuses a `.texture`: it opens material, particle, UI screen, sound and entity assets only (`EditorRemoteAssetTypes.IsOpenable`).

There is one tab per file. Opening a `.texture` that is already open brings its tab to the front and keeps its unsaved changes: the file is not read into the open document again (`TryOpenTextureAsset` loads the document only when it creates the panel). A file that cannot be read does not open; the reason is a warning in the log.

## Interface

The document is a tab of the document area, next to "World Viewport", titled with the file name without its extension (`discs` for `Images/discs.texture`). A modified document shows ` *` after the title. The tab can be closed and floated; it cannot be auto-hidden.

- **Tab (the view).** The linked image drawn flat, one world unit per image pixel, on a grey background, framed when the tab opens and when the document is reloaded.
- **Inspector.** While the tab is the active document the Inspector shows, from top to bottom: the texture name in bold, the file path, a status line (empty until something happens), the buttons "Save" and "Reload", a "Search" box, then the categories "Image" and "Sampler". The Hierarchy has nothing for this document ("No hierarchy is available for the active editor.").

## Panels

| Panel | Role here |
|---|---|
| Tab named after the file | The image, in the standard front 2D viewport (a `WorldViewportPanel` on a preview world built by `TexturePreviewWorld`). |
| Inspector | Name, path, status, Save, Reload, search box, "Image" and "Sampler" categories. |
| Content Browser | Starts the import and opens the document by double-click. Documented on its own page. |
| Hierarchy | Empty for this document. |

The panel id of the tab starts with `panel_texture_asset_` (`EditorPanelIds.TextureAssetDocumentPrefix`).

## Actions

### Import

- **Import File...** Copies each chosen file into the target folder and registers it. If a file of the same name exists, the copy is named `<name> (1).<ext>`, then `(2)`... (`FileOperationService.GetUniqueDestinationPath`). An image whose bytes the target folder already holds, under its name or a numbered one (`ryu (1).png`, `ryu_2.png`), is not copied: a warning "Identical image already imported, reused:" names the file, which is catalogued if it was not, and undoing the import leaves it. When nothing else was chosen, the import makes no history entry (`FileOperationServiceTests`, not checked in the editor). The file dialog chooses files only.
- What each source produces:

| Source file | Written next to the copy | Catalog entries |
|---|---|---|
| An image (`.png`, `.jpg`, `.jpeg`, `.gif`, `.bmp`, `.tga`), a sound, any other file | Nothing else. The image is copied and catalogued as such; no `.texture` is made for it. | One, named after the file with its extension (for example `ryu.png`), type = the extension. |
| A Tiled map (`.tmx`, `.tmj`) | A `.tileMap`; one `.tileset` per tileset (file `<map>.tileset` and catalog name `<map>_TileSet` when there is one; with several, file `<tileset>.tileset` and name `<map>_<tileset>`); each tileset image copied, with a `.texture` wrapper (sampler `AnisotropicWrap`). Warnings are shown as "Imported Tiled map with warnings:". | The source file, the `.tileMap`, each `.tileset`, each image and each `.texture`. The catalog is saved at once. |
| A static model (`.gltf`, `.glb`, or a format that the Assimp converter accepts, such as `.fbx` or `.obj`) | A `.staticModel`; one `.material` per material of the model (the default "lit-diffuse" definition); the images it uses, copied (an image embedded in the file is written as `<model>-image-<index>.png` or `.jpg`, over an existing file of that name: D27, see the limitations), each with a `.texture` wrapper; DDS reflection cube maps are copied when a material uses reflection. | The source, the `.staticModel`, each `.material`, image and `.texture`. |
| A rigged model (more than one bone in use, or any animation) | A `.skeleton`; one `.skeletonAnim` per clip; a `.model` (the skinned mesh asset). When the source was converted, the geometry is kept as `<name>.glb`. | The source, the `.skeleton`, each clip, the `.model`, and the geometry `.glb` when the source was converted. |

- A model file that the reader of the runtime refuses is still copied and catalogued, nothing else is written, and the log tells why ("Model '<path>' is refused by the glTF reader of the runtime (see the error above), nothing is imported."). See the limitations.
- The `.texture` wrapper of a model or Tiled image has the image path with the extension changed. When a `.texture` of that name already samples another image (`wood.png` present, `wood.jpg` imported), the new image takes the next free name (`wood_2.jpg`, `wood_2.texture`) and the existing wrapper is not written. An image that is already in the target folder keeps its name. When the wrapper of its base name samples another image, a `.texture` of the folder that samples it is reused, else only the new wrapper takes a free name. When the wrapper of its base name is its own, it is written again (see the limitations). Importing an image whose bytes the folder already holds, under its name or a numbered one (`wood_2.png`, `wood (1).png`), reuses that file and its `.texture` and adds nothing (`EditorAssetImportServiceTests`).
- A Tiled import does not test whether its `.tileMap` and `.tileset` files already exist: importing a map over the files of another map of the same folder rewrites them (D26, see the limitations).
- After the import the catalog is saved when it changed. The import is one entry of the Content Browser history, named "Import": undoing it moves the created files to the Content Browser trash and removes the entries that the import added.
- The material template of the import (lit-diffuse or lit-PBR) has an option in `EditorAssetImportOptions`; the Content Browser always uses the default (lit-diffuse). No setting in the editor changes it.

### The texture document

- **Change a sampler field** in the "Sampler" category (see the next section).
- **Save** (Inspector button). Writes the file of the document, whether or not it is modified.
- **Reload** (Inspector button). Reads the file again, drops the unsaved edits without asking, empties the undo history of the document and frames the image again. The status line shows "Reloaded <path>".
- **Search** filters the rows of the Inspector.

## Editable properties

| Label | File key | Values | Notes |
|---|---|---|---|
| Image | `texture_asset_id` | read-only text | The file name of the catalogued image, or `<guid> (not in the asset catalog)`. The value is cut at the edge of the Inspector in the screenshot. |
| Filter | `texture_filter` | a member of MonoGame `TextureFilter` (drop-down) | |
| Address U, Address V, Address W | `address_u`, `address_v`, `address_w` | a member of `TextureAddressMode` (drop-down) | |
| Max anisotropy | `max_anisotropy` | integer from 1 to 16 | Out of range: the Inspector brings the value back into 1 to 16 (typing 20 gives 16). Only the automation option `--set-texture-sampler` refuses it. |

An edit builds a new sampler state that copies all the other sampler fields (`TextureAssetDocument.Clone`); the previous state is never altered. The fields that the document does not show are kept on save: `border_color`, `max_mip_level`, `mip_map_level_of_detail_bias`, `comparison_function`, `filter_mode` and the optional `generate_mipmaps` (set it in the file; see [texture-mipmaps.md](../engine/texture-mipmaps.md)). There is no default button. The wrapper that the import writes uses the sampler `AnisotropicWrap`.

The status line reports each change: "<key> = <value> (not saved)" (for example `texture_filter = Linear (not saved)`), "Cannot set <key>: <reason>" for a refused value, "Saved <path>", "Reloaded <path>". After an undo or a redo it shows "Sampler changed (not saved)" or "Sampler is as saved"; the choice between the two is inverted (see the limitations, D25).

## Workflow

Not replayed in the editor: only the opening of the document was (see Screenshots). The steps follow the code.

1. Open a project and find `Images/discs.texture` in the Content Browser.
2. Double-click it. The tab `discs` opens, the image is framed, the Inspector shows the sampler.
3. Change Filter from Point to another value. The tab shows ` *` and the status line says "texture_filter = <value> (not saved)".
4. Click Save, or use File > Save. The tab loses its ` *` and the status line says "Saved Images\discs.texture".
5. To go back before saving: undo (see below), or click Reload.

To import: in the Grid view (the default), left-click the empty area of the Content Browser to clear the selection, right-click it, choose "Import File...", pick the files, confirm. The new files show in the folder and in the catalog.

## Shortcuts

- **Ctrl+S** runs File > Save (`GameEditor`, `SaveCurrentProject`, with the guards of the menu: refused during a Play session, and with no project open). It saves every modified document, the world and the catalog, not only the texture document.
- No other shortcut belongs to this tool in the code read. The viewport keys (zoom included) are in the limitations.

## Saving

- **Save button** (`TextureAssetDocumentPanel.TrySaveLoadedAsset`): writes the `.texture` through `EditorAssetWriterService.SaveAsset`: `id`, `name`, `texture_asset_id`, `generate_mipmaps` (only when true) and the whole `sampler_state`, indented. The file is truncated and rewritten in place, with no temporary file.
- **File > Save** (`SaveCurrentProject`) saves every modified texture document (an unmodified one is not written), the other documents, the world, and writes `AssetInfos.json` (`EditorAssetCatalogService.Save`). The Save button does not write the catalog.
- A modified document asks "save before losing changes?" when its tab is closed, when the editor quits and when another project is opened: see [editor-message-boxes.md](editor-message-boxes.md).
- Saving a `.texture` does not reload anything in a world that is already open: `GameEditor.OnEditorAssetSaved` has branches for `.sprite`, `.anim2d`, `.particle`, `.audioMixer` and `.material` only. What an open world shows after a texture is saved was not checked.

## Undo and redo

Every sampler edit is an entry of the history of the document, labelled `Set Texture <key>` in the Undo and Redo menu items (for example `Set Texture texture_filter`). An edit that does not change the value records nothing. Undo and redo rebuild the Inspector rows. The history is the editor history ([editor-history.md](editor-history.md)); Reload empties it, Save does not. The import is not in the document history: it is an "Import" entry of the Content Browser history. Not replayed in the editor.

## Limitations

Defects of [the review](../audits/retrodoc-review-assets.md) that touch the behaviour described here:

- **View, D17.** The code comment says the image is shown "in the standard front 2D viewport (pan, zoom, F)". The view has neither panning nor the F key: the preview world is a world override, so the 3D controller runs with free movement off and returns no navigation. Only the mouse wheel acts (zoom by a factor of 1.1 per wheel step), and the framing happens when the document opens and when it is reloaded. The same error is in [D35 of the sprite review](../audits/retrodoc-review-sprites.md) for the sprite view. [asset-documents.md](asset-documents.md) said the same and is corrected.
- **Errors, D1.** A `.texture` with a missing key does not open and the log says "Cannot read texture '<full path>': <message>"; the message of the `NullReferenceException` or `ArgumentNullException` does not name the key. `sampler_state` needs all ten keys.
- **Import of a refused model, D16.** The source file is copied into the project, catalogued, and the catalog is saved; only the derived assets are not written. An exception in the middle of an import leaves the entries already added in the catalog in memory, without a save at that point; the next save of the catalog writes them, whether or not their files were all written.
- **Writing in place, D8 (open question).** The `.texture`, every other document and `AssetInfos.json` are written by opening the existing file for writing (`File.CreateText`), which truncates it first. An interruption during the write could leave a truncated file; no temporary file is used.
- **Order of the catalog, D9.** `AssetInfos.json` lists entries in the enumeration order of a dictionary; the order can change between two saves without any change of content.
- **Sampler states, D19.** Each edit allocates a new `SamplerState` and none of the earlier ones is disposed. The cost is one object per edit.
- **Folder import, D22.** Dropping a folder copies its files (`FileOperationService.Import` calls its private `CopyDirectory`) and does not call `EditorAssetImportService.ImportFile` on them, whereas a dropped file does. The files of an imported folder are not registered in the catalog, and no Tiled map or model inside it is converted. See [the review](../audits/retrodoc-review-assets.md).
- **Tiled import over another map, D26.** The `.tileMap` path is the path of the copied map with the extension changed, and a `.tileset` name is unique within one import only (`EditorAssetImportService.ImportTiledMapDocument`, `CreateTileSetFileName`); `EnsureAssetInfo` returns the existing entry of each path and the file is written again. Importing `level.tmj` into a folder where `level.tmx` was already imported rewrites `level.tileMap` and, when the map has one tileset, `level.tileset`. A map with several tilesets rewrites the `<tileset>.tileset` of the same name that another map of the folder brought, and that file keeps its id. Not reproduced in the editor nor by a test. See [the review](../audits/retrodoc-review-assets.md).
- **Embedded model image over an existing file, D27.** An image embedded in a model is written as `<model>-image-<index>.png` or `.jpg` next to the model even when a file of that name already exists (`EditorAssetImportService.ImportTexture` writes the bytes with `File.WriteAllBytes`; the uniqueness test ignores a file that has the path of the source). Importing `hero.glb` into a folder that already holds `hero-image-0.png`, for example brought by `hero.gltf`, rewrites that file and its `hero-image-0.texture`; both keep their ids, so the other model shows the new image. Not reproduced in the editor nor by a test. See [the review](../audits/retrodoc-review-assets.md).
- **Status line after undo and redo, D25.** `TextureAssetDocumentPanel.OnDocumentChanged` reads `IsModified` before the dirty state follows the undo or the redo. After an edit then an undo it says "Sampler changed (not saved)" although the document is back to the saved state; after the redo it says "Sampler is as saved" although it is modified. The ` *` of the tab is updated afterwards and is right. Not replayed in the editor. See [the review](../audits/retrodoc-review-assets.md).
- **A re-import resets the sampler.** Importing a model or a Tiled map that uses an image already in the target folder, when the `.texture` of the same base name samples that image, writes that `.texture` again: it keeps its id, and its sampler goes back to `AnisotropicWrap` (`EditorAssetImportService.ImportTexture`). Not reproduced in the editor nor by a test.
- **No `.texture` for a plain image.** The import writes a `.texture` only for the images that a model or a Tiled map uses. The editor has no action that wraps a single imported image; no other creation path of a `.texture` was found in the editor code.
- Not verified in the editor: the edit, save, reload and undo of a sampler field (only the opening was done), the import dialog and drag and drop (the operating system dialog is out of reach of the automation), and any import of a model or of a Tiled map (read in the code and in the tests `EditorAssetImportServiceTests`, `TiledMapContentImportTests`).

## Screenshots

- [assets-texture-document.png](../images/editor/assets-texture-document.png): the `discs` document of a copy of `Projects/SpriteDrawOrderSample`. It shows the tab `discs` beside "World Viewport", the red, green and blue discs of the sheet image on a grey background, the Inspector (name `discs`, path `Images\discs.texture`, "Save" and "Reload", "Search", category "Image" with the image path cut at the edge, category "Sampler": Filter Point, Address U, V and W Clamp, Max anisotropy 4), the Hierarchy message and the Content Browser grid of the copy (folder `Images`, `AssetInfos.json`, `DrawOrderWorld.world`, `README.md`, `SpriteDrawOrderSample.json`; the last label is cut in the capture).
- Manual screenshot to take: the "Import files into the Content Browser" dialog and the Content Browser menu with "Import File...". They come from the operating system dialog and a context menu, which the automation does not reach.

## Links

- Engine guide: [../engine/assets.md](../engine/assets.md); mipmaps: [../engine/texture-mipmaps.md](../engine/texture-mipmaps.md).
- Related editor pages: [asset-documents.md](asset-documents.md) (the `.texture` document in the family of documents without a dedicated editor, the preview of images and the automation options), [sprites-editor.md](sprites-editor.md) (the sprite that names a `.texture`), [editor-history.md](editor-history.md), [editor-message-boxes.md](editor-message-boxes.md), [editor-remote-control.md](editor-remote-control.md).
- Architecture: [../architecture/assets.md](../architecture/assets.md).
- Review: [retrodoc-review-assets.md](../audits/retrodoc-review-assets.md).
- ADR: [0120](../decisions/0120-preview-and-edit-documents-for-assets-without-one.md) (documents for assets without an editor), [0124](../decisions/0124-a-texture-asset-can-ask-for-its-mipmap-chain.md), [0298](../decisions/0298-one-gltf-reader-for-the-game-and-the-editor.md) (one glTF reader for the game and the editor), [0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md).
