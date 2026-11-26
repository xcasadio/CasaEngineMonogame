using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>Covers the dynamic state of <see cref="TriangleMeshCollisionField"/>: activation, masks, snapshots.</summary>
public class TriangleMeshCollisionFieldStateTests
{
    private static readonly Vector3 InTriangle1 = new(0.2f, 0f, 0.8f);

    [Fact]
    public void A_world_keeps_the_field_state_across_ClearEntities_and_the_game_restores_it_after_Clear()
    {
        var mesh = CollisionTriangleMeshTests.CreateSquare(group1: 1);
        var world = new CasaEngine.Framework.Scene.World.World();
        var field = new TriangleMeshCollisionField(mesh);
        world.CollisionField = field;
        field.SetGroupActive(1, false);
        var saved = field.CaptureState();

        world.ClearEntities();

        Assert.Same(field, world.CollisionField);
        Assert.False(field.IsGroupActive(1));

        world.Clear();
        Assert.Null(world.CollisionField);
        var reloaded = new TriangleMeshCollisionField(mesh);
        reloaded.RestoreState(saved);
        world.CollisionField = reloaded;

        Assert.False(reloaded.IsGroupActive(1));
    }

    [Fact]
    public void An_inactive_triangle_reports_its_ground_as_not_walkable_and_cannot_be_entered()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());

        field.SetTriangleActive(1, false);

        Assert.False(field.IsTriangleActive(1));
        Assert.True(field.TrySampleGround(InTriangle1, 1f, out var sample));
        Assert.False(sample.IsWalkable);
        var move = field.Move(new TriangleFieldMoveRequest(new Vector3(0.8f, 0f, 0.2f), InTriangle1));
        Assert.Equal(TriangleFieldMoveStatus.Slid, move.Status);
        Assert.Equal(0, move.TriangleIndex);

        field.SetTriangleActive(1, true);

        Assert.True(field.TrySampleGround(InTriangle1, 1f, out sample));
        Assert.True(sample.IsWalkable);
        Assert.Equal(TriangleFieldMoveStatus.Moved, field.Move(new TriangleFieldMoveRequest(new Vector3(0.8f, 0f, 0.2f), InTriangle1)).Status);
    }

    [Fact]
    public void A_group_and_its_triangles_must_both_be_active()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare(group1: 1));

        field.SetGroupActive(1, false);

        Assert.False(field.IsGroupActive(1));
        Assert.True(field.IsTriangleActive(1));
        Assert.False(field.IsTriangleEnabled(1));
        Assert.True(field.IsTriangleEnabled(0));
        Assert.Equal(0, field.Move(new TriangleFieldMoveRequest(new Vector3(0.8f, 0f, 0.2f), InTriangle1)).TriangleIndex);

        field.SetGroupActive(1, true);
        field.SetTriangleActive(1, false);

        Assert.False(field.IsTriangleEnabled(1));

        field.SetTriangleActive(1, true);

        Assert.True(field.IsTriangleEnabled(1));
    }

    [Fact]
    public void Fields_sharing_a_mesh_keep_their_own_state()
    {
        var mesh = CollisionTriangleMeshTests.CreateSquare(group1: 1);
        var first = new TriangleMeshCollisionField(mesh);
        var second = new TriangleMeshCollisionField(mesh);

        first.SetTriangleActive(0, false);
        first.SetGroupActive(1, false);

        Assert.True(second.IsTriangleActive(0));
        Assert.True(second.IsGroupActive(1));
    }

    [Fact]
    public void A_crossing_is_blocked_by_the_triangle_mask_the_field_filter_and_the_actor_mask_together()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare(mask1: 0b0110));
        var start = new Vector3(0.8f, 0f, 0.2f);

        Assert.Equal(0, field.Move(new TriangleFieldMoveRequest(start, InTriangle1, blockingMask: 0b0010)).TriangleIndex);
        Assert.Equal(1, field.Move(new TriangleFieldMoveRequest(start, InTriangle1, blockingMask: 0b1001)).TriangleIndex);

        field.MaskFilter = 0b1101;

        Assert.Equal(1, field.Move(new TriangleFieldMoveRequest(start, InTriangle1, blockingMask: 0b0010)).TriangleIndex);
        Assert.Equal(0, field.Move(new TriangleFieldMoveRequest(start, InTriangle1, blockingMask: 0b0100)).TriangleIndex);
        Assert.True(field.TrySampleGround(InTriangle1, 1f, 0b0100u, out var blocked));
        Assert.False(blocked.IsWalkable);
        Assert.True(field.TrySampleGround(InTriangle1, 1f, out var unmasked));
        Assert.True(unmasked.IsWalkable);

        field.SetTriangleMask(1, 0);

        Assert.Equal(0, field.GetTriangleMask(1));
        Assert.Equal(1, field.Move(new TriangleFieldMoveRequest(start, InTriangle1, blockingMask: 0b0100)).TriangleIndex);
        Assert.Equal(0b0110, field.Mesh.GetTriangle(1).Mask);
    }

    [Fact]
    public void A_captured_state_restores_activation_masks_and_filter()
    {
        var mesh = CollisionTriangleMeshTests.CreateSquare(mask1: 3, group1: 1);
        var field = new TriangleMeshCollisionField(mesh);
        field.SetTriangleActive(0, false);
        field.SetGroupActive(1, false);
        field.SetTriangleMask(1, 8);
        field.MaskFilter = 0x0F;

        var state = field.CaptureState();
        field.ResetState();

        Assert.True(field.IsTriangleActive(0));
        Assert.True(field.IsGroupActive(1));
        Assert.Equal(3, field.GetTriangleMask(1));
        Assert.Equal(0xFF, field.MaskFilter);

        var other = new TriangleMeshCollisionField(mesh);
        other.RestoreState(state);

        Assert.False(other.IsTriangleActive(0));
        Assert.False(other.IsGroupActive(1));
        Assert.Equal(8, other.GetTriangleMask(1));
        Assert.Equal(0x0F, other.MaskFilter);

        field.SetTriangleMask(1, 1);

        Assert.Equal(8, state.GetTriangleMask(1));
        Assert.Throws<ArgumentException>(() => new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare()).RestoreState(state));
    }

    [Fact]
    public void Unknown_triangles_and_groups_are_rejected()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());

        Assert.Throws<ArgumentOutOfRangeException>(() => field.SetTriangleActive(2, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.IsTriangleActive(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.SetGroupActive(1, false));
    }
}
