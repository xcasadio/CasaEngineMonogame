# ADR-0325: The UV scroll of a material can wrap inside a sub-rectangle of its textures

- **Status**: Proposed
- **Date**: 2026-12-21
- **Source**: this chantier: `docs/tasks/animated-uv-nearest-floor-depth-offset-launch-args-tasks.md` (addition A1 and decision D21, approved by the author on 2026-12-21), branch `chantier/animated-uv-nearest-floor-depth-offset-launch-args`. Completes [ADR-0324](0324-animated-uv-transform-per-material.md).

## Context

- ADR-0324 gives a static model material one transform of its texture coordinates, `uv' = uv * uv_scale + o`, applied in the vertex shader to `TEXCOORD0`, with a scroll `o` that moves with the time of the world.
- A texture page often holds several images side by side: the scrolling image of a material occupies one sub-rectangle of the page, the other images belong to other materials. With `Wrap` addressing the sampler repeats the whole page, so a scroll carries the neighbouring images into the material; with `Clamp` addressing the scroll leaves the page. Neither keeps the scroll inside the sub-rectangle.
- A transform in the vertex shader cannot wrap: the coordinates are interpolated linearly between the vertices, so a triangle whose coordinates cross the border of the sub-rectangle would be drawn across the neighbouring image instead of restarting at the opposite border.
- With linear filtering, a sample at less than half a texel from the border of the sub-rectangle blends the texel on the other side of the border.

## Decision

- **Data.** The `lit-diffuse`, `unlit-texture` and `lit-pbr` definitions gain two additive `Vector2` properties in the `Textures` group, next to the ADR-0324 ones: `uv_wrap_rect_min` and `uv_wrap_rect_max`, in texture coordinates (`[0, 1]` covers the page), default `(0, 0)`. The rectangle is active when `max > min` on both axes; otherwise (the default, an empty or an inverted rectangle) nothing wraps and the rendering is the one of ADR-0324. A non-finite value is read as its default. Existing `.material` files are unchanged.
- **Wrap per pixel.** When the rectangle is active, the pixel shader brings the transformed coordinate back into it before any texture read: `uv'' = min + frac((uv' - min) / size) * size`, with `size = max - min`, then clamps it to `[min + h, max - h]`, where `h` is half a texel of the base texture of the material (zero without a base texture). The clamp keeps every read inside the rectangle, with point filtering (the chosen texel does not change) and with linear filtering (no blend with the neighbouring image at the border).
- **Every texture of the material.** The wrapped coordinate is the one every texture of the material reads, as the transform of ADR-0324 (one transform per material); the detail texture reads `uv'' * DetailTiling`. The depth pre-pass and the shadow pass wrap the same way, so the `AlphaTest` cut-out follows the colour.
- **Reduction of the scroll.** With an active rectangle, the animated part of the offset is reduced modulo the size of the rectangle instead of 1, in `double`, which keeps the precision over a long session; the shader wraps, so the reduction has no visible effect. A per-slot offset set by the game (ADR-0324, D5) is not reduced; the rectangle of the material still applies to it.
- **Constants.** Two `float4` constants are written with `UvTransform`, by the same binder and at the same sites: `UvWrapRect` (`xy` the minimum, `zw` the size, a size of zero meaning inactive) and `UvWrapClamp` (`xy` the lower bound, `zw` the upper bound, half texel included). The material `Bind` methods write the inactive values, then every site that draws a `RenderItem` writes the values of the item.

Rejected options:

- Wrapping in the vertex shader: wrong for a triangle whose coordinates cross the border of the rectangle.
- The `Wrap` addressing of the sampler: it repeats the whole page, not a part of it.
- A rectangle in texels: it would depend on the size of the texture, and on the texture each slot reads.
- Sampling with explicit derivatives (`tex2Dgrad`), which would remove the mip-level jump at the seam: its support on both graphics backends of the engine has not been verified.

## Consequences

- A game scrolls one image of a shared texture page without carrying its neighbours, with no change to the page and no extra texture.
- Materials without a rectangle draw as before; the pixel shaders of the five static mesh effects gain one test of the rectangle.
- Known limits, documented:
  - At the seam of the wrap, the derivative of the coordinates jumps: with mipmaps or anisotropic filtering, a line one texel wide can appear there, and the reduced mip levels blend the neighbouring images of the page anyway. A shared page drawn with a wrap rectangle is drawn without mipmaps.
  - The half texel comes from the base texture: another texture of the material with a lower resolution can still blend its neighbouring texels at the border with linear filtering.
  - Skinned models, sprites, tilemaps and particles do not wrap (out of scope of ADR-0324).
