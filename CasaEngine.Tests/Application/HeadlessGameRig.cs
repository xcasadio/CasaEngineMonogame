using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// A game built without its constructor, so without a device nor a system window, with what the load, the update and the end of
/// its worlds need: a real <see cref="GameManager"/>, a physics component, an input router and a stand-in for the window.
/// </summary>
internal sealed class HeadlessGameRig
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    public HeadlessGameRig(GameplayExecutionPolicy? policy = null)
    {
        Game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        Set(typeof(Game), "_components", new GameComponentCollection());
        Set(typeof(Game), "_services", new GameServiceContainer());

        // Game.Update walks this private sorted list.
        var updateables = typeof(Game).GetField("_updateables", Fields)!;
        updateables.SetValue(Game, Activator.CreateInstance(updateables.FieldType, null, null, null, null, null, null));

        // Game.Window and Game.IsActive read the platform of MonoGame, which owns the system window.
        var platformField = typeof(Game).GetField("Platform", Fields)!;
        var platform = RuntimeHelpers.GetUninitializedObject(typeof(Game).Assembly.GetType("Microsoft.Xna.Framework.SdlGamePlatform", throwOnError: true)!);
        GC.SuppressFinalize(platform);
        platformField.FieldType.GetField("_window", Fields)!.SetValue(platform, Window);
        platformField.SetValue(Game, platform);

        Assets = new AssetContentManager();
        Context = new EngineRuntimeContext(new ProjectSettings(), string.Empty, _ => null);
        Set(typeof(CasaEngineGame), "<RuntimeContext>k__BackingField", Context);
        Set(typeof(CasaEngineGame), "<AssetContentManager>k__BackingField", Assets);
        Set(typeof(CasaEngineGame), "<LoadTimeDiscard>k__BackingField", new LoadTimeDiscard(() => { }));
        Set(typeof(CasaEngineGame), "<RuntimeViewBootstrapper>k__BackingField", new BootstrapperWithoutDevice());
        Set(typeof(CasaEngineGame), "_worldVirtualResolution", new WorldVirtualResolutionState());
        Set(typeof(CasaEngineGame), "_updatedViews", new List<RenderView>());
        Set(typeof(CasaEngineGame), "_updatedWorlds", new List<World>());
        Set(typeof(CasaEngineGame), "_renderScopeWorlds", new List<World>());
        Set(typeof(CasaEngineGame), "_orderedUpdateables", new List<GameComponent>());
        Set(typeof(CasaEngineGame), "_windowUIScaler", new UIScaler(new Point(1920, 1080)));
        Set(typeof(CasaEngineGame), "_displayRate", new DisplayRateController(new StandInLoop(), new FrameRateLimiter()));
        Game.ExecutionPolicy = policy ?? GameplayExecutionPolicies.Runtime;
        Manager = new GameManager(Game);
        Set(typeof(CasaEngineGame), "<GameManager>k__BackingField", Manager);
        Set(typeof(CasaEngineGame), "<PhysicsSystemComponent>k__BackingField", new PhysicsSystemComponent(Game));
        Set(typeof(CasaEngineGame), "_screenSizeWidth", Window.ClientBounds.Width);
        Set(typeof(CasaEngineGame), "_screenSizeHeight", Window.ClientBounds.Height);

        var input = (InputComponent)RuntimeHelpers.GetUninitializedObject(typeof(InputComponent));
        input.InputRouter = new InputRouter(Manager.ViewManager);
        Set(typeof(CasaEngineGame), "<InputComponent>k__BackingField", input);
    }

    public CasaEngineGame Game { get; }

    public GameManager Manager { get; }

    public AssetContentManager Assets { get; }

    public EngineRuntimeContext Context { get; }

    public StandInWindow Window { get; } = new(new Rectangle(0, 0, 640, 360));

    /// <summary>A world that is not loaded yet, with one entity per camera name.</summary>
    public static World NewWorld(string name, params string[] cameras)
    {
        var world = new World { Name = name };
        foreach (var camera in cameras)
        {
            var entity = new Entity { Name = camera, RootComponent = new PerspectiveCameraComponent { Name = camera } };
            world.AddEntity(entity);
        }

        return world;
    }

    /// <summary>One frame of the manager: what the game runs between its user interface and its components.</summary>
    public void UpdateWorld() => Manager.UpdateWorld(Time());

    /// <summary>One update of the game, as its loop runs it.</summary>
    public void Update(GameTime? time = null) => Call("Update", time ?? Time());

    /// <summary>One draw of the game. Without a render pipeline, nothing reaches a device.</summary>
    public void Draw(GameTime? time = null) => Call("Draw", time ?? Time());

    /// <summary>What MonoGame does once the exit of the game is confirmed.</summary>
    public void Close() => Call("UnloadContent");

    private void Call(string method, params object[] arguments)
        => typeof(CasaEngineGame).GetMethod(method, Fields | BindingFlags.DeclaredOnly)!
            .Invoke(Game, BindingFlags.DoNotWrapExceptions, null, arguments, null);

    /// <summary>Gives the game the components of the engine whose state a session ends with.</summary>
    public void AddServices(IAudioBackend audio)
    {
        SetComponent(new AudioSystemComponent(Game, audio));
        SetComponent(new ScreenEffectComponent(Game));
        SetComponent(new FrozenFrameComponent(Game));
        SetComponent(new ScrollingLayerComponent(Game));
        SetComponent(new CellularLayerComponent(Game));
        SetComponent(new EffectQuadComponent(Game));
        SetComponent(new ScreenFeedbackComponent(Game));
        SetComponent(new ScreenTransitionComponent(Game));
    }

    private void SetComponent(GameComponent component)
        => Set(typeof(CasaEngineGame), $"<{component.GetType().Name}>k__BackingField", component);

    public static GameTime Time() => new(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(20));

    public void Set(Type type, string field, object value)
        => (type.GetField(field, Fields) ?? throw new InvalidOperationException($"{type.Name} has no field '{field}'.")).SetValue(Game, value);

    /// <summary>The bootstrapper of the engine, which would read the graphics device of the game.</summary>
    private sealed class BootstrapperWithoutDevice : IRuntimeViewBootstrapper
    {
        public void BootstrapViews(CasaEngineGame game, World world, ViewManager viewManager)
            => DefaultRuntimeViewBootstrapper.Instance.BootstrapViews(world, viewManager, game.ScreenSizeWidth, game.ScreenSizeHeight, null);
    }

    private sealed class StandInLoop : DisplayRateController.ILoop
    {
        public bool IsFixedTimeStep { get; set; } = true;
        public TimeSpan TargetElapsedTime { get; set; } = TimeSpan.FromSeconds(1d / 60d);
        public TimeSpan MaxElapsedTime => TimeSpan.FromMilliseconds(500);
    }

    /// <summary>A window that never opens.</summary>
    internal sealed class StandInWindow : GameWindow
    {
        public StandInWindow(Rectangle bounds)
        {
            ClientBounds = bounds;
        }

        public override bool AllowUserResizing { get; set; }
        public override Rectangle ClientBounds { get; }
        public override Point Position { get; set; }
        public override DisplayOrientation CurrentOrientation => DisplayOrientation.Default;
        public override IntPtr Handle => IntPtr.Zero;
        public override string ScreenDeviceName => string.Empty;
        public override void BeginScreenDeviceChange(bool willBeFullScreen) { }
        public override void EndScreenDeviceChange(string screenDeviceName, int clientWidth, int clientHeight) { }
        protected override void SetSupportedOrientations(DisplayOrientation orientations) { }
        protected override void SetTitle(string title) { }
    }

    /// <summary>A host whose only view shows the game, as the editor does during a play session.</summary>
    internal sealed class StandInHost : IGameHost
    {
        private readonly List<string>? _log;

        public StandInHost(RenderView mainView, List<string>? log = null)
        {
            MainView = mainView;
            _log = log;
        }

        public GameWindow Window { get; } = new StandInWindow(new Rectangle(0, 0, 1600, 900));
        public bool IsActive { get; set; } = true;
        public Rectangle ScreenBounds { get; set; } = new(100, 50, 640, 360);
        public RenderView MainView { get; }
        public int ExitRequests { get; private set; }

        public void BindWorld(World world)
        {
            _log?.Add($"bind:{world.Name}");
            MainView.World = world;
            MainView.Camera = world.Entities.Select(entity => entity.GetComponent<CameraComponent>()).FirstOrDefault(camera => camera != null)
                ?? world.CreateDefaultCamera();
        }

        public void RequestExit() => ExitRequests++;
    }

    /// <summary>A view of the size of the window, not registered yet.</summary>
    public static RenderView NewView(string name)
        => new(null, null, new BackBufferSurface(new Rectangle(0, 0, 640, 360))) { Name = name };
}
