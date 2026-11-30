using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Audio.Streaming;
using CasaEngine.Framework.UI.Backend.MonoGame.Assets;
using CasaEngine.Framework.Video.Mdec;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MGUI.Shared.Assets;

namespace CasaEngine.Framework.Video;

/// <summary>
/// Plays a <see cref="MdecVideoAsset"/> into one <see cref="Texture2D"/> of the displayed size (ADR-0128). It is the
/// host side of MGUI's <see cref="IUIVideo"/>: the element advances it with the elapsed time, draws
/// <see cref="CurrentImage"/>, and reads <see cref="IsEnded"/>.
/// <para/>
/// The player reads the frames of the container through a <see cref="FileStream"/> into one buffer sized by the
/// longest frame, decodes on the calling thread into one reused RGBA buffer, and copies it to the texture with a single
/// <see cref="Texture2D.SetData{T}(T[])"/> per new frame. Nothing is allocated after construction.
/// <para/>
/// Clock: the time handed to <see cref="Advance"/> is summed in integer ticks. Frame <c>k</c> is shown while the elapsed
/// time is in <c>[k, k + 1)</c> periods of <c>denominator / numerator</c> seconds, computed without rounding the period.
/// A frame that is late is not decoded: only the frame due now is. Frame 0 is decoded by the constructor. The video
/// ends when the elapsed time covers every frame; the last frame stays displayed. A frame that cannot be read or
/// decoded ends the video and is logged once.
/// <para/>
/// Sound: a player built with an <see cref="AudioService"/> plays the audio section of the container, a wav, through
/// <see cref="MusicPlayer"/> on the bus given. The track is created by the constructor and started by the first
/// <see cref="Advance"/> of positive time, so a host that does not advance the player yet is silent. While the backend
/// reports the frames the track has played (the software backend does), those frames are the clock: frame <c>k</c> is shown
/// while they are in <c>[k, k + 1)</c> periods, so the picture cannot drift from the sound, and the time handed to
/// <see cref="Advance"/> only decides when to look. Pausing the sound pauses the picture, since the sound is the clock. When
/// the backend reports no position (<see cref="IsSoundClock"/> is false), or the sound is shorter than the picture, the
/// time handed to <see cref="Advance"/> is the clock, from where the sound left off. A container without audio, a player
/// without an audio service, a wav that cannot be streamed and a voice the service refuses all leave the player silent and
/// on the clock of the time it is given. The end of the picture stops the sound, whatever is left of it. The sound opens its
/// own handle on the file, kept until <see cref="StopSound"/> or <see cref="Dispose"/>.
/// </summary>
public sealed class MdecVideoPlayer : IUIVideo
{
    private readonly MdecVideoAsset _asset;
    private readonly Texture2D _texture;
    private readonly CasaMonoGameImageResource _image;
    private readonly FileStream _stream;
    private readonly byte[] _frameBuffer;
    private readonly ushort[] _words;
    private readonly byte[] _rgba;
    private readonly int _macroblockCount;
    private readonly Action<MdecVideoPlayer> _disposed;

    // Sound (null service: none).
    private readonly AudioService _audio;
    private readonly string _soundBus;
    private readonly object _soundOwner;
    private MusicTrackHandle _track = MusicTrackHandle.None;
    private int _soundRate;
    private bool _hasSound;
    private bool _soundStartPending;
    private bool _soundPaused;
    private bool _soundFailed;
    private float _soundVolume = 1f;

    // Elapsed time of the playback in ticks, kept at the end of the video once it is reached.
    private long _elapsedTicks;
    private readonly long _endTicks;
    private int _currentFrame = -1;
    private bool _errorLogged;
    private bool _isDisposed;

    /// <param name="graphicsDevice">Device that owns the texture.</param>
    /// <param name="asset">The loaded container; its file is opened here and kept open until <see cref="Dispose"/>.</param>
    /// <param name="disposed">Optional notification, called once when this player is disposed.</param>
    public MdecVideoPlayer(GraphicsDevice graphicsDevice, MdecVideoAsset asset, Action<MdecVideoPlayer> disposed = null)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(asset);

        _asset = asset;
        _disposed = disposed;
        _macroblockCount = MdecFrameDecoder.MacroblockCount(asset.Width, asset.Height);
        // The smallest tick count that covers every frame: ceil(frameCount * denominator * ticksPerSecond / numerator).
        var totalTicksTimesRate = (Int128)asset.FrameCount * asset.FrameRateDenominator * TimeSpan.TicksPerSecond;
        _endTicks = (long)((totalTicksTimesRate + asset.FrameRateNumerator - 1) / asset.FrameRateNumerator);

        var maxFrameLength = asset.MaxFrameLength;
        _frameBuffer = new byte[maxFrameLength];
        _words = new ushort[MdecBitstreamDecoder.MaxWordCount(maxFrameLength)];
        _rgba = new byte[asset.Width * asset.Height * 4];

        _texture = new Texture2D(graphicsDevice, asset.Width, asset.Height, false, SurfaceFormat.Color);
        try
        {
            _image = new CasaMonoGameImageResource(_texture);
            _stream = new FileStream(asset.FileName, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.RandomAccess);

            ShowFrame(0);
        }
        catch
        {
            // The caller never gets the player, so nobody else can release what was created.
            _stream?.Dispose();
            _texture.Dispose();
            throw;
        }
    }

    /// <summary>
    /// A player that also plays the audio section of the container, when it has one (see the class remarks). The sound
    /// is created here, not started. Everything about it is optional: when it cannot be played, the player behaves as the
    /// one built without audio.
    /// </summary>
    /// <param name="graphicsDevice">Device that owns the texture.</param>
    /// <param name="asset">The loaded container; its file is opened here and kept open until <see cref="Dispose"/>.</param>
    /// <param name="audioService">The service that plays the sound; null for a silent player.</param>
    /// <param name="soundBus">The bus of the sound; null or empty for <see cref="AudioBusNames.Music"/>.</param>
    /// <param name="soundOwner">
    /// The owner of the voice, whose voices <see cref="AudioService.StopVoicesOwnedBy"/> stops (a host passes itself, so that
    /// releasing it stops the sound). May be null.
    /// </param>
    /// <param name="disposed">Optional notification, called once when this player is disposed.</param>
    public MdecVideoPlayer(
        GraphicsDevice graphicsDevice,
        MdecVideoAsset asset,
        AudioService audioService,
        string soundBus = null,
        object soundOwner = null,
        Action<MdecVideoPlayer> disposed = null)
        : this(graphicsDevice, asset, disposed)
    {
        _audio = audioService;
        _soundBus = string.IsNullOrEmpty(soundBus) ? AudioBusNames.Music : soundBus;
        _soundOwner = soundOwner;

        if (_audio != null && asset.HasAudio)
        {
            CreateSound();
        }
    }

    /// <summary>
    /// The texture, updated in place: the same instance for the whole life of the player. Null once disposed, so that
    /// an element still holding the player draws nothing instead of a disposed texture.
    /// </summary>
    public IUIImageResource CurrentImage => _isDisposed ? null : _image;

    /// <summary>
    /// The texture itself, for a host that draws it as a world sprite (ADR-0130): the same instance for the whole life
    /// of the player, updated in place. Null once disposed.
    /// </summary>
    internal Texture2D Texture => _isDisposed ? null : _texture;

    /// <summary>Always null: the whole texture is the picture.</summary>
    public Rectangle? CurrentSourceRect => null;

    /// <summary>True once the video reached its end or failed. Disposing the player does not change it.</summary>
    public bool IsEnded { get; private set; }

    /// <summary>Index of the frame currently in the texture.</summary>
    public int CurrentFrameIndex => _currentFrame;

    /// <summary>Number of frames decoded since construction (a late frame that was skipped is not counted).</summary>
    public int DecodedFrameCount { get; private set; }

    /// <summary>
    /// True when the container has a sound this player could set up: it stays true when the sound ended or was stopped, and
    /// is false for a player without audio service, a container without audio, a wav that cannot be streamed, or a voice
    /// the service refused.
    /// </summary>
    public bool HasSound => _hasSound;

    /// <summary>
    /// True while the picture follows the frames the sound has played: the sound is alive and the backend reports a
    /// position. False otherwise, in particular after the sound ended or was stopped, and with a backend that has no
    /// position, where the picture follows the time given to <see cref="Advance"/>.
    /// </summary>
    public bool IsSoundClock => _audio != null && _track.IsValid && _audio.Music.TryGetPlayedFrames(_track, out _);

    /// <summary>
    /// The volume of the sound, before the bus gain, between <see cref="AudioVoiceParameters.MinVolume"/> and
    /// <see cref="AudioVoiceParameters.MaxVolume"/>. It follows a fade in progress, and a value set before the sound is
    /// created or while it is stopped applies to the sound of a <see cref="Restart"/>. Not a game rule: the game that
    /// shows the video decides what it should be.
    /// </summary>
    public float SoundVolume
    {
        get => _audio != null && _audio.Music.IsAlive(_track) ? _audio.Music.GetVolume(_track) : _soundVolume;
        set
        {
            _soundVolume = Math.Clamp(value, AudioVoiceParameters.MinVolume, AudioVoiceParameters.MaxVolume);
            if (_track.IsValid)
            {
                _audio.Music.FadeVolume(_track, _soundVolume, 0f);
            }
        }
    }

    /// <summary>
    /// Ramps the volume of the sound to <paramref name="targetVolume"/> over <paramref name="seconds"/>, with the fade of
    /// the audio service. The target is kept for the sound of a <see cref="Restart"/>.
    /// </summary>
    public void FadeSoundVolume(float targetVolume, float seconds)
    {
        _soundVolume = Math.Clamp(targetVolume, AudioVoiceParameters.MinVolume, AudioVoiceParameters.MaxVolume);
        if (_track.IsValid)
        {
            _audio.Music.FadeVolume(_track, _soundVolume, seconds);
        }
    }

    /// <summary>
    /// Stops the sound for good, until <see cref="Restart"/>. The picture goes on, on the time given to <see cref="Advance"/>,
    /// from where the sound left off.
    /// </summary>
    public void StopSound()
    {
        _soundStartPending = false;
        if (_track.IsValid)
        {
            _audio.Music.Stop(_track);
            _track = MusicTrackHandle.None;
        }
    }

    /// <summary>
    /// Pauses the sound. While the sound is the clock (<see cref="IsSoundClock"/>), the picture stops with it. A sound not
    /// started yet stays unstarted until <see cref="ResumeSound"/>.
    /// </summary>
    public void PauseSound()
    {
        _soundPaused = true;
        if (_track.IsValid && !_soundStartPending)
        {
            _audio.Music.Pause(_track);
        }
    }

    /// <summary>Resumes a sound paused by <see cref="PauseSound"/>.</summary>
    public void ResumeSound()
    {
        _soundPaused = false;
        if (_track.IsValid && !_soundStartPending)
        {
            _audio.Music.Resume(_track);
        }
    }

    public void Advance(TimeSpan elapsed)
    {
        if (_isDisposed || IsEnded || elapsed.Ticks <= 0)
        {
            return;
        }

        if (_soundStartPending && !_soundPaused)
        {
            _soundStartPending = false;
            _audio.Music.Start(_track);
        }

        if (_track.IsValid && _audio.Music.TryGetPlayedFrames(_track, out var playedFrames))
        {
            AdvanceToSoundPosition(playedFrames);
            return;
        }

        _elapsedTicks += elapsed.Ticks;
        if (_elapsedTicks >= _endTicks)
        {
            EndVideo();
            return;
        }

        // frame = floor(elapsed * numerator / (denominator * ticksPerSecond)); Int128 cannot overflow here.
        var frame = (int)((Int128)_elapsedTicks * _asset.FrameRateNumerator
            / ((Int128)_asset.FrameRateDenominator * TimeSpan.TicksPerSecond));
        ShowFrame(frame);
    }

    // The sound is the clock: frame = floor(playedFrames * numerator / (denominator * soundRate)), and the video is over when
    // that covers every frame. The elapsed ticks follow, so that the time of Advance takes over from here when the sound ends.
    private void AdvanceToSoundPosition(long playedFrames)
    {
        var numerator = (Int128)playedFrames * _asset.FrameRateNumerator;
        var denominator = (Int128)_asset.FrameRateDenominator * _soundRate;
        if (numerator >= (Int128)_asset.FrameCount * denominator)
        {
            EndVideo();
            return;
        }

        _elapsedTicks = (long)((Int128)playedFrames * TimeSpan.TicksPerSecond / _soundRate);
        ShowFrame((int)(numerator / denominator));
    }

    // The last frame stays displayed. If the last frame was never shown (a late jump), show it first.
    private void EndVideo()
    {
        _elapsedTicks = _endTicks;
        ShowFrame(_asset.FrameCount - 1);
        IsEnded = true;
        StopSound();
    }

    public void Restart()
    {
        if (_isDisposed)
        {
            return;
        }

        _elapsedTicks = 0;
        IsEnded = false;
        RestartSound();
        ShowFrame(0);
    }

    // The sound starts over with a new track, at the next Advance of positive time.
    private void RestartSound()
    {
        if (_audio == null || !_asset.HasAudio)
        {
            return;
        }

        StopSound();
        _soundPaused = false;
        _hasSound = false;
        if (!_soundFailed)
        {
            CreateSound();
        }
    }

    // Creates the track of the audio section, not started. The wav is checked here, not when the asset is loaded: a
    // container whose section is not a wav still loads and plays silent, with one warning.
    private void CreateSound()
    {
        Stream window = null;
        try
        {
            var file = new FileStream(_asset.FileName, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan);
            try
            {
                window = new WindowedReadStream(file, _asset.AudioOffset, _asset.AudioLength);
            }
            catch
            {
                file.Dispose();
                throw;
            }

            var reader = new WavStreamReader(window);
            var rate = reader.Format.SampleRate;

            // The music player owns the reader, whatever the result.
            window = null;
            var track = _audio.Music.Play(reader, _soundBus, _soundOwner, start: false);
            if (!track.IsValid)
            {
                return;
            }

            _track = track;
            _soundRate = rate;
            _hasSound = true;
            _soundStartPending = true;
            if (_soundVolume != 1f)
            {
                _audio.Music.FadeVolume(track, _soundVolume, 0f);
            }
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or NotSupportedException
                                              or ArgumentException or UnauthorizedAccessException)
        {
            window?.Dispose();
            _soundFailed = true;
            Logs.WriteWarning($"MDEC video '{_asset.FileName}': its sound cannot be played, the video keeps the clock of its images: {exception.Message}");
        }
    }

    private void ShowFrame(int frame)
    {
        if (frame == _currentFrame || _isDisposed)
        {
            return;
        }

        try
        {
            var offset = _asset.GetFrameOffset(frame);
            var length = _asset.GetFrameLength(frame);
            _stream.Seek(offset, SeekOrigin.Begin);
            _stream.ReadExactly(_frameBuffer, 0, length);

            var wordCount = MdecBitstreamDecoder.Decode(_frameBuffer.AsSpan(0, length), frame, _macroblockCount, _words);
            MdecFrameDecoder.Decode(_words.AsSpan(0, wordCount), frame, _asset.Width, _asset.Height, _rgba);
            _texture.SetData(_rgba);

            _currentFrame = frame;
            DecodedFrameCount++;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            IsEnded = true;
            StopSound();
            if (!_errorLogged)
            {
                _errorLogged = true;
                Logs.WriteError($"MDEC video '{_asset.FileName}': frame {frame} cannot be played, the video ends here: {exception.Message}");
            }
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        StopSound();
        _stream.Dispose();
        _texture.Dispose();
        _disposed?.Invoke(this);
    }
}
