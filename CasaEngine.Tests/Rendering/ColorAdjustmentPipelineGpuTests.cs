using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The colour settings of the display image (ADR-0156) through the whole pipeline: the settings of the world, the resolver, the
/// frame, <c>DrawTonemap</c> (with and without the FXAA path) and the tonemap shader, down to the pixels of a view rendered into
/// a <see cref="RenderTargetSurface"/>. The world holds nothing: the image is the plain background the pipeline draws for it.
/// The model is computed on the processor from the neutral render: for a display value <c>x</c> (read on 8 bits) the order
/// offset, brightness, contrast with 0.2, 0.5 and 1.6 gives <c>0.8 x - 0.14</c>, which no other order of the three operations
/// gives. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class ColorAdjustmentPipelineGpuTests
{
    private const int Width = 32;
    private const int Height = 24;
    private const float Tolerance = 2.0f / 255.0f;

    private static readonly Adjustment Neutral = new(1.0f, 1.0f, Vector3.Zero);
    private static readonly Adjustment OrderCase = new(0.5f, 1.6f, new Vector3(0.2f));

    private readonly ITestOutputHelper _output;

    public ColorAdjustmentPipelineGpuTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [GpuFact]
    public void TheOrderCase_FollowsOffsetThenBrightnessThenContrast_WithoutAndWithFxaa()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();
            var (view, surface) = scope.AddView();

            foreach (var antiAliasing in new[] { AntiAliasingMode.None, AntiAliasingMode.Fxaa })
            {
                var neutral = Center(Render(scope, view, surface, Neutral, antiAliasing));
                AssertBackgroundIsUsable(neutral);

                var adjusted = Center(Render(scope, view, surface, OrderCase, antiAliasing));
                _output.WriteLine($"{antiAliasing}: neutral {neutral}, adjusted {adjusted}.");
                AssertChannels(adjusted, neutral, x => 0.8f * x - 0.14f, $"the order case with {antiAliasing}");

                var neutralAgain = Center(Render(scope, view, surface, Neutral, antiAliasing));
                Assert.Equal(neutral, neutralAgain);
            }
        });
    }

    [GpuFact]
    public void EachSettingAlone_FollowsItsModel_AndMovesTheImage()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();
            var (view, surface) = scope.AddView();
            var neutral = Center(Render(scope, view, surface, Neutral, AntiAliasingMode.None));
            AssertBackgroundIsUsable(neutral);

            var cases = new (string Name, Adjustment Adjustment, Func<float, float> Model)[]
            {
                ("brightness", new Adjustment(0.5f, 1.0f, Vector3.Zero), x => 0.5f * x),
                ("contrast", new Adjustment(1.0f, 1.6f, Vector3.Zero), x => 1.6f * x - 0.3f),
                ("offset", new Adjustment(1.0f, 1.0f, new Vector3(0.2f)), x => x + 0.2f),
            };

            foreach (var (name, adjustment, model) in cases)
            {
                var adjusted = Center(Render(scope, view, surface, adjustment, AntiAliasingMode.None));
                _output.WriteLine($"{name}: neutral {neutral}, adjusted {adjusted}.");
                AssertChannels(adjusted, neutral, model, name);

                int largestDifference = Math.Max(
                    Math.Abs(adjusted.R - neutral.R), Math.Max(Math.Abs(adjusted.G - neutral.G), Math.Abs(adjusted.B - neutral.B)));
                Assert.True(largestDifference > 4, $"{name} must move the image by more than 4 / 255 on a channel, moved {largestDifference}");
            }

            Assert.Equal(neutral, Center(Render(scope, view, surface, Neutral, AntiAliasingMode.None)));
        });
    }

    [GpuFact]
    public void InLegacy_TheThreeSettingsHaveNoEffect()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();
            var (view, surface) = scope.AddView();

            var neutral = Render(scope, view, surface, Neutral, AntiAliasingMode.None, ColorPipelineMode.Legacy);
            var adjusted = Render(scope, view, surface, OrderCase, AntiAliasingMode.None, ColorPipelineMode.Legacy);

            Assert.Equal(neutral, adjusted);
            Assert.Equal(Color.CornflowerBlue.R, Center(neutral).R);

            // The same settings do change the image in LinearHdr, so the equality above is not a rendering that ignores everything.
            var linearNeutral = Center(Render(scope, view, surface, Neutral, AntiAliasingMode.None));
            var linearAdjusted = Center(Render(scope, view, surface, OrderCase, AntiAliasingMode.None));
            Assert.NotEqual(linearNeutral, linearAdjusted);
            Render(scope, view, surface, Neutral, AntiAliasingMode.None);
        });
    }

    private static Color[] Render(
        PipelineScope scope,
        RenderView view,
        RenderTargetSurface surface,
        Adjustment adjustment,
        AntiAliasingMode antiAliasing,
        ColorPipelineMode mode = ColorPipelineMode.LinearHdr)
    {
        var settings = view.World.EnvironmentSettings;
        settings.ColorPipeline.Mode = mode;
        settings.ColorPipeline.AntiAliasing = antiAliasing;
        settings.ColorPipeline.Brightness = adjustment.Brightness;
        settings.ColorPipeline.Contrast = adjustment.Contrast;
        settings.ColorPipeline.ColorOffset = adjustment.Offset;
        settings.MarkDirty();

        scope.Pipeline.Render(new[] { view });

        var device = GpuDeviceHost.Instance.GraphicsDevice;
        device.SetRenderTarget(null);
        var pixels = new Color[Width * Height];
        surface.RenderTarget.GetData(pixels);
        return pixels;
    }

    private static Color Center(Color[] pixels) => pixels[(Height / 2) * Width + Width / 2];

    private static void AssertBackgroundIsUsable(Color neutral)
    {
        Assert.InRange(neutral.R / 255.0f, 0.3f, 1.0f);
        Assert.InRange(neutral.G / 255.0f, 0.3f, 1.0f);
        Assert.InRange(neutral.B / 255.0f, 0.3f, 1.0f);
    }

    private static void AssertChannels(Color adjusted, Color neutral, Func<float, float> model, string label)
    {
        AssertChannel(adjusted.R, neutral.R, model, label + " (R)");
        AssertChannel(adjusted.G, neutral.G, model, label + " (G)");
        AssertChannel(adjusted.B, neutral.B, model, label + " (B)");
    }

    private static void AssertChannel(byte adjusted, byte neutral, Func<float, float> model, string label)
    {
        float expected = Math.Clamp(model(neutral / 255.0f), 0.0f, 1.0f);
        Assert.True(
            Math.Abs(adjusted / 255.0f - expected) <= Tolerance,
            $"{label}: expected {expected * 255.0f:F1} / 255 from x = {neutral}, got {adjusted}");
    }

    private readonly record struct Adjustment(float Brightness, float Contrast, Vector3 Offset);

    /// <summary>A render pipeline with the tonemap and FXAA effects, on a private pool installed as the shared one for the test.</summary>
    private sealed class PipelineScope : IDisposable
    {
        private readonly RenderTargetPool _previousShared;
        private readonly SpriteBatch _spriteBatch;
        private readonly List<IDisposable> _surfaces = new();

        public PipelineScope()
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            _previousShared = RenderTargetPool.Shared;
            Pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = Pool;

            _spriteBatch = new SpriteBatch(device);
            Pipeline = new RenderPipeline(device, Array.Empty<IViewFlushableRenderer>(), _spriteBatch);
            var content = GpuDeviceHost.Instance.Game.Content;
            Pipeline.SetTonemapEffect(content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
            Pipeline.SetFxaaEffect(content.Load<Effect>(BuiltInShaderCatalog.FxaaContentName));
        }

        public RenderTargetPool Pool { get; }

        public RenderPipeline Pipeline { get; }

        public (RenderView View, RenderTargetSurface Surface) AddView()
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var surface = new RenderTargetSurface(device, Width, Height, SurfaceFormat.Color, DepthFormat.Depth24, Pool);
            _surfaces.Add(surface);

            var world = new World();
            world.EnvironmentSettings.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
            world.EnvironmentSettings.MarkDirty();

            var camera = new PerspectiveCameraComponent();
            camera.SetPositionAndTarget(new Vector3(0.0f, 0.0f, -5.0f), Vector3.Zero);
            camera.OnScreenResized(Width, Height);
            camera.FarPlane = 1000.0f;
            camera.NearPlane = 1.0f;

            return (new RenderView(world, camera, surface), surface);
        }

        public void Dispose()
        {
            foreach (var surface in _surfaces)
            {
                surface.Dispose();
            }

            Pipeline.Dispose();
            _spriteBatch.Dispose();
            RenderTargetPool.Shared = _previousShared;
            Pool.Dispose();
        }
    }
}
