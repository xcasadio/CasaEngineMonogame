# ADR-0343: Screen fades can reveal through a mask texture

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: this chantier: [seconds-fades-mask-transitions-and-cutscene-signals-tasks.md](../tasks/seconds-fades-mask-transitions-and-cutscene-signals-tasks.md), branch `chantier/seconds-fades-mask-transitions-and-cutscene-signals` (points P1 to P18 approved by the author with their recommendations on 2026-12-22), points P8 to P12. Takes up the wipe through a mask texture that ADR-0172 deferred.

## Context

- `ScreenEffectService` holds one overlay: a colour, an alpha, a blend, a layer, and a band anchored to an edge (`Coverage`, `WipeEdge`, ADR-0172). `ScreenEffectComponent` stretches a white pixel, or the picture of ADR-0284, over the covered rectangle through `SpriteRendererComponent`, with no effect of its own; the cutscene preview of the editor draws the same rectangle with a `SpriteBatch` (`CutsceneScreenFadeOverlay`). The picture of ADR-0284 is stretched with the band: it is not a fixed mask that is revealed.
- `SpriteRendererComponent` already draws an entry with an effect of its own (the `ScreenTexelSprite.fx` path of ADR-0301). No shader of the engine compares a mask with an advance.
- The cutscene host interface `ICutsceneEffectHost` only supplies the service.

How modern engines do it: Unity has no built-in transition; a full-screen `Image` uses a material that samples a greyscale texture and compares it with an animated progress parameter. Godot uses a `ColorRect` on a `CanvasLayer` with a `canvas_item` `ShaderMaterial` that samples a mask and a `uniform float progress`, with `smoothstep` for a soft edge. Unreal uses a UMG `Image` with a UI material and a scalar progress parameter. Common: the grey level of a texture orders the reveal, a progress from 0 to 1 is driven in seconds, a soft edge width, a colour and a draw order relative to the interface.

## Decision

- **Mask type (P10).** A small engine type `ScreenTransitionMask` holds a texture and its source rectangle. `ScreenEffectService` keeps a reference to it (`Mask`) together with `MaskSoftness` and `MaskInvert`; it does not own the texture, and the ramp stays testable with a mask whose texture is null. The component and the editor preview read the mask from the service, so `ICutsceneEffectHost` does not change.
- **Ramp.** `ScreenEffectService` gains `StartFade(fromR, fromG, fromB, fromA, toR, toG, toB, toA, float durationSeconds, SpriteBlendMode blend, ScreenTransitionMask mask, float fromCoverage, float toCoverage, float softness, bool invert)`. `Coverage` carries the advance of the mask, from 0 (nothing covered) to 1 (everything covered), ramped in seconds like the colour; `IsFading` is true during the ramp, so a reader of `IsFading` waits for a mask transition as for a fade. A coverage or a softness outside 0..1 or NaN, or a null mask, throws `ArgumentOutOfRangeException` or `ArgumentNullException`. Every other way of setting the overlay (`SetOverlay`, the other ramps, `Clear`) removes the mask, as they reset the coverage.
- **Formula.** For a pixel whose mask grey level is `m` (0 to 1, `1 - m` when inverted), with the coverage `c` and the softness `s`: `w = max(s, 1/255) / 2`, `x = saturate((c * (1 + 2w) - m) / (2w))`, and the overlay alpha is `A / 255 * x * x * (3 - 2x)`. Darker pixels are covered first. At `c = 0` nothing is covered and at `c = 1` everything is, whatever the softness; `s` is the width of the soft edge in grey levels. The same formula is written once in C# (a pure function of the mask type, tested) and once in the shader.
- **Drawing.** A built-in shader `ScreenTransitionMask.fx` draws the overlay through the mask, stretched over the whole view (P11), with the service's blend and layer, below the interface through a sprite entry with an effect of its own (as ADR-0301) and above it on the post-interface path; the editor preview draws it with the same shader through its `SpriteBatch`, restoring the device states. With no mask the overlay draws as before.
- **Data (P8, P9).** The explicit form of `FadeScreen` (ADR-0340) gains optional keys: `mask` (the name or id of a texture asset of the project), `mask_from` and `mask_to` (coverage, 0 to 1, required with `mask`), `mask_softness` (0 to 1, 0.1 by default) and `mask_invert` (false by default). `mask` together with `wipe_edge` is a validation error, and so is a value out of range. The texture is resolved when the action starts; an unknown texture, or an asset that is not a texture, fails the play with the reason, as an unknown mapping fails `ExitOnInput`.
- **Drawing details (fixed while building it).** One effect file holds two techniques: `Sprite` for `SpriteRendererComponent` and `SpriteBatch` (a pixel shader only) for the editor preview; it is not in `BuiltInShaderCatalog.RuntimeShaders`, like the other effects nobody reloads live. The mask is read with linear filtering. `Additive` and `Subtractive`, which ignore the alpha of what they draw, get their colour scaled by the cover as well; `Opaque` ignores the alpha and shows the overlay where the cover is above the discard threshold. A mask whose texture is null, or disposed, draws nothing, and the editor preview draws nothing through a mask without a content manager to load the effect from.
- **Out of this record.** Generated gradients without a texture (P9 b), a crop that keeps the aspect ratio (P11 b), and the mask in `fade_screen` of data-driven screens (P12), which waits for the plan that changes those screens.

## Consequences

- A cutscene, or a game through the service's API, can reveal or cover the view in the order of a greyscale picture, in seconds, with a soft edge, below or above the interface.
- A wipe from an edge remains its own form (ADR-0172, ADR-0340); a mask that is a linear gradient gives the same reveal with a soft edge.
- The service now refers to a type that wraps a texture; its ramp logic stays free of drawing code.
- One more built-in shader is compiled and shipped.

See also: ADR-0172, ADR-0284, ADR-0301, ADR-0340.
