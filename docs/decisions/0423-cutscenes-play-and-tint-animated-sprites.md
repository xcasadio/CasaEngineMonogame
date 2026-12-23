# ADR-0423: Cutscenes play and tint animated sprites

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-cutscene-sprite-animations/design.md`

The number is provisional.

## Context

- A cutscene could play a clip of a skinned mesh (`PlayClip`, ADR-0303) and move or tint a static sprite (ADR-0129). Nothing in a `.cutscene` played an animation of an `AnimatedSpriteComponent`, plain or directional (ADR-0412).
- The component followed the loop of its asset, at speed 1 and from the beginning, and had no progressive tint.

## Decision

- **A separate action**, `PlaySpriteAnimation`, with `entity`, `animation`, `wait`, `loop`, `speed` and `start_seconds`.
- **`loop` has three states**: left out, the asset decides.
- **The options belong to one playback.** `AnimatedSpriteComponent.PlayAnimation` takes them, and the next start of an animation by `SetCurrentAnimation` goes back to the defaults. A setting of a cutscene does not leak into the game.
- **A counter of starts ends the wait** when another caller takes the component, as for `PlayClip`. Waiting for an animation that loops is an error, not an endless wait.
- **`TintSprite` also takes an animated sprite.** Both components share one tint calculation, with the same rounding and the same exact end.
- The action is refused on a clock the game advances, like the other sprite actions: the sprite follows the time of the world. The options are refused on a component whose animations end on a logical clock (ADR-0046).

Rejected:

- extending `PlayClip`: `fade_seconds`, `hold` and `start_seconds_add` mean nothing for a sprite, and its `loop` cannot say "as the asset";
- a start given as an image number: the parts of a composed animation do not share one list of images, and the keys of the format are in seconds.

## Consequences

- Existing cutscenes, sprites and worlds load, play and save as before.
- A wait ends at most one update after the animation, and a chain of waits adds these delays up. Exact instants are placed with `At`.
- No cross-fade between animations and no backward playback.
