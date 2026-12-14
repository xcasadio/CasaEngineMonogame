using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>
/// Deduces the neighbours of the triangles of a collision mesh from their geometry, for tools and
/// for meshes built in code.
/// </summary>
/// <remarks>
/// Two triangles become neighbours across an edge when the end points of their edges coincide
/// horizontally within the tolerance (whatever the vertex indices) and their heights at both end
/// points differ by at most <c>maxHeightDifference</c>. An edge with more than two such triangles is
/// an error: the neighbour across an edge would be ambiguous. Edges at different heights over the same horizontal
/// line (stacked floors, ADR-0282) are not neighbours.
/// </remarks>
public static class CollisionTriangleMeshNeighbours
{
    /// <summary>Returns a copy of <paramref name="triangles"/> with the neighbours computed; the given neighbours are ignored.</summary>
    /// <param name="maxHeightDifference">Largest height difference at an end point between two linked edges; negative means <paramref name="tolerance"/>.</param>
    public static CollisionMeshTriangle[] Compute(
        IReadOnlyList<Vector3> vertices,
        IReadOnlyList<CollisionMeshTriangle> triangles,
        Vector3? up = null,
        float tolerance = CollisionTriangleMesh.DefaultTolerance,
        float maxHeightDifference = -1f)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(triangles);

        var upAxis = CollisionTriangleMesh.AxisIndexOf(up ?? Vector3.Up);
        var upValue = up ?? Vector3.Up;
        var axisA = upAxis == 0 ? 1 : 0;
        var axisB = upAxis == 2 ? 1 : 2;
        var heightLimit = maxHeightDifference < 0f ? tolerance : maxHeightDifference;

        var weld = WeldHorizontally(vertices, axisA, axisB, tolerance);
        var edges = new Dictionary<(int, int), List<int>>();

        for (var t = 0; t < triangles.Count; t++)
        {
            var triangle = triangles[t];

            for (var k = 0; k < 3; k++)
            {
                var from = triangle.GetVertex(k);
                var to = triangle.GetVertex((k + 1) % 3);

                if (from < 0 || from >= vertices.Count || to < 0 || to >= vertices.Count)
                {
                    throw new ArgumentException($"Triangle {t} refers to a vertex out of [0, {vertices.Count}).", nameof(triangles));
                }

                var key = weld[from] < weld[to] ? (weld[from], weld[to]) : (weld[to], weld[from]);

                if (!edges.TryGetValue(key, out var list))
                {
                    list = new List<int>(2);
                    edges.Add(key, list);
                }

                list.Add(t * 3 + k);
            }
        }

        var neighbours = new int[triangles.Count * 3];
        Array.Fill(neighbours, CollisionMeshTriangle.NoNeighbour);

        foreach (var slots in edges.Values)
        {
            for (var i = 0; i < slots.Count; i++)
            {
                for (var j = i + 1; j < slots.Count; j++)
                {
                    if (!HeightsMatch(vertices, triangles, slots[i], slots[j], weld, upValue, heightLimit))
                    {
                        continue;
                    }

                    if (neighbours[slots[i]] != CollisionMeshTriangle.NoNeighbour || neighbours[slots[j]] != CollisionMeshTriangle.NoNeighbour)
                    {
                        throw new ArgumentException(
                            $"An edge is shared by more than two triangles (triangles {SlotTriangles(slots)}): the neighbour across it would be ambiguous.",
                            nameof(triangles));
                    }

                    neighbours[slots[i]] = slots[j] / 3;
                    neighbours[slots[j]] = slots[i] / 3;
                }
            }
        }

        var result = new CollisionMeshTriangle[triangles.Count];

        for (var t = 0; t < result.Length; t++)
        {
            result[t] = triangles[t].WithNeighbours(neighbours[t * 3], neighbours[t * 3 + 1], neighbours[t * 3 + 2]);
        }

        return result;
    }

    private static int[] WeldHorizontally(IReadOnlyList<Vector3> vertices, int axisA, int axisB, float tolerance)
    {
        var count = vertices.Count;
        var order = new int[count];
        var keys = new float[count];
        var weld = new int[count];

        for (var i = 0; i < count; i++)
        {
            order[i] = i;
            keys[i] = CollisionTriangleMesh.Component(vertices[i], axisA);
            weld[i] = -1;
        }

        Array.Sort(keys, order);

        for (var i = 0; i < count; i++)
        {
            var v = order[i];

            if (weld[v] >= 0)
            {
                continue;
            }

            weld[v] = v;
            var b = CollisionTriangleMesh.Component(vertices[v], axisB);

            for (var j = i + 1; j < count && keys[j] - keys[i] <= tolerance; j++)
            {
                var w = order[j];

                if (weld[w] < 0 && MathF.Abs(CollisionTriangleMesh.Component(vertices[w], axisB) - b) <= tolerance)
                {
                    weld[w] = v;
                }
            }
        }

        return weld;
    }

    private static bool HeightsMatch(
        IReadOnlyList<Vector3> vertices,
        IReadOnlyList<CollisionMeshTriangle> triangles,
        int slotP,
        int slotQ,
        int[] weld,
        Vector3 up,
        float heightLimit)
    {
        var p = triangles[slotP / 3];
        var q = triangles[slotQ / 3];
        var p0 = p.GetVertex(slotP % 3);
        var p1 = p.GetVertex((slotP % 3 + 1) % 3);
        var q0 = q.GetVertex(slotQ % 3);
        var q1 = q.GetVertex((slotQ % 3 + 1) % 3);

        if (weld[p0] != weld[q0])
        {
            (q0, q1) = (q1, q0);
        }

        return MathF.Abs(Vector3.Dot(vertices[p0] - vertices[q0], up)) <= heightLimit
            && MathF.Abs(Vector3.Dot(vertices[p1] - vertices[q1], up)) <= heightLimit;
    }

    private static string SlotTriangles(List<int> slots)
    {
        var names = new string[slots.Count];

        for (var i = 0; i < slots.Count; i++)
        {
            names[i] = (slots[i] / 3).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return string.Join(", ", names);
    }
}
