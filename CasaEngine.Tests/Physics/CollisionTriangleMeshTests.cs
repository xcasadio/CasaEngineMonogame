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
    public void Floors_may_be_stacked_above_one_another()
    {
        //  Two triangles that overlap horizontally, one 3 units above the other: accepted since ADR-0282.
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(2f, 0f, 0f), new Vector3(0f, 0f, 2f),
            new Vector3(0.5f, 3f, 0.5f), new Vector3(2.5f, 3f, 0.5f), new Vector3(0.5f, 3f, 2.5f),
        };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2), new CollisionMeshTriangle(3, 4, 5) };

        var mesh = new CollisionTriangleMesh(vertices, triangles);

        Assert.Equal(2, mesh.TriangleCount);
        //  Under the upper floor, the nearest floor at or below the position is the lower one; above it, the upper one.
        Assert.Equal(0, mesh.FindGround(0.7f, 0.7f, 2.9f, 10f));
        Assert.Equal(1, mesh.FindGround(0.7f, 0.7f, 3.5f, 10f));
        //  Beyond the allowed drop there is no floor; below every floor neither.
        Assert.Equal(-1, mesh.FindGround(0.7f, 0.7f, 2.9f, 1f));
        Assert.Equal(-1, mesh.FindGround(0.7f, 0.7f, -1f, 10f));
        //  A point that only the lower floor holds.
        Assert.Equal(0, mesh.FindGround(0.1f, 0.1f, 5f, 10f));
    }

    [Fact]
    public void Coincident_floors_tie_and_the_lowest_index_wins()
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(2f, 0f, 0f), new Vector3(0f, 0f, 2f),
            new Vector3(0f, 0f, 0f), new Vector3(2f, 0f, 0f), new Vector3(0f, 0f, 2f),
        };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2), new CollisionMeshTriangle(3, 4, 5) };

        var mesh = new CollisionTriangleMesh(vertices, triangles);

        Assert.Equal(0, mesh.FindGround(0.5f, 0.5f, 1f, 10f));
    }

    [Fact]
    public void The_nearest_floor_of_two_stacked_floors_is_the_one_closest_to_the_height_above_or_below()
    {
        var mesh = TriangleMeshTestData.StackedSquares([0f, 1f]);

        //  Just above the lower floor, far under the upper one: the lower floor, where FindGround agrees.
        Assert.Equal(0, mesh.FindNearestGround(1.5f, 0.5f, 0.1f, 10f, 10f));
        //  Closer to the upper floor from below: the upper floor, which FindGround never returns.
        Assert.Equal(2, mesh.FindNearestGround(1.5f, 0.5f, 0.8f, 10f, 10f));
        Assert.Equal(0, mesh.FindGround(1.5f, 0.5f, 0.8f, 10f));
        //  Above both: the upper floor.
        Assert.Equal(3, mesh.FindNearestGround(0.5f, 1.5f, 5f, 10f, 10f));
    }

    [Fact]
    public void The_nearest_floor_of_three_stacked_floors_follows_the_height()
    {
        var mesh = TriangleMeshTestData.StackedSquares([0f, 1f, 3f]);

        Assert.Equal(0, mesh.FindNearestGround(1.5f, 0.5f, -2f, 10f, 10f));
        Assert.Equal(2, mesh.FindNearestGround(1.5f, 0.5f, 1.9f, 10f, 10f));
        Assert.Equal(4, mesh.FindNearestGround(1.5f, 0.5f, 2.1f, 10f, 10f));
        Assert.Equal(4, mesh.FindNearestGround(1.5f, 0.5f, 30f, 100f, 100f));
    }

    [Fact]
    public void On_an_exact_tie_the_floor_below_wins_then_the_lowest_index()
    {
        var mesh = TriangleMeshTestData.StackedSquares([0f, 1f]);

        //  0.5 above the lower floor and 0.5 below the upper one.
        Assert.Equal(0, mesh.FindNearestGround(1.5f, 0.5f, 0.5f, 10f, 10f));

        //  Two coincident floors: the lowest index.
        var coincident = TriangleMeshTestData.StackedSquares([2f, 2f]);
        Assert.Equal(0, coincident.FindNearestGround(1.5f, 0.5f, 2f, 10f, 10f));
        Assert.Equal(1, coincident.FindNearestGround(0.5f, 1.5f, 2.5f, 10f, 10f));
    }

    [Fact]
    public void The_nearest_floor_stays_within_its_bounds_above_and_below()
    {
        var mesh = TriangleMeshTestData.StackedSquares([0f, 1f]);

        //  At 0.8, the upper floor is 0.2 above and the lower one 0.8 below.
        Assert.Equal(0, mesh.FindNearestGround(1.5f, 0.5f, 0.8f, 0.1f, 10f));
        Assert.Equal(2, mesh.FindNearestGround(1.5f, 0.5f, 0.8f, 0.2f, 0.5f));
        Assert.Equal(-1, mesh.FindNearestGround(1.5f, 0.5f, 0.8f, 0.1f, 0.5f));
        //  A bound of zero keeps a floor exactly at the height.
        Assert.Equal(2, mesh.FindNearestGround(1.5f, 0.5f, 1f, 0f, 0f));
        //  Outside the mesh, or a height that is not a number.
        Assert.Equal(-1, mesh.FindNearestGround(3f, 0.5f, 0.5f, 10f, 10f));
        Assert.Equal(-1, mesh.FindNearestGround(1.5f, 0.5f, float.NaN, float.MaxValue, float.MaxValue));
    }

    [Fact]
    public void The_flags_of_a_triangle_are_kept_by_the_neighbour_computation()
    {
        var vertices = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, 1f) };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2, flags: 7u),
            new CollisionMeshTriangle(1, 3, 2, flags: 0x80000000u),
        };

        var mesh = new CollisionTriangleMesh(vertices, CollisionTriangleMeshNeighbours.Compute(vertices, triangles));

        Assert.Equal(7u, mesh.GetTriangle(0).Flags);
        Assert.Equal(0x80000000u, mesh.GetTriangle(1).Flags);
        Assert.Equal(1, mesh.GetTriangle(0).GetNeighbour(1));
    }

    [Fact]
    public void Segments_and_points_are_kept_in_order_with_their_defaults()
    {
        var vertices = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f) };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2) };
        var segments = new[]
        {
            new CollisionMeshSegment(9, Vector3.Zero, Vector3.UnitX),
            new CollisionMeshSegment(2, Vector3.Zero, Vector3.UnitZ, "door", false, true, new Dictionary<string, string> { ["to"] = "north" }),
        };
        var points = new[] { new CollisionMeshPoint(4, Vector3.One, "spawn") };

        var mesh = new CollisionTriangleMesh(vertices, triangles, segments: segments, points: points);

        Assert.Equal(2, mesh.Segments.Length);
        Assert.Equal(9, mesh.Segments[0].Id);
        Assert.Equal(string.Empty, mesh.Segments[0].Kind);
        Assert.True(mesh.Segments[0].Active);
        Assert.False(mesh.Segments[0].NoSlide);
        Assert.Empty(mesh.Segments[0].Properties);
        Assert.Equal("door", mesh.Segments[1].Kind);
        Assert.False(mesh.Segments[1].Active);
        Assert.True(mesh.Segments[1].NoSlide);
        Assert.Equal("north", mesh.Segments[1].Properties["to"]);
        Assert.Single(mesh.Points.ToArray());
        Assert.Equal("spawn", mesh.Points[0].Kind);
        Assert.Empty(CreateSquare().Segments.ToArray());
        Assert.Empty(CreateSquare().Points.ToArray());
    }

    [Fact]
    public void Invalid_segments_and_points_are_rejected()
    {
        var vertices = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f) };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2) };

        CollisionTriangleMesh Build(CollisionMeshSegment[] segments = null, CollisionMeshPoint[] points = null)
            => new(vertices, triangles, segments: segments, points: points);

        Assert.Contains("negative id", Assert.Throws<ArgumentException>(
            () => Build([new CollisionMeshSegment(-1, Vector3.Zero, Vector3.UnitX)])).Message);
        Assert.Contains("repeats the id", Assert.Throws<ArgumentException>(
            () => Build([new CollisionMeshSegment(1, Vector3.Zero, Vector3.UnitX), new CollisionMeshSegment(1, Vector3.Zero, Vector3.UnitZ)])).Message);
        Assert.Contains("length of zero", Assert.Throws<ArgumentException>(
            () => Build([new CollisionMeshSegment(1, Vector3.One, Vector3.One)])).Message);
        Assert.Contains("not finite", Assert.Throws<ArgumentException>(
            () => Build([new CollisionMeshSegment(1, Vector3.Zero, new Vector3(float.NaN, 0f, 0f))])).Message);
        Assert.Contains("negative id", Assert.Throws<ArgumentException>(
            () => Build(points: [new CollisionMeshPoint(-3, Vector3.Zero)])).Message);
        Assert.Contains("repeats the id", Assert.Throws<ArgumentException>(
            () => Build(points: [new CollisionMeshPoint(3, Vector3.Zero), new CollisionMeshPoint(3, Vector3.One)])).Message);
        //  A segment and a point may share an id: the two id spaces are separate.
        Build([new CollisionMeshSegment(3, Vector3.Zero, Vector3.UnitX)], [new CollisionMeshPoint(3, Vector3.Zero)]);
    }

    [Fact]
    public void A_vertical_triangle_or_one_that_is_its_own_neighbour_is_rejected()
    {
        var vertical = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f) };
        var error = Assert.Throws<ArgumentException>(() => new CollisionTriangleMesh(vertical, new[] { new CollisionMeshTriangle(0, 1, 2) }));
        Assert.Contains("degenerate", error.Message);

        var flat = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f) };
        var own = Assert.Throws<ArgumentException>(() => new CollisionTriangleMesh(flat, new[] { new CollisionMeshTriangle(0, 1, 2, 0) }));
        Assert.Contains("its own neighbour", own.Message);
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
