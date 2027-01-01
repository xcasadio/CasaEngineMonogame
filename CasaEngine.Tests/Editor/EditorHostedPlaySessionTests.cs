using System.Runtime.CompilerServices;
using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.EditorServices.Audio;
using CasaEngine.Framework.SaveGames;
using CasaEngine.Engine.Environment;
using CasaEngine.Core.Logging;
using CasaEngine.Editor;
using CasaEngine.Editor.History;
using CasaEngine.Editor.History;
using CasaEngine.Editor.PlayMode;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The two play modes of the editor (ADR-0400): the first world of a session, the copy of the edited world, and what Stop gives back.
/// The edited world is loaded from its file, then changed without saving: its entity is at 1 in the file and at 5 in the editor.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorHostedPlaySessionTests : IDisposable
{
    private sealed class CapturingLogger : ILogger
    {
        public List<string> Infos { get; } = [];
        public List<string> Errors { get; } = [];

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) => Infos.Add(msg);
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Add(msg);
    }

    private sealed class RecordingInstance : GameInstance
    {
        public GameInstanceContext? Context { get; private set; }
        public int Shutdowns { get; private set; }
        public World? WorldAtStart { get; private set; }
        public World? WorldAtShutdown { get; private set; }
        public Action<CasaEngineGame>? Started { get; init; }
        public Action? Stopped { get; init; }

        protected internal override void OnStart(GameInstanceContext context)
        {
            Context = context;
            WorldAtStart = context.Game.GameManager.CurrentWorld;
            Started?.Invoke(context.Game);
        }

        protected internal override void OnShutdown()
        {
            Shutdowns++;
            WorldAtShutdown = Game.GameManager.CurrentWorld;
            Stopped?.Invoke();
        }
    }

    private readonly string _folder = Directory.CreateTempSubdirectory("casa-play-session").FullName;
    private readonly string _firstWorldBefore = GameSettings.ProjectSettings.FirstWorldLoaded;
    private readonly CapturingLogger _logger = new();
    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.EditorPreview);
    private readonly RenderView _view = HeadlessGameRig.NewView("World Viewport");
    private readonly OverlayViewPipeline _pipeline = new();
    private readonly EditorPlaySessionController _controller;
    private readonly EditorPlayModeService _service;
    private readonly List<RecordingInstance> _instances = [];
    private readonly World _edited;
    private readonly string _editedFile;
    private readonly string _otherFile;
    private readonly List<string> _events = [];
    private Action<CasaEngineGame>? _onStart;
    private Action? _onShutdown;

    public EditorHostedPlaySessionTests()
    {
        Logs.AddLogger(_logger);
        _rig.Set(typeof(CasaEngineGame), "<UIViewRuntimeFactory>k__BackingField", new GameSessionEndTests.RuntimeFactory());
        _rig.AddServices(new FakeAudioBackend());
        AssetLoaderRegistry.RegisterLoaders(_rig.Assets);
        _view.Pipeline = _pipeline;
        _rig.Manager.ViewManager.Add(_view);

        // Without a loaded catalogue, a world creates none of its entities.
        string catalog = Path.Combine(_folder, "AssetInfos.json");
        File.WriteAllText(catalog, "{}");
        AssetCatalog.Load(catalog);
        _editedFile = WriteWorld("Edited");
        _otherFile = WriteWorld("Other");
        _rig.Manager.SetWorldToLoad(_editedFile);
        _rig.UpdateWorld();
        Assert.Empty(_logger.Errors);
        _edited = _rig.Manager.CurrentWorld;
        _view.World = _edited;
        Hero(_edited).RootComponent.LocalPosition = new Vector3(5, 0, 0);

        _rig.Context.GameInstanceFactory = () =>
        {
            _instances.Add(new RecordingInstance { Started = _onStart, Stopped = _onShutdown });
            return _instances[^1];
        };
        GameSettings.ProjectSettings.FirstWorldLoaded = _otherFile;

        _controller = new EditorPlaySessionController(() => _rig.Game, NewHost);
        _controller.SessionStarted += () => _events.Add("started");
        _controller.SessionStopped += () => _events.Add("stopped");
        _service = new EditorPlayModeService(_controller);
    }

    public void Dispose()
    {
        Logs.RemoveLogger(_logger);
        GameSettings.ProjectSettings.FirstWorldLoaded = _firstWorldBefore;
        AssetCatalog.ClearInternal();
        Directory.Delete(_folder, true);
    }

    private EditorGameHost NewHost(GameStartMode mode)
        => new(_rig.Game, _view, mode, _rig.Window, () => true, () => new Rectangle(0, 0, 640, 360), world => _view.World = world);

    private string WriteWorld(string name)
    {
        var hero = new Entity { Name = "Hero", RootComponent = new PerspectiveCameraComponent { LocalPosition = new Vector3(1, 0, 0) } };
        var document = new JObject();
        EditorEntityJsonSerializer.SaveWorld(new World { Name = name }, [new EntityReference { AssetId = Guid.Empty, Entity = hero }], document);
        var info = new AssetInfo(Guid.NewGuid()) { Name = name, FileName = Path.Combine(_folder, name + ".world"), AssetType = "world" };
        File.WriteAllText(info.FileName, document.ToString());
        AssetCatalog.AddInternal(info);
        return info.FileName;
    }

    private static Entity Hero(World world) => Assert.Single(world.Entities, entity => entity.Name == "Hero");

    private static float X(World world) => Hero(world).RootComponent.LocalPosition.X;

    private World Play(GameStartMode mode)
    {
        Assert.True(_service.TryStartPlay(new EditorPlayOptions { Mode = mode, LaunchArguments = ["-fast"] }));
        _rig.UpdateWorld();
        return _rig.Manager.CurrentWorld;
    }

    private World GoTo(string file)
    {
        _rig.Manager.SetWorldToLoad(file);
        _rig.UpdateWorld();
        return _rig.Manager.CurrentWorld;
    }

    private void AssertEditing()
    {
        Assert.Equal(EditorPlayModeState.Editing, _service.State);
        Assert.Same(_edited, _rig.Manager.CurrentWorld);
        Assert.False(_edited.IsAsleep);
        Assert.Equal(5f, X(_edited));
        Assert.Same(GameplayExecutionPolicies.EditorPreview, _rig.Game.ExecutionPolicy);
        Assert.Null(_rig.Game.Host);
        Assert.Null(_rig.Game.GameInstance);
        Assert.Null(_rig.Manager.WorldSourceOverride);
        Assert.Null(_controller.HeldEditWorld);
        Assert.Null(_controller.PlayWorld);
        Assert.Equal(1f, _rig.Manager.TimeScale);
        Assert.NotNull(_view.UIView);
        Assert.Same(_pipeline, _view.Pipeline);
        Assert.False(_rig.Manager.HasPendingWorldLoad);
        Assert.False(_rig.Game.SimulationClock.IsPaused);
        Assert.Equal(1f, _rig.Game.SimulationClock.Speed);
    }

    [Fact]
    public void TheOpenWorld_IsPlayedAsItIsEdited_AndStopClearsTheCopyOnly()
    {
        var played = Play(GameStartMode.OpenWorld);

        Assert.NotSame(_edited, played);
        Assert.Equal(("Edited", 5f), (played.Name, X(played)));
        Assert.True(_edited.IsAsleep);
        Assert.Same(_edited, _controller.HeldEditWorld);
        Assert.Same(played, _controller.PlayWorld);
        Assert.Same(played, _view.World);
        Assert.Same(GameplayExecutionPolicies.EditorSimulation, _rig.Game.ExecutionPolicy);
        var context = Assert.Single(_instances).Context!;
        Assert.Equal((GameStartMode.OpenWorld, true), (context.StartMode, context.IsInEditor));
        Assert.Equal(["-fast"], context.LaunchArguments);
        Assert.Null(_instances[0].WorldAtStart);

        Assert.True(_service.TryStopPlay());

        Assert.Empty(played.Entities);
        Assert.Equal(1, _instances[0].Shutdowns);
        AssertEditing();
        Assert.Empty(_logger.Errors);
        Assert.Equal(["started", "stopped"], _events);
    }

    [Fact]
    public void TheFullGame_StartsWithTheFirstWorldOfTheProject_FromItsFile_AndStopClearsIt()
    {
        var played = Play(GameStartMode.FullGame);

        Assert.Equal(("Other", 1f), (played.Name, X(played)));
        Assert.Same(GameplayExecutionPolicies.EditorFullGame, _rig.Game.ExecutionPolicy);
        Assert.Null(_view.Pipeline);
        Assert.Equal(GameStartMode.FullGame, _instances[0].Context!.StartMode);

        Assert.True(_service.TryStopPlay());

        Assert.Empty(played.Entities);
        AssertEditing();
    }

    [Theory]
    [InlineData(GameStartMode.FullGame)]
    [InlineData(GameStartMode.OpenWorld)]
    public void TheEditedWorld_IsTheUnsavedOneEachTimeTheGameLoadsIt_WithoutTraceOfTheFirstTime(GameStartMode mode)
    {
        GameSettings.ProjectSettings.FirstWorldLoaded = _editedFile;
        var first = Play(mode);
        Assert.Equal(5f, X(first));
        Hero(first).RootComponent.LocalPosition = new Vector3(9, 0, 0);

        var other = GoTo(_otherFile);
        Assert.Equal(("Other", 1f), (other.Name, X(other)));
        Assert.Empty(first.Entities);
        var second = GoTo(_editedFile);

        Assert.NotSame(first, second);
        Assert.NotSame(_edited, second);
        Assert.Equal(5f, X(second));
        Assert.True(_service.TryStopPlay());
        Assert.Empty(second.Entities);
        AssertEditing();
    }

    [Fact]
    public void TheWorldTheGameAsksForInOnStart_IsTheFirstOneOfTheFullGame()
    {
        GameSettings.ProjectSettings.FirstWorldLoaded = string.Empty;
        _onStart = game => game.GameManager.SetWorldToLoad(_otherFile);

        Assert.Equal("Other", Play(GameStartMode.FullGame).Name);

        Assert.True(_service.TryStopPlay());
        AssertEditing();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InTheOpenWorld_TheWorldTheGameAsksForInOnStart_IsIgnoredAndLogged(bool asObject)
    {
        var asked = HeadlessGameRig.NewWorld("Asked", "Camera");
        _onStart = game =>
        {
            if (asObject)
            {
                game.GameManager.SetWorldToLoad(asked);
            }
            else
            {
                game.GameManager.SetWorldToLoad(_otherFile);
            }
        };

        Assert.Equal("Edited", Play(GameStartMode.OpenWorld).Name);

        Assert.Contains(_logger.Infos, info => info.Contains("open world 'Edited'") && info.Contains(asObject ? "'Asked'" : "Other.world"));
        Assert.True(_service.TryStopPlay());
        AssertEditing();
    }

    [Fact]
    public void AFullGameWithoutFirstWorld_IsRefused_AndTheErrorNamesTheSetting()
    {
        GameSettings.ProjectSettings.FirstWorldLoaded = string.Empty;

        Assert.False(_service.TryStartPlay(new EditorPlayOptions { Mode = GameStartMode.FullGame }));

        Assert.Contains("FirstWorldLoaded", Assert.Single(_logger.Errors));
        Assert.Equal(1, Assert.Single(_instances).Shutdowns);
        AssertEditing();
    }

    [Theory]
    [InlineData(GameStartMode.FullGame)]
    [InlineData(GameStartMode.OpenWorld)]
    public void AGameThatFailsToStart_LeavesTheEditorAsItWas_AndCanBePlayedAgain(GameStartMode mode)
    {
        _onStart = game =>
        {
            game.GameManager.SetWorldToLoad(_otherFile);
            game.GameManager.TimeScale = 0.5f;
            throw new InvalidOperationException("no track");
        };

        Assert.False(_service.TryStartPlay(new EditorPlayOptions { Mode = mode }));

        Assert.Contains("no track", Assert.Single(_logger.Errors));
        Assert.Equal(1, Assert.Single(_instances).Shutdowns);
        AssertEditing();
        Assert.Equal(["started", "stopped"], _events);

        _onStart = null;
        Play(mode);
        Assert.True(_service.TryStopPlay());
        AssertEditing();
    }

    [Fact]
    public void AnUnknownWorld_ThenStop_ClearsTheWorldItReplaced_AndRestoresTheEditedOne()
    {
        var played = Play(GameStartMode.FullGame);
        _rig.Manager.SetWorldToLoad("missing.world");
        var error = Assert.Throws<InvalidOperationException>(_rig.UpdateWorld);
        Assert.Contains("missing.world", error.Message);

        Assert.True(_service.TryStopPlay());

        Assert.Empty(played.Entities);
        Assert.Equal(1, _instances[0].Shutdowns);
        AssertEditing();
    }

    [Fact]
    public void AnUnknownFirstWorld_ThenStop_RestoresTheEditedWorld()
    {
        GameSettings.ProjectSettings.FirstWorldLoaded = "missing.world";
        Assert.True(_service.TryStartPlay(new EditorPlayOptions { Mode = GameStartMode.FullGame }));
        Assert.Null(_controller.PlayWorld);
        Assert.Throws<InvalidOperationException>(_rig.UpdateWorld);

        Assert.True(_service.TryStopPlay());

        AssertEditing();
    }

    [Fact]
    public void AStopBeforeTheFirstUpdate_ClearsNothingOfTheEditedWorld()
    {
        Assert.True(_service.TryStartPlay());
        Assert.True(_service.TryStopPlay());

        AssertEditing();
    }

    [Fact]
    public void TwoSessions_HaveTheirOwnGameInstance()
    {
        Play(GameStartMode.FullGame);
        Assert.True(_service.TryStopPlay());
        AssertEditing();
        Play(GameStartMode.OpenWorld);
        Assert.True(_service.TryStopPlay());

        AssertEditing();
        Assert.Equal(2, _instances.Count);
        Assert.All(_instances, instance => Assert.Equal(1, instance.Shutdowns));
    }

    [Fact]
    public void AStepThatFails_IsLogged_AndTheNextOnesRun()
    {
        _onShutdown = () => throw new InvalidOperationException("still busy");
        var played = Play(GameStartMode.FullGame);

        Assert.True(_service.TryStopPlay());

        Assert.Contains(_logger.Errors, error => error.Contains("still busy"));
        Assert.Empty(played.Entities);
        AssertEditing();
    }

    [Fact]
    public void ThePause_IsTheOneOfTheSimulationClock_AndLeavesTheTimeScaleOfTheGame()
    {
        Play(GameStartMode.FullGame);
        _rig.Manager.TimeScale = 0.3f;

        Assert.True(_service.TryPause());
        Assert.True(_rig.Game.SimulationClock.IsPaused);
        Assert.Equal(0.3f, _rig.Manager.TimeScale);
        long frame = _rig.Manager.LastFrameTime.FrameIndex;
        _rig.Update();
        Assert.Equal(frame, _rig.Manager.LastFrameTime.FrameIndex);

        Assert.True(_service.TryResume());
        Assert.False(_rig.Game.SimulationClock.IsPaused);
        Assert.Equal(0.3f, _rig.Manager.TimeScale);

        Assert.True(_service.TryPause());
        Assert.True(_service.TryStopPlay());
        AssertEditing();
    }

    [Fact]
    public void APauseAskedToTheToolOrTheClock_IsTheStateOfTheService()
    {
        Play(GameStartMode.FullGame);
        var states = new List<EditorPlayModeState>();
        _service.StateChanged += (_, e) => states.Add(e.NewState);

        SetTool("time.pause", DebugToolValue.Toggle(true));
        Assert.Equal(EditorPlayModeState.Paused, _service.State);
        SetTool("time.pause", DebugToolValue.Toggle(false));
        Assert.Equal(EditorPlayModeState.Playing, _service.State);
        _rig.Game.SimulationClock.RequestSteps(1);
        Assert.Equal(EditorPlayModeState.Paused, _service.State);
        Assert.True(_service.TryResume());

        Assert.Equal(
            [EditorPlayModeState.Paused, EditorPlayModeState.Playing, EditorPlayModeState.Paused, EditorPlayModeState.Playing],
            states);
    }

    [Fact]
    public void AStep_PausesTheSessionAndAsksTheClockForOneFrame_AndIsRefusedWhileEditing()
    {
        Assert.False(_service.TryStep());
        Play(GameStartMode.FullGame);

        Assert.True(_service.TryStep());

        Assert.Equal(EditorPlayModeState.Paused, _service.State);
        Assert.Equal(1, _rig.Game.SimulationClock.PendingSteps);
        Assert.True(_service.TryStopPlay());
        Assert.Equal(0, _rig.Game.SimulationClock.PendingSteps);
        AssertEditing();
    }

    [Fact]
    public void AGameThatPausesAsItStarts_IsShownPaused()
    {
        _onStart = game => game.SimulationClock.Pause();

        Assert.True(_service.TryStartPlay(new EditorPlayOptions { Mode = GameStartMode.FullGame }));

        Assert.Equal(EditorPlayModeState.Paused, _service.State);
        Assert.True(_service.TryStopPlay());
        AssertEditing();
    }

    [Fact]
    public void Stop_GivesBackWhatTheToolsChanged_AndLeavesTheProjectAlone()
    {
        var volumes = AddPhysicsVolumes();
        var files = ProjectFiles();
        var history = (EditorHistoryService.Current.CanUndo, EditorHistoryService.Current.UndoDescription);
        Play(GameStartMode.FullGame);
        Assert.True(_rig.Game.DebugTools.IsEnabled);
        Assert.False(volumes.DisplayPhysics);

        SetTool("physics.debug_draw", DebugToolValue.Toggle(true));
        SetTool("time.speed", DebugToolValue.Number(0.25f));
        SetTool("camera.free", DebugToolValue.Toggle(true));
        SetTool("time.pause", DebugToolValue.Toggle(true));
        Assert.True(_service.TryStopPlay());

        AssertEditing();
        Assert.True(volumes.DisplayPhysics);
        Assert.False(_rig.Game.DebugTools.IsEnabled);
        Assert.False(_rig.Game.FreeCamera.IsOn);
        Assert.Null(_view.ViewpointOverride);
        Assert.Equal(files, ProjectFiles());
        Assert.Equal(history, (EditorHistoryService.Current.CanUndo, EditorHistoryService.Current.UndoDescription));
    }

    [Fact]
    public void ClosingTheEditorDuringPlay_LetsTheClockAndTheToolsGo()
    {
        var volumes = AddPhysicsVolumes();
        Play(GameStartMode.FullGame);
        SetTool("time.pause", DebugToolValue.Toggle(true));
        int changes = 0;
        _controller.PausedChanged += _ => changes++;

        _controller.ReleaseDebugTools();

        Assert.False(_rig.Game.SimulationClock.IsPaused);
        Assert.True(volumes.DisplayPhysics);
        Assert.False(_rig.Game.DebugTools.IsEnabled);
        _rig.Game.SimulationClock.Pause();
        Assert.Equal(0, changes);
    }

    [Fact]
    public void AStartThatFails_GivesTheToolsBackToo()
    {
        var volumes = AddPhysicsVolumes();
        _onStart = game =>
        {
            game.SimulationClock.Pause();
            game.SimulationClock.Speed = 0.5f;
            throw new InvalidOperationException("no track");
        };

        Assert.False(_service.TryStartPlay(new EditorPlayOptions { Mode = GameStartMode.FullGame }));

        AssertEditing();
        Assert.True(volumes.DisplayPhysics);
        Assert.False(_rig.Game.DebugTools.IsEnabled);
    }

    private PhysicsDebugViewRendererComponent AddPhysicsVolumes()
    {
        var volumes = new PhysicsDebugViewRendererComponent(_rig.Game);
        _rig.Set(typeof(CasaEngineGame), "<PhysicsDebugViewRendererComponent>k__BackingField", volumes);
        volumes.DisplayPhysics = true;
        return volumes;
    }

    private void SetTool(string id, DebugToolValue value)
    {
        Assert.True(_rig.Game.DebugTools.TryFind(id, out var tool), id);
        var result = _rig.Game.DebugTools.TrySet(tool, value);
        Assert.True(result.Succeeded, result.Error);
    }

    private string[] ProjectFiles()
        => Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).Order()
            .Select(file => file + "|" + File.ReadAllText(file)).ToArray();

    [Fact]
    public void AWorldOpenedInTheSameFrame_IsLoadedBeforeItIsSetAside()
    {
        _rig.Manager.SetWorldToLoad(_otherFile);

        var played = Play(GameStartMode.OpenWorld);

        Assert.Equal(("Other", 1f), (played.Name, X(played)));
        Assert.Equal("Hero", Hero(_controller.HeldEditWorld).Name);
        Assert.True(_service.TryStopPlay());
        Assert.Equal("Other", _rig.Manager.CurrentWorld.Name);
        Assert.NotEmpty(_rig.Manager.CurrentWorld.Entities);
    }

    [Fact]
    public void TheSavesOfTheEditor_FollowTheOpenProject_DuringPlayAndAfterStop()
    {
        string root = Path.Combine(_folder, "local");
        string nameBefore = GameSettings.ProjectSettings.ProjectName;
        string projectBefore = EngineEnvironment.ProjectPath;
        GameSettings.ProjectSettings.ProjectName = "CasaEngineEditorPlayTest";
        var saves = new SaveGameService(new SaveGameFileStorage(() => root, () => GameSettings.ProjectSettings.ProjectName));
        EditorGameSessionService.SeparateSaveGames(saves);
        try
        {
            // Paths only: the tests never write in the LocalApplicationData of the machine.
            EngineEnvironment.ProjectPath = Path.Combine(_folder, "A");
            string outsidePlay = saves.ResolveFolderPath();
            Play(GameStartMode.OpenWorld);
            string duringPlay = saves.ResolveFolderPath();
            Assert.True(_service.TryStopPlay());
            string afterStop = saves.ResolveFolderPath();
            EngineEnvironment.ProjectPath = Path.Combine(_folder, "B");
            string otherProject = saves.ResolveFolderPath();

            Assert.Contains("CasaEngineEditorPlayTest.editor-play-", outsidePlay);
            Assert.Equal(outsidePlay, duringPlay);
            Assert.Equal(outsidePlay, afterStop);
            Assert.Contains("CasaEngineEditorPlayTest.editor-play-", otherProject);
            Assert.NotEqual(outsidePlay, otherProject);
            Assert.False(Directory.Exists(root));
        }
        finally
        {
            GameSettings.ProjectSettings.ProjectName = nameBefore;
            EngineEnvironment.ProjectPath = projectBefore;
        }
    }

    private AudioMixerDocument NewMixerDocument()
    {
        var document = new AudioMixerDocument(AudioMixerAsset.CreateDefault("Mixer"), "Mixer.audioMixer",
            new AudioMixerAssetApplier(_rig.Game.AudioSystemComponent.Service), command => command.Execute());
        document.ApplyToLive();
        _controller.OutsideEditorMutes = step => AudioMixerDocument.RunWithoutLiveMutes([document], step);
        return document;
    }

    private bool IsBusMuted(string bus) => _rig.Game.AudioSystemComponent.Mixer.GetBus(bus).IsMuted;

    [Fact]
    public void ASoloReleasedDuringPlay_LeavesNoBusMutedAfterStop()
    {
        var document = NewMixerDocument();
        document.SetSolo(AudioBusNames.Sfx, true);
        Assert.True(IsBusMuted(AudioBusNames.Music));

        Play(GameStartMode.OpenWorld);
        Assert.True(IsBusMuted(AudioBusNames.Music));
        document.SetSolo(AudioBusNames.Sfx, false);
        Assert.True(_service.TryStopPlay());

        Assert.False(IsBusMuted(AudioBusNames.Music));
        Assert.False(IsBusMuted(AudioBusNames.Voice));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheMutesOfTheAuthorDuringPlay_AreKept_AndTheOnesOfTheGameUndone(bool isSetBeforePlay)
    {
        var document = NewMixerDocument();
        if (isSetBeforePlay)
        {
            document.SetMute(AudioBusNames.Voice, true);
        }

        _onStart = game => game.AudioSystemComponent.Mixer.GetBus(AudioBusNames.Ui).IsMuted = true;
        Play(GameStartMode.FullGame);
        if (!isSetBeforePlay)
        {
            document.SetMute(AudioBusNames.Voice, true);
        }

        Assert.True(_service.TryStopPlay());

        Assert.True(IsBusMuted(AudioBusNames.Voice));
        Assert.False(IsBusMuted(AudioBusNames.Ui));
        document.SetMute(AudioBusNames.Voice, false);
        Assert.False(IsBusMuted(AudioBusNames.Voice));
    }

    [Fact]
    public void TheEditor_GivesItsSessionsTheMutesOfItsOpenMixerDocuments()
    {
        var document = NewMixerDocument();
        document.SetMute(AudioBusNames.Voice, true);
        var panel = (AudioMixerPanel)RuntimeHelpers.GetUninitializedObject(typeof(AudioMixerPanel));
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(AudioMixerPanel).GetField("_document", fields)!.SetValue(panel, document);
        using var editor = new UninitializedGameEditor();
        editor.Set("_audioMixerPanels", new Dictionary<string, AudioMixerPanel> { ["mixer"] = panel });

        typeof(GameEditor).GetProperty("PlayModeService", fields)!.GetValue(editor.Instance);
        var controller = (EditorPlaySessionController)typeof(GameEditor).GetField("_playSessionController", fields)!.GetValue(editor.Instance)!;
        bool? mutedInside = null;
        controller.OutsideEditorMutes(() => mutedInside = IsBusMuted(AudioBusNames.Voice));

        Assert.False(mutedInside);
        Assert.True(IsBusMuted(AudioBusNames.Voice));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheMuteOfTheGame_IsGone_AfterStopAndAfterClosingTheEditor(bool closesTheEditor)
    {
        bool mutedBefore = GameSettings.ProjectSettings.IsAudioMuted;
        _onStart = game => game.AudioSystemComponent.IsMuted = true;
        try
        {
            Play(GameStartMode.FullGame);
            Assert.True(_rig.Game.AudioSystemComponent.IsMuted);

            EndTheSession(closesTheEditor);

            Assert.False(_rig.Game.AudioSystemComponent.IsMuted);
            Assert.Equal(mutedBefore, GameSettings.ProjectSettings.IsAudioMuted);
        }
        finally
        {
            GameSettings.ProjectSettings.IsAudioMuted = mutedBefore;
        }
    }

    [Fact]
    public void AGameThatMutesThenFailsToStart_LeavesNoMute()
    {
        _onStart = game =>
        {
            game.AudioSystemComponent.IsMuted = true;
            throw new InvalidOperationException("start failed");
        };

        Assert.False(_service.TryStartPlay(new EditorPlayOptions { Mode = GameStartMode.FullGame }));

        Assert.False(_rig.Game.AudioSystemComponent.IsMuted);
        Assert.False(GameSettings.ProjectSettings.IsAudioMuted);
    }

    [Fact]
    public void ClosingTheEditorDuringASession_EndsTheGame_ThenClearsTheEditedWorld()
    {
        var played = Play(GameStartMode.FullGame);
        _logger.Infos.Clear();

        EditorPlaySessionController.CloseWorlds(_controller, _rig.Game);

        Assert.Equal(1, Assert.Single(_instances).Shutdowns);
        Assert.Empty(played.Entities);
        Assert.Empty(_edited.Entities);
        Assert.Null(_rig.Game.Host);
        Assert.Null(_controller.HeldEditWorld);
        Assert.Empty(_logger.Errors);
        Assert.Equal(
            [$"{EditorWorldSleepService.ClosedWorldTracePrefix}play world 'Other'.", $"{EditorWorldSleepService.ClosedWorldTracePrefix}edit world 'Edited'."],
            _logger.Infos.Where(info => info.StartsWith(EditorWorldSleepService.ClosedWorldTracePrefix, StringComparison.Ordinal)));
    }

    [Fact]
    public void TheGesture_ThenTheScripts_ThenTheCopy_ThenTheStartOfTheGame()
    {
        // The order of GameEditor.StartPlayMode; HandleEditingLifecycleTests checks that the gesture goes before the scripts.
        var steps = new List<string>();
        _onStart = _ => steps.Add($"start, held at {X(_controller.HeldEditWorld)}");
        var lifecycle = new HandleEditingLifecycle(new EditorHistoryService(), new PendingSharedAssetEdits());

        Assert.False(lifecycle.TryStartPlay(() => false, () => _service.TryStartPlay()));
        Assert.Empty(_instances);
        Assert.Equal(EditorPlayModeState.Editing, _service.State);
        Assert.Same(_edited, _rig.Manager.CurrentWorld);
        Assert.False(_edited.IsAsleep);

        Assert.True(lifecycle.TryStartPlay(
            () =>
            {
                Assert.Empty(_instances);
                Hero(_edited).RootComponent.LocalPosition = new Vector3(6, 0, 0);
                steps.Add("scripts");
                return true;
            },
            () => _service.TryStartPlay()));
        _rig.UpdateWorld();

        Assert.Equal(["scripts", "start, held at 6"], steps);
        Assert.Equal(6f, X(_rig.Manager.CurrentWorld));
        Assert.True(_service.TryStopPlay());
    }

    [Fact]
    public void TheWorldsToClose_DuringASession_AreTheEditedOneAndTheOneOfTheGame()
    {
        var played = Play(GameStartMode.FullGame);

        Assert.Equal((_edited, played), _controller.GetWorldsToClose(_rig.Manager));
    }

    [Theory]
    [InlineData(GameStartMode.FullGame)]
    [InlineData(GameStartMode.OpenWorld)]
    public void AnotherProjectChosenDuringASession_EndsItFirst(GameStartMode mode)
    {
        var played = Play(mode);
        bool isRun = false;

        GameEditor.RunProjectAction(
            () =>
            {
                isRun = true;
                Assert.Empty(played.Entities);
                AssertEditing();
            },
            () => _service.IsPlaySessionActive,
            () => _service.TryStopPlay());

        Assert.True(isRun);
    }

    [Fact]
    public void AnotherProject_IsRefused_WhenTheSessionDoesNotStop()
    {
        bool isRun = false;

        GameEditor.RunProjectAction(() => isRun = true, () => true, () => { });

        Assert.False(isRun);
        Assert.Contains("project", Assert.Single(_logger.Errors));
    }

    [Theory]
    [InlineData(GameStartMode.FullGame, false)]
    [InlineData(GameStartMode.OpenWorld, false)]
    [InlineData(GameStartMode.FullGame, true)]
    [InlineData(GameStartMode.OpenWorld, true)]
    public void TheWorldsTheGameLeft_AreClearedOnce_WhenTheSessionEnds(GameStartMode mode, bool closesTheEditor)
    {
        GameSettings.ProjectSettings.FirstWorldLoaded = _editedFile;
        var played = Play(mode);
        played.Sleep();
        var own = HeadlessGameRig.NewWorld("Own", "Camera");
        _rig.Manager.SetWorldToLoad(own);
        _rig.UpdateWorld();
        // The game may still resume it.
        Assert.NotEmpty(played.Entities);

        EndTheSession(closesTheEditor);

        Assert.Empty(played.Entities);
        Assert.Empty(own.Entities);
        Assert.True(played.IsCleared);
        Assert.Empty(_logger.Errors);
        if (!closesTheEditor)
        {
            AssertEditing();
        }
    }

    [Fact]
    public void AWorldTheGameLeft_CanBeResumed_AndClearedByTheGameItself()
    {
        World? played = null;
        _onShutdown = () => played!.Clear();
        played = Play(GameStartMode.OpenWorld);
        played.Sleep();
        var own = HeadlessGameRig.NewWorld("Own", "Camera");
        _rig.Manager.SetWorldToLoad(own);
        _rig.UpdateWorld();

        _rig.Manager.ResumeWorld(played);
        _rig.UpdateWorld();
        Assert.Same(played, _rig.Manager.CurrentWorld);
        Assert.NotEmpty(played.Entities);
        played.Sleep();
        _rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("Last", "Camera"));
        _rig.UpdateWorld();

        Assert.True(_service.TryStopPlay());
        Assert.Empty(played.Entities);
        Assert.Empty(own.Entities);
        Assert.Empty(_logger.Errors);
        AssertEditing();
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void TheTimeScaleTheGameWritesDuringThePause_IsKept(float written)
    {
        Play(GameStartMode.FullGame);
        _rig.Manager.TimeScale = 0.3f;
        Assert.True(_service.TryPause());
        _rig.Manager.TimeScale = written;

        Assert.True(_service.TryResume());

        Assert.Equal(written, _rig.Manager.TimeScale);
        Assert.True(_service.TryStopPlay());
        AssertEditing();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutAnOpenWorld_TheFullGameIsPlayed_AndStopGivesNoWorldBack(bool isAskedInOnStart)
    {
        _rig.Manager.DetachCurrentWorld();
        if (isAskedInOnStart)
        {
            GameSettings.ProjectSettings.FirstWorldLoaded = string.Empty;
            _onStart = game => game.GameManager.SetWorldToLoad(_otherFile);
        }

        var played = Play(GameStartMode.FullGame);
        Assert.Equal("Other", played.Name);

        Assert.True(_service.TryStopPlay());

        Assert.Empty(played.Entities);
        Assert.Null(_rig.Manager.CurrentWorld);
        Assert.False(_rig.Manager.HasPendingWorldLoad);
        Assert.Null(_rig.Game.Host);
        Assert.Same(GameplayExecutionPolicies.EditorPreview, _rig.Game.ExecutionPolicy);
        Assert.Empty(_logger.Errors);
        Assert.DoesNotContain(_logger.Infos, info => info.Contains("edit world restored"));
        Assert.Equal(["started", "stopped"], _events);
        Play(GameStartMode.FullGame);
        Assert.True(_service.TryStopPlay());
    }

    [Fact]
    public void WithoutAnOpenWorld_TheOpenWorldIsRefused()
    {
        _rig.Manager.DetachCurrentWorld();

        Assert.False(_service.TryStartPlay());

        Assert.Empty(_instances);
        Assert.Null(_rig.Manager.CurrentWorld);
    }

    [Fact]
    public void AnExitAskedByTheGame_StopsTheSession_AtTheEndOfTheUpdateOfTheEditor()
    {
        using var editor = NewEditorOfTheSession();
        var played = Play(GameStartMode.FullGame);
        _rig.Game.RequestExit();

        editor.Update();

        Assert.Empty(played.Entities);
        AssertEditing();
        Assert.Contains(_logger.Infos, info => info.Contains("asked to exit"));
    }

    [Fact]
    public void TheHistory_IsSuspendedWhileTheSessionRuns()
    {
        using var editor = NewEditorOfTheSession();
        _controller.SessionStarted += () => editor.Call("OnPlaySessionStarted");
        _controller.SessionStopped += () => editor.Call("OnPlaySessionStopped");
        try
        {
            Play(GameStartMode.OpenWorld);
            Assert.True(EditorHistoryService.Current.IsSuspended);

            Assert.True(_service.TryStopPlay());
            Assert.False(EditorHistoryService.Current.IsSuspended);
        }
        finally
        {
            EditorHistoryService.Current.IsSuspended = false;
        }
    }

    /// <summary>The editor of this session, without window, panel nor hosted runtime of its own.</summary>
    private UninitializedGameEditor NewEditorOfTheSession()
    {
        var editor = new UninitializedGameEditor();
        editor.Set("_playSessionController", _controller);
        editor.Set("_playModeService", _service);
        editor.PrepareUpdate();
        return editor;
    }

    private void EndTheSession(bool closesTheEditor)
    {
        if (closesTheEditor)
        {
            EditorPlaySessionController.CloseWorlds(_controller, _rig.Game);
        }
        else
        {
            Assert.True(_service.TryStopPlay());
        }
    }
}
