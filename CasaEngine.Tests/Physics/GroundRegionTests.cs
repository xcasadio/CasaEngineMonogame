using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Regions;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// Ground regions (ADR-0285): membership of a point in a polygon projected along an up axis, the border included, and the query
/// that returns the first active region in the order of addition. The expected values are worked out by hand.
/// </summary>
public sealed class GroundRegionTests
{
    //  A square [0, 4] x [0, 4] on the XY plane (Z up).
    private static readonly Vector3[] Square =
    [
        new(0f, 0f, 0f), new(4f, 0f, 0f), new(4f, 4f, 0f), new(0f, 4f, 0f),
    ];

    //  An L: the square [0, 4] x [0, 4] without the corner [2, 4] x [2, 4].
    private static readonly Vector3[] LShape =
    [
        new(0f, 0f, 0f), new(4f, 0f, 0f), new(4f, 2f, 0f), new(2f, 2f, 0f), new(2f, 4f, 0f), new(0f, 4f, 0f),
    ];

    private static GroundRegion Add(GroundRegionSystem system, int id, Vector3[] vertices, Vector3? up = null, bool active = true)
        => system.Add(id, vertices, up ?? Vector3.UnitZ, active);

    [Fact]
    public void Square_ContainsInsideAndRejectsOutside()
    {
        var region = Add(new GroundRegionSystem(), 1, Square);

        Assert.True(GroundRegionSystem.Contains(region, new Vector3(2f, 2f, 0f)));
        Assert.True(GroundRegionSystem.Contains(region, new Vector3(0.1f, 3.9f, 0f)));
        Assert.False(GroundRegionSystem.Contains(region, new Vector3(-0.1f, 2f, 0f)));
        Assert.False(GroundRegionSystem.Contains(region, new Vector3(2f, 4.1f, 0f)));
        Assert.False(GroundRegionSystem.Contains(region, new Vector3(5f, 5f, 0f)));
    }

    [Fact]
    public void Triangle_ContainsItsInteriorOnly()
    {
        var region = Add(
            new GroundRegionSystem(), 1, [new Vector3(0f, 0f, 0f), new Vector3(4f, 0f, 0f), new Vector3(0f, 4f, 0f)]);

        Assert.True(GroundRegionSystem.Contains(region, new Vector3(1f, 1f, 0f)));
        Assert.False(GroundRegionSystem.Contains(region, new Vector3(3f, 3f, 0f)));
        Assert.False(GroundRegionSystem.Contains(region, new Vector3(-1f, 1f, 0f)));
    }

    [Fact]
    public void ConcavePolygon_ExcludesTheNotch()
    {
        var region = Add(new GroundRegionSystem(), 1, LShape);

        Assert.True(GroundRegionSystem.Contains(region, new Vector3(1f, 3f, 0f)));
        Assert.True(GroundRegionSystem.Contains(region, new Vector3(3f, 1f, 0f)));
        Assert.True(GroundRegionSystem.Contains(region, new Vector3(1f, 1f, 0f)));
        Assert.False(GroundRegionSystem.Contains(region, new Vector3(3f, 3f, 0f)));
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(4f, 4f)]
    [InlineData(2f, 0f)]
    [InlineData(4f, 1.5f)]
    [InlineData(0f, 3f)]
    public void TheBorderCountsAsInside_VerticesAndEdges(float x, float y)
    {
        var region = Add(new GroundRegionSystem(), 1, Square);

        Assert.True(GroundRegionSystem.Contains(region, new Vector3(x, y, 0f)));
    }

    [Fact]
    public void TheBorderCountsAsInside_ForAReflexVertexAndAnInnerEdge()
    {
        var region = Add(new GroundRegionSystem(), 1, LShape);

        Assert.True(GroundRegionSystem.Contains(region, new Vector3(2f, 2f, 0f)));
        Assert.True(GroundRegionSystem.Contains(region, new Vector3(3f, 2f, 0f)));
        Assert.True(GroundRegionSystem.Contains(region, new Vector3(2f, 3f, 0f)));
        Assert.False(GroundRegionSystem.Contains(region, new Vector3(2.01f, 2.01f, 0f)));
    }

    [Fact]
    public void TheHeightOfThePointIsIgnored()
    {
        var region = Add(new GroundRegionSystem(), 1, Square);

        Assert.True(GroundRegionSystem.Contains(region, new Vector3(2f, 2f, 100f)));
        Assert.True(GroundRegionSystem.Contains(region, new Vector3(2f, 2f, -100f)));
    }

    [Fact]
    public void UpAxisY_ProjectsOnTheXZPlane()
    {
        //  A square [0, 4] x [0, 4] on the XZ plane, at height 7.
        var region = Add(
            new GroundRegionSystem(), 1,
            [new Vector3(0f, 7f, 0f), new Vector3(4f, 7f, 0f), new Vector3(4f, 7f, 4f), new Vector3(0f, 7f, 4f)],
            Vector3.UnitY);

        Assert.True(GroundRegionSystem.Contains(region, new Vector3(2f, 0f, 2f)));
        Assert.True(GroundRegionSystem.Contains(region, new Vector3(4f, 50f, 4f)));
        Assert.False(GroundRegionSystem.Contains(region, new Vector3(2f, 7f, 5f)));
        Assert.False(GroundRegionSystem.Contains(region, new Vector3(5f, 7f, 2f)));
        //  A point inside in X and Y only: along Y the height is ignored, but Z is a horizontal axis here.
        Assert.False(GroundRegionSystem.Contains(region, new Vector3(2f, 2f, 6f)));
    }

    [Fact]
    public void UpAxisZ_IgnoresZButNotY()
    {
        var region = Add(new GroundRegionSystem(), 1, Square, Vector3.UnitZ);

        Assert.True(GroundRegionSystem.Contains(region, new Vector3(2f, 2f, 9f)));
        Assert.False(GroundRegionSystem.Contains(region, new Vector3(2f, 6f, 0f)));
    }

    [Fact]
    public void UpAxis_IsNormalized_AndAnInclinedAxisWorks()
    {
        var system = new GroundRegionSystem();
        var region = Add(system, 1, Square, new Vector3(0f, 0f, 5f));

        Assert.Equal(Vector3.UnitZ, region.Up);
        Assert.True(GroundRegionSystem.Contains(region, new Vector3(2f, 2f, 0f)));

        //  A plane tilted by 45 degrees around X: the up axis is (0, -sin, cos). The polygon is the square mapped onto it.
        var up = Vector3.Normalize(new Vector3(0f, -1f, 1f));
        var edgeY = Vector3.Normalize(new Vector3(0f, 1f, 1f)) * 4f;
        var tilted = Add(
            system, 2, [Vector3.Zero, new Vector3(4f, 0f, 0f), new Vector3(4f, 0f, 0f) + edgeY, edgeY], up);

        Assert.True(GroundRegionSystem.Contains(tilted, new Vector3(2f, 0f, 0f) + edgeY * 0.5f));
        Assert.True(GroundRegionSystem.Contains(tilted, new Vector3(2f, 0f, 0f) + edgeY * 0.5f + up * 10f));
        Assert.False(GroundRegionSystem.Contains(tilted, new Vector3(2f, 0f, 0f) + edgeY * 1.5f));
    }

    [Fact]
    public void TryFindFirstContaining_ReturnsTheFirstInTheOrderOfAddition()
    {
        var system = new GroundRegionSystem();
        Add(system, 30, Square);
        Add(system, 10, Square);
        Add(system, 20, [new Vector3(10f, 10f, 0f), new Vector3(12f, 10f, 0f), new Vector3(12f, 12f, 0f)]);

        Assert.True(system.TryFindFirstContaining(new Vector3(1f, 1f, 0f), out var first));
        //  Not the lowest id: the first added.
        Assert.Equal(30, first.Id);
        Assert.True(system.TryFindFirstContaining(new Vector3(11.5f, 10.5f, 0f), out var other));
        Assert.Equal(20, other.Id);
        Assert.False(system.TryFindFirstContaining(new Vector3(8f, 8f, 0f), out var none));
        Assert.Null(none);
    }

    [Fact]
    public void AnInactiveRegionIsIgnored_UntilItIsActivated()
    {
        var system = new GroundRegionSystem();
        Add(system, 1, Square, active: false);
        Add(system, 2, Square);
        var point = new Vector3(1f, 1f, 0f);

        Assert.True(system.TryFindFirstContaining(point, out var found));
        Assert.Equal(2, found.Id);

        system.SetActive(1, true);
        Assert.True(system.TryFindFirstContaining(point, out found));
        Assert.Equal(1, found.Id);

        system.SetActive(1, false);
        system.SetActive(2, false);
        Assert.False(system.TryFindFirstContaining(point, out _));
    }

    [Fact]
    public void RemoveAndClear_AndTryGet()
    {
        var system = new GroundRegionSystem();
        Add(system, 1, Square);
        Add(system, 2, Square);

        Assert.Equal(2, system.Count);
        Assert.True(system.TryGet(2, out var region));
        Assert.Equal(2, region.Id);
        Assert.False(system.TryGet(3, out _));
        Assert.True(system.Contains(1));

        Assert.True(system.Remove(1));
        Assert.False(system.Remove(1));
        Assert.Equal([2], system.Regions.Select(r => r.Id));

        system.Clear();
        Assert.Equal(0, system.Count);
        Assert.False(system.TryFindFirstContaining(new Vector3(1f, 1f, 0f), out _));
    }

    [Fact]
    public void AReAddedRegionGoesToTheEnd()
    {
        var system = new GroundRegionSystem();
        Add(system, 1, Square);
        Add(system, 2, Square);
        system.Remove(1);
        Add(system, 1, Square);

        Assert.True(system.TryFindFirstContaining(new Vector3(1f, 1f, 0f), out var found));
        Assert.Equal(2, found.Id);
    }

    [Fact]
    public void TheVerticesAreCopied()
    {
        var vertices = (Vector3[])Square.Clone();
        var region = Add(new GroundRegionSystem(), 1, vertices);
        vertices[0] = new Vector3(100f, 100f, 0f);

        Assert.Equal(Square[0], region.Vertices[0]);
        Assert.True(GroundRegionSystem.Contains(region, new Vector3(1f, 1f, 0f)));
    }

    [Fact]
    public void InvalidArguments_AreRefused()
    {
        var system = new GroundRegionSystem();
        Add(system, 1, Square);

        Assert.Throws<ArgumentNullException>(() => system.Add(2, null!, Vector3.UnitZ));
        Assert.Throws<ArgumentOutOfRangeException>(() => system.Add(2, [Vector3.Zero, Vector3.UnitX], Vector3.UnitZ));
        Assert.Throws<ArgumentOutOfRangeException>(() => system.Add(2, Square, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => system.Add(2, Square, new Vector3(float.NaN, 0f, 1f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => system.Add(2, Square, new Vector3(0f, float.PositiveInfinity, 1f)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => system.Add(2, [Vector3.Zero, Vector3.UnitX, new Vector3(0f, float.NaN, 0f)], Vector3.UnitZ));
        Assert.Throws<ArgumentException>(() => system.Add(1, Square, Vector3.UnitZ));
        Assert.Throws<ArgumentException>(() => system.SetActive(9, true));
        Assert.Throws<ArgumentNullException>(() => GroundRegionSystem.Contains(null!, Vector3.Zero));
        //  Nothing was added by the refused calls.
        Assert.Equal(1, system.Count);
    }

    [Fact]
    public void WorldGroundRegions_AreEmptiedByClear_AndNotByClearEntities()
    {
        var world = new World();
        Add(world.GroundRegions, 1, Square);

        world.ClearEntities(true);
        Assert.Equal(1, world.GroundRegions.Count);

        world.Clear();
        Assert.Equal(0, world.GroundRegions.Count);
    }

    [Fact]
    public void TryFindFirstContaining_DoesNotAllocate()
    {
        var system = new GroundRegionSystem();
        Add(system, 1, LShape);
        Add(system, 2, Square, Vector3.UnitY);
        var inside = new Vector3(1f, 3f, 0f);
        var outside = new Vector3(30f, 30f, 0f);
        system.TryFindFirstContaining(inside, out _);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            system.TryFindFirstContaining(inside, out _);
            system.TryFindFirstContaining(outside, out _);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void DrawDebug_DrawsOneLinePerEdge_InAColorThatTellsActive()
    {
        var system = new GroundRegionSystem();
        Add(system, 1, Square);
        Add(system, 2, LShape, active: false);
        var drawer = new RecordingDrawer();

        system.DrawDebug(drawer);

        //  Four edges for the square, six for the L, each polygon closed.
        Assert.Equal(4 + 6, drawer.Lines.Count);
        var square = drawer.Lines.Take(4).ToList();
        var l = drawer.Lines.Skip(4).ToList();
        Assert.All(square, line => Assert.Equal(square[0].Color, line.Color));
        Assert.All(l, line => Assert.Equal(l[0].Color, line.Color));
        Assert.NotEqual(square[0].Color, l[0].Color);
        //  The edges follow the vertices, the last one going back to the first.
        Assert.Equal((Square[3], Square[0]), (square[0].From, square[0].To));
        Assert.Equal((Square[0], Square[1]), (square[1].From, square[1].To));
        Assert.Equal((Square[2], Square[3]), (square[3].From, square[3].To));

        //  Activating the second region gives it the color of the first.
        system.SetActive(2, true);
        drawer.Lines.Clear();
        system.DrawDebug(drawer);
        Assert.Equal(drawer.Lines[0].Color, drawer.Lines[4].Color);
    }

    [Fact]
    public void DrawDebug_IsCalledByThePhysicsDebugView_WhateverTheCollisionField()
    {
        var world = new World();
        Add(world.GroundRegions, 1, Square);
        var drawer = new RecordingDrawer();

        //  No collision field at all: the regions are drawn.
        PhysicsDebugViewRendererComponent.DrawCollisionField(world, drawer);
        Assert.Equal(4, drawer.Lines.Count);

        //  A field of triangles: the regions are drawn after the field, four more lines than the field alone.
        var bare = new World { CollisionField = new TriangleMeshCollisionField(OneTriangle()) };
        drawer.Lines.Clear();
        PhysicsDebugViewRendererComponent.DrawCollisionField(bare, drawer);
        int fieldLines = drawer.Lines.Count;
        drawer.Lines.Clear();
        world.CollisionField = new TriangleMeshCollisionField(OneTriangle());
        PhysicsDebugViewRendererComponent.DrawCollisionField(world, drawer);
        Assert.Equal(fieldLines + 4, drawer.Lines.Count);
    }

    [Fact]
    public void DrawDebug_DoesNotAllocate()
    {
        var system = new GroundRegionSystem();
        Add(system, 1, LShape);
        Add(system, 2, Square, active: false);
        var drawer = new RecordingDrawer();
        drawer.Lines.Capacity = 64;
        system.DrawDebug(drawer);
        drawer.Lines.Clear();

        var before = GC.GetAllocatedBytesForCurrentThread();
        var drawn = 0;
        for (var i = 0; i < 100; i++)
        {
            drawer.Lines.Clear();
            system.DrawDebug(drawer);
            drawn += drawer.Lines.Count;
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(1000, drawn);
    }

    private static CollisionTriangleMesh OneTriangle()
    {
        var vertices = new List<Vector3> { new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 0f) };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2) };
        return new CollisionTriangleMesh(vertices, CollisionTriangleMeshNeighbours.Compute(vertices, triangles, Vector3.UnitZ), Vector3.UnitZ);
    }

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
    }
}
