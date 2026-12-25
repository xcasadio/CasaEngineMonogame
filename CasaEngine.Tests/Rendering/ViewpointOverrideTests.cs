using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using XnaTextureCube = Microsoft.Xna.Framework.Graphics.TextureCube;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// A view drawn from another viewpoint than its camera: only the drawn picture moves, the camera the game reads does not.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ViewpointOverrideTests
{
    private static readonly Vector3 GameEye = new(0f, 0f, 10f);
    private static readonly Vector3 FreeEye = new(4f, 0f, 10f);

    private static Matrix FreeView => Matrix.CreateLookAt(FreeEye, new Vector3(4f, 0f, 0f), Vector3.Up);

    private static PerspectiveCameraComponent CreateCamera()
    {
        var camera = new PerspectiveCameraComponent { LocalPosition = GameEye };
        _ = new Entity { RootComponent = camera };
        camera.NearPlane = 1f;
        camera.FarPlane = 1000f;
        camera.OnScreenResized(64, 64);
        return camera;
    }

    [Fact]
    public void TheFrame_TakesTheViewAndTheEyeOfTheOverride_AndKeepsTheProjectionAndTheCameraOfTheGame()
    {
        var camera = CreateCamera();
        var game = RenderFrameFactory.From(camera, new Rectangle(0, 0, 64, 64));

        var frame = new ViewpointOverride(FreeView, FreeEye).ApplyTo(in game);

        Assert.Equal(FreeView, frame.View);
        Assert.Equal(FreeEye, frame.CameraPosition);
        Assert.Equal(game.Projection, frame.Projection);
        Assert.Equal(FreeView * game.Projection, frame.ViewProjection);
        // The camera occluders give way as they would for the player (they read these).
        Assert.Same(camera, frame.Camera);
        Assert.Equal(game.UnshakenView, frame.UnshakenView);
        Assert.Equal(game.UnshakenCameraPosition, frame.UnshakenCameraPosition);
    }

    [Fact]
    public void TheEyeOfTheDrawnPicture_IsTheOneOfTheOverride_WhileItIsSet()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var view = new RenderView(world, CreateCamera(), null);
        Assert.Equal(GameEye, view.RenderEye);

        view.ViewpointOverride = new ViewpointOverride(FreeView, FreeEye);
        Assert.Equal(FreeEye, view.RenderEye);
        Assert.Equal(GameEye, view.Camera.EyePosition);

        view.ViewpointOverride = null;
        Assert.Equal(GameEye, view.RenderEye);
    }

    [GpuFact]
    public void TheReflectionProbes_AreChosenFromTheEyeOfTheOverride()
    {
        Guid gameProbe = Guid.Empty;
        Guid freeProbe = Guid.Empty;
        Guid nearGame = Guid.NewGuid();
        Guid nearFree = Guid.NewGuid();

        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var cube = new XnaTextureCube(GpuDeviceHost.Instance.GraphicsDevice, 1, false, SurfaceFormat.Color);
            var world = EntityLeavesWorldDetachTests.CreateWorld();
            world.ReflectionProbes.Add(Probe(nearGame, GameEye, cube));
            world.ReflectionProbes.Add(Probe(nearFree, FreeEye, cube));
            var view = new RenderView(world, CreateCamera(), null);

            gameProbe = ReflectionProbeResolver.Resolve(view).PrimaryProbeId;
            view.ViewpointOverride = new ViewpointOverride(FreeView, FreeEye);
            freeProbe = ReflectionProbeResolver.Resolve(view).PrimaryProbeId;
        });

        Assert.Equal(nearGame, gameProbe);
        Assert.Equal(nearFree, freeProbe);
    }

    private static ReflectionProbe Probe(Guid id, Vector3 position, XnaTextureCube cube) => new()
    {
        Id = id,
        Position = position,
        InfluenceRadius = 2f,
        BlendDistance = 1f,
        SpecularCubemap = cube,
    };

    [GpuFact]
    public void TheLightsOfAView_AreRankedFromTheEyeOfTheOverride()
    {
        var first = Vector3.Zero;

        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();
            for (int i = 0; i < LightingContext.MaxPointLights; i++)
            {
                scope.World.AddEntity(CreatePointLight(GameEye));
            }

            scope.World.AddEntity(CreatePointLight(FreeEye));
            scope.World.Update(1f / 60f);
            scope.View.ViewpointOverride = new ViewpointOverride(FreeView, FreeEye);

            scope.Pipeline.Render(new[] { scope.View });

            first = scope.View.Lighting.PointLights[0].Position;
        });

        Assert.Equal(FreeEye, first);
    }

    [GpuFact]
    public void TheImageMovesWithTheOverride_AndComesBackToThePixelOnceItIsRemoved()
    {
        Color[] game = null;
        Color[] free = null;
        Color[] back = null;

        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new PipelineScope();

            game = scope.RenderPixels();
            scope.View.ViewpointOverride = new ViewpointOverride(FreeView, FreeEye);
            free = scope.RenderPixels();
            scope.View.ViewpointOverride = null;
            back = scope.RenderPixels();
        });

        Assert.Contains(Color.Lime, game);
        Assert.NotEqual(game, free);
        Assert.Equal(game, back);
    }

    private static Entity CreatePointLight(Vector3 position) => new()
    {
        RootComponent = new LightComponent { Type = LightType.Point, Range = 100f, LocalPosition = position },
    };

    /// <summary>Draws one triangle at the origin of the world with the matrices of the frame.</summary>
    private sealed class TriangleRenderer : IViewFlushableRenderer, IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly BasicEffect _effect;
        private readonly VertexPositionColor[] _vertices =
        {
            new(new Vector3(-1f, -1f, 0f), Color.Lime),
            new(new Vector3(0f, 1f, 0f), Color.Lime),
            new(new Vector3(1f, -1f, 0f), Color.Lime),
        };

        public TriangleRenderer(GraphicsDevice device)
        {
            _device = device;
            _effect = new BasicEffect(device) { VertexColorEnabled = true };
        }

        public void Flush(in RenderFrame frame, RenderStats stats = null)
        {
            _device.RasterizerState = RasterizerState.CullNone;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.BlendState = BlendState.Opaque;
            _effect.View = frame.View;
            _effect.Projection = frame.Projection;
            _effect.CurrentTechnique.Passes[0].Apply();
            _device.DrawUserPrimitives(PrimitiveType.TriangleList, _vertices, 0, 1);
        }

        public void Dispose() => _effect.Dispose();
    }

    private sealed class PipelineScope : IDisposable
    {
        private const int Size = 64;
        private readonly RenderTargetPool _previousShared = RenderTargetPool.Shared;
        private readonly RenderTargetPool _pool;
        private readonly SpriteBatch _spriteBatch;
        private readonly TriangleRenderer _renderer;
        private readonly RenderTargetSurface _surface;

        public PipelineScope()
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            _pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = _pool;
            _spriteBatch = new SpriteBatch(device);
            _renderer = new TriangleRenderer(device);
            Pipeline = new RenderPipeline(device, new IViewFlushableRenderer[] { _renderer }, _spriteBatch);
            Pipeline.SetTonemapEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(
                CasaEngine.Framework.Rendering.Shaders.BuiltInShaderCatalog.TonemapContentName));
            _surface = new RenderTargetSurface(device, Size, Size, SurfaceFormat.Color, DepthFormat.Depth24, _pool);
            World = EntityLeavesWorldDetachTests.CreateWorld();
            View = new RenderView(World, CreateCamera(), _surface) { ClearColor = Color.Black };
        }

        public CasaEngine.Framework.Scene.World.World World { get; }

        public RenderPipeline Pipeline { get; }

        public RenderView View { get; }

        public Color[] RenderPixels()
        {
            Pipeline.Render(new[] { View });
            var pixels = new Color[Size * Size];
            _surface.RenderTarget.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            _surface.Dispose();
            Pipeline.Dispose();
            _renderer.Dispose();
            _spriteBatch.Dispose();
            _pool.Dispose();
            RenderTargetPool.Shared = _previousShared;
        }
    }
}
