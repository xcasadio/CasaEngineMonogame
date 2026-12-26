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
/// Sound (ADR-0281): when the asset has an audio section and an <see cref="AudioService"/> that streams is given, the
/// player owns one streaming voice on the bus given (<see cref="AudioBusNames.Music"/> by default), created and queued by
/// the constructor and by <see cref="Restart"/>, and started by the first <see cref="Advance"/> of positive time, so a host
/// that does not advance the player yet is silent. <see cref="Advance"/> keeps it fed in short buffers. While that voice
/// plays, the displayed frame follows the played position of the voice, not the summed time: the exact count of the
/// backend when it has one (<see cref="AudioService.TryGetPlayedFrames"/>), else the count of whole buffers played
/// (<see cref="AudioService.GetStreamPlayedFrames"/>). Pausing the sound therefore pauses the picture. Once the track is
/// fully played, when the voice is gone or stopped, and without audio, the summed time is used again, continuing from the
/// last audio time. A track longer than the video is cut: the voice stops with the video, on <see cref="Restart"/>, on a
/// read failure and on <see cref="Dispose"/>.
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
    private readonly AudioService _audio;
    private readonly string _soundBus;
    private readonly object _soundOwner;

    // About 20 ms per buffer, and about one second queued ahead: far under the 256 buffers a voice keeps positions for.
    private const int AudioBufferDivisor = 50;
    private const int AudioQueuedBufferTarget = 50;

    // Elapsed time of the playback in ticks, kept at the end of the video once it is reached.
    private long _elapsedTicks;
    private readonly long _endTicks;
    private int _currentFrame = -1;
    private bool _errorLogged;
    private bool _isDisposed;

    // Audio state. The reader and buffer exist once the track opened; the voice only while it plays.
    private WavStreamReader _audioReader;
    private byte[] _audioBuffer;
    private int _audioBytesPerFrame;
    private long _audioSubmittedFrames;
    private bool _audioExhausted;
    private AudioVoiceHandle _audioVoice;
    private bool _audioStartPending;
    private bool _audioFailed;
    private bool _hasSound;
    private bool _soundPaused;
    private float _soundVolume = AudioVoiceParameters.MaxVolume;

    /// <param name="graphicsDevice">Device that owns the texture.</param>
    /// <param name="asset">The loaded container; its file is opened here and kept open until <see cref="Dispose"/>.</param>
    /// <param name="disposed">Optional notification, called once when this player is disposed.</param>
    /// <param name="audio">Optional audio service that plays the audio section of the asset. Null: the video is silent.</param>
    /// <param name="soundBus">The bus of the sound; null or empty for <see cref="AudioBusNames.Music"/>.</param>
    /// <param name="soundOwner">
    /// The owner of the voice, whose voices <see cref="AudioService.StopVoicesOwnedBy"/> stops (a host passes itself, so that
    /// releasing it stops the sound). Null: the player itself.
    /// </param>
    public MdecVideoPlayer(
        GraphicsDevice graphicsDevice,
        MdecVideoAsset asset,
        Action<MdecVideoPlayer> disposed = null,
        AudioService audio = null,
        string soundBus = null,
        object soundOwner = null)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(asset);

        _asset = asset;
        _disposed = disposed;
        _audio = audio;
        _soundBus = string.IsNullOrEmpty(soundBus) ? AudioBusNames.Music : soundBus;
        _soundOwner = soundOwner ?? this;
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
            if (!IsEnded)
            {
                CreateAudio();
            }
        }
        catch
        {
            // The caller never gets the player, so nobody else can release what was created.
            StopAudio();
            _audioReader?.Dispose();
            _stream?.Dispose();
            _texture.Dispose();
            throw;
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

    /// <summary>Number of frames of the video.</summary>
    internal int FrameCount => _asset.FrameCount;

    /// <summary>
    /// The time of frame <paramref name="frame"/> from the start of the video, in seconds: frame × denominator / numerator, the
    /// exact integer product divided once in <c>double</c>, as the time of a camera track key of the same rate (ADR-0393).
    /// </summary>
    internal double FrameTimeSeconds(int frame)
        => (double)(frame * (long)_asset.FrameRateDenominator) / _asset.FrameRateNumerator;

    /// <summary>
    /// Played time of the video, in seconds: the clock that chooses the frame (paced by the sound when it plays). At the end,
    /// the end of the last frame.
    /// </summary>
    public double PositionSeconds => (double)_elapsedTicks / TimeSpan.TicksPerSecond;

    /// <summary>
    /// Played time of the video, in frames: its whole part is the frame <see cref="Advance"/> chose from the same time (the
    /// one in the texture while the video plays), its fraction how far the time is through that frame. At the end, the frame
    /// count or a little more.
    /// </summary>
    public double PositionFrames
    {
        get
        {
            var scaled = (Int128)_elapsedTicks * _asset.FrameRateNumerator;
            var perFrame = (Int128)_asset.FrameRateDenominator * TimeSpan.TicksPerSecond;
            var whole = scaled / perFrame;
            return (double)whole + (double)(scaled - whole * perFrame) / (double)perFrame;
        }
    }

    /// <summary>Number of frames decoded since construction (a late frame that was skipped is not counted).</summary>
    public int DecodedFrameCount { get; private set; }

    /// <summary>True while the player owns an audio voice that paces the frames (created, started or not).</summary>
    public bool IsPlayingAudio => _audioVoice.IsValid;

    /// <summary>
    /// True when the container has a sound this player could set up: it stays true when the sound ended or was stopped, and
    /// is false for a player without audio service, a container without audio, a backend that does not stream, a track
    /// that cannot be opened, or a voice the service refused.
    /// </summary>
    public bool HasSound => _hasSound;

    /// <summary>
    /// True while the picture follows the frames the sound has played: the voice is alive. False after the sound ended or
    /// was stopped, where the picture follows the time given to <see cref="Advance"/>.
    /// </summary>
    public bool IsSoundClock => _audioVoice.IsValid && _audio.IsAlive(_audioVoice);

    internal AudioVoiceHandle AudioVoice => _audioVoice;

    /// <summary>
    /// The volume of the sound, before the bus gain, between <see cref="AudioVoiceParameters.MinVolume"/> and
    /// <see cref="AudioVoiceParameters.MaxVolume"/>. It follows a fade in progress, and a value set while there is no voice
    /// applies to the sound of a <see cref="Restart"/>. Not a game rule: the game that shows the video decides what it should be.
    /// </summary>
    public float SoundVolume
    {
        get => IsSoundClock ? _audio.GetVoiceVolume(_audioVoice) : _soundVolume;
        set
        {
            _soundVolume = Math.Clamp(value, AudioVoiceParameters.MinVolume, AudioVoiceParameters.MaxVolume);
            if (_audioVoice.IsValid)
            {
                _audio.FadeVoice(_audioVoice, _soundVolume, 0f);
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
        if (_audioVoice.IsValid)
        {
            _audio.FadeVoice(_audioVoice, _soundVolume, seconds);
        }
    }

    /// <summary>
    /// Pauses the sound. While the sound is the clock (<see cref="IsSoundClock"/>), the picture stops with it. A sound not
    /// started yet stays unstarted until <see cref="ResumeSound"/>.
    /// </summary>
    public void PauseSound()
    {
        _soundPaused = true;
        if (_audioVoice.IsValid && !_audioStartPending)
        {
            _audio.Pause(_audioVoice);
        }
    }

    /// <summary>Resumes a sound paused by <see cref="PauseSound"/>.</summary>
    public void ResumeSound()
    {
        _soundPaused = false;
        if (_audioVoice.IsValid && !_audioStartPending)
        {
            _audio.Resume(_audioVoice);
        }
    }

    public void Advance(TimeSpan elapsed)
    {
        if (_isDisposed || IsEnded || elapsed.Ticks <= 0)
        {
            return;
        }

        if (_audioStartPending && !_soundPaused && _audioVoice.IsValid)
        {
            _audioStartPending = false;
            _audio.StartVoice(_audioVoice);
        }

        if (!_audioVoice.IsValid || !PaceOnAudio())
        {
            _elapsedTicks += elapsed.Ticks;
        }

        if (_elapsedTicks >= _endTicks)
        {
            // The last frame stays displayed. If the last frame was never shown (a late jump), show it first.
            _elapsedTicks = _endTicks;
            ShowFrame(_asset.FrameCount - 1);
            IsEnded = true;
            StopAudio();
            return;
        }

        // frame = floor(elapsed * numerator / (denominator * ticksPerSecond)); Int128 cannot overflow here.
        var frame = (int)((Int128)_elapsedTicks * _asset.FrameRateNumerator
            / ((Int128)_asset.FrameRateDenominator * TimeSpan.TicksPerSecond));
        ShowFrame(frame);
    }

    /// <summary>
    /// Stops the sound now and gives its voice back. The picture stays where it is; if <see cref="Advance"/> is called
    /// again it goes on with the summed time, silent. <see cref="Restart"/> starts the sound again from the start of the
    /// track. Nothing happens for a video without sound or a disposed player.
    /// </summary>
    public void StopSound()
    {
        if (_isDisposed)
        {
            return;
        }

        StopAudio();
    }

    public void Restart()
    {
        if (_isDisposed)
        {
            return;
        }

        StopAudio();
        _soundPaused = false;
        _elapsedTicks = 0;
        IsEnded = false;
        ShowFrame(0);
        if (!IsEnded)
        {
            CreateAudio();
        }
    }

    // Opens the track on first use, then creates a voice for it from its start, queued and not started: the next Advance of
    // positive time starts it. Any failure leaves the video silent, on its own clock.
    private void CreateAudio()
    {
        if (_audio == null || !_asset.HasAudio || _audioFailed)
        {
            return;
        }

        try
        {
            if (_audioReader == null)
            {
                var file = new FileStream(_asset.FileName, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan);
                _audioReader = new WavStreamReader(new BoundedReadStream(file, _asset.AudioOffset, _asset.AudioLength, leaveOpen: false));
                _audioBytesPerFrame = _asset.AudioChannelCount * sizeof(short);
                _audioBuffer = new byte[Math.Max(1, _asset.AudioSampleRate / AudioBufferDivisor) * _audioBytesPerFrame];
            }
            else
            {
                _audioReader.Rewind();
            }
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            _audioReader?.Dispose();
            _audioReader = null;
            _audioFailed = true;
            Logs.WriteError($"MDEC video '{_asset.FileName}': the audio section cannot be opened, the video plays without sound: {exception.Message}");
            return;
        }

        var voice = _audio.PlayStream(
            _asset.AudioSampleRate,
            _asset.AudioChannelCount,
            _soundBus,
            AudioVoiceParameters.Default.WithVolume(_soundVolume),
            _soundOwner);
        if (!voice.IsValid)
        {
            return;
        }

        _audioVoice = voice;
        _hasSound = true;
        _audioSubmittedFrames = 0;
        _audioExhausted = false;
        _audioStartPending = true;
        FeedAudio();
    }

    private void StopAudio()
    {
        _audioStartPending = false;
        if (!_audioVoice.IsValid)
        {
            return;
        }

        _audio.Stop(_audioVoice);
        _audioVoice = AudioVoiceHandle.None;
    }

    // Keeps AudioQueuedBufferTarget buffers queued. Bounded per call, so a refused submit cannot loop.
    private void FeedAudio()
    {
        for (var submitted = 0;
             submitted < AudioQueuedBufferTarget && !_audioExhausted && _audio.GetPendingBufferCount(_audioVoice) < AudioQueuedBufferTarget;
             submitted++)
        {
            int read;
            try
            {
                read = _audioReader.Read(_audioBuffer, 0, _audioBuffer.Length);
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException)
            {
                _audioExhausted = true;
                Logs.WriteError($"MDEC video '{_asset.FileName}': the audio section cannot be read, the sound ends here: {exception.Message}");
                return;
            }

            if (read == 0)
            {
                _audioExhausted = true;
                return;
            }

            _audio.SubmitStreamBuffer(_audioVoice, _audioBuffer, 0, read);
            _audioSubmittedFrames += read / _audioBytesPerFrame;
        }
    }

    // Moves the summed time to the played position. False when the audio no longer paces the video (track fully played
    // or voice gone): the caller then adds the elapsed time, from the last audio time.
    private bool PaceOnAudio()
    {
        if (!_audio.IsAlive(_audioVoice))
        {
            _audioVoice = AudioVoiceHandle.None;
            _audioStartPending = false;
            return false;
        }

        FeedAudio();
        // The exact count of the backend when it has one, else the whole buffers it no longer reports pending.
        var played = _audio.TryGetPlayedFrames(_audioVoice, out var exact) ? exact : _audio.GetStreamPlayedFrames(_audioVoice);
        var audioTicks = played * TimeSpan.TicksPerSecond / _asset.AudioSampleRate;
        if (audioTicks > _elapsedTicks)
        {
            _elapsedTicks = audioTicks;
        }

        if (_audioExhausted && played >= _audioSubmittedFrames)
        {
            StopAudio();
            return false;
        }

        return true;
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
            StopAudio();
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
        StopAudio();
        _audioReader?.Dispose();
        _stream.Dispose();
        _texture.Dispose();
        _disposed?.Invoke(this);
    }
}
