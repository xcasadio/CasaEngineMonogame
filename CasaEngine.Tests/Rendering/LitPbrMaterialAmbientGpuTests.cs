using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// <c>ambient_color</c> of <c>LitPbr.fx</c> on a real device (ADR-0146). Every case renders one pixel (a quad facing the camera at 5
/// units on +Z) into a floating-point target. The only thing that can colour the pixel is the flat ambient of the material: the
/// ambient of the world is zero, there is no IBL, there is no emissive, and the one active directional light, which sits at
/// <c>ShadowedDirectionalLightIndex</c> (without a directional light at that index the shadow factor is always 1), has black diffuse
/// and specular colours. The shadow map is a 4x4 single-channel texture that is either 0 everywhere (the quad is fully occluded,
/// visibility 0) or 1 everywhere (nothing occludes it, visibility 1); <c>ShadowFadeWidth</c> is 0 and the filter radius is 0.
/// Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class LitPbrMaterialAmbientGpuTests
{
    private static readonly Color Grey = new(128, 128, 128, 255);
    private static readonly Vector3 Tint = new(0.25f, 0.26f, 0.27f);

    private readonly ITestOutputHelper _output;

    public LitPbrMaterialAmbientGpuTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [GpuFact]
    public void AmbientZero_RendersLikeAMaterialWhoseAmbientWasNeverTouched_BitForBit()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Vector3 untouched = Render(null, emissive: 0.25f);
            Vector3 explicitZero = Render(Vector3.Zero, emissive: 0.25f);
            Vector3 untouchedInShadow = Render(null, emissive: 0.25f, occluded: true, multiplyLitColor: true);
            Vector3 explicitZeroInShadow = Render(Vector3.Zero, emissive: 0.25f, occluded: true, multiplyLitColor: true);

            _output.WriteLine($"never touched: {untouched}; explicit zero: {explicitZero}; in shadow, never touched: {untouchedInShadow}; explicit zero: {explicitZeroInShadow}");
            Assert.Equal(new Vector3(0.25f), untouched);
            Assert.Equal(untouched, explicitZero);
            Assert.Equal(untouchedInShadow, explicitZeroInShadow);
        });
    }

    [GpuFact]
    public void AmbientOne_RendersTheBaseColour_AndAnyAmbientMultipliesItChannelByChannel()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Vector4 baseColor = Grey.ToVector4();
            Vector3 expectedBase = new(baseColor.X, baseColor.Y, baseColor.Z);

            Vector3 full = Render(Vector3.One);
            Vector3 partial = Render(new Vector3(0.5f, 0.25f, 0.0f));

            _output.WriteLine($"base {expectedBase}: ambient (1, 1, 1) -> {full}; ambient (0.5, 0.25, 0) -> {partial}");
            AssertClose(expectedBase, full);
            AssertClose(expectedBase * new Vector3(0.5f, 0.25f, 0.0f), partial);
        });
    }

    [GpuFact]
    public void AmbientIsDecodedLikeTheOtherDisplayColours_InTheLinearPipeline()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Vector4 baseColor = Grey.ToVector4();
            Vector3 linearBase = new(MathF.Pow(baseColor.X, 2.2f), MathF.Pow(baseColor.Y, 2.2f), MathF.Pow(baseColor.Z, 2.2f));
            Vector3 linearAmbient = new(MathF.Pow(0.5f, 2.2f));

            Vector3 pixel = Render(new Vector3(0.5f), linearPipeline: true);

            _output.WriteLine($"linear pipeline, base {linearBase}, ambient decoded {linearAmbient}: {pixel}");
            AssertClose(linearBase * linearAmbient, pixel);
        });
    }

    [GpuFact]
    public void TheOcclusionOfTheMaterialDoesNotApplyToTheAmbient()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Vector4 baseColor = Grey.ToVector4();
            Vector3 expectedBase = new(baseColor.X, baseColor.Y, baseColor.Z);

            Vector3 occluded = Render(Vector3.One, blackOcclusionTexture: true);

            _output.WriteLine($"black occlusion texture, strength 1, ambient (1, 1, 1): {occluded}");
            AssertClose(expectedBase, occluded);
        });
    }

    [GpuFact]
    public void MultiplyLitColor_InFullShadow_MultipliesTheAmbientByTheTint_AndTheDefaultModeKeepsItWhole()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Vector4 baseColor = Grey.ToVector4();
            Vector3 expectedBase = new(baseColor.X, baseColor.Y, baseColor.Z);

            Vector3 tinted = Render(Vector3.One, occluded: true, multiplyLitColor: true);
            Vector3 tintedLit = Render(Vector3.One, occluded: false, multiplyLitColor: true);
            Vector3 defaultInShadow = Render(Vector3.One, occluded: true, multiplyLitColor: false);

            _output.WriteLine($"MultiplyLitColor tint {Tint}, visibility 0: {tinted}; visibility 1: {tintedLit}; default mode, visibility 0: {defaultInShadow}");
            AssertClose(expectedBase * Tint, tinted);
            AssertClose(expectedBase, tintedLit);
            AssertClose(expectedBase, defaultInShadow);
        });
    }

    [GpuFact]
    public void AMetallicBase_KeepsTheTermAsBaseTimesAmbient()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Vector4 baseColor = Grey.ToVector4();
            Vector3 expected = new Vector3(baseColor.X, baseColor.Y, baseColor.Z) * new Vector3(0.5f, 0.25f, 1.0f);

            Vector3 metallic = Render(new Vector3(0.5f, 0.25f, 1.0f), metallic: 1.0f);

            _output.WriteLine($"metallic 1, ambient (0.5, 0.25, 1): {metallic}");
            AssertClose(expected, metallic);
        });
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        // Half-float target: about 3 decimal digits.
        Assert.InRange(actual.X, expected.X - 0.0015f, expected.X + 0.0015f);
        Assert.InRange(actual.Y, expected.Y - 0.0015f, expected.Y + 0.0015f);
        Assert.InRange(actual.Z, expected.Z - 0.0015f, expected.Z + 0.0015f);
    }

    /// <summary>
    /// Renders the quad with a grey base colour and returns the colour of the pixel. <paramref name="ambient"/> null leaves the
    /// property of the material untouched.
    /// </summary>
    private static Vector3 Render(
        Vector3? ambient,
        float emissive = 0.0f,
        float metallic = 0.0f,
        bool blackOcclusionTexture = false,
        bool occluded = false,
        bool multiplyLitColor = false,
        bool linearPipeline = false)
    {
        var device = GpuDeviceHost.Instance.GraphicsDevice;
        var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.LitPbrContentName);
        var shader = new ShaderWrapper(effect);

        using var occlusionTexture = new Texture2D(device, 1, 1);
        occlusionTexture.SetData(new[] { Color.Black });

        var material = new LitPbrMaterial
        {
            BaseColor = Grey,
            Metallic = metallic,
            Roughness = 1.0f,
            EmissiveColor = new Vector3(emissive),
            OcclusionStrength = 1.0f,
            OcclusionTexture = blackOcclusionTexture ? occlusionTexture : null,
        };
        if (ambient.HasValue)
        {
            material.AmbientColor = ambient.Value;
        }

        var eye = new Vector3(0.0f, 0.0f, 5.0f);
        var context = new RenderContext
        {
            Device = device,
            Frame = new RenderFrame(Matrix.Identity, Matrix.Identity, eye, new Rectangle(0, 0, 1, 1)),
        };

        effect.CurrentTechnique = effect.Techniques["LitPbr"]!;
        material.Bind(shader, in context, Matrix.Identity);

        // One directional light, black, at the shadowed index: the only light, so it is the one the shadow factor belongs to.
        shader.SetParameter("ActiveDirectionalLightCount", 1.0f);
        shader.SetParameter("ActivePointLightCount", 0.0f);
        shader.SetParameter("ActiveSpotLightCount", 0.0f);
        shader.SetParameter("DirLight0Direction", new Vector3(0.0f, 0.0f, -1.0f));
        shader.SetParameter("DirLight0DiffuseColor", Vector3.Zero);
        shader.SetParameter("DirLight0SpecularColor", Vector3.Zero);
        shader.SetParameter("AmbientColor", Vector3.Zero);
        shader.SetParameter("UseFlatAmbientSource", 1.0f);
        shader.SetParameter("HasEnvironmentCubeTexture", 0.0f);
        shader.SetParameter("HasIbl", 0.0f);
        shader.SetParameter("ColorPipelineIsLinear", linearPipeline ? 1.0f : 0.0f);
        shader.SetParameter("EnvironmentSpecularIntensity", 0.0f);

        // The shadow: the light projection puts the quad at depth 0.5 (0.75 once remapped on OpenGL), inside the map, which holds
        // 0 (the occluder is nearer than anything) or 1 (nothing is nearer).
        shader.SetParameter("ActiveShadowLightCount", 1.0f);
        shader.SetParameter("ShadowedDirectionalLightIndex", 0.0f);
        shader.SetParameter("ShadowLightViewProjection", Matrix.CreateTranslation(0.0f, 0.0f, 0.5f));
        shader.SetParameter("ShadowDepthBias", 0.0f);
        shader.SetParameter("ShadowNormalBias", 0.0f);
        shader.SetParameter("ShadowMapTexelSize", new Vector2(0.25f, 0.25f));
        shader.SetParameter("ReceiveShadows", 1.0f);
        shader.SetParameter("ShadowApplyMode", multiplyLitColor ? 1.0f : 0.0f);
        shader.SetParameter("ShadowTintColor", Tint);
        shader.SetParameter("ShadowFilterRadius", 0.0f);
        shader.SetParameter("ShadowFadeWidth", 0.0f);

        using var shadowMap = new Texture2D(device, 4, 4, false, SurfaceFormat.Single);
        var depths = new float[16];
        Array.Fill(depths, occluded ? 0.0f : 1.0f);
        shadowMap.SetData(depths);
        shader.SetTextureParameter("ShadowMapTexture", shadowMap, null);

        var vertices = new[]
        {
            new VertexPositionNormalTexture(new Vector3(-1.0f, -1.0f, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 1.0f)),
            new VertexPositionNormalTexture(new Vector3(-1.0f, 1.0f, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 0.0f)),
            new VertexPositionNormalTexture(new Vector3(1.0f, -1.0f, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 1.0f)),
            new VertexPositionNormalTexture(new Vector3(1.0f, 1.0f, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 0.0f)),
        };

        var previousTargets = device.GetRenderTargets();
        var previousViewport = device.Viewport;
        var previousBlend = device.BlendState;
        var previousDepth = device.DepthStencilState;
        var previousRasterizer = device.RasterizerState;
        using var target = new RenderTarget2D(device, 1, 1, false, SurfaceFormat.HalfVector4, DepthFormat.None);
        try
        {
            device.SetRenderTarget(target);
            device.Clear(ClearOptions.Target, Vector4.UnitW, 0.0f, 0);
            device.BlendState = BlendState.AlphaBlend;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;

            effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, vertices, 0, 2);

            device.SetRenderTarget(null);
            var pixel = new HalfVector4[1];
            target.GetData(pixel);
            Vector4 value = pixel[0].ToVector4();
            return new Vector3(value.X, value.Y, value.Z);
        }
        finally
        {
            device.SetRenderTargets(previousTargets);
            device.Viewport = previousViewport;
            device.BlendState = previousBlend;
            device.DepthStencilState = previousDepth;
            device.RasterizerState = previousRasterizer;
        }
    }
}
