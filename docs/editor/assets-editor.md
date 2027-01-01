# Assets editor: import and the texture document

> **Status:** Implemented
> **Verified against:** `e249e3dc2` + this change; material sharing between models against `2c0093922` + this change; the rig import next to files of the same name against `0a13dc7c7` + this change; the undo of an import against `ab9297f65` + this change; the refused `.gltf` and the packed `.glb` against `4ad79fe46` + this change; the remembered source of a model against `7b79950c3` + this change; the reimport of a model against the change that adds it (tests, not replayed in the editor); the kept `.texture` of an import against `b896796ed` + this change (tests); the removal of the reimport copies against `d58f1fe2b` + this change (tests); the question about a model that is already there against the change that adds it (tests, not replayed in the editor); a selection with a file that fails against the change that adds it (tests, not replayed in the editor)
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
- **File dialog.** Title "Import files into the Content Browser", several files at once. Filters: "Supported assets" (`*.tmx;*.tmj;*.png;*.jpg;*.jpeg;*.bmp;*.fbx;*.gltf;*.glb`), "Tiled maps" (`*.tmx;*.tmj`), "All files (*.*)". The first filter is a hint, not a limit: choose "All files" to import a `.tga`, a `.wav`, an `.obj` or any other file.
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

- **A model that is already there.** For **Import File...** and for a drop: when the target folder holds a model source of the same name as a chosen file (`.gltf`, `.glb`, `.fbx`, `.dae`, `.obj`) and the model made of it, a question comes before anything is written, identical file or not. It lists all such files at once. **Replace** reimports each model from the chosen file, which becomes the remembered source (see "Reimport" below; each reimport is its own history entry); the other files of the selection are imported. During Play it is refused, and only the other files are imported. **Keep Both**, the default, imports everything under free names, as below. **Cancel**, or Escape, imports nothing. A file dialog cannot be driven by the tests: they check the shared path of both entry points (`ContentBrowserImportConflictTests`). The names are compared without case, as Windows does. Two chosen files of the same name are both named by the question, and **Replace** does nothing for them: nothing is written over. **Replace** with the project's own copy of the source leaves the remembered original file as it was.
- **Import File...** Copies each chosen file into the target folder and registers it. If a file of the same name exists, the copy is named `<name> (1).<ext>`, then `(2)`... (`FileOperationService.GetUniqueDestinationPath`). An image whose bytes the target folder already holds, under its name or a numbered one (`ryu (1).png`, `ryu_2.png`), is not copied: a warning "Identical image already imported, reused:" names the file, which is catalogued if it was not, and undoing the import leaves it. When nothing else was chosen, the import makes no history entry (`FileOperationServiceTests`, not checked in the editor). The file dialog chooses files only.
- What each source produces:

| Source file | Written next to the copy | Catalog entries |
|---|---|---|
| An image (`.png`, `.jpg`, `.jpeg`, `.gif`, `.bmp`, `.tga`), a sound, any other file | Nothing else. The image is copied and catalogued as such; no `.texture` is made for it. | One, named after the file with its extension (for example `ryu.png`), type = the extension. |
| A Tiled map (`.tmx`, `.tmj`) | A `.tileMap`; one `.tileset` per tileset (file `<map>.tileset` and catalog name `<map>_TileSet` when there is one; with several, file `<tileset>.tileset` and name `<map>_<tileset>`); each tileset image copied, with a `.texture` wrapper (sampler `AnisotropicWrap`). Warnings are shown as "Imported Tiled map with warnings:". | The source file, the `.tileMap`, each `.tileset`, each image and each `.texture`. The catalog is saved at once. |
| A static model (`.gltf`, `.glb`, or a format that the Assimp converter accepts, such as `.fbx` or `.obj`) | A `.staticModel`; one `.material` per material of the model (the default "lit-diffuse" definition); the images it uses, copied (an image embedded in the file is written as `<model>-image-<index>.png` or `.jpg`; a file of that name or a numbered one with the same bytes is reused, another content takes the next free name), each with a `.texture` wrapper; DDS reflection cube maps are copied when a material uses reflection. | The source, the `.staticModel`, each `.material`, image and `.texture`. |
| A rigged model (more than one bone in use, or any animation) | A `.skeleton`; one `.skeletonAnim` per clip; a `.model` (the skinned mesh asset). When the source was converted, or is a `.gltf` that cites a buffer or an image in another file, the geometry is kept as a self-contained `<name>.glb` ([ADR-0517](../decisions/0517-a-gltf-that-cites-other-files-gives-a-rig-one-packed-glb.md)); the copied `.gltf` stays beside it but cannot be opened by itself. No file of another content is rewritten: an identical `.glb` or `.model` is reused, else the new one takes the next free name (`hero_2.glb`, `hero_2.model`); a skeleton or a clip is reused only when the model imported again already uses it. | The source, the `.skeleton`, each clip, the `.model`, and the geometry `.glb` when the source was converted or packed. |

- A `.gltf` that cites a buffer or an image that cannot be imported imports nothing, static or rigged, also when the reader would accept it: the copy and its catalog entry are taken back, the other files of the selection are imported, and an error names each such file once. The source and the files the project already had are not touched. A cited file cannot be imported when:
  - it is cited by an absolute path or a URL ("'C:/textures/skin.png' is not a path relative to the .gltf"), is missing ("'hero.bin' is missing") or is held by another program ("cannot be read");
  - a buffer is shorter than it declares ("is truncated (50 bytes instead of 68)");
  - the source image of a texture is empty, is neither PNG nor JPEG by its first bytes (whatever its extension), or has no end (the `IEND` chunk of a PNG, the `FF D9` marker of a JPEG after its first scan; bytes after the end are accepted). An image that only an extension (`EXT_texture_webp`, `KHR_texture_basisu`) or no texture cites is not checked on its content, and goes into the packed `.glb` as it is, so a WebP, KTX2 or DDS image with a PNG or JPEG fallback imports; a WebP, KTX2 or DDS image that is the source of a texture is left to the reader;
  - a texture has no image but WebP, KTX2 or DDS ones and the reader refuses the file for it: the error says "'skin.webp' is a WebP image, which is not supported".
- Any other model source that gives no model imports nothing either: the copy and its entry are taken back and the error says "'hero.fbx' is not imported: <why>.", naming the extension or the image when the reader refuses for one of them. An image is named only when the reader refuses for a texture, a GIF, BMP or TGA one as a format that is not supported. In a `.glb`, whose images are inside the file, the faulty image is not named. This covers a `.gltf` or `.glb` that the reader of the runtime refuses (a required extension it does not know, an image it cannot load, more than 127 joints, a cut file...), a `.fbx`, `.dae`, `.obj`... whose converted `.glb` it refuses, and a file of any of these formats it accepts but from which the static converter makes no model (a node with a skewed matrix). The source and the files the project already had are not touched.
- **Morph targets.** Use `.glb` or `.gltf` for a model with morph targets: they are kept there for a static model. A model converted from another format (`.fbx`, `.dae`...) is imported without its morph targets, with a warning that names the file and counts them on each mesh: the export of AssimpNetter ends the process on them. A `.dae` with a morph controller is not read by AssimpNetter at all: its import fails.
- **One file that fails never takes the others with it** ([ADR-0526](../decisions/0526-an-import-keeps-the-files-that-can-be-imported.md)). Whatever fails for a chosen file or folder (a conversion that cannot read it, a Tiled map with a missing image halfway, a refusal above), only what was written for it is taken back: its files, catalog entries and import record. What it shares with another file of the selection, such as an image, stays for that file. One error box gives each reason, then "Imported:" and "Refused:" with the file names ("Imported: none" when nothing was). Undo removes what was imported and Redo puts it back; when every file is refused there is no history entry.
- The `.texture` wrapper of a model or Tiled image has the image path with the extension changed. When a `.texture` of that name already samples another image (`wood.png` present, `wood.jpg` imported), the new image takes the next free name (`wood_2.jpg`, `wood_2.texture`) and the existing wrapper is not written. An image that is already in the target folder keeps its name. **An import never writes a `.texture` that is already there** ([ADR-0532](../decisions/0532-an-import-never-rewrites-a-texture.md)): a catalogued `.texture` of the folder that samples the image is used as it is, with its sampler, the one of the base name first. One of the base name that samples the image but has no catalog entry is used too and gets an entry under its own id, unless another asset has that id. In every other case (another image, a file that cannot be parsed, an id already taken) the file is left, the new wrapper takes a free name and a warning goes to the log. A `.texture` that another program holds, under the base name of the image, refuses the file and names it. Undoing the import removes the entry it added, never the file that was there. Importing an image whose bytes the folder already holds, under its name or a numbered one (`wood_2.png`, `wood (1).png`), reuses that file and its `.texture` and adds nothing (`EditorAssetImportServiceTests`).
- A Tiled import never rewrites a `.tileMap` or a `.tileset` of another content. The file of that name, or one of its numbered copies (`level_2.tileMap`), that already holds the same document (id and name aside) is reused and nothing is written; else the new file takes the next free name, and its catalog name the same number. A catalog entry whose file is gone keeps its id. The same rule holds for the `.staticModel` file of a model and for its embedded images. A `.material` file is reused only when the model imported again already uses it: two models of a folder that describe a material alike keep one each (`Paint.material`, `Paint_2.material`), so retouching one does not change the other. A tool that imports again into a folder it did not empty therefore gets a numbered file when the content changed (`EditorAssetImportServiceTests`).
- After the import the catalog is saved when it changed. The import is one entry of the Content Browser history, named "Import": undoing it moves to the Content Browser trash the files that the import wrote, and only those (a file another program put in the folder meanwhile stays, and so does its folder), and removes the entries that the import added.
- The import of a model also remembers where it came from, to import it again later ([ADR-0513](../decisions/0513-an-imported-model-remembers-its-source-in-two-files.md)). `ImportSources.json`, at the root of the project, lists what the import produced and can be committed. The full path of the chosen file stays on this computer, in `.casaeditor/import-sources.editor.json`: the editor first creates `.casaeditor/.gitignore`, or adds the line `import-sources.editor.json*` to it (again if a `!` rule follows it), so that git does not take the file. If that line cannot be written, or the `.gitignore` is not UTF-8 text, the path is not kept and a warning says so; the model is imported all the same. **Limit:** if `import-sources.editor.json` is already tracked by git, the ignore line has no effect and the editor cannot remove it from git.
- **Reimport and Reimport From...** The right-click menu of a model (`.staticModel`, `.model`) and of the source copy it was imported from (`.gltf`, `.glb`, `.fbx`, `.dae`, `.obj`) reads the source again and writes the model in place, keeping its asset id, so the worlds that show it follow ([ADR-0514](../decisions/0514-a-reimport-follows-the-source-and-keeps-what-the-author-changed.md)). **Reimport** takes the file it was imported from, as remembered on this computer, and asks for it when it is not known or no longer there; **Reimport From...** always asks, for a file with the same extension. What the author changed is kept (a material, a texture link, a material chosen for a part, the events of a clip); a message lists what was updated, added, kept and no longer used, with every note and warning. "Already up to date." means nothing changed, and leaves no history entry. It is refused during Play (also paused), when a document with unsaved changes would be written over (save or close it), when a file the source cites is missing, when several sources may have made the model (the message names them), and when the source changed from static to rigged or back. When the import did not make the model file, the editor asks first: a new model is made and the worlds keep showing the old one. The whole reimport is one entry of the Content Browser history, named "Reimport": undo puts the former files back and removes the added ones. A refused undo or redo leaves the entry in the history; when a file was changed or removed since, the box offers to forget the step ([content-browser.md](content-browser.md)). A converted `.glb` that the reimport writes again because the source changed is named in the notes when you had changed it by hand. The open documents follow: an unchanged material is read again and its history emptied, the pictures of the texture documents and image previews are decoded again, and text still being typed in a document counts as an unsaved change. When the new model cannot be loaded, the files are put back at once. When they cannot be put back either, the new files stay, the reimport stays in the history so that an undo can try again, and the message says where the copies are. The former contents are also kept in `.editor-trash/reimport/`. They serve the undo and redo, so the editor deletes those it made when it closes and when you open a project, which empties the history ([ADR-0525](../decisions/0525-the-copies-of-a-reimport-live-as-long-as-the-history.md)). A cancelled close deletes nothing. Copies left by an editor that stopped abruptly, those of another editor open on the same project, those an error message told you to use, and a copy you changed are never deleted.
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

- **Save button** (`TextureAssetDocumentPanel.TrySaveLoadedAsset`): writes the `.texture` through `EditorAssetWriterService.SaveAsset`: `id`, `name`, `texture_asset_id`, `generate_mipmaps` (only when true) and the whole `sampler_state`, indented. The new content is written beside the file, then takes its place: a save that fails or is stopped leaves the old file whole ([ADR-0528](../decisions/0528-a-project-file-is-written-beside-the-old-one.md)). A file another program holds is not saved.
- **File > Save** (`SaveCurrentProject`) saves every modified texture document (an unmodified one is not written), the other documents, the world, and writes `AssetInfos.json` (`EditorAssetCatalogService.Save`), its entries sorted by name ([ADR-0633](../decisions/0633-the-asset-catalog-is-written-by-name.md)). The first save of a project whose catalog is in another order therefore rewrites most of the file. The Save button does not write the catalog.
- A modified document asks "save before losing changes?" when its tab is closed, when the editor quits and when another project is opened: see [editor-message-boxes.md](editor-message-boxes.md).
- Saving a `.texture` does not reload anything in a world that is already open: `GameEditor.OnEditorAssetSaved` has branches for `.sprite`, `.particle`, `.audioMixer` and `.material` only. What an open world shows after a texture is saved was not checked.

## Undo and redo

Every sampler edit is an entry of the history of the document, labelled `Set Texture <key>` in the Undo and Redo menu items (for example `Set Texture texture_filter`). An edit that does not change the value records nothing. Undo and redo rebuild the Inspector rows. The history is the editor history ([editor-history.md](editor-history.md)); Reload empties it, Save does not. The import is not in the document history: it is an "Import" entry of the Content Browser history. Not replayed in the editor.

## Limitations

Defects of [the review](../audits/retrodoc-review-assets.md) that touch the behaviour described here:

- **View, D17.** The code comment says the image is shown "in the standard front 2D viewport (pan, zoom, F)". The view has neither panning nor the F key: the preview world is a world override, so the 3D controller runs with free movement off and returns no navigation. Only the mouse wheel acts (zoom by a factor of 1.1 per wheel step), and the framing happens when the document opens and when it is reloaded. The same error is in [D35 of the sprite review](../audits/retrodoc-review-sprites.md) for the sprite view. [asset-documents.md](asset-documents.md) said the same and is corrected.
- **Errors, D1.** A `.texture` with a missing key does not open and the log says "Cannot read texture '<full path>': <message>"; the message of the `NullReferenceException` or `ArgumentNullException` does not name the key. `sampler_state` needs all ten keys.
- **Interrupted import, D16** (fixed for the Content Browser: a file that fails leaves nothing, see above). A caller of `EditorAssetImportService.ImportFile` other than the Content Browser still keeps the entries added before an exception.
- **Interrupted saves.** The documents saved through `EditorAssetWriterService`, `AssetInfos.json`, the project file, collision meshes and screen XAML are written to `<name>.<guid>.tmp` then moved over the file ([ADR-0528](../decisions/0528-a-project-file-is-written-beside-the-old-one.md)); the Content Browser hides `.tmp`. An editor stopped during a write can leave such a file; it is never catalogued, and copying or importing its folder leaves it behind. A save does not keep the file's creation date, its own permissions or attributes, or a link: a hard or symbolic link is replaced by a real file.
- **Sampler states, D19.** Each edit allocates a new `SamplerState` and none of the earlier ones is disposed. The cost is one object per edit.
- **Folder import, D22.** Dropping a folder copies its files (`FileOperationService.Import` calls its private `CopyDirectory`) and does not call `EditorAssetImportService.ImportFile` on them, whereas a dropped file does. The files of an imported folder are not registered in the catalog, and no Tiled map or model inside it is converted. See [the review](../audits/retrodoc-review-assets.md).
- **Status line after undo and redo, D25.** `TextureAssetDocumentPanel.OnDocumentChanged` reads `IsModified` before the dirty state follows the undo or the redo. After an edit then an undo it says "Sampler changed (not saved)" although the document is back to the saved state; after the redo it says "Sampler is as saved" although it is modified. The ` *` of the tab is updated afterwards and is right. Not replayed in the editor. See [the review](../audits/retrodoc-review-assets.md).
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
