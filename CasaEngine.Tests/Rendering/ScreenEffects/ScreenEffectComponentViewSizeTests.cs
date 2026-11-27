using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.ScreenEffects;

/// <summary>
/// Covers <see cref="ScreenEffectComponent.TryGetCameraViewSize"/> (D-E9b-12, plan
/// plan-e9b-backdrops-moteur.md, S0 REVISE fix): a pure seam callable with no <c>GraphicsDevice</c> and
/// no <c>_game</c> at all - added because a fresh camera view size in world units (not raw
/// <c>ScreenSizeWidth</c>/<c>Height</c> pixels) is now what <see cref="ScreenEffectComponent.Update"/>
/// passes to <see cref="ScreenEffectComponent.SubmitOverlay"/>, with a pixel-size fallback when no
/// active camera is resolvable. Also covers <see cref="ScreenEffectComponent.SubmitOverlay"/>'s new
/// optional scissor rectangle parameter (D-E9b-6), purely additive alongside the four pre-existing,
/// untouched <c>ScreenEffectComponentSubmissionTests</c>.
/// </summary>
public class ScreenEffectComponentViewSizeTests
{
    // ADR-0087: the camera of a buffered view frames the target at zoom 1, so the fade quad is the target size.
    [Fact]
    public void TryGetCameraViewSize_OfABufferedView_IsTheTargetSize()
    {
        var camera = new Camera2dComponent();
        camera.OnScreenResized(640, 480);
        camera.Zoom = 1f;

        Assert.True(ScreenEffectComponent.TryGetCameraViewSize(camera, out var width, out var height));
        Assert.Equal(640, width);
        Assert.Equal(480, height);
    }

    // A view without a 2d camera draws the overlay through a frame that maps the quad centred on the origin to the viewport.
    [Fact]
    public void ResolveScreenSpaceFrame_MapsTheOverlayQuadToTheWholeViewport()
    {
        var perspective = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 960f / 672f, 1f, 10000f);
        var source = new CasaEngine.Framework.Rendering.RenderFrame(Matrix.CreateLookAt(new Vector3(10f, 20f, 3000f), Vector3.Zero, Vector3.Up), perspective, new Vector3(10f, 20f, 3000f), new Rectangle(0, 0, 960, 672));

        var frame = ScreenEffectComponent.ResolveScreenSpaceFrame(in source, 960, 672);

        Vector4 topLeft = Vector4.Transform(new Vector4(-480f, 336f, 0f, 1f), frame.ViewProjection);
        Vector4 bottomRight = Vector4.Transform(new Vector4(480f, -336f, 0f, 1f), frame.ViewProjection);
        Assert.Equal(-1f, topLeft.X / topLeft.W, 4);
        Assert.Equal(1f, topLeft.Y / topLeft.W, 4);
        Assert.Equal(1f, bottomRight.X / bottomRight.W, 4);
        Assert.Equal(-1f, bottomRight.Y / bottomRight.W, 4);
        Assert.InRange(topLeft.Z / topLeft.W, 0f, 1f);
        Assert.Equal(source.ViewportRect, frame.ViewportRect);
    }
    private sealed class TargetSurface : CasaEngine.Framework.Rendering.IRenderSurface
    {
        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => new(0, 0, 640, 480);

        public RenderTarget2D RenderTarget => null;

        public void Apply(GraphicsDevice graphicsDevice)
        {
        }

        public void Restore(GraphicsDevice graphicsDevice)
        {
        }
    }

    [Fact]
    public void ResolveOverlayScissor_OfAViewOnATarget_IsTheTarget_NotTheBackBufferScissor()
    {
        var scissor = ScreenEffectComponent.ResolveOverlayScissor(new TargetSurface(), new Rectangle(0, 0, 500, 300));

        Assert.Equal(new Rectangle(0, 0, 640, 480), scissor);
    }

    [Fact]
    public void ResolveOverlayScissor_OfABackBufferView_KeepsTheDeviceScissor()
    {
        var backBuffer = new CasaEngine.Framework.Rendering.BackBufferSurface(new Rectangle(0, 0, 1200, 720));

        var scissor = ScreenEffectComponent.ResolveOverlayScissor(backBuffer, new Rectangle(0, 0, 1200, 720));

        Assert.Equal(new Rectangle(0, 0, 1200, 720), scissor);
    }

    [Fact]
    public void ResolveOverlayScissor_WithoutAView_KeepsTheDeviceScissor()
    {
        Assert.Equal(new Rectangle(1, 2, 3, 4), ScreenEffectComponent.ResolveOverlayScissor(null, new Rectangle(1, 2, 3, 4)));
    }

    [Fact]
    public void TryGetCameraViewSize_WithA1280x944ViewportAndZoomFour_Returns320x236()
    {
        var camera = new Camera2dComponent();
        camera.OnScreenResized(1280, 944);
        camera.Zoom = 4f;

        var result = ScreenEffectComponent.TryGetCameraViewSize(camera, out var width, out var height);

        Assert.True(result);
        Assert.Equal(320, width);
        Assert.Equal(236, height);
    }

    [Fact]
    public void TryGetCameraViewSize_WithNullCamera_ReturnsFalse()
    {
        var result = ScreenEffectComponent.TryGetCameraViewSize(null, out var width, out var height);

        Assert.False(result);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void TryGetCameraViewSize_WithAnEmptyViewport_ReturnsFalse()
    {
        var camera = new Camera2dComponent();
        // OnScreenResized never called: viewport starts at its default (0,0).

        var result = ScreenEffectComponent.TryGetCameraViewSize(camera, out var width, out var height);

        Assert.False(result);
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void SubmitOverlay_WithAnExplicitScissorRectangle_IsCarriedThroughToTheSubmission()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        component.Service.SetOverlay(1, 2, 3, SpriteBlendMode.Opaque);

        var scissor = new Rectangle(5, 6, 320, 236);
        component.SubmitOverlay(renderer, Vector3.Zero, 320, 236, CreateTexture(), scissor);

        var entry = GetSpriteDatas(renderer)[0]!;
        Assert.Equal(scissor, (Rectangle)GetField(entry, "ScissorRectangle"));
    }

    [Fact]
    public void SubmitOverlay_WithNoScissorRectangle_DefaultsToTheFullViewport()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        component.Service.SetOverlay(1, 2, 3, SpriteBlendMode.Opaque);

        component.SubmitOverlay(renderer, Vector3.Zero, 320, 236, CreateTexture());

        var entry = GetSpriteDatas(renderer)[0]!;
        Assert.Equal(new Rectangle(0, 0, 320, 236), (Rectangle)GetField(entry, "ScissorRectangle"));
    }

    private static SpriteRendererComponent CreateSpriteRenderer()
    {
        var game = CreateHeadlessGame();
        return new SpriteRendererComponent(game);
    }

    private static ScreenEffectComponent CreateScreenEffectComponent()
    {
        var game = CreateHeadlessGame();
        return new ScreenEffectComponent(game);
    }

    private static CasaEngineGame CreateHeadlessGame()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(componentsField);
        componentsField!.SetValue(game, new GameComponentCollection());
        return game;
    }

    private static Texture2D CreateTexture()
    {
        return (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
    }

    private static System.Collections.IList GetSpriteDatas(SpriteRendererComponent component)
    {
        var field = typeof(SpriteRendererComponent).GetField("_spriteDatas", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (System.Collections.IList)field!.GetValue(component)!;
    }

    private static object GetField(object instance, string fieldName)
    {
        var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return field!.GetValue(instance)!;
    }
}
