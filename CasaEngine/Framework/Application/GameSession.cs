using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.CellularLayers;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Rendering.ScrollingLayers;
using CasaEngine.Framework.SaveGames;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Media;

namespace CasaEngine.Framework.Application;

/// <summary>
/// A game that runs inside a host and ends without closing the process (the editor's play mode): what the session found when it
/// began, and the steps that give it back. The launcher has none, its process ends with the game.
/// </summary>
internal sealed class GameSession
{
    private readonly CasaEngineGame _game;
    private readonly AudioMixerSnapshot _mixer;
    private readonly float _soundVolume;
    private readonly float _musicVolume;
    private readonly bool _isMouseVisible;
    private readonly (AudioBus Bus, bool IsMuted)[] _busMutes;
    private readonly bool _isMusicPlayerMuted;
    private readonly bool _isProjectMuted;
    private readonly bool _isGlobalProjectMuted;
    private readonly SaveGameService _redirectedSaves;

    /// <param name="game">The game of the session.</param>
    /// <param name="saveGameFolder">Where the game saves during the session, or null for its own folder.</param>
    public GameSession(CasaEngineGame game, Func<string> saveGameFolder)
    {
        _game = game;
        _mixer = game.AudioSystemComponent?.Service.CaptureSnapshot();
        _soundVolume = SoundEffect.MasterVolume;
        _musicVolume = MediaPlayer.Volume;
        _isMouseVisible = game.IsMouseVisible;
        _busMutes = CaptureMutes(game.AudioSystemComponent?.Mixer);
        _isMusicPlayerMuted = MediaPlayer.IsMuted;
        _isProjectMuted = game.RuntimeContext.ProjectSettings.IsAudioMuted;
        _isGlobalProjectMuted = GameSettings.ProjectSettings.IsAudioMuted;

        if (saveGameFolder != null)
        {
            _redirectedSaves = game.SessionSaveGames;
            _redirectedSaves.BeginSessionFolder(saveGameFolder);
        }
    }

    /// <summary>
    /// Ends the game: its world, its instance, its views, then the services of the engine it used. A step that fails is logged and
    /// the next one runs.
    /// </summary>
    public void End()
    {
        var manager = _game.GameManager;

        Try("clear the current world", () => manager.CurrentWorld?.Clear());

        // Before the instance: a screen that closes may still read what the instance holds, and the window of the host.
        for (int i = manager.GameViews.Count - 1; i >= 0; i--)
        {
            var view = manager.GameViews[i];
            Try("close the screens of a view", () => CloseInterface(view));
        }

        Try("shut the game instance down", _game.ShutdownGameInstance);
        Try("forget the current world", () => manager.DetachCurrentWorld());
        ClearWorldsLeft(manager);
        Try("remove the views of the game", manager.RemoveCreatedGameViews);

        Try("reset the screens", manager.ScreenManager.Reset);
        Try("rearm the first screen", manager.RearmFirstScreen);
        Try("remove the window interface", _game.ClearWindowUI);
        Try("reset the screen effect", ResetScreenEffect);
        Try("reset the frozen frame", ResetFrozenFrame);
        Try("reset the screen transition", () => _game.ScreenTransitionComponent?.Service.Clear());
        Try("reset the scrolling layers", ResetScrollingLayers);
        Try("reset the cellular layers", ResetCellularLayers);
        Try("reset the effect quads", () => _game.EffectQuadComponent?.Service.Clear());
        Try("reset the screen feedback", () => _game.ScreenFeedbackComponent?.Service.Stop());
        Try("reset the time scale", () => manager.TimeScale = 1f);
        Try("stop the vibration", () => _game.OutputDevices?.StopVibration());
        Try("stop the music", () => _game.OutputDevices?.StopMusic());
        Try("restore the bus volumes", RestoreMixer);
        Try("restore the sound volume", () => SoundEffect.MasterVolume = _soundVolume);
        Try("restore the music volume", () => MediaPlayer.Volume = _musicVolume);
        Try("restore the bus mutes", RestoreMutes);
        Try("restore the mute of the music player", () => MediaPlayer.IsMuted = _isMusicPlayerMuted);
        Try("restore the audio mute of the project", RestoreProjectMute);
        Try("restore the mouse cursor", () => _game.IsMouseVisible = _isMouseVisible);

        // Last: the game may still save while its worlds and its instance end.
        Try("give the save games their folder back", () => _redirectedSaves?.EndSessionFolder());
    }

    /// <summary>The mute of every bus but the Editor one, which a snapshot of the mixer does not hold.</summary>
    private static (AudioBus Bus, bool IsMuted)[] CaptureMutes(AudioMixer mixer)
    {
        if (mixer == null)
        {
            return [];
        }

        var mutes = new List<(AudioBus, bool)>(mixer.Buses.Count);
        for (int i = 0; i < mixer.Buses.Count; i++)
        {
            var bus = mixer.Buses[i];
            if (!string.Equals(bus.Name, AudioBusNames.Editor, StringComparison.OrdinalIgnoreCase))
            {
                mutes.Add((bus, bus.IsMuted));
            }
        }

        return [.. mutes];
    }

    private void RestoreMutes()
    {
        for (int i = 0; i < _busMutes.Length; i++)
        {
            _busMutes[i].Bus.IsMuted = _busMutes[i].IsMuted;
        }
    }

    /// <summary>A game that mutes writes the settings the editor saves (ADR-0040).</summary>
    private void RestoreProjectMute()
    {
        _game.RuntimeContext.ProjectSettings.IsAudioMuted = _isProjectMuted;
        GameSettings.ProjectSettings.IsAudioMuted = _isGlobalProjectMuted;
    }

    /// <summary>
    /// The worlds the game replaced by a world of its own, which nobody cleared: after the shutdown of the instance, which may
    /// clear them itself (ADR-0293).
    /// </summary>
    private static void ClearWorldsLeft(GameManager manager)
    {
        foreach (var world in manager.TakeHostedWorlds())
        {
            if (!world.IsCleared)
            {
                Try($"clear the world '{world.Name}'", world.Clear);
            }
        }
    }

    private static void Try(string step, Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            Logs.WriteError($"End of the game session, could not {step}:");
            Logs.WriteException(exception);
        }
    }

    /// <summary>The main view belongs to the host: it stays, without an interface until the host gives it one.</summary>
    private static void CloseInterface(RenderView view)
    {
        var uiView = view.UIView;
        view.UIView = null;
        uiView?.Dispose();
    }

    private void ResetScreenEffect()
    {
        if (_game.ScreenEffectComponent is { } effect)
        {
            effect.ClearOverlayPicture();
            effect.Service.Clear();
            effect.Service.Layer = ScreenEffectLayer.BelowUI;
            effect.Service.SortOrder = null;
        }
    }

    private void ResetFrozenFrame()
    {
        if (_game.FrozenFrameComponent is { } frozenFrame)
        {
            frozenFrame.Service.Release();
            frozenFrame.Service.RetainLastFrame = false;
        }
    }

    private void ResetScrollingLayers()
    {
        if (_game.ScrollingLayerComponent is { } layers)
        {
            layers.Service.Clear();
            layers.Service.SetConfiguration(default(ScrollingLayerConfiguration));
        }
    }

    private void ResetCellularLayers()
    {
        if (_game.CellularLayerComponent is { } layers)
        {
            layers.Service.Clear();
            layers.Service.SetConfiguration(default(CellularLayerConfiguration));
            layers.ResetRandomSource();
        }
    }

    private void RestoreMixer()
    {
        if (_mixer != null)
        {
            _game.AudioSystemComponent.Service.ApplySnapshot(_mixer, 0f);
        }
    }
}
