#nullable enable
using CasaEngine.Editor.History;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Editor.ViewportHandles;
using GizmoTools;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>What a change of the world does to the viewport selection, one test per case.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportSelectionWorldEventsTests : IDisposable
{
    private readonly World _world = new() { Name = "Level" };
    private readonly ViewportSelectionRig _rig;
    private readonly Entity _first = ViewportSelectionRig.NewEntity("First");
    private readonly Entity _second = ViewportSelectionRig.NewEntity("Second", new Vector3(5, 0, 0));
    private readonly Entity _third = ViewportSelectionRig.NewEntity("Third", new Vector3(-5, 0, 0));

    public ViewportSelectionWorldEventsTests()
    {
        _rig = new ViewportSelectionRig(_world);
        _rig.Add(_first);
        _rig.Add(_second);
        _rig.Add(_third);
    }

    public void Dispose() => _rig.Dispose();

    private void AssertSelection(params object[] expected) => Assert.Equal(expected, _rig.Selection);

    [Fact]
    public void AnEntityThatEnters_LeavesTheMultipleSelection()
    {
        _rig.Select(_first, _second);

        _rig.Add(ViewportSelectionRig.NewEntity("New"));

        AssertSelection(_first.RootComponent!, _second.RootComponent!);
    }

    [Fact]
    public void AnEntityThatEnters_LeavesTheSelectedSubComponent()
    {
        var part = new TransformComponent();
        _first.AddComponent(part);
        _rig.Panel.SetSelectedComponent(part);

        _rig.Add(ViewportSelectionRig.NewEntity("New"));

        AssertSelection(part);
    }

    [Fact]
    public void ASelectedEntityThatLeaves_LeavesTheSelectionAlone()
    {
        _rig.Select(_first, _second, _third);
        _rig.Announced.Clear();

        _rig.Remove(_second);

        AssertSelection(_first.RootComponent!, _third.RootComponent!);
        Assert.Empty(_rig.Announced);
    }

    [Fact]
    public void ThePrimaryObjectThatLeaves_EmptiesTheSelection()
    {
        _rig.Select(_first, _second);
        _rig.Announced.Clear();

        _rig.Remove(_first);

        AssertSelection();
        Assert.Equal([null], _rig.Announced);
    }

    [Fact]
    public void ASelectedChild_LeavesTheSelectionWithItsParent()
    {
        var child = ViewportSelectionRig.NewEntity("Child");
        _second.AddChild(child);
        _rig.Select(_first, child, _third);

        _rig.Remove(_second);

        AssertSelection(_first.RootComponent!, _third.RootComponent!);
    }

    [Fact]
    public void APrimaryChildWhoseParentLeaves_EmptiesTheSelection()
    {
        var child = ViewportSelectionRig.NewEntity("Child");
        _second.AddChild(child);
        _rig.Select(child, _first);

        _rig.Remove(_second);

        AssertSelection();
    }

    [Fact]
    public void AClearedWorld_EmptiesTheSelection()
    {
        _rig.Select(_first, _second);

        _world.ClearEntities(true);

        AssertSelection();
    }

    [Fact]
    public void AMoveInProgress_GoesOnWhenAnEntityEntersAndAnUnselectedOneLeaves()
    {
        _rig.Select(_first);
        BeginMove();
        _first.RootComponent!.LocalPosition = new Vector3(1, 0, 0);

        _rig.Add(ViewportSelectionRig.NewEntity("New"));
        _rig.Remove(_third);

        Assert.NotNull(ViewportSelectionRig.Get(_rig.Controller, "_activeManipulation"));
        Assert.Equal(new Vector3(1, 0, 0), _first.RootComponent.LocalPosition);
        ViewportSelectionRig.Call(_rig.Controller, "CancelManipulation");
    }

    [Fact]
    public void AMoveInProgress_IsCancelledWhenASelectedEntityLeaves()
    {
        _rig.Select(_first, _second);
        BeginMove();
        _first.RootComponent!.LocalPosition = new Vector3(1, 0, 0);

        _rig.Remove(_second);

        Assert.Null(ViewportSelectionRig.Get(_rig.Controller, "_activeManipulation"));
        Assert.Equal(Vector3.Zero, _first.RootComponent.LocalPosition);
        AssertSelection(_first.RootComponent);
    }

    [Fact]
    public void ASelectedHandle_StaysWhenOtherEntitiesEnterAndLeave()
    {
        var component = new FakeHandleComponent { Asset = new FakeHandleAsset() };
        component.Asset.Points.AddRange([Vector3.Zero, Vector3.UnitX]);
        var curve = new Entity { Name = "Curve", RootComponent = component };
        _rig.Add(curve);

        var registry = new ViewportHandleProviderRegistry();
        using var registration = registry.Register(typeof(FakeHandleComponent), new FakeHandleProvider());
        var selection = new ViewportHandleSelection(
            () => (Entity?)ViewportSelectionRig.Get(_rig.Panel, "_selectedEntity"),
            _rig.Panel.SetSelectedComponent);
        var handles = new ViewportHandleController(
            registry,
            new EditorHistoryService(),
            new EditorHistoryContext(EditorHistoryContextKind.World, "selection-events-test"),
            new PendingSharedAssetEdits(),
            selection,
            ProjectOnScreen,
            TimeProvider.System);
        using var owned = handles;
        ViewportSelectionRig.Set(_rig.Panel, "_handles", handles);
        _rig.Controller.Handles = handles;
        _rig.Select(curve);
        handles.Refresh(isAvailable: true);
        selection.Select(component, FakeHandleTarget.Point(1));
        Assert.IsType<ViewportHandleTransformable>(Assert.Single(_rig.Selection));

        _rig.Add(ViewportSelectionRig.NewEntity("New"));
        _rig.Remove(_third);

        Assert.IsType<ViewportHandleTransformable>(Assert.Single(_rig.Selection));
        Assert.True(selection.HasHandle);
        _rig.Controller.Handles = null;
    }

    // As GameEditor.RefreshWorldSelectionViews after a command: the entity alone first, then its component.
    private void RefreshFromEditor(Entity entity)
    {
        _rig.Panel.SetSelectedEntity(entity);
        _rig.Panel.SetSelectedComponent(null!);
    }

    [Fact]
    public void AMoveOfTwoObjects_AndItsUndo_KeepBothSelected()
    {
        var context = new EditorHistoryContext(EditorHistoryContextKind.World, "selection-after-command-test");
        _rig.Controller.HistoryContext = context;
        EditorHistoryService.Current.SetActiveContext(context);
        _rig.Select(_first, _second);
        BeginMove();
        _first.RootComponent!.LocalPosition = new Vector3(1, 0, 0);

        ViewportSelectionRig.Call(_rig.Controller, "CommitManipulationIfNeeded");
        RefreshFromEditor(_first);
        AssertSelection(_first.RootComponent, _second.RootComponent!);

        Assert.True(EditorHistoryService.Current.Undo());
        RefreshFromEditor(_first);
        Assert.Equal(Vector3.Zero, _first.RootComponent.LocalPosition);
        AssertSelection(_first.RootComponent, _second.RootComponent!);
    }

    [Fact]
    public void ThePrimaryObjectChosenInTheViewport_GivenBackByTheEditor_KeepsTheSelection()
    {
        _rig.Component.AddToSelection(_second.RootComponent!);
        _rig.Component.AddToSelection(_third.RootComponent!);

        RefreshFromEditor(_second);

        AssertSelection(_second.RootComponent!, _third.RootComponent!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnotherObjectGivenByTheEditor_ReplacesTheSelection(bool alreadySelected)
    {
        _rig.Select(_first, _second);
        var other = alreadySelected ? _second : _third;

        _rig.Panel.SetSelectedEntity(other);

        AssertSelection(other.RootComponent!);
    }

    private static bool ProjectOnScreen(Vector3 world, out Vector2 screen)
    {
        screen = new Vector2(world.X, world.Y);
        return true;
    }

    // A press on the X arrow of the gizmo, without the mouse.
    private void BeginMove()
    {
        _rig.Gizmo.ActiveAxis = GizmoAxis.X;
        ViewportSelectionRig.Call(_rig.Controller, "BeginManipulationIfNeeded", ViewportSelectionRig.Middle);
        Assert.NotNull(ViewportSelectionRig.Get(_rig.Controller, "_activeManipulation"));
    }
}
