using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Coverage = CasaEngine.Tests.Rendering.ScreenEffects.ScreenEffectComponentBelowUICoverageTests;

namespace CasaEngine.Tests.Rendering.ScreenEffects;

/// <summary>
/// The screen effect overlay as a screen-space layer of the active view (ADR-0391, plan T1.3): the path chosen from the
/// layer, the explicit order, the camera and the other screen-space layers of the view; the registration; the quad, wipe and
/// mask over the rectangle of the view; the colour settings of the frame after the tonemapping. No device.
/// </summary>
public class ScreenEffectComponentScreenLayerTests
{
    private const ScreenEffectLayer Below = ScreenEffectLayer.BelowUI;
    private const ScreenEffectLayer Above = ScreenEffectLayer.AboveUI;

    [Theory]
    // Not active: nothing.
    [InlineData(false, Below, null, true, 1000, "None")]
    [InlineData(false, Below, 300, false, 1000, "None")]
    // Default order under a 2D camera: the world quad while every other layer is above the veil (the 2D layer at 200, the interface at 1000).
    [InlineData(true, Below, null, true, 1000, "World2D")]
    [InlineData(true, Below, null, true, 200, "World2D")]
    [InlineData(true, Below, null, true, 101, "World2D")]
    // ... and a screen-space layer when another layer (the 2D layer, the interface or any other) is at or under the veil.
    [InlineData(true, Below, null, true, 100, "ScreenLayer")]
    [InlineData(true, Below, null, true, 50, "ScreenLayer")]
    // Default order under any other camera: a screen-space layer.
    [InlineData(true, Below, null, false, 1000, "ScreenLayer")]
    // Above the interface: the post-UI overlay, whatever the camera and the other layers.
    [InlineData(true, Above, null, true, 1000, "PostUI")]
    [InlineData(true, Above, null, false, 1000, "PostUI")]
    [InlineData(true, Above, null, true, 50, "PostUI")]
    // An explicit order wins over the layer and the camera.
    [InlineData(true, Below, 100, true, 1000, "ScreenLayer")]
    [InlineData(true, Below, 300, false, 1000, "ScreenLayer")]
    [InlineData(true, Above, 300, true, 1000, "ScreenLayer")]
    [InlineData(true, Above, -5, false, 1000, "ScreenLayer")]
    public void ResolvePath_FollowsTheLayer_TheOrder_TheCamera_AndTheOtherLayers(
        bool active, ScreenEffectLayer layer, int? sortOrder, bool cameraIs2d, int lowestOther, string expected)
    {
        // The path is internal: the case names it.
        Assert.Equal(expected, ScreenEffectComponent.ResolvePath(active, layer, sortOrder, cameraIs2d, lowestOther).ToString());
    }

    [Fact]
    public void LowestOtherScreenLayerOrder_CountsTheInterfaceAndTheOtherLayers_NotTheOverlayItself()
    {
        var view = CreateView(new Camera2dComponent());
        var self = new RecordingLayer();
        Assert.Equal(ScreenLayerOrder.Interface, ScreenEffectComponent.LowestOtherScreenLayerOrder(view, self));

        view.RegisterScreenLayer(self, 10);
        Assert.Equal(ScreenLayerOrder.Interface, ScreenEffectComponent.LowestOtherScreenLayerOrder(view, self));

        view.RegisterScreenLayer(new RecordingLayer(), ScreenLayerOrder.Screen2D);
        Assert.Equal(ScreenLayerOrder.Screen2D, ScreenEffectComponent.LowestOtherScreenLayerOrder(view, self));

        view.InterfaceOrder = 90;
        Assert.Equal(90, ScreenEffectComponent.LowestOtherScreenLayerOrder(view, self));
    }

    [Fact]
    public void UnderA2dCamera_AndTheDefaultLayers_TheOverlayIsQueuedWithTheScene_AndNotRegistered()
    {
        var (component, renderer, view) = CreateUnder2dCamera();
        view.RegisterScreenLayer(new RecordingLayer(), ScreenLayerOrder.Screen2D);
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);

        component.Update(new GameTime());
        component.Draw(new GameTime());

        Assert.Single(Coverage.GetSpriteDatas(renderer));
        Assert.False(view.TryGetScreenLayerOrder(component, out _));
    }

    [Fact]
    public void UnderA2dCamera_WithThe2dLayerUnderTheVeil_TheOverlayBecomesAScreenLayerAtTheVeilOrder()
    {
        var (component, renderer, view) = CreateUnder2dCamera();
        view.RegisterScreenLayer(new RecordingLayer(), 50);
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);

        component.Update(new GameTime());

        Assert.Empty(Coverage.GetSpriteDatas(renderer));
        Assert.True(view.TryGetScreenLayerOrder(component, out var order));
        Assert.Equal(ScreenLayerOrder.Veil, order);
    }

    [Fact]
    public void UnderA2dCamera_TwoUpdatesBeforeADraw_QueueTheVeilOnce()
    {
        var (component, renderer, _) = CreateUnder2dCamera();
        component.Service.SetOverlay(10, 20, 30, 128, SpriteBlendMode.AlphaBlend);

        component.Update(new GameTime());
        component.Update(new GameTime());
        (component as IDrawable)?.Draw(new GameTime());

        Assert.Single(Coverage.GetSpriteDatas(renderer));
    }

    [Fact]
    public void UnderA2dCamera_WithTheInterfaceAtTheVeilOrder_TheOverlayBecomesAScreenLayer()
    {
        var (component, renderer, view) = CreateUnder2dCamera();
        view.InterfaceOrder = ScreenLayerOrder.Veil;
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);

        component.Update(new GameTime());

        Assert.Empty(Coverage.GetSpriteDatas(renderer));
        Assert.True(view.TryGetScreenLayerOrder(component, out _));
    }

    [Fact]
    public void AnExplicitOrder_RegistersAtThatOrder_UnderA2dCamera_AndAboveUI_IsNotAPostUIOverlayThen()
    {
        var (component, renderer, view) = CreateUnder2dCamera();
        component.Service.Layer = ScreenEffectLayer.AboveUI;
        component.Service.SortOrder = 300;
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);

        component.Update(new GameTime());

        Assert.Empty(Coverage.GetSpriteDatas(renderer));
        Assert.Empty(view.PostUIOverlays);
        Assert.True(view.TryGetScreenLayerOrder(component, out var order));
        Assert.Equal(300, order);
    }

    [Fact]
    public void ChangingTheOrder_MovesTheRegistration_AndRemovingIt_GoesBackToTheWorldQuadUnderA2dCamera()
    {
        var (component, renderer, view) = CreateUnder2dCamera();
        component.Service.SortOrder = ScreenLayerOrder.Veil;
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        component.Update(new GameTime());
        component.Draw(new GameTime());

        component.Service.SortOrder = 1500;
        component.Update(new GameTime());
        component.Draw(new GameTime());
        Assert.True(view.TryGetScreenLayerOrder(component, out var moved));
        Assert.Equal(1500, moved);
        Assert.Single(view.ScreenLayers);

        // Its own registration at 100 must not keep it a screen-space layer once the explicit order is gone.
        component.Service.SortOrder = null;
        component.Update(new GameTime());
        component.Draw(new GameTime());
        Assert.False(view.TryGetScreenLayerOrder(component, out _));
        Assert.Single(Coverage.GetSpriteDatas(renderer));
    }

    [Fact]
    public void ClearingTheOverlay_Unregisters_AndClearKeepsTheOrder()
    {
        var (component, _, view) = CreateUnderPerspectiveCamera();
        component.Service.SortOrder = 250;
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        component.Update(new GameTime());
        Assert.True(view.TryGetScreenLayerOrder(component, out _));

        component.Service.Clear();
        component.Update(new GameTime());

        Assert.False(view.TryGetScreenLayerOrder(component, out _));
        Assert.Equal(250, component.Service.SortOrder);
    }

    [Fact]
    public void OnlyTheActiveView_ReceivesTheOverlay_AndItFollowsTheActiveView()
    {
        var (component, _, first) = CreateUnderPerspectiveCamera();
        var second = CreateView(new PerspectiveCameraComponent());
        var game = GetGame(component);
        game.GameManager.ViewManager.Add(second);
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);

        component.Update(new GameTime());
        Assert.True(first.TryGetScreenLayerOrder(component, out _));
        Assert.False(second.TryGetScreenLayerOrder(component, out _));

        game.GameManager.ViewManager.SetActive(second);
        component.Update(new GameTime());
        Assert.False(first.TryGetScreenLayerOrder(component, out _));
        Assert.True(second.TryGetScreenLayerOrder(component, out _));
    }

    [Fact]
    public void Dispose_Unregisters()
    {
        var (component, _, view) = CreateUnderPerspectiveCamera();
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        component.Update(new GameTime());

        component.Dispose();

        Assert.False(view.TryGetScreenLayerOrder(component, out _));
    }

    [Fact]
    public void DrawAsAScreenLayer_OnAViewItIsNotRegisteredOn_DrawsNothing()
    {
        var (component, renderer, view) = CreateUnderPerspectiveCamera();
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        component.Update(new GameTime());
        var other = CreateView(new PerspectiveCameraComponent());

        ((IScreenLayer)component).Draw(null!, other, in Coverage.EmptyFrame);

        Assert.Empty(Coverage.GetSpriteDatas(renderer));
        Assert.True(view.TryGetScreenLayerOrder(component, out _));
    }

    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(true, true, false, false)]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, true, false)]
    public void AnOverlayThatTheDrawnViewDidNotCompose_IsReportedOnce(bool viewDrawn, bool composed, bool reported, bool expected)
    {
        Assert.Equal(expected, ScreenEffectComponent.ShouldReportUncomposedOverlay(viewDrawn, composed, reported));
    }

    [Fact]
    public void AViewDrawnWithoutComposingItsScreenLayers_IsReportedAtTheNextUpdate_Once()
    {
        var (game, _, view) = Renderer2DScreenLayerTests.CreateGameWithView();
        var component = game.ScreenEffectComponent;
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        component.Update(new GameTime());
        Assert.True(view.TryGetScreenLayerOrder(component, out _));

        // The view is drawn, and a composition provided by the host does not call ComposeScreen.
        game.PrepareViewForRendering(view);
        component.Update(new GameTime());

        Assert.True(component.UncomposedOverlayReported);
    }

    [Fact]
    public void AViewThatComposesTheOverlay_OrIsNotDrawn_IsNotReported()
    {
        var (game, _, view) = Renderer2DScreenLayerTests.CreateGameWithView();
        var component = game.ScreenEffectComponent;
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        component.Update(new GameTime());

        // Drawn and composed (an empty view draws nothing, the call is what counts).
        game.PrepareViewForRendering(view);
        ((IScreenLayer)component).Draw(null!, view, in EmptyViewFrame);
        component.Update(new GameTime());

        // Not drawn this frame (an on-demand view that is not invalidated): the game does not prepare it.
        component.Update(new GameTime());

        Assert.False(component.UncomposedOverlayReported);
    }

    [Theory]
    [InlineData(0, 0, 960, 672)]
    [InlineData(480, 0, 480, 672)]
    public void InScreenSpace_TheQuadCoversTheRectangleOfTheView(int x, int y, int width, int height)
    {
        var (component, renderer, _) = CreateUnderPerspectiveCamera();
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        var frame = Frame(new Rectangle(x, y, width, height), linear: false, composedAfterTonemap: false);

        Assert.True(component.SubmitScreenSpaceOverlay(renderer, in frame, frame.ViewportRect, out var screenFrame, Coverage.CreateTexture()));

        var entry = Assert.Single(Coverage.GetSpriteDatas(renderer).Cast<object>());
        var world = (Matrix)Coverage.GetField(entry, "WorldMatrix");
        Assert.Equal(0f, world.Translation.X, 3);
        Assert.Equal(0f, world.Translation.Y, 3);
        Assert.Equal(width, world.M11, 2);
        Assert.Equal(height, world.M22, 2);
        Assert.Equal(frame.ViewportRect, (Rectangle)Coverage.GetField(entry, "ScissorRectangle"));
        Assert.Equal(frame.ViewportRect, screenFrame.ViewportRect);

        // The frame maps the corners of the view rectangle to the corners of the viewport.
        var corner = Vector3.Transform(new Vector3(-width / 2f, height / 2f, 0f), screenFrame.View * screenFrame.Projection);
        Assert.Equal(-1f, corner.X, 3);
        Assert.Equal(1f, corner.Y, 3);
    }

    [Theory]
    [InlineData(960, ScreenWipeEdge.Left, -240f, 0f, 480f, 672f)]
    [InlineData(960, ScreenWipeEdge.Right, 240f, 0f, 480f, 672f)]
    [InlineData(960, ScreenWipeEdge.Top, 0f, 168f, 960f, 336f)]
    [InlineData(960, ScreenWipeEdge.Bottom, 0f, -168f, 960f, 336f)]
    [InlineData(480, ScreenWipeEdge.Left, -120f, 0f, 240f, 672f)]
    [InlineData(480, ScreenWipeEdge.Right, 120f, 0f, 240f, 672f)]
    [InlineData(480, ScreenWipeEdge.Top, 0f, 168f, 480f, 336f)]
    [InlineData(480, ScreenWipeEdge.Bottom, 0f, -168f, 480f, 336f)]
    public void InScreenSpace_AWipeTouchesTheEdgeOfTheView(int viewWidth, ScreenWipeEdge edge, float centreX, float centreY, float width, float height)
    {
        var (component, renderer, _) = CreateUnderPerspectiveCamera();
        component.Service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0f, SpriteBlendMode.Opaque, edge, 0.5f, 0.5f);
        var frame = Frame(new Rectangle(960 - viewWidth, 0, viewWidth, 672), linear: false, composedAfterTonemap: false);

        Assert.True(component.SubmitScreenSpaceOverlay(renderer, in frame, frame.ViewportRect, out _, Coverage.CreateTexture()));

        var entry = Assert.Single(Coverage.GetSpriteDatas(renderer).Cast<object>());
        var world = (Matrix)Coverage.GetField(entry, "WorldMatrix");
        Assert.Equal(centreX, world.Translation.X, 3);
        Assert.Equal(centreY, world.Translation.Y, 3);
        Assert.Equal(width, world.M11, 2);
        Assert.Equal(height, world.M22, 2);
    }

    [Fact]
    public void InScreenSpace_APictureIsStretchedOverTheCoveredArea()
    {
        var (component, renderer, _) = CreateUnderPerspectiveCamera();
        component.SetOverlayPicture(Coverage.CreateTexture(), new Rectangle(0, 0, 32, 16));
        component.Service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0f, SpriteBlendMode.AlphaBlend, ScreenWipeEdge.Left, 0.5f, 0.5f);
        var frame = Frame(new Rectangle(0, 0, 960, 672), linear: false, composedAfterTonemap: false);

        Assert.True(component.SubmitScreenSpaceOverlay(renderer, in frame, frame.ViewportRect, out _));

        var entry = Assert.Single(Coverage.GetSpriteDatas(renderer).Cast<object>());
        var world = (Matrix)Coverage.GetField(entry, "WorldMatrix");
        Assert.Equal(480f, world.M11, 2);
        Assert.Equal(672f, world.M22, 2);
        Assert.Equal(new Rectangle(0, 0, 32, 16), (Rectangle)Coverage.GetField(entry, "SourceInTexture"));
    }

    [Fact]
    public void InScreenSpace_AMaskedVeilUnderAPerspectiveCamera_StretchesTheMaskOverTheRectangleOfTheView()
    {
        var (component, renderer, _) = CreateUnderPerspectiveCamera();
        var mask = new ScreenTransitionMask(Coverage.CreateTexture(), new Rectangle(0, 0, 64, 1));
        component.Service.StartFade(10, 20, 30, 255, 10, 20, 30, 255, 0f, SpriteBlendMode.AlphaBlend, mask, 0.5f, 0.5f, 0f, false);
        var frame = Frame(new Rectangle(480, 0, 480, 672), linear: false, composedAfterTonemap: false);

        Assert.True(component.SubmitScreenSpaceOverlay(renderer, in frame, frame.ViewportRect, out _));

        var entry = Assert.Single(Coverage.GetSpriteDatas(renderer).Cast<object>());
        Assert.Same(mask, Coverage.GetField(entry, "TransitionMask"));
        var world = (Matrix)Coverage.GetField(entry, "WorldMatrix");
        Assert.Equal(0f, world.Translation.X, 3);
        Assert.Equal(0f, world.Translation.Y, 3);
        Assert.Equal(480f, world.M11, 2);
        Assert.Equal(672f, world.M22, 2);
    }

    [Fact]
    public void InScreenSpace_AnEmptyView_SubmitsNothing()
    {
        var (component, renderer, _) = CreateUnderPerspectiveCamera();
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        var frame = Frame(Rectangle.Empty, linear: false, composedAfterTonemap: false);

        Assert.False(component.SubmitScreenSpaceOverlay(renderer, in frame, Rectangle.Empty, out _, Coverage.CreateTexture()));
        Assert.Empty(Coverage.GetSpriteDatas(renderer));
    }

    [Theory]
    // Composed after the tonemapping of the linear pipeline: the destination holds display colours, nothing is decoded.
    [InlineData(true, true, false)]
    // Composed in the HDR target (a pipeline without a scene phase): the linear colour is kept, tonemapped with the scene.
    [InlineData(true, false, true)]
    // The legacy pipeline: nothing changes.
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void TheColourOfTheOverlay_IsADisplayColour_OnlyAfterTheTonemapping(bool linear, bool composedAfterTonemap, bool expectedLinear)
    {
        var (component, renderer, _) = CreateUnderPerspectiveCamera();
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        var frame = Frame(new Rectangle(0, 0, 960, 672), linear, composedAfterTonemap);

        Assert.Equal(expectedLinear, ScreenEffectComponent.ResolveOverlayColourFrame(in frame).Environment.LinearColorActive);
        Assert.True(component.SubmitScreenSpaceOverlay(renderer, in frame, frame.ViewportRect, out var screenFrame, Coverage.CreateTexture()));
        Assert.Equal(expectedLinear, screenFrame.Environment.LinearColorActive);
    }

    [Fact]
    public void UpdateAsAScreenLayer_AndChoosingThePath_DoNotAllocate()
    {
        var (component, renderer, view) = CreateUnderPerspectiveCamera();
        view.RegisterScreenLayer(new RecordingLayer(), ScreenLayerOrder.Screen2D);
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        component.Update(new GameTime());
        var gameTime = new GameTime();

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            component.Update(gameTime);
            _ = ScreenEffectComponent.LowestOtherScreenLayerOrder(view, component);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Empty(Coverage.GetSpriteDatas(renderer));
    }

    private static readonly RenderFrame EmptyViewFrame = new(Matrix.Identity, Matrix.Identity, Vector3.Zero, Rectangle.Empty);

    private static RenderFrame Frame(Rectangle viewport, bool linear, bool composedAfterTonemap)
    {
        var environment = new ResolvedEnvironmentSettings() with { LinearColorActive = linear };
        var eye = new Vector3(0f, 2f, 7f);
        return new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 960f / 672f, 0.1f, 100f), eye, viewport)
        {
            Environment = environment,
            ComposedAfterTonemap = composedAfterTonemap,
        };
    }

    private static RenderView CreateView(CameraComponent camera)
        => new(new CasaEngine.Framework.Scene.World.World(), camera, new Coverage.StubRenderSurface());

    private static (ScreenEffectComponent Component, SpriteRendererComponent Renderer, RenderView View) CreateUnder2dCamera()
    {
        var camera = new Camera2dComponent();
        camera.OnScreenResized(320, 240);
        return Create(camera);
    }

    private static (ScreenEffectComponent Component, SpriteRendererComponent Renderer, RenderView View) CreateUnderPerspectiveCamera()
    {
        var camera = new PerspectiveCameraComponent();
        camera.OnScreenResized(960, 672);
        return Create(camera);
    }

    private static (ScreenEffectComponent Component, SpriteRendererComponent Renderer, RenderView View) Create(CameraComponent camera)
    {
        var game = Coverage.CreateHeadlessGame();
        Coverage.SetScreenSize(game, 960, 672);
        var renderer = new SpriteRendererComponent(game);
        Coverage.SetSpriteRendererComponent(game, renderer);
        var view = CreateView(camera);
        Coverage.SetGameManagerWithActiveView(game, view);

        var component = new ScreenEffectComponent(game);
        Coverage.SetPixelTexture(component, Coverage.CreateTexture());
        return (component, renderer, view);
    }

    private static CasaEngine.Framework.Application.CasaEngineGame GetGame(ScreenEffectComponent component)
        => (CasaEngine.Framework.Application.CasaEngineGame)component.Game;

    private sealed class RecordingLayer : IScreenLayer
    {
        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
        {
        }
    }
}
