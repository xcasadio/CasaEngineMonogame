using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Rendering.ScreenTransitions;
using CasaEngine.Framework.Rendering.ScrollingLayers;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.Audio;
using CasaEngine.Tests.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Media;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>What the end of a session gives back to its host, and the requests a game makes to it.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class GameSessionEndTests
{
    private sealed class CapturingLogger : ILogger
    {
        public List<string> Errors { get; } = [];

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Add(msg);
    }

    private sealed class StoppingGameInstance(Action onShutdown) : GameInstance
    {
        protected internal override void OnShutdown() => onShutdown();
    }

    internal sealed class RuntimeFactory : IUIViewRuntimeFactory
    {
        public List<FirstScreenTests.StubUIViewRuntime> Created { get; } = [];

        public IUIViewRuntime Create(CasaEngineGame game, IRenderSurface surface, EngineRuntimeContext runtimeContext)
        {
            var runtime = new FirstScreenTests.StubUIViewRuntime();
            Created.Add(runtime);
            return runtime;
        }
    }

    private static (HeadlessGameRig Rig, HeadlessGameRig.StandInHost Host) NewHostedRig()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorFullGame);
        var view = HeadlessGameRig.NewView("Main");
        rig.Manager.ViewManager.Add(view);
        rig.AddServices(new FakeAudioBackend());
        return (rig, new HeadlessGameRig.StandInHost(view));
    }

    private static List<string> ErrorsOf(Action action)
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            action();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        return logger.Errors;
    }

    private sealed class RecordingDevices : IGameOutputDevices
    {
        public List<string> Stopped { get; } = [];

        public void StopVibration()
        {
            Stopped.Add("vibration");
            throw new InvalidOperationException("no pad");
        }

        public void StopMusic() => Stopped.Add("music");
    }

    [Fact]
    public void TheEnd_StopsTheVibrationAndTheMusicOfTheGame()
    {
        var (rig, host) = NewHostedRig();
        var devices = new RecordingDevices();
        rig.Game.OutputDevices = devices;
        rig.Game.BeginGameSession(host);
        Assert.Empty(devices.Stopped);

        var errors = ErrorsOf(rig.Game.EndGameSession);

        Assert.Equal(["vibration", "music"], devices.Stopped);
        Assert.Contains(errors, error => error.Contains("vibration"));
    }

    [Fact]
    public void TheEnd_GivesEveryServiceBack()
    {
        var (rig, host) = NewHostedRig();
        var game = rig.Game;
        var music = game.AudioSystemComponent.Mixer.GetBus(AudioBusNames.Music);
        music.Volume = 0.8f;
        float soundVolume = SoundEffect.MasterVolume;
        float musicVolume = MediaPlayer.Volume;

        game.BeginGameSession(host);
        rig.Set(typeof(CasaEngineGame), "<UIInputMapping>k__BackingField", new ButtonsMapping());
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        rig.UpdateWorld();
        rig.Manager.CreateGameView(new ViewDefinition { World = rig.Manager.CurrentWorld, Camera = host.MainView.Camera, Surface = new BackBufferSurface(new Rectangle(0, 0, 64, 64)) });
        rig.Manager.ScreenManager.RegisterFactory("Menu", () => null!);
        rig.Manager.TimeScale = 0.25f;
        music.Volume = 0.1f;
        SoundEffect.MasterVolume = 0.3f;
        MediaPlayer.Volume = 0.4f;
        game.SetWindowUI(new FirstScreenTests.StubUIViewRuntime(), new BackBufferSurface(new Rectangle(0, 0, 64, 64)));
        game.ScreenEffectComponent.Service.SetOverlay(1, 2, 3, SpriteBlendMode.Opaque);
        game.ScreenEffectComponent.Service.Layer = ScreenEffectLayer.AboveUI;
        game.ScreenEffectComponent.Service.SortOrder = 500;
        game.FrozenFrameComponent.Service.RetainLastFrame = true;
        game.FrozenFrameComponent.Service.ShowBase();
        game.ScrollingLayerComponent.Service.SetTint(default(ScrollingTintDefinition));
        game.CellularLayerComponent.Service.SetWaveLut([1, 2, 3]);
        Func<uint> gameGenerator = () => 7u;
        game.CellularLayerComponent.RandomSource = gameGenerator;
        game.EffectQuadComponent.Service.SetSheets([Guid.NewGuid()]);
        game.ScreenTransitionComponent.Service.Show(new WindowTransition { Seconds = 0.4f, FromSize = 1f, ToSize = 0f }, 0.2f);
        game.ApplyDisplaySettings(new DisplaySettings(1280, 720, true, true));

        var errors = ErrorsOf(game.EndGameSession);

        Assert.Empty(errors);
        Assert.Null(rig.Manager.CurrentWorld);
        Assert.Null(game.Host);
        Assert.Same(host.MainView, Assert.Single(rig.Manager.ViewManager.Views));
        Assert.False(rig.Manager.ScreenManager.UnregisterFactory("Menu"));
        Assert.Equal(1f, rig.Manager.TimeScale);
        Assert.Equal(0.8f, music.Volume, 5);
        Assert.Equal(soundVolume, SoundEffect.MasterVolume);
        Assert.Equal(musicVolume, MediaPlayer.Volume);
        Assert.Null(game.WindowUI);
        Assert.False(game.ScreenEffectComponent.Service.Active);
        Assert.Equal(ScreenEffectLayer.BelowUI, game.ScreenEffectComponent.Service.Layer);
        Assert.Null(game.ScreenEffectComponent.Service.SortOrder);
        Assert.False(game.FrozenFrameComponent.Service.RetainLastFrame);
        Assert.False(game.FrozenFrameComponent.Service.BaseVisible);
        Assert.Null(game.ScrollingLayerComponent.Service.Tint);
        Assert.Equal(0, game.CellularLayerComponent.Service.WaveLut.Length);
        Assert.NotSame(gameGenerator, game.CellularLayerComponent.RandomSource);
        Assert.Equal(0, game.EffectQuadComponent.Service.SheetCount);
        Assert.Null(game.UIInputMapping);
        Assert.Null(game.ScreenTransitionComponent.Service.Current);
    }

    [Fact]
    public void TheWorldGoesFirst_ThenTheInstance_ThenTheViews()
    {
        var (rig, host) = NewHostedRig();
        World world = HeadlessGameRig.NewWorld("First", "Camera");
        var entities = -1;
        var views = -1;
        rig.Context.GameInstanceFactory = () => new StoppingGameInstance(() =>
        {
            entities = world.Entities.Count;
            views = rig.Manager.ViewManager.Views.Count;
        });
        rig.Game.BeginGameSession(host);
        rig.Game.StartGameInstance(GameStartMode.FullGame, [], isInEditor: true);
        rig.Manager.SetWorldToLoad(world);
        rig.UpdateWorld();
        rig.Manager.CreateGameView(new ViewDefinition { World = world, Camera = host.MainView.Camera, Surface = new BackBufferSurface(new Rectangle(0, 0, 64, 64)) });

        rig.Game.EndGameSession();

        Assert.Equal(0, entities);
        Assert.Equal(2, views);
        Assert.Single(rig.Manager.ViewManager.Views);
    }

    [Fact]
    public void AStepThatFails_IsLogged_AndTheNextOnesRun()
    {
        var (rig, host) = NewHostedRig();
        rig.Context.GameInstanceFactory = () => new StoppingGameInstance(() => throw new InvalidOperationException("shutdown failed"));
        rig.Game.BeginGameSession(host);
        rig.Game.StartGameInstance(GameStartMode.FullGame, [], isInEditor: true);
        rig.Manager.TimeScale = 0f;

        // Without its service, the component of the scrolling layers cannot be reset.
        typeof(CasaEngine.Framework.Application.Components.ScrollingLayerComponent)
            .GetField("<Service>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(rig.Game.ScrollingLayerComponent, null);

        var errors = ErrorsOf(rig.Game.EndGameSession);

        Assert.Contains(errors, error => error.Contains("shutdown failed"));
        Assert.Contains(errors, error => error.Contains("reset the scrolling layers"));
        Assert.Equal(1f, rig.Manager.TimeScale);
        Assert.Null(rig.Game.GameInstance);
        Assert.Null(rig.Game.Host);
    }

    [Fact]
    public void ASecondEnd_DoesNothing_AndANewSessionCanBegin()
    {
        var (rig, host) = NewHostedRig();
        rig.Game.BeginGameSession(host);
        Assert.Throws<InvalidOperationException>(() => rig.Game.BeginGameSession(host));
        rig.Game.EndGameSession();
        rig.Manager.TimeScale = 0.5f;

        rig.Game.EndGameSession();

        Assert.Equal(0.5f, rig.Manager.TimeScale);
        rig.Game.BeginGameSession(host);
        Assert.Same(host, rig.Game.Host);
    }

    [Fact]
    public void ARequestToExit_AndTheQuitAction_GoToTheHost()
    {
        var (rig, host) = NewHostedRig();
        rig.Game.BeginGameSession(host);

        rig.Game.RequestExit();
        var services = (ScreenGameServices)typeof(GameManager)
            .GetMethod("ReadScreenGameServices", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(rig.Manager, null)!;
        services.Quit();

        Assert.Equal(2, host.ExitRequests);
    }

    [Fact]
    public void TheWindow_ItsFocusAndItsBounds_AreThoseOfTheHost()
    {
        var (rig, host) = NewHostedRig();
        Assert.Same(rig.Window, rig.Game.HostWindow);
        Assert.Equal(new Rectangle(0, 0, 640, 360), rig.Game.GameScreenBounds);

        rig.Game.BeginGameSession(host);

        Assert.Same(host.Window, rig.Game.HostWindow);
        Assert.True(rig.Game.IsGameActive);
        host.IsActive = false;
        Assert.False(rig.Game.IsGameActive);
        Assert.Equal(new Rectangle(100, 50, 640, 360), rig.Game.GameScreenBounds);
    }

    [Fact]
    public void ANewInterface_ReplacesThatOfAView()
    {
        var (rig, host) = NewHostedRig();
        var factory = new RuntimeFactory();
        rig.Set(typeof(CasaEngineGame), "<UIViewRuntimeFactory>k__BackingField", factory);
        host.MainView.UIView = new FirstScreenTests.StubUIViewRuntime();
        var previous = host.MainView.UIView;

        rig.Game.RecreateViewUI(host.MainView);

        Assert.NotSame(previous, host.MainView.UIView);
        Assert.Same(Assert.Single(factory.Created), host.MainView.UIView);
        Assert.Equal(new Rectangle(0, 0, 640, 360), new Rectangle(Point.Zero, host.MainView.UIView!.Metrics.ViewportSize));
    }

    [Fact]
    public void TheScreensOfTheGame_CloseBeforeTheInstance_WhileTheHostIsThere()
    {
        var (rig, host) = NewHostedRig();
        var log = new List<string>();
        rig.Context.GameInstanceFactory = () => new StoppingGameInstance(() => log.Add("shutdown"));
        rig.Game.BeginGameSession(host);
        rig.Game.StartGameInstance(GameStartMode.FullGame, [], isInEditor: true);
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        rig.UpdateWorld();
        var created = rig.Manager.CreateGameView(new ViewDefinition { World = rig.Manager.CurrentWorld, Camera = host.MainView.Camera, Surface = new BackBufferSurface(new Rectangle(0, 0, 64, 64)) });
        host.MainView.UIView = new FirstScreenTests.StubUIViewRuntime { Disposed = () => log.Add($"main:{ReferenceEquals(host.Window, rig.Game.HostWindow)}") };
        created.UIView = new FirstScreenTests.StubUIViewRuntime { Disposed = () => log.Add("created") };

        var errors = ErrorsOf(rig.Game.EndGameSession);

        Assert.Empty(errors);
        Assert.Equal(["created", "main:True", "shutdown"], log);
        Assert.Null(host.MainView.UIView);
    }

    [Fact]
    public void ASession_ReadsTheMappingOfTheProject_AndItsEndForgetsIt()
    {
        string folder = Directory.CreateTempSubdirectory("casa-session-mapping").FullName;
        var info = new AssetInfo(Guid.NewGuid()) { Name = "SessionKeys", FileName = Path.Combine(folder, "keys.buttonsMapping"), AssetType = "buttonsmapping" };
        File.WriteAllText(info.FileName, $$"""{ "id": "{{Guid.NewGuid()}}", "name": "SessionKeys", "buttons": [], "repeat_interval_ms": 90 }""");
        AssetCatalog.AddInternal(info);
        try
        {
            var (rig, host) = NewHostedRig();
            AssetLoaderRegistry.RegisterLoaders(rig.Assets);
            rig.Context.ProjectSettings.UIInputMapping = "SessionKeys";

            rig.Game.BeginGameSession(host);
            var first = rig.Game.UIInputMapping;
            Assert.Equal(90, first?.RepeatIntervalMs);
            rig.Game.EndGameSession();
            Assert.Null(rig.Game.UIInputMapping);

            rig.Game.BeginGameSession(host);
            Assert.NotNull(rig.Game.UIInputMapping);
            Assert.NotSame(first, rig.Game.UIInputMapping);
        }
        finally
        {
            AssetCatalog.RemoveInternal(info.Id, out _);
            Directory.Delete(folder, true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheMouseCursor_IsAsTheHostHadIt(bool isVisible)
    {
        var (rig, host) = NewHostedRig();
        SetCursor(rig, isVisible);
        rig.Game.BeginGameSession(host);
        SetCursor(rig, !isVisible);

        rig.Game.EndGameSession();

        Assert.Equal(isVisible, rig.Game.IsMouseVisible);
    }

    // Not the property: it reaches the system window, which this game has not got.
    private static void SetCursor(HeadlessGameRig rig, bool isVisible)
    {
        const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var platform = typeof(Game).GetField("Platform", fields)!;
        platform.FieldType.GetField("_isMouseVisible", fields)!.SetValue(platform.GetValue(rig.Game), isVisible);
    }

    [Fact]
    public void ANewSession_CountsItsTimeFromZero()
    {
        var (rig, host) = NewHostedRig();
        rig.UpdateWorld();
        rig.UpdateWorld();

        rig.Game.BeginGameSession(host);
        Assert.Equal(default, rig.Manager.LastFrameTime);
        rig.UpdateWorld();

        Assert.Equal(1, rig.Manager.LastFrameTime.FrameIndex);
        Assert.Equal(0.02f, rig.Manager.LastFrameTime.TotalTime, 5);
    }

    [Fact]
    public void AResumedWorld_LosesTheViewsTheGameCreated()
    {
        var (rig, host) = NewHostedRig();
        rig.Game.BeginGameSession(host);
        var first = HeadlessGameRig.NewWorld("A", "Camera");
        rig.Manager.SetWorldToLoad(first);
        rig.UpdateWorld();
        first.Sleep();
        var second = HeadlessGameRig.NewWorld("B", "Camera");
        rig.Manager.SetWorldToLoad(second);
        rig.UpdateWorld();
        rig.Manager.CreateGameView(new ViewDefinition { World = second, Camera = host.MainView.Camera, Surface = new BackBufferSurface(new Rectangle(0, 0, 64, 64)) });
        Assert.Equal(2, rig.Manager.GameViews.Count);

        rig.Manager.ResumeWorld(first);
        rig.UpdateWorld();

        Assert.Same(host.MainView, Assert.Single(rig.Manager.GameViews));
        Assert.Same(host.MainView, Assert.Single(rig.Manager.ViewManager.Views));
    }
}
