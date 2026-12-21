using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>Covers the debug drawing of <see cref="TriangleMeshCollisionField"/>.</summary>
public class TriangleMeshCollisionFieldDebugTests
{
    private sealed class RecordingDrawer : IPhysicsDebugDrawer
    {
        public List<(Vector3 From, Vector3 To, Color Color)> Lines { get; } = [];

        public PhysicsDebugDrawModes DebugMode { get; set; }

        public void Draw3dText(ref Vector3 location, string textString)
        {
        }

        public void DrawContactPoint(ref Vector3 pointOnB, ref Vector3 normalOnB, float distance, int lifeTime, Color color)
        {
        }

        public void DrawLine(ref Vector3 from, ref Vector3 to, Color color) => Lines.Add((from, to, color));

        public void ReportErrorWarning(string warningString)
        {
        }

        public int Count(Color color) => Lines.Count(line => line.Color == color);
    }

    [Fact]
    public void Each_edge_is_drawn_once_with_the_shared_edge_enterable()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());
        var drawer = new RecordingDrawer();

        field.DrawDebug(drawer);

        Assert.Equal(5, drawer.Lines.Count);
        Assert.Equal(1, drawer.Count(TriangleMeshCollisionField.EnterableEdgeColor));
        Assert.Equal(4, drawer.Count(TriangleMeshCollisionField.BlockingEdgeColor));
    }

    [Fact]
    public void An_inactive_triangle_blocks_its_shared_edge_and_is_crossed_out()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());
        field.SetTriangleActive(1, false);
        var drawer = new RecordingDrawer();

        field.DrawDebug(drawer);

        Assert.Equal(0, drawer.Count(TriangleMeshCollisionField.EnterableEdgeColor));
        Assert.Equal(5, drawer.Count(TriangleMeshCollisionField.BlockingEdgeColor));
        Assert.Equal(3, drawer.Count(TriangleMeshCollisionField.InactiveTriangleColor));
    }

    [Fact]
    public void The_last_moves_are_drawn_with_their_triangle_and_radius_up_to_the_capacity()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());
        var start = new Vector3(0.8f, 0f, 0.2f);

        field.Move(new TriangleFieldMoveRequest(start, start));
        var drawer = new RecordingDrawer();
        field.DrawDebug(drawer);
        Assert.Equal(3, drawer.Count(TriangleMeshCollisionField.RecentMoveColor));

        field.Move(new TriangleFieldMoveRequest(start, start, radius: 0.1f));
        drawer = new RecordingDrawer();
        field.DrawDebug(drawer);
        Assert.Equal(3 + 3 + 16, drawer.Count(TriangleMeshCollisionField.RecentMoveColor));

        for (var i = 0; i < TriangleMeshCollisionField.RecentMoveCapacity + 2; i++)
        {
            field.Move(new TriangleFieldMoveRequest(start, start));
        }

        Assert.Equal(TriangleMeshCollisionField.RecentMoveCapacity, field.RecentMoveCount);
        field.ClearRecentMoves();
        Assert.Equal(0, field.RecentMoveCount);
    }

    [Fact]
    public void A_group_whose_collision_is_disabled_is_crossed_out_in_purple()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare(group1: 1));
        var drawer = new RecordingDrawer();
        field.DrawDebug(drawer);
        Assert.Equal(0, drawer.Count(TriangleMeshCollisionField.CollisionDisabledTriangleColor));
        Assert.Equal(1, drawer.Count(TriangleMeshCollisionField.EnterableEdgeColor));

        field.SetGroupCollisionEnabled(1, false);
        drawer = new RecordingDrawer();
        field.DrawDebug(drawer);

        //  A star of three lines on triangle 1, and the shared edge becomes a wall.
        Assert.Equal(3, drawer.Count(TriangleMeshCollisionField.CollisionDisabledTriangleColor));
        Assert.Equal(0, drawer.Count(TriangleMeshCollisionField.EnterableEdgeColor));
        Assert.Equal(0, drawer.Count(TriangleMeshCollisionField.InactiveTriangleColor));
    }

    [Fact]
    public void A_fallback_triangle_gets_a_cyan_star()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());
        field.SetTriangleFallback(0, true);
        var drawer = new RecordingDrawer();

        field.DrawDebug(drawer);

        Assert.Equal(3, drawer.Count(TriangleMeshCollisionField.FallbackTriangleColor));
        //  A fallback triangle stays enterable.
        Assert.Equal(1, drawer.Count(TriangleMeshCollisionField.EnterableEdgeColor));
    }

    [Fact]
    public void The_physics_debug_view_draws_only_a_triangle_field()
    {
        var drawer = new RecordingDrawer();

        PhysicsDebugViewRendererComponent.DrawCollisionField(null, drawer);
        PhysicsDebugViewRendererComponent.DrawCollisionField(new World { CollisionField = new HeightGridCollisionField(Vector3.Zero, 1f, 1, 1, new[] { 0f }) }, drawer);
        Assert.Empty(drawer.Lines);

        PhysicsDebugViewRendererComponent.DrawCollisionField(new World { CollisionField = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare()) }, drawer);
        Assert.Equal(5, drawer.Lines.Count);
    }
}
