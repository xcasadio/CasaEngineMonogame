using System;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Editor.PlayMode;

/// <summary>
/// Editor-side implementation of a play session (ADR-0400): plays the open world or the
/// full game in the main viewport, and reinstalls the untouched edit world when the
/// session ends. The edit world is set aside without Clear(), so stopping restores the
/// exact editing state. While the session runs the edit world sleeps (ADR-0259): its
/// components are inactive and give back their listeners, voices and registrations, and
/// it wakes when the session stops. Each time the game loads that world, it gets a new
/// one made from the copy taken when the session started.
/// </summary>
internal sealed class EditorPlaySessionController : IEditorPlaySessionController
{
    private readonly Func<CasaEngineGame> _gameProvider;
    private readonly Func<GameStartMode, EditorGameHost> _hostFactory;
    private EditorGameHost _host;
    private World _editWorld;
    // What the debug tools of the game were before the session.
    private SimulationClock _clock;
    private bool _wereToolsEnabled;
    private bool? _werePhysicsVolumesShown;

    /// <summary>The world the game shows now, or null: no session runs, or its first world is not loaded by name yet.</summary>
    public World PlayWorld => _host != null ? _gameProvider()?.GameManager.CurrentWorld : null;

    /// <summary>The mode of the running session, or null.</summary>
    internal GameStartMode? Mode => _host?.Mode;

    /// <summary>The host of the running session, or null.</summary>
    internal EditorGameHost Host => _host;

    /// <summary>Edit world set aside while the session runs; restored on stop. Null too when no world was open.</summary>
    internal World HeldEditWorld => _editWorld;

    /// <summary>
    /// Runs a step that notes or restores the mixer with the mutes and solos of the open mixer documents taken off, so that the
    /// session neither notes them nor takes them away.
    /// </summary>
    internal Action<Action> OutsideEditorMutes { get; set; } = step => step();

    public event Action SessionStarted;
    public event Action SessionStopped;
    public event Action<bool> PausedChanged;

    /// <param name="gameProvider">Gives the game the editor hosts, or null.</param>
    /// <param name="hostFactory">Makes the host of a session, before anything changes in the view that shows the game.</param>
    public EditorPlaySessionController(Func<CasaEngineGame> gameProvider, Func<GameStartMode, EditorGameHost> hostFactory)
    {
        ArgumentNullException.ThrowIfNull(gameProvider);
        ArgumentNullException.ThrowIfNull(hostFactory);
        _gameProvider = gameProvider;
        _hostFactory = hostFactory;
    }

    public bool StartSession() => StartSession(EditorPlayOptions.Default);

    /// <summary>
    /// Starts the game; the full game needs no open world. A copy of the edit world that cannot be made goes up and changes nothing;
    /// any later failure, in the start of the game instance for example, is logged and the editor is back to what it was.
    /// </summary>
    public bool StartSession(EditorPlayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var game = _gameProvider();
        if (game != null && EditorGameSessionService.HasPendingWorld(game))
        {
            // The world was opened in this frame: it is loaded before it is copied and set aside.
            game.GameManager.UpdateWorld(new GameTime());
        }

        var editWorld = game?.GameManager.CurrentWorld;
        if (game == null || (editWorld == null && options.Mode != GameStartMode.FullGame))
        {
            Logs.WriteWarning("Play mode: no world is loaded in the editor runtime.");
            return false;
        }

        var copy = editWorld != null ? EditorWorldPlaySnapshot.Capture(editWorld) : null;
        var host = _hostFactory(options.Mode);

        _editWorld = editWorld;
        _host = host;
        try
        {
            BeginDebugTools(game);

            // The edit world sleeps from the moment it is set aside, before any world of the game takes its place: only one world
            // has an active listener. The game starts without a world, as with the launcher.
            if (editWorld != null)
            {
                EditorWorldSleepService.Sleep(editWorld);
                EditorGameSessionService.DetachCurrentWorld(game);
            }

            game.ExecutionPolicy = options.Mode == GameStartMode.FullGame
                ? GameplayExecutionPolicies.EditorFullGame
                : GameplayExecutionPolicies.EditorSimulation;
            OutsideEditorMutes(() => EditorGameSessionService.Begin(game, host));
            if (editWorld != null)
            {
                EditorGameSessionService.ReplaceWorldFile(game, editWorld.FileName, () => EditorWorldPlaySnapshot.CreatePlayWorld(copy, editWorld.FileName));
            }

            game.GameManager.TimeScale = 1f;

            SessionStarted?.Invoke();
            EditorGameSessionService.StartInstance(game, options);
            AskForFirstWorld(game, options.Mode, copy, editWorld);
        }
        catch (Exception exception)
        {
            Logs.WriteError($"Play mode failed to start, the editor is back to the edited world: {exception}");
            StopSession();
            return false;
        }

        Logs.WriteInfo(options.Mode == GameStartMode.FullGame
            ? $"Play mode started: full game, first world '{EditorGameSessionService.GetPendingWorldName(game)}'."
            : $"Play mode started on world '{editWorld.Name}'.");
        return true;
    }

    private static void AskForFirstWorld(CasaEngineGame game, GameStartMode mode, JObject copy, World editWorld)
    {
        string askedByTheGame = EditorGameSessionService.GetPendingWorldName(game);
        if (mode == GameStartMode.OpenWorld)
        {
            if (askedByTheGame != null)
            {
                Logs.WriteInfo($"Play mode: the open world '{editWorld.Name}' is played, not the world '{askedByTheGame}' the game asked for in OnStart.");
                EditorGameSessionService.DetachCurrentWorld(game);
            }

            game.GameManager.SetWorldToLoad(EditorWorldPlaySnapshot.CreatePlayWorld(copy, editWorld.FileName));
            return;
        }

        if (askedByTheGame != null)
        {
            return;
        }

        string firstWorld = GameSettings.ProjectSettings.FirstWorldLoaded;
        if (string.IsNullOrWhiteSpace(firstWorld))
        {
            throw new InvalidOperationException(
                "The full game has no first world: set FirstWorldLoaded in the project settings, or ask for a world in GameInstance.OnStart.");
        }

        game.GameManager.SetWorldToLoad(firstWorld);
    }

    /// <summary>
    /// Ends the game and gives the editor back what it had: each step is tried, a failure is logged and the next one runs.
    /// </summary>
    public void StopSession()
    {
        if (_host == null)
        {
            return;
        }

        var game = _gameProvider();
        var editWorld = _editWorld;

        // The session is ending: its pause is no longer news.
        if (_clock != null)
        {
            _clock.PausedChanged -= OnClockPausedChanged;
        }

        OutsideEditorMutes(() => EndGame(game, editWorld));
        EndDebugTools(game);

        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;

        // The edit world wakes once the worlds of the game are cleared (their listener is gone), then it is current again.
        if (editWorld != null)
        {
            Try("wake the edited world", () => EditorWorldSleepService.Wake(editWorld));
            Try("restore the edited world", () => game.GameManager.RestoreWorld(editWorld));
        }

        Try("give the view back", _host.ReleaseView);

        _host = null;
        _editWorld = null;

        Logs.WriteInfo(editWorld != null
            ? "Play mode stopped, edit world restored."
            : "Play mode stopped, no world is open.");
        SessionStopped?.Invoke();
    }

    /// <summary>
    /// The tools answer during the session, which starts running and without the physics volumes the editor shows. Before the
    /// scope of the session opens: its end gives the tools these values again.
    /// </summary>
    private void BeginDebugTools(CasaEngineGame game)
    {
        _wereToolsEnabled = game.DebugTools.IsEnabled;
        game.DebugTools.IsEnabled = true;

        _werePhysicsVolumesShown = game.PhysicsDebugViewRendererComponent?.DisplayPhysics;
        if (game.PhysicsDebugViewRendererComponent is { } volumes)
        {
            volumes.DisplayPhysics = false;
        }

        EditorGameSessionService.ResetSimulationClock(game);
        _clock = game.SimulationClock;
        _clock.PausedChanged += OnClockPausedChanged;
    }

    /// <summary>The time, the physics volumes and the tools as before the session; the end of the session did the camera.</summary>
    private void EndDebugTools(CasaEngineGame game)
    {
        Try("resume the time", () => EditorGameSessionService.ResetSimulationClock(game));
        Try("show the physics volumes as before", () =>
        {
            if (_werePhysicsVolumesShown is { } shown && game.PhysicsDebugViewRendererComponent is { } volumes)
            {
                volumes.DisplayPhysics = shown;
            }
        });
        Try("turn the debug tools off again", () => game.DebugTools.IsEnabled = _wereToolsEnabled);
        _clock = null;
    }

    /// <summary>
    /// For the editor closing during a session, which ends no session: stops listening to the clock and gives the tools back.
    /// </summary>
    internal void ReleaseDebugTools()
    {
        if (_host == null || _clock == null)
        {
            return;
        }

        _clock.PausedChanged -= OnClockPausedChanged;
        EndDebugTools(_gameProvider());
    }

    private void OnClockPausedChanged() => PausedChanged?.Invoke(_clock.IsPaused);

    /// <summary>The sounds, the worlds, the instance and the services of the game; never the edit world.</summary>
    private static void EndGame(CasaEngineGame game, World editWorld)
    {
        StopSounds(game);

        // The start failed before the edit world was set aside: the end of the session would clear it.
        if (ReferenceEquals(game.GameManager.CurrentWorld, editWorld))
        {
            EditorGameSessionService.DetachCurrentWorld(game);
        }

        EditorGameSessionService.RestoreWorldFiles(game);
        EditorGameSessionService.End(game);
    }

    // Every game sound dies with the session, including the ones no world owns.
    // The Editor bus is spared: an asset preview must survive Stop.
    private static void StopSounds(CasaEngineGame game)
        => Try("stop the sounds", () => game.AudioSystemComponent?.Service.StopAllExceptBus(AudioBusNames.Editor));

    private static void Try(string step, Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            Logs.WriteError($"Play mode stop, could not {step}: {exception}");
        }
    }

    /// <summary>
    /// Chooses the worlds the editor clears when it closes (ADR-0259). During a play session: the edit world set aside by the
    /// controller (it sleeps, and is not the current world) and the play world. Otherwise, with no session or with no
    /// controller (it is created on demand, <paramref name="controller"/> is then null): the current world of
    /// <paramref name="gameManager"/> as the edit world and no play world. Either world is null when there is none.
    /// </summary>
    internal static (World EditWorld, World PlayWorld) GetWorldsToClose(EditorPlaySessionController controller, GameManager gameManager)
    {
        if (controller?._host != null)
        {
            return (controller._editWorld, gameManager?.CurrentWorld);
        }

        return (gameManager?.CurrentWorld, null);
    }

    /// <inheritdoc cref="GetWorldsToClose(EditorPlaySessionController, GameManager)"/>
    internal (World EditWorld, World PlayWorld) GetWorldsToClose(GameManager gameManager)
        => GetWorldsToClose(this, gameManager);

    /// <summary>
    /// Ends the session, if one runs, and clears the worlds of the editor, which closes (ADR-0259): the game ends as on Stop, then
    /// the edit world is cleared without waking. A later stop finds nothing to restore.
    /// </summary>
    internal static void CloseWorlds(EditorPlaySessionController controller, CasaEngineGame game)
    {
        var (editWorld, playWorld) = GetWorldsToClose(controller, game?.GameManager);
        if (controller?._host != null)
        {
            // One line of the log per world cleared, as without a session.
            StopSounds(game);
            EditorWorldSleepService.CloseWorlds(null, playWorld);
            EditorGameSessionService.DetachCurrentWorld(game);
            EndGame(game, editWorld);
            controller._host = null;
            controller._editWorld = null;
        }

        EditorWorldSleepService.CloseWorlds(editWorld, null);
    }

    public void Step() => _gameProvider()?.SimulationClock.RequestSteps(1);

    // The clock freezes the simulation, its interface and its sounds; the time scale stays the one of the game (ADR-0486).
    public void SetPaused(bool paused)
    {
        var clock = _gameProvider()?.SimulationClock;
        if (paused)
        {
            clock?.Pause();
        }
        else
        {
            clock?.Resume();
        }
    }
}
