using CasaEngine.Core.Time;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>What the game instance hears from the worlds, and the worlds a session starts from.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class GameManagerGameInstanceTests
{
    private sealed class RecordingGameInstance : GameInstance
    {
        public List<string> Log { get; init; } = [];

        public Action<World>? WorldReady { get; set; }

        protected internal override void OnWorldLoaded(World world)
        {
            Log.Add($"loaded:{world.Name}");
            WorldReady?.Invoke(world);
        }

        protected internal override void OnWorldResumed(World world)
        {
            Log.Add($"resumed:{world.Name}");
            WorldReady?.Invoke(world);
        }
    }

    [Fact]
    public void TwoWorlds_AreGivenToTheSameObject_BeforeTheEventOfTheManager()
    {
        var rig = new HeadlessGameRig();
        var instance = new RecordingGameInstance();
        rig.Manager.GameInstance = instance;
        rig.Manager.WorldLoaded += (_, _) => instance.Log.Add("WorldLoaded");

        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("A"));
        rig.UpdateWorld();
        rig.UpdateWorld();
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("B"));
        rig.UpdateWorld();

        Assert.Equal(["loaded:A", "WorldLoaded", "loaded:B", "WorldLoaded"], instance.Log);
    }

    [Fact]
    public void AWorldIsReady_WhenItIsGivenToTheObject()
    {
        var rig = new HeadlessGameRig();
        var world = HeadlessGameRig.NewWorld("A", "Camera");
        var checkedWorlds = 0;
        rig.Manager.GameInstance = new RecordingGameInstance
        {
            WorldReady = ready =>
            {
                Assert.True(ready.HasBegunPlay);
                var view = Assert.Single(rig.Manager.GameViews);
                Assert.Same(ready, view.World);
                Assert.Equal("Camera", view.Camera.Name);
                checkedWorlds++;
            },
        };

        rig.Manager.SetWorldToLoad(world);
        rig.UpdateWorld();

        Assert.Equal(1, checkedWorlds);
    }

    [Fact]
    public void AResumedWorld_IsGivenToTheObject_WithItsView()
    {
        var rig = new HeadlessGameRig();
        var instance = new RecordingGameInstance();
        rig.Manager.GameInstance = instance;
        rig.Manager.WorldResumed += (_, _) => instance.Log.Add("WorldResumed");
        var first = HeadlessGameRig.NewWorld("A", "Camera of A");
        rig.Manager.SetWorldToLoad(first);
        rig.UpdateWorld();
        first.Sleep();
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("B", "Camera of B"));
        rig.UpdateWorld();
        instance.Log.Clear();
        instance.WorldReady = ready => Assert.Equal("Camera of A", Assert.Single(rig.Manager.GameViews).Camera.Name);

        rig.Manager.ResumeWorld(first);
        rig.UpdateWorld();

        Assert.Equal(["resumed:A", "WorldResumed"], instance.Log);
    }

    [Fact]
    public void UnderAHost_TheHostBindsEachWorldBeforeTheObjectHearsOfIt()
    {
        var log = new List<string>();
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorSimulation);
        var main = HeadlessGameRig.NewView("Play");
        rig.Manager.ViewManager.Add(main);
        rig.Manager.Host = new HeadlessGameRig.StandInHost(main, log);
        rig.Manager.GameInstance = new RecordingGameInstance { Log = log };
        var first = HeadlessGameRig.NewWorld("A", "Camera of A");

        rig.Manager.SetWorldToLoad(first);
        rig.UpdateWorld();
        first.Sleep();
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("B", "Camera of B"));
        rig.UpdateWorld();
        Assert.Equal("Camera of B", main.Camera.Name);
        rig.Manager.ResumeWorld(first);
        rig.UpdateWorld();

        Assert.Equal(["bind:A", "loaded:A", "bind:B", "loaded:B", "bind:A", "resumed:A"], log);
        Assert.Equal("Camera of A", main.Camera.Name);
    }

    [Fact]
    public void AWorldAskedForBeforeTheEndOfTheLoad_ReplacesTheFirstWorldOfTheProject()
    {
        var rig = new HeadlessGameRig();
        rig.Manager.SetWorldToLoad("asked.world");

        // FirstWorldLoaded is not set in this project: it is not even read.
        rig.Manager.EndLoadContent();

        Assert.Equal("asked.world", rig.Manager.PendingWorldToLoad);
    }

    [Fact]
    public void ADetachedWorld_IsNotCleared_AndCanBeInstalledAgain()
    {
        var rig = new HeadlessGameRig();
        var world = HeadlessGameRig.NewWorld("Edited", "Camera");
        rig.Manager.SetWorldToLoad(world);
        rig.UpdateWorld();
        rig.Manager.SetWorldToLoad("pending.world");

        Assert.Same(world, rig.Manager.DetachCurrentWorld());

        Assert.Null(rig.Manager.CurrentWorld);
        Assert.False(rig.Manager.HasPendingWorldLoad);
        Assert.Single(world.Entities);
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("Played"));
        rig.UpdateWorld();
        Assert.Single(world.Entities);
        rig.Manager.RestoreWorld(world);
        Assert.Same(world, rig.Manager.CurrentWorld);
    }

    [Fact]
    public void AWorldLoadedByName_ComesFromTheOverride_EachTime()
    {
        var info = new AssetInfo(Guid.NewGuid()) { Name = "edited", FileName = "edited-override.world" };
        AssetCatalog.AddInternal(info);
        try
        {
            var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorSimulation);
            var built = new List<World>();
            rig.Manager.WorldSourceOverride = asked =>
            {
                Assert.Equal(info.Id, asked.Id);
                built.Add(HeadlessGameRig.NewWorld("Copy", "Camera"));
                return built[^1];
            };

            rig.Manager.SetWorldToLoad(info.FileName);
            rig.UpdateWorld();
            rig.Manager.SetWorldToLoad(info.FileName);
            rig.UpdateWorld();

            Assert.Equal(2, built.Count);
            Assert.Same(built[1], rig.Manager.CurrentWorld);
            Assert.Empty(built[0].Entities);
        }
        finally
        {
            AssetCatalog.RemoveInternal(info.Id, out _);
        }
    }

    [Fact]
    public void InTheFullGameOfTheEditor_TheFirstScreenOpensInTheViewOfTheHost_AndCanBeArmedAgain()
    {
        var manager = new GameManager(null);
        var previewUI = new FirstScreenTests.StubUIViewRuntime();
        var mainUI = new FirstScreenTests.StubUIViewRuntime();
        var preview = HeadlessGameRig.NewView("Preview");
        var main = HeadlessGameRig.NewView("Play");
        preview.UIView = previewUI;
        main.UIView = mainUI;
        manager.ViewManager.Add(preview);
        manager.ViewManager.Add(main);
        manager.Host = new HeadlessGameRig.StandInHost(main);

        Open(GameplayExecutionPolicies.EditorSimulation);
        Assert.Empty(mainUI.Pushed);

        Open(GameplayExecutionPolicies.EditorFullGame);
        Open(GameplayExecutionPolicies.EditorFullGame);
        Assert.Single(mainUI.Pushed);

        manager.RearmFirstScreen();
        Open(GameplayExecutionPolicies.EditorFullGame);
        Assert.Equal(2, mainUI.Pushed.Count);
        Assert.Empty(previewUI.Pushed);

        void Open(GameplayExecutionPolicy policy) => manager.OpenFirstScreen(policy, "Menu", (_, _) => new StubScreen());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ANewWorld_ForgetsTheStateOfTheScreens_AndKeepsTheirFactories(bool isHosted, bool isResumed)
    {
        var rig = new HeadlessGameRig(isHosted ? GameplayExecutionPolicies.EditorFullGame : GameplayExecutionPolicies.Runtime);
        if (isHosted)
        {
            var main = HeadlessGameRig.NewView("Play");
            rig.Manager.ViewManager.Add(main);
            rig.Manager.Host = new HeadlessGameRig.StandInHost(main);
        }

        var first = HeadlessGameRig.NewWorld("A", "Camera");
        rig.Manager.SetWorldToLoad(first);
        rig.UpdateWorld();
        first.Sleep();
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("B", "Camera"));
        rig.UpdateWorld();
        int opened = 0;
        rig.Manager.ScreenManager.RegisterFactory("Hud", () =>
        {
            opened++;
            return new StubScreen();
        });
        rig.Manager.GameViews[0].UIView = new FirstScreenTests.StubUIViewRuntime();
        rig.Manager.ScreenManager.TransitionTo("Hud");
        Assert.Equal(1, opened);

        if (isResumed)
        {
            rig.Manager.ResumeWorld(first);
        }
        else
        {
            rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("C", "Camera"));
        }

        rig.UpdateWorld();
        Assert.Null(rig.Manager.ScreenManager.CurrentState);
        rig.Manager.GameViews[0].UIView = new FirstScreenTests.StubUIViewRuntime();
        rig.Manager.ScreenManager.TransitionTo("Hud");

        Assert.Equal(2, opened);
    }

    [Fact]
    public void AWorldAskedForInTheHook_IsLoadedBeforeAnythingHearsOfIt()
    {
        var rig = new HeadlessGameRig();
        var second = HeadlessGameRig.NewWorld("B", "Camera");
        var instance = new RecordingGameInstance();
        instance.WorldReady = world =>
        {
            if (world.Name == "A")
            {
                rig.Manager.SetWorldToLoad(second);
            }
        };
        rig.Manager.GameInstance = instance;
        rig.Manager.WorldLoaded += (_, _) => instance.Log.Add($"WorldLoaded:{rig.Manager.CurrentWorld.Name}:{rig.Manager.CurrentWorld.HasBegunPlay}");
        string firstScreen = GameSettings.ProjectSettings.FirstScreenName;
        try
        {
            rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("A", "Camera"));
            GameSettings.ProjectSettings.FirstScreenName = "Title";

            // The first screen would throw here: no view of this game hosts an interface.
            rig.UpdateWorld();
            Assert.Equal(["loaded:A"], instance.Log);
            Assert.False(second.HasBegunPlay);
            Assert.Empty(second.Entities);

            // It is still to be opened, on the world that stays.
            Assert.Throws<InvalidOperationException>(rig.UpdateWorld);
            Assert.Equal(["loaded:A", "loaded:B", "WorldLoaded:B:True"], instance.Log);
        }
        finally
        {
            GameSettings.ProjectSettings.FirstScreenName = firstScreen;
        }
    }

    [Fact]
    public void AWorldAskedForInTheHookOfAResume_SkipsTheEventOfTheResume()
    {
        var rig = new HeadlessGameRig();
        var instance = new RecordingGameInstance();
        rig.Manager.GameInstance = instance;
        var first = HeadlessGameRig.NewWorld("A", "Camera");
        rig.Manager.SetWorldToLoad(first);
        rig.UpdateWorld();
        first.Sleep();
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("B", "Camera"));
        rig.UpdateWorld();
        instance.Log.Clear();
        rig.Manager.WorldLoaded += (_, _) => instance.Log.Add("WorldLoaded");
        rig.Manager.WorldResumed += (_, _) => instance.Log.Add("WorldResumed");
        instance.WorldReady = world =>
        {
            if (world.Name == "A")
            {
                rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("C", "Camera"));
            }
        };

        rig.Manager.ResumeWorld(first);
        rig.UpdateWorld();

        Assert.Equal(["resumed:A", "loaded:C", "WorldLoaded"], instance.Log);
    }

    private sealed class StubScreen : IUIScreen
    {
        public UILayer Layer => UILayer.Menu;
        public bool IsModal => false;
        public bool BlocksViewsBelow => false;
        public void Initialize(UIRoot root) { }
        public void Show() { }
        public void Hide() { }
        public void Update(Microsoft.Xna.Framework.GameTime gameTime) { }
        public IEnumerable<MGUI.Core.UI.MGWindow> GetWindows() => [];
    }
}
