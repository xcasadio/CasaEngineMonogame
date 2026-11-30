# ADR-0171: A static sprite scales its colour up to twice

- **Status**: Accepted
- **Date**: 2026-11-27
- **Source**: this chantier: `ai-agent/tasks/sprite-color-scale-and-screen-wipe-tasks.md` (decisions D1 and D2), branch `chantier/sprite-color-scale-and-screen-wipe`, executed on the autonomy the author gave on 2026-11-27.

## Context

- `SpriteRendererComponent` passes `Color.ToVector4()` of each entry to the `Color` parameter of `SpriteBatch.fx`, a `float4`, and the pixel shader returns the texture multiplied by it. A byte `Color` stops at 1 per channel, so a sprite can only darken its texture.
- Hardware that multiplies a texture by a colour over 128 (128 being neutral) brightens up to about twice. Content made for it, such as a glow whose colour flickers between 128 and 143, cannot be reproduced: `translucent` and `blend_mode` change how the sprite combines with the frame, not how its colour modulates its texture.

## Decision

- **`color_scale`**: an optional JSON number on `StaticSpriteComponent`, 1 by default, from 0 to 2 inclusive, held by `StaticSpriteComponent.ColorScale` and copied by the copy constructor. A value of another JSON kind or outside the range fails the load with an `InvalidDataException` naming the component, the field and the value; the setter throws `ArgumentOutOfRangeException`. The editor save path writes it only when it differs from 1.
- **Shader colour.** The renderer passes `(r * s, g * s, b * s, a)` to the shader: red, green and blue are scaled, alpha is not. The shader is unchanged, its parameter being already a `float4`.
- **API.** New public overloads of `SpriteRendererComponent.DrawSprite` take a `float colorScale` after the colour, for the depth-sorted path and for the sort-key path; they throw outside `MinColorScale`..`MaxColorScale` (0..2). The existing overloads pass 1. Every enqueue path assigns the scale, so no pooled entry keeps it from an earlier frame.

## Consequences

- With `color_scale` absent, every sprite draws exactly as before.
- Each channel of the result is clamped to 1 by the render target, as any colour written there.
- No cutscene action animates the scale; a flicker is done by code that sets `ColorScale`. Deferred: the field on `VideoSpriteComponent` and on the free PSX quads, and a scale above 2.
