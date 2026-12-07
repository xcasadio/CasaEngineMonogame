using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>Covers the horizontal spatial index of <see cref="CollisionTriangleMesh"/>.</summary>
public class CollisionTriangleMeshGridTests
{
    /// <summary>
    /// Deterministic mesh: a grid of <paramref name="size"/> x <paramref name="size"/> unit quads on
    /// the XZ plane, interior vertices jittered horizontally, random heights, each quad split in two.
    /// </summary>
    internal static CollisionTriangleMesh CreateJitteredGrid(int size, int seed, float maxHeight = 2f)
    {
        var random = new Random(seed);
        var vertices = new List<Vector3>();

        for (var j = 0; j <= size; j++)
        {
            for (var i = 0; i <= size; i++)
            {
                var interior = i > 0 && j > 0 && i < size && j < size;
                var jitterX = interior ? (float)(random.NextDouble() - 0.5) * 0.5f : 0f;
                var jitterZ = interior ? (float)(random.NextDouble() - 0.5) * 0.5f : 0f;
                vertices.Add(new Vector3(i + jitterX, (float)random.NextDouble() * maxHeight, j + jitterZ));
            }
        }

        var triangles = new List<CollisionMeshTriangle>();

        for (var j = 0; j < size; j++)
        {
            for (var i = 0; i < size; i++)
            {
                var v00 = j * (size + 1) + i;
                var v10 = v00 + 1;
                var v01 = v00 + size + 1;
                var v11 = v01 + 1;
                triangles.Add(new CollisionMeshTriangle(v00, v10, v11, group: (i + j) % 3));
                triangles.Add(new CollisionMeshTriangle(v00, v11, v01, group: (i + j) % 3));
            }
        }

        return new CollisionTriangleMesh(vertices, CollisionTriangleMeshNeighbours.Compute(vertices, triangles));
    }

    private static int BruteForce(CollisionTriangleMesh mesh, float a, float b)
    {
        for (var t = 0; t < mesh.TriangleCount; t++)
        {
            if (mesh.ContainsHorizontal(t, a, b, mesh.Tolerance))
            {
                return t;
            }
        }

        return -1;
    }

    [Fact]
    public void The_index_finds_the_same_triangle_as_a_full_scan()
    {
        var mesh = CreateJitteredGrid(12, seed: 1234);
        var random = new Random(99);

        for (var i = 0; i < 4000; i++)
        {
            var a = (float)(random.NextDouble() * 14.0 - 1.0);
            var b = (float)(random.NextDouble() * 14.0 - 1.0);

            Assert.Equal(BruteForce(mesh, a, b), mesh.FindTriangle(new Vector3(a, 0f, b)));
        }
    }

    [Fact]
    public void Shared_vertices_and_edges_resolve_to_the_lowest_index()
    {
        var mesh = CreateJitteredGrid(4, seed: 7);

        for (var v = 0; v < mesh.VertexCount; v++)
        {
            var position = mesh.GetVertex(v);
            Assert.Equal(BruteForce(mesh, position.X, position.Z), mesh.FindTriangle(position));
        }

        Assert.Equal(0, CollisionTriangleMeshTests.CreateSquare().FindTriangle(new Vector3(0.5f, 0f, 0.5f)));
    }

    /// <summary>Two copies of <see cref="CreateJitteredGrid"/> one above the other (the second 5 units higher), not connected.</summary>
    private static CollisionTriangleMesh CreateStackedGrids(int size, int seed)
    {
        var lower = CreateJitteredGrid(size, seed);
        var vertices = new List<Vector3>();
        var triangles = new List<CollisionMeshTriangle>();

        for (var layer = 0; layer < 2; layer++)
        {
            var vertexOffset = vertices.Count;
            var triangleOffset = triangles.Count;

            for (var v = 0; v < lower.VertexCount; v++)
            {
                vertices.Add(lower.GetVertex(v) + new Vector3(0f, layer * 5f, 0f));
            }

            for (var t = 0; t < lower.TriangleCount; t++)
            {
                ref readonly var source = ref lower.GetTriangle(t);
                triangles.Add(new CollisionMeshTriangle(
                    source.Vertex0 + vertexOffset,
                    source.Vertex1 + vertexOffset,
                    source.Vertex2 + vertexOffset,
                    source.Neighbour0 < 0 ? -1 : source.Neighbour0 + triangleOffset,
                    source.Neighbour1 < 0 ? -1 : source.Neighbour1 + triangleOffset,
                    source.Neighbour2 < 0 ? -1 : source.Neighbour2 + triangleOffset,
                    source.Group));
            }
        }

        return new CollisionTriangleMesh(vertices, triangles);
    }

    [Fact]
    public void The_index_keeps_every_triangle_of_a_cell_and_finds_the_nearest_floor_below_like_a_full_scan()
    {
        var mesh = CreateStackedGrids(8, seed: 21);
        var random = new Random(5);

        for (var i = 0; i < 4000; i++)
        {
            var a = (float)(random.NextDouble() * 10.0 - 1.0);
            var b = (float)(random.NextDouble() * 10.0 - 1.0);
            var height = (float)(random.NextDouble() * 12.0 - 2.0);
            var maxDrop = (float)(random.NextDouble() * 6.0);

            var expected = -1;
            var expectedDelta = 0f;
            for (var t = 0; t < mesh.TriangleCount; t++)
            {
                if (!mesh.ContainsHorizontal(t, a, b, mesh.Tolerance))
                {
                    continue;
                }

                var delta = height - mesh.GetHeight(t, new Vector3(a, 0f, b));
                if (delta >= -mesh.Tolerance && delta <= maxDrop && (expected < 0 || delta < expectedDelta))
                {
                    expected = t;
                    expectedDelta = delta;
                }
            }

            Assert.Equal(expected, mesh.FindGround(a, b, height, maxDrop));
        }
    }

    [Fact]
    public void A_point_outside_the_mesh_finds_nothing()
    {
        var mesh = CollisionTriangleMeshTests.CreateSquare();

        Assert.Equal(-1, mesh.FindTriangle(new Vector3(-0.5f, 0f, 0.5f)));
        Assert.Equal(-1, mesh.FindTriangle(new Vector3(0.5f, 0f, 1.5f)));
        Assert.Equal(-1, mesh.FindTriangle(new Vector3(float.NaN, 0f, 0.5f)));
    }
}
