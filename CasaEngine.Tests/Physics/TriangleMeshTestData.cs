using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;

namespace CasaEngine.Tests.Physics;

/// <summary>Small meshes written in code for the tests of the triangle field, its walk and its component.</summary>
internal static class TriangleMeshTestData
{
    /// <summary>
    /// Builds a mesh. Each triangle is six indices: its three vertices then its three neighbours (-1 for none). The identifier of
    /// a triangle is its index.
    /// </summary>
    public static CollisionTriangleMesh Build(
        Vector3 up,
        Vector3[] vertices,
        int[][] triangles,
        uint[] flags = null,
        CollisionMeshSegment[] segments = null,
        CollisionMeshPoint[] points = null)
    {
        var data = new CollisionMeshTriangle[triangles.Length];
        for (var i = 0; i < data.Length; i++)
        {
            var t = triangles[i];
            data[i] = new CollisionMeshTriangle(t[0], t[1], t[2], t[3], t[4], t[5], flags: flags?[i] ?? 0u);
        }

        return new CollisionTriangleMesh(vertices, data, up, segments: segments, points: points);
    }

    /// <summary>Same as <see cref="Build"/> with a Z up axis.</summary>
    public static CollisionTriangleMesh BuildZUp(Vector3[] vertices, int[][] triangles, uint[] flags = null)
        => Build(Vector3.UnitZ, vertices, triangles, flags);

    /// <summary>
    /// Square of side 2 split along its diagonal, Z up. Triangle 0 is (0,0) (2,0) (2,2), triangle 1 is (0,0) (2,2) (0,2): both
    /// counter-clockwise seen from +Z. Edge 2 of triangle 0 and edge 0 of triangle 1 are the diagonal; the others are walls.
    /// </summary>
    public static readonly int[][] SquareTriangles = [[0, 1, 2, -1, -1, 1], [0, 2, 3, 0, -1, -1]];

    /// <summary>The same square, clockwise: triangle 0 is (0,0) (2,2) (2,0), triangle 1 is (0,0) (0,2) (2,2).</summary>
    public static readonly int[][] SquareTrianglesClockwise = [[0, 2, 1, 1, -1, -1], [0, 3, 2, -1, -1, 0]];

    public static CollisionTriangleMesh FlatSquare()
        => BuildZUp([new(0, 0, 0), new(2, 0, 0), new(2, 2, 0), new(0, 2, 0)], SquareTriangles);

    /// <summary>Same square, rising by 0.5 per unit along X: plane z = 0.5 x.</summary>
    public static CollisionTriangleMesh SlopedSquare()
        => BuildZUp([new(0, 0, 0), new(2, 0, 1), new(2, 2, 1), new(0, 2, 0)], SquareTriangles);

    /// <summary>
    /// A rectangle on the plane z = <paramref name="slopeX"/> * x (Z up), from (minX, minY) to (maxX, maxY), two triangles like
    /// <see cref="SquareTriangles"/>, counter-clockwise seen from +Z. Its boundary is made of walls.
    /// </summary>
    public static CollisionTriangleMesh RectangleZUp(float minX, float minY, float maxX, float maxY, float slopeX = 0f)
        => BuildZUp(
            [new(minX, minY, slopeX * minX), new(maxX, minY, slopeX * maxX), new(maxX, maxY, slopeX * maxX), new(minX, maxY, slopeX * minX)],
            SquareTriangles);

    /// <summary>The same rectangle, clockwise seen from +Z (<see cref="SquareTrianglesClockwise"/>).</summary>
    public static CollisionTriangleMesh RectangleZUpClockwise(float minX, float minY, float maxX, float maxY)
        => BuildZUp([new(minX, minY, 0), new(maxX, minY, 0), new(maxX, maxY, 0), new(minX, maxY, 0)], SquareTrianglesClockwise);

    /// <summary>
    /// A rectangle of side <paramref name="size"/> on the plane y = 0 (Y up): the horizontal axes of the mesh are X then Z, and the
    /// vertices go (0,0), (0,size), (size,size), (size,0) in (x, z), which is counter-clockwise in the heading plane (Z, X).
    /// </summary>
    public static CollisionTriangleMesh RectangleYUp(float size)
        => Build(Vector3.UnitY, [new(0, 0, 0), new(0, 0, size), new(size, 0, size), new(size, 0, 0)], SquareTriangles);

    /// <summary>Two squares of two triangles each, one at z = 0 (triangles 0 and 1) and one at z = 3 (2 and 3), not connected.</summary>
    public static CollisionTriangleMesh StackedFloors()
        => BuildZUp(
            [new(0, 0, 0), new(2, 0, 0), new(2, 2, 0), new(0, 2, 0), new(0, 0, 3), new(2, 0, 3), new(2, 2, 3), new(0, 2, 3)],
            [[0, 1, 2, -1, -1, 1], [0, 2, 3, 0, -1, -1], [4, 5, 6, -1, -1, 3], [4, 6, 7, 2, -1, -1]]);

    /// <summary>
    /// Squares of side 2 over (0,0)-(2,2), Z up, not connected, one per height of <paramref name="heights"/>: floor i is made of
    /// triangles 2i and 2i + 1, split like <see cref="SquareTriangles"/>. Each floor is in group <paramref name="groups"/>[i] (0
    /// when null).
    /// </summary>
    public static CollisionTriangleMesh StackedSquares(float[] heights, int[] groups = null)
    {
        var vertices = new Vector3[heights.Length * 4];
        var triangles = new CollisionMeshTriangle[heights.Length * 2];

        for (var i = 0; i < heights.Length; i++)
        {
            var h = heights[i];
            var v = i * 4;
            var t = i * 2;
            vertices[v] = new Vector3(0, 0, h);
            vertices[v + 1] = new Vector3(2, 0, h);
            vertices[v + 2] = new Vector3(2, 2, h);
            vertices[v + 3] = new Vector3(0, 2, h);
            var group = groups?[i] ?? 0;
            triangles[t] = new CollisionMeshTriangle(v, v + 1, v + 2, -1, -1, t + 1, group: group);
            triangles[t + 1] = new CollisionMeshTriangle(v, v + 2, v + 3, t, -1, -1, group: group);
        }

        return new CollisionTriangleMesh(vertices, triangles, Vector3.UnitZ);
    }
}
