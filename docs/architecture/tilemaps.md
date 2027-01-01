# Tile maps architecture

> **Status:** Implemented
> **Verified against:** `3488c77ec`; the collision bodies of breakable tiles against `6f76fd28f`; the tileset of a breakable tile against `78332cc40` + this change; an auto tile in a dynamically sorted layer against `ccb9be537` + this change; the imported layer offsets against `e249e3dc2` + this change; the rollback of a failed import against `6e8019811 + this change`; the collisions of a moved map against `073ebea5a` + this change (tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How a `.tileMap` asset becomes pixels and bodies: the data classes, the runtime tile objects, the chunked draw paths, the order of the layers, the collision chunks and their merged rectangles, the offscreen surface, the Tiled import and the asset JSON, with the defects the review found.
> **Code:** `CasaEngine/Framework/Assets/TileMap/`, `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs`, `CasaEngine/Framework/Rendering/TileMapSurfaceComponent.cs`, `CasaEngine/Framework/Rendering/Depth/RenderPassDepthOffset.cs`, `CasaEngine/Framework/Assets/AssetLoaderRegistry.cs`, `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs`, `CasaEngine.EditorServices/EditorAssetImportService.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, `CasaEngine.Editor/Controls/TileMapEditorPanel.cs`, `TileMapHierarchyPanel.cs`, `TileMapInspectorPanel.cs`

This document describes the tile map system (S17 of the retrodocumentation audit) as the code stands. No OpenSpec spec covers it. The defects quoted below (D, X and C numbers) come from [the review](../audits/retrodoc-review-tilemaps.md); each was checked again against the code for this document, and nothing is corrected by it. For use, see [../engine/tilemaps.md](../engine/tilemaps.md); for depth ordering, [../engine/tilemaps-gestion-profondeur.md](../engine/tilemaps-gestion-profondeur.md); for the editor, [../editor/tilemaps-editor.md](../editor/tilemaps-editor.md).

## Solutions and projects

| Project | Solution | What it holds |
|---|---|---|
| `CasaEngine` | `CasaEngine.MonoGame.sln` and `CasaEngine.Editor.MonoGame.sln` | The runtime: `Framework/Assets/TileMap/` (data and runtime tile classes), `TileMapComponent`, `TileMapSurfaceComponent`, `RenderPassDepthOffset`, the asset loaders |
| `CasaEngine.EditorServices` | `CasaEngine.Editor.MonoGame.sln` | `Tiled/TiledMapImporter.cs`, `EditorAssetImportService` (writes the assets of an import), `EditorAssetJsonSerializer` (saves `.tileMap` and `.tileset`), `EditorEntityJsonSerializer` (saves the component) |
| `CasaEngine.Editor` | `CasaEngine.Editor.MonoGame.sln` | The read-only map document: `TileMapEditorPanel`, `TileMapHierarchyPanel`, `TileMapInspectorPanel`, opened by `GameEditor.TryOpenTileMapAsset` |
| `CasaEngine.Demos` | `CasaEngine.MonoGame.sln` | `TileMapDemo`, `TileMap3dDemo`, `TileMapSurfaceScreenDemo` |
| `CasaEngine.Tests` | test project | `CasaEngine.Tests/TileMap/` (16 files), `EditorServices/TiledMapContentImportTests.cs` |

`CasaEngine.EditorServices` references `CasaEngine` (`CasaEngine.EditorServices.csproj`), not the reverse.

## Runtime and editor boundary

- Runtime (`CasaEngine`): loading, drawing, collisions, `TileMapSurfaceComponent`. The classes in `Framework/Assets/TileMap/` have `Load(JObject)` readers but no writer.
- Tooling (`CasaEngine.EditorServices`): the Tiled importer and the savers. `TiledMapImporter` has no dependency on the engine beyond the data classes it fills (`TileMapTileReference`, `TileCellFlags`); `EditorAssetImportService` turns its `TiledMapImportDocument` into `TileSetData` and `TileMapData` and serializes them.
- Editor (`CasaEngine.Editor`): a document that shows a map and reads it; no cell is edited (`TileMapInspectorPanel` summary, "Nothing is edited from here").

The line is clean in one place only: the runtime classes in `Assets/TileMap/` also hold runtime state (`TileMapLayer`, `TileMapChunk`, `TileMapCollisionChunk`, `TileCollisionManager`), which the review notes would sit better beside `TileMapComponent` (review part 5).

## Dependencies

```mermaid
flowchart LR
    Tiled[".tmx / .tmj"] --> Importer["TiledMapImporter"]
    Importer --> ImportSvc["EditorAssetImportService"]
    ImportSvc --> Assets[".tileset + .tileMap + textures"]
    Assets --> Loader["AssetLoaderRegistry: TileMapData, TileSetData"]
    Loader --> Comp["TileMapComponent"]
    Comp --> Sprites["SpriteRendererComponent"]
    Comp --> Physics["IPhysicsWorld (static bodies)"]
    Comp --> Surface["TileMapSurfaceComponent"]
    Surface --> RT["RenderTarget2D"]
    Nav["NavigationGrid2D"] -. reads .-> Assets
```

- `TileMapComponent` depends on: `SpriteRendererComponent` (the game component, for the batches and the keyed sprites), `IPhysicsWorld` (`AddStaticObject`, `RemoveCollisionObject`, `ClearCollisionDataFrom`), `AssetContentManager.Acquire` (counted handles), `RenderPassDepthOffset`, `Collision2d`/`ShapeRectangle` (tile volumes), and `World.CurrentRenderFrame` for culling.
- What depends on it: `TileMapSurfaceComponent`; `World` (registers surfaces); `RenderPipeline.Render`; `NavigationGrid2D` reads `TileMapData` and its `navigation.*` properties; game scripts (`ScriptPlayerWeapon` uses `TileCollisionManager`).
- Graph limit: this section comes from `rg` and from reading; CodeGraph and Serena were not used, and an absent caller in `rg` is not a proof for code outside the repository.

## Responsibilities

| Type | Duty |
|---|---|
| `TileMapData` | The map asset: size, tileset ids, layers, object layers, properties; `Validate`; `CreateWorldWorkingCopy`; cell accessors |
| `TileMapLayerData` | One layer's lists (`tiles`, `tileSources`, `tileFlags`), `Depth`, `zOffset`, `HasDepthMetadata` |
| `TileMapObjectLayerData`, `TileMapObjectData` | Object layers, read and saved, not consumed (D10) |
| `TileSetData`, `TileData`, `StaticTileData`, `AnimatedTileData`, `AnimatedTileFrameData`, `AutoTileData` | The tileset asset and its tile kinds (id lookup in `_tileById`) |
| `TileMapDepthSettings`, `TileMapDepthRole` | Depth keys parsed from `depth.*` properties |
| `Tile`, `StaticTile`, `AnimatedTile`, `AutoTile`, `EmptyTile` | Runtime tile objects, one per cell, with `Update`, `Draw` and `GetCurrentSourceRectangle` |
| `TileMapLayer` | Runtime state of a layer: `Tiles`, `Chunks`, `CollisionChunks` |
| `TileMapChunk`, `TileMapStaticChunkBatch` | A block of cells; the static geometry (vertex and index buffers) per tileset |
| `TileMapCollisionChunk` | A block of cells for collision: its bodies and the merged rectangles |
| `TileCollisionManager` | The `ICollideableComponent` behind one tile body |
| `TileMapComponent` | Owns all of the above for one map; draws, updates, builds collisions, mutates tiles, keeps the sorted overlay |
| `TileMapSurfaceComponent` | Renders a `TileMapComponent` into a render target |
| `TiledMapImporter` | Reads `.tmx` (XML) and `.tmj` (JSON) into an import model |
| `EditorAssetImportService.ImportTiledMap*` | Writes the `.tileset`, `.tileMap` and textures of an import |

## Entry points

- Load an asset: `AssetLoaderRegistry` registers `AssetLoader<TileMapData>` and `AssetLoader<TileSetData>` (`CasaEngine/Framework/Assets/AssetLoaderRegistry.cs`).
- Put a map in a world: an entity whose root component is a `TileMapComponent`; from a world file, `TileMapComponent.Load` reads `tile_map_data_asset_id`; from code, `TileMapData` is assigned (`TileMapDemo`).
- Start of the runtime life: `TileMapComponent.InitializeWithWorld`.
- Per frame: `Update(float)` and `Draw(float)` of the component, and `World.DrawTileMapSurfacesToTextures()` called by `RenderPipeline.Render` for surfaces.
- Import: `EditorAssetImportService.ImportTiledMap(source, destination)` and `ImportTiledMapContent(...)`; both end in `ImportTiledMapDocument`.
- Editor: `GameEditor.TryOpenTileMapAsset`, routed by an `AssetDocumentRoute` on the `.tileMap` extension.

## Lifecycles

`TileMapComponent`:

1. `InitializeWithWorld`: releases everything from a previous initialisation (chunk buffers, bodies, handles, lists), takes `_physicsWorldContext` and `_spriteRendererComponent` from the world, then, if `TileMapDataAssetId` is set, `Acquire<TileMapData>` and `CreateWorldWorkingCopy`. `Validate`, `LoadTileSets` (acquire each tileset and its texture), then for each layer: one `Tile` per cell by `CreateRuntimeTile` (`EmptyTile`, `StaticTile`, `AnimatedTile` registered in `_animatedTiles`, `AutoTile` registered in `_autoTiles` and queued for refresh), `BuildChunks`, `RebuildLayerCollisionChunks`. Then `TileRevision++`.
2. `OnEnable`: `RebuildLayerCollisionChunks` for every layer. `RebuildCollisionChunk` creates nothing unless a physics world exists and `IsActiveInWorld`.
3. `Update`: `AnimatedTile.Update` for each registered tile; each dirty auto tile is updated, the dirty list cleared, `TileRevision++`; then `base.Update`.
4. `OnDisable`: `ReleaseCollisionObjects` (bodies removed, collision chunks marked dirty).
5. `Detach`: `DisposeChunkGraphicsResources`, `ReleaseCollisionObjects`, `ReleaseTileMapAssetHandles`.

A map with bodies registers with its world (`World.RegisterTileMapBodies`). At the end of `World.Update`, `FollowMovedCollisions` compares the map's `WorldMatrixWithScale` with the one the bodies were placed with; when it differs, each body takes the pose computed from its `TileBodyPlacement` (the same code as at creation) and its broad phase bounds are refreshed, or, when the body scale changed, the bodies are released and built again ([ADR-0585](../decisions/0585-bodies-follow-changes-made-in-play.md)). `ReleaseCollisionObjects` unregisters.

`AnimatedTile.Update` adds `elapsedTime * 1000` to a millisecond counter and loops over the frame durations. `AutoTile.Update` recomputes an 8-neighbour mask (same tile id and same tileset index in the left, right, top, bottom and four diagonal cells) and chooses up to four quarter sub-quads from the six rectangles of its `AutoTileData`.

Mutation (`SetTileReference`): updates the three layer lists; when the tile itself changes (not for a flags-only change), `ReplaceRuntimeTile` (unregisters the old auto or animated tile, creates the new tile), `RebuildCollisionChunkForTile` (the chunk's bodies are removed and recreated) and `MarkAffectedAutoTilesDirty` (the 3 x 3 cells around); then `MarkAffectedChunksDirty` (3 x 3 cells, hence up to four chunks) and `TileRevision++`.

`TileMapSurfaceComponent`: constructed with a device and a map; owns a `RenderTargetSurface`; `Dispose` frees it. It is not owned by the world: `World` only keeps a reference after `RegisterTileMapSurface`.

## Update and render order

Order for the world pass, from `TileMapComponent.DrawTileMap` (axis-aligned path):

1. Reset the five `Last*` counters.
2. `GetRenderedLayerWorldZRange`, then `TryGetVisibleTileRange`: the visible cell range from the camera frustum clipped to that Z slab, one cell of margin.
3. For each layer in list order (the list is never reordered): skip it if `Depth.ShouldRenderTiles` is false (`CollisionOnly`, `ObjectSource`); if `Depth.UsesDynamicSort`, draw its tiles one by one with `DrawDynamicSortedLayerTiles` and go on; otherwise, for each visible chunk, draw the static batches (`TryDrawStaticChunkBatch`, through `SpriteRendererComponent.DrawStaticBatch`), then submit the non-static tiles of the chunk through `Tile.Draw`.
4. `DrawSortedOverlayTiles`.

The visual order between layers is fixed by Z, not by the call order alone: a chunked layer is drawn at `translation.Z + GetLayerRenderZOffset * Z scale of the map`, where that value is `DeriveDepthOffset(RenderPass) + zOffset` for a layer that has `depth.*` keys and a role that keeps chunking, and `zOffset` for any other. Sorted layers and the overlay use `translation.Z` and a `RenderSortKey2D`. The rules and their reasons are in [../engine/tilemaps-gestion-profondeur.md](../engine/tilemaps-gestion-profondeur.md).

The sprites queued here are drawn when the sprite renderer is flushed for the view (`IViewFlushableRenderer`, see the depth page), not inside `TileMapComponent.Draw`; the static batches go to `SpriteRendererComponent.DrawStaticBatch`, which takes the current `RenderFrame`.

Paths that draw or flush outside that order:

- Rotated map (`IsAxisAlignedWorldMatrix` false): `DrawWithWorldMatrix` culls chunk by chunk against the frustum, draws every layer through its world matrix, draws the overlay and the dynamically sorted layers from position and signed scale when the matrix has no rotation; with a rotation it does not draw the overlay, and draws a dynamically sorted layer flat (warning once per layer, `_warnedDynamicSortRotatedLayers`).
- Offscreen surface: `RenderPipeline.Render` calls `world.DrawTileMapSurfacesToTextures()` for each distinct world before the views. `TileMapSurfaceComponent.DrawToTexture` installs an orthographic `RenderFrame` with `World.SetCurrentRenderFrame`, binds its target (inside a `GraphicsStateGuard`), clears it, calls `TileMapComponent.DrawTileMap()` directly, then `SpriteRendererComponent.Flush` so the queues are empty again, and restores the previous frame.
- `SkipMainPassDraw` makes `Draw` return at once, so a routed map is drawn only by its surface; the counters then describe the surface pass.

The order of `Update` between the component and others is that of the entity update policy; the component is updated only while `ShouldUpdateWhenConditional` is true (animated tiles or dirty auto tiles). This conditional policy is stated by the interface; the scheduler that applies it was not read for this document.

D5: `Draw` does not call the base draw, so the children of the component are never drawn (the base `Update` is called).

`DrawDynamicSortedLayerTiles` skips an `AutoTile` cell, which has no single source rectangle, and warns once for the component (`_warnedDynamicSortAutoTile`).

## Data flows

```mermaid
flowchart TD
    A[".tileMap + .tileset JSON"] -->|"Load"| B["TileMapData / TileSetData"]
    B -->|"CreateWorldWorkingCopy"| C["working TileMapData"]
    C -->|"CreateRuntimeTile per cell"| D["TileMapLayer.Tiles"]
    C -->|"BuildChunks"| E["TileMapChunk list"]
    E -->|"RebuildStaticChunkBuffer"| F["vertex + index buffers per tileset"]
    F -->|"DrawStaticBatch"| G["SpriteRendererComponent"]
    D -->|"Tile.Draw / DrawSprite with key"| G
    C -->|"RebuildCollisionChunk"| H["merged rectangles + tile volumes"]
    H -->|"AddStaticObject"| I["physics bodies + TileCollisionManager"]
```

1. Asset to data: `TileMapData.Load` and `TileSetData.Load` (the loaders); `TileMapData.Validate` at the end of `Load` and again at `InitializeWithWorld`.
2. Data to runtime tiles: `CreateRuntimeTile` resolves the cell through `TryGetTileData(tileSourceIndex, tileId)` in `_tileSets[source]` and the texture in `_tileSetTextures[source]`.
3. Static geometry: `RebuildStaticChunkBuffer` visits the cells of a chunk; a cell whose tile data is a `StaticTileData` becomes a quad (`AddStaticTileQuad`: four `VertexPositionTexture`, six 16-bit indices, UVs swapped for flips) in the batch of its tileset index; any other tile sets `containsDynamicTiles`. `UploadStaticGeometry` copies to GPU buffers, reallocated only when too small or from another device.
4. Dynamic tiles: `Tile.Draw` ends in `SpriteRendererComponent.DrawSprite`.
5. Collision: `RebuildCollisionChunkForType` runs for `Blocked` then `NoContactResponse`. A cell of that type whose `CollisionShape.Shape` is a `ShapeRectangle` gets its own body (`CreateCollisionObject(layer, x, y, Collision2d, type)`, placed at the tile origin plus the volume's `LocalPosition`; a rectangle of zero size gives no body). A breakable cell without a rectangle volume also gets its own body, of one cell, so that its manager knows the cell. Every other cell of that type, including a cell with a non-rectangle shape (D7) or none, sets a flag in the chunk's solid grid. `TileMapCollisionChunk.BuildMergedTileRectangles` then merges the flags greedily (widest run along the row, then extended downward while whole rows are solid) into rectangles, one body each (`CreateCollisionObject(layer, Rectangle, type)`). A body is a `Box`, static, friction 0; a `NoContactResponse` body uses `PhysicsType.Static` and `CollisionProfileNames.Trigger`; both are registered with the physics world with a `TileCollisionManager` as collider.
6. Collision profile: D8, the profile name of a tile's `Collision2d` is not read by `TileMapComponent`. Its rotation turns the body of a rectangle volume around its centre, reversed by a single flip ([ADR-0443](../decisions/0443-a-rectangle-collision-volume-turns-around-its-centre.md)).
7. The `TileCollisionManager` of a merged rectangle is created with the rectangle's top-left cell (`tileBounds.X`, `tileBounds.Y`); its `RemoveTile` and `GetTileData` index that cell only. This is why breakable cells are not merged.
8. `GetTileData` uses the component's resolver, `TryGetTileData(layerData, tileIndex, out)`, so the tile is read in the tileset of its cell (`tileSources`).
9. Import: see Asset pipeline.

## Memory and ownership

- Asset handles: `_tileMapDataHandle`, `_tileSetHandles`, `_tileSetTextureHandles` (`AssetHandle<T>`, [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)) are held for the life of the component and disposed in `ReleaseTileMapAssetHandles`, at the start of `InitializeWithWorld` and in `Detach`.
- The working copy: `TileMapData.CreateWorldWorkingCopy` duplicates the three per-tile lists of each layer; name, depth settings, `zOffset`, properties, size, tileset ids and object layers are shared with the template (object layers are added by reference). It is made only when `TileMapDataAssetId` is set. The constructor of copy (`TileMapComponent(TileMapComponent)`) copies the references `TileMapData` and `TileSetData` (D18).
- Runtime tiles: one `Tile` object per cell, per layer, created at initialisation (an `EmptyTile` for an empty cell); a mutation replaces the tile of the cell.
- GPU buffers: each `TileMapStaticChunkBatch` owns a `VertexBuffer` and an `IndexBuffer` and its CPU arrays; `DisposeGraphicsResources` on rebuild with no geometry, on trimming, on `InitializeWithWorld` and on `Detach`. Arrays grow by `Array.Resize` and are kept between rebuilds.
- Bodies: `_collisionObjects`, `_collisionManagersByBody` and the per-chunk lists; `RemoveCollisionObject` detaches the manager (`IsAttached` false, so a collision still queued answers `null`), clears the physics world's data for it, removes the body and disposes it.
- Sorted overlay: `_sortedOverlayTiles` (struct list), `_overlayTileCache` (one `Tile` per `TileMapTileReference`, reference-counted by live entries, never evicted except at initialisation). The cache is keyed by a struct with `IEquatable<T>` so lookups do not box.
- Surface: owns its `RenderTargetSurface`, the list of texture bindings (`Action<Texture2D>`), and must be disposed by its creator; the maximum side is 4096.
- Dead state in the area: `TileMapLayer.CollisionObjects` (receives only `null`), `TileMapChunk.ContainsAnimatedTiles`, `_tileSetTexture`, `PhysicsType`, `AutoTile.RemovedTileFromLayer`, `AutoTileSetData`, `AutoTileTileSetData`, `TileMapLayerData.IsInside` and the four-argument `GetTileIndex` (D11, X6, C2).

## Threading

No threading found in `Framework/Assets/TileMap/`, `TileMapComponent`, `TileMapSurfaceComponent` or `TiledMapImporter` (`rg` for `async`, `Thread`, `Task.`, `lock (` and `event` finds nothing there). The component is used on the update and draw thread of the game; GPU buffers are created in the draw path.

## Events

None. The classes declare no event. Tile bodies deliver collisions through the physics world's `ICollideableComponent` contract (`TileCollisionManager.Collisions`); a script receives them in its own `OnHit` (`ScriptPlayerWeapon`). `TileMapSurfaceComponent` calls the texture bindings it was given (`BindTexture`, `BindToMaterial`) when its target is resized.

## Serialization

Reading: `TileMapData.Load`, `TileMapLayerData.Load`, `TileMapObjectLayerData.Load`, `TileSetData.Load`, `TileData.Load` and subclasses, `TileMapComponent.Load` (`tile_map_data_asset_id`). Writing: `EditorAssetJsonSerializer.SaveTileMapData`, `SaveTileMapLayerData`, `SaveTileSetData`, `SaveTileData`, and `EditorEntityJsonSerializer.SaveTileMapComponent`. The keys are tabulated in [../engine/tilemaps.md](../engine/tilemaps.md) (Configuration) and are not repeated.

Facts that matter to a contributor:

- A map asset is read with the legacy key `tile_set_asset_id` when `tile_set_asset_ids` is absent, and the saver writes both for a map with more than one tileset.
- `tile_sources` and `tile_flags` are written only when they carry information; when read as empty they are treated as all-zero (`GetTileSourceIndex`, `GetTileFlags`).
- `custom_properties` are read as strings (`LoadCustomProperties`; JSON null becomes an empty string).
- `collision` of a tile is the string `"null"` or an object, in both directions; the reader tests `ToString() != "null"` (D12).
- `TileMapLayerData.Load` parses the depth settings once and sets `HasDepthMetadata`; the working copy carries both.
- There is no version key in either asset.

A sample is `Projects/RPGDemo/Maps/map_1_1.tileMap` (30 x 11, four layers, `tile_set_asset_id` only) with `Projects/RPGDemo/Maps/tile1.tileset`.

## Asset pipeline

Import of a Tiled map, in order (`TiledMapImporter`, `EditorAssetImportService`):

1. `TiledMapImporter.Import` selects `ImportTmx` (XML) or `ImportTmj` (JSON) from the extension; `ImportJson` also serves the content entry (the tileset text comes from a resolver, [ADR-0085](../decisions/0085-the-tiled-json-map-import-has-a-content-entry.md)).
2. Checks: orthogonal, not infinite, layer size equal to map size, tile size equal across tilesets, image-based tilesets, no compression, CSV or XML encoding (JSON data as an array of gids).
3. Each gid goes through `ConvertGid`: the flag bits (top four) become `TileCellFlags`, the rest selects the first tileset whose `FirstGid` range contains it and the local id; an unknown gid throws `InvalidDataException`; gid 0 is the empty cell.
4. The import model (`TiledMapImportDocument`: tilesets, `TiledTileLayer`, `TiledObjectLayer`, warnings) is built. Layers keep file order; `ZOffset` = index * 0.1 up to ten layers, index * 1 / count beyond (`GetLayerDepthStep`), so it stays below 1, the step of `RenderPassDepthOffset`.
5. `ImportTiledMapDocument` imports each sheet image as a texture asset, builds a `TileSetData` per tileset (`CreateTileSetData`) and one `TileMapData` (`CreateTileMapData`), saves them, registers them in the catalog and returns the created file names and the warnings.

The importer is deterministic: lists keep the file order, tilesets keep declaration order, numbers are read with `CultureInfo.InvariantCulture` (review D14, Faits).

At run time the loaders (`AssetLoader<TileMapData>`, `AssetLoader<TileSetData>`) are used through the asset content manager and its counted handles; the demo uses `LoadCopy`.

## Errors

- Load: `Validate` throws `InvalidOperationException` with the layer or tileset index (sizes, counts, source index); `TileSetData.Load` throws a generic exception for an unknown tile type and the dictionary exception for a duplicate id, without the tileset name; an `AutoTileData` with more than six locations throws `IndexOutOfRangeException` (D12).
- Initialisation: unknown tile id in a layer, `InvalidOperationException` with the layer and cell; different tile sizes, `NotSupportedException`; no tileset, `InvalidOperationException`.
- Draw: once-per-component warnings (`_loggedMissingStaticBatchResources`, `_loggedStaticBatchDrawRefused`) when a chunk batch cannot be drawn; once-per-layer warning for the rotated dynamic-sort case; `depth.*` parse warnings at load with the layer name; once-per-component warning for an auto tile in a dynamically sorted layer.
- Runtime API: `EnsureTileMapLoaded` and `EnsureValidTileReference` throw `InvalidOperationException` and `ArgumentException`.
- Import: `NotSupportedException` for unsupported formats, `InvalidDataException` for broken data, `FileNotFoundException` for a missing sheet image; skipped content goes to `Warnings`; group layers are imported flat, and image layers are named in a warning.
- D13, corrected by D21 ([the review](../audits/retrodoc-review-tilemaps.md)): `ChunkTileSize` accepts any positive value while the chunk indices are 16 bits. A chunk of N x N cells of one tileset has 4 N² vertices; at 128 cells per side the highest index is 65 535, which fits if the indices are read as unsigned, and above 128 cells per side the indices overflow. That reading by MonoGame and the GPU is a hypothesis, not checked in the repository.
- D14: the Tiled importer does not refuse a map of size 0; the editor import refuses it later, at `TileMapData.Validate` (`EditorAssetImportService.CreateTileMapData`), after the tilesets and textures are written, then taken back by the failed import (the review text of D14 says the error comes at load).
- D15: the XML importer requires a `gid` on each `<tile>`; whether that matches Tiled is open.
- Not verified: how `AssetContentManager` reports a missing tileset or texture (`LoadTileSets` assumes a non-null `Asset`); review part 6 did not read it either.

## Extension points

- A new tile kind: add a `TileType` value, a `TileData` subclass read in `TileSetData.Load` and saved in `SaveTileData`, a `Tile` subclass, and a `case` in `CreateRuntimeTile` (and `CreateOverlayTile` if it may sit in the overlay) and in `RebuildStaticChunkBuffer` if it is not dynamic. Each of these switches exists today.
- A new import format: fill a `TiledMapImportDocument`-like model and reuse `CreateTileSetData` / `CreateTileMapData`; the two importer halves (XML and JSON) are written in parallel (X4).
- A script reacts to tile contact through the collider `TileCollisionManager` of a collision (cast of `Collision.ColliderA` or `ColliderB`), as `ScriptPlayerWeapon` does.
- The surface accepts any consumer through `BindTexture(Action<Texture2D>)`.
- No registry or interface is provided for tile behaviours; the switches above are the only extension sites.

## Performance constraints

- Hot paths: `DrawTileMap`, `DrawDynamicSortedLayerTiles`, `DrawSortedOverlayTiles`, `TryDrawStaticChunkBatch`, `Update`. The review read them for allocation and found none per frame (explicit `for` loops, struct keys, warnings logged once). The frustum and its corners are cached (`_cullingFrustum`, `_frustumCorners`).
- Static tiles cost one draw per batch and nothing per tile; dynamic tiles cost one sprite submission each, every frame; an `AutoTile` submits up to four.
- A change rebuilds the static buffers of up to four chunks (visual dirty flag), and the bodies of one chunk. Collision rebuilds recreate all the chunk's bodies, not only the changed cell.
- Culling is by cell range for the axis-aligned path and by chunk bounding box for the rotated path; the plane-slab clipping has a conservative fallback to the full range when the frustum is unbounded.
- `TileMapSurfaceComponent` repaints a static map only when `TileRevision` changed; a map with animated tiles repaints each frame.
- `Update` and the draw loops use `for` over `List<T>` by index.

## Patterns in use

- Chunking with dirty flags (`TileMapChunk.DirtyVisual`, `TileMapCollisionChunk.Dirty`) and a revision counter (`TileRevision`) for consumers.
- Template and working copy (`CreateWorldWorkingCopy`): the loaded asset stays pristine, the world works on a copy.
- Data and runtime pairs: `TileData` and `Tile`, `TileMapLayerData` and `TileMapLayer`; they separate stored data from run-time state, with no duplicated processing (review part 4, point 11).
- Flyweight with reference counting for overlay tiles (`_overlayTileCache`, `CachedOverlayTile.RefCount`).
- Greedy rectangle merging (`BuildMergedTileRectangles`).
- Duplicates listed by the review, stated as facts:
  - X1: the animated-frame advance exists in `AnimatedTile.Update` and in `TileMapEditorPanel.AnimatedCellState`.
  - X2: the conversion of `TileCellFlags` to `SpriteEffects` is written four times (`StaticTile`, `AnimatedTile`, `TileMapComponent.GetTileSpriteEffects`, `TileMapEditorPanel`), and `AddStaticTileQuad` swaps UVs with the same two flags. D6: the diagonal flag is missing in all of them.
  - X3: the two `CreateCollisionObject` overloads have identical bodies from the body creation on.
  - X4: the Tiled importer reads TMX and TMJ with parallel methods.
  - X5: tileset and texture loading is written in `TileMapComponent.LoadTileSets` and `TileMapEditorPanel.LoadTileSets`, with different checks.
  - X6: the cell index is computed by `TileMapData` and by `TileMapLayerData` (the latter has no caller).
  - C1: two visible-range computations (component and editor panel). C2: `AutoTileSetData` and `AutoTileTileSetData` duplicate `TileSetData`'s role and have no caller.
- Naming: `TileMapSurfaceComponent` is not a component of an entity (review part 4, point 3).

## Related ADRs

- [ADR-0011](../decisions/0011-tilemap-render-spaces.md): the map is a world-space object; the camera or a render target decides its display; `TileMapSurfaceComponent`.
- [ADR-0023](../decisions/0023-navigation-v1-on-tilemap-grids.md): navigation grids built from `TileMapData`.
- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted asset handles.
- [ADR-0085](../decisions/0085-the-tiled-json-map-import-has-a-content-entry.md): content entry of the Tiled JSON import.
- [ADR-0240](../decisions/0240-backfill-tilemap-depth-integration.md) and [ADR-0241](../decisions/0241-backfill-tilemap-depth-settings.md): depth integration and depth settings (both Proposed).
- [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md): collision bodies created in `OnEnable` and removed in `OnDisable` (Proposed).
