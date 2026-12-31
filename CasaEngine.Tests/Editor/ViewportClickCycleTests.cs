#nullable enable
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Editor.ViewportHandles;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0592: a click repeated at the same place passes to the object behind.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportClickCycleTests : IDisposable
{
    private readonly World _world = new() { Name = "Level" };
    private readonly ViewportSelectionRig _rig;
    private readonly Entity _a;
    private readonly Entity _b;
    private readonly Entity _c;

    public ViewportClickCycleTests()
    {
        _rig = new ViewportSelectionRig(_world);
        _a = Add("A", 10);
        _b = Add("B", 0);
        _c = Add("C", -10);
    }

    public void Dispose() => _rig.Dispose();

    // On the line of the middle of the view: the camera is at z = 50.
    private Entity Add(string name, float z = 0, float x = 0)
    {
        var entity = ViewportSelectionRig.NewEntity(name, new Vector3(x, 0, z));
        _rig.Add(entity);
        return entity;
    }

    private static Vector2 Beside(float pixels) => ViewportSelectionRig.Middle + new Vector2(pixels, 0);

    [Fact]
    public void RepeatedClicks_GoBehind_AndComeBackToTheFirst()
    {
        foreach (var expected in new[] { _a, _b, _c, _a })
        {
            _rig.Click();
            _rig.AssertSelection(expected);
        }
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(5, false)]
    public void TheSamePlace_IsCloserThanTheDragThreshold(int pixels, bool behind)
    {
        _rig.Click();

        _rig.Click(at: Beside(pixels));

        _rig.AssertSelection(behind ? _b : _a);
    }

    [Fact]
    public void TheDragThreshold_IsThatOfThePreference()
    {
        _rig.Controller.ClickThresholdPixels = 8f;
        _rig.Click();

        _rig.Click(at: Beside(5));

        _rig.AssertSelection(_b);
    }

    [Fact]
    public void SmallSteps_CannotDriftAwayFromTheFirstClick()
    {
        _rig.Click();
        _rig.Click(at: Beside(3));

        _rig.Click(at: Beside(6));

        _rig.AssertSelection(_a);
    }

    [Fact]
    public void AMovedCamera_StartsAgain()
    {
        _rig.Click();
        var view = ViewportClickRig.PickView.View * Matrix.CreateTranslation(0.001f, 0, 0);

        _rig.Click(view: ViewportClickRig.PickView with { View = view });

        _rig.AssertSelection(_a);
    }

    [Fact]
    public void AZoomedTwoDimensionalView_StartsAgain()
    {
        _rig.Click();
        var projection = Matrix.CreatePerspectiveFieldOfView(0.99f, 800f / 600f, 0.1f, 10000f);

        _rig.Click(view: ViewportClickRig.PickView with { Projection = projection });

        _rig.AssertSelection(_a);
    }

    // The click with a modifier takes nothing, so the selection alone would let the series go on.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AClickWithAModifier_EndsTheSeries(bool add, bool remove)
    {
        _rig.Click();
        _rig.Click(add, remove, at: new Vector2(20, 20));

        _rig.Click();

        _rig.AssertSelection(_a);
    }

    [Fact]
    public void AGizmoGesture_EvenCancelled_EndsTheSeries()
    {
        _rig.Click();
        _rig.Gizmo.ActiveAxis = GizmoAxis.X;
        ViewportSelectionRig.Call(_rig.Controller, "BeginManipulationIfNeeded", ViewportSelectionRig.Middle);
        ViewportSelectionRig.Call(_rig.Controller, "CancelManipulation");
        _rig.Gizmo.ActiveAxis = GizmoAxis.None;

        _rig.Click();

        _rig.AssertSelection(_a);
    }

    [Fact]
    public void AClickElsewhere_EndsTheSeries()
    {
        _rig.Click();
        _rig.Click(at: new Vector2(20, 20));
        _rig.Select(_a);

        _rig.Click();

        _rig.AssertSelection(_a);
    }

    [Fact]
    public void AChoiceInTheHierarchy_EndsTheSeries()
    {
        _rig.Click();
        _rig.Select(_c);
        _rig.Select(_a);

        _rig.Click();

        _rig.AssertSelection(_a);
    }

    [Fact]
    public void TheEditorGivingTheSelectionBack_DoesNotEndTheSeries()
    {
        _rig.Click();
        _rig.Panel.SetSelectedEntity(_a);

        _rig.Click();

        _rig.AssertSelection(_b);
    }

    [Fact]
    public void ADeletion_EndsTheSeries()
    {
        _rig.Click();
        _rig.Remove(_c);

        _rig.Click();

        _rig.AssertSelection(_a);
    }

    [Fact]
    public void AnotherWorld_EndsTheSeries()
    {
        _rig.Click();
        _rig.Controller.ResetWorld(_world);
        _rig.Select(_a);

        _rig.Click();

        _rig.AssertSelection(_a);
    }

    [Fact]
    public void ASelectionChangedOtherwise_EndsTheSeries()
    {
        _rig.Click();
        _rig.Component.AddToSelection(_c.RootComponent!);

        _rig.Click();

        _rig.AssertSelection(_a);
    }

    [Fact]
    public void AGizmoAxisUnderThePointer_DoesNotGoBehind()
    {
        _rig.Click();
        _rig.Gizmo.ActiveAxis = GizmoAxis.X;

        _rig.Click();

        _rig.AssertSelection(_a);
    }

    [Fact]
    public void ASingleObjectUnderThePointer_KeepsItsSelectedHandle()
    {
        var component = new FakeHandleComponent { Asset = new FakeHandleAsset() };
        component.Asset.Points.AddRange([new Vector3(-20, 0, 0)]);
        var curve = new Entity { Name = "Curve", RootComponent = component };
        curve.RootComponent.LocalPosition = new Vector3(10, 0, 0);
        _rig.Add(curve);
        var aside = new Vector2(400 + 110, 300);

        var registry = new ViewportHandleProviderRegistry();
        using var registration = registry.Register(typeof(FakeHandleComponent), new FakeHandleProvider());
        var selection = new ViewportHandleSelection(
            () => (Entity?)ViewportSelectionRig.Get(_rig.Panel, "_selectedEntity"),
            _rig.Panel.SetSelectedComponent);
        using var handles = new ViewportHandleController(
            registry,
            new EditorHistoryService(),
            new EditorHistoryContext(EditorHistoryContextKind.World, "click-cycle-test"),
            new PendingSharedAssetEdits(),
            selection,
            (Vector3 point, out Vector2 screen) => { screen = new Vector2(point.X, point.Y); return true; },
            TimeProvider.System);
        ViewportSelectionRig.Set(_rig.Panel, "_handles", handles);
        _rig.Controller.Handles = handles;
        _rig.Click(at: aside);
        _rig.AssertSelection(curve);
        handles.Refresh(isAvailable: true);
        var pick = ViewportClickRig.PickView;
        var point = pick.Viewport.Project(handles.Items[0].Handle.WorldPosition, pick.Projection, pick.View, Matrix.Identity);
        _rig.Click(at: new Vector2(point.X, point.Y));
        Assert.True(selection.HasHandle);

        _rig.Click(at: aside);

        Assert.True(selection.HasHandle);
        _rig.Controller.Handles = null;
    }
}
