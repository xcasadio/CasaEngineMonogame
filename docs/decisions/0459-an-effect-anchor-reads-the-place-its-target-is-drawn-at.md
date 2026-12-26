# ADR-0459: An effect anchor reads the place its target is drawn at

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: the limit found while fixing the culling of the effect elements (branch `fix/effect-mesh-culling`); fix requested by the author on 2026-12-24. Amends [ADR-0351](0351-visual-effect-assets.md), P6.

## Context

- An anchor of an effect on the root of an entity, without `inherit_bone_rotation` or `offset_in_bone_space`, read the position a sound has. A sound leaves out the scale of the parent entities ([ADR-0432](0432-world-pose-follows-the-matrices.md)).
- An anchor can name a child entity (`child_path`). Under a scaled parent, the element was not where the child is drawn. With a bone, or with one of the two options, it was: those read `WorldMatrixWithScale` ([ADR-0385](0385-effect-anchors-root-axes-and-bone-walks.md)).

## Decision

- The anchor of an effect on the root of an entity reads the translation of `WorldMatrixWithScale`, where the entity is drawn: `CutsceneActionCoroutineFactory.TryGetDrawnSourcePosition`. This holds for `target`, `child_path` and `targets`, and for both anchors of a path.
- It is read at the step, on the logic state, as before. On a render clock the element is then drawn between its steps with its target ([ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)).
- Sounds do not change: they keep the position without the scale of the parents.
- **ADR-0351, P6** changes for this read: the anchor of an effect keeps the fields and the rules of the anchor of a camera shot, but no longer its read of a root.
- **ADR-0355 and ADR-0347** keep their behaviour. A camera shot and a followed camera track only resolve entities the world lists, by name or by role. Such an entity has no parent ([ADR-0076](0076-an-entity-lives-in-a-world-list-or-under-a-parent-never-both.md)), so the two positions are equal. If a camera can aim at a child entity one day, it must read the drawn position.

## Consequences

- Without a scaled parent, the place of an element does not change, to the bit.
- An effect whose offset made up for the missing scale of a parent is drawn elsewhere. No file is converted.
- The offset of the anchor stays in metres of the world: the scale of the parents does not stretch it. The element keeps its own scale.
