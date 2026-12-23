using CasaEngine.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Measures whether a pixel shader that writes <c>DEPTH</c> is obeyed by the depth buffer on the engine's platform (DesktopGL,
/// <c>vs_3_0</c> / <c>ps_3_0</c>, compiled by the engine's own <see cref="ShaderCompiler"/>). This is the fact the depth
/// carry-over of the per-layer render resolution plan (docs/tasks/per-layer-render-resolution-tasks.md, T0.1) is chosen on.
/// <para>
/// A red full-target quad is drawn at window depth <see cref="VertexDepth"/> into a <c>Depth24</c> target. Its pixel shader
/// writes another depth: a constant, or a value read from a floating-point texture with point sampling (the shape of an
/// upscaled depth). Then each column of the target receives a green probe strip at window depth <c>column / Columns</c>, drawn
/// with <see cref="DepthStencilState.Default"/> (less-or-equal, no shader depth). A probe strip shows where it is not farther
/// than what the depth buffer holds, so the number of green columns, over <see cref="Columns"/>, is the stored depth rounded up
/// to the probe step. A control quad drawn by a shader that writes no depth gives the reading of an ignored output.
/// </para>
/// Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class PixelDepthOutputGpuTests
{
    private const int Columns = 64;
    private const int Rows = 8;
    private const float VertexDepth = 0.9f;
    private const float ShaderDepth = 0.3f;
    private const float LeftTextureDepth = 0.27f;
    private const float RightTextureDepth = 0.73f;

    private static readonly Color QuadColor = new(255, 0, 0);
    private static readonly Color ProbeColor = new(0, 255, 0);

    private const string ShaderSource = @"
#if OPENGL
#define VS_MODEL vs_3_0
#define PS_MODEL ps_3_0
#else
#define VS_MODEL vs_4_0
#define PS_MODEL ps_4_0
#endif

float OutputDepth;

Texture2D DepthTexture;
sampler2D DepthTextureSampler = sampler_state
{
    Texture = <DepthTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

struct VsInput { float4 Position : POSITION0; float2 TexCoord : TEXCOORD0; };
struct VsOutput { float4 Position : SV_POSITION; float2 TexCoord : TEXCOORD0; };
struct PsOutput { float4 Color : COLOR0; float Depth : DEPTH0; };

VsOutput Vs(VsInput input)
{
    VsOutput output;
    output.Position = input.Position;
    output.TexCoord = input.TexCoord;
    return output;
}

float4 PsColourOnly(VsOutput input) : COLOR0
{
    return float4(1.0f, 0.0f, 0.0f, 1.0f);
}

PsOutput PsConstantDepth(VsOutput input)
{
    PsOutput output;
    output.Color = float4(1.0f, 0.0f, 0.0f, 1.0f);
    output.Depth = OutputDepth;
    return output;
}

PsOutput PsTextureDepth(VsOutput input)
{
    PsOutput output;
    output.Color = float4(1.0f, 0.0f, 0.0f, 1.0f);
    output.Depth = tex2D(DepthTextureSampler, input.TexCoord).r;
    return output;
}

technique ColourOnly { pass P0 { VertexShader = compile VS_MODEL Vs(); PixelShader = compile PS_MODEL PsColourOnly(); } }
technique ConstantDepth { pass P0 { VertexShader = compile VS_MODEL Vs(); PixelShader = compile PS_MODEL PsConstantDepth(); } }
technique TextureDepth { pass P0 { VertexShader = compile VS_MODEL Vs(); PixelShader = compile PS_MODEL PsTextureDepth(); } }
";

    private readonly ITestOutputHelper _output;

    public PixelDepthOutputGpuTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [GpuFact]
    public void AConstantDepthWrittenByThePixelShader_ReplacesTheRasterizedDepth()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            _output.WriteLine($"Adapter: {device.Adapter.Description}, graphics profile {device.GraphicsProfile}.");
            using Effect effect = CompileEffect(device);
            effect.Parameters["OutputDepth"].SetValue(ShaderDepth);

            int[] control = MeasureGreenColumns(device, effect, "ColourOnly", null);
            int[] written = MeasureGreenColumns(device, effect, "ConstantDepth", null);

            int expectedIgnored = ColumnsNotFartherThan(VertexDepth);
            int expectedObeyed = ColumnsNotFartherThan(ShaderDepth);
            _output.WriteLine($"Vertex depth {VertexDepth}, shader depth {ShaderDepth}: control quad {Describe(control)} green columns "
                + $"(expected {expectedIgnored}); depth-writing quad {Describe(written)} green columns (expected {expectedObeyed} if the "
                + $"shader depth is obeyed, {expectedIgnored} if it is ignored).");

            AssertEveryRow(control, expectedIgnored, "the control quad");
            AssertEveryRow(written, expectedObeyed, "the quad whose pixel shader writes a constant depth");
        });
    }

    [GpuFact]
    public void ADepthReadFromAFloatTextureByThePixelShader_ReplacesTheRasterizedDepthPerPixel()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using Effect effect = CompileEffect(device);

            // Left half of the texture at one depth, right half at another: the probe is read in each half separately.
            using var depthTexture = new Texture2D(device, Columns, Rows, false, SurfaceFormat.Single);
            var texels = new float[Columns * Rows];
            for (int y = 0; y < Rows; y++)
            {
                for (int x = 0; x < Columns; x++)
                {
                    texels[y * Columns + x] = x < Columns / 2 ? LeftTextureDepth : RightTextureDepth;
                }
            }

            depthTexture.SetData(texels);
            effect.Parameters["DepthTexture"].SetValue(depthTexture);

            Color[] pixels = DrawQuadThenProbe(device, effect, "TextureDepth", depthTexture);

            // In each half, count the green columns from the left edge of that half: a probe column c (window depth c / Columns)
            // shows where c / Columns <= stored depth, and the halves start at different probe depths, so compare per column.
            int row = Rows / 2;
            int leftMismatches = 0;
            int rightMismatches = 0;
            for (int x = 0; x < Columns; x++)
            {
                float probeDepth = (float)x / Columns;
                float stored = x < Columns / 2 ? LeftTextureDepth : RightTextureDepth;
                Color expected = probeDepth <= stored ? ProbeColor : QuadColor;
                if (pixels[row * Columns + x] != expected)
                {
                    if (x < Columns / 2)
                    {
                        leftMismatches++;
                    }
                    else
                    {
                        rightMismatches++;
                    }
                }
            }

            _output.WriteLine($"Texture depth {LeftTextureDepth} | {RightTextureDepth}, vertex depth {VertexDepth}: row {row} reads "
                + $"{Render(pixels, row)} ('G' probe shown, 'R' quad kept); mismatches against an obeyed shader depth: left {leftMismatches}, "
                + $"right {rightMismatches}.");

            Assert.Equal(0, leftMismatches);
            Assert.Equal(0, rightMismatches);
        });
    }

    // Columns c in [0, Columns) whose probe depth c / Columns is not farther than `depth`.
    private static int ColumnsNotFartherThan(float depth) => (int)MathF.Floor(depth * Columns) + 1;

    private static int[] MeasureGreenColumns(GraphicsDevice device, Effect effect, string technique, Texture2D texture)
    {
        Color[] pixels = DrawQuadThenProbe(device, effect, technique, texture);
        var counts = new int[Rows];
        for (int y = 0; y < Rows; y++)
        {
            int green = 0;
            for (int x = 0; x < Columns; x++)
            {
                if (pixels[y * Columns + x] == ProbeColor)
                {
                    green++;
                }
            }

            counts[y] = green;
        }

        return counts;
    }

    private static Color[] DrawQuadThenProbe(GraphicsDevice device, Effect effect, string technique, Texture2D texture)
    {
        using var target = new RenderTarget2D(device, Columns, Rows, false, SurfaceFormat.Color, DepthFormat.Depth24);
        using var probe = new BasicEffect(device)
        {
            VertexColorEnabled = true,
            World = Matrix.Identity,
            View = Matrix.Identity,
            Projection = Matrix.Identity,
        };

        RenderTargetBinding[] savedTargets = device.GetRenderTargets();
        BlendState savedBlend = device.BlendState;
        DepthStencilState savedDepth = device.DepthStencilState;
        RasterizerState savedRasterizer = device.RasterizerState;
        SamplerState savedSampler = device.SamplerStates[0];
        try
        {
            device.SetRenderTarget(target);
            device.Viewport = new Viewport(0, 0, Columns, Rows);
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Color.Black, 1.0f, 0);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;
            device.RasterizerState = RasterizerState.CullNone;
            device.SamplerStates[0] = SamplerState.PointClamp;

            effect.CurrentTechnique = effect.Techniques[technique];
            if (texture != null)
            {
                device.Textures[0] = texture;
            }

            // The projection is the identity, so the clip-space z of a vertex is its window depth.
            var quad = new[]
            {
                new VertexPositionTexture(new Vector3(-1.0f, 1.0f, VertexDepth), new Vector2(0.0f, 0.0f)),
                new VertexPositionTexture(new Vector3(1.0f, 1.0f, VertexDepth), new Vector2(1.0f, 0.0f)),
                new VertexPositionTexture(new Vector3(-1.0f, -1.0f, VertexDepth), new Vector2(0.0f, 1.0f)),
                new VertexPositionTexture(new Vector3(-1.0f, -1.0f, VertexDepth), new Vector2(0.0f, 1.0f)),
                new VertexPositionTexture(new Vector3(1.0f, 1.0f, VertexDepth), new Vector2(1.0f, 0.0f)),
                new VertexPositionTexture(new Vector3(1.0f, -1.0f, VertexDepth), new Vector2(1.0f, 1.0f)),
            };
            effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleList, quad, 0, 2);

            device.Textures[0] = null;
            for (int column = 0; column < Columns; column++)
            {
                float left = -1.0f + 2.0f * column / Columns;
                float right = -1.0f + 2.0f * (column + 1) / Columns;
                float depth = (float)column / Columns;
                var strip = new[]
                {
                    new VertexPositionColor(new Vector3(left, -1.0f, depth), ProbeColor),
                    new VertexPositionColor(new Vector3(left, 1.0f, depth), ProbeColor),
                    new VertexPositionColor(new Vector3(right, -1.0f, depth), ProbeColor),
                    new VertexPositionColor(new Vector3(right, -1.0f, depth), ProbeColor),
                    new VertexPositionColor(new Vector3(left, 1.0f, depth), ProbeColor),
                    new VertexPositionColor(new Vector3(right, 1.0f, depth), ProbeColor),
                };
                probe.CurrentTechnique.Passes[0].Apply();
                device.DrawUserPrimitives(PrimitiveType.TriangleList, strip, 0, 2);
            }

            device.SetRenderTarget(null);
            var pixels = new Color[Columns * Rows];
            target.GetData(pixels);
            return pixels;
        }
        finally
        {
            device.SetRenderTargets(savedTargets);
            device.BlendState = savedBlend;
            device.DepthStencilState = savedDepth;
            device.RasterizerState = savedRasterizer;
            device.SamplerStates[0] = savedSampler;
        }
    }

    private static void AssertEveryRow(int[] counts, int expected, string what)
    {
        for (int y = 0; y < counts.Length; y++)
        {
            Assert.True(counts[y] == expected, $"{what}: row {y} shows {counts[y]} probe columns, expected {expected}");
        }
    }

    private static string Describe(int[] counts) => string.Join("/", counts);

    private static string Render(Color[] pixels, int row)
    {
        var chars = new char[Columns];
        for (int x = 0; x < Columns; x++)
        {
            Color pixel = pixels[row * Columns + x];
            chars[x] = pixel == ProbeColor ? 'G' : pixel == QuadColor ? 'R' : '?';
        }

        return new string(chars);
    }

    private static Effect CompileEffect(GraphicsDevice device)
    {
        string path = Path.Combine(Path.GetTempPath(), "pixel-depth-output-" + Guid.NewGuid().ToString("N") + ".fx");
        File.WriteAllText(path, ShaderSource);
        try
        {
            ShaderCompiled compiled = ShaderCompiler.Compile(path, string.Empty, TargetPlatform.DesktopGL, EffectProcessorDebugMode.Optimize);
            Assert.True(compiled.ByteCode is { Length: > 0 }, "the depth output shader did not compile: " + compiled.Logs);
            return new Effect(device, compiled.ByteCode);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
