using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.ScreenFeedback;
using CasaEngine.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.ScreenFeedback;

/// <summary>
/// ADR-0288, T1.3: the GPU side of the screen feedback pass on a real device, with throwaway effects compiled for the
/// OpenGL profile: the standard inputs are bound when the effect declares them and ignored when it does not, the effect
/// reads the history, the output goes back into the target the view was drawn into on a tour that shows the last output,
/// the history targets come from the pool and go back to it, and the device states are put back. Skipped where no device
/// can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class ScreenFeedbackPassGpuTests
{
    private const int Width = 8;
    private const int Height = 6;

    // Every standard input declared. The effect keeps the image of the view at the first step, then averages the history and
    // the image of the view: the output of a step is predictable from the two previous ones.
    private const string FullEffectSource = @"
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
float2 ViewSize;
float2 TexelSize;

struct PS_INPUT { float4 position : SV_POSITION; float4 color : COLOR0; float2 textureCoordinates : TEXCOORD0; };

float4 PS_Feedback(PS_INPUT input) : COLOR0
{
    float4 scene = tex2D(SceneSampler, input.textureCoordinates);
    float4 history = tex2D(HistorySampler, input.textureCoordinates);
    float4 mixed = HistoryValid > 0.5f ? 0.5f * history + 0.5f * scene : scene;
    // Both sizes are positive: the branch never runs, and keeps the parameters from being optimised away.
    if (ViewSize.x < 0.0f && TexelSize.x < 0.0f)
    {
        mixed = float4(1.0f, 0.0f, 1.0f, 1.0f);
    }
    return float4(mixed.rgb, 1.0f);
}

technique Feedback { pass P0 { PixelShader = compile PS_MODEL PS_Feedback(); } }
";

    // Declares only a bool HistoryValid: the other inputs are absent.
    private const string BoolOnlyEffectSource = @"
#if OPENGL
#define PS_MODEL ps_3_0
#else
#define PS_MODEL ps_4_0
#endif

bool HistoryValid;

struct PS_INPUT { float4 position : SV_POSITION; float4 color : COLOR0; float2 textureCoordinates : TEXCOORD0; };

float4 PS_Flag(PS_INPUT input) : COLOR0
{
    return HistoryValid ? float4(1.0f, 1.0f, 1.0f, 1.0f) : float4(0.0f, 0.0f, 0.0f, 1.0f);
}

technique Flag { pass P0 { PixelShader = compile PS_MODEL PS_Flag(); } }
";

    // Declares none of the standard inputs.
    private const string NoInputEffectSource = @"
#if OPENGL
#define PS_MODEL ps_3_0
#else
#define PS_MODEL ps_4_0
#endif

struct PS_INPUT { float4 position : SV_POSITION; float4 color : COLOR0; float2 textureCoordinates : TEXCOORD0; };

float4 PS_Plain(PS_INPUT input) : COLOR0
{
    return float4(0.25f, 0.5f, 0.75f, 1.0f);
}

technique Plain { pass P0 { PixelShader = compile PS_MODEL PS_Plain(); } }
";

    private static readonly Color First = new(200, 100, 50, 255);
    private static readonly Color Second = new(0, 0, 100, 255);

    [GpuFact]
    public void TheStandardInputs_AreBound_WhenTheEffectDeclaresThem()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var effect = CompileEffect(device, FullEffectSource);
            using var scene = new Texture2D(device, Width, Height);
            using var history = new Texture2D(device, Width, Height);
            using var pass = new ScreenFeedbackPass(new ScreenFeedbackService());

            pass.BindInputs(effect, scene, history, historyValid: true, 640, 480);

            Assert.Same(scene, effect.Parameters[ScreenFeedbackPass.SceneTextureName].GetValueTexture2D());
            Assert.Same(history, effect.Parameters[ScreenFeedbackPass.HistoryTextureName].GetValueTexture2D());
            Assert.Equal(1.0f, effect.Parameters[ScreenFeedbackPass.HistoryValidName].GetValueSingle());
            Assert.Equal(new Vector2(640, 480), effect.Parameters[ScreenFeedbackPass.ViewSizeName].GetValueVector2());
            Assert.Equal(new Vector2(1.0f / 640, 1.0f / 480), effect.Parameters[ScreenFeedbackPass.TexelSizeName].GetValueVector2());

            pass.BindInputs(effect, scene, history, historyValid: false, 320, 200);

            Assert.Equal(0.0f, effect.Parameters[ScreenFeedbackPass.HistoryValidName].GetValueSingle());
            Assert.Equal(new Vector2(320, 200), effect.Parameters[ScreenFeedbackPass.ViewSizeName].GetValueVector2());
        });
    }

    [GpuFact]
    public void AnEffectThatDeclaresNoInput_IsBoundWithoutError_AndIsDrawn()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var effect = CompileEffect(device, NoInputEffectSource);
            using var scene = new Texture2D(device, Width, Height);
            using var pass = new ScreenFeedbackPass(new ScreenFeedbackService());

            pass.BindInputs(effect, scene, scene, historyValid: true, Width, Height);

            using var scope = new PassScope(effect);
            scope.FillViewTarget(First);
            scope.Step();

            var pixel = scope.ReadViewTarget()[0];
            Assert.InRange(pixel.R, 63, 65);
            Assert.InRange(pixel.G, 127, 129);
            Assert.InRange(pixel.B, 190, 192);
        });
    }

    [GpuFact]
    public void ABoolHistoryValid_IsSetAsABool()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var effect = CompileEffect(device, BoolOnlyEffectSource);
            using var scene = new Texture2D(device, Width, Height);
            using var pass = new ScreenFeedbackPass(new ScreenFeedbackService());

            pass.BindInputs(effect, scene, scene, historyValid: true, Width, Height);
            Assert.True(effect.Parameters[ScreenFeedbackPass.HistoryValidName].GetValueBoolean());

            pass.BindInputs(effect, scene, scene, historyValid: false, Width, Height);
            Assert.False(effect.Parameters[ScreenFeedbackPass.HistoryValidName].GetValueBoolean());
        });
    }

    [GpuFact]
    public void TheEffectReadsTheHistory_AndATourWithoutAStepShowsTheLastOutput()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var effect = CompileEffect(device, FullEffectSource);
            using var scope = new PassScope(effect);

            // First step: no history, the output is the image of the view.
            scope.FillViewTarget(First);
            var first = scope.Step();
            Assert.Equal(ScreenFeedbackAction.Apply, first.Action);
            Assert.False(first.HistoryValid);
            AssertColor(First, scope.ReadViewTarget()[0], 1);

            // Second step: the average of the first output and the new image of the view.
            scope.FillViewTarget(Second);
            var second = scope.Step();
            Assert.True(second.HistoryValid);
            var average = new Color((First.R + Second.R) / 2, (First.G + Second.G) / 2, (First.B + Second.B) / 2);
            AssertColor(average, scope.ReadViewTarget()[0], 1);

            // A tour without a step: the view drew something else, the last output is shown, the effect does not run again.
            scope.FillViewTarget(Color.Lime);
            var shown = scope.Tour();
            Assert.Equal(ScreenFeedbackAction.ShowLast, shown.Action);
            AssertColor(average, scope.ReadViewTarget()[0], 1);
            AssertColor(average, scope.ReadViewTarget()[Width * Height - 1], 1);

            // The next step averages the last output, not the view that was replaced.
            scope.FillViewTarget(Second);
            scope.Step();
            var expected = new Color((average.R + Second.R) / 2, (average.G + Second.G) / 2, (average.B + Second.B) / 2);
            AssertColor(expected, scope.ReadViewTarget()[0], 2);
        });
    }

    [GpuFact]
    public void TheHistoryTargets_ComeFromThePool_AndGoBackToIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var effect = CompileEffect(device, FullEffectSource);
            using var scope = new PassScope(effect);

            Assert.Equal(0, scope.Pool.TotalCount);
            Assert.False(scope.Pass.HoldsTargets);

            scope.FillViewTarget(First);
            scope.Step();

            Assert.True(scope.Pass.HoldsTargets);
            Assert.NotNull(scope.Pass.Output);
            Assert.Equal(SurfaceFormat.Color, scope.Pass.Output.Format);
            Assert.Equal(Width, scope.Pass.Output.Width);
            Assert.Equal(Height, scope.Pass.Output.Height);
            Assert.Equal(2, scope.Pool.TotalCount);
            Assert.Equal(0, scope.Pool.FreeCount);

            // More steps ping-pong between the same two targets.
            scope.Step();
            scope.Step();
            Assert.Equal(2, scope.Pool.TotalCount);

            // Stop: both go back to the pool, the last output is gone.
            scope.Pass.ReleaseTargets();
            Assert.False(scope.Pass.HoldsTargets);
            Assert.Null(scope.Pass.Output);
            Assert.Equal(2, scope.Pool.FreeCount);

            // A new start takes them again: nothing is created.
            scope.Service.Start(effect);
            scope.Step();
            Assert.Equal(2, scope.Pool.TotalCount);
            Assert.Equal(0, scope.Pool.FreeCount);
        });
    }

    [GpuFact]
    public void ASizeChange_GivesTheTargetsBack_AndStartsAgainFromAnEmptyHistory()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var effect = CompileEffect(device, FullEffectSource);
            using var scope = new PassScope(effect);
            scope.FillViewTarget(First);
            scope.Step();
            scope.Step();

            // Without a step, a resized view releases the targets at once.
            scope.Pass.ReleaseTargetsIfResized(Width, Height);
            Assert.True(scope.Pass.HoldsTargets);
            scope.Pass.ReleaseTargetsIfResized(Width * 2, Height);
            Assert.False(scope.Pass.HoldsTargets);
            Assert.Equal(2, scope.Pool.FreeCount);

            // With a step, the view of another size gets targets of its size and no history.
            using var bigger = new PassScope(effect);
            bigger.FillViewTarget(First);
            bigger.Step();
            bigger.ResizeTo(Width * 2, Height * 2);
            bigger.FillViewTarget(Second);
            var resized = bigger.Step();

            Assert.False(resized.HistoryValid);
            Assert.Equal(Width * 2, bigger.Pass.Output.Width);
            Assert.Equal(Height * 2, bigger.Pass.Output.Height);
            Assert.Equal(2, bigger.Pool.FreeCount);
            AssertColor(Second, bigger.ReadViewTarget()[0], 1);
        });
    }

    [GpuFact]
    public void TheDeviceStates_ArePutBack()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var effect = CompileEffect(device, FullEffectSource);
            using var scope = new PassScope(effect);
            scope.FillViewTarget(First);

            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.Default;
            device.RasterizerState = RasterizerState.CullClockwise;
            device.SamplerStates[0] = SamplerState.LinearWrap;
            device.SamplerStates[1] = SamplerState.PointWrap;

            scope.Step();
            scope.Tour();

            Assert.Same(BlendState.Additive, device.BlendState);
            Assert.Same(DepthStencilState.Default, device.DepthStencilState);
            Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
            Assert.Same(SamplerState.LinearWrap, device.SamplerStates[0]);
            Assert.Same(SamplerState.PointWrap, device.SamplerStates[1]);
        });
    }

    private static void AssertColor(Color expected, Color actual, int tolerance)
    {
        Assert.InRange(actual.R, expected.R - tolerance, expected.R + tolerance);
        Assert.InRange(actual.G, expected.G - tolerance, expected.G + tolerance);
        Assert.InRange(actual.B, expected.B - tolerance, expected.B + tolerance);
    }

    private static Effect CompileEffect(GraphicsDevice device, string source)
    {
        string path = Path.Combine(Path.GetTempPath(), "screen-feedback-trial-" + Guid.NewGuid().ToString("N") + ".fx");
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

    /// <summary>A pass, its service, a private pool and a view target the way <c>RenderPipeline</c> drives them.</summary>
    private sealed class PassScope : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly SpriteBatch _spriteBatch;
        private RenderTarget2D _viewTarget;

        public PassScope(Effect effect)
        {
            _device = GpuDeviceHost.Instance.GraphicsDevice;
            _spriteBatch = new SpriteBatch(_device);
            Pool = new RenderTargetPool(_device);
            Service = new ScreenFeedbackService();
            Pass = new ScreenFeedbackPass(Service);
            Service.Start(effect);
            _viewTarget = new RenderTarget2D(_device, Width, Height);
        }

        public RenderTargetPool Pool { get; }

        public ScreenFeedbackService Service { get; }

        public ScreenFeedbackPass Pass { get; }

        public void ResizeTo(int width, int height)
        {
            _viewTarget.Dispose();
            _viewTarget = new RenderTarget2D(_device, width, height);
        }

        public void FillViewTarget(Color color)
        {
            _device.SetRenderTarget(_viewTarget);
            _device.Clear(color);
            _device.SetRenderTarget(null);
        }

        /// <summary>One tour of the target view, a step asked first.</summary>
        public ScreenFeedbackDecision Step()
        {
            Service.Step();
            return Tour();
        }

        /// <summary>One tour of the target view.</summary>
        public ScreenFeedbackDecision Tour()
        {
            var decision = Service.Decide(true, true, false, _viewTarget.Width, _viewTarget.Height);
            Pass.Run(_device, _spriteBatch, Pool, in decision, _viewTarget, _viewTarget.Width, _viewTarget.Height);
            _device.SetRenderTarget(null);
            return decision;
        }

        public Color[] ReadViewTarget()
        {
            var pixels = new Color[_viewTarget.Width * _viewTarget.Height];
            _viewTarget.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            Pass.Dispose();
            _viewTarget.Dispose();
            _spriteBatch.Dispose();
            Pool.Dispose();
        }
    }
}
