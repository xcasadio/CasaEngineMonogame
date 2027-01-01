using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Rendering.Captures;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Effects;

/// <summary>
/// A world whose effects capture it (ADR-0568), stepped by a director at <see cref="Rate"/> steps per second and drawn whole, by the
/// render pipeline of the engine, at <see cref="ImagesPerStep"/> images a step. The eye is at z = 10 and looks at the origin.
/// </summary>
internal sealed class EffectCaptureScene : IDisposable
{
    public const int Rate = 15;
    public const int ImagesPerStep = 4;
    public const int Size = 64;

    private readonly RenderTargetPool _previousShared = RenderTargetPool.Shared;
    private readonly Dictionary<Guid, AssetInfo> _infos = new();
    private readonly Dictionary<Type, Dictionary<string, object>> _assets = new();
    private readonly SpriteBatch _spriteBatch;
    private readonly RenderTarget2D _target;

    /// <param name="interpolated">False gives the director no render clock: everything is drawn at its logic state.</param>
    /// <param name="stepped">False makes the effects follow the time of the world.</param>
    public EffectCaptureScene(ColorPipelineMode mode = ColorPipelineMode.Legacy, bool interpolated = true, bool stepped = true)
    {
        Scene = new CaptureTestScene();
        Pool = new RenderTargetPool(Scene.Device);
        RenderTargetPool.Shared = Pool;
        _spriteBatch = new SpriteBatch(Scene.Device);
        Pipeline = new RenderPipeline(Scene.Device, [Scene.Static, Scene.Skinned, Scene.Sprites, Scene.Particles], _spriteBatch);
        Pipeline.SetCaptureCoverageEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.CaptureCoverageContentName));
        Pipeline.SetTonemapEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
        typeof(CasaEngineGame).GetField("_renderPipeline", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(Scene.Game, Pipeline);
        Scene.Harness.Manager.RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => _infos.GetValueOrDefault(id));

        Clock = World.RuntimeSystems.CreateRenderInterpolationClock(1d / Rate);
        Clock.AdvancesWithWorld = false;
        Clock.Commit();

        // The first image comes a whole step later, where it commits again.
        Clock.Advance((ImagesPerStep - 1d) / (Rate * ImagesPerStep));
        Director = stepped ? World.RuntimeSystems.CreateCutsceneDirector(Rate) : World.RuntimeSystems.CreateCutsceneDirector();
        if (interpolated)
        {
            Director.RenderInterpolationClock = Clock;
        }

        Camera = new PerspectiveCameraComponent { NearPlane = 0.5f, FarPlane = 100f };
        Camera.SetPositionAndTarget(new Vector3(0f, 0f, 10f), Vector3.Zero);
        Camera.OnScreenResized(Size, Size);
        var environment = new WorldEnvironmentSettings();
        environment.ColorPipeline.Mode = mode;

        // A target of its own, so that the pool holds the targets of the pipeline and of the captures only.
        _target = Scene.Own(new RenderTarget2D(Scene.Device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24));
        View = new RenderView(World, Camera, new Surface(_target)) { EnvironmentOverride = environment, ClearColor = Color.Black, IsActive = true };
    }

    public CaptureTestScene Scene { get; }

    public World World => Scene.World;

    public RenderTargetPool Pool { get; }

    public RenderPipeline Pipeline { get; }

    public SceneCaptureService Service => Pipeline.SceneCaptures;

    public RenderInterpolationClock Clock { get; }

    public CutsceneDirector Director { get; }

    public PerspectiveCameraComponent Camera { get; }

    public RenderView View { get; }

    public static void Run(Action<EffectCaptureScene> test, ColorPipelineMode mode = ColorPipelineMode.Legacy, bool interpolated = true, bool stepped = true)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new EffectCaptureScene(mode, interpolated, stepped);
            test(scene);
        });

    /// <summary>A flat square that faces the eye.</summary>
    public Entity AddQuad(string name, Color color, Vector3 position, float side = 2f, Entity parent = null)
        => AddQuad(name, new UnlitTextureMaterial { Tint = color, RasterizerState = RasterizerState.CullNone }, position, side, parent);

    public Entity AddQuad(string name, MaterialBase material, Vector3 position, float side = 2f, Entity parent = null)
    {
        var entity = new Entity { Name = name, RootComponent = new StaticModelSubMeshComponent { ModelMesh = Scene.Quad(side, material) } };
        entity.RootComponent.LocalPosition = position;
        if (parent == null)
        {
            World.AddRuntimeEntityImmediate(entity);
        }
        else
        {
            parent.AddChild(entity);
        }

        return entity;
    }

    public void MoveTo(Entity entity, Vector3 position)
    {
        entity.RootComponent.LocalPosition = position;
        World.RefreshSpatialBounds(entity);
    }

    /// <summary>A model an element can play: a square that faces the eye, whose texture coordinates cover it.</summary>
    public Guid AddPanel(float side = 2f, SamplerState sampler = null)
        => AddModel(Scene.Quad(side, new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, SamplerState = sampler ?? SamplerState.PointClamp }));

    /// <summary>
    /// A model an element can play: the part from <paramref name="left"/> to <paramref name="right"/>, in fractions, of a square that faces
    /// the eye, whose texture coordinates cover the whole square. Two parts share their vertices where they meet.
    /// </summary>
    public Guid AddPart(float side, float left, float right)
    {
        var mesh = new StaticModelMesh
        {
            Name = "Part",
            Material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, SamplerState = SamplerState.PointClamp },
        };
        mesh.SetData([Vertex(left, 1f), Vertex(left, 0f), Vertex(right, 0f), Vertex(right, 1f)], [0u, 1u, 2u, 0u, 2u, 3u]);
        mesh.Initialize(Scene.Device);
        Scene.Own(mesh.VertexBuffer);
        Scene.Own(mesh.IndexBuffer);
        return AddModel(mesh);

        VertexPositionNormalTexture Vertex(float u, float v)
            => new(new Vector3((u - 0.5f) * side, (0.5f - v) * side, 0f), Vector3.UnitZ, new Vector2(u, v));
    }

    public Guid AddModel(StaticModelMesh mesh)
    {
        var model = new StaticModel { Name = "Panel", RootNode = new StaticModelNode { Name = "Root", MeshIndex = 0 } };
        model.Meshes.Add(mesh);
        typeof(StaticModel).GetField("_isInitialized", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, true);
        return AddAsset(model);
    }

    public Guid AddAsset<T>(T asset) where T : class
    {
        Guid id = Guid.NewGuid();
        string fileName = $"{id:N}.asset";
        _infos[id] = new AssetInfo(id) { Name = fileName, FileName = fileName };
        if (!_assets.TryGetValue(typeof(T), out Dictionary<string, object> map))
        {
            map = new Dictionary<string, object>();
            _assets[typeof(T)] = map;
            Scene.Harness.Manager.RegisterAssetLoader(typeof(T), new MapLoader(map));
        }

        map[fileName] = asset;
        return id;
    }

    /// <summary>An image of a square of <paramref name="side"/> metres around <paramref name="target"/>, as the eye of the scene sees it from in front.</summary>
    public static VisualEffectCapture Capture(string name, string target, float side = 2f, int startStep = 0, int pixels = 32)
    {
        var capture = new VisualEffectCapture
        {
            Name = name,
            StartSeconds = startStep / (double)Rate,
            PixelWidth = pixels,
            PixelHeight = pixels,
            Camera =
            {
                Anchor = new EffectAnchorData { Target = target, Offset = new Vector3(0f, 0f, 5f) },
                Width = side,
                Height = side,
                Near = 0.1f,
                Far = 20f,
            },
        };
        capture.Targets.Add(target);
        return capture;
    }

    /// <summary>A mesh that shows the image <paramref name="capture"/>, from a step to another.</summary>
    public static VisualEffectMeshElement Panel(Guid model, string capture, Vector3 position, int startStep = 0, int? endStep = null) => new()
    {
        ModelAssetId = model,
        TextureCapture = capture,
        StartSeconds = startStep / (double)Rate,
        EndSeconds = endStep / (double)Rate,
        Anchor = new EffectAnchorData { Position = position },
    };

    /// <summary>An image of <paramref name="side"/> metres around <paramref name="target"/>, on no background, by the camera of the view.</summary>
    public static VisualEffectCapture ViewCapture(string name, string target, float side, int startStep = 0, int pixels = 32)
    {
        var capture = new VisualEffectCapture
        {
            Name = name,
            StartSeconds = startStep / (double)Rate,
            PixelWidth = pixels,
            PixelHeight = pixels,
            Transparent = true,
            Camera =
            {
                Type = VisualEffectCaptureCameraType.View,
                Anchor = new EffectAnchorData { Target = target },
                Width = side,
                Height = side,
            },
        };
        capture.Targets.Add(target);
        return capture;
    }

    /// <summary>A mesh on the frame of the image <paramref name="capture"/>, that shows it.</summary>
    public static VisualEffectMeshElement FramePanel(Guid model, string capture, int startStep = 0) => new()
    {
        ModelAssetId = model,
        TextureCapture = capture,
        StartSeconds = startStep / (double)Rate,
        Anchor = new EffectAnchorData { Capture = capture },
    };

    public static VisualEffectAsset Effect(int steps, VisualEffectCapture[] captures, params VisualEffectElement[] elements)
    {
        var effect = new VisualEffectAsset { Name = "Effect", DurationSeconds = steps / (double)Rate };
        effect.Captures.AddRange(captures);
        effect.Elements.AddRange(elements);
        return effect;
    }

    public VisualEffectRuntime Play(VisualEffectAsset effect, IReadOnlyDictionary<string, Entity> roles = null)
    {
        int id = Director.PlayEffect(effect, roles: roles);
        Assert.True(id > 0, Director.LastEffectFailure);
        return Director.FindEffect(id);
    }

    public void Step()
    {
        Director.Step();
        Clock.Commit();
    }

    /// <summary>The next image: a step of the director before the first one of each step.</summary>
    public Color[] NextImage(bool steps)
    {
        Clock.Advance(1d / (Rate * ImagesPerStep));
        if (steps)
        {
            Step();
        }

        return Render();
    }

    /// <summary>
    /// The image <paramref name="index"/> since an effect was played between two steps: the first one commits its step 0, and each
    /// <see cref="ImagesPerStep"/> images show one step. On a render clock they show the step before the last one.
    /// </summary>
    public Color[] Image(int index)
    {
        if (index > 0)
        {
            return NextImage(steps: index % ImagesPerStep == 0);
        }

        Clock.Advance(1d / (Rate * ImagesPerStep));
        Clock.Commit();
        return Render();
    }

    public Color[] Render()
    {
        Draw(View);
        return Read(View);
    }

    public Color[] Read(RenderView view) => Scene.Read(view.Surface.RenderTarget);

    /// <summary>Another view of the world, through <paramref name="camera"/>, on a target of its own.</summary>
    public RenderView AddView(CameraComponent camera)
    {
        camera.OnScreenResized(Size, Size);
        var target = Scene.Own(new RenderTarget2D(Scene.Device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24));
        return new RenderView(World, camera, new Surface(target)) { EnvironmentOverride = View.EnvironmentOverride, ClearColor = Color.Black };
    }

    /// <summary>The view is drawn into a target of this size from now on, as after a resize of the window.</summary>
    public void Resize(int width, int height)
    {
        Camera.OnScreenResized(width, height);
        View.Surface = new Surface(Scene.Own(new RenderTarget2D(Scene.Device, width, height, false, SurfaceFormat.Color, DepthFormat.Depth24)));
    }

    public void Draw(params RenderView[] views) => Draw(0f, views);

    public void Draw(float seconds, params RenderView[] views)
    {
        Clock.OpenRenderScope();
        try
        {
            Pipeline.Render(views, seconds);
        }
        finally
        {
            Clock.CloseRenderScope();
        }
    }

    /// <summary>The pixel where the view shows the point <paramref name="world"/>.</summary>
    public Color At(Color[] pixels, Vector3 world) => At(pixels, world, View);

    public static Color At(Color[] pixels, Vector3 world, RenderView view)
    {
        Vector4 clip = Vector4.Transform(new Vector4(world, 1f), view.Camera.ViewMatrix * view.Camera.ProjectionMatrix);
        int x = (int)MathF.Floor((clip.X / clip.W + 1f) * 0.5f * Size);
        int y = (int)MathF.Floor((1f - clip.Y / clip.W) * 0.5f * Size);
        return pixels[y * Size + x];
    }

    public void Dispose()
    {
        World.RuntimeSystems.Clear();
        Pipeline.Dispose();
        _spriteBatch.Dispose();
        RenderTargetPool.Shared = _previousShared;
        Pool.Dispose();
        Scene.Dispose();
    }

    /// <summary>The warnings and errors written while <paramref name="action"/> runs.</summary>
    public static List<string> Messages(Action action)
    {
        var log = new MessageLogger();
        Logs.AddLogger(log);
        try
        {
            action();
        }
        finally
        {
            Logs.RemoveLogger(log);
        }

        return log.Messages;
    }

    private sealed class MessageLogger : ILogger
    {
        public List<string> Messages { get; } = [];

        public void Close()
        {
        }

        public void WriteTrace(string message)
        {
        }

        public void WriteDebug(string message)
        {
        }

        public void WriteInfo(string message)
        {
        }

        public void WriteWarning(string message) => Messages.Add(message);

        public void WriteError(string message) => Messages.Add(message);
    }

    private sealed class Surface(RenderTarget2D target) : IRenderSurface
    {
        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => target.Bounds;

        public RenderTarget2D RenderTarget => target;

        public void Apply(GraphicsDevice graphicsDevice) => graphicsDevice.SetRenderTarget(target);

        public void Restore(GraphicsDevice graphicsDevice) => graphicsDevice.SetRenderTarget(null);
    }

    private sealed class MapLoader(Dictionary<string, object> map) : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => map[Path.GetFileName(fileName)];

        public bool IsFileSupported(string fileName) => true;
    }
}
