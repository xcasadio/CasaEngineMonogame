#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Audio;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The event sounds of the preview (ADR-0557), off when the document opens. The sounds are read when the preview needs them
/// and given back when the clip is left; playing allocates nothing. One sound at a time, on the Editor bus.
/// </summary>
internal sealed partial class AnimationClipPreviewPanel
{
    private readonly Dictionary<Guid, LoadedSound> _sounds = new();
    private AnimationEventTrack _soundTrack = new(Array.Empty<AnimationEventKeyframe>());
    private AnimationEventSoundAsset[] _trackSounds = Array.Empty<AnimationEventSoundAsset>();
    private EditorAudioPreviewPlayer? _soundPlayer;
    private Func<Guid, (SoundAsset Asset, IDisposable Hold)>? _soundLoader;
    private bool _isSoundOn;
    private bool _isActiveDocument = true;
    private bool _isEventDragged;

    internal bool IsSoundOn => _isSoundOn;

    /// <summary>False while another document is the active one: nothing sounds then. Set by the editor on each update.</summary>
    internal bool IsActiveDocument
    {
        get => _isActiveDocument;
        set
        {
            if (_isActiveDocument && !value)
            {
                StopSound();
            }

            _isActiveDocument = value;
        }
    }

    /// <summary>True while an event is dragged in the timeline: nothing sounds then. Set by the timeline.</summary>
    internal bool IsEventDragged
    {
        get => _isEventDragged;
        set
        {
            if (value && !_isEventDragged)
            {
                StopSound();
            }

            _isEventDragged = value;
        }
    }

    /// <summary>The player of the editor, or the one a test gives.</summary>
    internal EditorAudioPreviewPlayer? SoundPlayer
    {
        get => _soundPlayer ??= _editorRuntime?.AudioPreview;
        set => _soundPlayer = value;
    }

    /// <summary>Reads a <c>.sound</c> and returns it with what gives it back. Tests give their own.</summary>
    internal Func<Guid, (SoundAsset Asset, IDisposable Hold)> SoundLoader
    {
        get => _soundLoader ??= id =>
        {
            var handle = _editorRuntime.AssetContentManager.Acquire<SoundAsset>(id);
            return (handle.Asset, handle);
        };
        set => _soundLoader = value;
    }

    internal void SetSoundOn(bool value)
    {
        _isSoundOn = value;
        if (value)
        {
            LoadEventSounds();
        }
        else
        {
            StopSound();
        }
    }

    /// <summary>Plays the sound of the selected event, whether the sound of the preview is on or not.</summary>
    internal void PlaySelectedSound()
    {
        if (_selectedEventIds.Count == 1 && EventOf(_selectedEventIds[0]).Sound is { } sound)
        {
            PlayEventSound(sound);
        }
    }

    private void RefreshSoundTrack()
    {
        AnimationEventAsset[] withSound = _clipEvents
            .Where(item => item.Sound != null && item.TimeSeconds >= 0f)
            .OrderBy(item => item.TimeSeconds)
            .ToArray();
        _trackSounds = withSound.Select(item => item.Sound!).ToArray();
        _soundTrack = new AnimationEventTrack(withSound
            .Select(item => new AnimationEventKeyframe(item.TimeSeconds, string.IsNullOrWhiteSpace(item.EventName) ? "event" : item.EventName))
            .ToArray());
        if (_isSoundOn)
        {
            LoadEventSounds();
        }
    }

    // The last event with a sound that the step crossed is heard.
    private void PlayCrossedSound(float previousTimeSeconds, float currentTimeSeconds)
    {
        if (!_isSoundOn || !_isPlaying || !_isActiveDocument || _isEventDragged)
        {
            return;
        }

        int index = FindLastCrossedIndex(_soundTrack, previousTimeSeconds, currentTimeSeconds);
        if (index >= 0)
        {
            PlayEventSound(_trackSounds[index]);
        }
    }

    private void PlayEventSound(AnimationEventSoundAsset sound)
    {
        EditorAudioPreviewPlayer? player = SoundPlayer;
        if (player?.AudioService == null || LoadSound(sound.SoundAssetId) is not { } asset)
        {
            return;
        }

        player.PlaySound(this, asset, null, asset.Volume * sound.Volume);
    }

    private void LoadEventSounds()
    {
        for (int index = 0; index < _trackSounds.Length; index++)
        {
            LoadSound(_trackSounds[index].SoundAssetId);
        }
    }

    // A sound that cannot be read is remembered as such: it is reported once, not at each crossing.
    private SoundAsset? LoadSound(Guid id)
    {
        if (id == Guid.Empty)
        {
            return null;
        }

        if (_sounds.TryGetValue(id, out LoadedSound loaded))
        {
            return loaded.Asset;
        }

        try
        {
            (SoundAsset asset, IDisposable hold) = SoundLoader(id);
            SoundPlayer?.AudioService?.PreloadSound(asset);
            _sounds[id] = new LoadedSound(asset, hold);
            return asset;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            SetStatusMessage($"The sound {id} cannot be read: {exception.Message}");
            _sounds[id] = default;
            return null;
        }
    }

    private void StopSound() => _soundPlayer?.Stop(this);

    private void ReleaseEventSounds()
    {
        StopSound();
        foreach (LoadedSound sound in _sounds.Values)
        {
            sound.Hold?.Dispose();
        }

        _sounds.Clear();
    }

    private readonly record struct LoadedSound(SoundAsset? Asset, IDisposable? Hold);
}
