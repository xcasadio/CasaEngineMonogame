using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>Outcome of <see cref="WalkMeshLocator.TryWalk"/>.</summary>
public readonly struct WalkResult
{
    internal WalkResult(bool arrived, int triangleId, float groundHeight, int wallEdge, int wallSide)
    {
        Arrived = arrived;
        TriangleId = triangleId;
        GroundHeight = groundHeight;
        WallEdge = wallEdge;
        WallSide = wallSide;
    }

    /// <summary>True when the walk reached its target point; false when a wall stopped it.</summary>
    public bool Arrived { get; }

    /// <summary>Id of the triangle that holds the target point when <see cref="Arrived"/>, otherwise of the triangle the walk stopped in.</summary>
    public int TriangleId { get; }

    /// <summary>Height of the plane of <see cref="TriangleId"/> above the target point. 0 when the walk was stopped by a wall.</summary>
    public float GroundHeight { get; }

    /// <summary>When a wall stopped the walk, the edge (0 = v0-v1, 1 = v1-v2, 2 = v2-v0) of <see cref="TriangleId"/> that is the wall; otherwise -1.</summary>
    public int WallEdge { get; }

    /// <summary>
    /// When a wall stopped the walk: +1 when the dot product of the wall edge (in vertex order) and the displacement is at
    /// least 0, -1 otherwise, so a wall exactly perpendicular to the displacement gives +1; otherwise 0.
    /// </summary>
    public int WallSide { get; }
}

/// <summary>
/// Follows a walker over a <see cref="WalkMeshCollisionField"/>, from triangle to neighbor triangle, and holds the entry locks.
/// The field itself stays stateless (ADR-0006); this is the state that goes with it. Only the horizontal coordinates of the
/// points matter; the walk is allocation-free.
/// </summary>
public sealed class WalkMeshLocator
{
    private const int NoNeighbor = -1;

    private readonly WalkMeshCollisionField _field;
    private readonly bool[] _entryLocked;

    internal WalkMeshLocator(WalkMeshCollisionField field)
    {
        _field = field;
        _entryLocked = new bool[field.TriangleCount];
    }

    /// <summary>Locks or unlocks the entry of a triangle. Entering a locked triangle from a neighbor is a wall; leaving it is not.</summary>
    public void SetEntryLocked(int triangleId, bool locked)
    {
        _entryLocked[IndexOf(triangleId)] = locked;
    }

    public bool IsEntryLocked(int triangleId) => _entryLocked[IndexOf(triangleId)];

    /// <summary>
    /// Walks from <paramref name="fromPoint"/>, in the triangle <paramref name="fromTriangleId"/>, to
    /// <paramref name="toPoint"/>, crossing from triangle to neighbor along the way. A point is in a triangle when its three
    /// edge cross products have the sign of the declared winding or are zero (a point on an edge is inside). When the target
    /// is outside the current triangle, the walk leaves through the edge the segment crosses first (the lowest edge on a tie);
    /// an edge without neighbor, or whose neighbor has its entry locked, is a wall.
    /// </summary>
    /// <returns>True when the walk arrived; false when a wall stopped it. Same as <see cref="WalkResult.Arrived"/>.</returns>
    public bool TryWalk(int fromTriangleId, in Vector3 fromPoint, in Vector3 toPoint, out WalkResult result)
    {
        var current = IndexOf(fromTriangleId);
        var triangles = _field.Triangles;
        var axisA = _field.HorizontalAxisA;
        var axisB = _field.HorizontalAxisB;
        var fromA = WalkMeshCollisionField.Component(fromPoint, axisA);
        var fromB = WalkMeshCollisionField.Component(fromPoint, axisB);
        var toA = WalkMeshCollisionField.Component(toPoint, axisA);
        var toB = WalkMeshCollisionField.Component(toPoint, axisB);

        //  The edge just crossed is not tested again in the triangle entered, which rules out going back and forth
        //  across an edge the point lies on within rounding.
        var skippedEdge = -1;
        var exit = -1;
        for (var step = 0; step <= triangles.Length; step++)
        {
            ref readonly var triangle = ref triangles[current];

            exit = -1;
            var exitTime = float.MaxValue;
            for (var edge = 0; edge < 3; edge++)
            {
                if (edge == skippedEdge)
                {
                    continue;
                }

                var toSide = _field.EdgeSide(in triangle, edge, toA, toB);
                if (toSide >= 0f)
                {
                    continue;
                }

                var fromSide = _field.EdgeSide(in triangle, edge, fromA, fromB);
                var time = fromSide > 0f ? fromSide / (fromSide - toSide) : 0f;
                if (time < exitTime)
                {
                    exitTime = time;
                    exit = edge;
                }
            }

            if (exit < 0)
            {
                result = new WalkResult(true, triangle.Id, triangle.HeightAt(toA, toB), -1, 0);
                return true;
            }

            var neighbor = triangle.Neighbor(exit);
            if (neighbor == NoNeighbor || _entryLocked[neighbor])
            {
                break;
            }

            skippedEdge = 0;
            while (triangles[neighbor].Neighbor(skippedEdge) != current)
            {
                skippedEdge++;
            }

            current = neighbor;
        }

        //  A wall, or a walk that did not settle within one visit per triangle (rounding): both stop in the last triangle.
        ref readonly var stop = ref triangles[current];
        var wallEdge = exit < 0 ? 0 : exit;
        var next = wallEdge == 2 ? 0 : wallEdge + 1;
        var edgeA = stop.VertexA(next) - stop.VertexA(wallEdge);
        var edgeB = stop.VertexB(next) - stop.VertexB(wallEdge);
        var dot = edgeA * (toA - fromA) + edgeB * (toB - fromB);
        result = new WalkResult(false, stop.Id, 0f, wallEdge, dot >= 0f ? 1 : -1);
        return false;
    }

    private int IndexOf(int triangleId)
    {
        if (!_field.TryGetTriangleIndex(triangleId, out var index))
        {
            throw new ArgumentException(
                $"Walk mesh '{_field.Asset.Name}' has no triangle with id {triangleId}.", nameof(triangleId));
        }

        return index;
    }
}
