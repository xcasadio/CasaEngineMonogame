using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// Covers the fallback edges of the triangles of a <see cref="TriangleMeshCollisionField"/> and the tie-break by triangle order
/// of the nearest floor query (ADR-0332).
/// </summary>
public class TriangleMeshCollisionFieldFallbackEdgeTests
{
    //  A tolerance that is exact in binary.
    private const float Tolerance = 0.25f;

    private const uint FallbackFlag = 0x10;
    private const uint Edge0Flag = 0x100;
    private const uint Edge1Flag = 0x200;
    private const uint Edge2Flag = 0x400;

    /// <summary>
    /// A floor square over (0,0)-(2,2) at z = 0 (triangles 0 and 1, flags 0), and triangle 2 at z = 0.5 over (1,0) (3,0) (1,2),
    /// with <paramref name="flags"/>. Its edge 0 is y = 0, its edge 1 is x + y = 3, its edge 2 is x = 1 and crosses the floor.
    /// </summary>
    private static TriangleMeshCollisionField CreateField(uint flags = FallbackFlag)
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
            new CollisionMeshTriangle(4, 5, 6, flags: flags),
        };
        return new TriangleMeshCollisionField(new CollisionTriangleMesh(vertices, triangles, Vector3.UnitZ, Tolerance));
    }

    /// <summary>Two copies of the triangle (0,0) (2,0) (0,2), triangle 0 at <paramref name="first"/>, triangle 1 at <paramref name="second"/>.</summary>
    private static TriangleMeshCollisionField CreateTwoFloors(float first, float second)
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, first), new Vector3(2f, 0f, first), new Vector3(0f, 2f, first),
            new Vector3(0f, 0f, second), new Vector3(2f, 0f, second), new Vector3(0f, 2f, second),
        };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2),
            new CollisionMeshTriangle(3, 4, 5),
        };
        return new TriangleMeshCollisionField(new CollisionTriangleMesh(vertices, triangles, Vector3.UnitZ, Tolerance));
    }

    private static int Nearest(TriangleMeshCollisionField field, float x, float y, float z = 0.4f)
        => field.TrySampleNearestGround(new Vector3(x, y, z), 10f, 10f, 0u, out var sample) ? sample.TriangleId : -1;

    [Fact]
    public void Every_triangle_starts_with_its_three_edges_and_the_rule_of_the_fallback_triangles_is_unchanged()
    {
        var field = CreateField();
        field.SetTriangleFallback(2, true);

        Assert.Equal(CollisionTriangleEdges.All, field.GetTriangleFallbackEdges(2));
        Assert.Equal(CollisionTriangleEdges.All, field.GetTriangleFallbackEdges(0));
        Assert.Equal(NearestGroundTieBreak.BelowThenLowestIndex, field.NearestGroundTieBreak);
        //  On its edge 2 (x = 1): it loses to the floor; inside, it wins.
        Assert.Equal(0, Nearest(field, 1f, 0.5f));
        Assert.Equal(2, Nearest(field, 1f + 2f * Tolerance, 0.5f));
    }

    [Fact]
    public void Near_an_edge_outside_the_mask_a_fallback_triangle_is_an_ordinary_candidate()
    {
        var field = CreateField();
        field.SetTriangleFallback(2, true);

        field.SetTriangleFallbackEdges(2, CollisionTriangleEdges.Edge0 | CollisionTriangleEdges.Edge1);
        //  Its plane is 0.1 above, the floor 0.4 below: as an ordinary candidate it wins.
        Assert.Equal(2, Nearest(field, 1f, 0.5f));
        Assert.Equal(2, Nearest(field, 1f + Tolerance, 0.5f));

        field.SetTriangleFallbackEdges(2, CollisionTriangleEdges.Edge2);
        Assert.Equal(0, Nearest(field, 1f, 0.5f));
        Assert.Equal(0, Nearest(field, 1f - Tolerance, 0.5f));
        Assert.True(field.IsTriangleFallback(2));
    }

    [Fact]
    public void Near_a_corner_one_edge_of_the_mask_is_enough()
    {
        var field = CreateField();
        field.SetTriangleFallback(2, true);
        field.SetTriangleFallbackEdges(2, CollisionTriangleEdges.Edge0);

        //  (1.1, 0.1) is near edge 0 (y = 0) and edge 2 (x = 1): edge 0 is in the mask.
        Assert.Equal(0, Nearest(field, 1.1f, 0.1f));
        //  (1.1, 1.0) is near edge 2 only.
        Assert.Equal(2, Nearest(field, 1.1f, 1.0f));
    }

    [Fact]
    public void An_empty_mask_leaves_the_fallback_flag_without_effect()
    {
        var field = CreateField();
        field.SetTriangleFallback(2, true);
        field.SetTriangleFallbackEdges(2, CollisionTriangleEdges.None);

        Assert.Equal(2, Nearest(field, 1f, 0.5f));
    }

    [Fact]
    public void Setting_the_fallback_flag_and_the_edges_are_independent()
    {
        var field = CreateField();

        field.SetTriangleFallbackEdges(2, CollisionTriangleEdges.Edge1);
        Assert.False(field.IsTriangleFallback(2));
        //  Not a fallback: the mask changes nothing.
        Assert.Equal(2, Nearest(field, 1f, 0.5f));

        field.SetTriangleFallback(2, true);
        Assert.Equal(CollisionTriangleEdges.Edge1, field.GetTriangleFallbackEdges(2));
        field.SetTriangleFallback(2, false);
        Assert.Equal(CollisionTriangleEdges.Edge1, field.GetTriangleFallbackEdges(2));
    }

    [Fact]
    public void Marking_from_flags_reads_the_edge_bits_and_the_short_overload_keeps_the_edges()
    {
        var field = CreateField(FallbackFlag | Edge2Flag);

        field.MarkFallbackTrianglesFromFlags(FallbackFlag, Edge0Flag, Edge1Flag, Edge2Flag);

        Assert.True(field.IsTriangleFallback(2));
        Assert.Equal(CollisionTriangleEdges.Edge2, field.GetTriangleFallbackEdges(2));
        Assert.False(field.IsTriangleFallback(0));
        Assert.Equal(CollisionTriangleEdges.All, field.GetTriangleFallbackEdges(0));
        Assert.Equal(0, Nearest(field, 1f, 0.5f));

        //  Edge bits that the flags do not hold: no edge counts.
        var other = CreateField(FallbackFlag);
        other.MarkFallbackTrianglesFromFlags(FallbackFlag, Edge0Flag, Edge1Flag, Edge2Flag);
        Assert.Equal(CollisionTriangleEdges.None, other.GetTriangleFallbackEdges(2));
        Assert.Equal(2, Nearest(other, 1f, 0.5f));

        //  The overload of ADR-0328 marks without changing the edges.
        var kept = CreateField(FallbackFlag | Edge2Flag);
        kept.SetTriangleFallbackEdges(2, CollisionTriangleEdges.Edge0);
        kept.MarkFallbackTrianglesFromFlags(FallbackFlag);
        Assert.Equal(CollisionTriangleEdges.Edge0, kept.GetTriangleFallbackEdges(2));
    }

    [Fact]
    public void The_edges_are_captured_restored_and_reset_but_the_tie_break_is_a_setting()
    {
        var field = CreateField();
        field.NearestGroundTieBreak = NearestGroundTieBreak.TriangleOrder;
        field.SetTriangleFallbackEdges(2, CollisionTriangleEdges.Edge1);
        var state = field.CaptureState();
        field.SetTriangleFallbackEdges(2, CollisionTriangleEdges.Edge0);

        Assert.Equal(CollisionTriangleEdges.Edge1, state.GetTriangleFallbackEdges(2));
        field.RestoreState(state);
        Assert.Equal(CollisionTriangleEdges.Edge1, field.GetTriangleFallbackEdges(2));

        field.ResetState();
        Assert.Equal(CollisionTriangleEdges.All, field.GetTriangleFallbackEdges(2));
        Assert.Equal(NearestGroundTieBreak.TriangleOrder, field.NearestGroundTieBreak);
    }

    [Fact]
    public void Invalid_triangles_edges_and_tie_breaks_are_refused()
    {
        var field = CreateField();

        Assert.Throws<ArgumentOutOfRangeException>(() => field.SetTriangleFallbackEdges(2, (CollisionTriangleEdges)8));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.SetTriangleFallbackEdges(3, CollisionTriangleEdges.Edge0));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.GetTriangleFallbackEdges(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.NearestGroundTieBreak = (NearestGroundTieBreak)2);
        Assert.Equal(CollisionTriangleEdges.All, field.GetTriangleFallbackEdges(2));
    }

    [Fact]
    public void By_default_a_tie_goes_to_the_floor_below_and_by_order_to_the_first_triangle()
    {
        //  Triangle 0 one unit above triangle 1; the point is halfway, at 0.5 from both.
        var field = CreateTwoFloors(1f, 0f);

        Assert.Equal(1, Nearest(field, 0.5f, 0.5f, 0.5f));

        field.NearestGroundTieBreak = NearestGroundTieBreak.TriangleOrder;
        Assert.Equal(0, Nearest(field, 0.5f, 0.5f, 0.5f));
        //  Not a tie: the nearest still wins.
        Assert.Equal(1, Nearest(field, 0.5f, 0.5f, 0.4f));
    }

    [Fact]
    public void Among_fallback_triangles_alone_a_tie_goes_by_order_to_the_last_triangle()
    {
        //  Triangle 0 below triangle 1; both are fallbacks and the point (1, 0) lies on their edge 0.
        var field = CreateTwoFloors(0f, 1f);
        field.SetTriangleFallback(0, true);
        field.SetTriangleFallback(1, true);

        Assert.Equal(0, Nearest(field, 1f, 0f, 0.5f));

        field.NearestGroundTieBreak = NearestGroundTieBreak.TriangleOrder;
        Assert.Equal(1, Nearest(field, 1f, 0f, 0.5f));
        //  Inside both, they are ordinary candidates: the first one wins the tie.
        Assert.Equal(0, Nearest(field, 0.5f, 0.5f, 0.5f));
    }

    [Fact]
    public void The_query_with_edges_and_order_does_not_allocate()
    {
        var field = CreateField();
        field.SetTriangleFallback(2, true);
        field.SetTriangleFallbackEdges(2, CollisionTriangleEdges.Edge2);
        field.NearestGroundTieBreak = NearestGroundTieBreak.TriangleOrder;
        var position = new Vector3(1f, 0.5f, 0.4f);
        field.TrySampleNearestGround(position, 10f, 10f, 0u, out _);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            field.TrySampleNearestGround(position, 10f, 10f, 0u, out _);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
