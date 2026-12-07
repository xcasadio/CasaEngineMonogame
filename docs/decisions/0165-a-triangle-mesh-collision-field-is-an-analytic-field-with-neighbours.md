# ADR-0165: A triangle mesh collision field is an analytic field with neighbours and a stateful move query

- **Status**: Accepted, amended by ADR-0282
- **Date**: 2026-11-26
- **Source**: this chantier: `docs/tasks/triangle-collision-field-tasks.md` (task T0.2; decisions D1, D2, D4, D6, D8 and D9)
- Amended by ADR-0282 on 2026-12-04: a mesh may hold floors one above the other; the ground under a point is the triangle with the smallest drop within the allowed fall (the lowest index on a tie); the field also carries the entry locks and the heading API of the walking mode.

## Context

Facts verified on `main` (`f5a4ea5f`) before the work:

- `ICollisionField` (`CasaEngine/Engine/Physics/ICollisionField.cs`) answers one question, `TrySampleGround`, with a `GroundSample` (height, normal, walkable flag, surface tag). A mask overload exists and its default ignores the mask. A field never creates a physics body (ADR-0006).
- The only field is `HeightGridCollisionField`, a regular grid with an up axis chosen among ±X, ±Y and ±Z.
- The character controller tests the four corners of its footprint against the field, axis by axis, and reads the ground as the highest of the four corners (`CharacterControllerComponent.cs`).
- Nothing in the engine describes a walkable surface made of triangles linked by their edges, where the move of an actor depends on the triangle it stands on, the edges it crosses and the state of those triangles.

## Decision

- Add `TriangleMeshCollisionField` in `CasaEngine/Engine/Physics` (namespace `CasaEngine.Engine.Physics`). It implements `ICollisionField` and a new interface `ITriangleFieldMover`, a **stateful move query**: the caller passes the index of the triangle it stands on and receives the new position and triangle. The character controller uses it through a new move mode; the existing footprint stage stays the default.
- The field stays **analytic**: it is never baked into a physics body (ADR-0006 unchanged).
- Arithmetic is **`float`** with one explicit absolute tolerance, in world units, carried by the mesh (and its file, ADR-0166; default `1e-4`). Every "on the edge", "inside" and "parallel" test of the mesh and of the fields built on it uses it.
- **One surface per horizontal point** in version 1: building a mesh rejects two triangles whose interiors overlap horizontally. A point on a shared edge or vertex belongs to the triangle with the **lowest index**.
- The **up axis** is one of ±X, ±Y, ±Z like `HeightGridCollisionField` (default `Vector3.Up`). Height is the dot product of a position with the up axis, as in the character controller. The two other axes, in X→Y→Z order, form the horizontal plane.
- **Sampling** reports the ground of the triangle under the point whatever its activation state. `IsWalkable` is true when the slope of the triangle is walkable (a setting of the field), the triangle is active, its group is active and, for the mask overload, the triangle is not blocked by the mask.

## Consequences

- A game can describe floors, ramps and several levels side by side as triangles, and get sliding along edges and pushing out of blocking edges without a physics body.
- Stacked surfaces (two floors over the same horizontal point) are not supported in version 1; such a mesh is rejected at build time rather than resolved by guessing.
- The tolerance is part of the behaviour: changing it changes which side of an edge a point lands on.
- The move query is not thread-safe and keeps scratch buffers in the field; one field instance per world.
