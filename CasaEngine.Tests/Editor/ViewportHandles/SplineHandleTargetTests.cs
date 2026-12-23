#nullable enable
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Editor.ViewportHandles.SplineHandleScene;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0398: the points and the line of a spline component, and the edit of its shared asset.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SplineHandleTargetTests : IDisposable
{
    private readonly SplineHandleScene _scene = new();

    public SplineHandleTargetTests()
    {
        _scene.Spline.AddPoint(new SplinePoint(new Vector3(-0f, 0.1f, 1e-20f)));
        _scene.Spline.AddPoint(new SplinePoint(new Vector3(4f, -0f, 0.3f)));
        _scene.Spline.AddPoint(new SplinePoint(new Vector3(8f, 0f, 5f)));
    }

    public void Dispose() => _scene.Dispose();

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"{expected} expected, {actual} given");

    private static void AssertBits(float expected, float actual)
        => Assert.Equal(BitConverter.SingleToInt32Bits(expected), BitConverter.SingleToInt32Bits(actual));

    [Fact]
    public void AMovedTurnedAndScaledComponent_FollowsThePointer()
    {
        SplineComponent component = _scene.AddComponent();
        component.LocalPosition = new Vector3(100f, -20f, 3f);
        component.LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.7f, 0.3f, -0.2f);
        component.LocalScale = new Vector3(2f, 0.5f, 3f);
        var target = _scene.Target(component);
        Matrix world = component.WorldMatrixWithScale;
        Vector3 local = _scene.Spline.GetPoint(1).Position;
        Vector3 before = Handles(target)[1].WorldPosition;
        AssertNear(Vector3.Transform(local, world), before);

        var delta = new Vector3(3f, 1f, -2f);
        Assert.True(_scene.Drag(target, Point(1), delta * 0.5f, delta));

        AssertNear(before + delta, Handles(target)[1].WorldPosition);
        AssertNear(Vector3.Transform(before + delta, Matrix.Invert(world)), _scene.Spline.GetPoint(1).Position);
        Assert.True(target.TryGetHandle(Point(1), out ViewportHandle handle));
        AssertNear(before + delta, handle.WorldPosition);
    }

    [Fact]
    public void ADragOnOneAxis_KeepsTheBitsOfTheOthers_AndUndoRestoresThemAll()
    {
        SplineComponent component = _scene.AddComponent();
        component.LocalPosition = new Vector3(7f, 0.1f, -3f);
        var target = _scene.Target(component);
        Spline original = _scene.Spline.Clone();

        Assert.True(_scene.Drag(target, Point(1), new Vector3(0f, 0f, 0.7f), new Vector3(0f, 0f, 1.3f)));

        SplinePoint moved = _scene.Spline.GetPoint(1);
        AssertBits(4f, moved.Position.X);
        AssertBits(-0f, moved.Position.Y);
        AssertBits(0.3f + 1.3f, moved.Position.Z);
        Assert.Equal(original.GetPoint(0), _scene.Spline.GetPoint(0));
        Assert.Equal(original.GetPoint(2), _scene.Spline.GetPoint(2));

        _scene.History.Undo();
        Assert.True(_scene.Spline.ContentEquals(original));
        _scene.History.Redo();
        AssertBits(0.3f + 1.3f, _scene.Spline.GetPoint(1).Position.Z);
        Assert.Equal("Curve", Assert.Single(_scene.Pending.GetModifiedAssets()).Name);
    }

    [Fact]
    public void AZeroScale_ShowsHandlesThatCannotMove()
    {
        SplineComponent component = _scene.AddComponent();
        component.LocalScale = new Vector3(1f, 0f, 1f);
        var target = _scene.Target(component);

        Assert.Equal(3, Handles(target).Count);
        Assert.All(Handles(target), handle => Assert.False(handle.CanMove));
        Assert.False(_scene.Session.Arm(target, Point(1)));
    }

    [Fact]
    public void AComponentWithoutSpline_HasNoTarget()
    {
        Assert.True(_scene.Registry.TryGetProvider(typeof(SplineComponent), out var provider));
        Assert.Null(provider.CreateTarget(new SplineComponent()));

        // The spline taken away from a target in use.
        SplineComponent component = _scene.AddComponent();
        var target = _scene.Target(component);
        long version = target.Version;
        component.SplineAssetId = Guid.Empty;
        Assert.NotEqual(version, target.Version);
        Assert.Empty(Handles(target));
        Assert.Empty(Lines(target));
        Assert.False(target.TryGetHandle(Point(0), out _));
        Assert.False(target.CanExecute(ViewportHandleAction.DeleteId, Point(0), out string reason));
        Assert.Equal("The component has no spline.", reason);
    }

    [Fact]
    public void AConsumer_SeesPreviewsThenOneEnd()
    {
        SplineComponent component = _scene.AddComponent();
        var kinds = new List<SplineChangeKind>();
        component.SplineChanged += (_, kind) => kinds.Add(kind);
        var target = _scene.Target(component);

        _scene.Drag(target, Point(0), Vector3.UnitX, Vector3.UnitX * 2f);
        Assert.Equal([SplineChangeKind.Preview, SplineChangeKind.Preview, SplineChangeKind.Committed], kinds);
        Assert.False(component.IsEditing);

        kinds.Clear();
        _scene.History.Undo();
        Assert.Equal([SplineChangeKind.Committed], kinds);
    }

    [Fact]
    public void ACancelledDrag_RestoresTheBits_AndReportsIt()
    {
        SplineComponent component = _scene.AddComponent();
        var target = _scene.Target(component);
        Spline original = _scene.Spline.Clone();
        var kinds = new List<SplineChangeKind>();
        component.SplineChanged += (_, kind) => kinds.Add(kind);

        Assert.True(_scene.Session.Arm(target, Point(2)));
        _scene.Session.Move(new Vector3(0.1f, 0.2f, 0.3f));
        _scene.Session.Cancel();

        Assert.True(_scene.Spline.ContentEquals(original));
        Assert.Equal(SplineChangeKind.Cancelled, kinds[^1]);
        Assert.False(_scene.Spline.IsEditing);
        Assert.False(_scene.Stack.CanUndo);
    }

    [Fact]
    public void ARuntimeSpline_IsShownAndCannotBeEdited()
    {
        SplineComponent component = _scene.AddComponent();
        component.RuntimeSpline = _scene.Spline.Clone();
        var target = _scene.Target(component);

        Assert.Equal(3, Handles(target).Count);
        Assert.NotEmpty(Lines(target));
        Assert.All(Handles(target), handle => Assert.False(handle.CanMove));
        Assert.Null(target.SharedAsset);
        foreach (var action in target.Actions)
        {
            Assert.False(target.CanExecute(action.Id, Point(1), out string reason));
            Assert.Contains("set by code", reason);
        }
    }

    [Fact]
    public void TwoComponentsOnTheSameSpline_BothFollow()
    {
        SplineComponent first = _scene.AddComponent();
        SplineComponent second = _scene.AddComponent();
        second.LocalPosition = new Vector3(0f, 0f, 50f);
        second.LocalScale = new Vector3(2f);
        var firstTarget = _scene.Target(first);
        var secondTarget = _scene.Target(second);
        long version = secondTarget.Version;

        _scene.Drag(firstTarget, Point(1), Vector3.UnitX);

        Assert.NotEqual(version, secondTarget.Version);
        AssertNear(new Vector3(10f, 0f, 50.6f), Handles(secondTarget)[1].WorldPosition);
        Assert.Equal(firstTarget.SharedAsset!.AssetId, secondTarget.SharedAsset!.AssetId);
    }

    [Fact]
    public void TheLine_FollowsTheCurve_AndColoursTheRanges()
    {
        _scene.Spline.AddRange(new SplineRange("tunnel", new SplineLocation(1, 0f), new SplineLocation(1, 0.5f)));
        _scene.Spline.AddRange(new SplineRange("short", new SplineLocation(0, 0.01f), new SplineLocation(0, 0.011f)));
        SplineComponent component = _scene.AddComponent();
        var target = _scene.Target(component);

        List<ViewportHandleLine> lines = Lines(target);

        Assert.Equal(32, lines.Count);
        for (int index = 1; index < lines.Count; index++)
        {
            Assert.Equal(lines[index - 1].End, lines[index].Start);
        }

        int[] highlighted = Enumerable.Range(0, 32).Where(index => lines[index].Style == ViewportHandleLineStyle.Highlight).ToArray();
        Assert.Equal([0, 16, 17, 18, 19, 20, 21, 22, 23], highlighted);

        _scene.Spline.Closed = true;
        Assert.Equal(48, Lines(target).Count);
    }

    [Fact]
    public void AVeryLongCurve_StaysUnderTheLineLimit()
    {
        for (int index = 0; index < 1000; index++)
        {
            _scene.Spline.AddPoint(new SplinePoint(new Vector3(index, 0f, 0f)));
        }

        Assert.InRange(Lines(_scene.Target(_scene.AddComponent())).Count, 1002, 8192);
    }

    [Fact]
    public void ADisposedTarget_LeavesNoOpenEdit()
    {
        var target = _scene.Target(_scene.AddComponent());
        target.BeginEdit();
        target.Dispose();
        Assert.False(_scene.Spline.IsEditing);
    }
}
