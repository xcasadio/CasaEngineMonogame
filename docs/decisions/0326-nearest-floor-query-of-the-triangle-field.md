# ADR-0326: The triangle field answers the nearest floor above or below a height

- **Status**: Proposed
- **Date**: 2026-12-21
- **Source**: this chantier: `docs/tasks/animated-uv-nearest-floor-depth-offset-launch-args-tasks.md` (decisions D8 to D11, approved by the author on 2026-12-21 with the answers O6 to O8), branch `chantier/animated-uv-nearest-floor-depth-offset-launch-args`. Complements ADR-0282 without replacing it.

## Context

- A `.collisionMesh` of version 2 may stack floors: triangles may overlap horizontally (ADR-0282). `CollisionTriangleMesh.FindGround` (internal) keeps, among the triangles that hold the point horizontally, those where `delta = height - plane` satisfies `-Tolerance <= delta <= maxDropDistance`; the smallest `delta` wins, the lowest index wins a tie. A floor above the point, beyond the tolerance, is never returned. It serves `TriangleMeshCollisionField.TrySampleGround`, whose contract in `ICollisionField` refuses a ground above the point, and `Locate` without a usable hint.
- No public query returns the floor nearest to a height, above or below it.
- In `Footprint` mode, the character controller probes the four corners of its foot from `foot + StepHeight` (horizontal block, `IsHorizontalMoveBlocked`) and from `foot + max(StepHeight, |vertical move|)` (ground placement, `TryUpdateGroundFromField`), and keeps the highest corner. With two floors inside that band, for example a balcony floor less than `StepHeight` above the foot, the rule "at or below the probe" takes the upper floor, which is the nearest to `foot + StepHeight` and not to the foot.
- The debug view of the controller is the `CharacterControllerDebugSnapshot` value (grounded flag, ground normal, slope angle, ground collider, displacements). It does not show the probed ground height or triangle, and the controller draws nothing in the physics debug view. The field draws its edges and, in `TriangleMover` mode only, its last moves (`TriangleMeshCollisionField.DrawDebug`).

## Decision

- **D8, mesh query.** `CollisionTriangleMesh.FindNearestGround(float a, float b, float height, float maxAbove, float maxBelow)`, allocation-free. Among the triangles that hold the point horizontally (the same containment test as `FindGround`), it keeps those where `-maxAbove <= delta <= maxBelow` and returns the one with the smallest `|delta|`. On a tie the triangle below (`delta >= 0`) wins, then the lowest index. `FindGround` and the contract of `TrySampleGround` do not change. The filter of the disabled collision groups (ADR-0327) and the fallback rule (ADR-0328) apply on top.
- **D9, field query.** `TriangleMeshCollisionField.TrySampleNearestGround(in Vector3 worldPosition, float maxAbove, float maxBelow, uint walkabilityMask, out GroundSample sample)` returns a `GroundSample` filled like `TrySampleGround`: height of the plane, normal, walkable flag (slope, activation, mask), surface tag and triangle index. It exists on the triangle field only: `ICollisionField` does not change, and `HeightGridCollisionField` has a single floor.
- **D10, controller option.** A new setting `CharacterControllerSettings.FieldGroundSelection`, serialized as `field_ground_selection` and omitted at its default. Values: `AtOrBelowProbe` (default, the current behaviour, unchanged) and `NearestToFoot`. Only in `Footprint` mode, with `NearestToFoot` and a `TriangleMeshCollisionField`:
  - the ground placement probes each corner with `TrySampleNearestGround` around the foot after the step, with `maxAbove = StepHeight` and no limit below, then keeps the highest corner as today; the current acceptance band of `TryUpdateGroundFromField` still applies to the result;
  - the horizontal block probes each corner around the foot with the same upper bound and no limit below.

  With another field or another mode, the option has no effect and says so once in the log.
- **D11, debug.** The controller does not show the probed ground today, so nothing is added to its debug view. The chosen floor is visible through the ground normal and the position of the character.

Rejected options:

- **Change the rule of `FindGround`**: it would change `TrySampleGround`, its `ICollisionField` contract and every existing caller.
- **Add the query to `ICollisionField`** (O7): the height grid has one floor, and a new interface member would break every implementation outside the engine.
- **Make `NearestToFoot` the default**: existing scenes would change behaviour.

## Consequences

- A game can ask which floor is nearest to a height, for example to place an actor at a known height on a stacked mesh, without relying on the drop rule.
- A character in `Footprint` mode can walk under a low balcony without being lifted onto it, on option.
- The bounds of the query are the caller's: a large `maxAbove` may return a floor far above the point.
- The tie rule (the floor below wins) is fixed by the query and documented; a game that wants the floor above passes `maxBelow = 0`.
