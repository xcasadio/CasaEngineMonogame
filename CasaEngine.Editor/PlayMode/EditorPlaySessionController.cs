using System;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Editor.PlayMode;

/// <summary>
/// Editor-side implementation of a play session: plays a serialized copy of the edit
/// world under the EditorSimulation policy, and reinstalls the untouched edit world
/// when the session ends. The edit world is set aside without Clear(), so stopping
/// restores the exact editing state. While the session runs the edit world sleeps
/// (ADR-0259): its components are inactive and give back their listeners, voices and
/// registrations, and it wakes when the session stops.
/// </summary>
internal sealed class EditorPlaySessionController : IEditorPlaySessionController
{
    private readonly Func<CasaEngineGame> _gameProvider;
    private World _editWorld;
    private World _playWorld;

    public World PlayWorld => _playWorld;

    /// <summary>Edit world set aside while the session runs; restored on stop.</summary>
    internal World HeldEditWorld => _editWorld;

    public event Action SessionStarted;
    public event Action SessionStopped;

    public EditorPlaySessionController(Func<CasaEngineGame> gameProvider)
    {
        ArgumentNullException.ThrowIfNull(gameProvider);
        _gameProvider = gameProvider;
    }

    public bool StartSession()
    {
        var game = _gameProvider();
        var editWorld = game?.GameManager.CurrentWorld;
        if (editWorld == null)
        {
            Logs.WriteWarning("Play mode: no world is loaded in the editor runtime.");
            return false;
        }

        // The mapping first: a setting of the player may change its buttons.
        if (!TryLoadPlayerInputMappings(game))
        {
            return false;
        }

        if (!EditorUserSettingsSession.TryStart(game))
        {
            game.InputComponent?.PlayerInputMappings.Clear();
            return false;
        }

        World playWorld;
        try
        {
            playWorld = EditorWorldPlaySnapshot.CreatePlayWorld(editWorld);
        }
        catch
        {
            // No session begins, so no Stop would end its settings.
            EndUserSettings(game);
            throw;
        }

        _editWorld = editWorld;
        _playWorld = playWorld;

        // The edit world sleeps from the moment it is set aside, before the play world takes its place: only one world
        // has an active listener, and the voices and registrations of the edit world are given back.
        EditorWorldSleepService.Sleep(editWorld);

        game.ExecutionPolicy = GameplayExecutionPolicies.EditorSimulation;
        game.GameManager.TimeScale = 1f;

        // At the start and not at the stop, where the views may close their screens later than this controller.
        game.GameManager.ForgetScreenStates();
        game.GameManager.SetWorldToLoad(_playWorld);

        Logs.WriteInfo($"Play mode started on world '{_playWorld.Name}'.");
        SessionStarted?.Invoke();
        return true;
    }

    // False, with the reason in the log, when the project names a player input mapping it does not have or that is refused.
    private static bool TryLoadPlayerInputMappings(CasaEngineGame game)
    {
        if (game.InputComponent == null)
        {
            return true;
        }

        try
        {
            game.LoadPlayerInputMappings();
            return true;
        }
        catch (Exception exception) when (exception is InvalidDataException or InvalidOperationException or IOException)
        {
            Logs.WriteError($"Play mode: the player input mapping of the project is refused. {exception.Message}");
            return false;
        }
    }

    public void StopSession()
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
                EndUserSettings(game);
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

    // The output mode is a choice of the player: the previews of the editor stay in stereo (ADR-0405). The copies of the input
    // mapping belong to the session too, and are forgotten after the settings that change them (ADR-0408).
    private static void EndUserSettings(CasaEngineGame game)
    {
        if (game.AudioSystemComponent != null)
        {
            game.AudioSystemComponent.Service.OutputMode = AudioOutputMode.Stereo;
        }

        EditorUserSettingsSession.Stop();
        game.InputComponent?.PlayerInputMappings.Clear();
    }

    /// <summary>
    /// Chooses the worlds the editor clears when it closes (ADR-0259). During a play session: the edit world set aside by the
    /// controller (it sleeps, and is not the current world) and the play world. Otherwise, with no session or with no
    /// controller (it is created on demand, <paramref name="controller"/> is then null): the current world of
    /// <paramref name="gameManager"/> as the edit world and no play world. Either world is null when there is none.
    /// </summary>
    internal static (World EditWorld, World PlayWorld) GetWorldsToClose(EditorPlaySessionController controller, GameManager gameManager)
    {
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
    }

    public void SetPaused(bool paused)
    {
        var game = _gameProvider();
        if (game == null)
        {
            return;
        }

        game.GameManager.TimeScale = paused ? 0f : 1f;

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
