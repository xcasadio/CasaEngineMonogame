# ADR-0416: An animated sprite blends as a static one

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-animated-sprite-blending/design.md` (decisions 1 to 4); plan approved on 2026-12-23 under the mandate of the author

## Context

- `StaticSpriteComponent` has a blend mode and a translucent flag (ADR-0170). `AnimatedSpriteComponent` drew all its parts opaque, so an animated flame, glow or afterimage could not blend with the scene.
- In Unity, Unreal and Godot, an animated sprite has the same blend choices as a fixed one, through its material. Sprites have no material here.
- An animated sprite queues its parts through eight drawing methods, and one part can give two entries when its sprite carries a per-texel semi-transparency (ADR-0051).

## Decision

- `AnimatedSpriteComponent` carries `BlendMode` and `Translucent`, with the names, the keys (`blend_mode`, `translucent`), the defaults, the refused values and the sort rules of the static sprite. They hold for every part, in every orientation mode, and for the directional animations.
- The component gives them to the entries it has just queued, as it does for the depth offset (ADR-0394). The drawing methods keep their signatures.
- A mode other than `Opaque` replaces the per-texel semi-transparency of the sprites of the animation.
- The two settings stay independent. An effect that blends over the scene sets both.

Rejected: two more parameters on the eight drawing methods, most of them public, for the same result; a blend mode per part, since no need for it is known; and an additive mode that sets the translucent flag by itself, since the static sprite does not and existing files would change.

## Consequences

- Files, saves and pictures without the settings do not change.
- `Additive` without `Translucent` writes depth, and can hide an effect drawn later behind it.
- The parts blend one after the other: two additive parts that overlap add up.
- Translucent sprites are sorted by the Z of the world, as before: under a camera that turns, two alpha blended sprites can be drawn in the wrong order. Additive sprites do not depend on it.
