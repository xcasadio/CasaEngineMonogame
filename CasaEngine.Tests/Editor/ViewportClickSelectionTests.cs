#nullable enable
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Editor.History;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Editor.ViewportHandles;
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0592: what each click selects, through the real panel and controller.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportClickSelectionTests : IDisposable
{
    private readonly World _world = new() { Name = "Level" };
    private readonly ViewportSelectionRig _rig;
    private int _announcements;

    public ViewportClickSelectionTests()
    {
        _rig = new ViewportSelectionRig(_world);
        _rig.Controller.SelectedEntityChanged += _ => _announcements++;
    }

    public void Dispose() => _rig.Dispose();

    // On the line of the middle of the view: the camera is at z = 50.
    private Entity Add(string name, float z = 0, float x = 0)
    {
        var entity = ViewportSelectionRig.NewEntity(name, new Vector3(x, 0, z));
        _rig.Add(entity);
        return entity;
    }

    [Fact]
    public void AClick_SelectsWhatIsDrawn_NotTheBoxAroundTheModel()
    {
        // Two quads, two units on each side of the middle: the box of the model covers the hole between them.
        var model = new StaticModelComponent { StaticModel = new StaticModel() };
        foreach (float x in new[] { -2f, 2f })
        {
            var mesh = ViewportEntityPickerTests.Quad(x);
            model.StaticModel.Meshes.Add(mesh);
            model.AddChildComponent(new StaticModelSubMeshComponent { ModelMesh = mesh, IsGeneratedFromModel = true });
        }

        _world.Entities.Add(new Entity { Name = "Frame", RootComponent = model });
        var behind = Add("Behind", -10);

        _rig.Click();

        _rig.AssertSelection(behind);
    }

    [Fact]
    public void AClickOnNothing_EmptiesTheSelection_AndAnnouncesItOnce()
    {
        var aside = Add("Aside", 0, 10);
        _rig.Select(aside);
        _announcements = 0;

        _rig.Click();

        Assert.Empty(_rig.Selection);
        Assert.Equal(1, _announcements);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachClick_AnnouncesTheSelectionOnce(bool add)
    {
        var aside = Add("Aside", 0, 10);
        Add("Near", 10);
        _rig.Select(aside);
        _announcements = 0;

        _rig.Click(add);

        Assert.Equal(1, _announcements);
    }

    [Fact]
    public void AnIcon_TakesTheClickBeforeTheEntityInFrontOfIt()
    {
        var box = Add("Box", 10);
        var light = Add("Light", -10);
        ShowLightIcons(light);

        _rig.Click();

        _rig.AssertSelection(light);
        Assert.NotNull(box);
    }

    [Fact]
    public void AGizmoHandleUnderThePointer_KeepsTheSelection()
    {
        var aside = Add("Aside", 0, 10);
        Add("Near", 10);
        _rig.Select(aside);
        _rig.Click(at: _rig.OnGizmoHandle());

        _rig.AssertSelection(aside);
    }

    // A disabled entity is chosen in the Hierarchy; its handles then work as those of any selected entity.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AComponentHandleUnderThePointer_TakesTheClick(bool enabled)
    {
        var component = new FakeHandleComponent { Asset = new FakeHandleAsset() };
        component.Asset.Points.AddRange([Vector3.Zero]);
        var curve = new Entity { Name = "Curve", RootComponent = component };
        _rig.Add(curve);
        Add("Near", 10);

        var registry = new ViewportHandleProviderRegistry();
        using var registration = registry.Register(typeof(FakeHandleComponent), new FakeHandleProvider());
        var selection = new ViewportHandleSelection(
            () => (Entity?)ViewportSelectionRig.Get(_rig.Panel, "_selectedEntity"),
            _rig.Panel.SetSelectedComponent);
        using var handles = new ViewportHandleController(
            registry,
            new EditorHistoryService(),
            new EditorHistoryContext(EditorHistoryContextKind.World, "click-handle-test"),
            new PendingSharedAssetEdits(),
            selection,
            (Vector3 point, out Vector2 screen) => { screen = new Vector2(point.X, point.Y); return true; },
            TimeProvider.System);
        ViewportSelectionRig.Set(_rig.Panel, "_handles", handles);
        _rig.Controller.Handles = handles;
        curve.IsEnabled = enabled;
        _rig.Select(curve);
        handles.Refresh(isAvailable: true);
        _rig.Click();

        Assert.True(selection.HasHandle);
        _rig.Controller.Handles = null;
    }

    // The icons are those of the last drawn frame: the entity may have been disabled since.
    [Fact]
    public void AnIconOfADisabledEntity_DoesNotTakeTheClick()
    {
        var box = Add("Box", 10);
        var light = Add("Light", -10);
        ShowLightIcons(light);
        light.IsEnabled = false;

        _rig.Click();

        _rig.AssertSelection(box);
    }

    // Characterization, V9 of the audit: Ctrl and Shift only add, and a click on a selected object adds the one behind.
    [Fact]
    public void AClickWithControl_OnASelectedObject_AddsTheOneBehindIt_AndRemovesNothing()
    {
        var far = Add("Far", 0);
        var near = Add("Near", 10);
        _rig.Select(near);

        _rig.Click(add: true);

        _rig.AssertSelection(near, far);

        _rig.Click(add: true);

        _rig.AssertSelection(near, far);
    }

    [Fact]
    public void AClickWithControl_OnNothing_KeepsTheSelection()
    {
        var aside = Add("Aside", 0, 10);
        _rig.Select(aside);

        _rig.Click(add: true);

        _rig.AssertSelection(aside);
    }

    [Fact]
    public void AClickWithControl_OnASelectedIcon_DoesNotReachTheObjectBehind()
    {
        Add("Behind", -20);
        var light = Add("Light", -10);
        ShowLightIcons(light);
        _rig.Select(light);

        _rig.Click(add: true);

        _rig.AssertSelection(light);
    }

    private Entity AddModel(string name, Vector3 position)
    {
        var model = new StaticModelComponent { StaticModel = new StaticModel() };
        var mesh = ViewportEntityPickerTests.Quad(0f);
        model.StaticModel.Meshes.Add(mesh);
        model.AddChildComponent(new StaticModelSubMeshComponent { ModelMesh = mesh, IsGeneratedFromModel = true });
        var entity = new Entity { Name = name, RootComponent = model };
        model.LocalPosition = position;
        _world.Entities.Add(entity);
        return entity;
    }

    [Fact]
    public void AClick_DoesNotTakeWhatLiesBeyondTheFarPlane()
    {
        AddModel("Beyond", new Vector3(0, 0, -20000));

        _rig.Click();

        Assert.Empty(_rig.Selection);
    }

    // Eight units square around a quad three units in front of it: the cube that holds it in any orientation reaches farther.
    [Fact]
    public void AClick_MeetsASpriteTurnedToTheCameraOnItsPlane()
    {
        var component = new StaticSpriteComponent { Billboard = SpriteBillboardMode.FaceCamera };
        ViewportSelectionRig.Set(component, "_spriteData",
            new CasaEngine.Framework.Assets.Sprites.SpriteData { PositionInTexture = new Rectangle(0, 0, 8, 8) });
        _world.Entities.Add(new Entity { Name = "Sprite", RootComponent = component });
        var model = AddModel("Model", new Vector3(4, -4, 3));
        var view = ViewportClickRig.PickView;
        var at = view.Viewport.Project(model.RootComponent!.Position, view.Projection, view.View, Matrix.Identity);

        _rig.Click(at: new Vector2(at.X, at.Y));

        _rig.AssertSelection(model);
    }

    // a and b selected, c behind them, all three under the pointer.
    private (Entity A, Entity B, Entity C) Stack(bool selectA = true)
    {
        var a = Add("A", 10);
        var b = Add("B", 0);
        var c = Add("C", -10);
        if (selectA)
        {
            _rig.Select(b, a);
        }

        _announcements = 0;
        return (a, b, c);
    }

    [Fact]
    public void AClickWithAlt_RemovesOnlyTheNearestSelectedObject_AndAddsNothing()
    {
        var (_, b, _) = Stack();

        _rig.Click(remove: true);

        _rig.AssertSelection(b);
    }

    [Fact]
    public void AClickWithAlt_ThatRemovesThePrimaryObject_KeepsTheOthers()
    {
        var a = Add("A", 10);
        var b = Add("B", 0);
        var c = Add("C", -10);
        _rig.Select(a, b, c);

        _rig.Click(remove: true);

        _rig.AssertSelection(b, c);
    }

    [Fact]
    public void AClickWithAlt_PassesAnUnselectedObjectInFront()
    {
        var (a, b, c) = Stack(selectA: false);
        _rig.Select(b, c);

        _rig.Click(remove: true);

        _rig.AssertSelection(c);
        Assert.NotNull(a);
    }

    [Fact]
    public void AClickWithAlt_WithNothingSelectedUnderThePointer_ChangesNothing()
    {
        var aside = Add("Aside", 0, 10);
        Add("Under", 0);
        _rig.Select(aside);
        _announcements = 0;

        _rig.Click(remove: true);

        _rig.AssertSelection(aside);
        Assert.Equal(0, _announcements);
    }

    [Fact]
    public void AClickWithControlAndAlt_Removes()
    {
        var (_, b, _) = Stack();

        _rig.Click(add: true, remove: true);

        _rig.AssertSelection(b);
    }

    [Fact]
    public void AClickWithAlt_OnAnIcon_RemovesItsEntityAlone()
    {
        Add("Behind", -20);
        var light = Add("Light", -10);
        var aside = Add("Aside", 0, 10);
        ShowLightIcons(light);
        _rig.Select(aside, light);

        _rig.Click(remove: true);

        _rig.AssertSelection(aside);
    }

    [Fact]
    public void TheThreeDimensionalView_DoesNotReadAlt()
    {
        var keyboard = new KeyboardState(Keys.LeftAlt);

        var request = EditorViewportGizmoInput.ReadSelection(
            keyboard, false, new ViewportNavigationResult { LeftClickReleased = true }, allowSelectionPicking: true);

        Assert.False(request.RemoveFromSelection);
    }

    private void ShowLightIcons(params Entity[] entities)
        => _rig.Controller.SetPickableIcons(
            null!,
            entities.Select(entity => new EditorLightOverlayItem(
                entity, null!, default, entity.RootComponent!.Position, default, 0f, 0f, 0f, Color.White, false)).ToList());
}
