using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>Covers the construction and the validation of <see cref="CollisionTriangleMesh"/>.</summary>
public class CollisionTriangleMeshTests
{
    /// <summary>Unit square on the XZ plane split along its diagonal from vertex 0 to vertex 2; vertices 2 and 3 at height <paramref name="farHeight"/>.</summary>
    internal static CollisionTriangleMesh CreateSquare(float farHeight = 0f, byte mask0 = 0, byte mask1 = 0, int group1 = 0)
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(1f, 0f, 0f),
            new Vector3(1f, farHeight, 1f),
            new Vector3(0f, farHeight, 1f),
        };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2, -1, -1, 1, mask: mask0, surfaceTag: "stone"),
            new CollisionMeshTriangle(0, 2, 3, 0, -1, -1, group: group1, mask: mask1),
        };
        return new CollisionTriangleMesh(vertices, triangles);
    }

    [Fact]
    public void A_valid_square_reports_its_counts_bounds_and_normals()
    {
        var mesh = CreateSquare();

        Assert.Equal(4, mesh.VertexCount);
        Assert.Equal(2, mesh.TriangleCount);
        Assert.Equal(1, mesh.GroupCount);
        Assert.Equal(new Vector2(0f, 0f), mesh.HorizontalMin);
        Assert.Equal(new Vector2(1f, 1f), mesh.HorizontalMax);
        Assert.Equal(Vector3.Up, mesh.GetNormal(0));
        Assert.Equal(Vector3.Up, mesh.GetNormal(1));
        Assert.Equal("stone", mesh.GetTriangle(0).SurfaceTag);
    }

    [Fact]
    public void The_height_of_a_ramp_is_interpolated_on_the_plane_of_the_triangle()
    {
        var mesh = CreateSquare(farHeight: 1f);

        Assert.Equal(0.25f, mesh.GetHeight(0, new Vector3(0.75f, 10f, 0.25f)), 5);
        Assert.Equal(0.75f, mesh.GetHeight(1, new Vector3(0.25f, -3f, 0.75f)), 5);
        var expected = Vector3.Normalize(new Vector3(0f, 1f, -1f));
        Assert.Equal(expected.Y, mesh.GetNormal(0).Y, 5);
        Assert.Equal(expected.Z, mesh.GetNormal(0).Z, 5);
        Assert.Equal(MathF.Sqrt(0.5f), mesh.GetSlopeCosine(1), 5);
    }

    [Fact]
    public void A_mesh_with_a_z_up_axis_uses_x_and_y_as_horizontal_axes()
    {
        var vertices = new[] { new Vector3(0f, 0f, 2f), new Vector3(1f, 0f, 2f), new Vector3(0f, 1f, 2f) };
        var mesh = new CollisionTriangleMesh(vertices, new[] { new CollisionMeshTriangle(0, 1, 2) }, Vector3.UnitZ);

        Assert.Equal(2f, mesh.GetHeight(0, new Vector3(0.2f, 0.2f, 0f)), 5);
        Assert.Equal(Vector3.UnitZ, mesh.GetNormal(0));
        Assert.True(mesh.ContainsHorizontal(0, 0.2f, 0.2f, mesh.Tolerance));
        Assert.False(mesh.ContainsHorizontal(0, 0.8f, 0.8f, mesh.Tolerance));
    }

    [Fact]
    public void A_down_up_axis_measures_heights_against_it()
    {
        var vertices = new[] { new Vector3(0f, 3f, 0f), new Vector3(1f, 3f, 0f), new Vector3(0f, 3f, 1f) };
        var mesh = new CollisionTriangleMesh(vertices, new[] { new CollisionMeshTriangle(0, 1, 2) }, Vector3.Down);

        Assert.Equal(-3f, mesh.GetHeight(0, new Vector3(0.1f, 0f, 0.1f)), 5);
        Assert.Equal(Vector3.Down, mesh.GetNormal(0));
        Assert.Equal(new Vector3(0.5f, 3f, 0.25f), mesh.ToWorld(0.5f, 0.25f, -3f));
    }

    [Fact]
    public void Out_of_range_indices_are_rejected()
    {
        var vertices = new[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitZ };

        var vertexError = Assert.Throws<ArgumentException>(() => new CollisionTriangleMesh(vertices, new[] { new CollisionMeshTriangle(0, 1, 5) }));
        Assert.Contains("vertex 5", vertexError.Message);
        var neighbourError = Assert.Throws<ArgumentException>(() => new CollisionTriangleMesh(vertices, new[] { new CollisionMeshTriangle(0, 1, 2, 3) }));
        Assert.Contains("neighbour 3", neighbourError.Message);
        Assert.Throws<ArgumentException>(() => new CollisionTriangleMesh(vertices, new[] { new CollisionMeshTriangle(0, 1, 2, 0) }));
        Assert.Throws<ArgumentException>(() => new CollisionTriangleMesh(vertices, new[] { new CollisionMeshTriangle(0, 1, 2, group: -1) }));
        Assert.Throws<ArgumentException>(() => new CollisionTriangleMesh(vertices, Array.Empty<CollisionMeshTriangle>()));
    }

    [Fact]
    public void A_degenerate_triangle_is_rejected()
    {
        var collinear = new[] { Vector3.Zero, new Vector3(1f, 0f, 0f), new Vector3(2f, 5f, 0f) };

        var error = Assert.Throws<ArgumentException>(() => new CollisionTriangleMesh(collinear, new[] { new CollisionMeshTriangle(0, 1, 2) }));
        Assert.Contains("degenerate", error.Message);
    }

    [Fact]
    public void A_neighbour_that_does_not_list_the_triangle_back_is_rejected()
    {
        var vertices = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 0f, 1f), new Vector3(0f, 0f, 1f) };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2, -1, -1, 1),
            new CollisionMeshTriangle(0, 2, 3),
        };

        var error = Assert.Throws<ArgumentException>(() => new CollisionTriangleMesh(vertices, triangles));
        Assert.Contains("does not list it back", error.Message);
    }

    [Fact]
    public void Neighbours_without_a_shared_edge_are_rejected()
    {
        var vertices = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 0f, 1f), new Vector3(0f, 0f, 1f) };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2, 1),
            new CollisionMeshTriangle(0, 2, 3, 0),
        };

        var error = Assert.Throws<ArgumentException>(() => new CollisionTriangleMesh(vertices, triangles));
        Assert.Contains("do not share that edge", error.Message);
    }

    [Fact]
    public void Neighbours_may_share_an_edge_through_distinct_vertices_at_different_heights()
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 0f, 1f),
            new Vector3(0f, 0.5f, 0f), new Vector3(1f, 0.5f, 1f), new Vector3(0f, 0.5f, 1f),
        };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2, -1, -1, 1),
            new CollisionMeshTriangle(3, 4, 5, 0),
        };

        var mesh = new CollisionTriangleMesh(vertices, triangles);

        Assert.Equal(2, mesh.TriangleCount);
    }

    [Fact]
    public void Overlapping_triangles_are_rejected()
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(2f, 0f, 0f), new Vector3(0f, 0f, 2f),
            new Vector3(0.5f, 3f, 0.5f), new Vector3(2.5f, 3f, 0.5f), new Vector3(0.5f, 3f, 2.5f),
        };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2), new CollisionMeshTriangle(3, 4, 5) };

        var error = Assert.Throws<ArgumentException>(() => new CollisionTriangleMesh(vertices, triangles));
        Assert.Contains("overlap", error.Message);
    }

    [Fact]
    public void Triangles_touching_at_a_vertex_do_not_overlap()
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f),
            new Vector3(2f, 0f, 0f), new Vector3(1f, 0f, -1f),
        };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2), new CollisionMeshTriangle(1, 3, 4) };

        var mesh = new CollisionTriangleMesh(vertices, triangles);

        Assert.Equal(2, mesh.TriangleCount);
    }
}
