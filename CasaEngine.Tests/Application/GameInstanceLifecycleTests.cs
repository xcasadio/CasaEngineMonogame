using CasaEngine.Core.Time;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scripting;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>A game instance of a gameplay assembly, named by its full name in the project.</summary>
public class NamedGameInstanceStub : GameInstance
{
}

/// <summary>The calls a game instance receives from the start of the game to its end, with the launcher.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class GameInstanceLifecycleTests
{
    private sealed class RecordingGameInstance : GameInstance
    {
        public List<string> Log { get; } = [];
        public List<FrameTime> Frames { get; } = [];
        public GameInstanceContext? Context { get; private set; }
        public Action? Start { get; init; }
        public Action? Shutdown { get; init; }

        protected internal override void OnStart(GameInstanceContext context)
        {
            Log.Add("start");
            Context = context;
            Assert.Same(context.Game, Game);
            Assert.Same(this, Game.GameInstance);
            Start?.Invoke();
        }

        protected internal override void OnWorldLoaded(World world) => Log.Add($"loaded:{world.Name}");

        protected internal override void OnUpdate(FrameTime frameTime)
        {
            Log.Add("update");
            Frames.Add(frameTime);
        }

        protected internal override void OnShutdown()
        {
            Log.Add("shutdown");
            Shutdown?.Invoke();
        }
    }

    private sealed class SilentGameInstance : GameInstance
    {
        public float Time { get; private set; }

        protected internal override void OnUpdate(FrameTime frameTime) => Time += frameTime.DeltaTime;
    }

    private sealed class EndPlayProxy(List<string> log) : GameplayProxy
    {
        public override void InitializeWithWorld(World world) { }
        public override void Update(float elapsedTime) { }
        public override void Draw() { }
        public override void OnHit(Collision collision) { }
        public override void OnHitEnded(Collision collision) { }
        public override void OnBeginPlay(World world) { }
        public override void OnEndPlay(World world) => log.Add("end play");
        public override IGameplayProxy Clone() => new EndPlayProxy(log);
    }

    private static HeadlessGameRig NewRig(GameInstance instance)
    {
        var rig = new HeadlessGameRig();
        rig.Context.GameInstanceFactory = () => instance;
        return rig;
    }

    [Fact]
    public void TheCalls_FollowTheLifeOfTheGame()
    {
        HeadlessGameRig? rig = null;
        var world = HeadlessGameRig.NewWorld("First", "Camera");
        var instance = new RecordingGameInstance { Start = () => rig!.Manager.SetWorldToLoad(world) };
        rig = NewRig(instance);
        rig.Game.FrameComputed += (_, _) => instance.Log.Add("frame computed");

        rig.Game.StartGame();
        rig.Update();
        typeof(World).GetProperty(nameof(World.GameplayProxy))!.SetValue(world, new EndPlayProxy(instance.Log));
        rig.Update();
        rig.Close();

        Assert.Equal(
            ["start", "loaded:First", "frame computed", "update", "frame computed", "update", "end play", "shutdown"],
            instance.Log);
        Assert.Null(rig.Game.GameInstance);
    }

    [Fact]
    public void TheStart_ReceivesTheArgumentsOfTheLauncher()
    {
        HeadlessGameRig? rig = null;
        var instance = new RecordingGameInstance { Start = () => rig!.Manager.SetWorldToLoad("first.world") };
        rig = NewRig(instance);
        rig.Context.LaunchArguments = ["--track", "2"];
        rig.Context.ProjectPath = "C:/Project";

        rig.Game.StartGame();

        Assert.Equal(["--track", "2"], instance.Context!.LaunchArguments);
        Assert.Equal("C:/Project", instance.Context.ProjectPath);
        Assert.Equal(GameStartMode.FullGame, instance.Context.StartMode);
        Assert.False(instance.Context.IsInEditor);
        Assert.Equal("first.world", rig.Manager.PendingWorldToLoad);
    }

    [Fact]
    public void UnderExternalViewManagement_TheGameDoesNotStartItsInstanceItself()
    {
        var instance = new RecordingGameInstance();
        var rig = NewRig(instance);
        rig.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;

        rig.Game.StartGame();
        rig.Update();

        Assert.Null(rig.Game.GameInstance);
        Assert.Empty(instance.Log);
    }

    [Fact]
    public void WithoutAClassNorAFactory_ThereIsNoInstance()
    {
        var rig = new HeadlessGameRig();

        rig.Game.StartGameInstance(GameStartMode.FullGame, [], isInEditor: false);
        rig.Update();
        rig.Close();

        Assert.Null(rig.Game.GameInstance);
    }

    [Fact]
    public void TheClassOfTheProject_IsCreatedByItsFullName()
    {
        var assembly = typeof(NamedGameInstanceStub).Assembly;
        ElementFactory.RegisterScriptAssembly(assembly);
        try
        {
            var rig = new HeadlessGameRig();
            rig.Context.ProjectSettings.GameInstanceClass = typeof(NamedGameInstanceStub).FullName!;

            rig.Game.StartGameInstance(GameStartMode.FullGame, [], isInEditor: false);

            Assert.IsType<NamedGameInstanceStub>(rig.Game.GameInstance);
        }
        finally
        {
            ElementFactory.UnregisterScriptAssembly(assembly);
        }
    }

    [Fact]
    public void AnUnknownClass_StopsTheStart_AndNamesTheClassAndTheKey()
    {
        var rig = new HeadlessGameRig();
        rig.Context.ProjectSettings.GameInstanceClass = "Nope.MissingGameInstance";

        var error = Assert.Throws<ScriptTypeResolutionException>(() => rig.Game.StartGame());

        Assert.Contains("Nope.MissingGameInstance", error.Message);
        Assert.Contains("GameInstanceClass", error.Message);
        Assert.Null(rig.Game.GameInstance);
    }

    [Fact]
    public void AFactoryThatGivesNothing_StopsTheStart()
    {
        var rig = NewRig(null!);

        Assert.Throws<InvalidOperationException>(() => rig.Game.StartGame());
    }

    [Fact]
    public void AStartThatThrows_ShutsTheObjectDownOnce_AndReportsTheFirstFailure()
    {
        var instance = new RecordingGameInstance
        {
            Start = () => throw new InvalidOperationException("start failed"),
            Shutdown = () => throw new InvalidOperationException("shutdown failed"),
        };
        var rig = NewRig(instance);

        var error = Assert.Throws<InvalidOperationException>(() => rig.Game.StartGame());
        rig.Close();

        Assert.Equal("start failed", error.Message);
        Assert.Equal(["start", "shutdown"], instance.Log);
        Assert.Null(rig.Game.GameInstance);
    }

    [Fact]
    public void AShutdownThatThrows_DoesNotStopTheClose()
    {
        HeadlessGameRig? rig = null;
        var instance = new RecordingGameInstance
        {
            Start = () => rig!.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera")),
            Shutdown = () => throw new InvalidOperationException("shutdown failed"),
        };
        rig = NewRig(instance);
        rig.Game.StartGame();

        rig.Close();
        rig.Close();

        Assert.Single(instance.Log, "shutdown");
    }

    [Fact]
    public void WithATimeScaleOfZero_TheUpdateGoesOn_WithTheRealTime()
    {
        HeadlessGameRig? rig = null;
        var instance = new RecordingGameInstance { Start = () => rig!.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera")) };
        rig = NewRig(instance);
        rig.Game.StartGame();
        rig.Manager.TimeScale = 0f;

        rig.Update(new GameTime(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(20)));

        var frame = Assert.Single(instance.Frames);
        Assert.Equal(0f, frame.DeltaTime);
        Assert.Equal(0.02f, frame.UnscaledDeltaTime, 5);
    }

    [Fact]
    public void AnInstance_AddsNoAllocationToAnUpdate()
    {
        var instance = new SilentGameInstance();
        var rig = NewRig(instance);
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        rig.Update();
        long without = LeastAllocatedBytes(rig);

        rig.Game.StartGameInstance(GameStartMode.FullGame, [], isInEditor: false);
        long with = LeastAllocatedBytes(rig);

        Assert.Equal(without, with);
        Assert.True(instance.Time > 0f);
    }

    private static long LeastAllocatedBytes(HeadlessGameRig rig)
    {
        var time = HeadlessGameRig.Time();
        var update = typeof(CasaEngineGame).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly)!
            .CreateDelegate<Action<GameTime>>(rig.Game);
        long least = long.MaxValue;
        for (int i = 0; i < 50; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            update(time);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        return least;
    }
}
