#nullable enable

using System.Reflection;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Input;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0293: a world sleeps while another plays, then is resumed. The sleeping state is public; <c>ResumeWorld</c> is deferred to
/// the next update, the last request wins, the resume applies the resolution, wakes the world, tells it the window size, remakes
/// the views through the bootstrapper and raises <c>WorldResumed</c>, without <c>LoadContent</c> or <c>BeginPlay</c>. The steps
/// that need a running game are the parameters of <see cref="GameManager.ApplyWorldResume"/>, as the game of these tests never ran.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class GameManagerResumeWorldTests
{
    private static readonly VirtualResolutionSettings Native320x240 = new() { Width = 320, Height = 240 };

    // ---- helpers ----

    /// <summary>A scene component that writes the callbacks it receives in a shared log.</summary>
    private sealed class Probe : TransformComponent
    {
        private readonly List<string> _log;

        public Probe(List<string> log, string name)
        {
            _log = log;
            Name = name;
        }

        public int Detached { get; private set; }

        protected override void OnEnable()
        {
            _log.Add($"{Name}:enable");
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            _log.Add($"{Name}:disable");
            base.OnDisable();
        }

        public override void OnScreenResized(int width, int height)
        {
            _log.Add($"{Name}:resized:{width}x{height}");
            base.OnScreenResized(width, height);
        }

        public override void Detach()
        {
            Detached++;
            base.Detach();
        }
    }

    /// <summary>A component that runs a delegate in the update of its world, and counts its updates.</summary>
    private sealed class Hook : EntityComponent
    {
        public Action? OnUpdate { get; set; }

        public int Updates { get; private set; }

        public override void Update(float elapsedTime)
        {
            Updates++;
            OnUpdate?.Invoke();
            base.Update(elapsedTime);
        }

        public override EntityComponent Clone() => new Hook();
    }

    private static World NewWorld(string name)
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        world.Name = name;
        // A game that never ran has no window: under the editor policy its screen size reads the size the host gave, which the
        // cameras need when they enter the world.
        typeof(CasaEngineGame).GetField("_screenSizeWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(world.Game, 800);
        typeof(CasaEngineGame).GetField("_screenSizeHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(world.Game, 600);
        return world;
    }

    private static void WithEditorPolicy(World world, Action action)
    {
        var previous = world.Game.ExecutionPolicy;
        world.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        try
        {
            action();
        }
        finally
        {
            world.Game.ExecutionPolicy = previous;
        }
    }

    private static Entity Enter(World world, Entity entity)
    {
        WithEditorPolicy(
            world,
            () => EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity }));
        return entity;
    }

    private static PerspectiveCameraComponent AddCamera(World world, string name)
    {
        var camera = new PerspectiveCameraComponent { Name = name };
        Enter(world, new Entity { Name = name, RootComponent = camera });
        return camera;
    }

    private static Probe AddProbe(World world, List<string> log, string name)
    {
        var probe = new Probe(log, name);
        Enter(world, new Entity { Name = name, RootComponent = probe });
        return probe;
    }

    private static RenderView AddView(GameManager manager, World world, CameraComponent camera, string name)
    {
        var id = manager.ViewManager.CreateView(new ViewDefinition
        {
            World = world,
            Camera = camera,
            Surface = new BackBufferSurface(new Rectangle(0, 0, 640, 360)),
            Name = name,
        });
        Assert.True(manager.ViewManager.TryGetView(id, out var view));
        return view;
    }

    /// <summary>
    /// The resume with the services of a game given by hand: the default bootstrapper with the window size and the virtual
    /// resolution of the call, and every step written in <paramref name="log"/>.
    /// </summary>
    private static void Resume(
        GameManager manager,
        World world,
        List<string> log,
        GameplayExecutionPolicy? policy = null,
        VirtualResolutionSettings? virtualResolution = null,
        int width = 1280,
        int height = 720)
    {
        manager.ViewManager.ViewRemoved += view => log.Add($"viewRemoved:{view.Name}");
        manager.ApplyWorldResume(
            world,
            policy ?? GameplayExecutionPolicies.Runtime,
            resumed => log.Add($"virtualResolution:{resumed.Name}"),
            width,
            height,
            (resumed, views) =>
            {
                log.Add($"bootstrap:{resumed.Name}:asleep={resumed.IsAsleep}");
                WithEditorPolicy(
                    resumed,
                    () => DefaultRuntimeViewBootstrapper.Instance.BootstrapViews(resumed, views, width, height, virtualResolution));
            },
            () => log.Add("sync"));
    }

    private static bool IsNewWorldPending(GameManager manager)
        => (bool)typeof(GameManager).GetField("_isNewWorld", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(manager)!;

    /// <summary>A world A that slept, and a world B that is the current world, with a view of its camera.</summary>
    private sealed class Scenario
    {
        public Scenario()
        {
            Manager = new GameManager(null);
            A = NewWorld("A");
            B = NewWorld("B");
            BCamera = AddCamera(B, "BCamera");
            Manager.RestoreWorld(B);
            BView = AddView(Manager, B, BCamera, "B view");
        }

        public GameManager Manager { get; }

        public World A { get; }

        public World B { get; }

        public PerspectiveCameraComponent BCamera { get; }

        public RenderView BView { get; }
    }

    // ---- public sleeping state (D2) ----

    [Fact]
    public void SleepWakeAndIsAsleep_ArePublic()
    {
        Assert.True(typeof(World).GetMethod(nameof(World.Sleep), Type.EmptyTypes)!.IsPublic);
        Assert.True(typeof(World).GetMethod(nameof(World.Wake), Type.EmptyTypes)!.IsPublic);
        Assert.True(typeof(World).GetProperty(nameof(World.IsAsleep))!.GetMethod!.IsPublic);
    }

    [Fact]
    public void SleepThenWake_KeepsTheEntitiesAndTheirFlags()
    {
        var log = new List<string>();
        var world = NewWorld("A");
        var active = AddProbe(world, log, "Active");
        var disabled = AddProbe(world, log, "Disabled");
        disabled.Owner!.IsEnabled = false;
        var entitiesBefore = world.Entities.ToList();
        log.Clear();

        world.Sleep();

        Assert.True(world.IsAsleep);
        Assert.False(active.IsActiveInWorld);
        Assert.Equal(["Active:disable"], log);

        world.Wake();

        Assert.False(world.IsAsleep);
        Assert.True(active.IsActiveInWorld);
        Assert.False(disabled.IsActiveInWorld);
        Assert.False(disabled.Owner!.IsEnabled);
        Assert.Equal(entitiesBefore, world.Entities.ToList());
        Assert.Equal(["Active:disable", "Active:enable"], log);
        Assert.Equal(0, active.Detached);
    }

    // ---- ResumeWorld is deferred, the last request wins (D3) ----

    [Fact]
    public void ResumeWorld_OnlyNotesTheWorld_AndTheCurrentWorldDoesNotChange()
    {
        var scenario = new Scenario();
        scenario.A.Sleep();

        scenario.Manager.ResumeWorld(scenario.A);

        Assert.Same(scenario.B, scenario.Manager.CurrentWorld);
        Assert.Same(scenario.A, scenario.Manager.PendingWorldToResume);
        Assert.True(scenario.Manager.HasPendingWorldLoad);
        Assert.True(scenario.A.IsAsleep);
    }

    [Fact]
    public void ResumeWorld_WithNull_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new GameManager(null).ResumeWorld(null!));
    }

    [Fact]
    public void ResumeWorld_CancelsAPendingLoadByName()
    {
        var scenario = new Scenario();
        scenario.Manager.SetWorldToLoad(@"Maps\Somewhere\Somewhere.world");

        scenario.Manager.ResumeWorld(scenario.A);

        Assert.Null(scenario.Manager.PendingWorldToLoad);
        Assert.Same(scenario.A, scenario.Manager.PendingWorldToResume);
    }

    [Fact]
    public void ResumeWorld_CancelsAPendingLoadOfAWorld_WhichIsNeitherLoadedNorCleared()
    {
        var scenario = new Scenario();
        var log = new List<string>();
        var notLoaded = NewWorld("NotLoaded");
        var probe = AddProbe(notLoaded, log, "Held");
        scenario.Manager.SetWorldToLoad(notLoaded);
        Assert.True(IsNewWorldPending(scenario.Manager));

        scenario.Manager.ResumeWorld(scenario.A);

        Assert.False(IsNewWorldPending(scenario.Manager));
        Assert.Single(notLoaded.Entities);
        Assert.Equal(0, probe.Detached);
        Assert.True(probe.IsActiveInWorld);
    }

    [Fact]
    public void ResumeWorldThenSetWorldToLoadByName_TheLoadWins()
    {
        var scenario = new Scenario();
        scenario.Manager.ResumeWorld(scenario.A);

        scenario.Manager.SetWorldToLoad(@"Maps\Somewhere\Somewhere.world");

        Assert.Null(scenario.Manager.PendingWorldToResume);
        Assert.Equal(@"Maps\Somewhere\Somewhere.world", scenario.Manager.PendingWorldToLoad);
    }

    [Fact]
    public void ResumeWorldThenSetWorldToLoadOfAWorld_TheLoadWins()
    {
        var scenario = new Scenario();
        var other = NewWorld("Other");
        scenario.Manager.ResumeWorld(scenario.A);

        scenario.Manager.SetWorldToLoad(other);

        Assert.Null(scenario.Manager.PendingWorldToResume);
        Assert.Same(other, scenario.Manager.CurrentWorld);
        Assert.True(IsNewWorldPending(scenario.Manager));
    }

    [Fact]
    public void ResumeWorldThenRestoreWorld_LeavesNoStaleResume()
    {
        var scenario = new Scenario();
        scenario.Manager.ResumeWorld(scenario.A);

        scenario.Manager.RestoreWorld(scenario.B);

        Assert.Null(scenario.Manager.PendingWorldToResume);
        Assert.False(scenario.Manager.HasPendingWorldLoad);
    }

    [Fact]
    public void ResumeWorldCalledByTheUpdateOfTheCurrentWorld_DoesNotThrow_AndResumesAtTheNextUpdate()
    {
        var assets = NewAssets();
        var released = assets.Acquire<Disposable>(UnheldId);
        var unheldAsset = released.Asset;
        released.Dispose();

        var manager = new GameManager(null, assets);
        var a = NewWorld("A");
        var b = NewWorld("B");
        var hook = new Hook();
        Enter(b, new Entity { Name = "Script", RootComponent = new Probe([], "Script") }).AddComponent(hook);
        hook.OnUpdate = () => manager.ResumeWorld(a);
        manager.RestoreWorld(b);

        var exception = Record.Exception(() => manager.UpdateWorld(new GameTime()));

        Assert.Null(exception);
        Assert.Equal(1, hook.Updates);
        Assert.Same(b, manager.CurrentWorld);
        Assert.Same(a, manager.PendingWorldToResume);
        Assert.False(unheldAsset.IsDisposed);

        // The next update starts the world change: the unreferenced assets are freed first (ADR-0036). The manager has no game
        // here, so the steps that need one stop with a message, after the collection.
        var next = Assert.Throws<InvalidOperationException>(() => manager.UpdateWorld(new GameTime()));

        Assert.Contains("running game", next.Message);
        Assert.True(unheldAsset.IsDisposed);
        Assert.Null(manager.PendingWorldToResume);
        Assert.Equal(1, hook.Updates);
    }

    // ---- what the resume does (D3, D7) ----

    [Fact]
    public void Resume_AppliesTheResolution_WakesTheWorld_TellsTheSize_AndRemakesTheViews_InThatOrder()
    {
        var scenario = new Scenario();
        var log = new List<string>();
        var camera = AddCamera(scenario.A, "ACamera");
        AddProbe(scenario.A, log, "Hero");
        scenario.A.Sleep();
        log.Clear();

        scenario.Manager.ResumeWorld(scenario.A);
        Resume(scenario.Manager, scenario.A, log);

        Assert.Same(scenario.A, scenario.Manager.CurrentWorld);
        Assert.Equal(
            [
                "virtualResolution:A",
                "Hero:enable",
                "Hero:resized:1280x720",
                "viewRemoved:B view",
                "bootstrap:A:asleep=False",
                "sync",
            ],
            log);
        var view = Assert.Single(scenario.Manager.ViewManager.Views);
        Assert.Same(scenario.A, view.World);
        Assert.Same(camera, view.Camera);
        Assert.False(scenario.A.IsAsleep);
    }

    /// <summary>ADR-0400: the player of the world that is replaced no longer says when the input is closed.</summary>
    [Fact]
    public void Resume_GivesTheInputBackToThePlayersOfTheWorld()
    {
        var scenario = new Scenario();
        AddCamera(scenario.A, "ACamera");
        var rig = new InputSequenceRig(60);
        var playerOfA = rig.Input;
        scenario.A.CreateLocalPlayerController(PlayerIndex.One, new Entity(), null).Input = playerOfA;
        scenario.A.Sleep();
        rig.CreateFacade(0);
        rig.Controllers[0].IsInputEnable = false;
        rig.Step();

        Resume(scenario.Manager, scenario.A, []);
        rig.Step();
        rig.Hold(InputSequenceRig.Attack, 1d / 60d);

        Assert.True(playerOfA.TryConsumeAction("Attack", 0f));
    }

    [Fact]
    public void Resume_OfAWorldThatIsAwake_DoesNotWakeItAgain()
    {
        var scenario = new Scenario();
        var log = new List<string>();
        AddCamera(scenario.A, "ACamera");
        AddProbe(scenario.A, log, "Hero");
        log.Clear();

        Resume(scenario.Manager, scenario.A, log);

        Assert.DoesNotContain("Hero:enable", log);
        Assert.Contains("bootstrap:A:asleep=False", log);
    }

    [Fact]
    public void Resume_RaisesWorldResumedOnceAndWorldChanged_NotWorldLoaded_AndDoesNotLoadOrBeginPlay()
    {
        var scenario = new Scenario();
        AddCamera(scenario.A, "ACamera");
        var hero = AddProbe(scenario.A, [], "Hero");
        var gameBeforeResume = scenario.A.Game;
        scenario.A.Sleep();
        var resumed = 0;
        var changed = 0;
        var loaded = 0;
        scenario.Manager.WorldResumed += (_, _) => resumed++;
        scenario.Manager.WorldChanged += (_, _) => changed++;
        scenario.Manager.WorldLoaded += (_, _) => loaded++;

        // LoadContent needs a physics service this game does not have: it would throw.
        var exception = Record.Exception(() => Resume(scenario.Manager, scenario.A, []));

        Assert.Null(exception);
        Assert.Equal(1, resumed);
        Assert.Equal(1, changed);
        Assert.Equal(0, loaded);
        Assert.False(scenario.A.HasBegunPlay);
        Assert.False(hero.Owner!.HasBegunPlay);
        Assert.Same(gameBeforeResume, scenario.A.Game);
    }

    [Fact]
    public void Resume_DoesNotClearTheReplacedWorld()
    {
        var scenario = new Scenario();
        var bProbe = AddProbe(scenario.B, [], "BProbe");
        AddCamera(scenario.A, "ACamera");
        scenario.A.Sleep();
        var bEntities = scenario.B.Entities.ToList();

        Resume(scenario.Manager, scenario.A, []);

        Assert.Equal(bEntities, scenario.B.Entities.ToList());
        Assert.Equal(0, bProbe.Detached);
        Assert.True(bProbe.IsActiveInWorld);
    }

    [Fact]
    public void Resume_OfAWorldWithAVirtualResolution_FramesTheCameraOfTheView_AndNotTheWindow()
    {
        var scenario = new Scenario();
        var camera = AddCamera(scenario.A, "ACamera");
        scenario.A.Sleep();

        Resume(scenario.Manager, scenario.A, [], virtualResolution: Native320x240, width: 1280, height: 720);

        // The resize of the world gave the camera the window (1280 x 720); the framing of the bootstrapper comes after it:
        // factor 3, 960 x 720.
        var view = Assert.Single(scenario.Manager.ViewManager.Views);
        var surface = Assert.IsType<BackBufferSurface>(view.Surface);
        Assert.Equal(new Rectangle(160, 0, 960, 720), surface.ViewportRect);
        Assert.Equal(960, camera.Viewport.Width);
        Assert.Equal(720, camera.Viewport.Height);
    }

    [Fact]
    public void Resume_WithoutAVirtualResolution_GivesTheCameraTheCurrentWindow()
    {
        var scenario = new Scenario();
        var camera = AddCamera(scenario.A, "ACamera");
        scenario.A.Sleep();

        Resume(scenario.Manager, scenario.A, [], width: 1280, height: 720);

        Assert.Equal(1280, camera.Viewport.Width);
        Assert.Equal(720, camera.Viewport.Height);
    }

    [Fact]
    public void Resume_UnderExternalViewManagement_NeitherClearsNorRemakesTheViews()
    {
        var scenario = new Scenario();
        var log = new List<string>();
        AddCamera(scenario.A, "ACamera");
        scenario.A.Sleep();

        Resume(scenario.Manager, scenario.A, log, GameplayExecutionPolicies.EditorPreview);

        Assert.Same(scenario.BView, Assert.Single(scenario.Manager.ViewManager.Views));
        Assert.DoesNotContain(log, entry => entry.StartsWith("bootstrap", StringComparison.Ordinal));
        Assert.DoesNotContain(log, entry => entry.StartsWith("viewRemoved", StringComparison.Ordinal));
        Assert.Contains("sync", log);
        Assert.Same(scenario.A, scenario.Manager.CurrentWorld);
        Assert.False(scenario.A.IsAsleep);
    }

    [Fact]
    public void Resume_LooksThroughTheCameraThatTheDefaultBootstrapperChooses_NotThroughTheOneTheViewHadBefore()
    {
        var scenario = new Scenario();
        AddProbe(scenario.A, [], "Props");
        var first = AddCamera(scenario.A, "First");
        var second = AddCamera(scenario.A, "Second");
        var viewBeforeTheSleep = AddView(scenario.Manager, scenario.A, second, "A view");
        Assert.Same(second, viewBeforeTheSleep.Camera);
        scenario.A.Sleep();

        Resume(scenario.Manager, scenario.A, []);

        var view = Assert.Single(scenario.Manager.ViewManager.Views);
        Assert.Same(first, view.Camera);
        Assert.NotSame(second, view.Camera);
    }

    [Fact]
    public void Resume_OfAWorldWithoutACamera_GetsANewDefaultCameraOutsideItsEntities_EachTime()
    {
        var scenario = new Scenario();
        AddProbe(scenario.A, [], "Props");
        scenario.A.Sleep();
        var entityCount = scenario.A.Entities.Count;

        Resume(scenario.Manager, scenario.A, []);
        var firstCamera = Assert.Single(scenario.Manager.ViewManager.Views).Camera;
        Assert.Equal(entityCount, scenario.A.Entities.Count);

        // Back and forth once more: B again, then A again.
        scenario.A.Sleep();
        scenario.Manager.RestoreWorld(scenario.B);
        Resume(scenario.Manager, scenario.A, []);
        var secondCamera = Assert.Single(scenario.Manager.ViewManager.Views).Camera;

        Assert.Equal(entityCount, scenario.A.Entities.Count);
        Assert.NotNull(firstCamera);
        Assert.NotNull(secondCamera);
        Assert.NotSame(firstCamera, secondCamera);
    }

    // ---- ownership (D6) ----

    [Fact]
    public void SetWorldToLoadByName_WhileTheCurrentWorldSleeps_Throws_AndChangesNothing()
    {
        var manager = new GameManager(null);
        var world = NewWorld("Asleep");
        AddProbe(world, [], "Hero");
        manager.RestoreWorld(world);
        world.Sleep();

        var exception = Assert.Throws<InvalidOperationException>(() => manager.SetWorldToLoad(@"Maps\Somewhere\Somewhere.world"));

        Assert.Contains("Asleep", exception.Message);
        Assert.Null(manager.PendingWorldToLoad);
        Assert.False(manager.HasPendingWorldLoad);
        Assert.Same(world, manager.CurrentWorld);
    }

    [Fact]
    public void SetWorldToLoadByName_WhileTheCurrentWorldIsAwake_StillWorks()
    {
        var manager = new GameManager(null);
        manager.RestoreWorld(NewWorld("Awake"));

        manager.SetWorldToLoad(@"Maps\Somewhere\Somewhere.world");

        Assert.Equal(@"Maps\Somewhere\Somewhere.world", manager.PendingWorldToLoad);
    }

    [Fact]
    public void SetWorldToLoadOfAWorld_WhileTheCurrentWorldSleeps_InstallsIt_AndKeepsTheSleepingWorld()
    {
        var manager = new GameManager(null);
        var a = NewWorld("A");
        var hero = AddProbe(a, [], "Hero");
        manager.RestoreWorld(a);
        a.Sleep();
        var b = NewWorld("B");

        manager.SetWorldToLoad(b);

        Assert.Same(b, manager.CurrentWorld);
        Assert.True(a.IsAsleep);
        Assert.Equal(0, hero.Detached);
        Assert.Single(a.Entities);
    }

    // ---- the assets of a sleeping world (D4) ----

    private static readonly Guid UnheldId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid HeldId = Guid.Parse("66666666-6666-6666-6666-666666666666");

    private sealed class Disposable : IDisposable
    {
        public bool IsDisposed;

        public void Dispose() => IsDisposed = true;
    }

    private sealed class DisposableLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => new Disposable();

        public bool IsFileSupported(string fileName) => true;
    }

    private static AssetContentManager NewAssets()
    {
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [UnheldId] = new AssetInfo(UnheldId) { Name = "unheld", FileName = "unheld.asset" },
            [HeldId] = new AssetInfo(HeldId) { Name = "held", FileName = "held.asset" },
        };

        var assets = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
        };
        assets.RegisterAssetLoader(typeof(Disposable), new DisposableLoader());
        return assets;
    }

    /// <summary>A component that holds an asset from its attachment to its detachment, as the components of the engine do.</summary>
    private sealed class AssetHolder : EntityComponent
    {
        private readonly AssetHandle<Disposable> _handle;

        public AssetHolder(AssetHandle<Disposable> handle) => _handle = handle;

        public override void Detach()
        {
            _handle.Dispose();
            base.Detach();
        }

        public override EntityComponent Clone() => throw new NotSupportedException();
    }

    [Fact]
    public void ASleepingWorldKeptByItsCaller_KeepsItsAssets_WhenTheWorldChangeCollectsTheUnreferencedOnes()
    {
        var assets = NewAssets();
        var manager = new GameManager(null, assets);
        var a = NewWorld("A");
        var b = NewWorld("B");
        var held = assets.Acquire<Disposable>(HeldId);
        var heldAsset = held.Asset;
        Enter(a, new Entity { Name = "Holder", RootComponent = new Probe([], "Holder") }).AddComponent(new AssetHolder(held));
        var released = assets.Acquire<Disposable>(UnheldId);
        var unheldAsset = released.Asset;
        released.Dispose();
        manager.RestoreWorld(a);
        a.Sleep();

        // A is kept by its caller while B plays, then given back: the change of world collects at its start.
        manager.SetWorldToLoad(b);
        manager.ResumeWorld(a);
        var exception = Assert.Throws<InvalidOperationException>(() => manager.UpdateWorld(new GameTime()));

        Assert.Contains("running game", exception.Message);
        Assert.True(unheldAsset.IsDisposed);
        Assert.False(heldAsset.IsDisposed);
        Assert.True(a.IsAsleep);
        Assert.Single(a.Entities);
    }

    // ---- the bootstrapper overload (O4) ----

    [Fact]
    public void BootstrapViews_WithTheWindowAndTheResolutionGiven_BuildsTheDefaultViewOnTheFirstCamera()
    {
        var world = NewWorld("A");
        var camera = AddCamera(world, "Camera");
        var views = new ViewManager();

        WithEditorPolicy(world, () => DefaultRuntimeViewBootstrapper.Instance.BootstrapViews(world, views, 800, 600, Native320x240));

        var view = Assert.Single(views.Views);
        Assert.Same(world, view.World);
        Assert.Same(camera, view.Camera);
        Assert.Equal(new Rectangle(80, 60, 640, 480), Assert.IsType<BackBufferSurface>(view.Surface).ViewportRect);
    }

    [Fact]
    public void BootstrapViews_WhenTheManagerAlreadyHasAView_BuildsNothing()
    {
        var world = NewWorld("A");
        var camera = AddCamera(world, "Camera");
        var views = new ViewManager();
        views.CreateView(new ViewDefinition { World = world, Camera = camera, Surface = new BackBufferSurface(new Rectangle(0, 0, 10, 10)), Name = "Mine" });

        DefaultRuntimeViewBootstrapper.Instance.BootstrapViews(world, views, 800, 600, null);

        Assert.Equal("Mine", Assert.Single(views.Views).Name);
    }
}
