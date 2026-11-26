using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// T6.3 of the PBR plan: the compiled <c>LitPbr</c> effect keeps its image-based-lighting constants and textures, and the binder
/// serves a shader that declares them (the positive case that T6.2 could only test on the pure resolution). The irradiance sampler
/// is also measured at cube edges. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class LitPbrIblGpuTests
{
    private static readonly CubeMapFace[] Faces =
    [
        CubeMapFace.PositiveX, CubeMapFace.NegativeX, CubeMapFace.PositiveY,
        CubeMapFace.NegativeY, CubeMapFace.PositiveZ, CubeMapFace.NegativeZ,
    ];

    [GpuFact]
    public void CompiledEffect_KeepsTheIblConstantsAndTheThreeIblTextures()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.LitPbrContentName);

            Assert.NotNull(effect.Parameters[ShaderParameterNames.HasIbl]);
            Assert.NotNull(effect.Parameters[ShaderParameterNames.IblForceBaseLevel]);
            Assert.NotNull(effect.Parameters[ShaderParameterNames.IrradianceCubeTexture]);
            Assert.NotNull(effect.Parameters[ShaderParameterNames.PrefilteredSpecularAtlasTexture]);
            Assert.NotNull(effect.Parameters[ShaderParameterNames.BrdfLookupTexture]);
        });
    }

    // A shader that declares HasIbl: the first binding registers the request and leaves the flat ambient (HasIbl 0, slots empty);
    // after the flush the next binding, with the same resolved environment, binds the three textures and sets HasIbl to 1.
    [GpuFact]
    public void BindingOnALitPbrShader_RegistersTheRequestThenBindsTheGeneratedTextures()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.LitPbrContentName);
            var shader = new ShaderWrapper(effect);
            var generatorEffect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.IblConvolutionContentName);
            using var generator = new IblCubeGenerator(GpuDeviceHost.Instance.GraphicsDevice, generatorEffect);
            using var cache = new IblCache(GpuDeviceHost.Instance.GraphicsDevice);
            using var source = CreateUniformCube(8, new Vector4(0.8f, 0.4f, 0.2f, 1.0f));
            var environment = new ResolvedEnvironmentSettings { SpecularEnvironmentCubemap = source, SpecularEnvironmentCubemapIsLinear = true };

            EnvironmentShaderBinder.BindImageBasedLighting(shader, in environment, null, cache);

            Assert.Equal(0.0f, effect.Parameters[ShaderParameterNames.HasIbl].GetValueSingle());
            Assert.Null(effect.Parameters[ShaderParameterNames.IrradianceCubeTexture].GetValueTextureCube());
            Assert.Equal(1, cache.PendingRequestCount);

            cache.Flush(generator);
            EnvironmentShaderBinder.BindImageBasedLighting(shader, in environment, null, cache);

            Assert.Equal(1.0f, effect.Parameters[ShaderParameterNames.HasIbl].GetValueSingle());
            Assert.NotNull(effect.Parameters[ShaderParameterNames.IrradianceCubeTexture].GetValueTextureCube());
            Assert.NotNull(effect.Parameters[ShaderParameterNames.PrefilteredSpecularAtlasTexture].GetValueTexture2D());
            Assert.NotNull(effect.Parameters[ShaderParameterNames.BrdfLookupTexture].GetValueTexture2D());
            Assert.Equal(1, cache.GenerationCount);
            Assert.Equal(0, cache.PendingRequestCount);

            // A second binding with the same environment neither requests nor generates again.
            EnvironmentShaderBinder.BindImageBasedLighting(shader, in environment, null, cache);
            Assert.Equal(1, cache.GenerationCount);
            Assert.Equal(0, cache.PendingRequestCount);

            // Without a cube the slots are emptied and HasIbl goes back to 0.
            var noCube = new ResolvedEnvironmentSettings();
            EnvironmentShaderBinder.BindImageBasedLighting(shader, in noCube, null, cache);
            Assert.Equal(0.0f, effect.Parameters[ShaderParameterNames.HasIbl].GetValueSingle());
            Assert.Null(effect.Parameters[ShaderParameterNames.PrefilteredSpecularAtlasTexture].GetValueTexture2D());
        });
    }

    [GpuFact]
    public void IrradianceSampling_DoesNotDependOnOrChangeSamplerAddressModes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using var generator = new IblCubeGenerator(device, GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.IblConvolutionContentName));
            using var source = CreateDirectionGradientCube(64);
            using TextureCube irradiance = generator.GenerateIrradiance(source, sourceIsLinear: true);

            Vector3[] normals =
            [
                new(0.0f, -0.999f, 1.0f),
                new(0.0f, -1.001f, 1.0f),
                new(0.0f, 0.999f, 1.0f),
                new(0.0f, 1.001f, 1.0f),
                new(0.999f, -1.0f, 1.0f),
                new(1.001f, -1.0f, 1.0f),
                new(1.0f, -1.001f, 1.0f),
            ];
            foreach (Vector3 direction in normals)
            {
                Vector3 normal = Vector3.Normalize(direction);
                Vector4 clamped = RenderIrradiance(device, irradiance, normal, SamplerState.LinearClamp);
                float expected = 0.5f + normal.Y / 3.0f;
                Assert.True(Math.Abs(clamped.X - expected) < 0.004f, $"normal {normal}: expected {expected}, got {clamped}");
                Vector4 wrapped = RenderIrradiance(device, irradiance, normal, SamplerState.LinearWrap);
                Assert.True(Vector4.Distance(clamped, wrapped) < 0.001f, $"normal {normal}: clamped {clamped}, wrapped {wrapped}");
            }
        });
    }

    private static TextureCube CreateDirectionGradientCube(int size)
    {
        var cube = new TextureCube(GpuDeviceHost.Instance.GraphicsDevice, size, false, SurfaceFormat.Vector4);
        var texels = new Vector4[size * size];
        foreach (CubeMapFace face in Faces)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float value = 0.5f + 0.5f * IblCubeGenerator.GetTexelDirection(face, x, y, size).Y;
                    texels[y * size + x] = new Vector4(value, value, value, 1.0f);
                }
            }

            cube.SetData(face, texels);
        }

        return cube;
    }

    private static Vector4 RenderIrradiance(GraphicsDevice device, TextureCube irradiance, Vector3 normal, SamplerState sampler)
    {
        var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.LitPbrContentName);
        var shader = new ShaderWrapper(effect);
        var context = new RenderContext
        {
            Device = device,
            Frame = new RenderFrame(Matrix.Identity, Matrix.Identity, new Vector3(0.0f, 0.0f, 5.0f), new Rectangle(0, 0, 1, 1)),
        };
        effect.CurrentTechnique = effect.Techniques["LitPbr"];
        new LitPbrMaterial { BaseColor = Color.White, Metallic = 0.0f, Roughness = 1.0f }.Bind(shader, in context, Matrix.Identity);
        shader.SetParameter("ActiveDirectionalLightCount", 0.0f);
        shader.SetParameter("ActivePointLightCount", 0.0f);
        shader.SetParameter("ActiveSpotLightCount", 0.0f);
        shader.SetParameter("ActiveShadowLightCount", 0.0f);
        shader.SetParameter("ReceiveShadows", 0.0f);
        shader.SetParameter("ShadowApplyMode", 0.0f);
        shader.SetParameter("ColorPipelineIsLinear", 1.0f);
        shader.SetParameter("UseFlatAmbientSource", 0.0f);
        shader.SetParameter("HasIbl", 1.0f);
        shader.SetParameter("EnvironmentAmbientColor", Vector3.One);
        shader.SetParameter("EnvironmentSpecularIntensity", 0.0f);
        shader.SetParameter("HasLocalReflectionProbeTexture", 0.0f);
        shader.SetParameter("HasSecondaryLocalReflectionProbeTexture", 0.0f);
        shader.SetTextureCubeParameter("IrradianceCubeTexture", irradiance);

        var vertices = new[]
        {
            new VertexPositionNormalTexture(new Vector3(-1, -1, 0), normal, new Vector2(0, 1)),
            new VertexPositionNormalTexture(new Vector3(-1, 1, 0), normal, new Vector2(0, 0)),
            new VertexPositionNormalTexture(new Vector3(1, -1, 0), normal, new Vector2(1, 1)),
            new VertexPositionNormalTexture(new Vector3(1, 1, 0), normal, new Vector2(1, 0)),
        };
        RenderTargetBinding[] previousTargets = device.GetRenderTargets();
        Viewport previousViewport = device.Viewport;
        BlendState previousBlend = device.BlendState;
        DepthStencilState previousDepth = device.DepthStencilState;
        RasterizerState previousRasterizer = device.RasterizerState;
        var previousSamplers = new SamplerState[16];
        for (int i = 0; i < previousSamplers.Length; i++)
        {
            previousSamplers[i] = device.SamplerStates[i];
        }

        using var target = new RenderTarget2D(device, 1, 1, false, SurfaceFormat.Vector4, DepthFormat.None);
        try
        {
            device.SetRenderTarget(target);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;
            for (int i = 0; i < previousSamplers.Length; i++)
            {
                device.SamplerStates[i] = sampler;
            }

            effect.CurrentTechnique.Passes[0].Apply();
            for (int i = 0; i < previousSamplers.Length; i++)
            {
                Assert.Same(sampler, device.SamplerStates[i]);
            }
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, vertices, 0, 2);
            device.SetRenderTarget(null);
            var pixels = new Vector4[1];
            target.GetData(pixels);
            return pixels[0];
        }
        finally
        {
            shader.SetTextureCubeParameter("IrradianceCubeTexture", null);
            device.SetRenderTargets(previousTargets);
            device.Viewport = previousViewport;
            device.BlendState = previousBlend;
            device.DepthStencilState = previousDepth;
            device.RasterizerState = previousRasterizer;
            for (int i = 0; i < previousSamplers.Length; i++)
            {
                device.SamplerStates[i] = previousSamplers[i];
            }
        }
    }

    private static TextureCube CreateUniformCube(int size, Vector4 color)
    {
        var cube = new TextureCube(GpuDeviceHost.Instance.GraphicsDevice, size, false, SurfaceFormat.Vector4);
        var texels = new Vector4[size * size];
        Array.Fill(texels, color);
        foreach (CubeMapFace face in Faces)
        {
            cube.SetData(face, texels);
        }

        return cube;
    }
}
