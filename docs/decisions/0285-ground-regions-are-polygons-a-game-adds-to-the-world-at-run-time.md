# ADR-0285: Ground regions are polygons a game adds to the world at run time

- **Status**: Proposed
- **Date**: 2026-12-02
- **Source**: this chantier: `docs/tasks/ground-regions-and-interaction-facing-tasks.md` (decisions D1, D2, D3 and D7, taken by the agent under the author's autonomous-mode approval of 2026-12-02), branch `chantier/field-regions-interaction`. Follows ADR-0249 and ADR-0252 (`World.SegmentTriggers`, the model of a world-owned, run-time, non-serialized registry).

## Context

- A world whose ground is a field of triangles (`TriangleMeshCollisionField`, ADR-0165 to ADR-0168) has no way to say that a place of the ground is special, nor to ask whether a character stands in such a place. The trigger segments (ADR-0252) exist only for a walk mesh.
- Nothing in the engine is a region, a zone or a point-in-polygon test (checked in `CasaEngine/*.cs`; the audio loop regions and the layout zone are unrelated).
- What a region means (a door, a talk spot, a battle trigger) belongs to the game; the engine reads no input.

## Decision

- **Run-time API, no asset.** `World.GroundRegions` (`GroundRegionSystem`) holds the regions and is filled by the game with `Add`, `Remove`, `SetActive`, `Clear` and `TryGet`, like `World.SegmentTriggers`. No asset format and no section of the world file is added. It is not serialized and works with any collision field, or none. `World.Clear` empties it; `World.ClearEntities` leaves it (D7).
- **A region** (`GroundRegion`) has a unique integer id, three vertices or more in world coordinates (copied), an up axis and an active flag. The up axis is any finite non-zero vector; it is normalized. The vertices and the axis do not change after the region is added.
- **Membership.** A point is inside when its projection on the plane perpendicular to the up axis is inside the projection of the polygon; the height along the axis is ignored. The polygon is expected to be simple, convex or not; a polygon that crosses itself is read with the even-odd rule and is not rejected. **The border counts as inside**: a point within 1e-5 (in the plane, in world units) of an edge, a vertex included, is inside. The test is `GroundRegionSystem.Contains(region, point)` (static, ignores the active flag). The projection basis is built once when the region is added, so a test allocates nothing.
- **Query.** `TryFindFirstContaining(position, out region)` returns the first active region, **in the order of addition**, that contains the position. The order is the order of the list; a removed region that is added again goes to the end. A game that wants an action button on a region calls this query itself: the engine reads no input (D3).
- **Duplicate ids are refused** (`ArgumentException`); fewer than three vertices, a non-finite coordinate or a zero or non-finite axis give `ArgumentOutOfRangeException`.

## Consequences

- A world with a field of triangles, a walk mesh or no field can use regions. The events for walking characters are the subject of ADR-0286.
- With one pass over the regions and a pass over each polygon, the cost is linear in the number of vertices of the regions: meant for the few dozens of regions of a field.
- The 1e-5 tolerance is below the precision of a `float` far from the origin; a point exactly on an edge of a region placed at large coordinates is inside only when the rounding allows it. Games that need a margin enlarge the polygon.
- A polygon that is not simple has no promised meaning beyond the even-odd rule.
- Editing regions in the editor, an asset format for them and the interaction of regions with the collision field are out of scope; the status stays Proposed until the author has tried it.
