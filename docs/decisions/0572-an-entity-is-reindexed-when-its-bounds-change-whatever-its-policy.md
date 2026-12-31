# ADR-0572: An entity is re-indexed when its bounds change, whatever its spatial policy

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/visibility-index/design.md` (D1), approved by the author on 2026-12-31; finding O4 of `docs/audits/octree-visibility-audit.md`

## Context

An entity whose resolved `SpatialPolicy` was `StaticIndex` kept, in the spatial index of its world, the box it had when it entered. An entity whose root is a static model gets that policy by default, in the game and in the editor: moved, it disappeared from the picture when its old box left the view. Seen in the editor on 2026-12-31 with a static model.

Testing the bounds of every entity at every update was measured before the change, on 10 000 motionless entities with three scene components each: a median of 0.15 ms more with a warm cache and 1.7 ms after the cache was emptied, on a shared and noisy machine. The limit fixed beforehand was 0.1 ms.

## Decision

- **The world moves every entity whose bounds change, whatever its `SpatialPolicy`**, in the game and in the editor. Held bounds (ADR-0378) and entities posed in a view (ADR-0412) stay as they are.
- **A list, not a scan.** A scene component whose bounding box becomes marked queues its root entity for its world, once; the world empties the list after the entities are updated. A motionless entity is not visited.
- **Only an entity that a world lists is queued**, for that world: a mark climbs the parents until it meets a listed entity, so a copy of a child entity added to the world is followed on its own, and a copy that no world lists is queued nowhere. A queued entity whose box is not read (not entered yet, held, posed in a view) has its marks cleared, so that a later change queues it again.
- **`SpatialPolicy` stays** in the entity files (`spatial_policy`, both values) and in the runtime API, without `[Obsolete]`, for existing games. It no longer decides anything about the index.
- **The editor does not offer the setting any more**: the `Spatial Policy` row and its value in `Effective runtime policy` are removed. Removing the policy altogether is left for later.

## Consequences

- A moved static object is drawn at its new place with nothing to declare.
- A static object whose box changes often, such as an animated sprite, is moved in the index at each change.
- Code that changes the box of a component must mark it (`MarkBoundingBoxDirty`), as before.
- The policy is still counted by `World.PolicyDiagnostics` and the debug overlay, and `DynamicIndex` with `Static` mobility or a `Never` tick still logs a warning. In the editor, an entity with an explicit source can no longer change the policy part of such a combination.
- `ResolvedEntityPolicies.UsesDynamicSpatialMaintenance`, which nothing read any more (no game code did), is removed: a breaking change for code that built or read that member.
