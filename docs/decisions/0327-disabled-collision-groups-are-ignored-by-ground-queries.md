# ADR-0327: A disabled collision group of a triangle field is ignored by its ground queries

- **Status**: Proposed
- **Date**: 2026-12-21
- **Source**: this chantier: `docs/tasks/animated-uv-nearest-floor-depth-offset-launch-args-tasks.md` (decisions D22 and D23, addition A2 of the author, answer O15 of 2026-12-21), branch `chantier/animated-uv-nearest-floor-depth-offset-launch-args`. Complements ADR-0282 and ADR-0326.

## Context

- Each triangle of a `.collisionMesh` (versions 1 and 2) has a group (`CollisionMeshTriangle.Group`). `TriangleMeshCollisionField` already has `SetGroupActive` and `SetTriangleActive`, but an inactive triangle is still found by the ground queries: it is reported as ground that is not walkable and may not be entered. A character stands on an inactive balcony as on a blocked floor; it never sees the floor under it.
- A game needs to switch off a part of the field, for example a bridge that collapses or a balcony that is not reachable yet, so that the floor under it becomes the ground, as a disabled collider does in other engines (official documentation read on 2026-12-21):
  - Unity: "Enabled Colliders will collide with other Colliders, disabled Colliders won't." (`Collider.enabled`, <https://docs.unity.com/en-us/engine/current/script-reference/unityengine/collider/enabled>, redirected from `docs.unity3d.com/ScriptReference/Collider-enabled.html`).
  - Godot: "A disabled collision shape has no effect in the world." (`CollisionShape3D.disabled`, <https://docs.godotengine.org/en/stable/classes/class_collisionshape3d.html>).
- The mesh is shared by the fields that use it and holds no state (ADR-0165); the dynamic state of a field is captured and restored by `CaptureState` and `RestoreState`, and cleared by `ResetState` (ADR-0167).
- The author chose, on 2026-12-21 (O15), a new state per group, distinct from the activation, and no control per triangle.

## Decision

- **A new collision state per group.** `TriangleMeshCollisionField.SetGroupCollisionEnabled(int group, bool enabled)`, `IsGroupCollisionEnabled(int group)` and `IsTriangleCollisionEnabled(int triangle)` (the state of the group of the triangle). Every group starts enabled. `SetGroupActive` and `SetTriangleActive` keep their meaning.
- **Ignored by every ground query of the field.** A triangle whose group is disabled is skipped, as if absent, by `TrySampleGround` (both overloads), `TrySampleNearestGround`, the locate of `Locate` and `Move` (a hint that ends on such a triangle falls back to the spatial search, which skips it too), and it may not be entered: `IsWalkableTriangle` and `CanEnter` are false for it, and the walk of `TriangleMeshLocator.TryWalk` treats the edge towards it as a wall. A floor of a disabled group therefore lets the floor below it show through.
- **Filter passed to the mesh.** The field gives the mesh its array of disabled groups; the mesh keeps no state and the queries stay allocation-free. When no group is disabled the results are the ones of before, bit for bit.
- **State.** The collision state of the groups is copied by `CaptureState` (`TriangleMeshCollisionFieldState.IsGroupCollisionEnabled`), restored by `RestoreState` and put back to enabled by `ResetState`.
- **Debug view.** `DrawDebug` crosses a triangle of a disabled group with `CollisionDisabledTriangleColor`; its edges are drawn as walls.
- **D23, no format change.** The group already exists per triangle in versions 1 and 2 of the format.

Rejected options:

- **Change the meaning of `SetGroupActive`** (O15, option b): it would change a documented public behaviour (ADR-0282) and its tests.
- **A collision state per triangle**: not asked for (O15); a game that needs it gives the triangle a group of its own.
- **Keep the state in the mesh**: the mesh is shared by several fields.

## Consequences

- A game switches a floor, a bridge or a balcony on and off without rebuilding the mesh, and a character under it walks on the floor below.
- A character that stands on a triangle when its group is disabled loses that ground at its next probe; in the heading walk, it keeps its current triangle until it leaves it, since leaving is never blocked.
- Two states now act on a group: the activation (found, not walkable) and the collision state (not found). The documentation of the field states both.
