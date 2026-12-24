# Tile maps editor

> **Status:** Partial
> **Verified against:** `3488c77ec`
> **Verification:** code, build, manual check missing
> **Summary:** The document of a `.tileMap` asset (a read-only preview of the map with layer visibility, a collision overlay, pan and zoom, and an Inspector that lists the map and the selected layer), and the import of a Tiled map (`.tmx`, `.tmj`) from the Content Browser, which creates the `.tileMap`, its `.tileset` files and their textures. Nothing in a map can be edited here.
> **Code:** `CasaEngine.Editor/Controls/TileMapEditorPanel.cs`, `CasaEngine.Editor/Controls/TileMapHierarchyPanel.cs`, `CasaEngine.Editor/Controls/TileMapInspectorPanel.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenTileMapAsset`, `GetAssetDocumentRoutes`), `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs` (`Import`), `CasaEngine.EditorServices/EditorAssetImportService.cs` (`ImportFile`, `ImportTiledMap`), `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs`

## Objective

Look at a tile map asset without leaving the editor, and bring a map drawn in the Tiled map editor into a project. The preview shows the layers of the map as flat 2D tiles, can hide each layer, and can draw the collision rectangles of the tiles over them. The Inspector lists the size and the layers. The tool is a viewer: the editor has no brush, no layer editing and no save for a tile map. A map is made in Tiled and imported, or written by code or by hand. What a map is and how the game draws it are in the [engine guide](../engine/tilemaps.md).

## Prerequisites

- A project is open in the editor.
- To open a map: a `.tileMap` file of the project. The file must hold the keys `map_size` and `layers`, otherwise the editor does not open it (`TileMapEditorPanel.TryLoadAsset`). Each tileset of the map and the texture of each tileset must load (`TileMapEditorPanel.LoadTileSets`).
- To import: a Tiled map in `.tmx` (XML) or `.tmj` (JSON) that is orthogonal and finite, with image-based tilesets whose images are on disk, tile layers of the size of the map, and layer data in CSV or XML (JSON: a gid array), without compression (see "Actions" and "Limitations").

## Access

Open a map:

- Content Browser: open a `.tileMap` file. The content browser raises its file-opened event (`GameEditor.OnContentBrowserFileOpened`) and `GameEditor.TryOpenEditorAsset` routes the `.tileMap` extension to `TryOpenTileMapAsset`.
- Startup option: `CasaEngine.Editor.exe --project <project>.json --open-asset <path of the .tileMap>` takes the same route. The remote-control command `asset.open` does not open tile maps (its message lists "material, particle, uiscreen, sound and entity assets"). See [editor-remote-control.md](editor-remote-control.md).

The tab is keyed by the id of the asset. Opening the same map again activates its existing tab and reads the file again: the view returns to its starting position and zoom, every layer is visible again and layer 0 is selected (`TileMapEditorPanel.LoadAsset`). There is nothing to lose, since nothing is edited.

Import a map: the Import File command of the Content Browser, described in [assets-editor.md](assets-editor.md) (menu "Import File...", file dialog, drag and drop of files from the operating system).

## Interface

The map opens as a document tab in the central dock group. The tab is titled with the name of the asset, or with the file name when the name is empty (`GameEditor.TryOpenTileMapAsset`). The other panels of the editor shell follow the active document.

- Central tab: a toolbar with a **100%** button and a **Collisions** check box, above the preview of the map, with a status line below it.
- Right side, **Inspector** tab: the map and the selected layer as read-only rows, with a search box.
- Left side, **Hierarchy** tab: the name of the map, its size and layer count, and one row per layer.
- **Toolbox** tab: empty for a tile map (`GameEditor.GetOrCreateTileMapToolboxContent`).

The status line reads "Open a .tileMap asset from the Content Browser." before a map is loaded, then `<name>: <width>x<height>, <n> layer(s)`.

## Panels

| Panel | What it shows for a tile map | Code |
|---|---|---|
| Document tab (map name) | The toolbar (**100%**, **Collisions**), the preview, the status line. | `TileMapEditorPanel.CreateContent` |
| Hierarchy | The name of the map in bold, `<width>x<height> - <n> layer(s)`, then one row per layer: a visibility check box and a button with the layer name. The selected layer is marked with `> ` before its name. A layer without a name is shown as `Layer <index>`. Without a map: "No TileMap selected.". | `TileMapHierarchyPanel.RefreshContent`, `CreateLayerRow` |
| Inspector | Two categories, **Tile map** and **Selected Layer** (see "Editable properties"). Without a map: "No TileMap layer selected."; with a map and no selected layer: "Select a layer in Hierarchy.". | `TileMapInspectorPanel.Show` |
| Toolbox | Empty. | `GameEditor.GetOrCreateTileMapToolboxContent` |

The preview is a 2D view of the map drawn by the panel itself with a sprite batch into an image, not by the engine's tile map component. Layers are drawn in the order of their index, each cell at `x * tile width`, `y * tile height`, using the tile size of the first tileset of the map. The preview applies the horizontal and vertical flip flags of a cell. It plays animated tiles, advancing their frames with the elapsed time. The collision overlay, when ticked, fills and outlines the collision rectangle of every tile that has a collision, on every visible layer: red for a blocking tile, yellow for a tile of type "no contact response". A rectangle with a rotation is shown turned, as its body is in the game.

## Actions

| Action | Where | Effect |
|---|---|---|
| Open a map | Content Browser, `--open-asset` | Opens or refreshes the document tab (see "Access"). |
| Layer check box | Hierarchy, one per layer | Shows or hides that layer in the preview. All layers start visible. |
| Layer button | Hierarchy, one per layer | Selects the layer; the Inspector shows it. |
| **Collisions** check box | Toolbar of the tab | Shows or hides the collision overlay. It starts unticked. A tile's rectangle follows the flips of its cell, as its body does in the game (an auto tile ignores them). |
| **100%** button | Toolbar of the tab | Sets the zoom to 1 around the centre of the view. |
| Drag with the left or the middle mouse button | Preview | Pans the view. |
| Mouse wheel | Preview | Zooms by a factor 1.1 per wheel step around the pointer, between 0.125 and 8. |
| Search | Inspector search box | The search box of the Inspector control, described in [editor-inspector.md](editor-inspector.md); its filtering was not driven here. |
| Import a Tiled map | Content Browser | See "Import of a Tiled map" below. |

### Import of a Tiled map

Importing a `.tmx` or a `.tmj` (`EditorAssetImportService.ImportFile` tests the extension with `TiledMapImporter.IsMapFileSupported`) copies the source file into the target folder (the folder shown by the Content Browser, or the folder the files are dropped on), registers the copy in the asset catalog, then creates, in that same folder:

- one `.tileMap` named after the map file (`<map>.tileMap`, catalog name `<map>`), with the map size, one layer per Tiled tile layer, the tile ids, the tileset used by each cell, the flip flags, the custom properties of the map and of each layer, and the object layers;
- one `.tileset` per Tiled tileset: `<map>.tileset` (catalog name `<map>_TileSet`) when the map has one tileset; with several, a file named after each Tiled tileset;
- each tileset image copied into the folder, with a `.texture` wrapper next to it (an image the folder already holds byte for byte is reused, with the `.texture` that samples it; the sampler state of the wrapper is described in [assets-editor.md](assets-editor.md)).

What the import puts in the data:

- Each Tiled tile layer becomes a layer named as in Tiled, or `Layer <n>` (n counting from 1) when Tiled gave no name; the layer `zOffset` is `0.1` times its index (see D4 below).
- Every tile of a tileset becomes a static tile, with its rectangle in the image, or an animated tile when the tileset gives it an animation (frame tile id and duration in milliseconds).
- A tile that has a collision object becomes a `Blocked` tile with a rectangle collision. The collision profile is left empty.
- The custom properties of the map, of the layers, of the tiles and of the objects are copied as text.
- The import never writes an auto-tile.

The import refuses, with an exception (`TiledMapImporter`), a map that:

- is not orthogonal, or is infinite;
- has no tileset, or has a tileset without a single image ("Tiled import v1 requires an image-based tileset." for a `.tmx`, "Tiled tileset requires property 'image'." for a JSON map), or a tileset whose tile size differs from the map;
- has a tile layer whose size differs from the map;
- has layer data that is compressed, or (in XML) encoded other than as CSV or XML tiles (base64 is refused), or (in JSON) not an array of gids;
- has a tile gid that is outside every tileset range.

The import also fails when the image of a tileset is missing or is not a file type the texture loader knows (`EditorAssetImportService.ImportTexture`, then `ImportTiledMapDocument`). So the map must be saved in Tiled with its tile layers as CSV or uncompressed XML (or as an uncompressed gid array in JSON), and with image-based tilesets.

A refused import is reported by the Content Browser as "Cannot import into '<folder>'." followed by the text of the exception (`FileOperationService.Import`, `ReportError`; a Debug build adds the full exception text). The refused import leaves what it already wrote (D22, see "Limitations"). The warnings of an accepted import are shown together in a message box titled "Content Browser", under "Imported Tiled map with warnings:". The warnings that exist are: no tile layer in the map; an animation frame with an invalid duration (ignored); a tile collision that is not a rectangle, or a tile with more than one collision object (only the first rectangle is kept); flip or rotation flags present in the map.

The import is one entry of the Content Browser history, with the label "Import" (`ContentBrowserPanel.OnImportRequested`).

## Editable properties

Not applicable: nothing of a tile map is editable in the editor. The Inspector rows are values read at display time; the Inspector writes nothing and no history entry is made (`TileMapInspectorPanel`, class comment: "Nothing is edited from here"). The rows, as shown:

| Category | Row label | Value |
|---|---|---|
| Tile map | Name | The name of the map. |
| Tile map | Map size | `<width>x<height>`, in cells. |
| Tile map | Tilesets | The number of tilesets of the map. |
| Tile map | Layers | The number of layers. |
| Selected Layer | Name | The layer name, or `Layer <index>`. |
| Selected Layer | Index | The index of the layer. |
| Selected Layer | Visible | Whether the layer is visible in the preview. Change it with the check box of the Hierarchy. |
| Selected Layer | Z offset | The `zOffset` of the layer. |
| Selected Layer | Tiles | The number of cells of the layer. |
| Selected Layer | Non-empty | The number of cells that hold a tile. |
| Selected Layer | Collision tiles | The number of cells whose tile has a collision type other than none. |
| Selected Layer | Tile sources | "Multi-tileset" when some cell uses a tileset other than the first, else "Default tileset". |
| Selected Layer | Custom properties | The number of custom properties of the layer. |

The Inspector remembers the folding of its categories and the width of its label column under the key `tilemap` (`TileMapInspectorPanel.InspectorSettingsKey`), as described in [editor-inspector.md](editor-inspector.md). The depth settings of a layer (`depth.*` custom properties) are counted in "Custom properties" but not listed.

## Workflow

1. Import a Tiled map: Content Browser, right-click the empty area, "Import File...", choose the `.tmx` or `.tmj`. Read the warning box if one shows.
2. Open the new `.tileMap` from the Content Browser.
3. Check the map in the preview: drag to pan, use the wheel to zoom, **100%** to come back to scale 1.
4. Select a layer in the Hierarchy; read its counts in the Inspector. Untick layers to look at one at a time.
5. Tick **Collisions** to check which tiles block.
6. To change the map, change it in Tiled and import it again. The import does not update the map already imported: the copy of the source gets a unique name, so importing `level.tmx` again creates `level (1).tmx`, `level (1).tileMap` and `level (1).tileset` with new ids (`FileOperationService.Import`, `GetUniqueDestinationPath`; `EditorAssetImportService.ImportTiledMapDocument`). For a map with several tilesets, the `.tileset` files named after the Tiled tilesets can be rewritten: see D26 in [assets-editor.md](assets-editor.md).

No step was replayed in the editor (see "Limitations"); every step comes from the code. The same map in a running game is in the [tutorial](../tutorials/tile-map.md).

## Shortcuts

Not applicable: no shortcut found in the code. The panel subscribes only to the mouse (drag, wheel; `TileMapEditorPanel.CreateContent`). The editor-wide shortcuts for undo, redo and save have nothing to act on in this document.

## Saving

Not applicable: a tile map is not saved by the editor. `GameEditor.SaveCurrentProject` calls no save for a tile map, and the panel holds no modified state. The import writes its files at once (`EditorAssetWriterService.SaveDocument`, then `EditorAssetCatalogService.Save`). Closing the tab asks nothing and only drops the panel (`GameEditor`, close handling of `TileMapEditorPanel`).

## Undo and redo

Nothing in the document is undoable, because nothing in the document changes. The tile map kind has a history context in the editor (`EditorHistoryContextKind.TileMap`), which is removed when the tab closes. The layer check boxes, the selected layer, the zoom and the overlay are not part of any history. The import is undoable from the Content Browser history (see "Actions").

## Limitations

Known behaviours of the tool, and defects of [the review](../audits/retrodoc-review-tilemaps.md) that touch it.

- **A viewer only.** The editor has no tool to paint tiles, edit a layer, edit a tileset, set collisions or change a layer depth. Map data written by an importer or by hand is shown, not changed.
- **D16. The preview does not render the map as the game does.** An auto-tile is drawn from its first rectangle only, without the four quarters the game composes (`TileMapEditorPanel.TryGetTileRenderData`). The preview draws layers that the game does not draw (a layer set to collision only or taken from an object source). Layers keep the order of their index, without the depth of their render pass. Diagonal and hexagonal rotation flags are not applied (D6, below). See [the review](../audits/retrodoc-review-tilemaps.md).
- **D17. The preview redraws every frame when one cell is animated.** `DrawViewport` renders the whole map each frame as soon as one cell is animated, and scans all layers and cells to decide so. See [the review](../audits/retrodoc-review-tilemaps.md).
- **D7. A collision that is not a rectangle is drawn as a full tile.** The overlay draws a full-cell box for a circle or any other shape; the game treats it as a solid cell too. See [the review](../audits/retrodoc-review-tilemaps.md).
- **The preview takes its tile size from the first tileset.** The importer refuses tilesets of different tile sizes. For a map written by another means, the preview places every layer with the tile size of the first tileset (`DrawTileLayers`). The game refuses different sizes at load (see the [engine guide](../engine/tilemaps.md)).
- **A map that does not load does not open, and little says why.** `TryLoadAsset` returns false on a missing file, a missing `map_size` or `layers` key, or a parse error; a parse error is logged as "Failed to load TileMap asset '<path>': <message>", the other two are silent. A tileset or texture that does not load is logged as "Failed to open TileMap asset '<path>': <message>" and the tab is not created. A double-click in the Content Browser ignores the result.
- **D14. The Tiled import skips some content without a warning.** Layers inside a Tiled group and image layers are not read and no warning says so (`ImportTmx` reads only the `layer` and `objectgroup` children of the map; `ImportJson` skips every layer type other than tile layers and object groups). A map of size 0 is refused at import, by `TileMapData.Validate`, after the tilesets and textures are written (see D22; the review text of D14 says the error comes at load). A bad integer in a JSON layer raises a parser exception without the layer name. See [the review](../audits/retrodoc-review-tilemaps.md).
- **D15. The XML import needs a `gid` on every `<tile>` of a layer that does not use CSV.** `TiledMapImporter.ReadLayerTiles` raises `InvalidDataException` when the attribute is missing. Whether Tiled writes empty cells without `gid` was not checked in its documentation; a map written that way would not import. See [the review](../audits/retrodoc-review-tilemaps.md).
- **D4. The imported layer `zOffset` reaches 1 at the eleventh layer.** The importer gives each layer `0.1 x index` (also to object layers). Layer 10 gets 1.0, which is the step between two render passes (`RenderPassDepthOffset`), so a layer can take the depth of the next pass. The import neither limits the layer count nor warns. See [the review](../audits/retrodoc-review-tilemaps.md).
- **D6. Rotation flags are imported and not drawn.** A tile rotated by 90 degrees in Tiled is saved with its diagonal flag and drawn flipped or not at all rotated, by the game and by the preview. The import shows one warning per layer that has flags: "Tiled flip/rotation flags were imported; horizontal and vertical static-tile flips are rendered, diagonal rotation remains limited.". See [the review](../audits/retrodoc-review-tilemaps.md).
- **D10. Object layers are imported, and nothing in the repository reads them.** The import copies the object layers of the map into the `.tileMap`; the engine code of this repository does not use them (nor the layer settings `depth.sortAnchor` and `depth.spawnAsEntity`). See [the review](../audits/retrodoc-review-tilemaps.md).
- **D22. A refused import leaves its files and has no history entry.** `FileOperationService.Import` copies the source file (`File.Copy`) before `EditorAssetImportService.ImportFile` runs, and its `catch` only reports the error. `TryImportOperation` then returns false, so `ContentBrowserPanel` creates no "Import" history entry and nothing can be undone. Any refusal leaves the copied `.tmx` or `.tmj` in the folder, with its entry in the in-memory asset catalog. A refusal during the tileset loop (a missing image: the tilesets of the earlier turns stay) or after it (a map of size 0 at `TileMapData.Validate`) also leaves the `.tileset` files, the images and the `.texture` files already written. See [the review](../audits/retrodoc-review-tilemaps.md).
- **D23. Reopening an open tile map resets its view.** Opening from the Content Browser a `.tileMap` whose document is already open reads the file again and resets the zoom, the position, the layer visibility and the selected layer (`GameEditor.TryOpenTileMapAsset` calls `TileMapEditorPanel.LoadAsset` without testing whether the panel was just created). No map data is lost: the document cannot be modified. See [the review](../audits/retrodoc-review-tilemaps.md).
- **Not verified in the editor.** The editor was started twice on a temporary copy of `Projects/RPGDemo` (the only project with a `.tileMap`) with `--open-asset Maps/map_1_1.tileMap` and a capture delay; both launches ran until their time limit with no screenshot, so the document was not seen on screen. The import dialog, the warning box and the Content Browser history entry were not driven either. `manual check missing`: open `Maps/map_1_1.tileMap` of RPGDemo, import a `.tmx` and a `.tmj`, and read the preview, the Inspector rows and the collision overlay against the code above.

## Screenshots

Not applicable: no screenshot of the document could be taken (see "Limitations", the last item).

## Links

- Engine guide: [tilemaps.md](../engine/tilemaps.md)
- Architecture: [tilemaps.md](../architecture/tilemaps.md)
- Tutorial: [tile-map.md](../tutorials/tile-map.md)
- Import from the Content Browser: [assets-editor.md](assets-editor.md)
- Inspector control: [editor-inspector.md](editor-inspector.md)
- Remote control and start-up options: [editor-remote-control.md](editor-remote-control.md)
- Review of the tile map system: [retrodoc-review-tilemaps.md](../audits/retrodoc-review-tilemaps.md)
- ADR: [ADR-0085](../decisions/0085-the-tiled-json-map-import-has-a-content-entry.md), [ADR-0011](../decisions/0011-tilemap-render-spaces.md), [ADR-0241](../decisions/0241-backfill-tilemap-depth-settings.md)
