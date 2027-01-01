# Tile maps

> **Status:** Implemented
> **Verified against:** `3488c77ec`; the collision bodies of breakable tiles against `6f76fd28f`; the tileset of a breakable tile against `78332cc40` + this change; an auto tile in a dynamically sorted layer against `ccb9be537` + this change; the imported layer offsets against `e249e3dc2` + this change; the rollback of a failed import against `6e8019811 + this change`; the saved collision shapes (ADR-0534) against `0b85ce53d` + this change; the collisions of a moved map against `073ebea5a` + this change (tests); grouped layers and empty XML tiles against `a9fdd62da` + this change (tests); the tile errors against `762349751` + this change
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** Entry point of the tile map system for game makers: the `.tileMap` and `.tileset` assets, layers, static, animated and auto tiles, flip flags, collisions of tiles and the `TileCollisionManager`, the `TileMapComponent` (changing tiles at run time, sorted overlay), the offscreen `TileMapSurfaceComponent`, the data produced by the Tiled import, and the limits found by the review.
> **Code:** `CasaEngine/Framework/Assets/TileMap/`, `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs`, `CasaEngine/Framework/Rendering/TileMapSurfaceComponent.cs`, `CasaEngine/Framework/Rendering/Depth/RenderPassDepthOffset.cs`, `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs`, `CasaEngine.EditorServices/EditorAssetImportService.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`

## Objective

A tile map is a grid of cells, each cell holding a tile of a tileset, stacked in layers. It is stored as a `.tileMap` asset that points to one or more `.tileset` assets, and a `TileMapComponent` draws it in the world and gives its tiles collision bodies. The map is an object of the world: where it appears on screen depends on the camera of the view, never on the map ([ADR-0011](../decisions/0011-tilemap-render-spaces.md)).

This page is the entry point. How layers are ordered against entities (`depth.*` properties, render passes, dynamic sort, sorted overlay, blend modes) is in [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md); this page summarises it and does not repeat it. How the system is built inside is in [../architecture/tilemaps.md](../architecture/tilemaps.md). The editor side is in [../editor/tilemaps-editor.md](../editor/tilemaps-editor.md) and a step-by-step path in [../tutorials/tile-map.md](../tutorials/tile-map.md). No OpenSpec spec covers tile maps.

## Concepts

- **`TileSetData`** (`CasaEngine/Framework/Assets/TileMap/TileSetData.cs`): a `.tileset` asset. It names the texture sheet (`SpriteSheetAssetId`), the size of one tile (`TileSize`) and a list of `TileData` looked up by id.
- **`TileData`** and its three kinds, selected by `TileType`:
  - `StaticTileData`: one source rectangle (`Location`) in the sheet.
  - `AnimatedTileData`: a list of frames (`AnimatedTileFrameData`: `TileId` of another tile of the same set, `DurationMilliseconds`) and a `Location` used when a frame id is unknown.
  - `AutoTileData`: six source rectangles (`Locations`), from which the runtime composes an auto tile that follows its neighbours.
  Every tile also has a `CollisionType` (`TileCollisionType`: `None`, `Blocked`, `NoContactResponse`), an optional `CollisionShape` (`Collision2d`), `IsBreakable` and free `CustomProperties`.
- **`TileMapData`** (`TileMapData.cs`): a `.tileMap` asset. `MapSize` in cells, the list of tileset asset ids (`TileSetDataAssetIds`), the layers (`Layers`), the object layers (`ObjectLayers`) and `CustomProperties`.
- **`TileMapLayerData`**: one layer. Three parallel lists of `MapSize.Width * MapSize.Height` entries, row by row (index `x + y * width`): `tiles` (tile id, `-1` = `TileMapLayerData.EmptyTileId`), `tileSources` (index into the tileset list, 0 when absent) and `tileFlags` (`TileCellFlags`). A layer also has a `Name`, a `zOffset`, `CustomProperties` and the parsed `Depth` settings.
- **`TileMapTileReference`**: a tileset index and a tile id, the pair that names a tile of a map. A tile id is only unique inside its tileset.
- **`TileCellFlags`**: `FlipHorizontal`, `FlipVertical`, `FlipDiagonal`, `HexagonalRotation`. Only the first two are drawn, and not on auto tiles (see Limitations, D6 and D20).
- **Chunk**: the draw and collision work is cut in square blocks of `TileMapComponent.ChunkTileSize` cells (16 by default) per layer (`TileMapChunk`, `TileMapCollisionChunk`). See [../architecture/tilemaps.md](../architecture/tilemaps.md).
- **`TileMapComponent`** (`CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs`, shown as "Tile Map"): the scene component that loads the assets, draws and builds the collisions.
- **`TileCollisionManager`**: the collider that the physics world reports for a tile body; it gives the scripts the tile data of the cell and lets them remove the tile.
- **`TileMapSurfaceComponent`** (`CasaEngine/Framework/Rendering/`): despite its name not a component of an entity, a plain owned object that paints a map into a render target.

## Features

- Several layers, visited in the order of the list (the stacking follows the Z of each layer, see [the architecture page](../architecture/tilemaps.md)); several tilesets per map (all with the same tile size).
- Static tiles, animated tiles (frame durations in milliseconds, advanced by the elapsed time) and auto tiles.
- Horizontal and vertical flips per cell (not applied to auto tiles, D20).
- Layer roles and passes from `depth.*` custom properties, so that layers sit behind or in front of entities; dynamically sorted layers; a sorted overlay of single tiles. Details in [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md).
- Tile collisions: `Blocked` solids and `NoContactResponse` sensors, from a per-tile volume or from the whole cell, with adjacent cells merged, except breakable cells, which have one body each.
- Breakable tiles: a script reads the tile data of the touched cell and removes it.
- Changing a map at run time: `SetTile`, `SetTileReference`, `SetTileFlags`, `RemoveTile`; chunks, auto tiles and collisions follow.
- A rotated or scaled map: an axis-aligned fast path, and a path through the full world matrix when the map has a rotation.
- Rendering a map into a texture shown on a 3D surface (`TileMapSurfaceComponent`).
- Import of Tiled maps (`.tmx`, `.tmj`) into the two asset types, from the editor.
- Navigation grids read the layer and tile properties `navigation.*` of a map (`NavigationGrid2D`, [ADR-0023](../decisions/0023-navigation-v1-on-tilemap-grids.md)); that system is not covered here.

## Prerequisites

- A texture asset for each tileset sheet, a `.tileset` asset for each sheet and a `.tileMap` asset (extensions `.tileMap` and `.tileset`, `Constants.FileNameExtensions`). The easiest way to get them is the Tiled import (see Configuration).
- An entity whose root component is a `TileMapComponent` with `TileMapDataAssetId` set, in a world that has a physics world if the tiles must collide.
- A camera. The 2D case uses a `Camera2dComponent` (the demo's `CreateCamera`); a perspective camera shows the map as a 3D object.
- The tiles are submitted through the shared `SpriteRendererComponent` created by `CasaEngineGame` (see [sprites.md](sprites.md)).

## Configuration

Assets are JSON. The samples below come from `Projects/RPGDemo/Maps/map_1_1.tileMap` and `Projects/RPGDemo/Maps/tile1.tileset` (32 x 32 tiles; the tileset holds 96 static tiles and 1 auto tile).

### `.tileMap` keys (`TileMapData.Load`, `TileMapLayerData.Load`, `EditorAssetJsonSerializer.SaveTileMapData`)

| Key | Meaning |
|---|---|
| `map_size` | `{ "w": 30, "h": 11 }`, in cells; must be positive |
| `tile_set_asset_ids` | list of tileset asset ids (read first); written only when the map has more than one tileset |
| `tile_set_asset_id` | the single tileset id (read when `tile_set_asset_ids` is absent; always written, with the first id) |
| `custom_properties` | map of string keys to values, read as strings |
| `layers` | list of layers (below) |
| `object_layers` | optional list of object layers (below) |

A layer:

| Key | Meaning |
|---|---|
| `name` | optional |
| `z_offset` | float; fine Z separation between layers (read unconditionally) |
| `tiles` | `W * H` integers, `-1` for an empty cell |
| `tile_sources` | optional, `W * H` tileset indices; written only when one differs from 0 |
| `tile_flags` | optional, `W * H` `TileCellFlags` values; written only when one is set |
| `custom_properties` | `depth.*` keys control depth; other keys are free |

An object layer has `name`, `z_offset`, `custom_properties` and `objects`; an object has `id`, `name`, `type`, `x`, `y`, `width`, `height` and `custom_properties`. The runtime does not draw them (see Limitations, D10).

`TileMapData.Validate` runs at load and rejects: a size that is not positive, no tileset id, an empty tileset id, a layer whose `tiles`, `tile_flags` or `tile_sources` count differs from `W * H`, and a tile source index outside the tileset list.

### `.tileset` keys (`TileSetData.Load`, `TileData.Load`, `SaveTileSetData`, `SaveTileData`)

| Key | Meaning |
|---|---|
| `sprite_sheet_asset_id` | the texture asset of the sheet |
| `tile_size` | `{ "w": 32, "h": 32 }` |
| `tiles[]` | one entry per tile |

A tile entry always has `type` (`Static`, `Animated`, `Auto`), `id`, `collision_type`, `is_breakable` and `collision` (the string `"null"` when there is no volume, otherwise a `Collision2d` object, with the shape keys of [a sprite volume](sprites.md); a compound shape is refused, [ADR-0534](../decisions/0534-every-collision-shape-is-saved-or-refused.md)), and optionally `custom_properties`. Then, by type:

- `Static`: `location` (`x`, `y`, `w`, `h` in texels).
- `Animated`: `location`, `animation_frames` (list of `{ "tile_id", "duration_ms" }`); `animation_2d_id` is read and saved but nothing uses it (D10).
- `Auto`: `auto_tile_index` (unused, D10) and `locations`, exactly six rectangles (D12).

A frame shorter than 1 ms is raised to 1 ms. An animated tile without frames shows its `location` and does not animate.

### Tiles from the Tiled import

`EditorAssetImportService.ImportTiledMap(sourceFilePath, destinationFilePath)` (and `ImportTiledMapContent`, the content entry of [ADR-0085](../decisions/0085-the-tiled-json-map-import-has-a-content-entry.md)) reads a `.tmx` or `.tmj` with `TiledMapImporter` and writes one `.tileset` per Tiled tileset, one `.tileMap`, and copies the sheet images as texture assets. What the files contain, as the code produces them:

- Every tile of a tileset becomes a tile entry numbered by its Tiled local id (0 to `tilecount - 1`): `Animated` when the Tiled tile has an animation with at least one frame of positive duration, `Static` otherwise. Never `Auto`.
- The first rectangle collision object of a tile becomes `collision_type: Blocked` with a rectangle `collision` volume (size and `rotation` kept; the position is copied, or converted when the object is turned, because Tiled turns it around its top left corner and the engine around its centre). Polygon, polyline and ellipse objects, and any further rectangle, are skipped with a warning. The importer never writes `NoContactResponse` or `is_breakable: true`.
- The Tiled `properties` of the map, of each layer, of each tile and of each object are copied to `custom_properties`. A layer property named `depth.role` in Tiled therefore becomes a depth setting of the layer.
- The flip bits of a Tiled gid become `tile_flags`; a gid maps to the first tileset whose range contains it.
- Layers get `z_offset` = `0.1` times its index up to ten layers, `1 / count` times its index beyond, so it stays below 1, the step between two render passes (object layers: the same rule with their own index and count). Maps already imported keep their values until imported again.
- Refused with `NotSupportedException`: non-orthogonal maps, infinite maps, a map without a tileset, a layer whose size differs from the map, compressed layer data, an encoding other than CSV or XML tile data, JSON layer data that is not an array of gids, a tileset without an image, a tileset whose tile size differs from the map. An XML tile without `gid` is an empty cell.
- Layers inside groups are imported flat, in Tiled order, named `Group/Layer`; the properties of a group pass to its layers, a layer's own property winning. The offset, opacity, hidden state, tint and parallax of a layer or group are not imported, nor are image layers; object layers are imported, grouped ones included, although the engine neither draws nor uses them. The import reports each of these in a warning.

## Required components

A `TileMapComponent` is a `SceneComponent` (`[DisplayName("Tile Map")]`). It is normally the root component of its entity (the demo and the world files do so).

- A parent `TileMapComponent` does not draw its child components: `TileMapComponent.Draw` does not call the base draw, while `Update` does call the base update. See Limitations, D5.
- Serialized key of the component: `tile_map_data_asset_id` (`TileMapComponent.Load`, `EditorEntityJsonSerializer.SaveTileMapComponent`).
- `ChunkTileSize` and `SkipMainPassDraw` are not serialized; `ChunkTileSize` is set from code only, the Inspector and the remote commands do not show it.
- The tile bodies are static bodies of the physics world of the component's world; no `CollisionComponent` is needed on the map entity.
- While the `LocalScale` of a map is zero on an axis it builds no collision body; its update builds them once the three axes are not zero ([ADR-0458](../decisions/0458-bodies-and-images-under-a-mirror-or-no-size.md)).
- A map mirrored by its own scale or by a parent keeps its bodies where its matrix places the tiles: a body takes the size of the map's `LocalScale` without its sign, and under a mirroring parent the axes of the drawn matrix. A body is a box, so a mirror changes nothing else; a `collision` shape other than a rectangle fills its cell (see Limitations, D7). The scale of a parent does not size the bodies ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)), and a parent scaled unevenly over a turned map (shear) has no exact box.
- The component implements `ICollideableComponent` and `IConditionalEntityUpdateSource`: the entity update runs for a map only while it has animated tiles or auto tiles to refresh.

## Visible lifecycle

1. The world initialises the component (`InitializeWithWorld`): it takes counted handles on the `.tileMap`, its tilesets and their textures ([ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)), works on a copy of the map data (`TileMapData.CreateWorldWorkingCopy`) so that changes made while the game runs never touch the loaded asset, validates it, and creates one runtime tile per cell. A bad cell (tile id unknown to its tileset) stops the initialisation with an exception.
2. The component is enabled (`OnEnable`): the collision bodies of every layer are created ([ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md)). Disabling the component removes them; the drawn chunks stay.
3. Each update: animated tiles advance by the elapsed time, and auto tiles marked dirty recompute their form.
4. Each draw: the visible part of the map is drawn layer by layer, then the sorted overlay.
5. Detaching the component gives back the buffers, the bodies and the asset handles.

A map assigned directly to `TileMapData` (as `TileMapDemo` does) has no asset id and is used as it is, without the working copy.

## C# usage

Create a map entity from an asset, from `CasaEngine.Demos/Demos/TileMapDemo.cs` (`Initialize`); the demo's `using` lines are `CasaEngine.Framework.Assets.TileMap` and `CasaEngine.Framework.Scene.Entities.Components`:

```csharp
var assetInfo = AssetCatalog.GetByFileName(@"Maps\map_1_1.tileMap");
var tileMapData = game.AssetContentManager.LoadCopy<TileMapData>(assetInfo.Id);

var entity = new Entity { Name = "TileMap" };
var tileMapComponent = new TileMapComponent();
entity.RootComponent = tileMapComponent;
entity.RootComponent.Position = new Vector3(0, 700, 0.0f);
tileMapComponent.TileMapData = tileMapData;

world.AddEntity(entity);
```

Cell (x, y) is drawn at `(position.X + tileWidth * x, position.Y - tileHeight * y)`: the map hangs from its position towards negative Y (`DrawTileMap`).

Break a tile from a collision handler, from `Projects/CasaEngine.RPGDemo/Scripts/ScriptPlayerWeapon.cs` (`HitWithGrass`):

```csharp
var tileData = tileCollisionManager.GetTileData();
if (tileData?.IsBreakable == true)
{
    tileCollisionManager.RemoveTile();
}
```

`GetTileData()` answers the data of the tile in the tileset of its cell, and `null` when the manager is detached (its body was removed), the cell is empty or that tileset does not know the id.

Change tiles by code: `component.SetTile(layer, x, y, tileId)`, `SetTileReference(layer, x, y, new TileMapTileReference(tileSetIndex, tileId))`, `SetTileFlags(layer, x, y, flags)`, `RemoveTile(layer, x, y)`, and the readers `GetTileId`, `GetTileReference`, `GetTileFlags`. These signatures are from `TileMapComponent.cs`; no example of them was compiled for this page (they are exercised by `CasaEngine.Tests/TileMap/`). Any change, of tile or of flags, bumps `TileRevision` and marks the affected chunks; a change of tile also refreshes the neighbouring auto tiles and rebuilds the collision of the chunk, and a call that changes nothing returns without doing anything. The map must be initialised first, otherwise `InvalidOperationException`.

Put a single tile in the sorted overlay, from `CasaEngine.Tests/TileMap/TileMapComponentSortedOverlayTests.cs`:

```csharp
var key = new RenderSortKey2D((int)RenderPass2D.YSortedWorld, 2, 3, 5, 7, 11, 13);
component.AddSortedOverlayTile(new TileMapTileReference(0, TileId), 2, 3, in key);
```

Show a map on a 3D surface, from `CasaEngine.Demos/Demos/TileMapSurfaceScreenDemo.cs` (`Initialize`): create the `TileMapComponent` with `SkipMainPassDraw = true`, then

```csharp
_tileMapSurface = new TileMapSurfaceComponent(game.GraphicsDevice, tileMapComponent)
{
    ClearColor = Color.Black,
};
_tileMapSurface.BindToMaterial(screenMaterial);
world.RegisterTileMapSurface(_tileMapSurface);
```

The surface is the size of the map in pixels times `Zoom` (at most `MaximumSurfaceSize`, 4096 per side), repaints only when the map changed (revision number, animated tiles, dirty auto tiles), and must be disposed by its owner. A mirrored or half turned map, whose world matrix has no rotation, is framed; a turned map is framed on the box of its corners and the texture takes the size of that box; a map seen edge on is not framed.

## Verified examples

- `TileMapDemo` (title "Tile map demo") was run from a temporary copy of its output folder with the copy as current directory, with `CASAENGINE_START_DEMO="Tile map demo"` and a capture after 4 s. It showed the demo's copy of the map `map_1_1.tileMap` (`CasaEngine.Demos/Content/Maps/`, loaded by `TileMapDemo`; it is not the RPGDemo copy in `Projects/RPGDemo/Maps/`) with the animated character and the demo's HUD window. Rectangular outlines are drawn over part of the map: the physics debug draw, which `DemosGame` turns on in every demo (`DisplayPhysics = true`), outlines the merged collision boxes of the tiles (the capture predates the per-cell bodies of breakable tiles).
- `CasaEngine.Tests/TileMap/` and the Tiled import tests (155 tests, all passed) exercise the data classes, chunks, collision lifecycle and merging, breakable tiles, depth offsets, dynamic sort, sorted overlay, culling and the surface invalidation. They ran; the samples above that were not run are marked "not compiled".
- The two snippets from `ScriptPlayerWeapon.cs` and `TileMapSurfaceScreenDemo.cs` were read, not run: `TileMapSurfaceScreenDemo` and `TileMap3dDemo` were not launched for this page.

![TileMapDemo: the demo's copy of the map with the rectangular outlines of the physics debug draw over it, the character near the left edge, partly behind the HUD window of the screen effect smoke](../images/engine/tilemaps-tile-map-demo.png)

## Editor integration

The editor opens a `.tileMap` asset in a document and reads it only: its inspector shows the map and the selected layer as read-only properties (`TileMapInspectorPanel`). The display name of the component is "Tile Map". The panels, their labels and the Tiled import command are in [../editor/tilemaps-editor.md](../editor/tilemaps-editor.md).

## Constraints

- All tilesets of one map share one tile size; otherwise the load throws `NotSupportedException`.
- A cell holds one tile of one tileset; tile ids are per tileset.
- Layer lists must have exactly `W * H` entries.
- Units: one tile is `TileSize` world units at scale 1; the map origin is its top-left corner, Y goes up in the world.
- `ChunkTileSize` is read when the chunks are built, at initialisation. Set it before the component is initialised (see Limitations, D19).
- Collision bodies exist only while the component is enabled in a world with a physics world.
- `TileMapSurfaceComponent` frames a map whose world matrix has no rotation (axis-aligned, mirrored or half turned) from its axes, and a turned map on the box of its corners; a map seen edge on leaves its texture empty.
- A map with a rotation, or with an axis against the world, takes the slower path through the world matrix. With a rotation, sorted overlay tiles are not drawn there, and dynamically sorted layers are drawn flat with a warning logged once per layer.

## Limitations

Defects of [the review](../audits/retrodoc-review-tilemaps.md) that touch the behaviour above. Nothing is corrected by this page.

- **Breakable cells cost one body each.** A cell with `is_breakable` and a collision has its own body, and its `TileCollisionManager` reads and removes that cell; a hit that touches several cells can remove several of them, one per physics step: removing a cell rebuilds the collision chunk and ends the other contacts, so a hit that lasts a single step removes one. A map with many breakable cells therefore has as many static bodies (RPGDemo has 58 in `map_1_1.tileMap`).
- **D1, merged walls**: a rectangle made of several merged cells (none of them breakable) has one `TileCollisionManager`, created for its top-left cell. `GetTileData` reads that cell and `RemoveTile` removes it, whichever cell was touched.
- **Auto tile in a dynamically sorted layer**: a layer with dynamic sort (`depth.sortMode` or `depth.ySort`) does not draw its auto tiles, which have no single sprite to sort; the other tiles are drawn and the component writes one warning. The sorted overlay refuses auto tiles when the tile is added.
- **D5**: the children of a `TileMapComponent` are updated but not drawn. Question left open by the review: no spec says whether a map should draw them.
- **D6**: `FlipDiagonal` (rotation) and `HexagonalRotation` are imported and saved but never drawn; the importer warns once per layer.
- **Mirrored maps** are visible: with an odd number of negative scales (X, Y or Z) on the map and its parents, its tiles are drawn without face culling ([ADR-0440](../decisions/0440-tile-map-images-and-bodies-follow-mirrors-and-flips.md)). A map without a mirror that is turned so that its back faces the camera is still culled in the world pass.
- **Flipped tiles**: the body of a tile with its own rectangle volume follows `FlipHorizontal` and `FlipVertical`, mirrored inside its cell, and is rebuilt when only the flags change. An auto tile ignores the flags (D20), for its body too; `FlipDiagonal` is not drawn (D6) and does not move the body. The rotation of a rectangle volume (`Collision2d.Rotation`, degrees, clockwise on the image) turns the body around the centre of the volume, and a single flip reverses it ([ADR-0443](../decisions/0443-a-rectangle-collision-volume-turns-around-its-centre.md)). Under a map scale which is not uniform, an angle which is not a multiple of 90 degrees is only approximated.
- **D7**: a tile whose collision volume is not a rectangle is treated as a full cell and merged with its neighbours, with one warning per tile id that names its shape, unless the tile is breakable (it then keeps a body of its own cell).
- **D8**: the collision profile of a tile's `Collision2d` is not used; tile bodies pick the default profile, or the Trigger profile for `NoContactResponse`.
- **A moved map takes its bodies with it** ([ADR-0585](../decisions/0585-bodies-follow-changes-made-in-play.md)). When the position, the rotation or the scale of the map or of a parent changes, the bodies are placed again at the end of the world update, before the physics steps. They stay static: what rests on the map is not carried. A move or a turn keeps the bodies and their contacts; a change of the map's own `LocalScale` builds them again. A change made after the world update is taken at the next one. Cost, measured in a Debug build on one machine for 1000 bodies: under 0.01 ms per update at rest. While the map moves, about 0.6 ms per update once the code is compiled, and 1 to 2.4 ms during the first few hundred updates: a large map moved every frame has a cost.
- **D10**: `depth.sortAnchor`, `depth.spawnAsEntity`, the `depth.*` settings of object layers, the object layers themselves, `animation_2d_id` and `auto_tile_index` are read but nothing in the repository acts on them.
- **D12**: tileset data errors come out without context: an unknown tile type throws a generic exception without the tileset name (a duplicate tile id is refused with an `InvalidDataException` that names the tileset and the id); an `Auto` entry with a seventh location throws `IndexOutOfRangeException`, and fewer than six leaves empty rectangles; a missing `collision` key fails the tile load; an unknown frame `tile_id` silently shows the tile's `location`.
- **D13**: the vertex indices of a chunk are 16 bits and `ChunkTileSize` has no upper bound; a chunk of N x N cells has 4 N² vertices, so above 128 cells per side the indices overflow 16 bits (D21 corrects D13: at 128 cells the highest index is 65 535, which fits if the indices are read as unsigned; how MonoGame reads them is not checked in the repository).
- **D14**: the Tiled importer reads a map of size 0 without refusing it (the editor import then refuses it at `TileMapData.Validate`, after the tilesets and textures are written, then taken back by the failed import; the review text of D14 says the error comes at load), does not check animation frame ids, and fails with an exception of Newtonsoft.Json, without layer name, on a gid that is not an integer.
- **D18** (question): copying a `TileMapComponent` without an asset id shares its `TileMapData` with the original.
- A change of `ChunkTileSize` after the component is initialised does not rebuild the chunks, while the lookups that mark chunks dirty use the new value: the wrong chunk is marked, or none, and the collision of the wrong chunk is rebuilt (`RebuildCollisionChunkForTile`), so the real chunk keeps its old bodies (**D19**).
- **D20**: an auto tile ignores the flip flags of its cell: `Tile.Draw` with flags drops them and `AutoTile` does not override it, and its rotated path draws with `SpriteEffects.None`. The importer never produces an auto tile; the case comes from a `.tileset` or a hand-written `SetTileFlags`. Whether this is intended is open.
- Two depth-related limits of the sorted paths (axis-aligned maps only, no rotated overlay) are in [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md).
- Not verified: a Tiled map saved by Tiled itself was not imported for this page (the import is covered by `TiledMapContentImportTests`, which ran).
- Defects D16 and D17 concern the editor document and are in [../editor/tilemaps-editor.md](../editor/tilemaps-editor.md).
- The importer reads orthogonal, finite maps only (hexagonal, isometric and infinite maps throw `NotSupportedException`).

## Performance

- Static tiles are batched per chunk and per tileset in vertex and index buffers, rebuilt only when a tile of the chunk or one of its neighbours changes (a change marks the 3 x 3 cells around it). One draw call per batch.
- Animated and auto tiles, and every tile of a dynamically sorted layer, are submitted one by one to the sprite queue, every frame. Keep animated tiles few on large maps, and prefer chunked layers for the ground.
- Only the visible range of cells is visited: the view frustum is clipped to the Z range of the drawn layers (with a margin of one cell). If the camera has no far plane, the whole map is visited.
- Counters: `LastVisitedTileCount`, `LastDrawnTileCount`, `LastVisitedChunkCount`, `LastStaticBatchCount`, `LastStaticBatchTileCount` describe the last draw.
- The review found no allocation per frame in the draw and update paths.
- A collision rebuild covers one chunk: raising `ChunkTileSize` makes each rebuild and each buffer larger.

## Common errors

- `InvalidOperationException` "TileMapData must be loaded..." or "TileSetData must be loaded...": a tile accessor was called before initialisation.
- `InvalidOperationException` "Unknown tile id '...' for tileset source '...' in layer ... at (x, y)": a cell names a tile that its tileset does not have.
- `ArgumentException` "Unknown tileset source index" / "Unknown tile id": `SetTile` or an overlay call with a reference the map does not know.
- `ArgumentException` "An overlay tile cannot reference the empty tile."; `NotSupportedException` "Sorted overlay tiles do not support tile type ...": overlay with an empty reference or an auto tile.
- `NotSupportedException` "TileMap runtime requires every tileset used by a map to have the same tile size."
- `InvalidOperationException` from `TileMapData.Validate` with the layer index (counts that do not match the map size).
- Warning "static chunk batch has no usable graphics resources" or "the sprite renderer refused a static chunk batch draw": the tiles of the chunk are not drawn; logged once per component.
- Warning on a `depth.*` key that is unknown or has a value that does not parse: the default applies (see [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md)).
- Tiles of a layer never show: its role is `CollisionOnly` or `ObjectSource`, which are never drawn.

## Links

- Architecture: [../architecture/tilemaps.md](../architecture/tilemaps.md)
- Editor: [../editor/tilemaps-editor.md](../editor/tilemaps-editor.md); tutorial: [../tutorials/tile-map.md](../tutorials/tile-map.md)
- Depth: [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md), [design notes](tilemaps-gestion-profondeur-design-notes.md)
- Related engine pages: [sprites.md](sprites.md), [physics-and-collision.md](physics-and-collision.md), [screen-effects.md](screen-effects.md)
- Review: [retrodoc-review-tilemaps.md](../audits/retrodoc-review-tilemaps.md)
- ADR: [0011](../decisions/0011-tilemap-render-spaces.md), [0023](../decisions/0023-navigation-v1-on-tilemap-grids.md), [0037](../decisions/0037-counted-handles-replace-load-and-categories.md), [0085](../decisions/0085-the-tiled-json-map-import-has-a-content-entry.md), [0240](../decisions/0240-backfill-tilemap-depth-integration.md), [0241](../decisions/0241-backfill-tilemap-depth-settings.md), [0257](../decisions/0257-components-register-in-onenable-and-ondisable.md)
