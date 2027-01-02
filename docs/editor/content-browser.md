# Content Browser

> **Status:** Implemented
> **Verified against:** `463c8f54e`; right-click in Details view and a failed move or copy and Delete on the root and thumbnail eviction, read warnings and open screens against `e249e3dc2 + this change`; a catalog that cannot be saved against `01c35f232 + this change`; the sound, mixer and particle creations against `c41fcd8ff` + this change; the gameplay mode creation against `c981ecd8a` + this change; the copy of a material graph against the change that adds it (tests, not replayed in the editor); the tooltip preview against `a3728cc58` + this change; the reimport of a model against the change that adds it (tests, not replayed in the editor); the question about a model that is already there against the change that adds it (tests, not replayed in the editor); a selection with a file that fails against the change that adds it (tests, not replayed in the editor); the users named by the delete question against the change that adds it (code, build, tests; in the editor: one used sprite deleted and restored); **Find Users** against the change that adds it (code, build, tests; in the editor: one used sprite); the search, the hidden folders, the watcher and the import of a dropped folder against the change that adds them (tests); the drag of a multiple selection against the change that adds it (code, build, tests; in the editor with `input.replay`); the drop on a folder inside another drop target against the change that fixes it (code, build, tests; in the editor with `input.replay`); **Create Material** on a `.matdef` file against the change that adds it (tests; in the editor: one material created, 2027-01-02)
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The Content Browser panel: a folder tree and a grid or details list of the project files, search, the file and folder menus, file operations that the editor can undo, thumbnails, drag and drop out of the panel, and what opening a file does.
> **Code:** `CasaEngine.Editor/Controls/ContentBrowserPanel.cs`, `CasaEngine.Editor/ContentBrowser/` (`ContentBrowserConfig`, `ContentBrowserItemQuery`, `ContentItemDisplay`, `Controls/ContentContextMenu`, `Controls/InlineRenameOverlay`, `Models/ContentItem`, `Services/FileOperationService`, `Services/ContentBrowserTrashService`, `Services/RestoredScreenReferences`, `Services/ThumbnailCache`, `Services/SpriteSceneThumbnailRenderer`, `Services/ParticleSceneThumbnailRenderer`, `Views/GridView`, `Views/DetailView`), `CasaEngine.Editor/Controls/AssetPreviewPanel.cs`, `CasaEngine.Editor/GameEditor.cs` (`GetOrCreateContentBrowserContent`, `OnContentBrowserFileOpened`, `TryOpenEditorAsset`, `TryOpenAssetPreview`)

## Objective

Find, organise and open the files of the project without leaving the editor. The panel shows the project folder as a tree and the content of the selected folder as a grid of thumbnails or as a list. From it you open a file in its editor, create, rename, move, copy and delete files and folders, bring files in from outside, and drag a file onto the world.

Decisions: [ADR-0184](../decisions/0184-backfill-content-browser.md) (the panel; the code departs from it on several points, among them thumbnails are 96 wide, not 128 (`ContentBrowserConfig`); the grid is a `VirtualizingWrapPanel`, not an `MGUniformGrid` (`GridView`); errors go through the editor's message queue, not a modal window (`ContentBrowserPanel.Update`); see point 26 of [the review](../audits/retrodoc-review-content-browser.md)), [ADR-0238](../decisions/0238-backfill-sprite-viewer-and-thumbnails.md) (sprite thumbnails), [ADR-0143](../decisions/0143-every-modified-document-asks-before-its-changes-are-lost.md) (open documents). No OpenSpec spec describes the panel.

## Prerequisites

- A project is open. The panel shows the folder of the project (`ContentBrowserPanel.GetConfiguredRootPath`). With no project folder, or a folder that does not exist, the tree and the list stay empty.
- Thumbnails of `.sprite` and `.particle` files are drawn only when the panel is created with the editor runtime, which is how `GameEditor` creates it (`GetOrCreateContentBrowserContent`).

## Access

- The panel is the **Content Browser** tab of the editor shell, in the bottom tab group next to **Logs**. It is created when the editor starts and made the active tab once a project is loaded. The **Windows** menu has no entry for it; its tab can be closed, and the layout commands of that menu (**Save Layout**, **Load Layout**, **Reset Layout**) are described in [editor-workspace-layouts.md](editor-workspace-layouts.md).
- A remote editor lists it with `panel.list` as `panel_content_browser` (see "Remote control").
- The tab title gets ` *` when the Content Browser history is modified (`GameEditor.GetContentBrowserTitle`). It was seen after a rename and gone after the undo of that rename (see "Undo and redo"). No save clears it: the mark stays for the session after any operation that is not undone back to the first revision, and goes at the reload of a project ([D22](../audits/retrodoc-review-content-browser.md)).

## Interface

The panel has a toolbar on top, the folder tree on the left, a splitter, and the content of the current folder on the right.

Toolbar, from left to right:

- four icon buttons: Back, Forward, Parent folder and Refresh. They show their icon, and their name in a tooltip;
- the breadcrumb of the current folder: one button per folder from the project root, separated by `>`. A click on a segment goes to that folder;
- a search box with the placeholder **Search...** (200 characters at most);
- a drop-down with two choices, **Grid** (the default) and **Details**.

![The Content Browser in Grid view on the Images folder of the sample: sprite and PNG thumbnails, and a generic icon for the texture file](../images/editor/content-browser-grid-view.png)

![The same panel in Details view, with the columns Name, Type, Size and Modified](../images/editor/content-browser-detail-view.png)

### The tree

The tree lists the folders of the project, the root expanded. A click selects a folder and shows its content. Folders are shown unless they are hidden (see "Hidden and excluded items").

### Grid view

Each file or folder is a card with a thumbnail or an icon and its name (names longer than 28 characters are cut with an ellipsis). The cards are laid out by a virtualised wrap panel, so only the visible rows are built. An empty folder shows "This folder is empty". Hovering a card for about 180 ms shows a tooltip with the name, "Type: …", "Path: …", "Size: …", "Dimensions: …" (textures only, "loading..." until the thumbnail is read; it stays "loading..." for `.tga`, `.dds` and an unreadable image, [D23](../audits/retrodoc-review-content-browser.md)) and "Modified: …". Above the text, a large preview is shown only when the item has a real thumbnail: a folder, a type with no thumbnail, and a thumbnail that failed or is not ready yet show the text alone, never the icon of the type. A thumbnail that arrives while the tooltip is open appears in it, and one that leaves the cache disappears from it. The tooltip is as tall as its content, with or without the preview, up to 600 pixels or the height of the screen, and grows up to 480 pixels wide so that no line is cut.

### Details view

A list with the columns **Name**, **Type**, **Size** and **Modified** (`yyyy-MM-dd HH:mm`), each sortable by a click on its header, preceded by an icon column. The size of a folder is blank. Rows carry the same tooltip as the cards. An empty folder shows the same text as the grid.

### Order, types and names

Folders come first, then files, each group sorted by name without regard to case. The type of a file comes from its extension (`ContentItem`): `.png`, `.jpg`, `.jpeg`, `.bmp`, `.tga`, `.dds` are Texture; `.sprite` Sprite; `.particle` Particle; `.sound`, `.wav`, `.ogg` Sound; `.world` World; `.material` Material; `.model`, `.staticModel`, `.fbx`, `.obj`, `.gltf`, `.glb`, `.dae`, `.x` Model; `.tileMap` TileMap; `.audioMixer` Audio Mixer; `.cs` Script; `.fx`, `.hlsl`, `.fxh` Shader; `.spritefont`, `.ttf`, `.otf` Font; `.scene` Scene; `.entity`, `.prefab` Prefab; `.anim`, `.animation` Animation. Any other extension gets an "unknown" icon and its extension in capitals as the type label (for example `.texture` shows `TEXTURE`, `.cutscene` shows `CUTSCENE`, `.uiscreen` shows `UISCREEN`).

Sizes are formatted as `B`, `KB`, `MB` or `GB` with one decimal and the decimal separator of the system culture (`ContentItemDisplay.FormatSize`).

### Hidden and excluded items

The tree and the list skip names that start with `.`, the folders `bin`, `obj`, `.git`, `.casaeditor` and `.vs`, and the extensions `.meta` and `.tmp` (`ContentBrowserConfig`, `ContentBrowserPanel.ShouldIncludeItem`). The scan itself ignores `bin`, `obj`, `.git`, `.vs` and `.idea` (`FileSystemScanner`). The editor's own trash folder `.editor-trash` is hidden by the dot rule.

### Search

Typing in the box filters live. A non-empty text matches the names that contain it, without regard to case, in the current folder **and in every folder under it**; the results appear in the same list, folders first. A folder or file that the panel does not show, such as the editor trash or `.casaeditor`, is not searched. Clearing the box shows the current folder again.

## Panels

| Panel | What it shows | Code |
|---|---|---|
| Content Browser (tool tab) | The toolbar, the tree and the list described above. | `GameEditor.GetOrCreateContentBrowserContent`, `ContentBrowserPanel.CreateContent` |
| Properties dialog | A message box "Properties - <name>" with Name, Type, Path (relative to the project), Full path, Size and Modified. | `ContentBrowserPanel.OnPropertiesRequested` |
| Delete question | A yes/no box "Content Browser", "Delete '<name>'?" or "Delete <n> items?", followed by the users of what would be deleted (see "Who uses what is deleted"). | `OnDeleteItemRequested`, `OnDeleteSelectedItemsRequested`, `AssetDeletionPrompt` |
| Rename box | A small text box over the item, with the name selected but not its extension. | `InlineRenameOverlay` |
| Error and warning boxes | A message box titled "Content Browser", shown on the next update after a file operation failed or after a Tiled import produced warnings. | `ContentBrowserPanel.Update` |
| Asset preview (document tab) | The read-only preview of a file that has no editor, opened from the panel. | `AssetPreviewPanel` |

The message boxes are the editor's shared queue ([editor-message-boxes.md](editor-message-boxes.md)).

## Actions

### Selection

- **Grid view:** a click selects one card; Ctrl held while clicking adds or removes a card; a click on the background clears the selection; a right-click on an unselected card selects it first. With several cards selected, pressing one of them without Ctrl keeps the selection, so that it can be dragged; releasing the button without having dragged reduces the selection to that card. Shift has no role of its own.
- **Details view:** one row at a time. The list has no multiple selection (`DetailView.SelectedItems`). Per the code, a left click or a right-click selects the row under the pointer, a right-click outside any row leaves the selection and opens the menu of the folder, and once a row is selected no click clears the selection: a click on the selected row keeps it, a click outside the cells changes nothing. The selection is cleared only when the list is rebuilt or the view is switched and the selected row is no longer found: a change of folder, a search that hides the row, the deletion of the row, or a switch to Grid view followed by a click on the background (`DetailView.SelectRowAt`, `MGGrid` of MGUI).
- A double-click opens a file or enters a folder. In the tree, a click selects and shows a folder.
- The first selected item is the one the menu, Enter and F2 act on.

### Menus

The right-click menu depends on where it opens.

**On a file or a folder in the list** (the selected item):

| Entry | Effect |
|---|---|
| **Open** | A folder: goes into it. A file: opens it (see "Opening a file"). |
| **Reimport**, **Reimport From...** | On a model and on the source it was imported from only: reads the source again into the same assets. See [the assets editor guide](assets-editor.md). |
| **Rename** | Starts the inline rename. |
| **Duplicate** | Copies the item next to itself under a free name. |
| **Copy**, **Cut** | Put the selection (or the item) on the panel's clipboard. |
| **Copy Path** | Puts the full path on the system clipboard. |
| **Show in Explorer** | Opens the folder of the item in Windows Explorer. |
| **Properties** | Opens the Properties dialog. |
| **Delete** | Asks for confirmation, then moves the item to the editor trash. |

On a **folder**, the menu ends with seven more entries, after a separator (`GameEditor.GetOrCreateContentBrowserContent` registers them): **Create Particle Effect**, **Create Sound**, **Create Audio Mixer**, **Create Gameplay Mode**, **Create Particle Preset - Fire Loop**, **Create Particle Preset - Smoke Puff** and **Create Particle Preset - Spark Burst**. They create the asset in that folder and open it; see [particles-editor.md](particles-editor.md) and [audio-editor.md](audio-editor.md). **Create Gameplay Mode** opens nothing: the new mode is selected, the creation can be undone, and its class is chosen in the world inspector ([world-editing.md](world-editing.md#create-and-set-a-gameplay-mode)). The sound, mixer, particle and gameplay mode creations reserve their file before they write it, so they never write over a file that is already there; a creation that fails takes back its entry and its file.

On a **`.matdef` file** (a material type of the project), the menu ends with **Create Material**: a material of that type, next to the file ([materials-and-shaders-editor.md](materials-and-shaders-editor.md#materials-of-a-project-type)).

![The right-click menu of ring.sprite in Details view](../images/editor/content-browser-file-menu.png)

![The right-click menu of a folder, with the six Create entries at the bottom](../images/editor/content-browser-folder-menu.png)

**On the background of the list** (nothing selected): **New Folder**, **Import File...**, a separator, **Refresh**, and **Paste** when the clipboard holds items.

**On the tree:** **Open** (shows that folder), **New Folder**, then for any folder but the root **Rename**, **Copy**, **Cut**, a separator, **Copy Path**, **Paste** when the clipboard holds items, and for any folder but the root a separator and **Delete**. These entries act on the right-clicked folder.

### File operations

- **New Folder.** Creates `New Folder`, or `New Folder (1)`, `New Folder (2)` when taken, in the current folder and selects it. History entry: **Create Folder**.
- **Rename.** An inline box. Enter or a click outside the box commits, Escape cancels. A refused name closes the box and a message says why: empty, invalid character, already taken, or refused by the file system. A name typed without an extension keeps the extension of the file. A change of case alone is accepted and keeps the catalog id. The root folder cannot be renamed. History entry: **Rename**.
- **Duplicate.** Copies the item into its own folder; a taken name gets ` (1)`, ` (2)` before the extension. A copied asset (by **Duplicate**, **Paste** or Ctrl + drag) is another asset: it has its own catalog id, also written in the `"id"` of its file ([ADR-0577](../decisions/0577-a-copied-asset-gets-its-own-id.md)). A copied `.materialgraph` file also stops naming the generated files of its original ([material graphs](../engine/material-graphs.md)). History entry: **Duplicate**.
- **Copy, Cut, Paste.** The clipboard belongs to the panel (it is not the system clipboard) and stores paths. **Paste**, in the current folder, copies after **Copy** (history **Copy Items**, the clipboard stays) and moves after **Cut** (history **Move Items**, the clipboard is emptied). A folder cannot be pasted into itself or into one of its descendants; a move into the folder that already holds the item is refused.
- **Delete.** One item: "Delete '<name>'?"; several items (Delete key in the grid): "Delete <n> items?". After Yes the items are moved, not erased, to `<project>/.editor-trash/content-browser/<id>/…`. History entries **Delete** and **Delete Items**. Undoing a delete never replaces anything: it restores under a free name when the original one is taken (see "Undo and redo").
- **Who uses what is deleted.** The delete question names the project files and built assemblies that use what would go ([ADR-0603](../decisions/0603-the-asset-dependencies-are-found-by-searching-the-texts-of-the-project.md)); nothing is ever forbidden. The search runs in the background: until it ends the question reads "Looking for the files that use it... (<n> s)" and can already be answered, **Yes** deletes without waiting and **No** cancels. Then, under "Used by:", at most 10 users, the sure ones first and those found by name only marked "(by name)", and "and <n> more". What is deleted in the same operation is not listed. Files that could not be read are named ("The search is incomplete..."), and so are the modified documents ("Unsaved documents are not searched:"). With no user and nothing to add, the question stays as it was. The first search of a large project can take several seconds; the next ones read only what changed. What counts as a use: [asset dependencies](../engine/asset-dependencies.md).

![The delete question of a sprite that is used](../images/editor/content-browser-delete-used.png)
- **Find Users.** The last entry of the menu of a file. It runs the same search on demand and writes the result in the editor console (the **Logs** panel), at the information level: a line saying that it is looking, then the number of users and one line per user, all of them, in the order and with the "(by name)" mark of the delete question, then the files that could not be read and the modified documents. The menu stays usable meanwhile and the panel does not change.
- **Import File...** A native file dialog titled "Import files into the Content Browser", several files at once, with the filters "Supported assets", "Tiled maps" and "All files (*.*)". The files are copied into the current folder and registered in the catalog, except an image that the folder already holds byte for byte, which is reused with a warning; what each source kind produces is in [assets-editor.md](assets-editor.md). History entry: **Import**. A model whose source is already in the folder is asked about first (see "A model that is already there" below).
- **Files dropped from Windows Explorer** onto the panel are imported the same way, into the folder under the pointer when it is a folder (a tree node, a folder card or row, a breadcrumb segment), and into the current folder when dropped on the list. Dropped elsewhere (the empty part of the tree, the toolbar), nothing is imported. History entry: **Import**.
- **A dropped folder** is copied with its subfolders, and each of its files goes through the same import as a file dropped alone. Hidden files and folders (a name starting with a dot, or the Windows hidden attribute) are left out. A message gives, for the folder, how many files were imported, which were only copied because the editor does not know their type, and how many were refused. A folder that cannot be listed is refused alone, and a folder dropped into itself or into one of its subfolders is refused. A junction or a symbolic link found inside a dropped folder is not followed, and the message names it. Checked by tests, not replayed in the editor.
- **A model that is already there.** When a chosen or dropped file has the name of a model source of the folder and the model made of it exists, the editor asks before writing anything: **Replace**, **Keep Both** (the default, Enter) or **Cancel** (Escape). One question lists all such files. See [the assets editor guide](assets-editor.md).
- **Refresh** (the toolbar button or the background menu) rescans the project from disk.
- **Back**, **Forward**, **Parent folder** move through the folders already visited. Their enabled state follows the history.

What each operation does to the catalog and to references:

| Operation | Files | Asset catalog |
|---|---|---|
| Rename, Move | Moved on disk. | The entries under the path are replaced and keep their id: a reference by id still resolves. Per the code, the id is kept (`FileOperationService.BuildMovedAssetEntries`); the ids were not read in the editor. |
| Delete | Moved to the trash. | The entries are removed (seen: the file names under the folder left `AssetInfos.json`). |
| Copy, Duplicate, Import | New files. An import of an image the folder already holds byte for byte copies nothing. | New entries are added, with new ids. A reused image is catalogued if it was not. |
| Create Folder | A directory. | Unchanged. |

A reference written as a path is not updated by any of these. A bitmap font (`.fnt`) is the exception of a move: its page images move with it, next to it as before. The move is refused with a message, and nothing moves, when a page is also used by another `.fnt` or when its place in the target is taken. A document that is open on a file that is renamed, moved or deleted is not told. See "Limitations".

### Opening a file

A double-click, **Open**, or Enter on a file raises the panel's file-opened event; `GameEditor` handles it with `TryOpenEditorAsset` (the result is ignored). The route depends on the extension (`GetAssetDocumentRoutes`):

| Extension | Opens in |
|---|---|
| `.sprite` | [sprites-editor.md](sprites-editor.md) |
| `.anim2d` | [animation2d_editor_casaengine.md](animation2d_editor_casaengine.md) |
| `.particle` | [particles-editor.md](particles-editor.md) |
| `.sound`, `.audioMixer` | [audio-editor.md](audio-editor.md) |
| `.cutscene` | [cutscene-editor.md](cutscene-editor.md) |
| `.tileMap` | [tilemaps-editor.md](tilemaps-editor.md) |
| `.material` | [materials-and-shaders-editor.md](materials-and-shaders-editor.md) |
| `.texture` | [assets-editor.md](assets-editor.md) |
| `.staticModel` | [models-editor.md](models-editor.md) |
| `.skeletonAnim` | [skeletal-animation-editor.md](skeletal-animation-editor.md) |
| `.entity` | [world-and-entities-editor.md](world-and-entities-editor.md) |
| `.uiscreen`, `.screen` | [ui-screens-editor.md](ui-screens-editor.md) |
| `.world` | [world-editing.md](world-editing.md); a modified current world asks to save first |

Any other file whose extension is not an engine asset format opens in a read-only **preview tab**, one per file, titled with the file name: images (including `.gif`), cube maps, collision meshes (`.collisionMesh`), `.wav` and `.ogg` sounds (with **Play** and **Stop** buttons; the status line reads "Playing" or "The sound could not be played."), bitmap fonts, glTF models, text and binary files. The preview is described in [asset-documents.md](asset-documents.md).

An engine asset format with no editor (`.model`, `.skeleton`, `.shader`, `.tileset`, `.environment`, `.dialogue`, `.gameMode`, `.gameplayMode`, `.buttonsMapping`, `.retargetProfile`) is not previewed either: the panel opens nothing and shows no message (`AssetPreviewClassifier`). Reopening a file already open activates its tab; what happens to unsaved changes is described in the guide of each editor.

### Thumbnails

The grid cards, the tooltips and nothing else use thumbnails (the list shows type icons).

- **Textures** (`.png`, `.jpg`, `.jpeg`, `.bmp`): the image scaled to fit a 96 x 96 square. `.tga` and `.dds` show the icon of their type.
- **Sprites** and **particles**: a small scene is rendered offscreen with the real renderer, one request at a time (`SpriteSceneThumbnailRenderer.Update` keeps one active request). A sprite is rendered from its own copy of the file, so the loaded sprite that the world and the sprite document use is not replaced. A sprite is cropped to its non-transparent part; a particle effect is advanced for 0.45 s before it is captured.
- Everything else, and any thumbnail not ready yet or that failed, shows the icon of its type on its card and no preview in its tooltip. The tooltip of a texture gives its dimensions, "loading..." while the image is read, and "unknown" when it cannot be read.
- The cache keeps at most 500 thumbnails. A thumbnail is dropped when its file is renamed, deleted, or saved from its editor (a sprite saved in its document refreshes its card), and all of them are dropped when a change made outside the panel is detected.

### Drag and drop out of the panel

Dragging a card or a row picks up the selection (or the item under the pointer when it is not selected), offered for copy and for move. In Grid view, dragging any card of a multiple selection takes the whole selection, with no key held. Escape cancels the drag in progress: nothing is dropped and the selection stays. Details view holds one row, so it drags one item.

- Onto a folder of the panel (a node of the tree, a folder card of Grid view, the list background for the current folder; the innermost of these under the pointer is the target): the items move; with Ctrl held, they are copied. History entries **Move Items** and **Copy Items**. A folder is refused as a target when it is the item itself, the item's own parent, or one of the item's descendants. The breadcrumb segments and the rows of Details view take only files dropped from Windows Explorer, not items dragged inside the panel.
- A `.material` or a `.texture` onto a part of a Static Model, in the World Viewport or the view of an entity asset (see [world-editing.md](world-editing.md)).
- Onto the **World Viewport** and onto the name of an entity in the **Hierarchy**: the receivers read the dragged items themselves. What they accept and create is in [world-editing.md](world-editing.md) (viewport) and [particles-editor.md](particles-editor.md) (particle onto an entity). The viewport takes every dragged item it can create from; a material or a texture is applied only when it is dragged alone. The Hierarchy row takes one asset: the first particle of the dragged items.

Seen in the editor with `input.replay`, on a copy of a sample: two selected models dragged into the viewport made two entities, a click without a drag reduced the selection, and Escape dropped nothing. A drop onto a folder node below the root of the tree moved the file into that folder. The other drops were not driven in the editor.

### Remote control

The remote commands `asset.list` and `asset.open` read and open assets through the asset catalog; they do not read or move the Content Browser. `asset.list` lists catalogued assets by type; `asset.open` opens a material, particle, UI screen, sound or entity asset. `panel.list` shows the panel as `panel_content_browser` and `panel.activate` brings it to the front. See [editor-remote-control.md](editor-remote-control.md).

Two start-up options drive the panel: `--content-folder <folder of the project>` selects a folder, and `--content-scroll bottom` scrolls the grid to its end. An editor started with `--content-folder` and no `--remote` closed by itself after applying it, in the run made for this guide.

## Editable properties

Not applicable: the panel edits files and folders, not properties. The name in the inline rename box is the only text it edits.

## Workflow

1. Select a folder in the tree, or type a few letters in **Search...** to look under the current folder.
2. Switch between **Grid** and **Details** with the drop-down.
3. In Grid view (in Details view, switch back to Grid with the drop-down first), click the background of the list to clear the selection, right-click it and choose **New Folder**. The folder is created as `New Folder` and selected; press F2 or choose **Rename** to name it.
4. Drag a file onto the new folder in the tree (it moves) or hold Ctrl while dropping (it copies).
5. Left-click a file to select it, then right-click it and choose **Rename**, or **Delete** and answer Yes.
6. Make the Content Browser tab the active tab and open **Edit**: the first entry reads **Undo** followed by the label of the last operation (for example "Undo Rename"); clicking it puts the file back.
7. Double-click a file to open it in its editor.

## Shortcuts

| Key | Where | Effect | Code |
|---|---|---|---|
| Enter | Tree | Shows the selected folder. | `ContentBrowserPanel.OnTreeViewKeyPressed` |
| F2 | Tree | Renames the selected folder. | same |
| Delete | Tree | Asks to delete the selected folder; does nothing on the root folder. | same |
| Backspace | Tree | Goes to the parent folder. | same |
| Enter | List | A folder: goes into it. A file: opens it. | `ContentBrowserPanel.OnAssetListKeyPressed` |
| F2 | List | Renames the first selected item. | same |
| Delete | List | Deletes the selection (one question for several items). | same |
| Backspace | List | Goes to the parent folder. | same |
| Ctrl + click | Grid | Adds or removes a card from the selection. | `GridView.OnCardPressed` |
| Ctrl while dropping | Drops in the panel | Copies instead of moving. | `ContentBrowserPanel.GetCurrentDropEffect` |
| Escape | While dragging from the list | Cancels the drag. | `ContentBrowserPanel.OnAssetListKeyPressed` |
| Enter, Escape | Rename box | Commits, cancels. | `InlineRenameOverlay.OnTextBoxKeyPressed` |
| Ctrl + Z, Ctrl + Y, Ctrl + Shift + Z | Editor | Undo and redo of the active history. | `GameEditor` |

The list keys act on the focused list; the panel gives the focus to the grid when a card is pressed. They do not fire while the search box has the focus. These bindings were read in the code; pressing them in the editor was not checked (see "Limitations").

## Saving

Nothing is saved: each operation writes the disk at once, and the asset catalog file (`AssetInfos.json` of the project) is rewritten by the operations that change it. The panel has no save command and does not take part in the save questions asked on close and on quit. The trash folder `.editor-trash` and the `.casaeditor` folder live inside the project folder.

## Undo and redo

Operations that go through the panel's history, with the labels shown in **Edit**: **Create Folder**, **Rename**, **Delete**, **Delete Items**, **Duplicate**, **Copy Items**, **Move Items**, **Import**, **Reimport**. Undo and redo restore the files, the catalog entries, the folder shown and the selection. The history is the **Content Browser** context ([editor-history.md](editor-history.md)); **Edit > Undo** and **Edit > Redo**, and the shortcuts above, act on it once the author has pressed in the panel or activated its tab, and until a press in another panel that has a history (the viewport, the Hierarchy, the Inspector) gives it back to the active document; a press in the Logs panel, a menu or a message box changes nothing. Seen in the editor with `input.replay`: after a delete made right after the start, Ctrl+Z brought the file back and Ctrl+Y deleted it again; after a click in the viewport or the Hierarchy, Ctrl+Z left the file deleted. Seen in the editor, on a copy of a sample: after a folder rename, **Edit** read "Undo Rename"; Undo put the folder and its catalog entries back, and the tab lost its ` *`; after a delete, Undo brought the files back from the trash and the catalog entries returned.

An undo or a redo that is refused (the messages below, a reimport over an unsaved document or during Play) keeps its entry where it is: **Edit** still offers it, and asking again never steps over it to an older entry ([ADR-0523](../decisions/0523-a-refused-history-step-stays-in-the-history.md)). The older entries are reachable once the refusal is lifted.

When the step cannot run as the files are (a file it works on was changed, removed or renamed since, outside the editor too, or another item took its place), a box says why and offers **Forget this step**; **OK**, the default button, Enter and Escape keep the step. Forgetting removes the entry from the history and touches no file: that step can no longer be undone (or redone), and the step before it (or after it) becomes reachable. A refusal that will pass (Play, an unsaved document, a file another program holds) offers nothing. Checked by tests (`ForgetHistoryStepTests`), not in the editor.

A restore from the trash (undo of a delete, redo of a copy, duplicate or import) never replaces anything. When an original path is taken again, the item comes back under a free name (`a_2.txt`, `folder_2`), one that neither the disk nor the catalog holds, and a warning reads "Restored under a new name, the original one is taken:" with both paths. Its catalog entries keep their id and point to the new path; a file restored under a new name also takes it as asset name, as a rename does. Redo moves the restored item back to the trash, never what occupies the original path, and the next undo takes the original path again if it is free. Checked by tests (`FileOperationServiceTests`), not in the editor.

A `.uiscreen` restored by the same undo as a file it names (`source_xaml_file`, `design_time_data_file`, `resource_files`) follows that file: when the file comes back under a free name, the name is rewritten in the restored screen and the rest of the screen is left as it was. The trashed copy keeps the original names, so redo and a later undo stay right (`RestoredScreenReferences`). One exception: if the screen already listed the free name for a file that does not exist, redo writes the original name in both places. Checked by tests, not in the editor.

**Limitation:** any other reference written as a file name goes on pointing to the new file (the pages of a bitmap font, a screen that was not deleted). This includes a screen and its XAML deleted by two separate operations and restored by two undos: saving that screen then writes over the new XAML.

A restore under a free name also records that the original path was taken. A history entry that last ran before that, and would now rename, move or trash something at that path (or under it, for a folder), is refused with "Nothing was changed, another item took the place of the one this history entry worked on:" and the paths; neither the files nor the catalog change. The refusal stops when the original item is back at its path, when the restored item goes back to the trash, or when the path is free. The entry that restored the item, and whatever you do afterwards on the new file, work as usual. The record is dropped when a project is loaded. Checked by tests (`FileOperationServiceTests`), not in the editor.

**Limitation:** a file that takes a freed path, in the editor or outside it, with no restore under a free name, is not seen: an entry acts on whatever is at its path. For example, rename `x` to `a`, then `a` to `b`, create a new `a` and undo twice: the first undo fails with a message, the second renames the new file to `x`; nothing is erased, and redo brings it back. A folder that only contains the new file is not protected either, and an operation you made on that file before the restore is refused like the older ones while the restored item is out of the trash.

A delete and a restore are all or nothing: when one item cannot be moved, or the catalog file cannot be written, the items already moved go back and the catalog keeps its entries, so the same undo or redo can be tried again. An item that cannot go back is named in the message with its two paths, and the next undo or redo takes it where it is. A trashed copy is never erased: a move onto an occupied trash place is refused with a message, and an operation only moves back what it moved itself. Checked by tests (`FileOperationServiceTests`), not in the editor.

Not in the history: **Copy Path**, **Show in Explorer**, **Properties**, opening, navigation, search, and the six **Create ...** entries of the folder menu.

## Limitations

These are defects of the code as read, described in the review [retrodoc-review-content-browser.md](../audits/retrodoc-review-content-browser.md). Unless a line says it was seen, it comes from the code and was not reproduced in the editor.

### File operations and undo

- A move or a copy of several items is done as a whole: when one item fails, the items already moved go back, the copies already made are removed, the catalog is unchanged, no history entry is recorded and the message names the item. What cannot be put back is named too (`FileOperationService.TryMoveAll`, `TryApplyCopies`). Removing a copy follows the rule of the import below: only the files the copy wrote, and its folders once empty. The copy of a read-only file is removed like any other, and the source is not touched. A rename or a move, its undo and its redo are also undone when `AssetInfos.json` cannot be saved (held by another program, for one): files and catalog stay as they were, with a message (`TryReplaceAssetEntries`). A copy whose catalog cannot be saved is removed, with its entries, and refused with a message. An import of several files fails file by file: a file or folder that fails removes the catalog entries it added and the files it recorded as it wrote them, the others are imported, and one box names what was imported and what was refused ([ADR-0526](../decisions/0526-an-import-keeps-the-files-that-can-be-imported.md), `FileOperationService.DiscardFileImport`). An import that fails as a whole (the catalog cannot be saved) removes everything it added (`EditorCreatedPaths`, `FileOperationService.DiscardImported`). Removed files go to the editor trash, or are deleted when the trash cannot take them. A folder it created goes only when empty. Anything else in the target folder stays, including what another program put or renamed there during the import; a file changed since the import wrote it is kept and named in the message; A new asset whose catalog cannot be saved gets no entry (`EditorAssetCatalogService.AddAndSave`).
- Renaming a file by changing only its case (`hero.png` to `Hero.png`) is refused, and the box stays open with no message. The error texts of the name check ("Name contains invalid characters.", "An item with this name already exists.") are computed and not shown: only the border colour changes. A name that becomes taken once the file extension is added is refused later, with the message "Cannot move items." ([D11](../audits/retrodoc-review-content-browser.md)).
- Renaming, moving or deleting a file that a document has open does not inform the document, nor the asset content manager: the panel raises `FileDeleted`, `FileRenamed` and `FileMoved`, but nothing subscribes to them and `FileMoved` of the panel is never raised ([D3](../audits/retrodoc-review-content-browser.md)). At save, the sprite, 2D animation, cutscene, entity, material, particle, sound, texture, static model, visual effect, audio mixer and UI screen documents write to the path the catalog gives their asset, so a rename, a move or a restore under a free name made in this panel is followed, and a deleted asset is refused with a message instead of being written back (`OpenAssetFile`). A UI screen still writes to the path of the XAML it loaded: it asks before overwriting other content there, but writes a path left free without asking. A change made outside the editor is not seen by the other documents. [ADR-0143](../decisions/0143-every-modified-document-asks-before-its-changes-are-lost.md) records the same point as out of scope.
- References between assets copied together (a folder, or a selection) are not redirected: a copied asset that names another copied asset still names the original ([ADR-0577](../decisions/0577-a-copied-asset-gets-its-own-id.md)).
- A copied JSON asset that is not UTF-8 is left byte for byte as its original, so its `"id"` is still the one of the original; a warning names the file.
- A reference written as a path does not follow a rename or a move, except the pages of a bitmap font that is moved ([D18](../audits/retrodoc-review-content-browser.md)).
- The editor trash is never emptied ([D8](../audits/retrodoc-review-content-browser.md)), except the copies of the reimports in `.editor-trash/reimport/` ([assets-editor.md](assets-editor.md)). The trash was seen at `.editor-trash/content-browser/<id>/<folder>/` in the copy.
- A file or folder the panel cannot read is reported in the log as a warning, once, and again only after it has changed: an image with no thumbnail, a thumbnail that cannot be rendered, a particle effect that cannot be read, a protected folder skipped by the scan (`ContentBrowserWarnings`). **Show in Explorer** failing and a rename with no anchor write a warning each time.

### Menus, selection and keys

- Every command of the tree menu (**Open**, **New Folder**, **Rename**, **Copy**, **Cut**, **Copy Path**, **Paste**, **Delete** and the **Create ...** entries of plugins) acts on the folder that was right-clicked; the right-click does not select it, and the panel keeps showing the current folder, except for **Open**. A right-click beside the folders acts on the current folder.
- Enter on a file raises the panel's `FileOpened` event but not the event of `ContentBrowserEvents` that a double-click and **Open** raise ([D10](../audits/retrodoc-review-content-browser.md)).
- In Details view, once a row is selected, no click clears the selection; a right-click outside any row still opens the menu of the folder (**New Folder**, **Import File...**, **Paste**). Grid view clears the selection on a background click. Nothing was tried in the editor (`DetailView.SelectRowAt`, `ContentBrowserPanel.OnAssetListRightClick`).
- Ctrl for the multiple selection and for the copy drop is read from the keyboard state of the operating system, not from the input MGUI routes. Details view holds one selection only, so **Delete Items**, multi-copy and multi-cut exist in Grid view only; there is no Shift range and no Ctrl + A ([D13](../audits/retrodoc-review-content-browser.md)).
- Not checked in the editor: the Delete, F2, Enter and Backspace keys of the panel (a key sent to the window by the capture script did not open the rename box, while the menu entry did; this does not tell a defect from a limit of the script), the rename commit by Enter (a click outside the box committed it), **Copy**, **Cut**, **Paste**, **Duplicate**, **Import File...**, **Copy Path**, **Show in Explorer**, the search, **New Folder**, the toolbar buttons, the tooltips, the six **Create ...** entries, the drops named as not driven above, a file dropped from Windows Explorer, the preview tab and its **Play** button, and a double-click that opens a file.

### Thumbnails, preview and cost

- A thumbnail that leaves the cache, over the 500-entry budget or invalidated, is first removed from its item, its card and its tooltip, then its texture is released (`ThumbnailCache.ThumbnailEvicted`, or `ThumbnailsCleared` when the whole cache is dropped, which walks the project tree once; not checked on screen): the card shows the icon until it asks for it again, the tooltip keeps its text alone. The cache, its two offscreen renderers and the folder watcher are never disposed ([D14](../audits/retrodoc-review-content-browser.md)).
- Every operation rescans the project tree. The watcher of the project folder is stopped while the panel writes, the catalog included, and it ignores the late date changes of folders, so a deletion, checked by tests, drops no thumbnail and causes no second rescan. A change made by another program drops all thumbnails and rescans; the sprite and particle thumbnails are rendered one request at a time, so they come back slowly ([D6](../audits/retrodoc-review-content-browser.md)).
- Building a card, hovering it, and building a row of Details view allocate (textures, brushes, strings, tooltips); the Details view builds all its rows ([D12](../audits/retrodoc-review-content-browser.md)).
- Opening a file that already has a preview tab keeps the old content: the file is read again but the tab does not change until it is closed ([D16](../audits/retrodoc-review-content-browser.md)).
- A square binary file is shown as a grayscale picture and a collision mesh as an image; [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md) says text and binary previews stay read-only text views ([D19](../audits/retrodoc-review-content-browser.md)).
- The tree and the list hide `.casaeditor` and the scan ignores `.idea`: two lists of excluded folders that differ ([X4](../audits/retrodoc-review-content-browser.md)).
- The file size uses the decimal separator of the system culture, so a French system shows `2,1 KB` (seen in the Details capture).

## Screenshots

All taken on a temporary copy of `Projects/SpriteCutsceneSample`.

- `content-browser-grid-view.png` (1600 x 900, whole editor window): the panel in Grid view on the `Images` folder, with the breadcrumb `SpriteCutsceneSample > Images`. Cards: `orb.sprite` and `ring.sprite` as rendered sprites, `shapes.png` as a scaled image, `shapes.texture` with the generic icon. The panel is the bottom tab group, so only one row of cards shows.
- `content-browser-detail-view.png`: the same folder in Details view. The fourth row (`shapes.texture`, type label `TEXTURE`) is cut by the bottom edge of the window.
- `content-browser-file-menu.png`: the right-click menu of `ring.sprite` in Details view: Open, Rename, Duplicate, Copy, Cut, Copy Path, Show in Explorer, Properties, Delete. The menu is drawn over the viewport; the row is highlighted.
- `content-browser-folder-menu.png`: the menu of the folder `Animations`: the nine entries of a file plus the six Create entries; the last one runs to the bottom edge of the window.
- `content-browser-inline-rename.png`: the rename box on the folder `Animations`, the whole name selected.
- Not taken, to take by hand: the panel enlarged (the bottom tab group shows one row of cards only); the Grid view with a multiple selection (`Ctrl` + click) and the drop highlight during a drag; the Delete and Delete Items question boxes in Grid view; the preview tab of a fallback file (an image, a sound with Play and Stop); the Properties dialog (the automated capture showed the path of the temporary copy and was not kept).

The grid capture comes from the start-up options. The others were taken after mouse clicks sent to the editor window by a script kept outside the repository (the Win32 call `mouse_event`) and `capture.window`; the editor offers no command to click.

## Links

- Editor guides of the asset types: [sprites-editor.md](sprites-editor.md), [particles-editor.md](particles-editor.md), [audio-editor.md](audio-editor.md), [cutscene-editor.md](cutscene-editor.md), [tilemaps-editor.md](tilemaps-editor.md), [materials-and-shaders-editor.md](materials-and-shaders-editor.md), [models-editor.md](models-editor.md), [assets-editor.md](assets-editor.md) (import and `.texture`), [asset-documents.md](asset-documents.md) (the preview tab).
- [editor-history.md](editor-history.md): the history contexts; [editor-message-boxes.md](editor-message-boxes.md): the questions and messages; [editor-shell.md](editor-shell.md) and [editor-workspace-layouts.md](editor-workspace-layouts.md): the dock layout; [editor-remote-control.md](editor-remote-control.md): the remote commands; [world-editing.md](world-editing.md): dropping an asset on the world.
- Review: [retrodoc-review-content-browser.md](../audits/retrodoc-review-content-browser.md). ADR: [0184](../decisions/0184-backfill-content-browser.md), [0238](../decisions/0238-backfill-sprite-viewer-and-thumbnails.md), [0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md).
