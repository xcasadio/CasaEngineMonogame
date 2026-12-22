using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.ScreenEffects;

/// <summary>
/// A screen transition through a mask on a real device (ADR-0343): a mask that grows lighter from left to right, half
/// covered, darkens the left half of a grey image and leaves the right half, through the sprite renderer of the game and
/// through the cutscene preview of the editor.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ScreenTransitionMaskGpuTests
{
    private const int Width = 64;
    private const int Height = 16;
    private const byte Background = 200;

    [GpuFact]
    public void TheSpriteRenderer_CoversTheDarkerHalfOfTheMask_AtHalfCoverage()
    {
        var pixels = DrawThroughTheSpriteRenderer(SpriteBlendMode.AlphaBlend, 0, 0.5f, invert: false);

        AssertLeftCoveredRightKept(pixels, 0);
    }

    [GpuFact]
    public void TheSpriteRenderer_WithInvert_CoversTheLighterHalf()
    {
        var pixels = DrawThroughTheSpriteRenderer(SpriteBlendMode.AlphaBlend, 0, 0.5f, invert: true);

        Assert.Equal(Background, Pixel(pixels, 4).R);
        Assert.Equal(0, Pixel(pixels, Width - 5).R);
    }

    [GpuFact]
    public void TheSpriteRenderer_AtZeroCoverage_CoversNothing_AndNearOneCoversEverything()
    {
        var none = DrawThroughTheSpriteRenderer(SpriteBlendMode.AlphaBlend, 0, 0f, invert: false);
        // Just under 1, so that the mask is kept: a ramp that arrives at 1 removes it (ADR-0343).
        var all = DrawThroughTheSpriteRenderer(SpriteBlendMode.AlphaBlend, 0, 0.999f, invert: false);

        Assert.All(new[] { 0, Width / 2, Width - 1 }, x => Assert.Equal(Background, Pixel(none, x).R));
        Assert.All(new[] { 0, Width / 2, Width - 1 }, x => Assert.Equal(0, Pixel(all, x).R));
    }

    [GpuFact]
    public void TheSpriteRenderer_WithASubtractiveBlend_ScalesTheColourByTheCover()
    {
        var pixels = DrawThroughTheSpriteRenderer(SpriteBlendMode.Subtractive, 255, 0.5f, invert: false);

        AssertLeftCoveredRightKept(pixels, 0);
    }

    [GpuFact]
    public void ThePreviewOfTheEditor_CoversTheDarkerHalfOfTheMask_AndRestoresTheDevice()
    {
        var pixels = DrawThroughTheEditorOverlay(SpriteBlendMode.AlphaBlend, 0, out int drawCount, out bool restored);

        Assert.Equal(1, drawCount);
        Assert.True(restored);
        AssertLeftCoveredRightKept(pixels, 0);
    }

    [GpuFact]
    public void ThePreviewOfTheEditor_WithASubtractiveBlend_ScalesTheColourByTheCover()
    {
        var pixels = DrawThroughTheEditorOverlay(SpriteBlendMode.Subtractive, 255, out _, out _);

        AssertLeftCoveredRightKept(pixels, 0);
    }

    private static void AssertLeftCoveredRightKept(Color[] pixels, byte covered)
    {
        Assert.Equal(covered, Pixel(pixels, 4).R);
        Assert.Equal(covered, Pixel(pixels, Width / 2 - 6).R);
        Assert.Equal(Background, Pixel(pixels, Width / 2 + 6).R);
        Assert.Equal(Background, Pixel(pixels, Width - 5).R);
    }

    private static Color Pixel(Color[] pixels, int x) => pixels[(Height / 2 * Width) + x];

    // A mask of Width x 1 texels whose grey level grows from 0 on the left to 252 on the right.
    private static Texture2D CreateGradientMask(GraphicsDevice device)
    {
        var texture = new Texture2D(device, Width, 1, false, SurfaceFormat.Color);
        var texels = new Color[Width];
        for (int x = 0; x < Width; x++)
        {
            byte grey = (byte)(x * 4);
            texels[x] = new Color(grey, grey, grey, (byte)255);
        }

        texture.SetData(texels);
        return texture;
    }

    private static ScreenEffectService StartMask(ScreenTransitionMask mask, SpriteBlendMode blend, byte grey, float coverage, bool invert)
    {
        var service = new ScreenEffectService();
        service.StartFade(grey, grey, grey, 255, grey, grey, grey, 255, 0f, blend, mask, coverage, coverage, 0f, invert);
        return service;
    }

    private static Color[] DrawThroughTheSpriteRenderer(SpriteBlendMode blend, byte grey, float coverage, bool invert)
    {
        var pixels = new Color[Width * Height];
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var harness = new WorldVideoHarness(null, device);
            harness.PrepareRendering(GpuDeviceHost.Instance.Game);
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.ScreenTransitionMaskContentName);
            effect.CurrentTechnique = effect.Techniques[BuiltInShaderCatalog.ScreenTransitionMaskSpriteTechnique];
            typeof(SpriteRendererComponent).GetField("_screenTransitionMaskEffect", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(harness.Renderer, effect);

            using var maskTexture = CreateGradientMask(device);
            var component = new ScreenEffectComponent(CreateHeadlessGame());
            component.Service.StartFade(grey, grey, grey, 255, grey, grey, grey, 255, 0f, blend, new ScreenTransitionMask(maskTexture), coverage, coverage, 0f, invert);

            component.SubmitOverlay(harness.Renderer, Vector3.Zero, Width, Height);

            var viewport = new Rectangle(0, 0, Width, Height);
            var eye = new Vector3(0f, 0f, 100f);
            var source = new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, Width / (float)Height, 1f, 1000f), eye, viewport);
            var frame = ScreenEffectComponent.ResolveScreenSpaceFrame(in source, Width, Height);

            using var target = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            var previousTargets = device.GetRenderTargets();
            device.SetRenderTarget(target);
            device.Viewport = new Viewport(0, 0, Width, Height);
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(Background, Background, Background, (byte)255), 1f, 0);

            harness.Renderer.Flush(frame);

            device.SetRenderTargets(previousTargets);
            target.GetData(pixels);
        });

        return pixels;
    }

    private static Color[] DrawThroughTheEditorOverlay(SpriteBlendMode blend, byte grey, out int drawCount, out bool statesRestored)
    {
        var pixels = new Color[Width * Height];
        int count = 0;
        bool restored = false;
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var maskTexture = CreateGradientMask(device);
            var service = StartMask(new ScreenTransitionMask(maskTexture), blend, grey, 0.5f, invert: false);
            using var overlay = new CutsceneScreenFadeOverlay(service, GpuDeviceHost.Instance.Game.Content);
            using var target = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color, DepthFormat.None);

            device.SetRenderTarget(target);
            device.Viewport = new Viewport(0, 0, Width, Height);
            device.Clear(new Color(Background, Background, Background, (byte)255));
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.Default;
            device.RasterizerState = RasterizerState.CullClockwise;
            var sampler = device.SamplerStates[0];

            overlay.Draw(device, null!, default);

            restored = ReferenceEquals(device.BlendState, BlendState.Additive)
                       && ReferenceEquals(device.DepthStencilState, DepthStencilState.Default)
                       && ReferenceEquals(device.RasterizerState, RasterizerState.CullClockwise)
                       && ReferenceEquals(device.SamplerStates[0], sampler);

            device.SetRenderTarget(null);
            target.GetData(pixels);
            count = overlay.DrawCount;
        });

        drawCount = count;
        statesRestored = restored;
        return pixels;
    }

    private static CasaEngineGame CreateHeadlessGame()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(componentsField);
        componentsField!.SetValue(game, new GameComponentCollection());
        return game;
    }
}
