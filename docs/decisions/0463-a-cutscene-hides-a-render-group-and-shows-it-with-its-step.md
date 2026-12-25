# ADR-0463: A cutscene hides a render group, and what it shows or hides is drawn with its step

- **Status**: Proposed
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/add-cutscene-group-visibility/design.md` (decisions 1 to 8)

## Context

- `SetVisible` ([ADR-0346](0346-a-cutscene-may-show-hide-and-fade-an-entity.md)) writes `Entity.IsVisible` of one entity. A sequence that hides a whole scenery has to name each of its entities, and misses those that enter the world meanwhile.
- It attached nothing to the render clock of the director. An entity without a clock changed on the image of the step, while the poses, the tints and the effects of the same step are drawn one step later ([ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)). At 15 steps per second a scenery left 67 ms before the effect that takes its place.
- [ADR-0436](0436-render-groups-carry-a-tint.md) names groups of entities, and leaves room for other render settings.

Unity toggles a root object with an activation track, Unreal hides a layer or a group of actors.

## Decision

- **D1. Drawn with its step.** `SetVisible` attaches the root of its entity to the render clock of the director before it writes `IsVisible`, as a gesture does. Without a clock nothing changes. An entity already on another clock keeps it. `ShowSprite`, `HideSprite` and `FadeEntity` do the same, so every action that shows, hides or fades an entity follows one rule. A faded mesh gets its render pose before the first value is written, so its first step is drawn with the others. A sprite `ShowSprite` places is not drawn sliding to its place.
- **D2. A source holds a hide.** `RenderGroupSystem.Hide(group, clock)` returns a handle; `Show(handle)` ends that hide and no other. A group is hidden while one source hides it. Nothing is written on the members.
- **D3. Rule.** An entity is drawn when it is visible in its hierarchy and its group is not hidden. The group is the one of the tint, read when the entity is drawn: a member that arrives is hidden, and a member the game hides, before or meanwhile, stays hidden when the group comes back.
- **D4. Children follow their own group.** A parent hidden by its group does not stop the walk: a child with an empty marker is still drawn. `IsVisible` still hides the whole subtree.
- **D5. Scope.** Everything the entity draws, its shadows and its lights, as with `IsVisible` ([ADR-0256](0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md)). The logic goes on. `IsVisibleInHierarchy` and `OnVisibilityChanged` do not change. An editing view that draws hidden entities draws hidden groups too.
- **D6. `SetVisible { group, visible }`.** `group` or `entity`, not both. A play holds one hide per group: hiding twice counts once, showing ends it.
- **D7. End.** The hide ends with the play. A normal end on a render clock gives the group back once its last step was drawn; a stop, a failure, a replacement or `World.Clear` at once.

Rejected: writing `IsVisible` on each member and restoring it (a late member is missed, and two sources restore each other's state); a zero opacity (the shadow and the cost of the draw stay); a group left hidden after the play, as an entity is (a stop would leave a world without its scenery).

## Consequences

- Existing files load, play and save as before. An older engine refuses a `SetVisible` with a `group`: its `entity` is missing.
- An entity the game moves at each image is drawn between the steps of the director from its `SetVisible` to the first step after the play, as when a gesture targets it. An entity on a clock of its own is not.
- A light under the scenery goes off with it, unless an empty marker takes it out of the group.
- A game that wants a group hidden after a play, or across two plays, holds its own hide.
- The image, the colour, the blend mode and the place `ShowSprite` gives to a sprite that is already visible still change on the image of the step: a sprite does not keep them by step. Hidden before, it appears with all of them.
- `PlayVideoSprite` and `StartVideoSprite` attach nothing: a film runs on its own time with its sound, so it shows at once.
- A fade is drawn as a staircase at the rate of the clock, as every material value of a body on a clock (ADR-0378).
