using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Shaders;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

/// <summary>
/// The same model drawn by <c>UnlitTexture.fx</c> and by the unlit template filled with its equivalent, through the same draw
/// path: not one pixel differs (ADR-0659).
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class MaterialSurfaceTemplateGpuTests
{
    private const int Size = 64;

    private static readonly Color Background = new(30, 60, 90, 255);
    private static readonly Color MaterialTint = new(200, 120, 80, 180);

    [GpuTheory]
    [InlineData("texture")]
    [InlineData("no texture")]
    [InlineData("tint and alpha")]
    [InlineData("alpha test")]
    [InlineData("alpha test, faded")]
    [InlineData("transparent")]
    [InlineData("linear fog")]
    [InlineData("height fog")]
    [InlineData("HDR pipeline")]
    [InlineData("HDR pipeline with fog")]
    [InlineData("depth warp")]
    [InlineData("moved texture coordinates")]
    [InlineData("wrapped texture coordinates")]
    [InlineData("camera occlusion")]
    [InlineData("group tint on a white material")]
    public void TheEquivalentSurface_DrawsThePixelsOfUnlitTexture(string name)
    {
        Case drawn = CaseNamed(name);
        byte[] surface = CompileSurface(MaterialSurfaceSamples.Unlit(drawn.Mode));
        byte[] graph = CompileEffect(MaterialGraphTranslator.Translate(MaterialGraphSamples.Unlit(drawn.Mode), "unlit", Guid.NewGuid()).Effect);

        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using var scene = new Scene(device);
            using var effect = new Effect(device, surface);
            using var graphEffect = new Effect(device, graph);

            Color[] expected = scene.Draw(UnlitTextureShader(), new UnlitTextureMaterial(), drawn);
            Color[] actual = scene.Draw(new ShaderWrapper(effect), new SurfaceMaterial(scene.White, drawn.Mode), drawn);

            // The case draws something, and something else than a flat picture: otherwise it proves nothing.
            Assert.Contains(expected, pixel => pixel != Background);
            // What the case adds to the view really changes the picture of UnlitTexture: otherwise it is not compared.
            Case bare = drawn with { Environment = Legacy, UvTransform = default, CameraOcclusion = 0f, GroupTint = default };
            if (bare != drawn)
            {
                Assert.NotEqual(expected, scene.Draw(UnlitTextureShader(), new UnlitTextureMaterial(), bare));
            }

            Assert.True(expected.Distinct().Count() > 2, $"{name} draws a flat picture: {string.Join(" ", expected.Distinct())}");
            int different = expected.Zip(actual).Count(pair => pair.First != pair.Second);
            Assert.True(different == 0, $"{name}: {different} pixels differ from UnlitTexture.");

            // The same surface drawn as a graph writes it (its settings are named as the ones of the hand-filled surface).
            Color[] generated = scene.Draw(new ShaderWrapper(graphEffect), new SurfaceMaterial(scene.White, drawn.Mode), drawn);
            int generatedDifferent = expected.Zip(generated).Count(pair => pair.First != pair.Second);
            Assert.True(generatedDifferent == 0, $"{name}: {generatedDifferent} pixels of the graph differ from UnlitTexture.");
        });
    }

    [GpuFact]
    public void TheSamplingWrittenInTheEffect_IsAppliedOverTheOneOfTheMaterial()
    {
        const string point = "MinFilter = Point; MagFilter = Point; MipFilter = Point; AddressU = Wrap; AddressV = Wrap;";
        byte[] written = CompileSurface(MaterialSurfaceSamples.Unlit(sampling: point));
        byte[] silent = CompileSurface(MaterialSurfaceSamples.Unlit(sampling: string.Empty));

        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using var scene = new Scene(device);
            using var writtenEffect = new Effect(device, written);
            using var silentEffect = new Effect(device, silent);
            Case drawn = CaseNamed("texture");

            Color[] Draw(Effect effect, SamplerState sampler)
                => scene.Draw(new ShaderWrapper(effect), new SurfaceMaterial(scene.White, drawn.Mode), drawn, sampler);

            Color[] materialPoint = Draw(silentEffect, SamplerState.PointWrap);
            Color[] materialLinear = Draw(silentEffect, SamplerState.LinearWrap);
            Assert.NotEqual(materialPoint, materialLinear);
            Assert.Equal(materialPoint, Draw(writtenEffect, SamplerState.LinearWrap));
        });
    }

    private static readonly ResolvedEnvironmentSettings Legacy = ResolvedEnvironmentSettings.CreateLegacy(Color.Black, Vector3.Zero);

    private sealed record Case(MaterialSurfaceMode Mode)
    {
        public bool Textured { get; init; } = true;
        public Color Tint { get; init; } = Color.White;
        public float Alpha { get; init; } = 1f;
        public ResolvedEnvironmentSettings Environment { get; init; } = Legacy;
        public MaterialUvTransform UvTransform { get; init; }
        public float CameraOcclusion { get; init; }
        public RenderGroupTint GroupTint { get; init; }
    }

    private static Case CaseNamed(string name)
    {
        var opaque = new Case(MaterialSurfaceMode.Opaque);
        ResolvedEnvironmentSettings fog = Legacy with
        {
            FogMode = FogMode.Linear,
            FogColor = new Vector3(0.04f, 0.86f, 0.47f),
            FogStart = 4f,
            FogEnd = 9f,
            FogMaxOpacity = 1f,
        };

        return name switch
        {
            "texture" => opaque,
            "no texture" => opaque with { Textured = false, Tint = MaterialTint, Environment = fog },
            "tint and alpha" => opaque with { Tint = MaterialTint, Alpha = 0.7f },
            "alpha test" => new Case(MaterialSurfaceMode.Masked),
            "alpha test, faded" => new Case(MaterialSurfaceMode.Masked) { Alpha = 0.7f },
            "transparent" => new Case(MaterialSurfaceMode.Transparent) { Tint = MaterialTint, Alpha = 0.7f },
            "linear fog" => opaque with { Environment = fog },
            "height fog" => opaque with { Environment = fog with { FogHeightFalloffEnabled = true, FogHeight = -1f, FogHeightFalloff = 0.8f } },
            "HDR pipeline" => opaque with { Tint = MaterialTint, Environment = Legacy with { LinearColorActive = true } },
            "HDR pipeline with fog" => opaque with { Tint = MaterialTint, Environment = fog with { LinearColorActive = true } },
            "depth warp" => opaque with { Environment = Legacy with { DepthWarpEnabled = true, DepthWarpStrength = 0.08f, DepthWarpPivotHeight = -2f } },
            "moved texture coordinates" => opaque with { UvTransform = new MaterialUvTransform(new Vector2(2.3f, 1.7f), new Vector2(0.13f, 0.41f)) },
            "wrapped texture coordinates" => opaque with
            {
                UvTransform = new MaterialUvTransform(new Vector2(3f, 3f), Vector2.Zero, new Vector4(0.25f, 0.25f, 0.5f, 0.5f), new Vector4(0.3f, 0.3f, 0.7f, 0.7f)),
            },
            "camera occlusion" => opaque with { CameraOcclusion = 0.5f },
            "group tint on a white material" => opaque with { GroupTint = new RenderGroupTint(new Vector3(0.2f, 0.9f, 0.4f), 0.6f) },
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };
    }

    private static ShaderWrapper UnlitTextureShader()
        => new(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.UnlitTextureContentName));

    private static byte[] CompileSurface(MaterialSurfaceCode surface) => CompileEffect(MaterialSurfaceTemplate.Build(surface));

    private static byte[] CompileEffect(string source)
    {
        string root = Directory.CreateTempSubdirectory("casaengine-surface-").FullName;
        try
        {
            string file = Path.Combine(root, "Surface.fx");
            File.WriteAllText(file, source);
            return ShaderCompiler.Compile(file, string.Empty, TargetPlatform.DesktopGL).ByteCode!;
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Gives the equivalent surface what <see cref="UnlitTextureMaterial"/> gives its own effect.</summary>
    private sealed class SurfaceMaterial(Texture2D white, MaterialSurfaceMode mode) : UnlitTextureMaterial
    {
        public override void SelectTechnique(ShaderWrapper shader, in RenderContext context, ShaderFeature features)
            => shader.SelectTechnique(MaterialSurfaceTemplate.GetTechniqueName(mode));

        public override void Bind(ShaderWrapper shader, in RenderContext context, Matrix world)
        {
            base.Bind(shader, in context, world);
            shader.SetParameter(ShaderParameterNames.WorldInverseTranspose, Matrix.Transpose(Matrix.Invert(world)));
            shader.SetParameter("P_tint", Tint.ToVector4());
            shader.SetTextureParameter("P_texture", BasColor ?? white, context.Stats);
        }
    }

    private sealed class Scene : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly RenderTarget2D _target;
        private readonly Texture2D _texture;
        private readonly StaticModelMesh _quad;

        public Scene(GraphicsDevice device)
        {
            _device = device;
            _target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            White = new Texture2D(device, 1, 1);
            White.SetData([Color.White]);

            // Texels of varied colour and alpha, on both sides of the alpha test.
            _texture = new Texture2D(device, 4, 4);
            _texture.SetData(Enumerable.Range(0, 16)
                .Select(index => new Color(40 + index * 13, 250 - index * 11, 60 + (index * 7 % 16) * 12, index % 3 == 0 ? 60 : 255 - index * 5))
                .ToArray());

            _quad = new StaticModelMesh { Name = "Quad" };
            _quad.SetData(
                new VertexPositionNormalTexture[]
                {
                    new(new Vector3(-3, -3, 0), Vector3.UnitZ, Vector2.UnitY),
                    new(new Vector3(-3, 3, 0), Vector3.UnitZ, Vector2.Zero),
                    new(new Vector3(3, 3, 0), Vector3.UnitZ, Vector2.UnitX),
                    new(new Vector3(3, -3, 0), Vector3.UnitZ, Vector2.One),
                },
                [0u, 1u, 2u, 0u, 2u, 3u]);
            _quad.Initialize(device);
        }

        public Texture2D White { get; }

        public Color[] Draw(ShaderWrapper shader, UnlitTextureMaterial material, Case drawn, SamplerState? sampler = null)
        {
            material.BasColor = drawn.Textured ? _texture : null;
            material.Tint = drawn.Tint;
            material.Alpha = drawn.Alpha;
            material.SamplerState = sampler ?? SamplerState.LinearWrap;
            material.RasterizerState = RasterizerState.CullNone;
            material.Queue = drawn.Mode switch
            {
                MaterialSurfaceMode.Masked => RenderQueue.AlphaTest,
                MaterialSurfaceMode.Transparent => RenderQueue.Transparent,
                _ => RenderQueue.Opaque,
            };
            material.AlphaCutoff = 0.5f;
            if (drawn.Mode == MaterialSurfaceMode.Transparent)
            {
                material.BlendState = BlendState.NonPremultiplied;
            }

            _device.SetRenderTarget(_target);
            _device.Viewport = new Viewport(0, 0, Size, Size);
            _device.ScissorRectangle = new Rectangle(0, 0, Size, Size);
            _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Background, 1f, 0);

            var frame = new RenderFrame(
                Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3f, 1f, 0.5f, 100f),
                Vector3.Zero,
                new Rectangle(0, 0, Size, Size));
            // Turned away from the camera, so that distance, and with it the fog and the warp, varies over the quad.
            Matrix world = Matrix.CreateRotationY(0.6f) * Matrix.CreateTranslation(0f, 0f, -6f);
            var items = new List<RenderItem>
            {
                new()
                {
                    Mesh = _quad,
                    Material = material,
                    World = world,
                    WorldInverseTranspose = Matrix.Transpose(Matrix.Invert(world)),
                    UvTransform = drawn.UvTransform,
                    CameraOcclusion = drawn.CameraOcclusion,
                    GroupTint = drawn.GroupTint,
                },
            };
            var context = new RenderContext { Device = _device, Frame = frame, Environment = drawn.Environment, Stats = new RenderStats() };
            TransparentPass.DrawTransparentItem(items[0], in context, new RenderStateCache(), new ShaderBindCache(), new RenderShaderSelector(shader));
            _device.SetRenderTarget(null);

            var pixels = new Color[Size * Size];
            _target.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            _device.SetRenderTarget(null);
            _quad.VertexBuffer?.Dispose();
            _quad.IndexBuffer?.Dispose();
            _texture.Dispose();
            White.Dispose();
            _target.Dispose();
        }
    }
}
