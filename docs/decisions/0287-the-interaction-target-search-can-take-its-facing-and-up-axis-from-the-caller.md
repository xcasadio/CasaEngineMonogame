# ADR-0287: The interaction target search can take its facing and up axis from the caller

- **Status**: Proposed
- **Date**: 2026-12-02
- **Source**: this chantier: `docs/tasks/ground-regions-and-interaction-facing-tasks.md` (decision D5, taken by the agent under the author's autonomous-mode approval of 2026-12-02), branch `chantier/field-regions-interaction`. Follows ADR-0269 (`SolidRegistry.TryFindInteractionTarget`).

## Context

- `SolidRegistry.TryFindInteractionTarget(entity, range, coneHalfAngle, maxVerticalGap, out target)` (ADR-0269) returns false unless the world has a walk mesh and the entity a character controller: it reads the heading in `CharacterControllerComponent.CurrentHeading`, the axes and the sense of the heading in the walk mesh.
- In a world whose ground is a field of triangles, or has no field, the controller does not write `CurrentHeading` and the game orients the root of its characters itself. The same search (interactive solids, cone, reach, vertical window) is needed there, with an orientation the game knows.

## Decision

- **A new overload**: `TryFindInteractionTarget(Entity entity, Vector3 facing, Vector3 up, float range, float coneHalfAngle, float maxVerticalGap, out Entity target)`.
  - `facing` is a direction in world coordinates, projected on the horizontal plane (the plane perpendicular to `up`) and normalized; when nothing is left (zero vector, or parallel to `up`), the result is false. `up` is finite and not zero and is normalized by the method. A non-finite `facing` or `up` is an `ArgumentOutOfRangeException`, like the other parameters out of their range.
  - The rules are those of the existing overload: candidates are the solids with `IsInteractive` (solid or not, the entity itself excluded); the horizontal distance is under `range` plus the radius of the entity, bound excluded; the vertical gap, measured along `up`, is at most `maxVerticalGap`, bound included; the score is the cosine of the angle to the facing, inside the cone; a candidate exactly on the entity counts as straight ahead; a tie goes to the first in the registry order. No allocation.
  - **No collision field and no character controller are required**; the entity needs a root. The radius of the entity is that of its `SolidCylinderComponent`, else that of its controller, else 0.
- **One core for both.** The existing overload keeps exactly its behaviour: it still returns false without a controller, a root or a walk mesh, and takes its heading from `CurrentHeading` and `WalkMeshCollisionField.GetHeadingDirection`. Both feed the same search, written with a frame of three unit vectors (two horizontal axes and the up axis) and a facing expressed in the first two. For the walk mesh the frame is its three axes, so the products by the unit axes give the same values as reading the components: the results do not change (the existing tests are unchanged and pass).

## Consequences

- A game on a field of triangles, or on no field, asks "who is in front of me" with the orientation it keeps itself, and answers its action button with the result; the engine reads no input.
- The sense of a heading angle belongs to the caller: the new overload takes a direction, not an angle, so it has no winding convention.
- A facing that is nearly parallel to `up` is read as a horizontal direction as soon as its projection is not negligible (squared length of the projection of the unit facing above 1e-12); the caller who looks straight up or down gets no target.
- The status stays Proposed until the author has tried it.
