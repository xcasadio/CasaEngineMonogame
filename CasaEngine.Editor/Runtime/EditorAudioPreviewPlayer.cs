using System;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Audio.Streaming;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// The single audio preview of the editor (plan D12): every tab plays its preview through this player, on the Editor bus. Starting
/// a preview stops the one playing, whichever tab started it, and tells that tab through the callback it gave. Losing the focus stops
/// nothing; a tab stops its own preview when it closes.
/// </summary>
internal sealed class EditorAudioPreviewPlayer
{
    private readonly Func<AudioService> _audioServiceProvider;
    private object _owner;
    private Action _ownerStopped;
    private AudioVoiceHandle _voice = AudioVoiceHandle.None;
    private MusicTrackHandle _track = MusicTrackHandle.None;

    public EditorAudioPreviewPlayer(Func<AudioService> audioServiceProvider)
    {
        ArgumentNullException.ThrowIfNull(audioServiceProvider);
        _audioServiceProvider = audioServiceProvider;
    }

    /// <summary>The audio service the previews play on, null when the editor has none.</summary>
    public AudioService AudioService => _audioServiceProvider();

    /// <summary>True while <paramref name="owner"/> holds the preview, even if its sound has already ended.</summary>
    public bool IsOwner(object owner)
    {
        return owner != null && ReferenceEquals(_owner, owner);
    }

    /// <summary>
    /// Stops the preview playing, then plays <paramref name="asset"/> on a voice of the Editor bus with priority 0, so it never steals
    /// a game voice. <paramref name="volume"/> replaces the volume of the asset when given. <paramref name="ownerStopped"/> is called if another preview replaces this one. False when no voice was given.
    /// </summary>
    public bool PlaySound(object owner, SoundAsset asset, Action ownerStopped, float? volume = null)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(asset);
        AudioService audioService = AudioService;
        if (audioService == null)
        {
            return false;
        }

        StopCurrent(owner);
        _voice = audioService.PlaySound(asset, new SoundPlaybackOverrides(volume: volume, busName: AudioBusNames.Editor) { Priority = 0 });
        return Take(owner, ownerStopped, _voice.IsValid);
    }

    /// <summary>
    /// Stops the preview playing, then streams <paramref name="asset"/>, whose bus must already be the Editor bus.
    /// <paramref name="ownerStopped"/> is called if another preview replaces this one. False when the stream did not start.
    /// </summary>
    public bool PlayStream(object owner, SoundAsset asset, Action ownerStopped)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(asset);
        AudioService audioService = AudioService;
        if (audioService == null)
        {
            return false;
        }

        StopCurrent(owner);
        _track = audioService.Music.Play(asset);
        return Take(owner, ownerStopped, _track.IsValid);
    }

    /// <summary>Stops the preview if <paramref name="owner"/> holds it; a preview another tab started keeps playing.</summary>
    public void Stop(object owner)
    {
        if (!IsOwner(owner))
        {
            return;
        }

        StopHandles();
        _owner = null;
        _ownerStopped = null;
    }

    private bool Take(object owner, Action ownerStopped, bool started)
    {
        if (!started)
        {
            return false;
        }

        _owner = owner;
        _ownerStopped = ownerStopped;
        return true;
    }

    /// <summary>Stops what plays and, when another tab held it, tells that tab.</summary>
    private void StopCurrent(object newOwner)
    {
        object previousOwner = _owner;
        Action previousStopped = _ownerStopped;
        StopHandles();
        _owner = null;
        _ownerStopped = null;

        if (previousOwner != null && !ReferenceEquals(previousOwner, newOwner))
        {
            previousStopped?.Invoke();
        }
    }

    private void StopHandles()
    {
        AudioService audioService = AudioService;
        if (audioService != null)
        {
            if (_voice.IsValid)
            {
                audioService.Stop(_voice);
            }

            if (_track.IsValid)
            {
                audioService.Music.Stop(_track);
            }
        }

        _voice = AudioVoiceHandle.None;
        _track = MusicTrackHandle.None;
    }
}
