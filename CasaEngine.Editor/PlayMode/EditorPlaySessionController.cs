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
    private World _playWorld;
    private float _timeScaleBeforePause = 1f;

    /// <summary>The world the game shows now, or null: no session runs, or its first world is not loaded by name yet.</summary>
    public World PlayWorld => _host != null ? _gameProvider()?.GameManager.CurrentWorld : _playWorld;

    /// <summary>The host of the running session, or null.</summary>
    internal EditorGameHost Host => _host;

    /// <summary>Edit world set aside while the session runs; restored on stop.</summary>
    internal World HeldEditWorld => _editWorld;

    public event Action SessionStarted;
    public event Action SessionStopped;

    /// <param name="gameProvider">Gives the game the editor hosts, or null.</param>
    /// <param name="hostFactory">Makes the host of a session, before anything changes in the view that shows the game.</param>
    public EditorPlaySessionController(Func<CasaEngineGame> gameProvider, Func<GameStartMode, EditorGameHost> hostFactory = null)
    {
        ArgumentNullException.ThrowIfNull(gameProvider);
        _gameProvider = gameProvider;
        _hostFactory = hostFactory;
    }

    public bool StartSession() => StartSession(EditorPlayOptions.Default);

    /// <summary>
    /// Starts the game. A copy of the edit world that cannot be made goes up and changes nothing; any later failure, in the start of
    /// the game instance for example, is logged and the editor is back to what it was.
    /// </summary>
    public bool StartSession(EditorPlayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var game = _gameProvider();
        if (game?.GameManager.CurrentWorld == null)
        {
            Logs.WriteWarning("Play mode: no world is loaded in the editor runtime.");
            return false;
        }

        if (_hostFactory == null)
        {
            return StartSessionWithoutHost(game, game.GameManager.CurrentWorld);
        }

        if (EditorGameSessionService.HasPendingWorld(game))
        {
            // The world was opened in this frame: it is loaded before it is copied and set aside.
            game.GameManager.UpdateWorld(new GameTime());
        }

        var editWorld = game.GameManager.CurrentWorld;
        var copy = EditorWorldPlaySnapshot.Capture(editWorld);
        var host = _hostFactory(options.Mode);

        _editWorld = editWorld;
        _host = host;
        _timeScaleBeforePause = 1f;
        try
        {
            // The edit world sleeps from the moment it is set aside, before any world of the game takes its place: only one world
            // has an active listener. The game starts without a world, as with the launcher.
            EditorWorldSleepService.Sleep(editWorld);
            EditorGameSessionService.DetachCurrentWorld(game);

            game.ExecutionPolicy = options.Mode == GameStartMode.FullGame
                ? GameplayExecutionPolicies.EditorFullGame
                : GameplayExecutionPolicies.EditorSimulation;
            EditorGameSessionService.Begin(game, host);
            EditorGameSessionService.ReplaceWorldFile(game, editWorld.FileName, () => EditorWorldPlaySnapshot.CreatePlayWorld(copy, editWorld.FileName));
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

    // The session as it was before the host exists; the editor gives a host from task 5.3.
    private bool StartSessionWithoutHost(CasaEngineGame game, World editWorld)
    {
        var playWorld = EditorWorldPlaySnapshot.CreatePlayWorld(editWorld);
        _editWorld = editWorld;
        _playWorld = playWorld;

        // The edit world sleeps from the moment it is set aside, before the play world takes its place: only one world
        // has an active listener, and the voices and registrations of the edit world are given back.
        EditorWorldSleepService.Sleep(editWorld);

        game.ExecutionPolicy = GameplayExecutionPolicies.EditorSimulation;
        game.GameManager.TimeScale = 1f;
        game.GameManager.SetWorldToLoad(_playWorld);

        Logs.WriteInfo($"Play mode started on world '{_playWorld.Name}'.");
        SessionStarted?.Invoke();
        return true;
    }

    /// <summary>
    /// Ends the game and gives the editor back what it had: each step is tried, a failure is logged and the next one runs.
    /// </summary>
    public void StopSession()
    {
        if (_host == null)
        {
            StopSessionWithoutHost();
            return;
        }

        var game = _gameProvider();
        var editWorld = _editWorld;

        EndGame(game, editWorld);

        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;

        // The edit world wakes once the worlds of the game are cleared (their listener is gone), then it is current again.
        Try("wake the edited world", () => EditorWorldSleepService.Wake(editWorld));
        Try("restore the edited world", () => game.GameManager.RestoreWorld(editWorld));
        Try("give the view back", _host.ReleaseView);

        _host = null;
        _editWorld = null;

        Logs.WriteInfo("Play mode stopped, edit world restored.");
        SessionStopped?.Invoke();
    }

    /// <summary>The sounds, the worlds, the instance and the services of the game; never the edit world.</summary>
    private static void EndGame(CasaEngineGame game, World editWorld)
    {
        // Every game sound dies with the session, including the ones no world owns.
        // The Editor bus is spared: an asset preview must survive Stop.
        Try("stop the sounds", () => game.AudioSystemComponent?.Service.StopAllExceptBus(AudioBusNames.Editor));

        // The start failed before the edit world was set aside: the end of the session would clear it.
        if (ReferenceEquals(game.GameManager.CurrentWorld, editWorld))
        {
            EditorGameSessionService.DetachCurrentWorld(game);
        }

        EditorGameSessionService.RestoreWorldFiles(game);
        EditorGameSessionService.End(game);
    }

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

    private void StopSessionWithoutHost()
    {
        var game = _gameProvider();
        try
        {
            // Every game sound dies with the session, including the ones no world owns.
            // The Editor bus is spared: an asset preview must survive Stop.
            game?.AudioSystemComponent?.Service.StopAllExceptBus(AudioBusNames.Editor);
            _playWorld?.Clear();
        }
        finally
        {
            if (game != null)
            {
                game.GameManager.TimeScale = 1f;
                game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            }

            // The edit world wakes after the play world was cleared (its listener is gone), then it is current again.
            // Restoring runs even if waking fails.
            try
            {
                if (_editWorld != null)
                {
                    EditorWorldSleepService.Wake(_editWorld);
                }
            }
            finally
            {
                if (game != null && _editWorld != null)
                {
                    game.GameManager.RestoreWorld(_editWorld);
                }
            }

            _playWorld = null;
            _editWorld = null;

            Logs.WriteInfo("Play mode stopped, edit world restored.");
            SessionStopped?.Invoke();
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

        if (controller?._playWorld != null && controller._editWorld != null)
        {
            return (controller._editWorld, controller._playWorld);
        }

        return (gameManager?.CurrentWorld, null);
    }

    /// <inheritdoc cref="GetWorldsToClose(EditorPlaySessionController, GameManager)"/>
    internal (World EditWorld, World PlayWorld) GetWorldsToClose(GameManager gameManager)
        => GetWorldsToClose(this, gameManager);

    /// <summary>
    /// Forgets the worlds held for the session without waking or restoring anything: the editor has just cleared them when it
    /// closes, so a later stop finds nothing to restore.
    /// </summary>
    internal void ReleaseWorlds()
    {
        _playWorld = null;
        _editWorld = null;
        _host = null;
    }

    public void SetPaused(bool paused)
    {
        var game = _gameProvider();
        if (game == null)
        {
            return;
        }

        // A slow motion of the game goes on after the pause.
        if (paused)
        {
            _timeScaleBeforePause = game.GameManager.TimeScale;
        }

        game.GameManager.TimeScale = paused ? 0f : _timeScaleBeforePause;

        // A time scale of zero freezes the simulation but not the audio hardware: the voices
        // have to be paused explicitly. The Editor bus keeps playing.
        var audioService = game.AudioSystemComponent?.Service;
        if (paused)
        {
            audioService?.PauseAllExceptBus(AudioBusNames.Editor);
        }
        else
        {
            audioService?.ResumeAllExceptBus(AudioBusNames.Editor);
        }
    }
}
