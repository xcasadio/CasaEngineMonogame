using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering.Captures;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// What a preview of the editor needs to draw images (ADR-0568): the runtime of the editor over the assets of the sample project, and its
/// views drawn by a render pipeline as the editor draws them.
/// </summary>
internal sealed class PreviewCaptureRuntime : IDisposable
{
    public const int Pixels = 64;

    private readonly RenderTargetPool _previousShared = RenderTargetPool.Shared;
    private readonly RenderTargetPool _pool;
    private readonly SpriteBatch _spriteBatch;
    private readonly Dictionary<Guid, AssetInfo> _infos;

    public PreviewCaptureRuntime()
    {
        GraphicsDevice device = Renderers.Device;
        _pool = new RenderTargetPool(device);
        RenderTargetPool.Shared = _pool;
        _spriteBatch = new SpriteBatch(device);
        Pipeline = new RenderPipeline(device, [Renderers.Static, Renderers.Skinned, Renderers.Sprites, Renderers.Particles], _spriteBatch);
        Pipeline.SetCaptureCoverageEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.CaptureCoverageContentName));

        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "CasaEngine.MonoGame.sln")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string sample = Path.Combine(root.FullName, "Projects", "SkinnedAnimationSample");
        var entries = Assert.IsType<JArray>(JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")))["asset_infos"]);
        _infos = entries.Cast<JObject>().Select(data =>
        {
            var info = new AssetInfo();
            info.Load(data);
            return info;
        }).ToDictionary(info => info.Id);
        SoldierId = _infos.Values.Single(info => info.Name == "SoldierHierarchy").Id;
        Content = new AssetContentManager { RuntimeContext = new EngineRuntimeContext(null, sample, id => _infos.GetValueOrDefault(id)) };
        Content.Initialize(device);
        AssetLoaderRegistry.RegisterLoaders(Content);

        Game = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(Game, new GameComponentCollection());
        typeof(Game).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Single(field => field.FieldType == typeof(IGraphicsDeviceService))
            .SetValue(Game, GpuDeviceHost.Instance.Game.Services.GetService(typeof(IGraphicsDeviceService)));
        typeof(CasaEngineGame).GetField("_renderPipeline", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(Game, Pipeline);
        Set(nameof(CasaEngineGame.PhysicsSystemComponent), new PhysicsSystemComponent(Game));
        Set(nameof(CasaEngineGame.AssetContentManager), Content);
        Set(nameof(CasaEngineGame.GameManager), new GameManager(null));
        foreach (IGameComponent renderer in new IGameComponent[] { Renderers.Static, Renderers.Skinned, Renderers.Sprites, Renderers.Particles, Renderers.Lines })
        {
            Game.Components.Add(renderer);
        }

        void Set(string property, object value)
            => typeof(CasaEngineGame).GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(Game, value);
    }

    public CaptureTestScene Renderers { get; } = new();

    public RenderPipeline Pipeline { get; }

    public AssetContentManager Content { get; }

    public HostedEditorGameAdapter Game { get; }

    public Guid SoldierId { get; }

    /// <summary>A soldier whose clips the preview can play.</summary>
    public Guid AnimatedSoldierId => _infos.Values.Single(info => info.Name == "AnchorPoseRig").Id;

    /// <summary>Catalogues an asset that <paramref name="create"/> makes at each load, in place of the files of its type.</summary>
    public Guid AddAsset<T>(Func<T> create) where T : class
    {
        Guid id = Guid.NewGuid();
        _infos[id] = new AssetInfo(id) { Name = $"{id:N}", FileName = $"{id:N}.asset" };
        var loaders = (Dictionary<Type, IAssetLoader>)typeof(AssetContentManager)
            .GetField("_assetLoaderByType", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Content)!;
        loaders[typeof(T)] = new Loader(create);
        return id;
    }

    /// <summary>A view of <paramref name="world"/> among those of the editor, from (0, 1, 6).</summary>
    public RenderView AddView(World world)
    {
        var camera = new PerspectiveCameraComponent { NearPlane = 0.1f, FarPlane = 100f };
        camera.SetPositionAndTarget(new Vector3(0f, 1f, 6f), new Vector3(0f, 1f, 0f));
        camera.OnScreenResized(Pixels, Pixels);
        var target = Renderers.Own(new RenderTarget2D(Renderers.Device, Pixels, Pixels, false, SurfaceFormat.Color, DepthFormat.Depth24));
        var view = new RenderView(world, camera, new Surface(target)) { IsActive = true };
        Game.GameManager.ViewManager.Add(view);
        return view;
    }

    public void Draw() => Pipeline.Render(Game.GameManager.ViewManager.Views, 0f);

    public static Color[] Read(Texture2D picture)
    {
        Assert.NotNull(picture);
        Assert.Equal(new Point(Pixels, Pixels), picture.Bounds.Size);
        var pixels = new Color[Pixels * Pixels];
        picture.GetData(0, null, pixels, 0, pixels.Length);
        return pixels;
    }

    public void Dispose()
    {
        Pipeline.Dispose();
        _spriteBatch.Dispose();
        RenderTargetPool.Shared = _previousShared;
        _pool.Dispose();
        Renderers.Dispose();
    }

    private sealed class Loader(Func<object> create) : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => create();

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class Surface(RenderTarget2D target) : IRenderSurface
    {
        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => target.Bounds;

        public RenderTarget2D RenderTarget => target;

        public void Apply(GraphicsDevice graphicsDevice) => graphicsDevice.SetRenderTarget(target);

        public void Restore(GraphicsDevice graphicsDevice) => graphicsDevice.SetRenderTarget(null);
    }
}
