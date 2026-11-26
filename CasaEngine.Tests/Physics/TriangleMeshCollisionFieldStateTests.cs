using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>Covers the dynamic state of <see cref="TriangleMeshCollisionField"/>: activation, masks, snapshots.</summary>
public class TriangleMeshCollisionFieldStateTests
{
    private static readonly Vector3 InTriangle1 = new(0.2f, 0f, 0.8f);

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
    public void Unknown_triangles_and_groups_are_rejected()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());

        Assert.Throws<ArgumentOutOfRangeException>(() => field.SetTriangleActive(2, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.IsTriangleActive(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.SetGroupActive(1, false));
    }
}
