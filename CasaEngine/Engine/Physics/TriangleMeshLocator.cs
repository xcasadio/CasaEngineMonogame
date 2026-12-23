using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>Outcome of <see cref="TriangleMeshLocator.TryWalk"/>.</summary>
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

    /// <summary>Id (index) of the triangle that holds the target point when <see cref="Arrived"/>, otherwise of the triangle the walk stopped in.</summary>
    public int TriangleId { get; }

    /// <summary>Height, along the up axis, of the plane of <see cref="TriangleId"/> above the target point. 0 when the walk was stopped by a wall.</summary>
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
/// Follows a walker over a <see cref="TriangleMeshCollisionField"/>, from triangle to neighbour triangle, and holds the entry
/// locks of the triangles (ADR-0282). The entry lock is read by the walk of this class only, which the character controller uses
/// in its heading mode; the walk also stops at a triangle whose group has its collision disabled (ADR-0327). The activation, the
/// groups and the masks of the field are read by the glide of the field
/// (<see cref="ITriangleFieldMover"/>) and by the walkable flag of a ground sample. Only the horizontal coordinates of the
/// points matter; the walk is allocation-free.
/// </summary>
public sealed class TriangleMeshLocator
{
    private readonly TriangleMeshCollisionField _field;
    private readonly bool[] _entryLocked;

    internal TriangleMeshLocator(TriangleMeshCollisionField field)
    {
        _field = field;
        _entryLocked = new bool[field.Mesh.TriangleCount];
    }

    /// <summary>Locks or unlocks the entry of a triangle. Entering a locked triangle from a neighbour is a wall; leaving it is not.</summary>
    public void SetEntryLocked(int triangle, bool locked)
    {
        CheckTriangle(triangle);
        _entryLocked[triangle] = locked;
    }

    public bool IsEntryLocked(int triangle)
    {
        CheckTriangle(triangle);
        return _entryLocked[triangle];
    }

    internal void ClearEntryLocks() => Array.Clear(_entryLocked);

    internal bool[] CopyEntryLocks() => (bool[])_entryLocked.Clone();

    internal void SetEntryLocks(bool[] locks) => Array.Copy(locks, _entryLocked, _entryLocked.Length);

    /// <summary>
    /// Walks from <paramref name="fromPoint"/>, in the triangle <paramref name="fromTriangle"/>, to
    /// <paramref name="toPoint"/>, crossing from triangle to neighbour along the way. A point is in a triangle when its three
    /// edge cross products have the sign of the winding of the triangle or are zero (a point on an edge is inside). When the target
    /// is outside the current triangle, the walk leaves through the edge the segment crosses first (the lowest edge on a tie);
    /// an edge without neighbour, or whose neighbour has its entry locked or belongs to a group whose collision is disabled
    /// (<see cref="TriangleMeshCollisionField.SetGroupCollisionEnabled"/>), is a wall.
    /// </summary>
    /// <returns>True when the walk arrived; false when a wall stopped it. Same as <see cref="WalkResult.Arrived"/>.</returns>
    public bool TryWalk(int fromTriangle, in Vector3 fromPoint, in Vector3 toPoint, out WalkResult result)
    {
        CheckTriangle(fromTriangle);
        var mesh = _field.Mesh;
        var current = fromTriangle;
        var fromA = CollisionTriangleMesh.Component(fromPoint, mesh.AxisA);
        var fromB = CollisionTriangleMesh.Component(fromPoint, mesh.AxisB);
        var toA = CollisionTriangleMesh.Component(toPoint, mesh.AxisA);
        var toB = CollisionTriangleMesh.Component(toPoint, mesh.AxisB);

        // The edge just crossed is not tested again in the triangle entered, which rules out going back and forth
        // across an edge the point lies on within rounding.
        var skippedEdge = -1;
        var exit = -1;
        for (var step = 0; step <= mesh.TriangleCount; step++)
        {
            exit = -1;
            var exitTime = float.MaxValue;
            for (var edge = 0; edge < 3; edge++)
            {
                if (edge == skippedEdge)
                {
                    continue;
                }

                var toSide = EdgeSide(mesh, current, edge, toA, toB);
                if (toSide >= 0f)
                {
                    continue;
                }

                var fromSide = EdgeSide(mesh, current, edge, fromA, fromB);
                var time = fromSide > 0f ? fromSide / (fromSide - toSide) : 0f;
                if (time < exitTime)
                {
                    exitTime = time;
                    exit = edge;
                }
            }

            if (exit < 0)
            {
                result = new WalkResult(true, current, mesh.GetHeight(current, toA, toB), -1, 0);
                return true;
            }

            var neighbour = mesh.GetTriangle(current).GetNeighbour(exit);
            if (neighbour == CollisionMeshTriangle.NoNeighbour || _entryLocked[neighbour]
                || mesh.IsGroupDisabled(neighbour, _field.GroupCollisionDisabled))
            {
                break;
            }

            skippedEdge = 0;
            while (mesh.GetTriangle(neighbour).GetNeighbour(skippedEdge) != current)
            {
                skippedEdge++;
            }

            current = neighbour;
        }

        // A wall, or a walk that did not settle within one visit per triangle (rounding): both stop in the last triangle.
        ref readonly var stop = ref mesh.GetTriangle(current);
        var wallEdge = exit < 0 ? 0 : exit;
        var from = stop.GetVertex(wallEdge);
        var to = stop.GetVertex(wallEdge == 2 ? 0 : wallEdge + 1);
        var edgeA = mesh.VertexA[to] - mesh.VertexA[from];
        var edgeB = mesh.VertexB[to] - mesh.VertexB[from];
        var dot = edgeA * (toA - fromA) + edgeB * (toB - fromB);
        result = new WalkResult(false, current, 0f, wallEdge, dot >= 0f ? 1 : -1);
        return false;
    }

    /// <summary>
    /// Side of the horizontal point (<paramref name="a"/>, <paramref name="b"/>) relative to the edge <paramref name="edge"/>
    /// of the triangle: positive inside (the side of the winding of the triangle), zero on the edge, negative outside.
    /// </summary>
    private static float EdgeSide(CollisionTriangleMesh mesh, int triangle, int edge, float a, float b)
    {
        ref readonly var data = ref mesh.GetTriangle(triangle);
        var from = data.GetVertex(edge);
        var to = data.GetVertex(edge == 2 ? 0 : edge + 1);
        var fromA = mesh.VertexA[from];
        var fromB = mesh.VertexB[from];
        var cross = (mesh.VertexA[to] - fromA) * (b - fromB) - (mesh.VertexB[to] - fromB) * (a - fromA);
        return cross * mesh.Orientation[triangle];
    }

    private void CheckTriangle(int triangle)
    {
        if ((uint)triangle >= (uint)_entryLocked.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(triangle), triangle, "No such triangle in the field.");
        }
    }
}
