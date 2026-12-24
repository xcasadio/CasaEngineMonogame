# ADR-0416: Visual effect beam element

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: [OpenSpec change `add-visual-effect-beam`](../../openspec/changes/add-visual-effect-beam/design.md)

## Context

No element of a `.vfx` links two points at the same instant: a `trail` ([ADR-0380](0380-visual-effect-trail-element.md)) links the past positions of one. An electric arc between two hands or a bolt to a target needs game code. Niagara draws a beam with its ribbon renderer and a start and an end, and its documentation makes a lightning bolt of it ([How to Create a Beam Effect](https://dev.epicgames.com/documentation/unreal-engine/how-to-create-a-beam-effect-in-niagara-for-unreal-engine)).

## Decision

- A new element type `beam`: a camera-facing ribbon between two full anchors, which can be two bones of one entity. An anchor in the frame of the camera is refused at both ends. It is a type rather than a mode of `trail`, since it has no history.
- The line is cut into equal segments. Each inner point is moved off the line by at most `jitter` metres, drawn again every `jitter_interval_seconds` (0 keeps one shape). The two ends never move. The offsets are a function of the seed, the element, the draw index and the point: nothing is stored, and a replay gives the same shape.
- Up to 8 optional branches leave from inner points and taper to nothing. One level only.
- Width and colour along the beam, texture, `alpha`, `additive` or `subtractive`; tracks `color`, `opacity`, `blend` and `visible`. `color` can go above 1 under the HDR law of [ADR-0397](0397-hdr-colours-for-effect-meshes-and-particles.md).
- The ends are drawn at the interpolated positions of the anchors ([ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)); the shape is that of the drawn step.
- The new `.vfx` version is the one of [ADR-0409](0409-particle-ribbons-and-stretched-billboards.md).

## Consequences

- A straight ray is a beam without jitter.
- The shape jumps from one draw to the next, without interpolation.
- A beam does not stop on an obstacle and does not light the scene.
- The second anchor uses the key of the path between two anchors of the other effect elements, so that work is merged first.
