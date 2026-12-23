# ADR-0332: Fallback triangles choose their fallback edges, and the nearest floor query may break ties by triangle order

- **Status**: Proposed
- **Date**: 2026-12-22
- **Source**: this chantier: `docs/tasks/animated-uv-nearest-floor-depth-offset-launch-args-tasks.md` (decisions D26 and D27, addition A4 of the author on 2026-12-22, choice of how the edge mask is provided delegated to the agent with a preference for an additive change without format change), branch `chantier/animated-uv-nearest-floor-depth-offset-launch-args`. Complements ADR-0326 and ADR-0328.

## Context

- ADR-0328 gives a triangle of a `TriangleMeshCollisionField` a runtime fallback flag (`SetTriangleFallback`, `MarkFallbackTrianglesFromFlags`). In the nearest floor query (`TrySampleNearestGround`, ADR-0326), a fallback triangle touched on its edge, that is when the smallest of its three signed horizontal edge distances is at most `Tolerance`, is returned only when no other candidate exists.
- Every edge counts. A filler triangle often has one edge that meets the real floor (where it must lose) and other edges on the open border (where nothing else holds the point, so the rule changes nothing) or along another filler (where the author of the data wants a plain contest).
- Edge `k` of a triangle goes from vertex `k` to vertex `(k + 1) mod 3` (`CollisionTriangleMesh`, edge slots `3 x triangle + k`): edge 0 is v0-v1, edge 1 is v1-v2, edge 2 is v2-v0.
- ADR-0326 breaks a tie of `|delta|` by the triangle below, then the lowest index. Some data relies instead on the order of the triangles: the first ordinary triangle wins a tie, and among fallback triangles alone, the last one wins.
- The `.collisionMesh` format gives each triangle 32 free flag bits to which the engine gives no meaning, and version 2 has one reserved byte per triangle, written as 0 (`CollisionTriangleMeshFormat`).

## Decision

- **D26, fallback edges.** Each triangle of a field has a mask of the edges that count as its fallback edge, the flags enum `CollisionTriangleEdges` (`Edge0` = 1 for v0-v1, `Edge1` = 2 for v1-v2, `Edge2` = 4 for v2-v0, `All` = 7, `None` = 0). A fallback triangle is touched on its edge when the point is within `Tolerance` of an edge whose bit is set: with the point already held by the triangle (every edge distance at least `-Tolerance`), when the distance to one such edge is at most `Tolerance`. Otherwise, inside or near an edge without its bit, it is an ordinary candidate. The mask defaults to `All`, which gives exactly the rule of ADR-0328 (the smallest of the three distances at most `Tolerance`). `None` makes the fallback flag without effect.
- **The mask is runtime state of the field, like the fallback flag; the format does not change.**
  - `TriangleMeshCollisionField.SetTriangleFallbackEdges(int triangle, CollisionTriangleEdges edges)` and `GetTriangleFallbackEdges(int triangle)`; a value with bits outside `All` is refused. Setting the mask does not change the fallback flag, and the reverse.
  - `MarkFallbackTrianglesFromFlags(uint flagMask, uint edge0FlagMask, uint edge1FlagMask, uint edge2FlagMask)`: every triangle whose free flags share a bit with `flagMask` becomes a fallback, and its mask is rebuilt from its flags, edge `k` being set when the flags share a bit with the mask of edge `k`. The other triangles keep their state. The existing `MarkFallbackTrianglesFromFlags(uint flagMask)` does not change the masks.
  - The mask is copied by `CaptureState` (`TriangleMeshCollisionFieldState.GetTriangleFallbackEdges`), restored by `RestoreState`, and set back to `All` by `ResetState`.
- **D27, tie-break by triangle order.** `TriangleMeshCollisionField.NearestGroundTieBreak`, of the enum `NearestGroundTieBreak`: `BelowThenLowestIndex` (default, the rule of ADR-0326) or `TriangleOrder`. With `TriangleOrder`, the smallest `|delta|` still wins; at an equal `|delta|`, among ordinary candidates the first triangle in the order of the mesh (the lowest index) wins, whether it is above or below; when only fallback triangles touched on their fallback edge remain, the last one in that order (the highest index) wins. It is a setting of the field, not part of its dynamic state: `CaptureState`, `RestoreState` and `ResetState` do not touch it. An undefined value is refused.
- Both additions concern the nearest floor query only: `FindGround`, `TrySampleGround` and the locate do not change.

Rejected options:

- **Edge bits in a version 3 of the format** (the reserved byte of version 2): a converter, a second reader, new golden tests, and a meaning frozen in the format for a rule of one query, while the free flags already carry such bits for a game that has them (one call at load time, as for ADR-0328).
- **Fixed bits of the free flags**: every existing file would change meaning.
- **Setting the mask in `SetTriangleFallback`**: it would change the meaning of an existing call.
- **The tie-break as an argument of `TrySampleNearestGround`**: the character controller calls the query itself (ADR-0326, `FieldGroundSelection`); a setting of the field reaches it without a new controller option.

## Consequences

- A game marks a filler so that it yields only along the edge that meets the real floor, and keeps a plain contest elsewhere.
- Data that relies on the order of its triangles gets the same choice at equal distances, without reordering the mesh.
- The mask and the setting are not saved with the world: a game that rebuilds the field sets them again, as it does the fallback flags.
