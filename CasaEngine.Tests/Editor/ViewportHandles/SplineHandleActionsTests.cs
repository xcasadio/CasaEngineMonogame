#nullable enable
using CasaEngine.Editor.ViewportHandles.Splines;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Editor.ViewportHandles.SplineHandleScene;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0395: insert, delete, open and close a spline, each as one entry that restores the channels and ranges too.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SplineHandleActionsTests : IDisposable
{
    private readonly SplineHandleScene _scene = new();
    private readonly SplineHandleTarget _target;

    public SplineHandleActionsTests()
    {
        float[] x = [0f, 4f, 9f, 15f, 22f, 30f];
        for (int index = 0; index < x.Length; index++)
        {
            _scene.Spline.AddPoint(new SplinePoint(new Vector3(x[index], index % 2, -0f)));
        }

        int width = _scene.Spline.AddChannel("width", 1f);
        for (int index = 0; index < x.Length; index++)
        {
            _scene.Spline.SetChannelValue(width, index, index + 0.1f);
        }

        _scene.Spline.AddRange(new SplineRange("tunnel", new SplineLocation(1, 0.25f), new SplineLocation(4, 0.7f)));
        _scene.Spline.AddMarker(new SplineMarker("m", Vector3.One, 1f));
        _target = _scene.Target(_scene.AddComponent());
    }

    public void Dispose() => _scene.Dispose();

    private Spline Spline => _scene.Spline;

    private void AssertUndoneAsOneEntry(Spline original)
    {
        Spline changed = Spline.Clone();
        _scene.History.Undo();
        Assert.True(Spline.ContentEquals(original));
        Assert.False(_scene.Stack.CanUndo);
        _scene.History.Redo();
        Assert.True(Spline.ContentEquals(changed));
    }

    [Theory]
    [InlineData(SplineInterpolation.Linear)]
    [InlineData(SplineInterpolation.CatmullRom)]
    [InlineData(SplineInterpolation.Bezier)]
    public void InsertAfterPoint3_GivesPoint4OnTheCurve(SplineInterpolation interpolation)
    {
        Spline.Interpolation = interpolation;
        Spline original = Spline.Clone();
        Vector3 expected = Spline.EvaluatePosition(3, 0.5f);

        Assert.True(_scene.Run(_target, ViewportHandleAction.InsertAfterId, Point(3), out _));

        Assert.Equal(7, Spline.PointCount);
        Assert.Equal(expected, Spline.GetPoint(4).Position);
        Assert.Equal(original.GetPoint(4).Position, Spline.GetPoint(5).Position);
        Assert.Equal(Point(4), _scene.Selection.Handle);
        Assert.Equal(3.6f, Spline.GetChannel(0).GetValue(4), 4);
        AssertUndoneAsOneEntry(original);
    }

    [Fact]
    public void InsertAfterTheEndOfAnOpenCurve_GoesOnByTheSameStep()
    {
        Spline original = Spline.Clone();

        Assert.True(_scene.Run(_target, ViewportHandleAction.InsertAfterId, Point(5), out _));

        Assert.Equal(new Vector3(38f, 2f, 0f), Spline.GetPoint(6).Position);
        Assert.Equal(Point(6), _scene.Selection.Handle);
        AssertUndoneAsOneEntry(original);
    }

    [Fact]
    public void InsertAfterTheLastPointOfAClosedCurve_CutsTheJunction()
    {
        Spline.Closed = true;
        Spline original = Spline.Clone();
        Vector3 expected = Spline.EvaluatePosition(5, 0.5f);

        Assert.True(_scene.Run(_target, ViewportHandleAction.InsertAfterId, Point(5), out _));

        Assert.Equal(expected, Spline.GetPoint(6).Position);
        AssertUndoneAsOneEntry(original);
    }

    [Theory]
    [InlineData(0, false, 0)]
    [InlineData(2, false, 1)]
    [InlineData(5, false, 4)]
    [InlineData(0, true, 0)]
    [InlineData(5, true, 4)]
    public void Delete_IsUndoneBitForBit_WithTheChannelsAndRanges(int index, bool closed, int selected)
    {
        Spline.Closed = closed;
        Spline original = Spline.Clone();

        Assert.True(_scene.Run(_target, ViewportHandleAction.DeleteId, Point(index), out _));

        Assert.Equal(5, Spline.PointCount);
        Assert.Equal(5, Spline.GetChannel(0).ValueCount);
        Assert.Equal(Point(selected), _scene.Selection.Handle);
        AssertUndoneAsOneEntry(original);
        Assert.Equal(Point(selected), _scene.Selection.Handle);
    }

    [Theory]
    [InlineData(false, 2, "A spline needs two points.")]
    [InlineData(true, 3, "A closed spline needs three points.")]
    public void TooFewPoints_RefuseTheDelete_WithTheReason(bool closed, int count, string expected)
    {
        while (Spline.PointCount > count)
        {
            Spline.RemovePoint(0);
        }

        Spline.Closed = closed;
        Spline original = Spline.Clone();

        Assert.False(_scene.Run(_target, ViewportHandleAction.DeleteId, Point(0), out string reason));

        Assert.Equal(expected, reason);
        Assert.True(Spline.ContentEquals(original));
        Assert.False(_scene.Stack.CanUndo);
    }

    [Fact]
    public void Close_ShowsTheJunction_AndOpenRemovesIt()
    {
        Spline original = Spline.Clone();
        int lines = Lines(_target).Count;

        Assert.True(_scene.Run(_target, "toggle_closed", null, out _));

        Assert.True(Spline.Closed);
        List<ViewportHandleLine> closed = Lines(_target);
        Assert.Equal(lines + 16, closed.Count);
        Assert.Equal(closed[0].Start, closed[^1].End);

        Assert.True(_scene.Run(_target, "toggle_closed", null, out _));
        Assert.True(Spline.ContentEquals(original));
        _scene.History.Undo();
        _scene.History.Undo();
        Assert.True(Spline.ContentEquals(original));
        Assert.False(_scene.Stack.CanUndo);
    }

    [Fact]
    public void TwoPoints_CannotClose()
    {
        while (Spline.PointCount > 2)
        {
            Spline.RemovePoint(0);
        }

        Assert.False(_target.CanExecute("toggle_closed", null, out string reason));
        Assert.Equal("A closed spline needs three points.", reason);
    }

    [Fact]
    public void WithoutASelectedPoint_InsertAndDeleteAreRefused()
    {
        foreach (string action in new[] { ViewportHandleAction.InsertAfterId, ViewportHandleAction.DeleteId })
        {
            Assert.False(_target.CanExecute(action, null, out string reason));
            Assert.Equal("Select a point or a marker first.", reason);
            Assert.False(_target.CanExecute(action, Point(6), out _));
        }

        Assert.False(_target.CanExecute("unknown", Point(0), out _));
    }
}
