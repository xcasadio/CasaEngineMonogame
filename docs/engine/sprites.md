# Sprites

> **Status:** Implemented
> **Verified against:** `be615027a`; the unknown profile of a sprite volume against `f70755045` + this change; the warnings of the depth sort keys against `8abdf5613` with the change that adds them; the named required fields of a sprite (D6) against `cc9ce1045` + this change; the saved collision shapes (ADR-0534) against `0b85ce53d` + this change; the order of the sprites and the translucent meshes against `0a3fd64d9`; the shared order of the translucent sprites and meshes (ADR-0571) against `866f948c3`; the shared order of the particle effects (ADR-0590) against `7488816f8` + this change (tests)
> **Verification:** code, build, tests, manual check missing
> **Summary:** Entry point of the sprite system: the `.sprite` asset, the `StaticSpriteComponent` that draws it in the world, the shared `SpriteRendererComponent` queue, draw ordering (z, draw order, translucent, sort key), blend modes, colour scale, screen texel snap, collision volumes, PSX semi-transparency and free quads; it links the detailed pages instead of repeating them.
> **Code:** `CasaEngine/Framework/Assets/Sprites/`, `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs`, `SpriteCollisionHelper.cs`, `DepthSortable2DComponent.cs`, `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs`, `CasaEngine/Framework/Rendering/Depth/`, `CasaEngine/Content/Shaders/SpriteBatch.fx`, `PsxQuad.fx`, `ScreenTexelSprite.fx`

## Objective

A sprite is a rectangle of a texture sheet, with a hotspot, optional collision volumes and optional sockets, stored as a `.sprite` asset. A `StaticSpriteComponent` draws one sprite in the world. Every sprite of the world goes through one queue, `SpriteRendererComponent`, which sorts the queue and draws it per view.

This page is the entry point of the system. The detailed pages are [static-sprite-component.md](static-sprite-component.md) (JSON keys, draw order, translucent, colour scale, motion and tint), [oriented-sprites.md](oriented-sprites.md) (placement by the world transform, sprites attached to a camera) and [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md) (PSX modes, background layers, free quads). The requirements of the rendering behaviour are in the [sprite-rendering spec](../../openspec/specs/sprite-rendering/spec.md); this page does not copy them.

## Concepts

- **`SpriteData`** (`CasaEngine/Framework/Assets/Sprites/SpriteData.cs`): the data of a `.sprite` asset. `SpriteSheetAssetId` names the texture asset, `PositionInTexture` is the source rectangle in texels, `Origin` is the hotspot (a point of the rectangle, in texels from its top-left corner), then `PsxSemiTransparency`, `Sockets` and `CollisionShapes`.
- **`Sprite`**: the runtime instance, a `SpriteData` plus the sheet texture. It holds the texture through a counted handle and gives it back on `Dispose` ([ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)): whoever creates a `Sprite` disposes it.
- **Hotspot and units.** The hotspot is placed on the position of the component. At scale 1 one texel of the source rectangle is one world unit, and Y points up (`SpriteRendererComponent` core `DrawSprite`, `Camera2dComponent` summary).
- **`Collision2d`**: an authored volume of the sprite (a local position, a rotation, a collision profile name, a tag and a `Shape2d`). `SpriteCollisionHelper` lowers it into a ghost body of the physics world and keeps it on the sprite. Rectangle and circle volumes are placed; the position of a volume is the top-left corner of its box, which for a circle is the square that bounds it. The rotation of a rectangle volume is in degrees, clockwise on the image, around its centre; a mirrored sprite reverses it ([ADR-0443](../decisions/0443-a-rectangle-collision-volume-turns-around-its-centre.md)).
- **`Socket`**: a named point (`name`, `position`) read into `SpriteData.Sockets`.
- **`SpriteRendererComponent`**: a game component, created by `CasaEngineGame`. Sprites are queued during `Draw` and drawn when the view is flushed (`Flush`). Each queued entry is one quad.
- **Two ordering regimes.** An entry has either a sort key or none.
  - An entry without a key counts as the default key. At equal keys, translucent entries come after the others. The others are ordered by the z of their world transform (the larger z first), then by `draw_order`; translucent ones by `draw_order`, then by their distance in the view (the farthest first). The submission rank comes last ([ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md)).
  - With a key (a `RenderSortKey2D` built by a `DepthSortable2DComponent`), entries are compared by key. The key comes first in every comparison; at equal keys the criteria above apply, and a keyed entry has the `draw_order` 0.
- **`RenderSortKey2D`**: compared field by field in this order: `RenderPass`, `SortingLayer`, `OrderInLayer`, `Elevation`, `SortCoordinate`, `LocalSortOffset`, `StableId`.
- **`RenderPass2D`**: `Background` 0, `Ground` 100, `GroundDetails` 200, `YSortedWorld` 300, `Foreground` 400, `Effects` 500, `ScreenEffects` 750, `UI` 1000. `RenderPassDepthOffset` folds a pass into a z offset; its users are the tile map layers (see [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md)).
- **`SpriteBlendMode`**: `Opaque` (0), `AlphaBlend` (1), `Additive` (2), `Subtractive` (3).

## Features

### Drawing a sprite in the world

`StaticSpriteComponent` draws one `.sprite` by name, with its full world transform (position, orientation, scale, parents included): see [oriented-sprites.md](oriented-sprites.md). Its tint (`color`), blend mode, draw order, translucent flag and colour scale are data fields: see [static-sprite-component.md](static-sprite-component.md#json).

### Draw order

- Without a sort key: the larger z first, then the smaller `draw_order`, then the submission rank ([ADR-0131](../decisions/0131-sprites-of-equal-depth-follow-a-draw-order.md)). Details and the rank limit: [static-sprite-component.md](static-sprite-component.md#draw-order-of-sprites-of-equal-depth).
- `translucent`: drawn after the other sprites of its key, the farthest first, testing depth without writing it. A sprite without a key whose `blend_mode` is not `Opaque` is translucent without the flag ([ADR-0170](../decisions/0170-translucent-sprites-are-drawn-after-the-others-farthest-first.md), [details](static-sprite-component.md#translucent-sprites)).
- With the 3D meshes: opaque and cut-out sprites are drawn before the transparent meshes ([ADR-0570](../decisions/0570-opaque-sprites-are-drawn-before-translucent-meshes.md)), translucent ones in one order with them ([ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md), [details](static-sprite-component.md#translucent-sprites)). The particle systems, trails and beams are in that order too, each as one object ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)).
- With a key: add a `DepthSortable2DComponent` to the entity. Its `SortMode` (`DepthSortMode2D`) computes the `SortCoordinate` from the sort anchor of the sprite (`position + sort_anchor`): `TopDownYDown` uses Y, `TopDownYUp` (the default) uses -Y, `IsometricAxis` uses X - Y, `ScreenProjected` uses the screen row given by the view of the frame (without a frame it falls back to -Y), `None` gives 0. The coordinate is the value times 100, rounded. With `TopDownYUp`, a sprite higher on the screen has a smaller coordinate and is drawn first, so a lower sprite covers it. A `draw_order` has no effect on a keyed sprite.
- `StableId` is the explicit `stable_id` when it is not 0, otherwise a hash of the entity id.

### Blend modes

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the average, additive and subtractive blend modes of the PSX GPU). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S15.

`blend_mode` applies to the whole sprite. `AlphaBlend` is the non-premultiplied `SourceAlpha / InverseSourceAlpha`; `Additive` is `dst + src`, saturated; `Subtractive` is `dst - src` saturated at zero (`ReverseSubtract`). The renderer sets the blend state once per contiguous run of entries of the same mode, in the order of the sorted queue; it never reorders the queue for a blend state. The additive and subtractive states preserve the destination alpha; `AlphaBlend` does not (`BlendState.NonPremultiplied`), see the [limits of the PSX page](sprite-psx-semi-transparency.md#limits).

### Colour scale

`color_scale`, from 0 to 2, multiplies the red, green and blue of `color` on the shader, so a sprite can be brighter than its texture ([ADR-0171](../decisions/0171-a-static-sprite-scales-its-colour-up-to-twice.md), [details](static-sprite-component.md#colour-scale)).

### Screen texel snap

[ADR-0301](../decisions/0301-a-sprite-may-pick-its-texel-from-its-position-on-the-screen.md). `screen_texel_snap` (a JSON boolean on the component node, false when absent; `StaticSpriteComponent.ScreenTexelSnap`) makes the sprite pick the texel of each pixel from the position of the pixel on the screen, on the grid the sprite projects to. Sprites at different depths that project to the same rectangle with the same texel size then pick the same texel at every pixel. The sprite is drawn with the effect `ScreenTexelSprite.fx`, loaded on the first such entry. A sprite that does not project to an axis-aligned rectangle with a constant texel size (rotated about the view axis, tilted, behind the camera) is drawn on the plain path, with one warning per component. `Projects/BufferedResolutionSample` uses the key (`NativeWorld.world`). The editor writes the key only when it is true.

### Motion and tint

`StartMove`, `StartTint` and their stop methods move and tint the component over time, driven by the time `Update` receives: see [static-sprite-component.md](static-sprite-component.md#motion-and-tint). The cutscene actions that call them are in [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md#sprite-repeat-and-exit-on-input-actions-adr-0129).

### Collision volumes

The volumes of the sprite are added to the physics world when the component is active in its world, follow the sprite in `Update`, and are removed when the component is disabled or detached. `IsDrawCollisionsEnabled` on `SpriteRendererComponent` draws their outline (rectangles only, see the limitations).

### PSX semi-transparency and free quads

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the four semi-transparency rates, ABR 0 to 3, applied to the STP texels of a sheet; mode 3 draws a quarter of the front colour with the colour (64, 64, 64) and no per-entity tint). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S15.

A `.sprite` can carry `psx_semi_transparency`, drawn as two entries on disjoint alpha windows. The animated sprite path, the background layers and the free quads use it; `StaticSpriteComponent` does not (see the limitations). All of it is in [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md).

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the free textured quad of the PS1, `POLY_FT4`, split along the top-right to bottom-left diagonal, with the PS1 texel rule `floor(u + 1/2)` chosen in `PsxQuad.fx`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S15.

`SpriteRendererComponent.DrawPsxQuad` draws a quad of four free vertices; see [the same page](sprite-psx-semi-transparency.md#free-quads).

### Other users of the renderer

`SpriteRendererComponent` also draws tile maps (`DrawStaticBatch`), the background layers, the screen fade and the animated sprites. Those systems have their own pages: [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md), [scrolling-layers.md](scrolling-layers.md), [cellular-layers.md](cellular-layers.md), [screen-effects.md](screen-effects.md), [animation2d-composed-format-v1.md](animation2d-composed-format-v1.md) and, for films, [video.md](video.md).

## Prerequisites

- A texture asset (catalogued with `asset_type` `texture`) for the sheet, and a `.sprite` asset (`asset_type` `sprite`) whose `sprite_sheet_asset_id` is the id of that texture. Example: `Projects/SpriteDrawOrderSample/AssetInfos.json` catalogues `discs-sheet` (png), `discs` (texture), and `disc-red`, `disc-green`, `disc-blue` (sprite).
- A world with a camera. The 2D samples use a `Camera2dComponent` (orthographic, world units are pixels, Y up; `CentreOn` places it in front of a point).
- The `SpriteRendererComponent` is created by `CasaEngineGame`, and it loads `SpriteBatch.fx` (`BuiltInShaderCatalog.SpriteBatchContentName`) with the content. The effects `PsxQuad.fx` and `ScreenTexelSprite.fx` are loaded the first time an entry needs them.
- `StaticSpriteComponent` resolves its sprite by name through the asset catalogue in `InitializeWithWorld`, and finds the renderer and the `DepthSortable2DComponent` of its entity there.

## Configuration

### The `.sprite` file

Origin: `Projects/SpriteDrawOrderSample/Images/disc-red.sprite` and `CasaEngine.Demos/Content/TileSets/octopus_0.sprite`; reader `SpriteData.Load`, `Collision2d.Load`, `Socket.Load`; writer `EditorAssetJsonSerializer.SaveSpriteData`.

```json
{
  "id": "3a61c829-7a0b-5fdc-948a-451efa35e7c5",
  "name": "disc-red",
  "sprite_sheet_asset_id": "8b96280f-c45a-5328-8844-dc2d6bca16f6",
  "location": { "x": 0, "y": 0, "w": 48, "h": 48 },
  "hotspot": { "x": 24, "y": 24 },
  "collisions": [],
  "sockets": []
}
```

| Key | Type | Default | Meaning |
|---|---|---|---|
| `id`, `name` | Guid, string | required | Identity of the asset (`ObjectBase.Load`). |
| `sprite_sheet_asset_id` | Guid | required | Texture asset of the sheet. |
| `location` | object `{x, y, w, h}` | required | Source rectangle in texels. |
| `hotspot` | object `{x, y}` | required | Origin, in texels from the top-left corner of the rectangle. |
| `psx_semi_transparency` | string | `None` | `Mode0` to `Mode3`, written only when not `None`. See [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md#data). |
| `collisions` | array | empty | Volumes, below. |
| `sockets` | array | empty | Objects `{ "name": string, "position": {x, y} }`. |

A volume of `collisions` (from `octopus_0.sprite`):

```json
{
  "collision_profile": "DamageableVolume",
  "shape_type": "Rectangle",
  "location": { "x": 2.0, "y": 1.0 },
  "orientation": 0.0,
  "w": 24,
  "h": 24
}
```

`location` and `orientation` are required. `collision_profile` and `tag` are optional strings (empty by default; an empty profile name means the reserved Trigger profile). A circle has `"shape_type": "Circle"` and a `radius` key instead of `w` and `h` (`ShapeCircle.Load`, `EditorEntityJsonSerializer.SaveShape2d`). A `"Line"` has `start` and `end` (`{x, y}`); a `"Polygone"` has `isABox` and `points` (an array of `{x, y}`). A compound shape has no file format: the save is refused and the file is left as it is, and a file that holds one, or a line or a polygon without its data, does not load ([ADR-0534](../decisions/0534-every-collision-shape-is-saved-or-refused.md)). Only rectangles and circles become bodies.

### `StaticSpriteComponent`

The keys `spriteDataName`, `color`, `blend_mode`, `draw_order`, `translucent` and `color_scale` and their defaults are in the table of [static-sprite-component.md](static-sprite-component.md#json); `screen_texel_snap` is described above. All are read in `StaticSpriteComponent.Load`.

### `DepthSortable2DComponent`

Origin: `Projects/RPGDemo/Entities/character_link.entity`; reader `DepthSortable2DComponent.Load`; writer `EditorEntityJsonSerializer.SaveDepthSortable2DComponent`.

```json
{
  "name": "DepthSortable2DComponent",
  "type": "DepthSortable2DComponent",
  "render_pass": "YSortedWorld",
  "sorting_layer": 300,
  "order_in_layer": 0,
  "elevation": 0,
  "sort_anchor": { "x": 0.0, "y": 0.0 },
  "local_sort_offset": 0,
  "sort_mode": "TopDownYUp",
  "stable_id": 1000
}
```

Defaults when a key is absent: `render_pass` `YSortedWorld`, `sorting_layer` 300, `order_in_layer` 0, `elevation` 0, `sort_anchor` (0, 0), `local_sort_offset` 0, `sort_mode` `TopDownYUp`, `stable_id` 0 (the hash of the entity id is used). `Load` also reads the flat keys `sort_anchor_x` and `sort_anchor_y`, which override the nested object per axis; the editor does not write them. An enum key takes a name (any case) or a number.

## Required components

- The sprite is the **root component** of its entity, or a child component of another scene component (for a picture attached to a camera, see [oriented-sprites.md](oriented-sprites.md#attaching-a-picture-to-a-camera)). A sprite does not draw its own child components (see the limitations).
- `DepthSortable2DComponent` is an optional component of the same entity (`components` of the entity node). Its presence switches the sprite to the keyed regime. It is a component of the entity: `StaticSpriteComponent` finds it with `Owner.GetComponent<DepthSortable2DComponent>()` in `InitializeWithWorld`.
- `SpriteRendererComponent` is a game component, not an entity component.
- `Renderer2DComponent` and `Rendering/Draw2D/` (`Line2dRenderer`) are not part of the path that draws world sprites. `Renderer2DComponent` is a `SpriteBatch` queue drawn on the screen (it implements `IViewFlushableRenderer` and `IPostTonemapRenderer`) for texts, lines and debug rectangles; its callers in the repository are the demos and `NavigationDebugDraw2D`. Its sprite methods have no caller found by the review. The review judges the pair misplaced in this system and leaves the system that should own it to the author. See [the review](../audits/retrodoc-review-sprites.md#5-rattachements-p21).

## Visible lifecycle

1. **Load.** `StaticSpriteComponent.Load` reads the keys and keeps only the sprite name. A malformed key fails the load.
2. **Entry in a world.** `InitializeWithWorld` takes the renderer, finds the optional `DepthSortable2DComponent`, resolves the name through the catalogue, acquires the `SpriteData` and the sheet texture, and builds the collision bodies when the component is active.
3. **Update.** The motion and the tint advance with the received time; the collision bodies follow the component. Nothing else changes by itself from one frame to the next: no feature of the system advances per frame.
4. **Draw.** An entity that is not active in a world or not visible in its hierarchy is not drawn. `StaticSpriteComponent.Draw` queues one entry on the renderer, when the sprite and its texture exist.
5. **Flush.** For each view, `World.Draw` queues the sprites of the entities inside the frustum of the view, then `SpriteRendererComponent.Flush` sorts the queue, uploads the vertices, draws each entry with the effect, restores the depth, rasterizer, sampler 0, blend and scissor states, and empties the queue. The vertex buffer and index buffer bindings stay set.
6. **Unload.** `Detach` removes the collision bodies and gives back the sprite and the sprite data hold.

## C# usage

The component is data driven; the code usually changes it at run time. Origin: `CasaEngine.Tests/Scene/StaticSpriteComponentMotionTintTests.cs`, `Move_AdvancesAtConstantSpeedWithTheReceivedTime` (namespaces `CasaEngine.Framework.Scene.Entities.Components` and `Microsoft.Xna.Framework`):

```csharp
var sprite = new StaticSpriteComponent();
sprite.Position = new Vector3(0, 0, 5);
sprite.StartMove(new Vector2(100, 0), 50.0f); // target, speed in world units per second
sprite.Update(0.5f);                          // sprite.Position.X is now 25
```

Public properties of the component: `Color`, `BlendMode`, `DrawOrder`, `Translucent`, `ScreenTexelSnap`, `ColorScale` (0 to 2, else `ArgumentOutOfRangeException`). The renderer entry points are the `SpriteRendererComponent.DrawSprite` overloads (the overloads placed by a world transform are the ones `StaticSpriteComponent.Submit` uses) and `DrawPsxQuad` (example in [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md#free-quads)). The class is large and its overloads are many; read the XML doc of the one you call.

## Verified examples

- Tests. Command: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<class>|..."` with these classes: `SpriteRendererComponentDrawOrderTests`, `SpriteRendererComponentBlendModeTests`, `SpriteRendererComponentCapacityTests`, `SpriteRendererComponentPsxSemiTransparencyTests`, `SpriteRendererComponentPsxQuadTests`, `SpriteDataPsxSemiTransparencyTests`, `ScrollingLayerPsxSemiTransparencyTests`, `CellularLayerPsxSemiTransparencyTests`, `StaticSpriteComponentColorBlendTests`, `StaticSpriteComponentMotionTintTests`, `StaticSpriteComponentAssetHandleTests`, `StaticSpriteWorldTransformTests`, `DepthSortable2DComponentTests`, `DepthSortable2DComponentSerializationTests`, `ScreenTexelGridTests`, `ScreenTexelSnapGpuTests`, `OrientedSpriteGpuTests`, `EntityBoundsWithChildrenTests`, `SpriteDrawOrderSampleDataTests`, `SpriteCutsceneSampleDataTests`, `OrientedSpriteSampleDataTests`. Result at `be96259fb`: 244 passed, 0 failed, 0 skipped. The motion example of "C# usage" is one of them.
- Samples, read but not launched for this page: `Projects/SpriteDrawOrderSample` (draw order of three overlapping discs), `Projects/OrientedSpriteSample` (turned sprite, pictures attached to a camera), `Projects/SpriteCutsceneSample` (sprites driven by cutscene actions), `Projects/BufferedResolutionSample` (screen texel snap).

## Editor integration

A `.sprite` opens in a sprite document (`GameEditor`, route `TryOpenSpriteAsset`; panel `SpriteAssetInspectorPanel`). Its inspector has four categories: "Texture Rectangle", "Origin", "Sockets (n)" (button "Add Socket") and "Collisions (n)" (buttons "Add Rectangle" and "Add Circle"). The component shows as "Static Sprite" and the sort component as "2D Depth Sortable" (`DisplayName`). The sprite panel does not edit `psx_semi_transparency` nor the sheet; the save keeps both. The tool is described in the [sprite editor guide](../editor/sprites-editor.md).

## Constraints

- Names: `spriteDataName` is the catalogue name of the `.sprite`, not a file name.
- Units: world units are texels at scale 1; Y points up; the hotspot is on the component position.
- `blend_mode` and `color_scale` follow the exact rules of the static sprite page (exact enum name, 0 to 2).
- A keyed sprite and a non-keyed sprite do not mix by z: the keyed entry leaves the z order. Give every sprite of a layer the same regime.
- Blended sprites of different z write depth in the order above; sprites that must blend over each other keep one z and take different `draw_order` values ([static-sprite-component.md](static-sprite-component.md#draw-order-of-a-blended-sprite)).
- The sprite shaders discard a texel whose alpha, multiplied by the alpha of `color`, is at most 0.01 (`SpriteBatch.fx`, `PsxQuad.fx`, `ScreenTexelSprite.fx`).
- The sprite is drawn with face culling (`CullCounterClockwise`); a sprite seen from behind is not drawn ([oriented-sprites.md](oriented-sprites.md#limits)). Free PSX quads are drawn without culling.

## Limitations

Defects of [the review](../audits/retrodoc-review-sprites.md) that touch the behaviour described here:

- **Loading.** `DepthSortable2DComponent.Load` replaces a value it cannot read (an unknown `render_pass` or `sort_mode`, a number that is not one or is outside the range) by the default and logs a warning with the key and the value; an absent key is silent. `StaticSpriteComponent` refuses its invalid values with an `InvalidDataException`.
- **Loading, D6 (corrected).** A `.sprite` without `sprite_sheet_asset_id`, `location` or `hotspot`, a volume without `location`, `orientation` or `shape_type`, or a socket without `name` or `position`, fails the load with an `InvalidDataException` that names the sprite and the field. A wrong value inside `location` or `hotspot` is reported under that field. The keys of a rectangle or a circle (`w`, `h`, `radius`) are not named; `start`, `end` and `points` are ([ADR-0534](../decisions/0534-every-collision-shape-is-saved-or-refused.md)).
- **PSX mode, D16.** `psx_semi_transparency` is documented by name, but the reader (`Enum.TryParse`) also accepts a number written as a string: `"2"` is read as `Mode1` without a log.
- **Child components.** `StaticSpriteComponent.Draw` does not call `SceneComponent.Draw`, which is the method that draws the children. A component that is a child of a sprite is therefore not drawn through it; `Update` still reaches the children, and the bounds of the entity count its drawable children (`SceneComponent.ExpandByDrawableDescendants`). See [the review](../audits/retrodoc-review-sprites.md) (D26).
- **Static sprite and PSX, D11 (open question).** `StaticSpriteComponent.Submit` does not pass `SpriteData.PsxSemiTransparency` to the renderer: a sprite that carries the field is drawn with the `blend_mode` of the component. Whether this is intended is not decided.
- **Mirror, D10.** A sprite is mirrored by a negative scale ([static sprite component](static-sprite-component.md#mirrors-and-zero-size), [ADR-0458](../decisions/0458-bodies-and-images-under-a-mirror-or-no-size.md) for animated and video sprites). `StaticSpriteComponent` has no sprite effect setting: `Submit` draws through overloads that force `SpriteEffects.None`.
- **Collision debug draw, D8.** The runtime outline (`IsDrawCollisionsEnabled`) draws rectangle volumes only; circle volumes (created by "Add Circle", simulated by the physics) are not drawn. Compound, polygon and line shapes are not drawn either. `SpriteCollisionHelper.UpdateBodyTransformation` places rectangles and circles only and throws a `NotSupportedException` for another shape.
- **Sprite document loading, D7 and D21.** `SpriteAssetInspectorPanel.TryLoadAsset` catches every exception and returns false without a log, so a corrupted `.sprite` does not open and says nothing. The inspector edits neither `psx_semi_transparency` nor the sheet.
- **Reload, D18.** `StaticSpriteComponent.ReloadSpriteAsset` recognises the sprite by its asset id only, so saving a sprite does not change the components that show another sprite of the same name. Without an asset content manager it replaces `_spriteData` but keeps the previous `Sprite`, and the drawing reads the `SpriteData` of that `Sprite`.
- **Sort comparator, D22 (corrected).** An entry without a key counts as `RenderSortKey2D.Default`, and at equal keys the same criteria apply to every entry, keyed or not: the order within a frame no longer depends on the sort ([ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md)).
- **`Renderer2DComponent`, D3 and D9.** It sets `RasterizerState` and `DepthStencilState` before its `SpriteBatch.Begin` without restoring them. In its sprite queue, `FlipVertically` does not set the hotspot, the rotation and the scissor are ignored, and `DrawRectangle` with a scissor parameter reads the device scissor instead.
- **Lifetime, D15.** `SpriteRendererComponent.Dispose` only removes the component from the game; its buffers, depth states and blend state are not disposed.
- Not verified: the blend states of `SpriteRendererComponent` are static and shared by every device (D14, an open question about MonoGame that was not checked), and the pixels of a running window were not looked at (no demo or sample was launched for this page).

## Performance

- The queue is a `List` of structs with a pool of entries (`_freeSpriteDatas`); it is sorted on every flush with `List<T>.Sort` and the vertex buffer is re-filled from it. The staging array and the vertex buffer start at 10 000 sprites and grow with the queue; they never shrink.
- One draw call per entry. A PSX mode queues two entries per sprite. The blend state and the depth state change once per contiguous run of entries of the same kind, so an order that alternates blend modes costs a state change at each alternation.
- A sprite with `screen_texel_snap` computes its screen grid on every flush (`ScreenTexelGrid`).
- D20: the effect parameters `Texture`, `Color`, `World` and `ViewProj` are looked up by name on each use; only `AlphaWindow` is cached.
- D12: the entry pool is never trimmed and keeps the textures and owners of past frames until they are overwritten, and the set of owners already warned for a missing screen grid is never emptied.

## Common errors

- A `spriteDataName` that is not in the catalogue: `InvalidDataException` naming the sprite, at `InitializeWithWorld` (and in `TryLoadSpriteData`).
- A malformed `color`, `blend_mode` (wrong case), `draw_order` (not an integer), `translucent`, `screen_texel_snap`, `color_scale` (not a number from 0 to 2) or `is_visible`: `InvalidDataException` naming the field and the value.
- `StartMove` with a speed that is not a finite number above 0, or a non-finite target; `StartTint` with a negative or infinite duration; `ColorScale` outside 0..2: `ArgumentOutOfRangeException`.
- Drawing a disposed texture: `ArgumentException` (`SpriteRendererComponent.DrawSprite`, `DrawPsxQuad`); a null one: `ArgumentNullException`.
- An unknown `psx_semi_transparency` name: logged as an error and read as `None`. A name of a mode that is a number: see D16.
- A collision volume whose `collision_profile` is a name that the project does not define: its body takes the `Trigger` profile and a warning names the profile each time the body is built (`SpriteCollisionHelper.CreateCollisionBody`). An empty name is the Trigger profile, without warning. The debug outline takes the Trigger color.
- A snapped sprite without a screen grid: one warning per component, "screen_texel_snap is set but the sprite does not project to an axis-aligned rectangle with a constant texel size; it is drawn without the snap."
- A `draw_order` on an entity that has a `DepthSortable2DComponent`: it is ignored, the sort key decides.

## Links

- Pages of the system: [static-sprite-component.md](static-sprite-component.md), [oriented-sprites.md](oriented-sprites.md), [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md).
- Neighbouring systems: [animation2d-composed-format-v1.md](animation2d-composed-format-v1.md) (animated sprites), [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md), [scrolling-layers.md](scrolling-layers.md), [cellular-layers.md](cellular-layers.md), [effect-quads.md](effect-quads.md), [screen-effects.md](screen-effects.md), [video.md](video.md), [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md).
- Editor guide: [../editor/sprites-editor.md](../editor/sprites-editor.md).
- Tutorial: [../tutorials/sprites.md](../tutorials/sprites.md) (draw order and blend mode on a copy of `Projects/SpriteDrawOrderSample`).
- Architecture: [../architecture/sprites.md](../architecture/sprites.md) (the renderer queue, the sort and draw order, GPU states, ownership, serialization).
- Spec: [sprite-rendering](../../openspec/specs/sprite-rendering/spec.md).
- Review: [retrodoc-review-sprites.md](../audits/retrodoc-review-sprites.md).
- ADR: [0034](../decisions/0034-screen-effect-alpha-and-depthless-veil.md), [0037](../decisions/0037-counted-handles-replace-load-and-categories.md), [0051](../decisions/0051-psx-semi-transparency-of-sprites-as-two-disjoint-passes.md), [0053](../decisions/0053-background-layers-draw-per-texel-psx-semi-transparency.md), [0068](../decisions/0068-free-psx-quads-draw-at-the-screen-resolution.md), [0129](../decisions/0129-cutscene-actions-drive-named-sprite-entities-over-time.md), [0131](../decisions/0131-sprites-of-equal-depth-follow-a-draw-order.md), [0151](../decisions/0151-a-sprite-is-drawn-with-the-world-transform-of-its-component.md), [0170](../decisions/0170-translucent-sprites-are-drawn-after-the-others-farthest-first.md), [0171](../decisions/0171-a-static-sprite-scales-its-colour-up-to-twice.md), [0301](../decisions/0301-a-sprite-may-pick-its-texel-from-its-position-on-the-screen.md).
