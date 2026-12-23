using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// Covers the collision state of the groups of <see cref="TriangleMeshCollisionField"/> (ADR-0327): a group whose collision is
/// disabled is ignored by every ground query, as if absent.
/// </summary>
public class TriangleMeshCollisionFieldGroupCollisionTests
{
    //  A lower floor at z = 0 (group 0, triangles 0 and 1) under a balcony at z = 3 (group 1, triangles 2 and 3).
    private static TriangleMeshCollisionField CreateBalcony()
        => new(TriangleMeshTestData.StackedSquares([0f, 3f], [0, 1]));

    private static readonly Vector3 AboveBalcony = new(1.5f, 0.5f, 5f);

    [Fact]
    public void A_disabled_balcony_lets_the_floor_below_show_through_for_ground_sampling()
    {
        var field = CreateBalcony();

        Assert.True(field.TrySampleGround(AboveBalcony, float.MaxValue, out var before));
        Assert.Equal(2, before.TriangleId);

        field.SetGroupCollisionEnabled(1, false);

        Assert.False(field.IsGroupCollisionEnabled(1));
        Assert.False(field.IsTriangleCollisionEnabled(2));
        Assert.True(field.IsTriangleCollisionEnabled(0));
        //  The activation is a separate state.
        Assert.True(field.IsGroupActive(1));
        Assert.True(field.IsTriangleEnabled(2));
        Assert.True(field.TrySampleGround(AboveBalcony, float.MaxValue, out var through));
        Assert.Equal(0, through.TriangleId);
        Assert.Equal(0f, through.GroundHeight);
        Assert.True(through.IsWalkable);
        Assert.True(field.TrySampleGround(AboveBalcony, float.MaxValue, 1u, out var masked));
        Assert.Equal(0, masked.TriangleId);

        field.SetGroupCollisionEnabled(1, true);

        Assert.True(field.TrySampleGround(AboveBalcony, float.MaxValue, out var restored));
        Assert.Equal(2, restored.TriangleId);
    }

    [Fact]
    public void An_inactive_balcony_is_still_found_unlike_a_disabled_one()
    {
        var field = CreateBalcony();

        field.SetGroupActive(1, false);

        Assert.True(field.TrySampleGround(AboveBalcony, float.MaxValue, out var inactive));
        Assert.Equal(2, inactive.TriangleId);
        Assert.False(inactive.IsWalkable);
    }

    [Fact]
    public void A_disabled_balcony_is_skipped_by_the_nearest_floor_query()
    {
        var field = CreateBalcony();
        var underBalcony = new Vector3(1.5f, 0.5f, 2.5f);

        Assert.True(field.TrySampleNearestGround(underBalcony, 10f, 10f, 0u, out var before));
        Assert.Equal(2, before.TriangleId);

        field.SetGroupCollisionEnabled(1, false);

        Assert.True(field.TrySampleNearestGround(underBalcony, 10f, 10f, 0u, out var through));
        Assert.Equal(0, through.TriangleId);
        Assert.False(field.TrySampleNearestGround(underBalcony, 10f, 1f, 0u, out _));
    }

    [Fact]
    public void Locate_skips_a_disabled_group_with_or_without_a_hint()
    {
        var field = CreateBalcony();

        Assert.Equal(2, field.Locate(AboveBalcony, -1));
        Assert.Equal(2, field.Locate(AboveBalcony, 2));

        field.SetGroupCollisionEnabled(1, false);

        Assert.Equal(0, field.Locate(AboveBalcony, -1));
        //  A hint that ends on the disabled balcony falls back to the spatial search.
        Assert.Equal(0, field.Locate(AboveBalcony, 2));
        Assert.Equal(0, field.Locate(AboveBalcony, 0));

        //  Under every floor, the lowest index that holds the point and is not disabled.
        field.SetGroupCollisionEnabled(1, true);
        field.SetGroupCollisionEnabled(0, false);

        Assert.Equal(2, field.Locate(new Vector3(1.5f, 0.5f, -1f), -1));

        field.SetGroupCollisionEnabled(1, false);

        Assert.Equal(-1, field.Locate(AboveBalcony, -1));
        Assert.Equal(TriangleFieldMoveStatus.NotOnField, field.Move(new TriangleFieldMoveRequest(AboveBalcony, AboveBalcony)).Status);
    }

    [Fact]
    public void A_triangle_of_a_disabled_group_cannot_be_entered_and_is_a_wall_for_the_walk()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare(group1: 1));
        var start = new Vector3(0.8f, 0f, 0.2f);
        var target = new Vector3(0.2f, 0f, 0.8f);

        Assert.True(field.Locator.TryWalk(0, start, target, out var open));
        Assert.Equal(1, open.TriangleId);

        field.SetGroupCollisionEnabled(1, false);

        Assert.False(field.CanEnter(1, 0));
        Assert.False(field.IsWalkableTriangle(1, 0));
        Assert.Equal(0, field.Move(new TriangleFieldMoveRequest(start, target)).TriangleIndex);
        Assert.False(field.Locator.TryWalk(0, start, target, out var wall));
        Assert.Equal(0, wall.TriangleId);
        Assert.Equal(2, wall.WallEdge);
    }

    [Fact]
    public void The_collision_state_is_captured_restored_and_reset()
    {
        var mesh = TriangleMeshTestData.StackedSquares([0f, 3f], [0, 1]);
        var field = new TriangleMeshCollisionField(mesh);
        field.SetGroupCollisionEnabled(1, false);

        var state = field.CaptureState();

        Assert.False(state.IsGroupCollisionEnabled(1));
        Assert.True(state.IsGroupCollisionEnabled(0));

        field.ResetState();

        Assert.True(field.IsGroupCollisionEnabled(1));

        var other = new TriangleMeshCollisionField(mesh);
        other.RestoreState(state);

        Assert.False(other.IsGroupCollisionEnabled(1));
        Assert.True(other.TrySampleGround(AboveBalcony, float.MaxValue, out var sample));
        Assert.Equal(0, sample.TriangleId);
        //  Fields sharing the mesh keep their own state.
        Assert.True(field.IsGroupCollisionEnabled(1));
    }

    [Fact]
    public void Unknown_groups_and_triangles_are_rejected()
    {
        var field = CreateBalcony();

        Assert.Throws<ArgumentOutOfRangeException>(() => field.SetGroupCollisionEnabled(2, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.IsGroupCollisionEnabled(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.IsTriangleCollisionEnabled(4));
    }

    [Fact]
    public void The_ground_queries_allocate_nothing_with_a_disabled_group()
    {
        var field = CreateBalcony();
        field.SetGroupCollisionEnabled(1, false);
        field.TrySampleGround(AboveBalcony, float.MaxValue, out _);
        field.TrySampleNearestGround(AboveBalcony, 10f, 10f, 0u, out _);
        field.Locate(AboveBalcony, 2);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            field.TrySampleGround(AboveBalcony, float.MaxValue, out _);
            field.TrySampleNearestGround(AboveBalcony, 10f, 10f, 0u, out _);
            field.Locate(AboveBalcony, 2);
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
