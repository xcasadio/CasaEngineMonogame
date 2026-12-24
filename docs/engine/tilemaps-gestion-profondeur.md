# Modern depth management for TileMaps

> **Status:** Partial
> **Verified against:** `3488c77ec`
> **Verification:** code, build, tests, manual check missing
> **Summary:** How 2D depth is ordered between TileMap layers and entities: `RenderSortKey2D`, `RenderPass2D`, `DepthSortable2DComponent`, `depth.*` layer properties, dynamically sorted layers, the sorted tile overlay and the per-sprite blend mode. The object-layer-to-entity part and the 2D render queue are not built and live in the design notes.
> **Code:** `CasaEngine/Framework/Rendering/Depth/`, `CasaEngine/Framework/Assets/TileMap/TileMapDepthSettings.cs`, `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs`, `DepthSortable2DComponent`, `SpriteRendererComponent`

The parts that are not built (elevation resolution, sortable objects coming from object layers, `SortingGroup2D`, per-view 2D render queue, target use cases, remaining steps) are in [tilemaps-gestion-profondeur-design-notes.md](tilemaps-gestion-profondeur-design-notes.md).

## Goal

This document describes how CasaEngine handles visual depth in 2D, top-down, 2.5D or isometric worlds, so that the following coexist:

- fixed TileMap layers;
- fast static chunks;
- characters, NPCs and enemies;
- props, interactive objects and effects;
- foregrounds such as roofs, foliage, arches and ceilings.

The central rule is the following:

```text
The TileMap provides the scenery, the zones, the placed objects and the constraints.
Entities stay entities of the world.
2D rendering provides the common visual order between the TileMap and the entities.
```

A character is not "integrated" into `TileMapComponent` in the sense of ownership or special rendering: it is rendered in the same visual space as the TileMap, with the same depth rules (`RenderSortKey2D`).

---

## TileMap rendering

`TileMapComponent.DrawTileMap` (axis-aligned path) walks the layers of `TileMapData.Layers` in their order; `Layers` is never reordered (the layer index stays a stable addressing key). A layer whose `Depth.ShouldRenderTiles` is false (roles `CollisionOnly` and `ObjectSource`) draws nothing. For the others:

- static tiles are grouped into chunks, sent to `SpriteRendererComponent.DrawStaticBatch`;
- the non-static tiles of a chunk go back through `Tile.Draw`, hence through the queue of the sprite path, emptied after the static batches of the view;
- a layer in dynamic sort (see below) leaves the chunks and submits each tile with its own `RenderSortKey2D`.

Available data: `TileMapData.CustomProperties`, `TileMapLayerData.CustomProperties`, `TileMapObjectLayerData.CustomProperties`, `TileMapObjectData.CustomProperties`, `TileData.CustomProperties`, `TileMapLayerData.zOffset` (JSON key `z_offset`) and `TileMapObjectLayerData.zOffset`. Only the `depth.*` keys of tile layers and object layers are interpreted (`TileMapDepthSettings`); those of a tile layer drive rendering, those of an object layer are parsed but not consumed at render time.

The world draws with a `RenderFrame`: during `World.Draw(in RenderFrame frame)` it exposes `World.CurrentRenderFrame`. Renderers implement `IViewFlushableRenderer` (`Flush(in RenderFrame, RenderStats)`) and are flushed per view; 2D depth sorting plugs into this pipeline (`SpriteRendererComponent` sorts its list by `RenderSortKey2D`/Z at flush).

---

## Problem solved

In a 2D or 2.5D RPG, an entity must pass naturally in front of or behind scenery elements (tree, arch, chest, bridge, roof, canopy). A simple `z_offset` per layer is not enough for these cases; sorting every tile against every entity would be too costly and would make static chunks useless. The engine therefore separates two families:

```text
Fixed / chunkable rendering
    ground, flat details, massive foregrounds, large static areas

Sortable rendering
    characters, NPCs, enemies, tall props, interactive objects, effects tied to entities
```

---

## 2D sort key

Every element rendered on the sorted path carries a `RenderSortKey2D` (`CasaEngine/Framework/Rendering/Depth/RenderSortKey2D.cs`): a `readonly struct` (`IComparable`, `IEquatable`, operators `==` and `!=`) of seven integers, compared in this order:

```text
RenderPass, SortingLayer, OrderInLayer, Elevation, SortCoordinate, LocalSortOffset, StableId
```

There is no packing into a `long`: the comparison is lexicographic, field by field. `RenderSortKey2D.Default` is `RenderPass = YSortedWorld` (300) and all other fields at 0.

### RenderPass2D

`RenderPass2D` (`CasaEngine/Framework/Rendering/Depth/RenderPass2D.cs`):

| Value | Integer |
|---|---|
| `Background` | 0 |
| `Ground` | 100 |
| `GroundDetails` | 200 |
| `YSortedWorld` | 300 |
| `Foreground` | 400 |
| `Effects` | 500 |
| `ScreenEffects` | 750 |
| `UI` | 1000 |

`ScreenEffects` is the full-screen fade/tint overlay (`ScreenEffectComponent`), above any world/effects layer and below the UI. The fixed passes stay fast and can contain chunks; `YSortedWorld` contains the dynamically sorted entities and props.

### SortingLayer and OrderInLayer

`SortingLayer` is an integer. For a TileMap layer, `depth.sortingLayer` accepts an integer or a string: a string is hashed by `TileMapDepthSettings.GetStableSortingLayerId` (case-insensitive FNV-1a, positive result; an empty or blank string gives 0). The default is the integer of the pass (`(int)RenderPass`). The engine defines no list of layer names: the project chooses them. `OrderInLayer` gives stable local orders.

### Elevation

`Elevation` is the logical level (bridges, platforms), not the vertical position on screen. The engine compares it in the key; it does not deduce it from any zone of the map (the resolution is in the design notes).

### SortCoordinate and SortAnchor

The sort coordinate is not `Entity.Position.Y`: `DepthSortable2DComponent` computes it from a `SortAnchorLocal` (local X/Y offset added to the world position) and its `SortMode` (`DepthSortMode2D`), as `(int)MathF.Round(value * 100)`:

| `DepthSortMode2D` | Coordinate |
|---|---|
| `None` | 0 |
| `TopDownYDown` | `Y` of the anchor point |
| `TopDownYUp` | `-Y` of the anchor point (default of the component) |
| `IsometricAxis` | `X - Y` |
| `ScreenProjected` | screen Y of the anchor point projected by `RenderFrame.ViewProjection`; without a frame, falls back to `-Y` |

An unrecognised value falls back to `-Y`.

### LocalSortOffset and StableId

`LocalSortOffset` adjusts a visual detail without changing the logical position. `StableId` breaks the tie between two items with the same key: `DepthSortable2DComponent.StableId` if it is not 0, otherwise an FNV-1a hash of the entity `Id` computed at `Attach`; for a tile of a sorted layer, it is the index of the tile in its layer.

---

## DepthSortable2DComponent

`DepthSortable2DComponent` (`[DisplayName("2D Depth Sortable")]`, `CasaEngine/Framework/Scene/Entities/Components/DepthSortable2DComponent.cs`) gives an entity its depth with no dependency on `TileMapComponent`. Properties and defaults:

| Property | JSON key | Default |
|---|---|---|
| `RenderPass` | `render_pass` | `YSortedWorld` |
| `SortingLayer` | `sorting_layer` | `(int)YSortedWorld` (300) |
| `OrderInLayer` | `order_in_layer` | 0 |
| `Elevation` | `elevation` | 0 |
| `SortAnchorLocal` | `sort_anchor` (`{x, y}`), `sort_anchor_x`, `sort_anchor_y` | `(0, 0)` |
| `LocalSortOffset` | `local_sort_offset` | 0 |
| `SortMode` | `sort_mode` | `TopDownYUp` |
| `StableId` | `stable_id` | 0 (hash of the entity `Id`) |

`BuildSortKey(Vector3 worldPosition[, RenderFrame? frame])` produces the `RenderSortKey2D`. `StaticSpriteComponent` and `AnimatedSpriteComponent` find this component on their entity (`GetComponent<DepthSortable2DComponent>()`) to order their sprites. `EditorEntityJsonSerializer.SaveDepthSortable2DComponent` writes the keys of the component. An entity without this component, or outside a TileMap, stays renderable.

---

## Layer roles and `depth.*` properties

A tile layer declares its depth through the `depth.*` keys of its `custom_properties`, read by `TileMapDepthSettings.FromCustomProperties` (called by `TileMapLayerData.Load` with the default role `Ground`, and by `TileMapObjectLayerData` with `ObjectSource`). `z_offset` is still read.

`TileMapDepthRole`: `Background`, `Ground`, `GroundDetails`, `YSortedSource`, `Foreground`, `CollisionOnly`, `ObjectSource`, `Debug`. Default pass by role: `Background` to `Background`, `Ground` to `Ground`, `GroundDetails` to `GroundDetails`, `YSortedSource` and `ObjectSource` to `YSortedWorld`, `Foreground` to `Foreground`, `CollisionOnly` to `Ground`, `Debug` to `Effects`. Default sort mode: `TopDownYUp` for `YSortedSource` and `ObjectSource`, `None` otherwise; `SpawnAsEntity` is true by default for `ObjectSource`.

The twelve keys read (`TileMapDepthSettings`):

```text
depth.role              depth.renderPass         depth.sortingLayer     depth.orderInLayer
depth.elevation         depth.sortAnchor ("x,y") depth.sortAnchorX      depth.sortAnchorY
depth.localSortOffset   depth.sortMode           depth.ySort            depth.spawnAsEntity
```

`depth.sortAnchorX` and `depth.sortAnchorY` win over `depth.sortAnchor`; `depth.ySort = true` gives `TopDownYUp` if `depth.sortMode` is not set (or is `None`). Enumerations accept the name (case-insensitive) or the integer; booleans accept `true`/`false`/`1`/`0`.

Examples:

```text
depth.role = Ground
depth.sortingLayer = Ground
depth.orderInLayer = 0
depth.elevation = 0

depth.role = Foreground
depth.sortingLayer = ForegroundCanopy
depth.orderInLayer = 10
```

`Projects/RPGDemo/Maps/map_1_1.tileMap` carries `depth.role`, `depth.renderPass`, `depth.orderInLayer` and `depth.elevation` on its layers.

### Validation at load

`TileMapDepthSettings.FromCustomProperties` (the overload that takes the layer name, called by `TileMapLayerData.Load`) emits a `Logs.WriteWarning` for: an unrecognised `depth.*` key; an enumeration key (`role`, `renderPass`, `sortMode`) with a value outside the enumeration; an integer key (`orderInLayer`, `elevation`, `localSortOffset`) with a non-integer value; a boolean key (`ySort`, `spawnAsEntity`) with a non-boolean value. In each case the default applies, never a load failure. `depth.sortingLayer` is exempt (any string is hashed). Non-numeric values of `depth.sortAnchor`, `depth.sortAnchorX` and `depth.sortAnchorY` are ignored without a warning. The overload without a layer name stays silent (used by `TileMapObjectLayerData`).

There is no import error for an invalid value: each reader falls back to its default. Making a load path shared by the editor import and existing maps fail would require a mechanism decision that no work item has taken.

---

## Chunked layers and render pass

A layer **carries depth metadata** (`TileMapLayerData.HasDepthMetadata`) if at least one key of its `CustomProperties` starts with `depth.`. The test is on the raw key, not on the parsed value (the settings are a structure without a presence flag: an explicit `depth.role = Ground` and an absent key would give identical settings). `HasDepthMetadata` is computed at load and carried by `CreateWorldWorkingCopy`; the component draws that working copy. A layer without any `depth.*` key draws at `worldZ = translation.Z + layer.zOffset`.

For a layer that carries metadata, whose role keeps chunking (`KeepsStaticChunking`: `Background`, `Ground`, `GroundDetails`, `Foreground`, `Debug`) and that is not `UsesDynamicSort` (`GetLayerRenderZOffset`):

```text
worldZ = translation.Z + DeriveDepthOffset(layer.Depth.RenderPass) + layer.zOffset
```

The layer part of these sums (pass offset and `zOffset`) is multiplied by the Z scale of the map, on both drawing paths.

`RenderPassDepthOffset.DeriveDepthOffset` (`CasaEngine/Framework/Rendering/Depth/RenderPassDepthOffset.cs`) is pure and monotonic in the order of `RenderPass2D`: `Background` -3, `Ground` -2, `GroundDetails` -1, `YSortedWorld` 0 (the coplanar plane of the Y-sorted sprites), `Foreground` 1, `Effects` 2, `ScreenEffects` 3, `UI` 4; any other value gives 0. The step of 1 dominates every `zOffset` of existing content (all below 1), which keeps its role as a fine separator between layers of the same pass. This holds for the existing maps only: the Tiled importer writes `z_offset = layer index * 0.1` (`CasaEngine.EditorServices/Tiled/TiledMapImporter.cs`), so from the eleventh layer on the offset reaches 1.0, the step between two passes (D4, see [Limitations in tilemaps.md](tilemaps.md#limitations) and [the review](../audits/retrodoc-review-tilemaps.md)). The same computation feeds the Z range of the draw and `GetBoundingBox` (the spatial index of the world), so as never to cull a layer that the draw places elsewhere.

**`SortingLayer`, `OrderInLayer` and `Elevation` are not consumed for a chunked layer**: only the pass (through `DeriveDepthOffset`) and `zOffset` order it. Reason: the non-static tiles of a chunked layer are queued and flushed after all the static batches of the view; at equal Z they would always win against a static batch, and only a distinct Z per layer correctly orders batches drawn at different moments of the flush.

A layer whose role does not keep chunking (`YSortedSource`) without dynamic sort draws at `translation.Z + zOffset`.

---

## Dynamically sorted layers

`TileMapDepthSettings.UsesDynamicSort` (`SortMode != None`) is true when `depth.sortMode` is set, or when `depth.ySort = true`, whatever the role (`YSortedSource` and `ObjectSource` have `TopDownYUp` by default). Such a layer leaves the chunked path (`DrawDynamicSortedLayerTiles`): each visible tile is submitted to `SpriteRendererComponent.DrawSprite(texture, ..., in RenderSortKey2D, SpriteEffects, Rectangle)` at the coplanar Z `translation.Z`, with its `TileCellFlags` carried over as `SpriteEffects` (same mapping as `StaticTile`/`AnimatedTile`). The key of a tile is built by `BuildDynamicSortedTileKey`: pass, `SortingLayer`, `OrderInLayer`, `Elevation` and `LocalSortOffset` of the layer, `StableId` = index of the tile, `SortCoordinate` = world `Y` of the tile rounded to 1/100 (`TopDownYDown`) or `-Y` for any other mode (`IsometricAxis` and `ScreenProjected` are not distinguished and fall back to `-Y`). This is the same sorted path as the runtime overlay and the Y-sorted entities.

An auto tile in such a layer makes `DrawDynamicSortedLayerTiles` call `AutoTile.GetCurrentSourceRectangle`, which throws `NotSupportedException` at every draw (D3, see [Limitations in tilemaps.md](tilemaps.md#limitations) and [the review](../audits/retrodoc-review-tilemaps.md)).

On a map with a rotation (`DrawWithWorldMatrix`; a mirrored map without rotation is sorted as usual), such a layer draws flat through the chunked path, with a single warning per layer: the `Texture2D`-keyed `DrawSprite` overload that the component uses does not accept a world transform.

---

## Runtime overlay of sorted tiles

`TileMapComponent` exposes an additive, runtime-only overlay: `AddSortedOverlayTile(TileMapTileReference, gridX, gridY, in RenderSortKey2D)` and `ClearSortedOverlayTiles()` (`SortedOverlayTileCount` gives the number of entries). It lets gameplay (typically a world proxy, at load) submit a tile with an explicit `RenderSortKey2D`, so that it sorts with the Y-sorted entities instead of drawing flat with the rest of the map. The component does not remove the tile from its original layer itself; `RemoveTile(layer, x, y)` exists for that.

Key points:

- **Runtime only**: never written by `TileMapComponent.Load` nor by `EditorEntityJsonSerializer`; emptied at each `InitializeWithWorld`. `AddSortedOverlayTile` throws `ArgumentException` for an empty tile reference.
- **Z policy**: each tile is submitted at the world Z of the component (`translation.Z`), never at the `zOffset` of a layer. All sorted participants (overlay, dynamically sorted layers, Y-sorted sprites) share this coplanar Z, so that the `LessEqual` depth test can never win against the order of the key.
- **Render path**: each tile goes through `SpriteRendererComponent.DrawSprite(..., in RenderSortKey2D, ...)`, reusing the tileset/texture resolution; animated tiles are cached by reference.
- **Culling**: reuses the visible tile range of the axis-aligned path. The world matrix path (`DrawWithWorldMatrix`) draws the overlay of a map without rotation (mirrored, half turned), over its whole range, and not the overlay of a rotated map.

---

## Per-sprite blend mode on the sorted path

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the "Average", additive and subtractive blend modes of the PSX GPU, and its per-texel semi-transparency rates). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entries S15-P1 and S15-P4.

`SpriteRendererComponent` accepts a `SpriteBlendMode` (`CasaEngine/Framework/Rendering/Depth/SpriteBlendMode.cs`) per sprite on its sorted path (that of the overlay, the dynamically sorted layers and the Y-sorted sprites):

```csharp
public enum SpriteBlendMode
{
    Opaque = 0,       // fixed state of the component: ColorSourceBlend = One, ColorDestinationBlend = Zero
    AlphaBlend = 1,   // BlendState.NonPremultiplied (SourceAlpha / InverseSourceAlpha)
    Additive = 2,     // dst' = dst + src, saturated per channel: Add, One/One, alpha Add Zero/One (destination alpha preserved)
    Subtractive = 3   // dst' = dst - src, saturated at zero: ReverseSubtract (not Subtract, which would compute src - dst), same factors
}
```

`Additive` and `Subtractive` are used by the fade/tint overlay (`ScreenEffectComponent`), by the backdrop layers marked additive (`ScrollingLayerComponent`) and by the semi-transparency of `SpritePsxSemiTransparency` (`Mode0` gives `AlphaBlend`, `Mode2` `Subtractive`, the others `Additive`).

Key points:

- **Why `NonPremultiplied`**: the sprite shader computes `texel * Color` without premultiplying the alpha. With a vertex alpha of 0.5, `BlendState.NonPremultiplied` gives `0.5 * src + 0.5 * dest` (the "Average" mode); the premultiplied equivalent (`Blend.One` / `Blend.InverseSourceAlpha`) would give `src + 0.5 * dest`, wrong with this shader.
- **Where to declare it**: the `DrawSprite` overloads with `SpriteBlendMode` (keyed raw `Texture2D` path, keyed `Sprite` path, `Sprite` path with a world transform). Every overload without a blend routes to `Opaque`.
- **Switching per RUN**: the sorted list (`_spriteDatas`) is never reordered for the blend. The draw loop applies the `BlendState` only when the mode of the current sprite differs from the previous one: at most one state change per contiguous run of sprites of the same mode. The correctness of the key order wins over minimising state changes.
- **Depth stencil**: `DepthStencilState` is fixed for the sorted path, with a single per-sprite variant, the `IgnoresDepth` flag (full-screen overlay, ADR-0034), applied per run like the blend. The depth write of an alpha sprite does not clip a later draw because all sorted participants share a coplanar Z and draw in painter order under `LessEqual`.
- **No allocation per frame**: `GetBlendState` returns a cached instance (the opaque state of the component, MonoGame `BlendState.NonPremultiplied`, or the two static `Additive` and `Subtractive` states).
- `SpriteRendererComponent.Flush` saves and restores `DepthStencilState`, `RasterizerState`, `SamplerStates[0]` and `BlendState` of the `GraphicsDevice`.

---

## What not to do

```text
- Do not put characters in TileMapComponent.
- Do not sort the whole TileMap tile by tile.
- Do not use Entity.Position as a universal sort key.
- Do not confuse z_offset, logical elevation and SortAnchor.
- Do not create a parallel 2D renderer that ignores RenderFrame.
- Do not use Action/closures per render item in Draw.
- Do not mix collision and visual order.
```

---

## State against the target

| Element | State |
|---|---|
| `depth.*` data (`TileMapDepthSettings`) and load warnings | Built; no import error for an invalid value |
| `RenderSortKey2D` | Built |
| `DepthSortable2DComponent` | Built |
| Layer sorting by pass (chunked layers) and dynamic per-tile sort | Built, through the mechanisms above and not through a per-view 2D queue |
| Runtime overlay of sorted tiles, per-sprite blend mode | Built |
| Object layers to sortable entities/props, elevation resolution, `SortingGroup2D`, per-view 2D queue, sample scene | Not built, see the design notes |

> **Unverified:** the original document claimed that the 483 maps of a consuming project only carry a `depth.role = CollisionOnly` property; those maps are not in this repository. The guaranteed behaviour (a layer without any `depth.*` key draws at `translation.Z + zOffset`) is verified in `GetLayerRenderZOffset`.
