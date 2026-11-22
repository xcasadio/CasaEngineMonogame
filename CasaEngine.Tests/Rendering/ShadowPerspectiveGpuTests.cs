using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The linear depth of the perspective directional shadow (ADR-0147) on a real device: the receiver (<c>LitPbr</c> and
/// <c>LitForward</c>, which share <c>ComputeDirectionalShadowFactor</c> of <c>Lighting.fxh</c> with the skinned shader) and the
/// caster (<c>ShadowDepth.fx</c>, whose <c>EncodeShadowDepth</c> the skinned caster of <c>skinEffect.fx</c> repeats).
/// <para>Receiver. A 64x8 image of a quad facing the camera (the montage of <see cref="ShadowNormalOffsetGpuTests"/>) is lit by
/// one directional light, and the test poses the shadow matrix and the shadow map itself. For the linear depth the matrix maps
/// x and y to (x, y) / 2 and gives every point of the quad the same clip <c>w</c> (the distance from the virtual light), so the
/// whole quad is inside the map and has one receiver depth <c>(w - near) * scale</c>; the map holds one stored depth everywhere.
/// The image is then either fully lit or fully shadowed. Near is 1 and far is 200, so a stored depth of 0.5 is at w = 100.5 and
/// one unit of depth is 199 in w. The level of a lit image is the one of the same montage without a shadow.</para>
/// <para>Caster. A quad is drawn into a single-channel target with a matrix that sets the clip <c>w</c> and the clip <c>z</c>
/// directly, and the value stored is read back.</para>
/// Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class ShadowPerspectiveGpuTests
{
    private const int Width = 64;
    private const int Height = 8;
    private const int ShadowMapSize = 100;
    private const int ShadowMapSlot = 6;
    private const float Shear = 1.0f;

    private const float Near = 1.0f;
    private const float Far = 200.0f;
    private const float Scale = 1.0f / (Far - Near);
    private const float StoredDepth = 0.5f;
    private const float StoredW = Near + StoredDepth * (Far - Near);
    private const float Bias = 0.01f;

    private static readonly Color FlatTexel = new(128, 128, 255, 255);

    private readonly ITestOutputHelper _output;

    public ShadowPerspectiveGpuTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private enum Shader
    {
        LitPbr,
        LitForward,
    }

    private sealed class Receiver
    {
        public Shader Shader { get; init; }

        public Matrix ShadowLight { get; init; } = Matrix.Identity;

        public Func<int, int, float> Map { get; init; } = (_, _) => 1.0f;

        public float DepthBias { get; init; }

        public float? LinearNear { get; init; }

        public float? LinearScale { get; init; }

        public bool ShadowActive { get; init; } = true;

        /// <summary>Loads the effect in a content manager of its own, so its uniforms hold their defaults, not what an earlier case set.</summary>
        public bool FreshEffect { get; init; }
    }

    // ---- Case 1: both uniforms at 0 change nothing ------------------------------------------------------------------------

    [GpuFact]
    public void LitPbr_UniformsAtZeroGiveTheImageOfTheSameSceneWithoutSettingThem()
        => AssertZeroUniformsChangeNothing(Shader.LitPbr);

    [GpuFact]
    public void LitForward_UniformsAtZeroGiveTheImageOfTheSameSceneWithoutSettingThem()
        => AssertZeroUniformsChangeNothing(Shader.LitForward);

    private void AssertZeroUniformsChangeNothing(Shader shader)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // An orthographic-style matrix (the one of ShadowNormalOffsetGpuTests) and a map with a lit half and an occluded half.
            Matrix shadowLight = Matrix.Identity;
            shadowLight.M11 = 0.5f;
            shadowLight.M22 = 0.5f;
            shadowLight.M31 = 0.5f * Shear;
            shadowLight.M43 = 0.5f;
            Func<int, int, float> halfMap = (x, _) => x < ShadowMapSize / 2 ? 0.0f : 1.0f;

            float[] notSet = RenderReceiver(new Receiver { Shader = shader, ShadowLight = shadowLight, Map = halfMap, FreshEffect = true });
            float[] setToZero = RenderReceiver(new Receiver { Shader = shader, ShadowLight = shadowLight, Map = halfMap, LinearNear = 0.0f, LinearScale = 0.0f });

            float low = notSet.Min();
            float high = notSet.Max();
            _output.WriteLine($"{shader}: image range {low}..{high}");
            Assert.True(high - low > 0.05f, "The scene has no contrast between the shadowed and the lit part: the comparison would prove nothing.");

            for (int i = 0; i < notSet.Length; i++)
            {
                Assert.True(notSet[i] == setToZero[i], $"{shader}: pixel {i} is {setToZero[i]} with the uniforms at 0 and {notSet[i]} without setting them");
            }
        });
    }

    // ---- Case 2 (and 5): the linear depth is compared, the bias flips the result ------------------------------------------

    [GpuFact]
    public void LitPbr_ALinearReceiverFartherThanTheStoredDepthIsShadowedAndANearerOneIsLit()
        => AssertLinearDepthIsCompared(Shader.LitPbr);

    [GpuFact]
    public void LitForward_ALinearReceiverFartherThanTheStoredDepthIsShadowedAndANearerOneIsLit()
        => AssertLinearDepthIsCompared(Shader.LitForward);

    private void AssertLinearDepthIsCompared(Shader shader)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            float lit = Level(RenderReceiver(NoShadow(shader)));
            Assert.True(lit > 0.1f, $"{shader}: the lit level of the montage is {lit}");

            // No bias: the receiver is lit up to the stored depth and shadowed beyond.
            Assert.True(Ratio(shader, StoredW - 10.0f, 0.0f) > 0.99f, "a receiver 10 nearer than the stored depth must be lit");
            Assert.True(Ratio(shader, StoredW + 10.0f, 0.0f) < 0.01f, "a receiver 10 farther than the stored depth must be shadowed");
            Assert.True(Ratio(shader, StoredW - 1.0f, 0.0f) > 0.99f, "a receiver 1 nearer than the stored depth must be lit");
            Assert.True(Ratio(shader, StoredW + 1.0f, 0.0f) < 0.01f, "a receiver 1 farther than the stored depth must be shadowed");

            // With a bias of 0.01 of the interval between the planes the switch is at w = near + (stored + bias) * (far - near).
            float switchW = Near + (StoredDepth + Bias) * (Far - Near);
            Assert.True(Ratio(shader, switchW - 0.5f, Bias) > 0.99f, $"{shader}: just before the biased depth the receiver must be lit");
            Assert.True(Ratio(shader, switchW + 0.5f, Bias) < 0.01f, $"{shader}: just after the biased depth the receiver must be shadowed");

            _output.WriteLine($"{shader}: lit level {lit}, switch at w = {switchW}");
        });
    }

    // ---- Case 3: outside the map and beyond the far plane the factor is 1 --------------------------------------------------

    [GpuFact]
    public void LitPbr_OutsideTheMapAndBeyondTheFarPlaneTheFactorIsOne()
        => AssertOutsideIsLit(Shader.LitPbr);

    [GpuFact]
    public void LitForward_OutsideTheMapAndBeyondTheFarPlaneTheFactorIsOne()
        => AssertOutsideIsLit(Shader.LitForward);

    private void AssertOutsideIsLit(Shader shader)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // The map holds 0 everywhere: any point inside the map, between the planes, is shadowed.
            Func<int, int, float> occluded = (_, _) => 0.0f;
            Assert.True(
                Ratio(shader, LinearMatrix(50.0f), occluded, Bias) < 0.01f,
                "control: a receiver inside the map and between the planes must be shadowed by a map of 0");

            // The same receiver moved out of the map along x (ndc x in 1.5..2.5, beyond the edge at 1) is lit.
            Assert.True(
                Ratio(shader, LinearMatrix(50.0f, 2.0f), occluded, Bias) > 0.99f,
                "outside the map the factor must be 1");

            // Between the planes, a map holding the stored depth: shadowed; beyond the far plane by more than the bias: lit.
            Func<int, int, float> stored = (_, _) => StoredDepth;
            Assert.True(Ratio(shader, LinearMatrix(150.0f), stored, Bias) < 0.01f, "control: a receiver between the planes, behind the stored depth, must be shadowed");

            // depth - bias = 1.0025 - 0.01 < 1 just beyond the far plane (inside the bias): still compared, so shadowed.
            Assert.True(Ratio(shader, LinearMatrix(Far + 0.5f), stored, Bias) < 0.01f, "just beyond the far plane, inside the bias, the receiver is still compared");

            // Beyond the far plane by more than the bias interval (0.01 * 199 = 1.99): the depth test returns 1.
            Assert.True(Ratio(shader, LinearMatrix(Far + 3.0f), stored, Bias) > 0.99f, "beyond the far plane by more than the bias the factor must be 1");
        });
    }

    // ---- Case 4: the caster writes the linear depth ------------------------------------------------------------------------

    [GpuFact]
    public void ShadowDepth_LinearModeWritesWMinusNearTimesScaleAndTheUniformsAtZeroKeepTheDepthOfToday()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            const float clipW = StoredW;

            // Clip x and y = (x, y) * w so the quad of +-2 covers the target, clip z = 0.25 w, clip w = w.
            Matrix matrix = Matrix.Identity;
            matrix.M11 = clipW;
            matrix.M22 = clipW;
            matrix.M33 = 0.0f;
            matrix.M43 = 0.25f * clipW;
            matrix.M44 = clipW;
            VertexPositionNormalTexture[] quad = Quad(2.0f, 2.0f);

            // Uniforms at their default (a fresh effect): the post-projection depth z / w (0.25), remapped to 0.625 on the OpenGL profile.
            float[] today = RenderCaster(matrix, quad, 8, 8, null, null);
            float expectedToday = UniformValue(today, "uniforms at 0");
            _output.WriteLine($"uniforms at 0: {expectedToday}");
            Assert.True(
                Math.Abs(expectedToday - 0.25f) < 1e-4f || Math.Abs(expectedToday - 0.625f) < 1e-4f,
                $"with the uniforms at 0 the depth must be z / w (0.25, or 0.625 under OpenGL), was {expectedToday}");

            float[] explicitZero = RenderCaster(matrix, quad, 8, 8, 0.0f, 0.0f);
            Assert.Equal(UniformValue(today, "uniforms not set"), UniformValue(explicitZero, "uniforms set to 0"));

            // Linear mode: (w - near) * scale = (100.5 - 1) / 199 = 0.5.
            float[] linear = RenderCaster(matrix, quad, 8, 8, Near, Scale);
            Assert.InRange(Math.Abs(UniformValue(linear, "linear") - StoredDepth), 0.0, 1e-4);

            // Another near and scale: (100.5 - 10) * 0.01 = 0.905.
            float[] other = RenderCaster(matrix, quad, 8, 8, 10.0f, 0.01f);
            Assert.InRange(Math.Abs(UniformValue(other, "near 10, scale 0.01") - 0.905f), 0.0, 1e-4);
        });
    }

    // ---- Case 4 bis: not clamped at a vertex ------------------------------------------------------------------------------

    [GpuFact]
    public void ShadowDepth_ATriangleWithAVertexBeyondTheFarPlaneStoresTheLinearDepthAtEveryPixelOfItsVisiblePart()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // Clip x = x, clip y = y, clip z = 1, clip w = 190 + 0.3 x. The quad runs from x = -300 (w = 100, far outside the
            // view) to x = 100 (w = 220, beyond the far plane at 200), so the visible part ends at ndc x = 100 / 220. At a pixel
            // of ndc x = xn the clip w is 190 / (1 - 0.3 xn) (from xn = x / (190 + 0.3 x)), whatever the interpolation of the
            // vertices: the stored value must be (w - near) * scale there, above 1 where w is above the far plane. A value
            // clamped to [0, 1] at the vertex at x = 100 would store a lower value over the whole right part.
            const int width = 256;
            const int height = 4;
            const float w0 = 190.0f;
            const float slope = 0.3f;

            Matrix matrix = Matrix.Identity;
            matrix.M14 = slope;
            matrix.M33 = 0.0f;
            matrix.M43 = 1.0f;
            matrix.M44 = w0;
            var quad = new[]
            {
                new VertexPositionNormalTexture(new Vector3(-300.0f, -1000.0f, 0.0f), Vector3.UnitZ, Vector2.Zero),
                new VertexPositionNormalTexture(new Vector3(-300.0f, 1000.0f, 0.0f), Vector3.UnitZ, Vector2.Zero),
                new VertexPositionNormalTexture(new Vector3(100.0f, -1000.0f, 0.0f), Vector3.UnitZ, Vector2.Zero),
                new VertexPositionNormalTexture(new Vector3(100.0f, 1000.0f, 0.0f), Vector3.UnitZ, Vector2.Zero),
            };

            float[] image = RenderCaster(matrix, quad, width, height, Near, Scale);

            int checkedColumns = 0;
            int aboveOne = 0;
            for (int column = 0; column < width; column++)
            {
                float xn = -1.0f + 2.0f * (column + 0.5f) / width;
                if (xn > 0.43f)
                {
                    continue;
                }

                float w = w0 / (1.0f - slope * xn);
                float expected = (w - Near) * Scale;
                for (int row = 0; row < height; row++)
                {
                    float actual = image[row * width + column];
                    Assert.True(Math.Abs(actual - expected) < 4e-3f, $"column {column} row {row}: expected {expected} (w = {w}), stored {actual}");
                }

                checkedColumns++;
                if (expected > 1.0f)
                {
                    aboveOne++;
                }
            }

            _output.WriteLine($"{checkedColumns} columns checked, {aboveOne} above 1");
            Assert.True(checkedColumns > 150);
            Assert.True(aboveOne > 10, "the visible part must reach beyond the far plane, where a clamped value would differ");
        });
    }

    // ---- Receiver montage -------------------------------------------------------------------------------------------------

    private static Receiver NoShadow(Shader shader) => new() { Shader = shader, ShadowActive = false };

    // The clip w of every point of the quad is 'w'; ndc x is x / 2 + xOffset, ndc y is y / 2.
    private static Matrix LinearMatrix(float w, float xOffset = 0.0f)
    {
        Matrix matrix = Matrix.Identity;
        matrix.M11 = 0.5f * w;
        matrix.M22 = 0.5f * w;
        matrix.M33 = 0.0f;
        matrix.M41 = xOffset * w;
        matrix.M43 = 0.0f;
        matrix.M44 = w;
        return matrix;
    }

    // The lit share of the receiver at clip w = 'w' against a map of StoredDepth, with the linear uniforms set.
    private float Ratio(Shader shader, float w, float depthBias)
        => Ratio(shader, LinearMatrix(w), (_, _) => StoredDepth, depthBias);

    private float Ratio(Shader shader, Matrix shadowLight, Func<int, int, float> map, float depthBias)
    {
        float lit = Level(RenderReceiver(NoShadow(shader)));
        float level = Level(RenderReceiver(new Receiver
        {
            Shader = shader,
            ShadowLight = shadowLight,
            Map = map,
            DepthBias = depthBias,
            LinearNear = Near,
            LinearScale = Scale,
        }));
        return level / lit;
    }

    private static float Level(float[] image)
    {
        double sum = 0.0;
        foreach (float value in image)
        {
            sum += value;
        }

        return (float)(sum / image.Length);
    }

    private static float UniformValue(float[] image, string name)
    {
        float low = image.Min();
        float high = image.Max();
        Assert.True(high - low < 1e-5f, $"{name}: the image is not uniform ({low}..{high})");
        return image[0];
    }

    /// <summary>Renders the strip and returns the red channel of each pixel, row by row.</summary>
    private static float[] RenderReceiver(Receiver receiver)
    {
        var device = GpuDeviceHost.Instance.GraphicsDevice;
        var eye = new Vector3(0.0f, 0.0f, 5.0f);
        var context = new RenderContext
        {
            Device = device,
            Frame = new RenderFrame(Matrix.Identity, Matrix.Identity, eye, new Rectangle(0, 0, Width, Height)),
        };

        using var normalMap = new Texture2D(device, 1, 1, false, SurfaceFormat.Color);
        normalMap.SetData(new[] { FlatTexel });
        using var white = new Texture2D(device, 1, 1, false, SurfaceFormat.Color);
        white.SetData(new[] { Color.White });

        using ContentManager? freshContent = receiver.FreshEffect ? NewContentManager() : null;
        ContentManager content = freshContent ?? GpuDeviceHost.Instance.Game.Content;

        Effect effect;
        ShaderWrapper wrapper;
        if (receiver.Shader == Shader.LitPbr)
        {
            effect = content.Load<Effect>(BuiltInShaderCatalog.LitPbrContentName);
            wrapper = new ShaderWrapper(effect);
            var material = new LitPbrMaterial
            {
                BaseColor = Color.Black,
                Roughness = 1.0f,
                EmissiveColor = new Vector3(0.5f),
                EmissiveShadowFactor = 1.0f,
                NormalTexture = normalMap,
            };

            effect.CurrentTechnique = effect.Techniques["LitPbr_NormalMap"]!;
            material.Bind(wrapper, in context, Matrix.Identity);

            // The only colour is the emissive, which the shadow scales (EmissiveShadowFactor 1): the light is black.
            wrapper.SetParameter("DirLight0DiffuseColor", Vector3.Zero);
            wrapper.SetParameter("DirLight0SpecularColor", Vector3.Zero);
            wrapper.SetParameter("HasIbl", 0.0f);
        }
        else
        {
            effect = content.Load<Effect>(BuiltInShaderCatalog.LitForwardContentName);
            wrapper = new ShaderWrapper(effect);
            var material = new LitDiffuseMaterial
            {
                BasColor = white,
                NormalMap = normalMap,
                DiffuseColor = Color.White,
                SpecularColor = Vector3.Zero,
            };

            effect.CurrentTechnique = effect.Techniques["LitForward_PixelLighting_Texture_NormalMap"]!;
            material.Bind(wrapper, in context, Matrix.Identity);

            // A white light along -z (the shadow scales it) and no ambient: a shadowed pixel is black.
            wrapper.SetParameter("DirLight0DiffuseColor", Vector3.One);
            wrapper.SetParameter("DirLight0SpecularColor", Vector3.Zero);
            wrapper.SetParameter("EnvironmentAmbientColor", Vector3.Zero);
        }

        wrapper.SetParameter("ActiveDirectionalLightCount", 1.0f);
        wrapper.SetParameter("ActivePointLightCount", 0.0f);
        wrapper.SetParameter("ActiveSpotLightCount", 0.0f);
        wrapper.SetParameter("DirLight0Direction", new Vector3(0.0f, 0.0f, -1.0f));
        wrapper.SetParameter("AmbientColor", Vector3.Zero);
        wrapper.SetParameter("UseFlatAmbientSource", 1.0f);
        wrapper.SetParameter("HasEnvironmentCubeTexture", 0.0f);
        wrapper.SetParameter("ColorPipelineIsLinear", 0.0f);
        wrapper.SetParameter("EnvironmentSpecularIntensity", 0.0f);

        wrapper.SetParameter("ActiveShadowLightCount", receiver.ShadowActive ? 1.0f : 0.0f);
        wrapper.SetParameter("ShadowedDirectionalLightIndex", 0.0f);
        wrapper.SetParameter("ShadowLightViewProjection", receiver.ShadowLight);
        wrapper.SetParameter("ShadowDepthBias", receiver.DepthBias);
        wrapper.SetParameter("ShadowNormalBias", 0.0f);
        wrapper.SetParameter("ShadowMapTexelSize", new Vector2(1.0f / ShadowMapSize, 1.0f / ShadowMapSize));
        wrapper.SetParameter("ReceiveShadows", 1.0f);
        wrapper.SetParameter("ShadowApplyMode", 0.0f);
        wrapper.SetParameter("ShadowTintColor", Vector3.One);
        wrapper.SetParameter("ShadowFilterRadius", 0.0f);
        wrapper.SetParameter("ShadowFadeWidth", 0.0f);
        if (receiver.LinearNear is { } linearNear)
        {
            wrapper.SetParameter("ShadowLinearDepthNear", linearNear);
        }

        if (receiver.LinearScale is { } linearScale)
        {
            wrapper.SetParameter("ShadowLinearDepthScale", linearScale);
        }

        using var shadowMap = new Texture2D(device, ShadowMapSize, ShadowMapSize, false, SurfaceFormat.Single);
        var depths = new float[ShadowMapSize * ShadowMapSize];
        for (int y = 0; y < ShadowMapSize; y++)
        {
            for (int x = 0; x < ShadowMapSize; x++)
            {
                depths[y * ShadowMapSize + x] = receiver.Map(x, y);
            }
        }

        shadowMap.SetData(depths);
        wrapper.SetTextureParameter("ShadowMapTexture", shadowMap, null);

        var vertices = new[]
        {
            new VertexPositionNormalTextureTangent(new Vector3(-1.0f, -1.0f, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 1.0f), new Vector4(1.0f, 0.0f, 0.0f, 1.0f)),
            new VertexPositionNormalTextureTangent(new Vector3(-1.0f, 1.0f, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 0.0f), new Vector4(1.0f, 0.0f, 0.0f, 1.0f)),
            new VertexPositionNormalTextureTangent(new Vector3(1.0f, -1.0f, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 1.0f), new Vector4(1.0f, 0.0f, 0.0f, 1.0f)),
            new VertexPositionNormalTextureTangent(new Vector3(1.0f, 1.0f, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 0.0f), new Vector4(1.0f, 0.0f, 0.0f, 1.0f)),
        };

        var previousTargets = device.GetRenderTargets();
        var previousViewport = device.Viewport;
        var previousBlend = device.BlendState;
        var previousDepth = device.DepthStencilState;
        var previousRasterizer = device.RasterizerState;
        var previousSampler = device.SamplerStates[ShadowMapSlot];
        using var target = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.HalfVector4, DepthFormat.None);
        try
        {
            device.SetRenderTarget(target);
            device.Clear(ClearOptions.Target, Vector4.UnitW, 0.0f, 0);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;
            device.SamplerStates[ShadowMapSlot] = SamplerState.PointClamp;

            effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, vertices, 0, 2);

            device.SetRenderTarget(null);
            var pixels = new HalfVector4[Width * Height];
            target.GetData(pixels);
            var image = new float[Width * Height];
            for (int i = 0; i < image.Length; i++)
            {
                image[i] = pixels[i].ToVector4().X;
            }

            return image;
        }
        finally
        {
            // The effect is shared with the other cases of the collection, which do not set these two uniforms: leave them at 0.
            wrapper.SetParameter("ShadowLinearDepthNear", 0.0f);
            wrapper.SetParameter("ShadowLinearDepthScale", 0.0f);

            device.SetRenderTargets(previousTargets);
            device.Viewport = previousViewport;
            device.BlendState = previousBlend;
            device.DepthStencilState = previousDepth;
            device.RasterizerState = previousRasterizer;
            device.SamplerStates[ShadowMapSlot] = previousSampler;
        }
    }

    private static ContentManager NewContentManager()
        => new(GpuDeviceHost.Instance.Game.Services, GpuDeviceHost.Instance.Game.Content.RootDirectory);

    // ---- Caster montage ---------------------------------------------------------------------------------------------------

    private static VertexPositionNormalTexture[] Quad(float halfWidth, float halfHeight) => new[]
    {
        new VertexPositionNormalTexture(new Vector3(-halfWidth, -halfHeight, 0.0f), Vector3.UnitZ, Vector2.Zero),
        new VertexPositionNormalTexture(new Vector3(-halfWidth, halfHeight, 0.0f), Vector3.UnitZ, Vector2.Zero),
        new VertexPositionNormalTexture(new Vector3(halfWidth, -halfHeight, 0.0f), Vector3.UnitZ, Vector2.Zero),
        new VertexPositionNormalTexture(new Vector3(halfWidth, halfHeight, 0.0f), Vector3.UnitZ, Vector2.Zero),
    };

    /// <summary>Draws the quad with <c>ShadowDepth_Solid</c> into a single-channel target and returns what it stored, row by row.</summary>
    private static float[] RenderCaster(Matrix worldViewProj, VertexPositionNormalTexture[] quad, int width, int height, float? linearNear, float? linearScale)
    {
        var device = GpuDeviceHost.Instance.GraphicsDevice;

        // Without the two uniforms the effect is a fresh instance, so they hold their defaults.
        using ContentManager? freshContent = linearNear is null && linearScale is null ? NewContentManager() : null;
        ContentManager content = freshContent ?? GpuDeviceHost.Instance.Game.Content;
        Effect effect = content.Load<Effect>(BuiltInShaderCatalog.ShadowDepthContentName);
        effect.CurrentTechnique = effect.Techniques["ShadowDepth_Solid"]!;
        effect.Parameters["WorldViewProj"]!.SetValue(worldViewProj);
        effect.Parameters["AlphaCutoff"]?.SetValue(0.0f);
        if (linearNear is { } near)
        {
            effect.Parameters["ShadowLinearDepthNear"]!.SetValue(near);
        }

        if (linearScale is { } scale)
        {
            effect.Parameters["ShadowLinearDepthScale"]!.SetValue(scale);
        }

        var previousTargets = device.GetRenderTargets();
        var previousViewport = device.Viewport;
        var previousBlend = device.BlendState;
        var previousDepth = device.DepthStencilState;
        var previousRasterizer = device.RasterizerState;
        using var target = new RenderTarget2D(device, width, height, false, SurfaceFormat.Single, DepthFormat.None);
        try
        {
            device.SetRenderTarget(target);
            device.Clear(ClearOptions.Target, Vector4.Zero, 0.0f, 0);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;

            effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, quad, 0, 2);

            device.SetRenderTarget(null);
            var image = new float[width * height];
            target.GetData(image);
            return image;
        }
        finally
        {
            // The effect is shared with the other cases of the collection (the shadow pass of the other tests): leave them at 0.
            effect.Parameters["ShadowLinearDepthNear"]!.SetValue(0.0f);
            effect.Parameters["ShadowLinearDepthScale"]!.SetValue(0.0f);

            device.SetRenderTargets(previousTargets);
            device.Viewport = previousViewport;
            device.BlendState = previousBlend;
            device.DepthStencilState = previousDepth;
            device.RasterizerState = previousRasterizer;
        }
    }
}
