#nullable enable
using CasaEngine.Editor.ViewportHandles.Splines;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Editor.ViewportHandles.SplineHandleScene;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0395: the markers of a spline move, and are inserted and deleted without changing the order of the others.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SplineMarkerHandlesTests : IDisposable
{
    private readonly SplineHandleScene _scene = new();
    private readonly SplineHandleTarget _target;
    private readonly Spline _original;

    public SplineMarkerHandlesTests()
    {
        _scene.Spline.AddPoint(new SplinePoint(new Vector3(-0f, 0.1f, 0f)));
        _scene.Spline.AddPoint(new SplinePoint(new Vector3(10f, 0f, 0f)));
        for (int index = 0; index < 4; index++)
        {
            _scene.Spline.AddMarker(new SplineMarker($"m{index}", new Vector3(index * 2f, 1f, -0f), index));
        }

        _original = _scene.Spline.Clone();
        _target = _scene.Target(_scene.AddComponent());
    }

    public void Dispose() => _scene.Dispose();

    private string Order => string.Join(' ', Enumerable.Range(0, _scene.Spline.MarkerCount).Select(index => _scene.Spline.GetMarker(index).Name));

    private void AssertPointsKept()
    {
        Assert.Equal(_original.PointCount, _scene.Spline.PointCount);
        for (int index = 0; index < _original.PointCount; index++)
        {
            Assert.Equal(
                BitConverter.SingleToInt32Bits(_original.GetPoint(index).Position.X), BitConverter.SingleToInt32Bits(_scene.Spline.GetPoint(index).Position.X));
            Assert.Equal(_original.GetPoint(index), _scene.Spline.GetPoint(index));
        }
    }

    private void AssertOneEntry()
    {
        _scene.History.Undo();
        Assert.True(_scene.Spline.ContentEquals(_original));
        Assert.False(_scene.Stack.CanUndo);
    }

    [Fact]
    public void Markers_AreSecondaryHandles()
    {
        ViewportHandle[] markers = Handles(_target).Where(handle => handle.Id.Kind == "marker").ToArray();
        Assert.Equal([0, 1, 2, 3], markers.Select(handle => handle.Id.Index));
        Assert.All(markers, handle => Assert.Equal(ViewportHandleStyle.Secondary, handle.Style));
        Assert.False(_target.TryGetHandle(Marker(4), out _));
    }

    [Fact]
    public void ADrag_ChangesThePositionOnly()
    {
        Assert.True(_scene.Drag(_target, Marker(2), new Vector3(1f, 0f, 0f), new Vector3(5f, 0f, 0f)));

        SplineMarker marker = _scene.Spline.GetMarker(2);
        Assert.Equal(new SplineMarker("m2", new Vector3(9f, 1f, 0f), 2f), marker);
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f), BitConverter.SingleToInt32Bits(marker.Position.Z));
        AssertPointsKept();
        AssertOneEntry();
    }

    [Theory]
    [InlineData(0, "m0 m0 m1 m2 m3", 1f)]
    [InlineData(2, "m0 m1 m2 m2 m3", 5f)]
    [InlineData(3, "m0 m1 m2 m3 m3", 8f)]
    public void Insert_PutsTheNewMarkerJustAfter_AndSelectsIt(int index, string order, float x)
    {
        Assert.True(_scene.Run(_target, ViewportHandleAction.InsertAfterId, Marker(index), out _));

        Assert.Equal(order, Order);
        Assert.Equal(new SplineMarker($"m{index}", new Vector3(x, 1f, 0f), index), _scene.Spline.GetMarker(index + 1));
        Assert.Equal(Marker(index + 1), _scene.Selection.Handle);
        AssertPointsKept();
        AssertOneEntry();
        Assert.Equal(Marker(index), _scene.Selection.Handle);
    }

    [Theory]
    [InlineData(0, "m1 m2 m3", 0)]
    [InlineData(2, "m0 m1 m3", 1)]
    public void Delete_KeepsTheOrder_AndSelectsTheOneBefore(int index, string order, int selected)
    {
        Assert.True(_scene.Run(_target, ViewportHandleAction.DeleteId, Marker(index), out _));

        Assert.Equal(order, Order);
        Assert.Equal(Marker(selected), _scene.Selection.Handle);
        AssertPointsKept();
        AssertOneEntry();
    }

    [Fact]
    public void TheLastMarker_CanGo()
    {
        for (int index = 3; index >= 0; index--)
        {
            Assert.True(_scene.Run(_target, ViewportHandleAction.DeleteId, Marker(index), out _));
        }

        Assert.Equal(0, _scene.Spline.MarkerCount);
        Assert.Null(_scene.Selection.Handle);
        Assert.False(_target.CanExecute(ViewportHandleAction.DeleteId, Marker(0), out _));
    }
}
