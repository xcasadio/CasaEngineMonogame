#nullable enable
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The parallax layers in the editor (ADR-0612 D8): which views move them, what a click takes, the preference of the button and the
/// message of the inspector.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParallaxLayersViewTests
{
    // ---- The view ----

    [Fact]
    public void OnlyAnEditView_WithTheButtonOff_ShowsTheLayersAtTheirPlace()
    {
        for (int bits = 0; bits < 16; bits++)
        {
            Assert.Equal(bits != 0, ParallaxLayersViewRules.ShouldMoveLayers((bits & 1) != 0, (bits & 2) != 0, (bits & 4) != 0, (bits & 8) != 0));
        }
    }

    [Fact]
    public void TheButton_ChangesTheViewAndThePicking_AndThePlayOrAPreviewOfTheGameDoesNotNeedIt()
    {
        using var rig = new ViewportSelectionRig(new World());
        RenderView view = HeadlessGameRig.NewView("World Viewport");
        // The corner preview of a camera, and any other view: nobody asks it for the edit mode.
        Assert.False(view.ShowsParallaxLayersInPlace);
        ViewportSelectionRig.Set(rig.Panel, "_renderView", view);

        ViewportSelectionRig.Call(rig.Panel, "SynchronizeParallaxState");
        AssertMoves(false);

        ViewportSelectionRig.Call(rig.Panel, "SetShowParallax", true);
        AssertMoves(true);
        ViewportSelectionRig.Call(rig.Panel, "SetShowParallax", false);
        AssertMoves(false);

        ViewportSelectionRig.Set(rig.Panel, "_isPlayModeActive", true);
        ViewportSelectionRig.Call(rig.Panel, "SynchronizeParallaxState");
        AssertMoves(true);
        ViewportSelectionRig.Set(rig.Panel, "_isPlayModeActive", false);

        rig.Panel.ShowsGameView = true;
        ViewportSelectionRig.Call(rig.Panel, "SynchronizeParallaxState");
        AssertMoves(true);
        ViewportSelectionRig.Set(rig.Panel, "_renderView", null);

        void AssertMoves(bool moves)
        {
            Assert.Equal(!moves, view.ShowsParallaxLayersInPlace);
            Assert.Equal(moves, rig.Controller.PicksMovingParallaxLayers);
        }
    }

    // ---- The preference ----

    [Fact]
    public void ThePreference_IsOffByDefault_AndIsWrittenAndRead()
    {
        Assert.False(EditorPreferences.Default.Viewport.ShowParallax);
        var on = EditorPreferences.Default with { Viewport = EditorPreferences.Default.Viewport with { ShowParallax = true } };

        string json = EditorPreferencesSerializer.Write(on);

        Assert.Contains("\"show_parallax\": true", json);
        Assert.True(EditorPreferencesSerializer.TryRead(json, null, out var read));
        Assert.Equal(on.Viewport, read.Viewport);
        Assert.Equal(on.Viewport, on.Clamp().Viewport);

        var warnings = new List<string>();
        Assert.True(EditorPreferencesSerializer.TryRead("{ \"viewport\": { \"show_grid\": false } }", warnings.Add, out var without));
        Assert.False(without.Viewport.ShowParallax);
        Assert.Empty(warnings);
    }

    // ---- The click ----

    // The image is 8 by 8 from the place of the sprite, to the right and down.
    private static Entity NewLayer(Vector3 position, ParallaxLayerComponent layer, SpriteBillboardMode billboard = SpriteBillboardMode.None)
    {
        var sprite = new StaticSpriteComponent { LocalPosition = position, Billboard = billboard };
        ViewportSelectionRig.Set(sprite, "_spriteData", new SpriteData { PositionInTexture = new Rectangle(0, 0, 8, 8) });
        return new Entity { Name = "layer", RootComponent = sprite, ParallaxLayer = layer };
    }

    private static List<Entity> PickDown(World world, float x, float y, RenderFrame? parallaxView = null)
    {
        var ray = new Ray(new Vector3(x, y, 50f), -Vector3.UnitZ);
        var hits = new List<Entity>();
        ViewportEntityPicker.Pick(world, in ray, true, hits, parallaxView: parallaxView);
        return hits;
    }

    [Fact]
    public void InAnEditView_AClickTakesThePlacedCopy_ItsOffsetIncluded_AndNoOtherCopy()
    {
        var world = new World();
        Entity layer = NewLayer(Vector3.Zero, new ParallaxLayerComponent
        {
            ViewShare = Vector2.Zero, Offset = new Vector2(20f, 3f), RepeatSize = new Vector2(8f, 0f),
        });
        world.Entities.Add(layer);

        Assert.Equal([layer], PickDown(world, 24f, -1f));
        Assert.Empty(PickDown(world, 4f, -1f));
        Assert.Empty(PickDown(world, 32f, -1f));
        Assert.Empty(PickDown(world, 24f, -7f));

        layer.ParallaxLayer = null;
        Assert.Equal([layer], PickDown(world, 4f, -7f));
    }

    [Fact]
    public void InAViewThatMovesTheLayers_AClickTakesTheLayerWhereItIsSeen()
    {
        var world = new World();
        Entity layer = NewLayer(Vector3.Zero, new ParallaxLayerComponent { ViewShare = new Vector2(0.25f) });
        world.Entities.Add(layer);
        var eye = new Vector3(100f, 40f, 50f);
        var view = new RenderFrame(
            Matrix.CreateLookAt(eye, eye - Vector3.UnitZ, Vector3.Up), Matrix.CreateOrthographic(200f, 100f, 1f, 100f), eye, new Rectangle(0, 0, 200, 100));

        Assert.Equal([layer], PickDown(world, 79f, 26f, view));
        Assert.Empty(PickDown(world, 4f, -4f, view));
        Assert.Equal([layer], PickDown(world, 4f, -4f));

        // What is dropped there lands on it.
        var ray = new Ray(new Vector3(79f, 26f, 50f), -Vector3.UnitZ);
        Assert.Equal(50f, ViewportEntityPicker.NearestSurfaceDistance(world, in ray, true, parallaxView: view));
        Assert.Null(ViewportEntityPicker.NearestSurfaceDistance(world, in ray, true));
    }

    [Fact]
    public void ALayerThatFacesTheCamera_IsTakenWithItsOffsetAlongThePicture()
    {
        var world = new World();
        Entity layer = NewLayer(Vector3.Zero, new ParallaxLayerComponent { Offset = new Vector2(20f, 0f) }, SpriteBillboardMode.FaceCamera);
        world.Entities.Add(layer);
        Matrix camera = Matrix.Invert(Matrix.CreateLookAt(new Vector3(50f, 30f, 0f), Vector3.Zero, Vector3.Up));
        var hits = new List<Entity>();

        foreach ((float right, bool taken) in new[] { (24f, true), (4f, false) })
        {
            var ray = new Ray(camera.Right * right + camera.Down * 4f + camera.Backward * 50f, camera.Forward);
            ViewportEntityPicker.Pick(world, in ray, true, hits, cameraRotation: camera with { Translation = Vector3.Zero });
            Assert.Equal(taken ? [layer] : [], hits);
        }
    }

    // Above the ordinary sprite at its place, where its sort key counts.
    [Fact]
    public void TheClick_OrdersALayerAsItIsDrawn()
    {
        var world = new World();
        var shifted = new ParallaxLayerComponent { Offset = new Vector2(0f, 2f) };
        Entity layer = NewLayer(Vector3.Zero, shifted);
        Entity sprite = NewLayer(Vector3.Zero, null!);
        foreach (Entity entity in new[] { layer, sprite })
        {
            entity.AddComponent(new DepthSortable2DComponent { SortMode = CasaEngine.Framework.Rendering.Depth.DepthSortMode2D.TopDownYUp });
            world.Entities.Add(entity);
        }

        List<Entity> up = PickDown(world, 4f, -3f);
        shifted.Offset = new Vector2(0f, -2f);
        List<Entity> down = PickDown(world, 4f, -3f);

        Assert.Equal(2, up.Count);
        Assert.Equal([up[1], up[0]], down);
    }

    [Fact]
    public void AClickInTheViewport_FollowsTheSettingOfTheView()
    {
        // Under the camera of the rig, which is over the origin, only when the layer stays in front of the view.
        using var rig = new ViewportSelectionRig(new World());
        Entity layer = NewLayer(new Vector3(-300f, 0f, 0f), new ParallaxLayerComponent { ViewShare = Vector2.Zero, Offset = new Vector2(-4f, 4f) });
        rig.World.Entities.Add(layer);

        rig.Click();
        rig.AssertSelection();

        rig.Controller.PicksMovingParallaxLayers = true;
        rig.Click();
        rig.AssertSelection(layer);
    }

    // ---- The inspector ----

    [Fact]
    public void TheInspector_SaysWhyALayerDoesNotAct_AndFollowsTheEntity()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);

        var group = new Entity { Name = "group", RootComponent = new TransformComponent() };
        AssertMessage(AddTo(group), "must be a Static Sprite");

        var children = new Entity { Name = "children", RootComponent = new StaticSpriteComponent() };
        children.RootComponent.AddChildComponent(new StaticSpriteComponent());
        AssertMessage(AddTo(children), "another Static Sprite");

        var sky = new Entity { Name = "sky", RootComponent = new StaticSpriteComponent() };
        ParallaxLayerComponent first = AddTo(sky);
        ParallaxLayerComponentEditor editor = Edit(first);
        InspectorTree tree = editor.BuildTree();
        Assert.Null(editor.ShownProblem);
        Assert.False(tree.TryFind("Setup", out _));
        Assert.False(editor.NeedsRebuild);

        ParallaxLayerComponent second = AddTo(sky);
        Assert.True(editor.NeedsRebuild);
        AssertMessage(first, "more than one");

        sky.RemoveComponent(second);
        Assert.Null(Edit(first).ShownProblem);

        ParallaxLayerComponent AddTo(Entity entity)
        {
            var layer = new ParallaxLayerComponent();
            entity.AddComponent(layer);
            return layer;
        }

        ParallaxLayerComponentEditor Edit(ParallaxLayerComponent layer)
            => Assert.IsType<ParallaxLayerComponentEditor>(ComponentEditorRegistry.Create(window, layer));

        void AssertMessage(ParallaxLayerComponent layer, string expected)
        {
            ParallaxLayerComponentEditor shown = Edit(layer);
            InspectorTree rows = shown.BuildTree();
            Assert.Contains(expected, shown.ShownProblem);
            Assert.True(rows.TryFind("Setup/Message", out _));
            Assert.False(shown.NeedsRebuild);
        }
    }

    [Fact]
    public void TheInspector_EditsEverySettingOfTheLayer()
    {
        var entity = new Entity { RootComponent = new StaticSpriteComponent() };
        var layer = new ParallaxLayerComponent();
        entity.AddComponent(layer);

        InspectorTree tree = ComponentEditorRegistry.Create(null, layer).BuildTree();

        foreach (string name in new[] { nameof(layer.ViewShare), nameof(layer.ScrollSpeed), nameof(layer.Offset), nameof(layer.RepeatSize) })
        {
            Assert.True(tree.TryFind($"Properties/Parallax Layer/{name}", out _), name);
        }
    }
}
