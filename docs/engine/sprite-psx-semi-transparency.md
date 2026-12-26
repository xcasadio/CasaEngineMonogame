# Sprite PSX semi-transparency

> **Status:** Implemented
> **Verified against:** `be615027a`
> **Verification:** code, build, tests, manual check missing
> **Summary:** Sprites, background layers and free quads can carry a PSX semi-transparency mode drawn as two entries on disjoint alpha windows; the document covers the data field, the drawing rule, `DrawPsxQuad` and limits.
> **Code:** `SpritePsxSemiTransparency`, `SpriteData.PsxSemiTransparency`, `SpriteRendererComponent.DrawSprite`, `SpriteRendererComponent.DrawPsxQuad`, `CasaEngine/Content/Shaders/PsxQuad.fx`

Decisions: see ADR-0051 and, for the background layers, ADR-0053; for the quads with four free vertices, ADR-0068.

A sprite can carry a PSX semi-transparency mode, so that the semi-transparent texels of its sheet (the PSX "STP" texels, stored at
alpha 128) blend with the scene the way the PSX GPU blends them, while the opaque texels of the same sprite stay opaque.

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the four semi-transparency rates, ABR 0 to 3, applied to the STP texels of a sheet; mode 3 draws a quarter of the front colour with the colour (64, 64, 64) and no per-entity tint). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S15.

## Data

`SpriteData.PsxSemiTransparency` (`SpritePsxSemiTransparency`): `None` (default), `Mode0`, `Mode1`, `Mode2`, `Mode3`. In the `.sprite`
file the field is `psx_semi_transparency`, written by name and **only when it is not `None`**: a sprite file without the field reads
as `None`. An unknown name is logged and read as `None`.

| Mode | PSX rate | Blend of the STP texels |
|---|---|---|
| `Mode0` | ABR 0, average | `0.5 * back + 0.5 * front` (non-premultiplied alpha blend at alpha 128) |
| `Mode1` | ABR 1, additive | `back + front`, saturated |
| `Mode2` | ABR 2, subtractive | `back - front`, saturated at zero |
| `Mode3` | ABR 3, quarter | `back + front / 4`: additive blend with the colour (64, 64, 64), which replaces the component colour |

## Drawing

The sorted sprite path of `AnimatedSpriteComponent` (entities with a `DepthSortable2DComponent`) passes the mode of each part to
`SpriteRendererComponent.DrawSprite(Sprite, ..., SpritePsxSemiTransparency)`. A part with a mode is queued as **two entries of the
same sort key**, on two disjoint windows of the texel's raw alpha (shader parameter `AlphaWindow`, the window is `(min ; max]`):

1. opaque texels, window `(0.75 ; 1]`, opaque blend state;
2. STP texels, window `(0.25 ; 0.75]`, blend state of the mode.

A part without a mode stays one entry on the neutral window `(-1 ; 2]`, which rejects nothing. The doubling
depends only on the PSX mode, never on `SpriteBlendMode`. The window tests the raw alpha with point sampling (the renderer's
sampler); every draw path that uses the sprite effect sets its window, so none leaks into the next draw. The path by `zOrder` (an
entity without `DepthSortable2DComponent`) stays opaque. `StaticSpriteComponent` never passes the mode, so a `.sprite` that carries the field is not semi-transparent under it (D11 of [the review](../audits/retrodoc-review-sprites.md)).

## Background layers

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the same per-texel semi-transparency rates, applied to the covering quads and the cells of the background layers). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S15.

`ScrollingLayerDefinition` and `CellularLayerDefinition` also carry a `PsxSemiTransparency` (default `None`, ADR-0053). When it is not
`None`, `ScrollingLayerComponent.Submit` (each covering quad) and `CellularLayerComponent.Submit` (each cell) call an internal overload
of `SpriteRendererComponent.DrawSprite` (`Texture2D`, source rectangle, origin, position, rotation, scale, colour, z, sort key, effects,
scissor, mode) that queues the same two entries as above, with the same sort key and z, and the `Blend` of the layer is ignored; the
per-cell sort offset of ADR-0052 is kept. With `None` the layers draw one entry with their `Blend`. The `Sprite` overloads
of `DrawSprite` are not redirected to it.

The tint overlay of the scrolling layers (`ScrollingTintDefinition`) takes a mode through a three-argument constructor (ADR-0066). A
flat primitive has no per-texel STP, so the tint stays **one** entry on the neutral window with the blend state of the mode: `Mode0`
`AlphaBlend` with `(R, G, B, 128)`, `Mode1` `Additive` and `Mode2` `Subtractive` with `(R, G, B, 255)`, `Mode3` `Additive` with each
channel times 64/255 (rounded to nearest). The two-argument constructor and `None` keep the colour as given, `AlphaBlend`.

## Free quads

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the free textured quad of the PS1, `POLY_FT4`, with the PS1 texel rule `floor(u + 1/2)`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S15.

`SpriteRendererComponent.DrawPsxQuad` (ADR-0068) draws a PS1 textured quad: four vertices in the order of the PS1 data (top-left,
top-right, bottom-left, bottom-right of the texture rectangle) placed anywhere in the world (units = PS1 pixels, y up), so a scaled,
mirrored, sheared or arbitrary quad is drawn as the PS1 draws it.

```csharp
renderer.DrawPsxQuad(texture, new Rectangle(sx, sy, w, h), topLeft, topRight, bottomLeft, bottomRight,
    Color.White, z, in sortKey, SpritePsxSemiTransparency.None, scissorRectangle);
```

- The rectangle is the **raw** texture window of the PS1 data in texels (`u, v, w, h`). The texture coordinates are its corners, never
  flipped: a mirror is in the corners. A mirrored axis names its window one texel back; the producer gives it that way.
- The quad is split along the TR-BL diagonal (the PS1 split). The entry is drawn without face culling, so a mirrored quad shows.
- A PSX mode queues two entries of the same key, z and corners, as for a sprite (opaque texels, then STP texels).
- Overloads: with or without a sort key (the `z` path), explicit scissor or the device scissor.
- Drawing uses the effect `Shaders/PsxQuad.fx`, loaded on the first quad entry. At the integer factor k (screen pixels per PS1 pixel,
  read from the projection and the viewport): coverage by the top-left corner of the screen pixel, texel `floor(u(p) + 1/2)` with
  p = ((sx + 1/2) / k - 1/2, (sy + 1/2) / k - 1/2). Exact at k = 1; a 1:1 quad equals the rectangle path at every factor; a
  turned or sheared quad at k > 1 is smoother than the PS1 enlarged.
- An upright quad (a rectangle with its edges parallel to the axes) shows in each PS1 pixel the one texel of the PS1, at any factor, so
  upright quads that join on the PS1 join on the screen ([ADR-0455](../decisions/0455-an-upright-free-quad-shows-the-texel-of-each-psx-pixel-and-never-leaves-its-window.md)). No quad shows a
  texel outside its window. Two cases differ from the PS1, because there the window wins: a quarter turn with an axis of the
  texture running up or left shows the last column or row of its window twice, at every factor; and a quad enlarged at least
  twice, where the PS1 itself could show the texel next to the window, shows the last texel of the window instead.

## Limits

- The formulas are the PSX ones on 8-bit colours, not the 5-bit arithmetic of the hardware (differences up to a few levels).
- The back-buffer alpha is rewritten by `Mode0` (191 instead of 255): an in-process capture saved as PNG shows those pixels
  translucent.
- D16: the reader (`Enum.TryParse`) also accepts a number written as a string: `"2"` is read as `Mode1`, without a log ([the review](../audits/retrodoc-review-sprites.md)).
- Not verified: the pixels drawn were not looked at (no demo was launched; the tests check what is submitted to the renderer), and neither was how MonoGame shares the static blend states between devices (D14).
- A shader of a project that predates the `AlphaWindow` parameter draws every texel (the parameter is skipped when absent).
- Quads with four free vertices are drawn by `DrawPsxQuad` ([Free quads](#free-quads)), not by the sprite overloads.

## Capacity

The sprite queue of `SpriteRendererComponent` is not capped at 10 000 entries (`NbSprites`, the initial size): the vertex staging array and the vertex buffer
grow with the queue (they never shrink). The index buffer (six indices) does not change.

## Tests

No demo shows this feature. `CasaEngine.Demos/Content/PsxBackdropLayers/` holds PNG sheets that no demo source references.

What checks the feature, without a device: `SpriteRendererComponentPsxSemiTransparencyTests`,
`SpriteDataPsxSemiTransparencyTests`, `ScrollingLayerPsxSemiTransparencyTests` and `CellularLayerPsxSemiTransparencyTests`
(`CasaEngine.Tests`). They check what is submitted to the renderer, not the pixels drawn. `SpriteRendererComponentPsxQuadTests` covers `DrawPsxQuad`; `PsxQuadGpuTests` reads the pixels of free quads on a real device.
