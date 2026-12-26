using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.FrozenFrames;
using CasaEngine.Framework.Rendering.ScreenFeedback;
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
/// ADR-0294: the window scope of the screen feedback pass inside <see cref="RenderPipeline.Render"/>, on a real device. The
/// test back buffer is 256 x 192; a view of 100 x 100 drawn into its own target and shown in <c>BufferedFit</c> is posed at
/// 192 x 192 (scale 1.92), so the image has bands of 32 pixels on the left and on the right. Skipped where no device can be
/// created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class ScreenFeedbackWindowGpuTests
{
    private const int VirtualSize = 100;
    private const int BandWidth = 32;

    private static readonly Color Constant = new(10, 200, 30, 255);
    private static readonly Color First = new(200, 100, 50, 255);
    private static readonly Color Second = new(0, 0, 100, 255);

    private const string Header = @"
#if OPENGL
#define PS_MODEL ps_3_0
#else
#define PS_MODEL ps_4_0
#endif

struct PS_INPUT { float4 position : SV_POSITION; float4 color : COLOR0; float2 textureCoordinates : TEXCOORD0; };
";

    // Writes a constant colour, whatever the image.
    private const string ConstantEffectSource = Header + @"
float4 PS_Constant(PS_INPUT input) : COLOR0 { return float4(10.0f / 255.0f, 200.0f / 255.0f, 30.0f / 255.0f, 1.0f); }
technique Constant { pass P0 { PixelShader = compile PS_MODEL PS_Constant(); } }
";

    // Writes PresentedRect or ViewSize in the colour: grey = value / 512, the value chosen by Which.
    private const string ReportEffectSource = Header + @"
float4 PresentedRect;
float2 ViewSize;
float Which;

float4 PS_Report(PS_INPUT input) : COLOR0
{
    float v = Which < 0.5f ? PresentedRect.x
            : Which < 1.5f ? PresentedRect.y
            : Which < 2.5f ? PresentedRect.z
            : Which < 3.5f ? PresentedRect.w
            : Which < 4.5f ? ViewSize.x
            : ViewSize.y;
    v = v / 512.0f;
    return float4(v, v, v, 1.0f);
}
technique Report { pass P0 { PixelShader = compile PS_MODEL PS_Report(); } }
";

    // The first step keeps the image, the next ones average the history and the image.
    private const string AccumulateEffectSource = Header + @"
Texture2D SceneTexture;
sampler2D SceneSampler = sampler_state { Texture = <SceneTexture>; MinFilter = Point; MagFilter = Point; AddressU = Clamp; AddressV = Clamp; };
Texture2D HistoryTexture;
sampler2D HistorySampler = sampler_state { Texture = <HistoryTexture>; MinFilter = Point; MagFilter = Point; AddressU = Clamp; AddressV = Clamp; };
float HistoryValid;

float4 PS_Accumulate(PS_INPUT input) : COLOR0
{
    float4 scene = tex2D(SceneSampler, input.textureCoordinates);
    float4 history = tex2D(HistorySampler, input.textureCoordinates);
    float4 mixed = HistoryValid > 0.5f ? 0.5f * history + 0.5f * scene : scene;
    return float4(mixed.rgb, 1.0f);
}
technique Accumulate { pass P0 { PixelShader = compile PS_MODEL PS_Accumulate(); } }
";

    public enum PresenterKind
    {
        Virtual,
        Texture,
        BackBuffer,
        None,
    }

    // ---- View scope: nothing changes ----

    [GpuFact]
    public void ViewScope_TheBandsStayBlack_AndTheEffectWorksAtTheVirtualSize()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new WindowScope(ConstantEffectSource, PresenterKind.Virtual);
            Assert.True(scope.Presented.Width < scope.WindowWidth);

            scope.Service.Start(scope.Effect, new ScreenFeedbackOptions { Scope = ScreenFeedbackScope.View });
            scope.Service.Step();
            scope.Render();

            var window = scope.ReadBackBuffer();
            AssertColumn(window, scope.WindowWidth, 0, Color.Black, 0);
            AssertColumn(window, scope.WindowWidth, scope.WindowWidth - 1, Color.Black, 0);
            AssertPixel(Constant, window[scope.CentreIndex], 1);

            // The history is at the virtual size.
            Assert.Equal(VirtualSize, scope.Pass.Output.Width);
            Assert.Equal(VirtualSize, scope.Pass.Output.Height);
        });
    }

    [GpuFact]
    public void ViewScope_IsTheDefault()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new WindowScope(ConstantEffectSource, PresenterKind.Virtual);

            scope.Service.Start(scope.Effect);
            scope.Service.Step();
            scope.Render();

            var window = scope.ReadBackBuffer();
            AssertColumn(window, scope.WindowWidth, 0, Color.Black, 0);
            Assert.Equal(VirtualSize, scope.Pass.Output.Width);
        });
    }

    // ---- Window scope ----

    [GpuFact]
    public void WindowScope_AnEffectThatWritesAConstant_CoversEveryPixelOfTheWindow_BandsIncluded()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new WindowScope(ConstantEffectSource, PresenterKind.Virtual);

            // The test is not vacuous: the bands exist.
            Assert.True(scope.Presented.Width < scope.WindowWidth);
            Assert.Equal(new Rectangle(BandWidth, 0, 192, 192), scope.Presented);

            scope.Service.Start(scope.Effect, new ScreenFeedbackOptions { Scope = ScreenFeedbackScope.Window });
            scope.Service.Step();
            scope.Render();

            var window = scope.ReadBackBuffer();
            for (var i = 0; i < window.Length; i++)
            {
                AssertPixel(Constant, window[i], 1);
            }

            // The history is at the size of the window.
            Assert.Equal(scope.WindowWidth, scope.Pass.Output.Width);
            Assert.Equal(scope.WindowHeight, scope.Pass.Output.Height);
        });
    }

    [GpuFact]
    public void WindowScope_TheEffectReceivesThePresentedRectAndTheWindowSize()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new WindowScope(ReportEffectSource, PresenterKind.Virtual);
            scope.Service.Start(scope.Effect, new ScreenFeedbackOptions { Scope = ScreenFeedbackScope.Window });

            var reported = new int[6];
            for (var which = 0; which < reported.Length; which++)
            {
                scope.Effect.Parameters["Which"].SetValue((float)which);
                scope.Service.Step();
                scope.Render();
                reported[which] = (int)MathF.Round(scope.ReadBackBuffer()[scope.CentreIndex].R * 512.0f / 255.0f);
            }

            AssertNear(scope.Presented.X, reported[0]);
            AssertNear(scope.Presented.Y, reported[1]);
            AssertNear(scope.Presented.Width, reported[2]);
            AssertNear(scope.Presented.Height, reported[3]);
            AssertNear(256, reported[4]);
            AssertNear(192, reported[5]);
        });
    }

    [GpuFact]
    public void ViewScope_ThePresentedRectIsTheWholeTarget_AndTheSizeIsTheViewSize()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new WindowScope(ReportEffectSource, PresenterKind.Virtual);
            scope.Service.Start(scope.Effect);

            var reported = new int[6];
            for (var which = 0; which < reported.Length; which++)
            {
                scope.Effect.Parameters["Which"].SetValue((float)which);
                scope.Service.Step();
                scope.Render();
                reported[which] = (int)MathF.Round(scope.ReadView()[VirtualSize * VirtualSize / 2 + VirtualSize / 2].R * 512.0f / 255.0f);
            }

            AssertNear(0, reported[0]);
            AssertNear(0, reported[1]);
            AssertNear(VirtualSize, reported[2]);
            AssertNear(VirtualSize, reported[3]);
            AssertNear(VirtualSize, reported[4]);
            AssertNear(VirtualSize, reported[5]);
        });
    }

    [GpuFact]
    public void WindowScope_TheHistoryIsAtTheWindowSize_AndTheSecondImageReadsTheFirst()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new WindowScope(AccumulateEffectSource, PresenterKind.Virtual);
            var liveFirst = scope.LiveWindowColor(First);
            var liveSecond = scope.LiveWindowColor(Second);
            Assert.NotEqual(liveFirst, liveSecond);

            scope.Service.Start(scope.Effect, new ScreenFeedbackOptions { Scope = ScreenFeedbackScope.Window });

            // First step: no history, the image of the window as the presenter shows it.
            scope.View.ClearColor = First;
            scope.Service.Step();
            scope.Render();
            var window = scope.ReadBackBuffer();
            AssertPixel(liveFirst, window[scope.CentreIndex], 1);
            AssertPixel(Color.Black, window[0], 0);

            // Second step: the average of the first output and the new image, in the picture and in the bands.
            scope.View.ClearColor = Second;
            scope.Service.Step();
            scope.Render();
            window = scope.ReadBackBuffer();
            AssertPixel(Average(liveFirst, liveSecond), window[scope.CentreIndex], 2);
            AssertPixel(Color.Black, window[0], 0);
            Assert.Equal(scope.WindowWidth, scope.Pass.Output.Width);

            // A tour without a step shows the last output as it is.
            scope.View.ClearColor = Color.Lime;
            scope.Render();
            AssertPixel(Average(liveFirst, liveSecond), scope.ReadBackBuffer()[scope.CentreIndex], 2);
        });
    }

    [GpuFact]
    public void WindowScope_AfterStop_TheBandsAreBlackAgainAndTheImageIsTheLiveOne()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new WindowScope(ConstantEffectSource, PresenterKind.Virtual);
            var live = scope.LiveWindowColor(First);
            var liveWindow = scope.ReadBackBuffer();
            AssertColumn(liveWindow, scope.WindowWidth, 0, Color.Black, 0);

            scope.Service.Start(scope.Effect, new ScreenFeedbackOptions { Scope = ScreenFeedbackScope.Window });
            scope.Service.Step();
            scope.Render();
            AssertPixel(Constant, scope.ReadBackBuffer()[0], 1);

            scope.Service.Stop();
            scope.Render();

            var after = scope.ReadBackBuffer();
            AssertColumn(after, scope.WindowWidth, 0, Color.Black, 0);
            AssertColumn(after, scope.WindowWidth, scope.WindowWidth - 1, Color.Black, 0);
            AssertPixel(live, after[scope.CentreIndex], 1);
        });
    }

    [GpuFact]
    public void WindowScope_BeforeTheFirstStep_ThePresenterAloneIsShown()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new WindowScope(ConstantEffectSource, PresenterKind.Virtual);
            var live = scope.LiveWindowColor(First);

            scope.Service.Start(scope.Effect, new ScreenFeedbackOptions { Scope = ScreenFeedbackScope.Window });
            scope.Render();

            var window = scope.ReadBackBuffer();
            AssertColumn(window, scope.WindowWidth, 0, Color.Black, 0);
            AssertPixel(live, window[scope.CentreIndex], 1);
            Assert.False(scope.Pass.HoldsTargets);
        });
    }

    // ---- Window scope on a view the presenter of which does not cover the window ----

    [GpuTheory]
    [InlineData(PresenterKind.Texture)]
    [InlineData(PresenterKind.BackBuffer)]
    [InlineData(PresenterKind.None)]
    public void WindowScope_OnAnotherPresenter_GivesTheImageOfTheViewScope(PresenterKind kind)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new WindowScope(AccumulateEffectSource, kind);

            Color[] Play(ScreenFeedbackScope feedbackScope)
            {
                scope.Service.Start(scope.Effect, new ScreenFeedbackOptions { Scope = feedbackScope });
                scope.View.ClearColor = First;
                scope.Service.Step();
                scope.Render();
                scope.View.ClearColor = Second;
                scope.Service.Step();
                scope.Render();
                var shown = scope.ReadWhatIsShown();
                var size = scope.Pass.Output.Width;
                scope.Service.Stop();
                scope.Pass.ReleaseTargets();
                scope.Render();
                Assert.Equal(VirtualSize, size);
                return shown;
            }

            var viewImage = Play(ScreenFeedbackScope.View);
            var windowImage = Play(ScreenFeedbackScope.Window);

            Assert.Equal(viewImage.Length, windowImage.Length);
            for (var i = 0; i < viewImage.Length; i++)
            {
                Assert.Equal(viewImage[i], windowImage[i]);
            }
        });
    }

    // ---- Helpers ----

    private static void AssertNear(int expected, int actual) => Assert.InRange(actual, expected - 3, expected + 3);

    private static Color Average(Color a, Color b) => new((a.R + b.R) / 2, (a.G + b.G) / 2, (a.B + b.B) / 2);

    private static void AssertPixel(Color expected, Color actual, int tolerance)
    {
        Assert.InRange(actual.R, expected.R - tolerance, expected.R + tolerance);
        Assert.InRange(actual.G, expected.G - tolerance, expected.G + tolerance);
        Assert.InRange(actual.B, expected.B - tolerance, expected.B + tolerance);
    }

    private static void AssertColumn(Color[] pixels, int width, int column, Color expected, int tolerance)
    {
        for (var y = 0; y < pixels.Length / width; y++)
        {
            AssertPixel(expected, pixels[y * width + column], tolerance);
        }
    }

    private sealed class NothingPipeline : IViewRenderPipeline
    {
        public void RenderView(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame, IReadOnlyList<IViewFlushableRenderer> renderers)
        {
        }
    }

    /// <summary>A presenter the pass does not know: it stretches the target of the view over a rectangle of the window.</summary>
    private sealed class StretchPresenter : IViewPresenter
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Rectangle _destination;

        public StretchPresenter(SpriteBatch spriteBatch, Rectangle destination)
        {
            _spriteBatch = spriteBatch;
            _destination = destination;
        }

        public void Present(GraphicsDevice graphicsDevice, RenderView view)
        {
            _spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            _spriteBatch.Draw(view.Surface.RenderTarget, _destination, Color.White);
            _spriteBatch.End();
        }
    }

    private sealed class WindowScope : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly SpriteBatch _spriteBatch;
        private readonly RenderTargetPool _previousShared;
        private readonly RenderTargetPool _pool;
        private readonly FrameRetention _retention;
        private readonly RenderPipeline _pipeline;
        private readonly RenderTargetSurface _surface;
        private readonly VirtualResolutionPresenter _virtualPresenter;
        private readonly PresenterKind _kind;
        private readonly TexturePresenter _texturePresenter;

        public WindowScope(string effectSource, PresenterKind kind)
        {
            _kind = kind;
            _device = GpuDeviceHost.Instance.GraphicsDevice;
            WindowWidth = _device.PresentationParameters.BackBufferWidth;
            WindowHeight = _device.PresentationParameters.BackBufferHeight;
            _previousShared = RenderTargetPool.Shared;
            _pool = new RenderTargetPool(_device);
            RenderTargetPool.Shared = _pool;
            _spriteBatch = new SpriteBatch(_device);
            _pipeline = new RenderPipeline(_device, Array.Empty<IViewFlushableRenderer>(), _spriteBatch);

            _surface = new RenderTargetSurface(_device, VirtualSize, VirtualSize);
            View = new RenderView(new World(), new Camera2dComponent(), _surface) { Pipeline = new NothingPipeline() };

            switch (kind)
            {
                case PresenterKind.Virtual:
                    _virtualPresenter = new VirtualResolutionPresenter(
                        null, VirtualResolutionMode.BufferedFit, VirtualSize, VirtualSize, WindowWidth, WindowHeight);
                    View.Presenter = _virtualPresenter;
                    Presented = _virtualPresenter.PresentedRect;
                    break;
                case PresenterKind.Texture:
                    _texturePresenter = new TexturePresenter();
                    View.Presenter = _texturePresenter;
                    break;
                case PresenterKind.BackBuffer:
                    View.Presenter = new StretchPresenter(_spriteBatch, new Rectangle(0, 0, WindowWidth, WindowHeight));
                    break;
            }

            Service = new ScreenFeedbackService();
            Pass = new ScreenFeedbackPass(Service) { TargetView = View };
            _pipeline.ScreenFeedback = Pass;
            _retention = new FrameRetention(new FrozenFrameService()) { TargetView = View, Enabled = false };
            _pipeline.Retention = _retention;

            Effect = CompileEffect(_device, effectSource);
        }

        public int WindowWidth { get; }

        public int WindowHeight { get; }

        public int CentreIndex => WindowHeight / 2 * WindowWidth + WindowWidth / 2;

        public Rectangle Presented { get; }

        public RenderView View { get; }

        public ScreenFeedbackService Service { get; }

        public ScreenFeedbackPass Pass { get; }

        public Effect Effect { get; }

        public void Render()
        {
            // The back buffer is not cleared by a view drawn into its own target: start each tour from black, so that what is
            // read is what the tour drew.
            _device.SetRenderTarget(null);
            _device.Clear(Color.Black);
            _pipeline.Render(new[] { View });
        }

        /// <summary>The colour of the picture in the window for a view cleared to <paramref name="clearColor"/>, the pass being off.</summary>
        public Color LiveWindowColor(Color clearColor)
        {
            View.ClearColor = clearColor;
            Render();
            return ReadBackBuffer()[CentreIndex];
        }

        public Color[] ReadBackBuffer()
        {
            var pixels = new Color[WindowWidth * WindowHeight];
            _device.GetBackBufferData(pixels);
            return pixels;
        }

        public Color[] ReadView()
        {
            var target = _surface.RenderTarget;
            var pixels = new Color[target.Width * target.Height];
            target.GetData(pixels);
            return pixels;
        }

        /// <summary>The back buffer, or the target of the view when its presenter draws nothing.</summary>
        public Color[] ReadWhatIsShown() => _kind == PresenterKind.Texture ? ReadView() : _kind == PresenterKind.None ? ReadView() : ReadBackBuffer();

        public void Dispose()
        {
            Pass.Dispose();
            Effect.Dispose();
            _virtualPresenter?.Dispose();
            _surface.Dispose();
            _retention.Dispose();
            _pipeline.Dispose();
            _spriteBatch.Dispose();
            RenderTargetPool.Shared = _previousShared;
            _pool.Dispose();
        }
    }

    private static Effect CompileEffect(GraphicsDevice device, string source)
    {
        var path = Path.Combine(Path.GetTempPath(), "screen-feedback-window-" + Guid.NewGuid().ToString("N") + ".fx");
        File.WriteAllText(path, source);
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
