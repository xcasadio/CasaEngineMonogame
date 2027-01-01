using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.ScreenEffects;

/// <summary>
/// Characterizes the below-UI overlay of <see cref="ScreenEffectComponent"/> under a 2D camera and under a camera that is not
/// 2D, and the order of <see cref="DefaultUICompositionService.Compose"/> (docs/tasks/screen-effect-belowui-coverage-tasks.md,
/// T0.2). The 2D cases must never change; the perspective case was rewritten by T1.3 for the screen-space veil (ADR-0391).
/// </summary>
public class ScreenEffectComponentBelowUICoverageTests
{
    [Fact]
    public void Update_UnderA2dCamera_QueuesTheOverlayOnTheCameraCentre_WithTheViewSize()
    {
        var game = CreateHeadlessGame();
        var renderer = new SpriteRendererComponent(game);
        SetSpriteRendererComponent(game, renderer);
        var camera = new Camera2dComponent();
        camera.OnScreenResized(320, 240);
        camera.CentreOn(new Vector3(100f, 50f, 0f));
        SetGameManagerWithActiveView(game, new RenderView(new CasaEngine.Framework.Scene.World.World(), camera, new StubRenderSurface()));

        var component = new ScreenEffectComponent(game);
        SetPixelTexture(component, CreateTexture());
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);

        component.Update(new GameTime());
        component.Draw(new GameTime());

        var entry = Assert.Single(GetSpriteDatas(renderer).Cast<object>());
        var world = (Matrix)GetField(entry, "WorldMatrix");
        Assert.Equal(100f, world.Translation.X, 3);
        Assert.Equal(50f, world.Translation.Y, 3);
        Assert.Equal(320f, world.M11, 2);
        Assert.Equal(240f, world.M22, 2);
        Assert.Equal((int)RenderPass2D.ScreenEffects, ((RenderSortKey2D)GetField(entry, "SortKey")).RenderPass);
        Assert.True((bool)GetField(entry, "IgnoresDepth"));
    }

    [Theory]
    [InlineData(ScreenWipeEdge.Left, 20f, 50f, 160f, 240f)]
    [InlineData(ScreenWipeEdge.Right, 180f, 50f, 160f, 240f)]
    [InlineData(ScreenWipeEdge.Top, 100f, 110f, 320f, 120f)]
    [InlineData(ScreenWipeEdge.Bottom, 100f, -10f, 320f, 120f)]
    public void Update_UnderA2dCamera_QueuesAWipeOnItsEdge(ScreenWipeEdge edge, float centreX, float centreY, float width, float height)
    {
        var game = CreateHeadlessGame();
        var renderer = new SpriteRendererComponent(game);
        SetSpriteRendererComponent(game, renderer);
        var camera = new Camera2dComponent();
        camera.OnScreenResized(320, 240);
        camera.CentreOn(new Vector3(100f, 50f, 0f));
        SetGameManagerWithActiveView(game, new RenderView(new CasaEngine.Framework.Scene.World.World(), camera, new StubRenderSurface()));

        var component = new ScreenEffectComponent(game);
        SetPixelTexture(component, CreateTexture());
        component.Service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0f, SpriteBlendMode.Opaque, edge, 0.5f, 0.5f);

        component.Update(new GameTime());
        component.Draw(new GameTime());

        var entry = Assert.Single(GetSpriteDatas(renderer).Cast<object>());
        var world = (Matrix)GetField(entry, "WorldMatrix");
        Assert.Equal(centreX, world.Translation.X, 3);
        Assert.Equal(centreY, world.Translation.Y, 3);
        Assert.Equal(width, world.M11, 2);
        Assert.Equal(height, world.M22, 2);
    }

    // Rewritten by T1.3 (ADR-0391). Before, without a 2D camera the quad was a world rectangle centred on the origin, sized
    // in screen pixels taken as world units, queued with the scene. Now nothing is queued with the scene: the veil is a
    // screen-space layer of the active view at the order of the veil, drawn by the composition of the view.
    [Fact]
    public void Update_UnderAPerspectiveCamera_QueuesNothing_AndRegistersAScreenLayerAtTheVeilOrder()
    {
        var game = CreateHeadlessGame();
        SetScreenSize(game, 960, 672);
        var renderer = new SpriteRendererComponent(game);
        SetSpriteRendererComponent(game, renderer);
        var camera = new PerspectiveCameraComponent();
        camera.OnScreenResized(960, 672);
        var view = new RenderView(new CasaEngine.Framework.Scene.World.World(), camera, new StubRenderSurface());
        SetGameManagerWithActiveView(game, view);

        var component = new ScreenEffectComponent(game);
        SetPixelTexture(component, CreateTexture());
        component.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);

        component.Update(new GameTime());

        Assert.Empty(GetSpriteDatas(renderer));
        Assert.True(view.TryGetScreenLayerOrder(component, out var order));
        Assert.Equal(ScreenLayerOrder.Veil, order);
        Assert.Empty(view.PostUIOverlays);
    }

    [Fact]
    public void Compose_DrawsTheInterface_ThenThePostUIOverlays()
    {
        var calls = new List<string>();
        var view = new RenderView(new CasaEngine.Framework.Scene.World.World(), new PerspectiveCameraComponent(), new StubRenderSurface())
        {
            UIView = new RecordingUIView(calls),
        };
        view.RegisterPostUIOverlay(new RecordingOverlay(calls, "post"));

        DefaultUICompositionService.Instance.Compose(null!, view, in EmptyFrame);

        Assert.Equal(new[] { "ui", "post" }, calls);
    }

    internal static readonly RenderFrame EmptyFrame = new(Matrix.Identity, Matrix.Identity, Vector3.Zero, new Rectangle(0, 0, 1, 1));

    internal sealed class RecordingOverlay : IPostUIOverlay
    {
        private readonly List<string> _calls;
        private readonly string _name;

        public RecordingOverlay(List<string> calls, string name)
        {
            _calls = calls;
            _name = name;
        }

        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame) => _calls.Add(_name);
    }

    internal sealed class RecordingUIView : IUIViewRuntime
    {
        private readonly List<string> _calls;

        public RecordingUIView(List<string> calls) => _calls = calls;

        public bool IsPointerOverUI => false;

        public bool IsPointerCaptured => false;

        public bool IsKeyboardCaptured => false;

        public UIViewInputState InputState => default!;

        public bool HasModalInput => false;

        public UIViewMetrics Metrics => default!;

        public void Update(GameTime gameTime)
        {
        }

        public void Draw() => _calls.Add("ui");

        public void UpdateMetrics(UIViewMetrics metrics)
        {
        }

        public void PushScreen(IUIScreen screen)
        {
        }

        public IUIScreen PopScreen() => null!;

        public void RemoveScreen(IUIScreen screen)
        {
        }

        public void Dispose()
        {
        }
    }

    internal sealed class StubRenderSurface : IRenderSurface
    {
        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => new(0, 0, 960, 672);

        public RenderTarget2D RenderTarget => null!;

        public void Apply(GraphicsDevice graphicsDevice)
        {
        }

        public void Restore(GraphicsDevice graphicsDevice)
        {
        }
    }

    internal static CasaEngineGame CreateHeadlessGame()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(componentsField);
        componentsField!.SetValue(game, new GameComponentCollection());
        return game;
    }

    internal static void SetScreenSize(CasaEngineGame game, int width, int height)
    {
        // Without a window the screen size comes from the fields an external host sets (UseExternalViewManagement).
        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        typeof(CasaEngineGame).GetField("_screenSizeWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, width);
        typeof(CasaEngineGame).GetField("_screenSizeHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, height);
    }

    internal static void SetSpriteRendererComponent(CasaEngineGame game, SpriteRendererComponent renderer)
    {
        var field = typeof(CasaEngineGame).GetField("<SpriteRendererComponent>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(game, renderer);
    }

    internal static void SetGameManagerWithActiveView(CasaEngineGame game, RenderView view)
    {
        var gameManager = new GameManager(null);
        gameManager.ViewManager.Add(view);

        var field = typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(game, gameManager);
    }

    internal static Texture2D CreateTexture() => (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));

    internal static void SetPixelTexture(ScreenEffectComponent component, Texture2D texture)
    {
        var field = typeof(ScreenEffectComponent).GetField("_pixelTexture", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(component, texture);
    }

    internal static System.Collections.IList GetSpriteDatas(SpriteRendererComponent component)
    {
        var field = typeof(SpriteRendererComponent).GetField("_spriteDatas", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (System.Collections.IList)field!.GetValue(component)!;
    }

    internal static object GetField(object entry, string name)
    {
        var type = entry.GetType();
        var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field != null)
        {
            return field.GetValue(entry)!;
        }

        var property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(property);
        return property!.GetValue(entry)!;
    }
}
