# ADR-0463: A cutscene hides a render group, and what it shows or hides is drawn with its step

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-add-cutscene-group-visibility/design.md` (decisions 1 to 8)

## Context

- `SetVisible` ([ADR-0346](0346-a-cutscene-may-show-hide-and-fade-an-entity.md)) writes `Entity.IsVisible` of one entity. A sequence that hides a whole scenery has to name each of its entities, and misses those that enter the world meanwhile.
- It attached nothing to the render clock of the director. An entity without a clock changed on the image of the step, while the poses, the tints and the effects of the same step are drawn one step later ([ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)). At 15 steps per second a scenery left 67 ms before the effect that takes its place.
- [ADR-0436](0436-render-groups-carry-a-tint.md) names groups of entities, and leaves room for other render settings.

Unity toggles a root object with an activation track, Unreal hides a layer or a group of actors.

## Decision

- **D1. Drawn with its step, and nothing more.** An action attaches to the render clock of the director what it changes, before it changes it. `SetVisible`, `ShowSprite` and `HideSprite` attach the visibility of their entity alone, `FadeEntity` the opacity and the blending of its mesh alone: the transform, the poses and the other values stay drawn as without the action. A gesture attaches the transform, and takes over a visibility already attached. The attachment ends with those of the gestures: at the first step after the play, or at once when the clock changes or the director is released. Without a clock nothing changes. An entity already on a clock keeps it.
- **D1 bis. The logic after the last step.** Once the last step is reached and no other comes, a visibility or a fade attached alone is drawn from the logic: a game that stops the steps with the play can still show and hide the entity.
- **D2. A source holds a hide.** `RenderGroupSystem.Hide(group, clock)` returns a handle; `Show(handle)` ends that hide and no other. A group is hidden while one source hides it. Nothing is written on the members.
- **D3. Rule.** An entity is drawn when it is visible in its hierarchy and its group is not hidden. The group is the one of the tint, read when the entity is drawn: a member that arrives is hidden, and a member the game hides, before or meanwhile, stays hidden when the group comes back.
- **D4. Children follow their own group.** A parent hidden by its group does not stop the walk: a child with an empty marker is still drawn. `IsVisible` still hides the whole subtree.
- **D5. Scope.** Everything the entity draws, its shadows and its lights, as with `IsVisible` ([ADR-0256](0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md)). The logic goes on. `IsVisibleInHierarchy` and `OnVisibilityChanged` do not change. An editing view that draws hidden entities draws hidden groups too.
- **D6. `SetVisible { group, visible }`.** `group` or `entity`, not both; an empty text, as the editor leaves in a cleared field, is an absent target. A play holds one hide per group: hiding twice counts once, showing ends it.
- **D7. End.** The hide ends with the play. A normal end on a render clock gives the group back once its last step was drawn; a stop, a failure, a replacement or `World.Clear` at once.

Rejected: attaching the whole root, as a gesture does (an entity the game moves at each image freezes, is then drawn one step late, and jumps when it is detached); writing `IsVisible` on each member and restoring it (a late member is missed, and two sources restore each other's state); a zero opacity (the shadow and the cost of the draw stay); a group left hidden after the play, as an entity is (a stop would leave a world without its scenery).

## Consequences

- Existing files load, play and save as before. An older engine refuses a `SetVisible` with a `group`: its `entity` is missing.
- An entity the game moves at each image keeps its drawn place, during and after the play. While its visibility is attached, one the game changes waits for the next step, then is drawn one step later, as for an entity a gesture moves: almost two steps late at most (67 to 117 ms measured at 15 steps per second). The delay ends with the play.
- A light under the scenery goes off with it, unless an empty marker takes it out of the group.
- A game that wants a group hidden after a play, or across two plays, holds its own hide.
- The editor picks entities, draws their icons and lists them from `IsVisible` and `IsVisibleInHierarchy`: it does not show there that a group is hidden.
- An interface attached to an entity of the world does not follow the group, as it does not follow `IsVisible`.
- The image, the colour, the blend mode and the place `ShowSprite` gives to a sprite that is already visible still change on the image of the step: a sprite does not keep them by step. Hidden before, it appears with all of them.
- `PlayVideoSprite` and `StartVideoSprite` attach nothing: a film runs on its own time with its sound, so it shows at once.
- A fade is drawn as a staircase at the rate of the clock, as every material value of a body on a clock (ADR-0378). A gesture that attaches the body meanwhile does not disturb it; a placement that cuts the body (ADR-0379) cuts the fade with it.
