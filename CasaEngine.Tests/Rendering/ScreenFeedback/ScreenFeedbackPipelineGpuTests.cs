using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.FrozenFrames;
using CasaEngine.Framework.Rendering.ScreenFeedback;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Shaders;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering.ScreenFeedback;

/// <summary>
/// ADR-0288, T1.3: the screen feedback pass inside <see cref="RenderPipeline.Render"/>, on a real device, on a view drawn
/// into the back buffer. The view is a cleared colour (the scene is that colour everywhere), so the back buffer read back
/// is a predictable image. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class ScreenFeedbackPipelineGpuTests
{
    private static readonly Color First = new(200, 100, 50, 255);
    private static readonly Color Second = new(0, 0, 100, 255);

    // The first step keeps the image of the view, the next ones average the history and the image of the view.
    private const string EffectSource = @"
#if OPENGL
#define PS_MODEL ps_3_0
#else
#define PS_MODEL ps_4_0
#endif

Texture2D SceneTexture;
sampler2D SceneSampler = sampler_state { Texture = <SceneTexture>; MinFilter = Point; MagFilter = Point; AddressU = Clamp; AddressV = Clamp; };
Texture2D HistoryTexture;
sampler2D HistorySampler = sampler_state { Texture = <HistoryTexture>; MinFilter = Point; MagFilter = Point; AddressU = Clamp; AddressV = Clamp; };
float HistoryValid;

struct PS_INPUT { float4 position : SV_POSITION; float4 color : COLOR0; float2 textureCoordinates : TEXCOORD0; };

float4 PS_Feedback(PS_INPUT input) : COLOR0
{
    float4 scene = tex2D(SceneSampler, input.textureCoordinates);
    float4 history = tex2D(HistorySampler, input.textureCoordinates);
    float4 mixed = HistoryValid > 0.5f ? 0.5f * history + 0.5f * scene : scene;
    return float4(mixed.rgb, 1.0f);
}

technique Feedback { pass P0 { PixelShader = compile PS_MODEL PS_Feedback(); } }
";

    private sealed class NothingPipeline : IViewRenderPipeline
    {
        public void RenderView(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame, IReadOnlyList<IViewFlushableRenderer> renderers)
        {
        }
    }

    [GpuTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void TheEffectAdvancesOnlyOnAStep_AndTheBackBufferShowsTheOutput(bool retention, bool hdr)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope(retention, hdr);

            // The live images, without the pass: in the HDR pipeline the tone curve changes the colours, so every expected
            // image is built from what the view really shows.
            var liveFirst = scope.LiveColor(First);
            var liveSecond = scope.LiveColor(Second);
            var liveLime = scope.LiveColor(Color.Lime);
            Assert.NotEqual(liveFirst, liveSecond);

            scope.Service.Start(scope.Effect);

            // Before any step the live image is shown.
            scope.View.ClearColor = First;
            scope.Render();
            AssertAll(liveFirst, scope.ReadBackBuffer(), 1);

            // First step: no history, the output is the image of the view.
            scope.Service.Step();
            scope.Render();
            AssertAll(liveFirst, scope.ReadBackBuffer(), 1);

            // Second step: the average of the output and the new image of the view.
            scope.View.ClearColor = Second;
            scope.Service.Step();
            scope.Render();
            var average = Average(liveFirst, liveSecond);
            AssertAll(average, scope.ReadBackBuffer(), 2);

            // A tour without a step: the view is drawn in another colour, the last output is shown.
            scope.View.ClearColor = Color.Lime;
            scope.Render();
            AssertAll(average, scope.ReadBackBuffer(), 2);
            Assert.NotEqual(liveLime, average);

            if (retention)
            {
                // The retained frame, the source of a capture, is the image shown.
                AssertAll(average, scope.ReadRetained(), 2);
            }

            // The next step averages the last output with the view of that tour, not with the one that was replaced.
            scope.Service.Step();
            scope.Render();
            AssertAll(Average(average, liveLime), scope.ReadBackBuffer(), 3);

            // Stop: the live image is back at the next tour, and the history targets are given back.
            scope.Service.Stop();
            scope.Render();
            AssertAll(liveLime, scope.ReadBackBuffer(), 1);
            scope.Component.Release();
            Assert.False(scope.Pass.HoldsTargets);
        });
    }

    // ---- ADR-0289: a view drawn into the render target of its own surface (a buffered virtual resolution view) ----

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnARenderTargetView_TheEffectAdvancesOnlyOnAStep_AndTheSurfaceTargetHoldsTheOutput(bool hdr)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope(retention: false, hdr, surfaceSize: new Point(320, 240));
            var liveFirst = scope.LiveColor(First);
            var liveSecond = scope.LiveColor(Second);
            var liveLime = scope.LiveColor(Color.Lime);
            Assert.NotEqual(liveFirst, liveSecond);

            scope.Service.Start(scope.Effect);

            // Before any step the live image is shown, and the pass holds nothing.
            scope.View.ClearColor = First;
            scope.Render();
            AssertAll(liveFirst, scope.ReadView(), 1);
            Assert.False(scope.Pass.HoldsTargets);

            // First step: no history, the output is the image of the view.
            scope.Service.Step();
            scope.Render();
            AssertAll(liveFirst, scope.ReadView(), 1);

            // The history is at the size of the surface, not of the back buffer.
            Assert.NotNull(scope.Pass.Output);
            Assert.Equal(320, scope.Pass.Output.Width);
            Assert.Equal(240, scope.Pass.Output.Height);

            // Second step: the average of the output and the new image of the view.
            scope.View.ClearColor = Second;
            scope.Service.Step();
            scope.Render();
            var average = Average(liveFirst, liveSecond);
            AssertAll(average, scope.ReadView(), 2);

            // A tour without a step: the view is drawn in another colour, the last output is shown.
            scope.View.ClearColor = Color.Lime;
            scope.Render();
            AssertAll(average, scope.ReadView(), 2);
            Assert.NotEqual(liveLime, average);

            // Stop: the live image is back at the next tour, and the history targets are given back.
            scope.Service.Stop();
            scope.Render();
            AssertAll(liveLime, scope.ReadView(), 1);
            scope.Component.Release();
            Assert.False(scope.Pass.HoldsTargets);
        });
    }

    [GpuFact]
    public void OnARenderTargetView_ASizeChangeStartsAgainFromAnInvalidHistory()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope(retention: false, hdr: false, surfaceSize: new Point(320, 240));
            scope.Service.Start(scope.Effect);
            scope.View.ClearColor = First;
            scope.Service.Step();
            scope.Render();
            scope.View.ClearColor = Second;
            scope.Service.Step();
            scope.Render();

            scope.ResizeSurface(160, 120);
            scope.View.ClearColor = Color.Lime;
            scope.Service.Step();
            scope.Render();

            // A new history of the new size: the output is the image of the view, not an average with the old output.
            Assert.Equal(160, scope.Pass.Output.Width);
            AssertAll(Color.Lime, scope.ReadView(), 1);
        });
    }

    [GpuFact]
    public void OnARenderTargetView_WithoutAPass_TheTargetIsTheLiveImage()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope(retention: false, hdr: false, surfaceSize: new Point(320, 240));
            scope.View.ClearColor = First;
            scope.Render();
            AssertAll(First, scope.ReadView(), 0);

            scope.View.ClearColor = Second;
            scope.Render();
            AssertAll(Second, scope.ReadView(), 0);
            Assert.False(scope.Pass.HoldsTargets);
        });
    }

    [GpuFact]
    public void OnARenderTargetView_AViewThatKeepsItsColour_IsNotTakenByThePass()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope(retention: false, hdr: false, surfaceSize: new Point(320, 240));
            scope.View.ClearColor = First;
            scope.Render();
            scope.View.ClearColorBuffer = false;
            scope.View.ClearColor = Second;
            scope.Service.Start(scope.Effect);
            scope.Service.Step();

            scope.Render();

            Assert.False(scope.Pass.HoldsTargets);
            Assert.True(scope.Service.StepPending);
            AssertAll(First, scope.ReadView(), 0);
        });
    }

    [GpuFact]
    public void AViewThatKeepsItsColour_IsNotTakenByThePass_AndWarnsNothingBlocking()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope(retention: false, hdr: false);
            scope.View.ClearColor = First;
            scope.Render();
            scope.View.ClearColorBuffer = false;
            scope.View.ClearColor = Second;
            scope.Service.Start(scope.Effect);
            scope.Service.Step();

            scope.Render();

            Assert.False(scope.Pass.HoldsTargets);
            Assert.True(scope.Service.StepPending);
            AssertAll(First, scope.ReadBackBuffer(), 1);
        });
    }

    [GpuFact]
    public void WithoutAnActivePass_TheBackBufferIsTheLiveImage()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope(retention: false, hdr: false);
            scope.View.ClearColor = First;
            scope.Render();
            AssertAll(First, scope.ReadBackBuffer(), 1);

            scope.View.ClearColor = Second;
            scope.Render();
            AssertAll(Second, scope.ReadBackBuffer(), 1);
            Assert.False(scope.Pass.HoldsTargets);
        });
    }

    private static Color Average(Color a, Color b) => new((a.R + b.R) / 2, (a.G + b.G) / 2, (a.B + b.B) / 2);

    private static void AssertAll(Color expected, Color[] pixels, int tolerance)
    {
        foreach (int index in new[] { 0, pixels.Length / 2, pixels.Length - 1 })
        {
            Assert.InRange(pixels[index].R, expected.R - tolerance, expected.R + tolerance);
            Assert.InRange(pixels[index].G, expected.G - tolerance, expected.G + tolerance);
            Assert.InRange(pixels[index].B, expected.B - tolerance, expected.B + tolerance);
        }
    }

    private sealed class PipelineScope : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly SpriteBatch _spriteBatch;
        private readonly RenderTargetPool _previousShared;
        private readonly RenderTargetPool _pool;
        private readonly FrameRetention _retention;
        private readonly RenderPipeline _pipeline;

        private readonly RenderTargetSurface _surface;

        public PipelineScope(bool retention, bool hdr, Point? surfaceSize = null)
        {
            _device = GpuDeviceHost.Instance.GraphicsDevice;
            _previousShared = RenderTargetPool.Shared;
            _pool = new RenderTargetPool(_device);
            RenderTargetPool.Shared = _pool;
            _spriteBatch = new SpriteBatch(_device);
            _pipeline = new RenderPipeline(_device, Array.Empty<IViewFlushableRenderer>(), _spriteBatch);

            if (hdr)
            {
                _pipeline.SetTonemapEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
            }

            var width = _device.PresentationParameters.BackBufferWidth;
            var height = _device.PresentationParameters.BackBufferHeight;
            var world = new World();
            if (hdr)
            {
                world.EnvironmentSettings.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
                world.EnvironmentSettings.MarkDirty();
            }

            var camera = new Camera2dComponent();
            if (surfaceSize is { } size)
            {
                _surface = new RenderTargetSurface(_device, size.X, size.Y);
            }

            IRenderSurface surface = _surface != null ? _surface : new BackBufferSurface(new Rectangle(0, 0, width, height));
            View = new RenderView(world, camera, surface)
            {
                Pipeline = new NothingPipeline(),
            };

            Service = new ScreenFeedbackService();
            Pass = new ScreenFeedbackPass(Service) { TargetView = View };
            Component = new PassHandle(Pass);
            _pipeline.ScreenFeedback = Pass;

            _retention = new FrameRetention(new FrozenFrameService()) { TargetView = View, Enabled = retention };
            _pipeline.Retention = _retention;

            Effect = CompileEffect(_device);
        }

        public RenderView View { get; }

        public ScreenFeedbackService Service { get; }

        public ScreenFeedbackPass Pass { get; }

        public PassHandle Component { get; }

        public Effect Effect { get; }

        public void Render() => _pipeline.Render(new[] { View });

        /// <summary>The colour the back buffer shows for a view cleared to <paramref name="clearColor"/>, the pass being off.</summary>
        public Color LiveColor(Color clearColor)
        {
            View.ClearColor = clearColor;
            Render();
            return ReadView()[0];
        }

        /// <summary>The image of the view: the target of its surface for a view drawn into its own target, else the back buffer.</summary>
        public Color[] ReadView()
        {
            if (_surface == null)
            {
                return ReadBackBuffer();
            }

            var target = _surface.RenderTarget;
            var pixels = new Color[target.Width * target.Height];
            target.GetData(pixels);
            return pixels;
        }

        public void ResizeSurface(int width, int height)
        {
            _surface.EnsureSize(width, height);
        }

        public Color[] ReadBackBuffer()
        {
            var pixels = new Color[_device.PresentationParameters.BackBufferWidth * _device.PresentationParameters.BackBufferHeight];
            _device.GetBackBufferData(pixels);
            return pixels;
        }

        public Color[] ReadRetained()
        {
            var target = _retention.RetainedTarget;
            Assert.NotNull(target);
            var pixels = new Color[target.Width * target.Height];
            target.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            Pass.Dispose();
            Effect.Dispose();
            _surface?.Dispose();
            _retention.Dispose();
            _pipeline.Dispose();
            _spriteBatch.Dispose();
            RenderTargetPool.Shared = _previousShared;
            _pool.Dispose();
        }
    }

    /// <summary>What <c>ScreenFeedbackComponent.Update</c> does once the pass is stopped.</summary>
    private sealed class PassHandle
    {
        private readonly ScreenFeedbackPass _pass;

        public PassHandle(ScreenFeedbackPass pass) => _pass = pass;

        public void Release()
        {
            if (!_pass.Service.IsActive)
            {
                _pass.ReleaseTargets();
            }
        }
    }

    private static Effect CompileEffect(GraphicsDevice device)
    {
        string path = Path.Combine(Path.GetTempPath(), "screen-feedback-pipeline-" + Guid.NewGuid().ToString("N") + ".fx");
        File.WriteAllText(path, EffectSource);
        try
        {
            var compiled = ShaderCompiler.Compile(path, string.Empty, TargetPlatform.DesktopGL, EffectProcessorDebugMode.Optimize);
            Assert.True(compiled.ByteCode is { Length: > 0 }, "the trial shader did not compile: " + compiled.Logs);
            return new Effect(device, compiled.ByteCode);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
