using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>Covers the stateful move query of <see cref="TriangleMeshCollisionField"/>: locating, sliding, pushing.</summary>
public class TriangleMeshCollisionFieldMoverTests
{
    [Fact]
    public void Locating_from_any_hint_finds_a_triangle_containing_the_point()
    {
        var mesh = CollisionTriangleMeshGridTests.CreateJitteredGrid(10, seed: 5);
        var field = new TriangleMeshCollisionField(mesh);
        var random = new Random(11);

        for (var i = 0; i < 2000; i++)
        {
            var a = (float)(random.NextDouble() * 10.0);
            var b = (float)(random.NextDouble() * 10.0);
            var hint = random.Next(-1, mesh.TriangleCount);

            var found = field.Locate(new Vector3(a, 0f, b), hint);

            Assert.True(found >= 0);
            Assert.True(mesh.ContainsHorizontal(found, a, b, mesh.Tolerance));
        }
    }

    [Fact]
    public void Locating_without_a_hint_matches_the_index_and_off_field_points_find_nothing()
    {
        var mesh = CollisionTriangleMeshGridTests.CreateJitteredGrid(6, seed: 8);
        var field = new TriangleMeshCollisionField(mesh);
        var inside = new Vector3(2.5f, 0f, 3.5f);

        Assert.Equal(mesh.FindTriangle(inside), field.Locate(inside, -1));
        Assert.Equal(-1, field.Locate(new Vector3(-1f, 0f, 3f), 4));
        Assert.Equal(-1, field.Locate(new Vector3(float.NaN, 0f, 3f), 4));
    }

    [Fact]
    public void A_hint_containing_the_point_is_kept_on_a_shared_edge()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());
        var onDiagonal = new Vector3(0.5f, 0f, 0.5f);

        Assert.Equal(1, field.Locate(onDiagonal, 1));
        Assert.Equal(0, field.Locate(onDiagonal, -1));
        Assert.Equal(1, field.Locate(new Vector3(0.2f, 0f, 0.8f), 0));
    }

    [Fact]
    public void A_move_inside_the_field_reaches_its_target_across_edges()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());

        var inside = field.Move(new TriangleFieldMoveRequest(new Vector3(0.8f, 0f, 0.2f), new Vector3(0.9f, 0f, 0.1f)));
        var across = field.Move(new TriangleFieldMoveRequest(new Vector3(0.8f, 0f, 0.2f), new Vector3(0.2f, 3f, 0.8f), startTriangle: 0));

        Assert.Equal(TriangleFieldMoveStatus.Moved, inside.Status);
        Assert.Equal(0, inside.TriangleIndex);
        Assert.Equal("stone", inside.SurfaceTag);
        Assert.Equal(TriangleFieldMoveStatus.Moved, across.Status);
        Assert.Equal(1, across.TriangleIndex);
        AssertClose(new Vector3(0.2f, 3f, 0.8f), across.Position);
        Assert.Equal(0f, across.GroundHeight, 5);
    }

    [Fact]
    public void A_blocked_edge_slides_the_rest_of_the_move_along_it()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare(mask1: 1));

        var slid = field.Move(new TriangleFieldMoveRequest(new Vector3(0.9f, 0f, 0.1f), new Vector3(0.1f, 0f, 0.5f), blockingMask: 1));
        var head = field.Move(new TriangleFieldMoveRequest(new Vector3(0.8f, 0f, 0.2f), new Vector3(0.2f, 0f, 0.8f), blockingMask: 1));
        var other = field.Move(new TriangleFieldMoveRequest(new Vector3(0.9f, 0f, 0.1f), new Vector3(0.1f, 0f, 0.5f), blockingMask: 2));

        Assert.Equal(TriangleFieldMoveStatus.Slid, slid.Status);
        Assert.Equal(0, slid.TriangleIndex);
        AssertClose(new Vector3(0.3f, 0f, 0.3f), slid.Position);
        Assert.Equal(TriangleFieldMoveStatus.Slid, head.Status);
        AssertClose(new Vector3(0.5f, 0f, 0.5f), head.Position);
        Assert.Equal(TriangleFieldMoveStatus.Moved, other.Status);
        Assert.Equal(1, other.TriangleIndex);
    }

    [Fact]
    public void A_move_straight_into_the_border_is_blocked_and_off_field_starts_do_not_move()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());
        var start = new Vector3(0.9f, 0f, 0f);

        var blocked = field.Move(new TriangleFieldMoveRequest(start, new Vector3(0.9f, 0f, -0.5f)));
        var still = field.Move(new TriangleFieldMoveRequest(start, start));
        var off = field.Move(new TriangleFieldMoveRequest(new Vector3(2f, 0f, 2f), new Vector3(0.5f, 0f, 0.2f)));

        Assert.Equal(TriangleFieldMoveStatus.Blocked, blocked.Status);
        AssertClose(start, blocked.Position);
        Assert.Equal(TriangleFieldMoveStatus.Still, still.Status);
        Assert.Equal(0, still.TriangleIndex);
        Assert.Equal(TriangleFieldMoveStatus.NotOnField, off.Status);
        Assert.Equal(-1, off.TriangleIndex);
        Assert.Equal(new Vector3(2f, 0f, 2f), off.Position);
    }

    [Fact]
    public void The_start_triangle_never_traps_its_mover()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare(mask1: 1));

        var result = field.Move(new TriangleFieldMoveRequest(new Vector3(0.1f, 0f, 0.8f), new Vector3(0.2f, 0f, 0.9f), blockingMask: 1));

        Assert.Equal(TriangleFieldMoveStatus.Moved, result.Status);
        Assert.Equal(1, result.TriangleIndex);
    }

    [Fact]
    public void A_slide_along_the_border_crosses_the_triangles_beside_it()
    {
        var mesh = CollisionTriangleMeshGridTests.CreateJitteredGrid(6, seed: 3, maxHeight: 0f);
        var field = new TriangleMeshCollisionField(mesh);

        var result = field.Move(new TriangleFieldMoveRequest(new Vector3(1f, 0f, 0.5f), new Vector3(3f, 0f, -1f)));

        Assert.Equal(TriangleFieldMoveStatus.Slid, result.Status);
        AssertClose(new Vector3(3f, 0f, 0f), result.Position);
        Assert.True(mesh.ContainsHorizontal(result.TriangleIndex, 3f, 0f, mesh.Tolerance));
    }

    [Fact]
    public void Random_moves_end_inside_their_triangle_without_allocating()
    {
        var mesh = CollisionTriangleMeshGridTests.CreateJitteredGrid(8, seed: 21, maxHeight: 0.5f);
        // Every triangle walkable, whatever the slope the jitter gives it.
        var field = new TriangleMeshCollisionField(mesh, 90f);
        var random = new Random(4);
        var requests = new TriangleFieldMoveRequest[500];

        for (var i = 0; i < requests.Length; i++)
        {
            var start = new Vector3((float)random.NextDouble() * 8f, 0f, (float)random.NextDouble() * 8f);
            var target = start + new Vector3((float)(random.NextDouble() - 0.5) * 12f, 0f, (float)(random.NextDouble() - 0.5) * 12f);
            requests[i] = new TriangleFieldMoveRequest(start, target, random.Next(-1, mesh.TriangleCount));
        }

        field.Move(requests[0]);
        var results = new TriangleFieldMoveResult[requests.Length];
        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < requests.Length; i++)
        {
            results[i] = field.Move(requests[i]);
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());

        for (var i = 0; i < requests.Length; i++)
        {
            var result = results[i];
            Assert.True(mesh.ContainsHorizontal(result.TriangleIndex, result.Position.X, result.Position.Z, mesh.Tolerance * 10f));
            var target = requests[i].Target;
            var inBounds = target.X >= 0f && target.X <= 8f && target.Z >= 0f && target.Z <= 8f;
            Assert.Equal(inBounds, result.Status == TriangleFieldMoveStatus.Moved);
        }
    }

    [Fact]
    public void A_mover_with_a_radius_is_pushed_out_of_borders_and_corners()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());

        var border = field.Move(new TriangleFieldMoveRequest(new Vector3(0.5f, 0f, 0.05f), new Vector3(0.5f, 0f, 0.02f), radius: 0.1f));
        var corner = field.Move(new TriangleFieldMoveRequest(new Vector3(0.5f, 0f, 0.5f), new Vector3(0.02f, 0f, 0.02f), radius: 0.1f));
        var standing = field.Move(new TriangleFieldMoveRequest(new Vector3(0.5f, 0f, 0.05f), new Vector3(0.5f, 0f, 0.05f), radius: 0.1f));
        var clear = field.Move(new TriangleFieldMoveRequest(new Vector3(0.5f, 0f, 0.3f), new Vector3(0.6f, 0f, 0.3f), radius: 0.1f));

        Assert.Equal(TriangleFieldMoveStatus.Pushed, border.Status);
        AssertClose(new Vector3(0.5f, 0f, 0.1f), border.Position);
        Assert.Equal(TriangleFieldMoveStatus.Pushed, corner.Status);
        AssertClose(new Vector3(0.1f, 0f, 0.1f), corner.Position);
        Assert.Equal(TriangleFieldMoveStatus.Pushed, standing.Status);
        AssertClose(new Vector3(0.5f, 0f, 0.1f), standing.Position);
        Assert.Equal(TriangleFieldMoveStatus.Moved, clear.Status);
    }

    [Fact]
    public void A_mover_with_a_radius_keeps_its_distance_from_a_blocked_neighbour()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare(mask1: 1));

        var result = field.Move(new TriangleFieldMoveRequest(new Vector3(0.9f, 0f, 0.1f), new Vector3(0.4f, 0f, 0.6f), radius: 0.1f, blockingMask: 1));
        var pushedBack = field.Move(new TriangleFieldMoveRequest(new Vector3(0.9f, 0f, 0.1f), new Vector3(0.6f, 0f, 0.55f), radius: 0.1f, blockingMask: 1));

        Assert.Equal(TriangleFieldMoveStatus.Slid, result.Status);
        Assert.Equal(0, result.TriangleIndex);
        Assert.Equal(0.1f, (result.Position.X - result.Position.Z) / MathF.Sqrt(2f), 4);
        Assert.Equal(TriangleFieldMoveStatus.Pushed, pushedBack.Status);
        Assert.Equal(0.1f, (pushedBack.Position.X - pushedBack.Position.Z) / MathF.Sqrt(2f), 4);
    }

    [Fact]
    public void Random_moves_with_a_radius_stay_on_the_field_without_allocating()
    {
        var mesh = CollisionTriangleMeshGridTests.CreateJitteredGrid(8, seed: 13, maxHeight: 0.5f);
        var field = new TriangleMeshCollisionField(mesh, 90f);
        var random = new Random(9);
        var requests = new TriangleFieldMoveRequest[500];

        for (var i = 0; i < requests.Length; i++)
        {
            var start = new Vector3((float)random.NextDouble() * 8f, 0f, (float)random.NextDouble() * 8f);
            var target = start + new Vector3((float)(random.NextDouble() - 0.5) * 6f, 0f, (float)(random.NextDouble() - 0.5) * 6f);
            requests[i] = new TriangleFieldMoveRequest(start, target, -1, (float)random.NextDouble() * 1.5f, (byte)random.Next(0, 2));
        }

        field.Move(requests[0]);
        var results = new TriangleFieldMoveResult[requests.Length];
        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < requests.Length; i++)
        {
            results[i] = field.Move(requests[i]);
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());

        foreach (var result in results)
        {
            Assert.True(mesh.ContainsHorizontal(result.TriangleIndex, result.Position.X, result.Position.Z, mesh.Tolerance * 10f));
        }
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"Expected {expected}, got {actual}.");
    }
}
