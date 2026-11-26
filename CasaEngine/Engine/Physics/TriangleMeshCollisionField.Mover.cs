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
}
