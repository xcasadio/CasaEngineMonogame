using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>Covers <see cref="TriangleMeshCollisionField"/> as an <see cref="ICollisionField"/>: ground sampling.</summary>
public class TriangleMeshCollisionFieldSamplingTests
{
    [Fact]
    public void A_position_above_a_triangle_finds_its_ground()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());

        Assert.True(field.TrySampleGround(new Vector3(0.75f, 0.5f, 0.25f), 1f, out var sample));
        Assert.True(sample.HasGround);
        Assert.Equal(0f, sample.GroundHeight);
        Assert.Equal(Vector3.Up, sample.Normal);
        Assert.True(sample.IsWalkable);
        Assert.Equal("stone", sample.SurfaceTag);
    }

    [Fact]
    public void Vertices_and_edges_belong_to_the_lowest_triangle()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());

        Assert.True(field.TrySampleGround(new Vector3(0.5f, 0f, 0.5f), 1f, out var onDiagonal));
        Assert.Equal("stone", onDiagonal.SurfaceTag);
        Assert.True(field.TrySampleGround(new Vector3(0f, 0f, 1f), 1f, out var corner));
        Assert.Null(corner.SurfaceTag);
        Assert.True(field.TrySampleGround(new Vector3(1f, 0f, 1f), 1f, out _));
    }

    [Fact]
    public void A_position_outside_the_mesh_or_out_of_the_drop_range_finds_nothing()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());

        Assert.False(field.TrySampleGround(new Vector3(1.5f, 0f, 0.5f), 1f, out var outside));
        Assert.False(outside.HasGround);
        Assert.False(field.TrySampleGround(new Vector3(0.5f, 2f, 0.25f), 1f, out _));
        Assert.False(field.TrySampleGround(new Vector3(0.5f, -0.1f, 0.25f), 1f, out _));
        Assert.True(field.TrySampleGround(new Vector3(0.5f, -0.00001f, 0.25f), 1f, out _));
    }

    [Fact]
    public void A_slope_interpolates_its_height_and_tilts_its_normal()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare(farHeight: 0.5f));

        Assert.True(field.TrySampleGround(new Vector3(0.25f, 1f, 0.5f), 2f, out var sample));
        Assert.Equal(0.25f, sample.GroundHeight, 5);
        Assert.True(sample.Normal.Z < 0f);
        Assert.Equal(1f, sample.Normal.Length(), 5);
        Assert.True(sample.IsWalkable);
    }

    [Fact]
    public void A_triangle_steeper_than_the_limit_is_ground_that_is_not_walkable()
    {
        var steep = CollisionTriangleMeshTests.CreateSquare(farHeight: 2f);
        var field = new TriangleMeshCollisionField(steep);

        Assert.True(field.TrySampleGround(new Vector3(0.5f, 3f, 0.5f), 5f, out var sample));
        Assert.False(sample.IsWalkable);

        field.MaxWalkableSlope = 70f;
        Assert.True(field.TrySampleGround(new Vector3(0.5f, 3f, 0.5f), 5f, out sample));
        Assert.True(sample.IsWalkable);
        Assert.Throws<ArgumentOutOfRangeException>(() => field.MaxWalkableSlope = 91f);
    }

    [Fact]
    public void The_mask_overload_reports_a_blocked_triangle_as_not_walkable()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare(mask0: 0x02));
        var position = new Vector3(0.75f, 0f, 0.25f);

        Assert.True(field.TrySampleGround(position, 1f, 0x01u, out var other));
        Assert.True(other.IsWalkable);
        Assert.True(field.TrySampleGround(position, 1f, 0x02u, out var blocked));
        Assert.False(blocked.IsWalkable);
        Assert.True(field.TrySampleGround(position, 1f, out var unmasked));
        Assert.True(unmasked.IsWalkable);
    }

    [Fact]
    public void A_z_up_field_measures_heights_along_z()
    {
        var vertices = new[] { new Vector3(0f, 0f, 2f), new Vector3(4f, 0f, 2f), new Vector3(0f, 4f, 2f) };
        var field = new TriangleMeshCollisionField(new CollisionTriangleMesh(vertices, new[] { new CollisionMeshTriangle(0, 1, 2) }, Vector3.UnitZ));

        Assert.True(field.TrySampleGround(new Vector3(1f, 1f, 2.5f), 1f, out var sample));
        Assert.Equal(2f, sample.GroundHeight);
        Assert.Equal(Vector3.UnitZ, sample.Normal);
    }

    [Fact]
    public void Sampling_allocates_nothing()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshGridTests.CreateJitteredGrid(8, seed: 3));
        var position = new Vector3(3.3f, 5f, 4.4f);
        field.TrySampleGround(position, 10f, 1u, out _);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            field.TrySampleGround(position, 10f, out _);
            field.TrySampleGround(position, 10f, 1u, out _);
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    [Fact]
    public void The_nearest_floor_query_returns_a_floor_above_the_position()
    {
        var field = new TriangleMeshCollisionField(TriangleMeshTestData.StackedSquares([0f, 1f]));

        Assert.True(field.TrySampleNearestGround(new Vector3(1.5f, 0.5f, 0.8f), 0.5f, float.MaxValue, 0u, out var sample));
        Assert.Equal(1f, sample.GroundHeight);
        Assert.Equal(Vector3.UnitZ, sample.Normal);
        Assert.True(sample.IsWalkable);
        Assert.Equal(2, sample.TriangleId);
        //  TrySampleGround keeps its rule: never a floor above the position.
        Assert.True(field.TrySampleGround(new Vector3(1.5f, 0.5f, 0.8f), float.MaxValue, out var ground));
        Assert.Equal(0, ground.TriangleId);
        //  Out of the bounds, or outside the mesh.
        Assert.False(field.TrySampleNearestGround(new Vector3(1.5f, 0.5f, 0.8f), 0.1f, 0.5f, 0u, out var none));
        Assert.False(none.HasGround);
        Assert.False(field.TrySampleNearestGround(new Vector3(3f, 0.5f, 0.8f), 10f, 10f, 0u, out _));
    }

    [Fact]
    public void The_nearest_floor_query_reports_an_inactive_or_masked_floor_as_not_walkable_like_sampling()
    {
        var field = new TriangleMeshCollisionField(TriangleMeshTestData.StackedSquares([0f, 1f]));
        var position = new Vector3(1.5f, 0.5f, 0.8f);

        field.SetTriangleActive(2, false);
        Assert.True(field.TrySampleNearestGround(position, 10f, 10f, 0u, out var inactive));
        Assert.Equal(2, inactive.TriangleId);
        Assert.False(inactive.IsWalkable);

        field.SetTriangleActive(2, true);
        field.SetTriangleMask(2, 0x04);
        Assert.True(field.TrySampleNearestGround(position, 10f, 10f, 0x04u, out var masked));
        Assert.Equal(2, masked.TriangleId);
        Assert.False(masked.IsWalkable);
        Assert.True(field.TrySampleNearestGround(position, 10f, 10f, 0x01u, out var other));
        Assert.True(other.IsWalkable);
    }

    [Fact]
    public void The_nearest_floor_query_rejects_a_negative_or_undefined_bound()
    {
        var field = new TriangleMeshCollisionField(TriangleMeshTestData.StackedSquares([0f, 1f]));

        Assert.Throws<ArgumentOutOfRangeException>(() => field.TrySampleNearestGround(Vector3.One, -1f, 1f, 0u, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.TrySampleNearestGround(Vector3.One, 1f, float.NaN, 0u, out _));
    }

    [Fact]
    public void The_nearest_floor_query_allocates_nothing()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshGridTests.CreateJitteredGrid(8, seed: 3));
        var position = new Vector3(3.3f, 5f, 4.4f);
        field.TrySampleNearestGround(position, 10f, 10f, 1u, out _);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            field.TrySampleNearestGround(position, 10f, float.MaxValue, 1u, out _);
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
