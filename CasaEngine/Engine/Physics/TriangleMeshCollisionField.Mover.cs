using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

public sealed partial class TriangleMeshCollisionField : ITriangleFieldMover
{
    /// <summary>Most neighbour steps of a walk towards a point before falling back to the spatial index.</summary>
    public const int MaxLocateSteps = 16;

    public int Locate(in Vector3 worldPosition, int hintTriangle)
        => Locate(CollisionTriangleMesh.Component(worldPosition, Mesh.AxisA), CollisionTriangleMesh.Component(worldPosition, Mesh.AxisB), Mesh.HeightOf(worldPosition), hintTriangle);

    internal int Locate(float a, float b, float height, int hintTriangle)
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
                    // A triangle of a group whose collision is disabled is ignored (ADR-0327): the spatial search decides.
                    if (Mesh.IsGroupDisabled(current, _groupCollisionDisabled))
                    {
                        break;
                    }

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

        // Without a usable hint, floors may be stacked (ADR-0282): the nearest triangle at or below the height, else, under every
        // floor, the lowest index that holds the point. Both skip the groups whose collision is disabled (ADR-0327).
        var ground = Mesh.FindGround(a, b, height, float.PositiveInfinity, _groupCollisionDisabled);
        return ground >= 0 ? ground : Mesh.FindTriangle(a, b, _groupCollisionDisabled);
    }

    /// <summary>Most edges a move may cross.</summary>
    public const int MaxEdgeCrossings = 32;

    /// <summary>Most blocking edges a move may slide along.</summary>
    public const int MaxSlides = 4;

    /// <summary>Most push passes of a mover with a radius.</summary>
    public const int MaxPushIterations = 4;

    /// <summary>Most triangles whose edges a push considers; triangles further away in the walk are ignored.</summary>
    public const int MaxPushTriangles = 32;

    /// <summary>
    /// Whether an actor whose blocking mask is <paramref name="actorMask"/> may enter a triangle from
    /// a neighbour. The triangle a mover starts on never blocks it, so that a mover is never trapped.
    /// </summary>
    public bool CanEnter(int triangle, byte actorMask) => IsWalkableTriangle(triangle, actorMask);

    public TriangleFieldMoveResult Move(in TriangleFieldMoveRequest request)
    {
        var startA = CollisionTriangleMesh.Component(request.Start, Mesh.AxisA);
        var startB = CollisionTriangleMesh.Component(request.Start, Mesh.AxisB);
        var triangle = Locate(startA, startB, Mesh.HeightOf(request.Start), request.StartTriangle);

        if (triangle < 0)
        {
            return new TriangleFieldMoveResult(TriangleFieldMoveStatus.NotOnField, request.Start, -1, 0f, Up, null);
        }

        var a = startA;
        var b = startB;
        var moveA = CollisionTriangleMesh.Component(request.Target, Mesh.AxisA) - a;
        var moveB = CollisionTriangleMesh.Component(request.Target, Mesh.AxisB) - b;
        var tolerance = Mesh.Tolerance;
        var moving = float.IsFinite(moveA) && float.IsFinite(moveB) && moveA * moveA + moveB * moveB > tolerance * tolerance;
        var slid = false;

        if (moving)
        {
            Slide(ref triangle, ref a, ref b, moveA, moveB, request.BlockingMask, out slid);
        }

        var pushed = request.Radius > tolerance && Push(ref triangle, ref a, ref b, request.Radius, request.BlockingMask);
        TriangleFieldMoveStatus status;

        if (!moving)
        {
            status = pushed ? TriangleFieldMoveStatus.Pushed : TriangleFieldMoveStatus.Still;
        }
        else
        {
            var movedA = a - startA;
            var movedB = b - startB;

            if ((slid || pushed) && movedA * movedA + movedB * movedB <= tolerance * tolerance)
            {
                status = TriangleFieldMoveStatus.Blocked;
            }
            else
            {
                status = slid ? TriangleFieldMoveStatus.Slid
                    : pushed ? TriangleFieldMoveStatus.Pushed
                    : TriangleFieldMoveStatus.Moved;
            }
        }

        var result = BuildResult(status, triangle, a, b, Mesh.HeightOf(request.Target));
        RecordMove(triangle, result.Position, request.Radius);
        return result;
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

    // Pushes the centre (a, b) of a circle away from the blocking edges closer than the radius: the
    // edges of the triangles reachable from the current one within the box of the circle, that lead
    // nowhere or to a triangle the actor may not enter. Each push is a slide, so the centre stays
    // on triangles the actor may stand on.
    private bool Push(ref int triangle, ref float a, ref float b, float radius, byte actorMask)
    {
        Span<int> near = stackalloc int[MaxPushTriangles];
        var pushed = false;

        for (var iteration = 0; iteration < MaxPushIterations; iteration++)
        {
            var count = GatherNear(triangle, a, b, radius, actorMask, near);
            var centreA = a;
            var centreB = b;

            for (var i = 0; i < count; i++)
            {
                var current = near[i];
                ref readonly var data = ref Mesh.GetTriangle(current);

                for (var k = 0; k < 3; k++)
                {
                    var neighbour = data.GetNeighbour(k);

                    if (neighbour >= 0 && CanEnter(neighbour, actorMask))
                    {
                        continue;
                    }

                    var from = data.GetVertex(k);
                    var to = data.GetVertex((k + 1) % 3);
                    var fromA = Mesh.VertexA[from];
                    var fromB = Mesh.VertexB[from];
                    var edgeA = Mesh.VertexA[to] - fromA;
                    var edgeB = Mesh.VertexB[to] - fromB;
                    var along = ((centreA - fromA) * edgeA + (centreB - fromB) * edgeB) / (edgeA * edgeA + edgeB * edgeB);
                    along = Math.Clamp(along, 0f, 1f);
                    var awayA = centreA - (fromA + along * edgeA);
                    var awayB = centreB - (fromB + along * edgeB);
                    var distance = MathF.Sqrt(awayA * awayA + awayB * awayB);

                    if (distance >= radius)
                    {
                        continue;
                    }

                    if (distance > Mesh.Tolerance * 1e-2f)
                    {
                        awayA /= distance;
                        awayB /= distance;
                    }
                    else
                    {
                        awayA = Mesh.EdgeNormalA[current * 3 + k];
                        awayB = Mesh.EdgeNormalB[current * 3 + k];
                    }

                    centreA += awayA * (radius - distance);
                    centreB += awayB * (radius - distance);
                }
            }

            var pushA = centreA - a;
            var pushB = centreB - b;

            if (pushA * pushA + pushB * pushB <= Mesh.Tolerance * Mesh.Tolerance * 1e-2f)
            {
                break;
            }

            Slide(ref triangle, ref a, ref b, pushA, pushB, actorMask, out _);
            pushed = true;
        }

        return pushed;
    }

    // Breadth-first walk from the triangle across enterable edges, keeping the triangles whose box
    // overlaps the box of the circle.
    private int GatherNear(int triangle, float a, float b, float radius, byte actorMask, Span<int> near)
    {
        near[0] = triangle;
        var count = 1;

        for (var i = 0; i < count; i++)
        {
            ref readonly var data = ref Mesh.GetTriangle(near[i]);

            for (var k = 0; k < 3; k++)
            {
                var neighbour = data.GetNeighbour(k);

                if (neighbour < 0
                    || count == near.Length
                    || Mesh.MinA[neighbour] > a + radius || Mesh.MaxA[neighbour] < a - radius
                    || Mesh.MinB[neighbour] > b + radius || Mesh.MaxB[neighbour] < b - radius
                    || !CanEnter(neighbour, actorMask)
                    || near[..count].Contains(neighbour))
                {
                    continue;
                }

                near[count++] = neighbour;
            }
        }

        return count;
    }
}
