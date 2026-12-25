using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The families the debug tools hide (ADR-0508), through the whole pipeline: a sky, static and skinned meshes, opaque and
/// transparent, a particle and an interface. Hiding a family draws the picture of a scene that does not have it, showing it
/// again draws the first picture, and the queues do not grow while it is hidden. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class RenderDebugFamiliesGpuTests
{
    private const int Size = 64;

    [Flags]
    private enum Parts
    {
        None = 0,
        Sky = 1,
        Opaque = 2,
        Transparent = 4,
        Particles = 8,
        Interface = 16,
        All = Sky | Opaque | Transparent | Particles | Interface,
    }

    [GpuTheory]
    [InlineData("sky")]
    [InlineData("opaque")]
    [InlineData("transparent")]
    [InlineData("particles")]
    [InlineData("interface")]
    public void AHiddenFamily_DrawsAsASceneWithoutIt_AndComesBack(string family)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            var part = PartOf(family);
            Color[] everything = scene.Draw(Parts.All);

            scene.View.DebugState = Hiding(family);
            Color[] hidden = scene.Draw(Parts.All);

            scene.View.DebugState = null;
            Assert.Equal(everything, scene.Draw(Parts.All));
            Color[] without = scene.Draw(Parts.All & ~part);
            Assert.NotEqual(everything, without);
            Assert.Equal(without, hidden);
        });
    }

    [GpuFact]
    public void HiddenFamilies_LeaveNothingQueued_AfterAHundredFrames()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            Color[] empty = scene.Draw(Parts.None);

            scene.View.DebugState = new RenderDebugState { HideOpaque = true, HideTransparent = true, HideParticles = true };
            for (int frame = 0; frame < 100; frame++)
            {
                scene.Draw(Parts.Opaque | Parts.Transparent | Parts.Particles);
            }

            scene.View.DebugState = null;
            Assert.Equal(empty, scene.Draw(Parts.None));
        });
    }

    [GpuFact]
    public void AHiddenMesh_KeepsItsShadow()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(shadows: true);
            scene.Draw(Parts.Opaque);
            float[] drawn = scene.ShadowAtlas();

            scene.View.DebugState = new RenderDebugState { HideOpaque = true };
            scene.Draw(Parts.Opaque);

            Assert.Equal(drawn, scene.ShadowAtlas());
            Assert.Contains(drawn, value => value != drawn[0]);
        });
    }

    private static Parts PartOf(string family) => family switch
    {
        "sky" => Parts.Sky,
        "opaque" => Parts.Opaque,
        "transparent" => Parts.Transparent,
        "particles" => Parts.Particles,
        _ => Parts.Interface,
    };

    private static RenderDebugState Hiding(string family) => family switch
    {
        "sky" => new RenderDebugState { HideSky = true },
        "opaque" => new RenderDebugState { HideOpaque = true },
        "transparent" => new RenderDebugState { HideTransparent = true },
        "particles" => new RenderDebugState { HideParticles = true },
        _ => new RenderDebugState { HideInterface = true },
    };

    /// <summary>A white square in the corner, as a game interface.</summary>
    private sealed class CornerInterface : IUIViewRuntime
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;

        public CornerInterface(SpriteBatch spriteBatch, Texture2D pixel)
        {
            _spriteBatch = spriteBatch;
            _pixel = pixel;
        }

        public bool Visible { get; set; }
        public bool IsPointerOverUI => false;
        public bool IsPointerCaptured => false;
        public bool IsKeyboardCaptured => false;
        public UIViewInputState InputState => new(false, false, false, false);
        public bool HasModalInput => false;

        public void Draw()
        {
            if (!Visible)
            {
                return;
            }

            _spriteBatch.Begin();
            _spriteBatch.Draw(_pixel, new Rectangle(0, 0, 8, 8), Color.White);
            _spriteBatch.End();
        }

        public void Update(GameTime gameTime) { }
        public void UpdateMetrics(UIViewMetrics metrics) { }
        public void PushScreen(IUIScreen screen) { }
        public IUIScreen PopScreen() => null;
        public void RemoveScreen(IUIScreen screen) { }
        public UIViewMetrics Metrics => default;
        public void Dispose() { }
    }

    private sealed class Scene : IDisposable
    {
        private readonly Game _game = GpuDeviceHost.Instance.Game;
        private readonly RenderTargetPool _previousPool = RenderTargetPool.Shared;
        private readonly RenderTargetPool _pool;
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly RenderPipeline _pipeline;
        private readonly StaticMeshRendererComponent _static;
        private readonly SkinnedMeshRendererComponent _skinned;
        private readonly ParticleRendererComponent _particles;
        private readonly StaticModelMesh _opaque;
        private readonly StaticModelMesh _transparent;
        private readonly RiggedModel.RiggedModelMesh _skinnedQuad;
        private readonly RiggedModel _rig;
        private readonly SkinnedGpuScene.Pose _pose = new(0f);
        private readonly RenderTargetSurface _surface;
        private readonly SkyBackgroundViewPipeline _sky;
        private readonly CornerInterface _interface;

        public Scene(bool shadows = false)
        {
            GraphicsDevice device = _game.GraphicsDevice;
            _pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = _pool;

            _static = new StaticMeshRendererComponent(_game);
            _static.Initialize();
            _skinned = new SkinnedMeshRendererComponent(_game);
            _skinned.Initialize();
            _particles = new ParticleRendererComponent(_game);
            _particles.Initialize();
            if (shadows)
            {
                _static.RegisterPostShadowCallback(context => _skinned.DrawShadowCasters(in context));
            }

            _opaque = Quad(device, new UnlitTextureMaterial { Tint = Color.Lime, RasterizerState = RasterizerState.CullNone });
            _transparent = Quad(device, new UnlitTextureMaterial
            {
                Tint = Color.Red, Alpha = 0.5f, Queue = RenderQueue.Transparent, RasterizerState = RasterizerState.CullNone,
            });
            _skinnedQuad = SkinnedGpuScene.Quad(device, 0.4f);
            _rig = new RiggedModel { Meshes = [_skinnedQuad] };

            _spriteBatch = new SpriteBatch(device);
            _pixel = new Texture2D(device, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _interface = new CornerInterface(_spriteBatch, _pixel);
            _pipeline = new RenderPipeline(device, new IViewFlushableRenderer[] { _static, _skinned, _particles }, _spriteBatch);
            _sky = new SkyBackgroundViewPipeline(new SkySettings());

            var world = new World();
            if (shadows)
            {
                var light = new Entity { Name = "Light" };
                light.RootComponent = new LightComponent { CastShadows = true };
                world.AddEntity(light);
                world.EnterPendingEntities();
                world.EnvironmentSettings.Shadows.Enabled = true;
                world.EnvironmentSettings.MarkDirty();
            }

            var camera = new PerspectiveCameraComponent();
            camera.SetPositionAndTarget(new Vector3(0f, 0f, 5f), Vector3.Zero);
            camera.OnScreenResized(Size, Size);
            camera.FarPlane = 100f;
            camera.NearPlane = 0.5f;

            _surface = new RenderTargetSurface(device, Size, Size, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, _pool);
            View = new RenderView(world, camera, _surface) { UIView = _interface };
        }

        public RenderView View { get; }

        public Color[] Draw(Parts parts)
        {
            View.Pipeline = parts.HasFlag(Parts.Sky) ? _sky : null;
            _interface.Visible = parts.HasFlag(Parts.Interface);

            if (parts.HasFlag(Parts.Opaque))
            {
                _static.AddMesh(_opaque, Matrix.CreateTranslation(-1.2f, 0f, 0f), Matrix.Identity);
                Submit(new Vector3(0f, 1.2f, 0f), opacity: 1f);
            }

            if (parts.HasFlag(Parts.Transparent))
            {
                _static.AddMesh(_transparent, Matrix.CreateTranslation(1.2f, 0f, 0f), Matrix.Identity);
                Submit(new Vector3(0f, -1.2f, 0f), opacity: 0.5f, RiggedMaterialBlendMode.Alpha);
            }

            if (parts.HasFlag(Parts.Particles))
            {
                _particles.Submit(new ParticleRenderPacket
                {
                    Position = Vector3.Zero, Size = new Vector2(0.8f), Color = Color.Blue,
                    DepthTest = true, BlendMode = ParticleBlendMode.Additive,
                });
            }

            _pipeline.Render(new[] { View });

            _game.GraphicsDevice.SetRenderTarget(null);
            var pixels = new Color[Size * Size];
            _surface.RenderTarget.GetData(pixels);
            return pixels;
        }

        public float[] ShadowAtlas()
        {
            RenderTarget2D atlas = _static.ShadowResources.ShadowMapAtlas;
            Assert.NotNull(atlas);
            var data = new float[atlas.Width * atlas.Height];
            atlas.GetData(data);
            return data;
        }

        public void Dispose()
        {
            _game.GraphicsDevice.SetRenderTarget(null);
            _pipeline.Dispose();
            _sky.Dispose();
            _surface.Dispose();
            _spriteBatch.Dispose();
            _pixel.Dispose();
            _opaque.VertexBuffer.Dispose();
            _opaque.IndexBuffer.Dispose();
            _transparent.VertexBuffer.Dispose();
            _transparent.IndexBuffer.Dispose();
            _skinnedQuad.VertexBuffer.Dispose();
            _skinnedQuad.IndexBuffer.Dispose();
            _game.Components.Remove(_static);
            _game.Components.Remove(_skinned);
            _game.Components.Remove(_particles);
            _static.Dispose();
            _skinned.Dispose();
            _particles.Dispose();
            RenderTargetPool.Shared = _previousPool;
            _pool.Dispose();
        }

        private void Submit(Vector3 position, float opacity, RiggedMaterialBlendMode? blendMode = null)
            => _skinned.AddMesh(_rig, Matrix.CreateTranslation(position), _pose,
                SkinningModeSelection.LinearBlend, true, true, null, null, Vector3.One, 0f, blendMode, opacity,
                Vector3.One, 0f, SkinnedBlendLayering.AllLayers, false, MeshRenderLayer.Default, 0, SkinnedDissolve.None, 0f);

        private static StaticModelMesh Quad(GraphicsDevice device, MaterialBase material)
        {
            var mesh = new StaticModelMesh { Name = "Quad", Material = material };
            mesh.SetData(
                new VertexPositionNormalTexture[]
                {
                    new(new Vector3(-0.4f, -0.4f, 0), Vector3.UnitZ, Vector2.UnitY),
                    new(new Vector3(-0.4f, 0.4f, 0), Vector3.UnitZ, Vector2.Zero),
                    new(new Vector3(0.4f, 0.4f, 0), Vector3.UnitZ, Vector2.UnitX),
                    new(new Vector3(0.4f, -0.4f, 0), Vector3.UnitZ, Vector2.One),
                },
                [0u, 1u, 2u, 0u, 2u, 3u]);
            mesh.Initialize(device);
            return mesh;
        }
    }
}
