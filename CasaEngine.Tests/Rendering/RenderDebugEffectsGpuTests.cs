using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The effect switches of the debug tools (ADR-0508) through the whole pipeline: each cut draws the pixels of a world that
/// does not use the effect, and taking the cut back draws the first pixels again. A floor, a smaller square above it and a
/// directional light that casts shadows, drawn with every effect on. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class RenderDebugEffectsGpuTests
{
    private const int Size = 64;

    [GpuTheory]
    [InlineData("shadows")]
    [InlineData("bloom")]
    [InlineData("ssao")]
    [InlineData("fog")]
    [InlineData("antialiasing")]
    [InlineData("tonemap")]
    [InlineData("exposure")]
    public void ACut_DrawsAsAWorldWithoutTheEffect_AndIsTakenBackToThePixel(string effect)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            Color[] asTheWorld = scene.Draw();

            scene.View.DebugState = Cut(effect);
            Color[] cut = scene.Draw();

            scene.View.DebugState = null;
            Assert.Equal(asTheWorld, scene.Draw());
            Assert.NotEqual(asTheWorld, cut);

            WithoutEffect(effect, scene.View.World.EnvironmentSettings);
            Assert.Equal(scene.Draw(), cut);
        });
    }

    private static RenderDebugState Cut(string effect) => effect switch
    {
        "shadows" => new RenderDebugState { HideShadows = true },
        "bloom" => new RenderDebugState { HideBloom = true },
        "ssao" => new RenderDebugState { HideSsao = true },
        "fog" => new RenderDebugState { HideFog = true },
        "antialiasing" => new RenderDebugState { HideAntiAliasing = true },
        "tonemap" => new RenderDebugState { HideTonemap = true },
        _ => new RenderDebugState { ExposureOffset = -1f },
    };

    private static void WithoutEffect(string effect, WorldEnvironmentSettings settings)
    {
        switch (effect)
        {
            case "shadows":
                settings.Shadows.Enabled = false;
                break;
            case "bloom":
                settings.ColorPipeline.BloomEnabled = false;
                break;
            case "ssao":
                settings.ColorPipeline.SsaoEnabled = false;
                break;
            case "fog":
                settings.Fog.Mode = FogMode.Off;
                break;
            case "antialiasing":
                settings.ColorPipeline.AntiAliasing = AntiAliasingMode.None;
                break;
            case "tonemap":
                settings.ColorPipeline.Mode = ColorPipelineMode.Legacy;
                break;
            default:
                settings.ColorPipeline.Exposure = 0.5f;
                break;
        }

        settings.MarkDirty();
    }

    private sealed class Scene : IDisposable
    {
        private readonly Game _game = GpuDeviceHost.Instance.Game;
        private readonly RenderTargetPool _previousPool = RenderTargetPool.Shared;
        private readonly RenderTargetPool _pool;
        private readonly SpriteBatch _spriteBatch;
        private readonly RenderPipeline _pipeline;
        private readonly StaticMeshRendererComponent _renderer;
        private readonly StaticModelMesh _floor;
        private readonly StaticModelMesh _square;
        private readonly RenderTargetSurface _surface;

        public Scene()
        {
            GraphicsDevice device = _game.GraphicsDevice;
            _pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = _pool;

            _renderer = new StaticMeshRendererComponent(_game);
            _renderer.Initialize();
            _floor = Quad(device, 3f, new LitPbrMaterial
            {
                BaseColor = new Color(160, 160, 160), Roughness = 1f, RasterizerState = RasterizerState.CullNone,
            });
            _square = Quad(device, 0.6f, new LitPbrMaterial
            {
                BaseColor = new Color(200, 80, 40), Roughness = 1f, EmissiveColor = new Vector3(1.5f, 0.6f, 0.2f),
                RasterizerState = RasterizerState.CullNone,
            });

            _spriteBatch = new SpriteBatch(device);
            _pipeline = new RenderPipeline(device, new IViewFlushableRenderer[] { _renderer }, _spriteBatch);
            var content = _game.Content;
            _pipeline.SetTonemapEffect(content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
            _pipeline.SetBloomEffect(content.Load<Effect>(BuiltInShaderCatalog.BloomContentName));
            _pipeline.SetSsaoEffect(content.Load<Effect>(BuiltInShaderCatalog.SsaoContentName));
            _pipeline.SetFxaaEffect(content.Load<Effect>(BuiltInShaderCatalog.FxaaContentName));

            var world = new World();
            var light = new Entity { Name = "Light" };
            light.RootComponent = new LightComponent
            {
                CastShadows = true,
                LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.7f, -0.5f, 0f),
            };
            world.AddEntity(light);
            world.EnterPendingEntities();

            var settings = world.EnvironmentSettings;
            settings.Shadows.Enabled = true;
            settings.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
            settings.ColorPipeline.BloomEnabled = true;
            settings.ColorPipeline.BloomThreshold = 0.5f;
            settings.ColorPipeline.BloomIntensity = 1f;
            settings.ColorPipeline.SsaoEnabled = true;
            settings.ColorPipeline.SsaoRadius = 1.5f;
            settings.ColorPipeline.SsaoIntensity = 1f;
            settings.ColorPipeline.AntiAliasing = AntiAliasingMode.Fxaa;
            settings.Fog.Mode = FogMode.Linear;
            settings.Fog.Color = new Vector3(0.1f, 0.4f, 0.8f);
            settings.Fog.Start = 2f;
            settings.Fog.End = 12f;
            settings.MarkDirty();

            var camera = new PerspectiveCameraComponent();
            camera.SetPositionAndTarget(new Vector3(0f, 0f, 5f), Vector3.Zero);
            camera.OnScreenResized(Size, Size);
            camera.FarPlane = 100f;
            camera.NearPlane = 0.5f;

            _surface = new RenderTargetSurface(device, Size, Size, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, _pool);
            View = new RenderView(world, camera, _surface);
        }

        public RenderView View { get; }

        public Color[] Draw()
        {
            _renderer.AddMesh(_floor, Matrix.CreateTranslation(0f, 0f, -0.8f), Matrix.Identity);
            _renderer.AddMesh(_square, Matrix.Identity, Matrix.Identity);
            _pipeline.Render(new[] { View });

            _game.GraphicsDevice.SetRenderTarget(null);
            var pixels = new Color[Size * Size];
            _surface.RenderTarget.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            _game.GraphicsDevice.SetRenderTarget(null);
            // The effect is shared by every test: the fog of this scene must not stay on it.
            _game.Content.Load<Effect>(BuiltInShaderCatalog.LitPbrContentName).Parameters["FogMode"].SetValue(0f);
            _pipeline.Dispose();
            _surface.Dispose();
            _spriteBatch.Dispose();
            _floor.VertexBuffer.Dispose();
            _floor.IndexBuffer.Dispose();
            _square.VertexBuffer.Dispose();
            _square.IndexBuffer.Dispose();
            _game.Components.Remove(_renderer);
            _renderer.Dispose();
            RenderTargetPool.Shared = _previousPool;
            _pool.Dispose();
        }

        private static StaticModelMesh Quad(GraphicsDevice device, float half, MaterialBase material)
        {
            var mesh = new StaticModelMesh { Name = "Quad", Material = material };
            mesh.SetData(
                new VertexPositionNormalTexture[]
                {
                    new(new Vector3(-half, -half, 0), Vector3.UnitZ, Vector2.UnitY),
                    new(new Vector3(-half, half, 0), Vector3.UnitZ, Vector2.Zero),
                    new(new Vector3(half, half, 0), Vector3.UnitZ, Vector2.UnitX),
                    new(new Vector3(half, -half, 0), Vector3.UnitZ, Vector2.One),
                },
                [0u, 1u, 2u, 0u, 2u, 3u]);
            mesh.Initialize(device);
            return mesh;
        }
    }
}
