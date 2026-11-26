using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

public sealed partial class TriangleMeshCollisionField : ITriangleFieldMover
{
    /// <summary>Most neighbour steps of a walk towards a point before falling back to the spatial index.</summary>
    public const int MaxLocateSteps = 16;

    public int Locate(in Vector3 worldPosition, int hintTriangle)
        => Locate(CollisionTriangleMesh.Component(worldPosition, Mesh.AxisA), CollisionTriangleMesh.Component(worldPosition, Mesh.AxisB), hintTriangle);

    internal int Locate(float a, float b, int hintTriangle)
    {
        if (!float.IsFinite(a) || !float.IsFinite(b))
        {
            return -1;
        }

        if (hintTriangle >= 0 && hintTriangle < Mesh.TriangleCount)
        {
            var current = hintTriangle;

            // Walk across the edge the point is furthest outside of; geometric only, whatever the
            // state of the triangles crossed.
            for (var step = 0; step <= MaxLocateSteps; step++)
            {
                var slot = current * 3;
                var worstEdge = -1;
                var worstDistance = -Mesh.Tolerance;

                for (var k = 0; k < 3; k++)
                {
                    var distance = Mesh.EdgeDistance(slot + k, a, b);

                    if (distance < worstDistance)
                    {
                        worstDistance = distance;
                        worstEdge = k;
                    }
                }

                if (worstEdge < 0)
                {
                    return current;
                }

                var next = Mesh.GetTriangle(current).GetNeighbour(worstEdge);

                if (next < 0)
                {
                    break;
                }

                current = next;
            }
        }

        return Mesh.FindTriangle(a, b);
    }

    /// <summary>Most edges a move may cross.</summary>
    public const int MaxEdgeCrossings = 32;

    /// <summary>Most blocking edges a move may slide along.</summary>
    public const int MaxSlides = 4;

    /// <summary>
    /// Whether an actor whose blocking mask is <paramref name="actorMask"/> may enter a triangle from
    /// a neighbour. The triangle a mover starts on never blocks it, so that a mover is never trapped.
    /// </summary>
    public bool CanEnter(int triangle, byte actorMask) => IsWalkableTriangle(triangle, actorMask);

    public TriangleFieldMoveResult Move(in TriangleFieldMoveRequest request)
    {
        var startA = CollisionTriangleMesh.Component(request.Start, Mesh.AxisA);
        var startB = CollisionTriangleMesh.Component(request.Start, Mesh.AxisB);
        var triangle = Locate(startA, startB, request.StartTriangle);

        if (triangle < 0)
        {
            return new TriangleFieldMoveResult(TriangleFieldMoveStatus.NotOnField, request.Start, -1, 0f, Up, null);
        }

        var a = startA;
        var b = startB;
        var moveA = CollisionTriangleMesh.Component(request.Target, Mesh.AxisA) - a;
        var moveB = CollisionTriangleMesh.Component(request.Target, Mesh.AxisB) - b;
        var tolerance = Mesh.Tolerance;
        var status = TriangleFieldMoveStatus.Moved;

        if (!float.IsFinite(moveA) || !float.IsFinite(moveB) || moveA * moveA + moveB * moveB <= tolerance * tolerance)
        {
            status = TriangleFieldMoveStatus.Still;
        }
        else
        {
            Slide(ref triangle, ref a, ref b, moveA, moveB, request.BlockingMask, out var slid);

            if (slid)
            {
                var movedA = a - startA;
                var movedB = b - startB;
                status = movedA * movedA + movedB * movedB <= tolerance * tolerance
                    ? TriangleFieldMoveStatus.Blocked
                    : TriangleFieldMoveStatus.Slid;
            }
        }

        return BuildResult(status, triangle, a, b, Mesh.HeightOf(request.Target));
    }

    private TriangleFieldMoveResult BuildResult(TriangleFieldMoveStatus status, int triangle, float a, float b, float height)
    {
        return new TriangleFieldMoveResult(
            status,
            Mesh.ToWorld(a, b, height),
            triangle,
            Mesh.GetHeight(triangle, a, b),
            Mesh.GetNormal(triangle),
            Mesh.GetTriangle(triangle).SurfaceTag);
    }

    // Moves the point (a, b) by (moveA, moveB) inside the triangle, crossing enterable edges and
    // sliding along the others. On return, (a, b) lies in the triangle, within the tolerance.
    private void Slide(ref int triangle, ref float a, ref float b, float moveA, float moveB, byte actorMask, out bool slid)
    {
        slid = false;
        var crossings = 0;
        var slides = 0;

        while (true)
        {
            var length = MathF.Sqrt(moveA * moveA + moveB * moveB);

            if (length <= Mesh.Tolerance * 1e-3f)
            {
                return;
            }

            // A direction this close to parallel to an edge does not leave through it; this keeps a
            // move projected on an edge from hitting that same edge again because of rounding.
            var parallel = -1e-6f * length;
            var slot = triangle * 3;
            var exitEdge = -1;
            var exitFraction = 1f;

            for (var k = 0; k < 3; k++)
            {
                var towards = Mesh.EdgeNormalA[slot + k] * moveA + Mesh.EdgeNormalB[slot + k] * moveB;

                if (towards >= parallel)
                {
                    continue;
                }

                var distance = MathF.Max(0f, Mesh.EdgeDistance(slot + k, a, b));
                var fraction = distance / -towards;

                if (fraction < exitFraction)
                {
                    exitFraction = fraction;
                    exitEdge = k;
                }
            }

            if (exitEdge < 0)
            {
                a += moveA;
                b += moveB;
                return;
            }

            a += moveA * exitFraction;
            b += moveB * exitFraction;
            moveA *= 1f - exitFraction;
            moveB *= 1f - exitFraction;

            var neighbour = Mesh.GetTriangle(triangle).GetNeighbour(exitEdge);

            if (neighbour >= 0 && CanEnter(neighbour, actorMask))
            {
                if (++crossings > MaxEdgeCrossings)
                {
                    slid = true;
                    return;
                }

                triangle = neighbour;
                continue;
            }

            slid = true;

            if (++slides > MaxSlides)
            {
                return;
            }

            // Keeps the part of the rest of the move that runs along the blocking edge.
            var normalA = Mesh.EdgeNormalA[slot + exitEdge];
            var normalB = Mesh.EdgeNormalB[slot + exitEdge];
            var into = normalA * moveA + normalB * moveB;
            moveA -= into * normalA;
            moveB -= into * normalB;
        }
    }
}
