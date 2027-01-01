# ADR-0436: Render groups carry a tint

- **Status**: Accepted (D4 superseded by ADR-0519)
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-add-render-group-tint/design.md` (decisions 1 to 8)

## Context

- A game darkens or colours its whole scenery during an action, then gives it back untouched, while characters, effects and interface keep their colours.
- Only a skinned mesh has a tint, per component ([ADR-0295](0295-per-component-tint-and-blend-mode-override-for-skinned-meshes.md), [ADR-0296](0296-per-component-base-colour-tint-for-skinned-meshes.md)). A static model has none, and nothing addresses a group of entities.

Unity animates a global shader property, Unreal a Material Parameter Collection, Godot a global shader parameter.

## Decision

- **D1. Named marker.** A `RenderGroupComponent` gives a group name to the models of its entity and of its child entities. The nearest marker wins; an empty name excludes. The name of the component is general, so that a group can carry other render settings later.
- **D2. Contributions.** Each source (effect element, cutscene play, game code) holds a handle on one contribution: a colour and an amount. Contributions apply in creation order. Releasing the handle removes the contribution. Nothing is saved nor written back.
- **D3. Law.** The tint of ADR-0296, `texel x lerp(modulation, colour, amount)`, in display colours before the decoding. An amount of 1 gives `texel x colour`, not a flat colour. The `DiffuseColor` of a `LitForward` material stays a factor of its light and multiplies that colour too. A skinned mesh composes it on the CPU after its own base tint. `UnlitTexture.fx`, `LitForward.fx` and `LitPbr.fx` read one constant, `GroupTint`. The image is bit-identical without a contribution. Models drawn by an effect are never tinted. A project shader that does not declare the constant is drawn untinted, with one note.
- **D4. Batches.** The tint is part of the key of the instanced groups, so a tinted scenery keeps its batches.
- **D5. Render time.** The contribution of a director with a render clock is drawn by step, as the material values of [ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md). A normal end releases it after its last step was drawn; a stop, a failure, a replacement or `World.Clear` at once.
- **D6. `group_tint` element.** A `.vfx` element with a `group` and two required tracks, `tint_color` and `tint_amount`. It has no anchor; its render clock is the one of its director. The format takes the next version; other files keep their bytes.
- **D7. `TintGroup` action.** `group`, `color`, `amount`, `seconds` and `interpolation` (`linear`, `ease`, `accelerate` or `decelerate`). A play has one contribution per group; an action starts from its current value, so a new target during a ramp does not jump. A newer action takes over only the properties it gives: a new colour does not freeze a ramp of the amount. The end of the play releases it.

Rejected: a switch that keeps the marker off the child entities (an empty marker on the child is enough); a list of entity names in the effect (it ties the effect to one scene); saving and restoring values (two sources would restore each other's); a post-process on the scenery (it needs a mask and tints what is drawn over it).

## Consequences

- One effect or one cutscene works in every scene that names its groups the same way.
- A stop never leaves a scenery tinted.
- The tint acts on the modulation only: specular, emission and reflections stay visible on a black target, as with ADR-0296. The texture stays visible on a target that is not black.
- Sprites, tiles, particles, trails, sky, lights, interface and video are not tinted. An entity belongs to one group.
- A group that no entity carries gives one warning per play or per effect; the play goes on.
- An effect played without a render clock shows its tint one step before the interpolated bodies, a limit ADR-0378 already states.
