using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Coverage = CasaEngine.Tests.Rendering.ScreenEffects.ScreenEffectComponentBelowUICoverageTests;

namespace CasaEngine.Tests.Rendering.ScreenEffects;

/// <summary>
/// The screen effect overlay drawn on a real device as a screen-space layer of a view under a perspective camera (ADR-0391,
/// plan T1.3): it covers the rectangle of the view and nothing else, in the colour asked for when the view is composed after
/// the tonemapping, and decoded to linear light when it is composed in the HDR target.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ScreenEffectScreenLayerGpuTests
{
    private const int Width = 64;
    private const int Height = 16;
    private const byte Background = 200;

    [GpuTheory]
    // The legacy pipeline, and the linear pipeline composed after its tonemapping: the colour asked for.
    [InlineData(false, false, 128, 64, 192)]
    [InlineData(true, true, 128, 64, 192)]
    // Composed in the HDR target (a pipeline without a scene phase): decoded, to be tonemapped with the scene.
    [InlineData(true, false, 56, 12, 136)]
    public void TheVeil_CoversTheRightHalfView_InTheColourOfItsDestination(bool linear, bool composedAfterTonemap, byte r, byte g, byte b)
    {
        var pixels = new Color[Width * Height];
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var harness = new WorldVideoHarness(null, device);
            harness.PrepareRendering(GpuDeviceHost.Instance.Game);
            Coverage.SetSpriteRendererComponent(harness.Game, harness.Renderer);

            var camera = new PerspectiveCameraComponent();
            camera.OnScreenResized(Width / 2, Height);
            var view = new RenderView(harness.World, camera, new Coverage.StubRenderSurface());
            harness.Game.GameManager.ViewManager.Add(view);

            using var pixel = new Texture2D(device, 1, 1, false, SurfaceFormat.Color);
            pixel.SetData(new[] { Color.White });
            var component = new ScreenEffectComponent(harness.Game);
            Coverage.SetPixelTexture(component, pixel);
            component.Service.SetOverlay(128, 64, 192, 255, SpriteBlendMode.AlphaBlend);
            component.Update(new GameTime());
            Assert.True(view.TryGetScreenLayerOrder(component, out _));

            // The right half of the target is the view, as a split view would be.
            var viewport = new Rectangle(Width / 2, 0, Width / 2, Height);
            var eye = new Vector3(0f, 2f, 7f);
            var frame = new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 1f, 0.1f, 100f), eye, viewport)
            {
                Environment = new ResolvedEnvironmentSettings() with { LinearColorActive = linear },
                ComposedAfterTonemap = composedAfterTonemap,
            };

            using var target = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            var previousTargets = device.GetRenderTargets();
            device.SetRenderTarget(target);
            device.Viewport = new Viewport(viewport.X, viewport.Y, viewport.Width, viewport.Height);
            device.ScissorRectangle = new Rectangle(0, 0, Width, Height);
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(Background, Background, Background, (byte)255), 1f, 0);

            ((IScreenLayer)component).Draw(device, view, in frame);

            device.SetRenderTargets(previousTargets);
            target.GetData(pixels);
            component.Dispose();
        });

        Assert.All(new[] { 0, Width / 4, Width / 2 - 1 }, x => Assert.Equal(new Color(Background, Background, Background, (byte)255), pixels[(Height / 2 * Width) + x]));
        Assert.All(new[] { Width / 2, 3 * Width / 4, Width - 1 }, x =>
        {
            var pixel = pixels[(Height / 2 * Width) + x];
            Assert.InRange(pixel.R, r - 1, r + 1);
            Assert.InRange(pixel.G, g - 1, g + 1);
            Assert.InRange(pixel.B, b - 1, b + 1);
        });
    }

    /// <summary>
    /// Under a 2D camera, a 2D layer under the veil makes it a screen-space layer; when the game moves the 2D layer back above
    /// the veil after <see cref="ScreenEffectComponent.Update"/>, before the view is drawn, the frame keeps its veil: the path
    /// chosen by the update holds for the frame (ADR-0391). The next update puts the overlay back on the world path.
    /// </summary>
    [GpuFact]
    public void TheVeil_IsStillDrawn_WhenThe2dLayerMovesAboveItBeforeTheFrameIsDrawn()
    {
        var pixels = new Color[Width * Height];
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var harness = new WorldVideoHarness(null, device);
            harness.PrepareRendering(GpuDeviceHost.Instance.Game);
            Coverage.SetSpriteRendererComponent(harness.Game, harness.Renderer);

            var camera = new Camera2dComponent();
            camera.OnScreenResized(Width, Height);
            var view = new RenderView(harness.World, camera, new Coverage.StubRenderSurface());
            harness.Game.GameManager.ViewManager.Add(view);
            var layer2d = new EmptyLayer();
            view.RegisterScreenLayer(layer2d, 50);

            using var pixel = new Texture2D(device, 1, 1, false, SurfaceFormat.Color);
            pixel.SetData(new[] { Color.White });
            var component = new ScreenEffectComponent(harness.Game);
            Coverage.SetPixelTexture(component, pixel);
            component.Service.SetOverlay(128, 64, 192, 255, SpriteBlendMode.AlphaBlend);
            component.Update(new GameTime());
            Assert.True(view.TryGetScreenLayerOrder(component, out _));

            // Before the view is drawn, the 2D layer goes back above the veil, as Renderer2DComponent.RegisterOn does.
            view.UnregisterScreenLayer(layer2d);
            view.RegisterScreenLayer(layer2d, ScreenLayerOrder.Screen2D);

            var viewport = new Rectangle(0, 0, Width, Height);
            var frame = new RenderFrame(Matrix.Identity, Matrix.Identity, Vector3.Zero, viewport);
            using var target = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            var previousTargets = device.GetRenderTargets();
            device.SetRenderTarget(target);
            device.Viewport = new Viewport(viewport.X, viewport.Y, viewport.Width, viewport.Height);
            device.ScissorRectangle = viewport;
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, new Color(Background, Background, Background, (byte)255), 1f, 0);

            ((IScreenLayer)component).Draw(device, view, in frame);

            device.SetRenderTargets(previousTargets);
            target.GetData(pixels);

            // The next update chooses the world path again: the overlay is queued with the scene and no longer registered.
            component.Update(new GameTime());
            Assert.False(view.TryGetScreenLayerOrder(component, out _));
            component.Dispose();
        });

        Assert.All(new[] { 0, Width / 2, Width - 1 }, x =>
        {
            var pixel = pixels[(Height / 2 * Width) + x];
            Assert.InRange(pixel.R, 127, 129);
            Assert.InRange(pixel.G, 63, 65);
            Assert.InRange(pixel.B, 191, 193);
        });
    }

    private sealed class EmptyLayer : IScreenLayer
    {
        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
        {
        }
    }
}
