using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Compilation;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Shaders;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>Draws the materials of a type declared in a <c>.matdef</c> file with an effect written by hand (ADR-0658).</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ParameterMaterialGpuTests : IDisposable
{
    private const int Size = 32;
    private static readonly Guid DefinitionId = new("7b1c0a8e-3f0d-4a55-9c9e-1f2a3b4c5d01");
    private static readonly Guid ShaderId = new("7b1c0a8e-3f0d-4a55-9c9e-1f2a3b4c5d02");

    private const string Effect = """
        float4x4 WorldViewProj;
        float4 P_color;
        float P_power;
        float MaterialTime;
        Texture2D P_pattern;
        sampler P_patternSampler = sampler_state { Texture = <P_pattern>; MinFilter = Point; MagFilter = Point; AddressU = Wrap; AddressV = Wrap; };

        struct VertexIn { float4 Position : POSITION0; float3 Normal : NORMAL0; float2 Uv : TEXCOORD0; };
        struct VertexOut { float4 Position : SV_POSITION; float2 Uv : TEXCOORD0; };

        VertexOut VS(VertexIn input)
        {
            VertexOut output;
            output.Position = mul(input.Position, WorldViewProj);
            output.Uv = input.Uv;
            return output;
        }

        float4 PS(VertexOut input) : COLOR0
        {
            float4 pattern = tex2D(P_patternSampler, input.Uv);
            return float4(P_color.rgb * pattern.rgb * P_power + frac(MaterialTime), 1);
        }

        technique Opaque { pass P0 { VertexShader = compile vs_3_0 VS(); PixelShader = compile ps_3_0 PS(); } }
        """;

    private const string Definition = """
        {
          "version": 1, "name": "Flat color", "shader_asset_id": "7b1c0a8e-3f0d-4a55-9c9e-1f2a3b4c5d02", "surface": "Opaque",
          "two_sided": true,
          "parameters": [
            { "key": "color", "name": "Color", "type": "Color", "shader_parameter": "P_color" },
            { "key": "power", "name": "Power", "type": "Float", "shader_parameter": "P_power", "default": 1 },
            { "key": "pattern", "name": "Pattern", "type": "Texture", "shader_parameter": "P_pattern" }
          ]
        }
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("casa-parameter-material").FullName;
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;

    public ParameterMaterialGpuTests()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _folder;
        File.WriteAllText(Path.Combine(_folder, "flat.matdef"), Definition);
        AssetCatalog.AddInternal(DefinitionId, "flat.matdef", "flat.matdef");
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_folder, true);
    }

    private static ParameterMaterial Material(string color, MaterialInstanceData overrides = null)
    {
        var asset = new MaterialAsset();
        asset.Load(JsonHelper.ParseObject(
            $$"""{ "id": "{{Guid.NewGuid()}}", "name": "m", "definition_id": "{{DefinitionId}}", "properties": { "color": {{color}} } }"""));
        return (ParameterMaterial)new MaterialCompiler().CompileRuntimeMaterial(asset, new AssetContentManager());
    }

    private const string Blue = """{ "r": 0, "g": 0, "b": 255, "a": 255 }""";
    private const string Red = """{ "r": 255, "g": 0, "b": 0, "a": 255 }""";

    [GpuFact]
    public void TwoMaterialsOfATypeDrawnOneAfterTheOther_KeepTheirValues()
    {
        byte[] code = Compile();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var harness = new Harness(code);
            var blue = Material(Blue);
            var red = Material(Red);

            Assert.Equal(new Color(0, 0, 255, 255), harness.Draw(blue));
            Assert.Equal(new Color(255, 0, 0, 255), harness.Draw(red));
            Assert.Equal(new Color(0, 0, 255, 255), harness.Draw(blue));
            Assert.Equal(new Color(255, 0, 0, 255), harness.Draw(red));
        });
    }

    [GpuFact]
    public void TheMaterialOfAProjectType_TakesTheShaderAndTheStatesOfItsFile()
    {
        var material = Material(Blue);

        Assert.Equal(ShaderId, material.ShaderAssetId);
        Assert.Equal(RenderQueue.Opaque, material.Queue);
        Assert.Same(RasterizerState.CullNone, material.RasterizerState);
    }

    [GpuFact]
    public void AValueOfAnObject_ChangesItsDrawAndLeavesTheMaterial()
    {
        byte[] code = Compile();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var harness = new Harness(code);
            var material = Material(Blue);
            var asset = new MaterialAsset(DefinitionId.ToString());
            var overrides = new MaterialInstanceData();
            overrides.SetPropertyOverride("color", MaterialValue.FromColor(new Color(0, 255, 0, 255)));
            var block = MaterialInstancePropertyBlockMapper.Create(asset, overrides);

            Assert.Equal(new Color(0, 255, 0, 255), harness.Draw(material, block));
            Assert.Equal(new Color(0, 0, 255, 255), harness.Draw(material));
        });
    }

    [GpuFact]
    public void TheTimeOfTheWorld_ReachesTheEffect()
    {
        byte[] code = Compile();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var harness = new Harness(code);
            var material = Material(Blue);

            Color still = harness.Draw(material, time: 2.0f);
            Color later = harness.Draw(material, time: 2.5f);

            Assert.Equal(new Color(0, 0, 255, 255), still);
            Assert.InRange(later.R, 126, 129);
        });
    }

    [GpuFact]
    public void TheSamplingOfTheEffect_DoesNotStayForTheNextDraw()
    {
        byte[] code = Compile();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var harness = new Harness(code);
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var before = new[] { SamplerState.LinearWrap, SamplerState.LinearClamp };
            device.SamplerStates[1] = before[1];

            harness.Draw(Material(Blue), sampler: before[0]);

            Assert.Same(before[0], device.SamplerStates[0]);
            Assert.Same(before[1], device.SamplerStates[1]);
        });
    }

    [GpuFact]
    public void BindingAMaterial_AllocatesNothing()
    {
        byte[] code = Compile();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var harness = new Harness(code);
            var material = Material(Blue);
            var context = new RenderContext { Device = GpuDeviceHost.Instance.GraphicsDevice };
            var shader = harness.Shader;
            material.Bind(shader, in context, Matrix.Identity);
            material.SelectTechnique(shader, in context, ShaderFeature.VertexColor);

            long before = AllocationWindow.Start();
            for (int i = 0; i < 100; i++)
            {
                material.SelectTechnique(shader, in context, ShaderFeature.VertexColor);
                material.Bind(shader, in context, Matrix.Identity);
            }

            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        });
    }

    private static byte[] Compile()
    {
        string root = Directory.CreateTempSubdirectory("casaengine-matdef-").FullName;
        try
        {
            string file = Path.Combine(root, "Flat.fx");
            File.WriteAllText(file, Effect);
            return ShaderCompiler.Compile(file, string.Empty, TargetPlatform.DesktopGL).ByteCode!;
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class Harness : IDisposable
    {
        private readonly Effect _effect;
        private readonly RenderTarget2D _target;
        private readonly StaticModelMesh _quad;

        public Harness(byte[] code)
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            _effect = new Effect(device, code);
            Shader = new ShaderWrapper(_effect);
            _target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            _quad = new StaticModelMesh { Name = "Quad" };
            _quad.SetData(
                new VertexPositionNormalTexture[]
                {
                    new(new Vector3(-9, -9, 0), Vector3.UnitZ, Vector2.UnitY),
                    new(new Vector3(-9, 9, 0), Vector3.UnitZ, Vector2.Zero),
                    new(new Vector3(9, 9, 0), Vector3.UnitZ, Vector2.UnitX),
                    new(new Vector3(9, -9, 0), Vector3.UnitZ, Vector2.One),
                },
                [0u, 1u, 2u, 0u, 2u, 3u]);
            _quad.Initialize(device);
        }

        public ShaderWrapper Shader { get; }

        public Color Draw(MaterialBase material, MaterialPropertyBlock overrides = null, float time = 0f, SamplerState sampler = null)
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            if (sampler != null)
            {
                material.SamplerState = sampler;
            }

            device.SetRenderTarget(_target);
            device.Viewport = new Viewport(0, 0, Size, Size);
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Color.Black, 1f, 0);
            var frame = new RenderFrame(
                Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3f, 1f, 0.5f, 100f),
                Vector3.Zero,
                new Rectangle(0, 0, Size, Size));
            var context = new RenderContext
            {
                Device = device,
                Frame = frame,
                Environment = ResolvedEnvironmentSettings.CreateLegacy(Color.Black, Vector3.Zero),
                Stats = new RenderStats(),
            };
            Matrix world = Matrix.CreateTranslation(0f, 0f, -6f);
            var item = new RenderItem
            {
                Mesh = _quad,
                Material = material,
                World = world,
                WorldInverseTranspose = Matrix.Identity,
                PropertyOverrides = overrides,
                MaterialTime = time,
            };
            TransparentPass.DrawTransparentItem(in item, in context, new RenderStateCache(), new ShaderBindCache(), new RenderShaderSelector(Shader));
            device.SetRenderTarget(null);

            var pixels = new Color[Size * Size];
            _target.GetData(pixels);
            return pixels[(Size / 2 * Size) + (Size / 2)];
        }

        public void Dispose()
        {
            GpuDeviceHost.Instance.GraphicsDevice.SetRenderTarget(null);
            _quad.VertexBuffer?.Dispose();
            _quad.IndexBuffer?.Dispose();
            _target.Dispose();
            _effect.Dispose();
        }
    }
}
