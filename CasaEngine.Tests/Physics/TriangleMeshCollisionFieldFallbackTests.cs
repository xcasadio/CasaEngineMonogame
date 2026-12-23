using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// Covers the fallback triangles of <see cref="TriangleMeshCollisionField"/> (ADR-0328): touched on its edge, a fallback
/// triangle loses the nearest floor query to any other candidate.
/// </summary>
public class TriangleMeshCollisionFieldFallbackTests
{
    //  A tolerance that is exact in binary, so that the points at exactly one tolerance from an edge are exact too.
    private const float Tolerance = 0.25f;

    private const uint FallbackFlag = 0x10;

    /// <summary>
    /// A floor square over (0,0)-(2,2) at z = 0 (triangles 0 and 1, flags 0), and a fallback candidate, triangle 2, at z = 0.5
    /// over (1,0) (3,0) (1,2), flags <see cref="FallbackFlag"/>: it overlaps the floor on x in [1, 2] and its edge x = 1 crosses it.
    /// </summary>
    private static TriangleMeshCollisionField CreateField()
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(2f, 0f, 0f), new Vector3(2f, 2f, 0f), new Vector3(0f, 2f, 0f),
            new Vector3(1f, 0f, 0.5f), new Vector3(3f, 0f, 0.5f), new Vector3(1f, 2f, 0.5f),
        };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2, -1, -1, 1),
            new CollisionMeshTriangle(0, 2, 3, 0, -1, -1),
            new CollisionMeshTriangle(4, 5, 6, flags: FallbackFlag),
        };
        return new TriangleMeshCollisionField(new CollisionTriangleMesh(vertices, triangles, Vector3.UnitZ, Tolerance));
    }

    private static int Nearest(TriangleMeshCollisionField field, float x, float y, float z = 0.4f)
        => field.TrySampleNearestGround(new Vector3(x, y, z), 10f, 10f, 0u, out var sample) ? sample.TriangleId : -1;

    [Fact]
    public void Without_fallback_the_nearest_plane_wins_on_the_edge()
    {
        var field = CreateField();

        //  On the edge x = 1 of triangle 2: its plane is 0.1 above, the floor 0.4 below.
        Assert.Equal(2, Nearest(field, 1f, 0.5f));
        Assert.False(field.IsTriangleFallback(2));
    }

    [Fact]
    public void A_fallback_triangle_touched_on_its_edge_loses_to_another_candidate()
    {
        var field = CreateField();
        field.SetTriangleFallback(2, true);

        Assert.True(field.IsTriangleFallback(2));
        Assert.Equal(0, Nearest(field, 1f, 0.5f));
        //  Exactly one tolerance inside and one tolerance outside its edge: still touched on its edge.
        Assert.Equal(0, Nearest(field, 1f + Tolerance, 0.5f));
        Assert.Equal(0, Nearest(field, 1f - Tolerance, 0.5f));
    }

    [Fact]
    public void A_fallback_triangle_touched_inside_is_an_ordinary_candidate()
    {
        var field = CreateField();
        field.SetTriangleFallback(2, true);

        //  Twice the tolerance inside its edge.
        Assert.Equal(2, Nearest(field, 1f + 2f * Tolerance, 0.5f));
    }

    [Fact]
    public void A_fallback_triangle_touched_on_its_edge_is_kept_when_it_is_alone()
    {
        var field = CreateField();
        field.SetTriangleFallback(2, true);

        //  On its long edge x + y = 3, out of the reach of the floor.
        Assert.Equal(2, Nearest(field, 2.5f, 0.5f));
        //  Out of the vertical bounds, the other candidate does not count.
        Assert.True(field.TrySampleNearestGround(new Vector3(1f, 0.5f, 0.4f), 10f, 0.1f, 0u, out var sample));
        Assert.Equal(2, sample.TriangleId);
    }

    [Fact]
    public void A_disabled_group_is_not_a_candidate_that_beats_a_fallback_triangle()
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, 0f), new Vector3(2f, 0f, 0f), new Vector3(2f, 2f, 0f),
            new Vector3(1f, 0f, 0.5f), new Vector3(3f, 0f, 0.5f), new Vector3(1f, 2f, 0.5f),
        };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2, group: 1),
            new CollisionMeshTriangle(3, 4, 5),
        };
        var field = new TriangleMeshCollisionField(new CollisionTriangleMesh(vertices, triangles, Vector3.UnitZ, Tolerance));
        field.SetTriangleFallback(1, true);

        Assert.Equal(0, Nearest(field, 1f, 0.5f));

        field.SetGroupCollisionEnabled(1, false);

        Assert.Equal(1, Nearest(field, 1f, 0.5f));
    }

    [Fact]
    public void The_ground_sampling_ignores_the_fallback_flag()
    {
        var field = CreateField();
        var position = new Vector3(1f, 0.5f, 0.4f);

        Assert.True(field.TrySampleGround(position, 10f, out var before));
        field.SetTriangleFallback(2, true);
        Assert.True(field.TrySampleGround(position, 10f, out var after));

        //  The plane 0.1 above is within the tolerance: FindGround keeps it, flag or not.
        Assert.Equal(2, before.TriangleId);
        Assert.Equal(2, after.TriangleId);
    }

    [Fact]
    public void The_triangles_are_marked_from_their_flags()
    {
        var field = CreateField();

        field.MarkFallbackTrianglesFromFlags(0x01);

        Assert.False(field.IsTriangleFallback(2));

        field.MarkFallbackTrianglesFromFlags(FallbackFlag | 0x01);

        Assert.True(field.IsTriangleFallback(2));
        Assert.False(field.IsTriangleFallback(0));
        Assert.False(field.IsTriangleFallback(1));

        //  Marking does not clear: a triangle set by hand stays a fallback.
        field.SetTriangleFallback(0, true);
        field.MarkFallbackTrianglesFromFlags(FallbackFlag);

        Assert.True(field.IsTriangleFallback(0));
    }

    [Fact]
    public void The_fallback_state_is_captured_restored_and_reset()
    {
        var field = CreateField();
        field.SetTriangleFallback(2, true);

        var state = field.CaptureState();
        field.ResetState();

        Assert.True(state.IsTriangleFallback(2));
        Assert.False(state.IsTriangleFallback(0));
        Assert.False(field.IsTriangleFallback(2));
        Assert.Equal(2, Nearest(field, 1f, 0.5f));

        field.RestoreState(state);

        Assert.True(field.IsTriangleFallback(2));
        Assert.Equal(0, Nearest(field, 1f, 0.5f));
    }

    [Fact]
    public void Unknown_triangles_are_rejected()
    {
        var field = CreateField();

        Assert.Throws<ArgumentOutOfRangeException>(() => field.SetTriangleFallback(3, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.IsTriangleFallback(-1));
    }

    [Fact]
    public void The_nearest_floor_query_allocates_nothing_with_fallback_triangles()
    {
        var field = CreateField();
        field.SetTriangleFallback(2, true);
        var position = new Vector3(1f, 0.5f, 0.4f);
        field.TrySampleNearestGround(position, 10f, 10f, 0u, out _);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            field.TrySampleNearestGround(position, 10f, 10f, 0u, out _);
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
