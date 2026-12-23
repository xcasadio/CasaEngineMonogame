# ADR-0328: Fallback triangles lose the nearest floor query on their edge

- **Status**: Proposed
- **Date**: 2026-12-21
- **Source**: this chantier: `docs/tasks/animated-uv-nearest-floor-depth-offset-launch-args-tasks.md` (decisions D24 and D25, addition A3 of the author, choice of the format delegated to the agent), branch `chantier/animated-uv-nearest-floor-depth-offset-launch-args`. Complements ADR-0326.

## Context

- A stacked collision mesh may carry thin triangles whose only role is to catch a point that no other floor holds, for example a skirt around a balcony or a filler along a seam. When such a triangle touches a point on its edge, within the tolerance, while a real floor also holds the point, the nearest floor query (ADR-0326) may pick it because its plane is closer, and a character snaps onto the filler.
- Each triangle of a `.collisionMesh` carries free flags (`CollisionMeshTriangle.Flags`) to which "the engine gives no meaning", and version 2 has one reserved byte per triangle, written as 0 (`CollisionTriangleMeshFormat`).
- `ContainsHorizontal` keeps a point when its three signed distances to the edge lines of the triangle (`EdgeDistance`, positive inside) are at least `-Tolerance`.

## Decision

- **D24, a runtime property, no format change.** The field keeps a fallback flag per triangle, false by default, set by `TriangleMeshCollisionField.SetTriangleFallback(int triangle, bool fallback)` and read by `IsTriangleFallback(int triangle)`. `MarkFallbackTrianglesFromFlags(uint flagMask)` marks every triangle whose free flags share a bit with a mask the game chooses; it does not clear the others. The flag is copied by `CaptureState` (`TriangleMeshCollisionFieldState.IsTriangleFallback`), restored by `RestoreState` and cleared by `ResetState`, like the masks.
- **D25, touched on its edge.** For a horizontal point and a triangle, let `e` be the smallest of the three signed edge distances. The triangle holds the point when `e >= -Tolerance` (the current test). It is touched on its edge when `-Tolerance <= e <= Tolerance`, and touched inside when `e > Tolerance`.
- **Rule of `FindNearestGround`.** Among the candidates (containment, vertical bounds, group not disabled by ADR-0327), a fallback triangle touched on its edge is kept only when no other candidate exists; otherwise the choice of ADR-0326 is made among the others only. A fallback triangle touched inside is an ordinary candidate. With no fallback triangle, the result is the one of before.
- The rule concerns the nearest floor query only: `FindGround`, `TrySampleGround` and the locate do not change.
- **Debug view.** `DrawDebug` draws a star from the centre of a fallback triangle to its corners, in `FallbackTriangleColor`.

Rejected options:

- **A priority byte in a version 3 of the format**, in the reserved byte of version 2: it would freeze in the format a rule of one query, need a converter, a second reader and new golden tests, and still have to read versions 1 and 2.
- **Give a meaning to a fixed bit of the free flags**: every existing file would change meaning.
- **Apply the rule to `FindGround`**: it would change `TrySampleGround` and its existing callers.

## Consequences

- A game that already has a fallback bit in its flags gives it to the engine in one call at load time; another game sets the flag per triangle.
- The fallback flag is runtime state: a game that rebuilds the field marks the triangles again.
- A fallback triangle still wins inside its area, and alone on its edge, so a point at a seam is never left without ground because of the rule.
