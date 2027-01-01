# Static sprite component

> **Status:** Implemented
> **Verified against:** `be615027a`; `billboard` against `084e17dd3`; the order of the spatial index against `911b1e7cf` + this change (code, tests); the shared order of the translucent sprites and meshes (ADR-0571) against `866f948c3`; the shared order of the particle effects (ADR-0590) against `7488816f8` + this change (tests)
> **Verification:** code, build, tests, manual check missing
> **Summary:** `StaticSpriteComponent` draws one `.sprite` asset in the world; the document covers its JSON keys (colour, blend mode, draw order, translucent, colour scale, screen texel snap, billboard), loading rules, draw ordering, motion and tint driven by cutscenes.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs`, `SpriteRendererComponent.DrawSprite`

`StaticSpriteComponent` draws one sprite (a `.sprite` asset, `SpriteData`) as the root component of an entity. This page covers its data fields and the fields that let a cutscene drive it ([ADR-0129](../decisions/0129-cutscene-actions-drive-named-sprite-entities-over-time.md), [cutscene actions](cutscene_commandes_sequentielles_async_coroutine.md#sprite-repeat-and-exit-on-input-actions-adr-0129)). Its placement by the world transform (orientation, parents) is in [oriented-sprites.md](oriented-sprites.md). `Projects/SpriteCutsceneSample` is the working example.

## JSON

All keys are on the component node, next to `spriteDataName`. `color`, `blend_mode` and `draw_order` are optional; an absent key gives the default of the table.

| Key | Type | Default | Meaning |
|---|---|---|---|
| `spriteDataName` | string | none | Name of a catalogued `.sprite`. Absent, empty or `"null"` means no sprite. |
| `sprite_asset_id` | GUID | none | Asset id of the sprite. Written for a sprite chosen through `SpriteAssetId` (Inspector, remote command, drag and drop, code) or read from the file; a file that only names its sprite keeps only the name, and choosing that same sprite again writes no id. It wins over the name when the catalog knows it, so a renamed sprite is found again ([ADR-0524](../decisions/0524-the-file-keeps-what-the-author-chose.md)). |
| `color` | object `{"r", "g", "b", "a"}` | white | Tint passed to the renderer. Four integer keys from 0 to 255. |
| `blend_mode` | string | `Opaque` | Exact name of `SpriteBlendMode`: `Opaque`, `AlphaBlend`, `Additive`, `Subtractive`. |
| `draw_order` | integer | `0` | Order of the sprite among sprites of equal Z and no sort key; for a translucent sprite, a priority compared before the distance (see [Draw order of sprites of equal depth](#draw-order-of-sprites-of-equal-depth)). |
| `translucent` | boolean | `false` | The sprite blends over what lies behind it: drawn after the other sprites of its sort key, the farthest first, without writing depth. Without a sort key, a `blend_mode` other than `Opaque` is enough (see [Translucent sprites](#translucent-sprites)). |
| `color_scale` | number | `1` | Factor applied to the red, green and blue of `color` before they modulate the texture, from 0 to 2; above 1 the sprite is brighter than its texture (see [Colour scale](#colour-scale)). |
| `screen_texel_snap` | boolean | `false` | The sprite picks the texel of each pixel from its position on the screen (ADR-0301); see [sprites.md](sprites.md#screen-texel-snap). |
| `billboard` | string | `None` | Exact name of `SpriteBillboardMode`: `None`, `FaceCamera`. `FaceCamera` draws the sprite in each view with the rotation of the camera of that view, its position and scale kept (ADR-0452, [oriented-sprites.md](oriented-sprites.md#facing-the-camera-of-each-view)). |

The entity node carries `is_visible` (boolean, true when absent). `Entity.IsVisible` false cuts the entity's `Draw`, so an entity can start hidden and a cutscene shows it.

The excerpt below shows only the keys this page covers. A loadable entity node also needs its `id`, the root component's `id`, `script_class_name` and `components`, as in `Projects/SpriteCutsceneSample/SpriteWorld.world`.

```json
{
  "name": "orb-left",
  "is_visible": false,
  "root_component": {
    "name": "StaticSpriteComponent",
    "type": "StaticSpriteComponent",
    "coordinates": { "position": { "x": -190, "y": 35, "z": 0 }, "scale": { "x": 1, "y": 1, "z": 1 }, "rotation": { "x": 0, "y": 0, "z": 0, "w": 1 } },
    "children_component": [],
    "spriteDataName": "orb",
    "color": { "r": 255, "g": 255, "b": 255, "a": 255 },
    "blend_mode": "Additive"
  }
}
```

Note the two colour formats: the component uses the object of the entities, a cutscene action uses an array `[r, g, b]` or `[r, g, b, a]`.

### Malformed fields

A `color` without one of the four keys, with a non-integer or a value outside 0..255, a `blend_mode` that is not an exact enum name, a `draw_order` that is not a JSON integer of the `int` range (a decimal, a string, a boolean, `null`, an array or an object), a `translucent` or `screen_texel_snap` that is not a JSON boolean, a `color_scale` that is not a JSON number from 0 to 2, a `billboard` that is not an exact enum name, or an `is_visible` that is not a boolean, fails the load with an `InvalidDataException` that names the component type (the entity, for `is_visible`), the field and the value. There is no silent default.

### Sprite name resolution

`Load` only keeps `spriteDataName` and `sprite_asset_id`. They are resolved in `InitializeWithWorld`, once the entity and its world are known: the asset of the id when the catalog knows it, else the name, else the id alone.

Setting `SpriteAssetId` (the image picker of the Inspector, its undo and redo, a remote command) on a component that is in a world loads that sprite at once; `Guid.Empty` removes the sprite and its bodies. An asset that cannot be loaded as a sprite is logged and the current one is kept. Outside a world the sprite is loaded at the next entry. A name that is not in the catalogue throws an `InvalidDataException` that names the sprite (also for `TryLoadSpriteData`). The copy constructor carries the sprite name and data, the id, the colour, the blend mode, the draw order, `translucent`, `screen_texel_snap`, the colour scale and `billboard`, and a clone builds its sprite in `InitializeWithWorld`, so an entity declared in a `.world` and a cloned asset entity both draw. The editor saves `color`, `blend_mode`, `draw_order` and `billboard` only when they differ from the defaults (`EditorEntityJsonSerializer`).

## Draw order of a blended sprite

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the average, additive and subtractive blend modes of the PSX GPU). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S15.

- `Opaque` (the default) keeps the plain draw path, with `Color` as the tint.
- Any other mode applies to the whole sprite. The per-texel semi-transparency of `SpriteData.PsxSemiTransparency` ([sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md)) is a separate path and is not tied to `blend_mode`; `StaticSpriteComponent` does not use it (D11 of [the review](../audits/retrodoc-review-sprites.md)).
- **With a `DepthSortable2DComponent`** on the entity, `StaticSpriteComponent.Submit` calls the `SpriteRendererComponent.DrawSprite` overload that takes the world transform, a sort key and the blend mode.
- **Without it**, it calls the world-transform overload that takes the blend mode and `DrawOrder`, which queues the sprite without a sort key: it counts as the default key. A blended sprite is queued as translucent (see [Translucent sprites](#translucent-sprites)); an `Opaque` one is ordered by the world Z of its transform, the larger Z first.

## Draw order of sprites of equal depth

[ADR-0131](../decisions/0131-sprites-of-equal-depth-follow-a-draw-order.md). `SpriteRendererComponent` sorts its queue with `List<T>.Sort`, which is not stable, so without a rule the order of sprites of the same Z would be left to the sort. The `draw_order` field lets data choose it. The working example is `Projects/SpriteDrawOrderSample`.

* **Field.** `draw_order` is an optional JSON integer on the component node, 0 when absent. `StaticSpriteComponent.DrawOrder` holds it and the copy constructor carries it. The editor save path writes it only when it is not 0. The value is passed to the renderer as `drawOrder` (0 gives the plain order).
* **Comparator rule** for two entries without a sort key that are not translucent: the larger Z is drawn first (as above); at an equal Z, the smaller `draw_order` is drawn first, so the sprite drawn later is on top; at an equal `draw_order`, the smaller submission rank is drawn first. The submission rank is the position of the entry in the queue of the frame, which makes each frame deterministic instead of left to the sort. Between two translucent entries the `draw_order` comes first (see [Translucent sprites](#translucent-sprites)).
* **Sprites with a sort key are unaffected.** With a `DepthSortable2DComponent`, the entries are compared by their keys and the `draw_order` has no effect, whatever its value. An order for keyed sprites is outside the scope of ADR-0131.
* **Limit (O1).** At an equal Z and an equal `draw_order`, the submission rank comes from the world, which submits its visible entities in the order of the places of its spatial index ([ADR-0574](../decisions/0574-the-world-sorts-its-entities-in-a-flat-array-tested-with-simd.md)). Entities that stay in the world keep their order when they move; an entity added later can take the place of a removed one, so it is not necessarily drawn after the older ones. Data that needs a fixed order gives the overlapping sprites different `draw_order` values.
* **Depth.** Sorted sprites still test and write depth with `LessEqual`, so the order only matters for sprites of the same Z, which blend over each other in the order above.

## Translucent sprites

[ADR-0170](../decisions/0170-translucent-sprites-are-drawn-after-the-others-farthest-first.md). [ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md). Among the other entries the larger Z is drawn first, and they write depth. Under a camera that looks towards smaller Z, the larger Z is the nearer: a blended sprite drawn that way would hide by depth what is behind it instead of blending over it.

* **Field.** `translucent` is an optional JSON boolean on the component node, false when absent. `StaticSpriteComponent.Translucent` holds it and the copy constructor carries it. The editor save path writes it only when it is true.
* **Without the flag.** A sprite without a sort key whose `blend_mode` is `AlphaBlend`, `Additive` or `Subtractive` is translucent. With a sort key the flag is needed: without it the sprite writes depth.
* **Order.** At equal sort keys, translucent entries are drawn after the others. Among them the smaller `draw_order` is drawn first, then the farthest in the view, then the earlier submission. The distance is the depth, along the view, of the centre of the drawn quad, so it is right for any camera.
* **Depth.** A translucent entry tests depth with `LessEqual` and does not write it: what was drawn nearer before still hides it, and it never hides what is drawn after it.
* **Two overlapping sprites at the same place.** Give them different `draw_order` values. At an equal distance the submission decides, and data does not choose it (limit O1 above). Two sprites of one plane can also differ by a rounding when the camera turns, and swap.
* **With transparent meshes** ([ADR-0570](../decisions/0570-opaque-sprites-are-drawn-before-translucent-meshes.md), [ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md)). The transparent meshes of the view are drawn after the opaque and cut-out sprites, in one order with the translucent sprites. A mesh has the default sort key and the `draw_order` 0; at an equal distance it is drawn before the sprite. So a `draw_order` of 1 or more puts a translucent sprite in front of every transparent mesh, even the nearest, and a negative one behind them all. A default `DepthSortable2DComponent` puts it in front too (`SortingLayer` 300). A mesh of the `Overlay` queue is always in front.
* **With particle effects** ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)). A particle system, a trail or a beam is one object in the same order: behind the sprite, it is covered by it. Its own `draw_order` compares with the one of the sprite.
* **What is drawn over a translucent sprite.** The 3D lines are drawn later. The sprite writes no depth, so a line behind it is drawn over it.
* **Limits.** A sprite and a mesh that cross each other are not split. A translucent sprite sorted before an opaque sprite of a larger key is drawn before the meshes: give it a larger key, with the flag. After a film, the sprites are drawn after the meshes ([video.md](video.md)).
* **Two resolutions.** In a world of the virtual resolution mode `LayeredIntegerFit` ([ADR-0333](../decisions/0333-a-world-may-draw-its-2d-layers-at-the-virtual-size-and-its-3d-passes-at-native-size.md)) the other sprites are drawn at the virtual size and hide the 3D by depth, while a translucent sprite is drawn at native resolution, in one order with the transparent meshes. It is over every sprite that writes depth at its distance or farther, even one of a larger sort key (see [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md)).

## Colour scale

[ADR-0171](../decisions/0171-a-static-sprite-scales-its-colour-up-to-twice.md). The renderer multiplies the texture by the sprite colour, and a byte colour stops at 1 per channel, so without the scale a sprite can only darken its texture. `color_scale` lets it brighten up to twice.

* **Field.** `color_scale` is an optional JSON number on the component node, 1 when absent, from 0 to 2 inclusive. `StaticSpriteComponent.ColorScale` holds it; its setter throws `ArgumentOutOfRangeException` outside 0..2 or on NaN. The copy constructor carries it. The editor save path writes it only when it differs from 1.
* **Effect.** The colour passed to the shader is `(r * s, g * s, b * s, a)` with `r, g, b, a` the bytes of `color` over 255 and `s` the scale; alpha is not scaled. The pixel is `texture × that colour`, so a white `color` with `s` = 1.5 draws the texture 1.5 times brighter. Each channel of the result is clamped to 1 by the render target.
* **Hardware-style modulation.** A colour expressed as `n / 128` (128 being neutral) maps to `color` white and `color_scale` = `n / 128`; for instance 143 / 128 = 1.1171875.
* **Renderer API.** `SpriteRendererComponent.DrawSprite` has overloads with a `float colorScale` after the colour, for the depth-sorted path and for the sort-key path. `SpriteRendererComponent.MinColorScale` (0), `MaxColorScale` (2) and `IsValidColorScale(float)` give the bounds. The overloads without the parameter pass 1, and every queued entry is assigned its scale, so no pooled entry keeps one from an earlier frame.
* **Animation.** No cutscene action animates the scale (`TintSprite` changes `color` only). A flicker is done by code that sets `ColorScale` on each update.
* **Limits.** Only `StaticSpriteComponent` carries the field; `VideoSpriteComponent` and the free PSX quads draw with a scale of 1.

## 2D convention

From the code (`Camera2dComponent`, `SpriteRendererComponent` core `DrawSprite`), checked against the project file of `Projects/SpriteCutsceneSample` (`VirtualResolution` 320x180):

- One world unit is one texel of the source rectangle at scale 1, and one pixel of the camera viewport at `Zoom` 1 (the orthographic volume is the viewport size divided by `Zoom`).
- Y points up.
- The 2D camera is centred on the point it is posed on (`Camera2dComponent.CentreOn`): with a viewport of 320x180 centred on the origin, x is in -160..160 and y in -90..90.
- The hotspot of a sprite (the `hotspot` of the `.sprite` file, `SpriteData.Origin`) is placed on the component position: the left edge of the quad is at `position.x - origin.x` and its top edge at `position.y + origin.y`.

> **Unverified:** that the viewport of the view is the 320x180 `VirtualResolution` when the sample runs at the Launcher (the virtual resolution presenter was not read), and the measure of a sprite sent to (-60, 35) on a capture shown at 960x540 (the capture was not repeated).

## Mirrors and zero size

[ADR-0457](../decisions/0457-mirrored-sprites-are-drawn-two-sided.md), [ADR-0458](../decisions/0458-bodies-and-images-under-a-mirror-or-no-size.md).

* **Mirror.** A negative X or Y scale, of the component or of a parent, shows the picture mirrored about the sprite origin, where its collision body and outline are, a turned sprite under a mirroring parent included. A sprite whose drawn matrix has a negative determinant is drawn without face culling, so it is visible from behind too. A sprite without a mirror seen from behind is not drawn.
* **Mirror with a negative Z.** An X or Y mirror combined with a negative Z (on the component or a parent) gives a matrix of positive determinant, that of a half turn: the sprite is culled and not seen, as a tile map in the same case. In the `FaceCamera` mode a negative Z changes nothing.
* **Mirror facing the camera.** `billboard: FaceCamera` keeps the X and Y mirrors and drops the rotations (ADR-0452, [oriented-sprites.md](oriented-sprites.md#facing-the-camera-of-each-view)).
* **Zero size.** While the local scale is zero on an axis, the sprite builds no collision body; it builds them at the first update where the three axes are not zero. Such a sprite follows its local scale from then on, after a disable or a reload too. A sprite that always had a size keeps the size its bodies were built at; no body is reshaped to zero.

## Motion and tint

`StartMove(target, speed)`, `StartTint(color, duration)`, `StopMove()`, `StopTint()` and `StopMotionAndTint()` drive the component over time; the cutscene actions call them. `Update` advances them with the received time, without allocation. The rules (constant speed, exact arrival, linear rounded tint, replacement) are in the cutscene doc. Their state is on the component, so they continue if the cutscene that started them stops.

## Parallax, scrolling and repetition

A `ParallaxLayerComponent` next to a static sprite that is the root of its entity makes a layer of it: it keeps a share of the movement of the view, scrolls alone and repeats over the view. See [parallax-layers.md](parallax-layers.md).

## Video as a sprite

`VideoSpriteComponent` draws a film in the world the way this component draws a sprite: see [video.md](video.md#9-the-world-video-component). The film neither tests nor writes depth, so a sprite of a smaller Z blends over it. Among the blended sprites of this page the depth test still applies: a smaller Z drawn after a larger Z fails under it (O3 of [ADR-0130](../decisions/0130-a-world-video-component-and-an-any-key-input.md)), so sprites that must blend over each other keep one Z and take different `draw_order` values (`VideoSpriteComponent` carries the same field: see [video.md](video.md#93-playback-draw-and-depth-rule)).
