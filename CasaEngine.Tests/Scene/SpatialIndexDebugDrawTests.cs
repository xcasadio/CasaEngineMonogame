using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>What <c>draw.spatial_index</c> draws: the twelve edges of the box the index keeps for each entity.</summary>
public sealed class SpatialIndexDebugDrawTests
{
    private readonly FlatWorldSpatialIndex _index = new();
    private readonly Line3dRendererComponent _lines = CreateLines();

    [Fact]
    public void EachEntity_IsDrawnAsTheTwelveEdgesOfItsBox()
    {
        var min = new Vector3(1f, 2f, 3f);
        var max = new Vector3(5f, 8f, 11f);
        _index.Add(new Entity(), new BoundingBox(min, max));

        _index.DebugDraw(_lines);

        var edges = Edges();
        Assert.Equal(12, edges.Distinct().Count());
        Assert.Equal(12, edges.Count);
        Assert.All(edges, edge =>
        {
            // Along one axis only, from the low to the high side of the box, on its surface.
            var along = edge.End - edge.Start;
            Assert.Single(new[] { along.X, along.Y, along.Z }, length => length != 0f);
            foreach (var point in new[] { edge.Start, edge.End })
            {
                Assert.True(point.X == min.X || point.X == max.X);
                Assert.True(point.Y == min.Y || point.Y == max.Y);
                Assert.True(point.Z == min.Z || point.Z == max.Z);
            }
        });
    }

    [Fact]
    public void TheBoxDrawn_IsTheOneTheIndexHas_NotTheOneTheEntityHad()
    {
        var entity = new Entity();
        _index.Add(entity, new BoundingBox(Vector3.Zero, Vector3.One));
        _index.Move(entity, new BoundingBox(new Vector3(100f), new Vector3(102f)));

        _index.DebugDraw(_lines);

        Assert.All(Edges(), edge => Assert.InRange(edge.Start.X, 100f, 102f));
    }

    [Fact]
    public void ARemovedEntity_IsNotDrawn()
    {
        var entity = new Entity();
        _index.Add(entity, new BoundingBox(Vector3.Zero, Vector3.One));
        _index.Add(new Entity(), new BoundingBox(Vector3.Zero, Vector3.One));
        _index.Remove(entity);

        _index.DebugDraw(_lines);

        Assert.Equal(12, _lines.PendingLineCount);
    }

    [Fact]
    public void TheLinesBeyondTheLimitOfAView_AreCountedAsLost()
    {
        const int entities = 4200;
        for (int i = 0; i < entities; i++)
        {
            _index.Add(new Entity(), new BoundingBox(Vector3.Zero, Vector3.One));
        }

        _index.DebugDraw(_lines);

        Assert.Equal(Line3dRendererComponent.MaximumLinesPerView, _lines.PendingLineCount);
        Assert.Equal(entities * 12 - Line3dRendererComponent.MaximumLinesPerView, _lines.FrameDroppedLineCount);
    }

    private List<(Vector3 Start, Vector3 End)> Edges()
    {
        var edges = new List<(Vector3, Vector3)>();
        var queued = (IEnumerable)typeof(Line3dRendererComponent)
            .GetField("_lines", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_lines)!;
        foreach (var line in queued)
        {
            var type = line.GetType();
            edges.Add(((Vector3)type.GetProperty("Start")!.GetValue(line)!, (Vector3)type.GetProperty("End")!.GetValue(line)!));
        }

        return edges;
    }

    //  A game without its constructor, so no window: the component only needs the component list (as in Line3dRendererTests).
    private static Line3dRendererComponent CreateLines()
    {
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, new GameComponentCollection());
        return new Line3dRendererComponent(game);
    }
}
