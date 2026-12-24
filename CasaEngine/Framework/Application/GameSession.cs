using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.CellularLayers;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Rendering.ScrollingLayers;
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

    public GameSession(CasaEngineGame game)
    {
        _game = game;
        _mixer = game.AudioSystemComponent?.Service.CaptureSnapshot();
        _soundVolume = SoundEffect.MasterVolume;
        _musicVolume = MediaPlayer.Volume;
        _isMouseVisible = game.IsMouseVisible;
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
        Try("restore the mouse cursor", () => _game.IsMouseVisible = _isMouseVisible);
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
