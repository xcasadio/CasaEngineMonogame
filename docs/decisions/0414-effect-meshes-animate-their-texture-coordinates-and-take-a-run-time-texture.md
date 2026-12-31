# ADR-0414: Effect meshes animate their texture coordinates and take a run-time texture

- **Status**: Accepted, amended by [ADR-0568](0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)
- **Date**: 2026-12-24
- **Source**: this chantier: [OpenSpec change `add-effect-mesh-texture-inputs`](../../openspec/changes/archive/2026-12-31-add-effect-mesh-texture-inputs/design.md)

## Context

- A material scrolls its texture on the clock of the world ([ADR-0324](0324-animated-uv-transform-per-material.md)). A `mesh` of a `.vfx` is drawn by its own effect material, whose UV transform only carries the cell of a flipbook ([ADR-0384](0384-effect-mesh-rotation-flipbook-and-particle-rows.md)): it cannot scroll on the clock of its effect.
- It always takes the texture of the material of its model, so it cannot show an image made while the game runs.
- The values of an effect draw are drawn by step on a render clock ([ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)).

## Decision

- **`uv_offset` track** of a `mesh`, keys `{ "x", "y" }` in texture sizes, added to the coordinates of every vertex and not reduced to [0, 1]. A new track kind `Vector2`. Refused with a `flipbook`.
- **Interpolated drawing.** On a render clock a `linear` or `ease` `uv_offset` is interpolated between the two last steps, since a scroll is a motion; where the curve is `step`, of the track or of a key ([ADR-0437](0437-cutscenes-animate-entity-transforms-from-keyed-tracks.md)), the offset jumps and is drawn by step. This amends [ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md) for this value only.
- **`StaticModelEffectDraw.TextureOverride`**, a `Texture2D`, null by default, read at draw time: it replaces the base texture of every slot of the model. The colour factor, the sampler and the tracks stay. No `.vfx` key names it: the images of [ADR-0568](0568-an-effect-captures-the-scene-and-the-view-as-named-images.md) have their own key, `texture_capture`, and are read in its place.
- **Colour space.** `TextureOverride` is read as display colours, as every base texture. ADR-0568 amends this for a captured image, which says itself whether it is in linear light and whether its alpha is premultiplied (a transparent background).
- **Ownership.** Who sets the texture owns it and keeps it alive. The effect draw neither copies nor disposes it. A disposed texture gives way to that of the model, with one warning.
- Version 12 of `.vfx`, shared with ADR-0410, ADR-0411, ADR-0412 and ADR-0415.

## Consequences

- No shader changes: the effect techniques already apply a UV transform.
- Repeating or stretching at the border is decided by the sampler of the source material.
- A sudden return to 0 in a `linear` track shows as a scroll backwards for one step; let the value pass 1, or use `step`.
- `TextureOverride` stays invisible to an asset author: an asset shows an image of the scene with the captures of ADR-0568.
