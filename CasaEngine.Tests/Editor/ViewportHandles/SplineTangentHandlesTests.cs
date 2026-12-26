#nullable enable
using CasaEngine.Editor.ViewportHandles.Splines;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Editor.ViewportHandles.SplineHandleScene;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0398: the tangents of the selected point of a Bezier spline.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SplineTangentHandlesTests : IDisposable
{
    private static readonly ViewportHandleId In = new(SplineHandleTarget.TangentInKind, 1);
    private static readonly ViewportHandleId Out = new(SplineHandleTarget.TangentOutKind, 1);

    private readonly SplineHandleScene _scene = new();
    private readonly SplineHandleTarget _target;

    public SplineTangentHandlesTests()
    {
        _scene.Spline.Interpolation = SplineInterpolation.Bezier;
        _scene.Spline.AddPoint(new SplinePoint(Vector3.Zero, Vector3.Zero, new Vector3(1f, 0f, 0f)));
        _scene.Spline.AddPoint(new SplinePoint(new Vector3(10f, 0f, 0f), new Vector3(-2f, 0f, 0f), new Vector3(3f, 0f, 0f)));
        _scene.Spline.AddPoint(new SplinePoint(new Vector3(20f, 0f, 0f), new Vector3(-1f, 0f, 0f), Vector3.Zero));
        _target = _scene.Target(_scene.AddComponent());
    }

    public void Dispose() => _scene.Dispose();

    private SplinePoint Middle => _scene.Spline.GetPoint(1);

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"{expected} expected, {actual} given");

    [Theory]
    [InlineData(SplineInterpolation.CatmullRom)]
    [InlineData(SplineInterpolation.Linear)]
    public void OutsideBezier_ThereIsNoTangent(SplineInterpolation interpolation)
    {
        _scene.Spline.Interpolation = interpolation;

        Assert.All(Handles(_target, Point(1)), handle => Assert.Equal("point", handle.Id.Kind));
        Assert.DoesNotContain(Lines(_target, Point(1)), line => line.Style == ViewportHandleLineStyle.Guide);
        Assert.False(_target.TryGetHandle(In, out _));
        Assert.False(_target.CanExecute("align_tangents", Point(1), out string reason));
        Assert.Contains("Bezier", reason);
    }

    [Fact]
    public void OnlyTheSelectedPoint_ShowsItsTangents()
    {
        Assert.Equal(3, Handles(_target).Count);
        foreach (ViewportHandleId selected in new[] { Point(1), In, Out })
        {
            List<ViewportHandle> handles = Handles(_target, selected);
            Assert.Equal([In, Out], handles.Skip(3).Select(handle => handle.Id));
            Assert.Equal([new Vector3(8f, 0f, 0f), new Vector3(13f, 0f, 0f)], handles.Skip(3).Select(handle => handle.WorldPosition));
            Assert.Equal(2, Lines(_target, selected).Count(line => line.Style == ViewportHandleLineStyle.Guide));
        }
    }

    [Fact]
    public void OpposedTangents_StayOpposed_AndTheOtherKeepsItsLength()
    {
        Spline original = _scene.Spline.Clone();
        Vector3 before = _scene.Spline.EvaluatePosition(1, 0.3f);

        Assert.True(_scene.Drag(_target, Out, new Vector3(-1f, 1f, 0f), new Vector3(-3f, 5f, 0f)));

        Assert.Equal(new Vector3(10f, 0f, 0f), Middle.Position);
        AssertNear(new Vector3(0f, 5f, 0f), Middle.TangentOut);
        AssertNear(new Vector3(0f, -2f, 0f), Middle.TangentIn);
        Assert.NotEqual(before, _scene.Spline.EvaluatePosition(1, 0.3f));

        _scene.History.Undo();
        Assert.True(_scene.Spline.ContentEquals(original));
        Assert.False(_scene.Stack.CanUndo);
    }

    [Fact]
    public void ATangentDraggedThroughZero_KeepsTheOther()
    {
        _scene.Selection.Select(_target.Component, Out);
        Assert.True(_scene.Session.Arm(_target, Out));
        _scene.Session.Move(new Vector3(-3f, 0f, 0f));
        Assert.Equal(Vector3.Zero, Middle.TangentOut);
        Assert.Equal(new Vector3(-2f, 0f, 0f), Middle.TangentIn);

        // Back to the start of the drag: the same bits, and no entry.
        _scene.Session.Move(new Vector3(-2f, 1f, 0f));
        _scene.Session.Move(Vector3.Zero);
        Assert.False(_scene.Session.Commit());
        Assert.False(_scene.Stack.CanUndo);
    }

    [Fact]
    public void BrokenTangents_MoveAlone()
    {
        _scene.Spline.SetPoint(1, Middle with { TangentIn = new Vector3(-2f, 0.01f, 0f) });

        _scene.Drag(_target, In, new Vector3(0f, 0f, 4f));

        Assert.Equal(new Vector3(-2f, 0.01f, 4f), Middle.TangentIn);
        Assert.Equal(new Vector3(3f, 0f, 0f), Middle.TangentOut);
    }

    [Theory]
    [InlineData("point", 3f, 0f, 0f, -2f)]
    [InlineData("tangent_out", 3f, 0f, 0f, -2f)]
    [InlineData("tangent_in", 0f, 3f, -2f, 0f)]
    public void Align_TurnsTheOtherTangent(string kind, float outX, float outZ, float inZ, float inX)
    {
        _scene.Spline.SetPoint(1, Middle with { TangentIn = new Vector3(0f, 0f, -2f) });
        var selected = new ViewportHandleId(kind, 1);

        Assert.True(_scene.Run(_target, "align_tangents", selected, out _));

        AssertNear(new Vector3(outX, 0f, outZ), Middle.TangentOut);
        AssertNear(new Vector3(inX, 0f, inZ), Middle.TangentIn);
        Assert.Equal(selected, _scene.Selection.Handle);

        // Joined again: a drag turns both.
        _scene.Drag(_target, Out, new Vector3(0f, 7f, 0f));
        AssertNear(-Vector3.Normalize(Middle.TangentOut) * 2f, Middle.TangentIn);

        _scene.History.Undo();
        _scene.History.Undo();
        Assert.Equal(new Vector3(0f, 0f, -2f), Middle.TangentIn);
    }

    [Fact]
    public void Align_WithAZeroTangent_MirrorsTheOther_AndRefusesTwoZeros()
    {
        _scene.Spline.SetPoint(1, Middle with { TangentOut = Vector3.Zero });
        Assert.True(_scene.Run(_target, "align_tangents", Out, out _));
        AssertNear(new Vector3(2f, 0f, 0f), Middle.TangentOut);

        _scene.Spline.SetPoint(1, new SplinePoint(Middle.Position));
        Assert.False(_target.CanExecute("align_tangents", Point(1), out string reason));
        Assert.Equal("Both tangents of the point are zero.", reason);
        Assert.False(_target.CanExecute("align_tangents", null, out _));
    }
}
