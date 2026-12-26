using CasaEngine.Core.Logging;

namespace CasaEngine.Framework.Audio.Streaming;

/// <summary>
/// Plays streamed sounds (music, ambiences) by feeding decoded blocks to streaming voices.
/// </summary>
/// <remarks>
/// Several tracks can play at once, which is what makes a crossfade possible; each one gets its
/// own voice, so volume, pan and bus gain apply per track.
/// <para>
/// Two modes, chosen by <see cref="AudioService"/>. With a real backend the files are read by a single
/// background <see cref="StreamingWorker"/>: <see cref="Play"/> still opens the file, parses the header and
/// queues the first buffers synchronously, then hands the reader to the worker, and <see cref="Update"/> only
/// copies ready blocks from the track's ring to the voice (the game thread stays the only thread that
/// submits to the backend). In the inline mode (test backends) <see cref="Update"/> reads the file itself.
/// The queue is kept about two seconds deep (<see cref="DefaultQueuedBufferTarget"/>) so a long frame — shader
/// compilation, world load — does not starve the voice.
/// </para>
/// <para>
/// Looping is done by seeking the reader back to the loop-start sample of the asset (0 for the start of the file):
/// MonoGame refuses IsLooped on a dynamic voice. The first pass plays the whole file; every later pass starts at the
/// loop start. A read stops at the end of the data, so each seam submits one buffer shorter than the others.
/// </para>
/// <para>
/// A sound that is not a <see cref="SoundAsset"/> is played from a reader the caller opened, with
/// <see cref="Play(WavStreamReader, string, object, bool)"/>; such a track can be created without starting
/// (<see cref="Start"/>) and reports the frames it has played (<see cref="TryGetPlayedFrames"/>).
/// </para>
/// </remarks>
public sealed class MusicPlayer : IDisposable
{
    /// <summary>About 185 ms of 22 kHz stereo 16 bit audio, and a multiple of every block size.</summary>
    public const int DefaultBufferSizeInBytes = 16384;

    /// <summary>
    /// Buffers kept queued ahead: 24 buffers of 16 KiB, which is about 2.2 s of margin against a long frame at
    /// 44.1 kHz stereo 16 bit (about 4.5 s at 22.05 kHz). 3 buffers left under 100 ms at a loop seam (E19.L-a, ADR-0073).
    /// </summary>
    public const int DefaultQueuedBufferTarget = 24;

    private readonly AudioService _service;
    private readonly List<Track> _tracks = new();
    private readonly byte[] _scratchBuffer;
    private readonly int _queuedBufferTarget;
    private readonly AudioLogThrottle _log = new();

    private readonly bool _useWorker;
    private StreamingWorker _worker;
    private bool _isDisposed;

    public MusicPlayer(
        AudioService service,
        int bufferSizeInBytes = DefaultBufferSizeInBytes,
        int queuedBufferTarget = DefaultQueuedBufferTarget)
        : this(service, false, bufferSizeInBytes, queuedBufferTarget)
    {
    }

    /// <param name="useWorker">True to read the files on the background streaming worker.</param>
    internal MusicPlayer(
        AudioService service,
        bool useWorker,
        int bufferSizeInBytes = DefaultBufferSizeInBytes,
        int queuedBufferTarget = DefaultQueuedBufferTarget)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentOutOfRangeException.ThrowIfLessThan(bufferSizeInBytes, 1024);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(queuedBufferTarget);

        _service = service;
        _useWorker = useWorker;
        _queuedBufferTarget = queuedBufferTarget;

        // SubmitBuffer copies the data, so one scratch array feeds every track.
        _scratchBuffer = new byte[bufferSizeInBytes];
    }

    /// <summary>Number of tracks currently loaded, playing or fading.</summary>
    public int ActiveTrackCount { get; private set; }

    /// <summary>
    /// How many times a track has fallen silent because its file was not read fast enough, since the player exists. The
    /// music then resumes where it stopped. Only with the background reading of a real backend.
    /// </summary>
    public int UnderrunCount { get; private set; }

    /// <summary>
    /// Starts a streaming <see cref="SoundAsset"/>. Returns <see cref="MusicTrackHandle.None"/>
    /// when the asset is not streamable, its file cannot be opened, or no voice is available.
    /// </summary>
    /// <param name="fadeInSeconds">Zero starts at the asset volume, otherwise the volume ramps up.</param>
    public MusicTrackHandle Play(SoundAsset asset, float fadeInSeconds = 0f, object owner = null)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (_isDisposed)
        {
            return MusicTrackHandle.None;
        }

        if (!asset.IsStreaming)
        {
            _log.WriteWarning($"Audio: sound '{asset.Name}' is not marked as streaming, it cannot be played as music.");
            return MusicTrackHandle.None;
        }

        var reader = OpenReader(asset);
        if (reader == null)
        {
            return MusicTrackHandle.None;
        }

        var targetParameters = asset.CreateVoiceParameters();
        var startParameters = fadeInSeconds > 0f
            ? targetParameters.WithVolume(AudioVoiceParameters.MinVolume)
            : targetParameters;

        var voice = _service.PlayStream(
            reader.SampleRate,
            reader.ChannelCount,
            asset.BusName,
            startParameters,
            owner);

        if (!voice.IsValid)
        {
            reader.Dispose();
            return MusicTrackHandle.None;
        }

        // The bound game parameters are the starting values of the voice, set before it starts (plan decision P39).
        _service.BindSoundParameters(voice, asset);

        var handle = AttachTrack(reader, voice, asset.IsLooped, ResolveLoopStart(asset, reader), asset.Name, start: true);

        if (fadeInSeconds > 0f)
        {
            _service.FadeVoice(voice, targetParameters.Volume, fadeInSeconds);
        }

        return handle;
    }

    /// <summary>
    /// Plays the audio of a reader the caller opened, for a sound that is not a <see cref="SoundAsset"/>, such as a wav
    /// stored inside another file (see <see cref="WindowedReadStream"/>). The track is never looped, runs at the volume
    /// and pitch of <see cref="AudioVoiceParameters.Default"/> and has every command of a track: <see cref="Stop"/>,
    /// <see cref="Pause"/>, <see cref="Resume"/>, <see cref="FadeVolume"/>.
    /// </summary>
    /// <remarks>
    /// The player owns <paramref name="reader"/> from this call on and disposes it when the track ends, whatever the
    /// result, including when no track could be started. Returns <see cref="MusicTrackHandle.None"/> when the player is
    /// disposed or the service refuses the voice (no streaming support, no voice left, a sample rate the backend does not
    /// accept).
    /// </remarks>
    /// <param name="reader">The audio to play.</param>
    /// <param name="busName">The bus the voice goes through.</param>
    /// <param name="owner">The owner of the voice, whose voices <see cref="AudioService.StopVoicesOwnedBy"/> stops. May be null.</param>
    /// <param name="start">
    /// True starts the voice at once. False creates it and queues its first buffers but leaves it silent and still, until
    /// <see cref="Start"/> is called.
    /// </param>
    public MusicTrackHandle Play(WavStreamReader reader, string busName, object owner, bool start)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentException.ThrowIfNullOrEmpty(busName);

        if (_isDisposed)
        {
            reader.Dispose();
            return MusicTrackHandle.None;
        }

        var voice = _service.PlayStream(
            reader.Format.SampleRate,
            reader.Format.ChannelCount,
            busName,
            AudioVoiceParameters.Default,
            owner);

        if (!voice.IsValid)
        {
            reader.Dispose();
            return MusicTrackHandle.None;
        }

        return AttachTrack(reader, voice, isLooped: false, loopStartSample: 0, busName, start);
    }

    /// <summary>
    /// Starts a track created with <c>start: false</c>. Does nothing for a track that already started, for a stale
    /// handle, and does not resume a paused track (see <see cref="Resume"/>).
    /// </summary>
    public void Start(MusicTrackHandle track)
    {
        if (TryGetTrack(track, out var entry) && !entry.IsStarted)
        {
            entry.IsStarted = true;
            _service.StartVoice(entry.Voice);
        }
    }

    /// <summary>
    /// Gets the frames of the track the mixer has played since its start, at the sample rate of the file, which is the
    /// played position of the voice (see <see cref="AudioService.TryGetPlayedFrames"/>). Returns false, with 0, for a
    /// stale handle and when the backend reports no position for streams; true with 0 for a track not started yet.
    /// Allocation free.
    /// </summary>
    public bool TryGetPlayedFrames(MusicTrackHandle track, out long frames)
    {
        if (TryGetTrack(track, out var entry))
        {
            return _service.TryGetPlayedFrames(entry.Voice, out frames);
        }

        frames = 0;
        return false;
    }

    /// <summary>
    /// Same as <see cref="TryGetPlayedFrames"/> for a caller that does not need to tell "no position" from "nothing
    /// played yet": returns 0 in both cases.
    /// </summary>
    public long GetPlayedFrames(MusicTrackHandle track)
        => TryGetPlayedFrames(track, out var frames) ? frames : 0;

    /// <summary>Stops a track, immediately or after a fade out.</summary>
    public void Stop(MusicTrackHandle track, float fadeOutSeconds = 0f)
    {
        if (!TryGetTrack(track, out var entry))
        {
            return;
        }

        if (fadeOutSeconds > 0f)
        {
            // The voice is released at the end of the ramp; Update then drops the track.
            _service.StopWithFade(entry.Voice, fadeOutSeconds);
            return;
        }

        _service.Stop(entry.Voice);
        ReleaseTrack(entry);
    }

    /// <summary>Stops every track, immediately or after a fade out.</summary>
    public void StopAll(float fadeOutSeconds = 0f)
    {
        for (var i = 0; i < _tracks.Count; i++)
        {
            var entry = _tracks[i];
            if (!entry.InUse)
            {
                continue;
            }

            if (fadeOutSeconds > 0f)
            {
                _service.StopWithFade(entry.Voice, fadeOutSeconds);
                continue;
            }

            _service.Stop(entry.Voice);
            ReleaseTrack(entry);
        }
    }

    /// <summary>
    /// Fades <paramref name="from"/> out while fading a new track in, over the same duration.
    /// Both tracks play at once during the transition, which is exactly what MediaPlayer could
    /// not do.
    /// </summary>
    public MusicTrackHandle Crossfade(MusicTrackHandle from, SoundAsset to, float durationSeconds, object owner = null)
    {
        ArgumentNullException.ThrowIfNull(to);

        var next = Play(to, durationSeconds, owner);

        // If the new track could not start, keep the current one rather than leaving silence.
        if (next.IsValid)
        {
            Stop(from, durationSeconds);
        }

        return next;
    }

    public void Pause(MusicTrackHandle track)
    {
        if (TryGetTrack(track, out var entry))
        {
            _service.Pause(entry.Voice);
        }
    }

    public void Resume(MusicTrackHandle track)
    {
        if (TryGetTrack(track, out var entry))
        {
            _service.Resume(entry.Voice);
        }
    }

    public bool IsAlive(MusicTrackHandle track) => TryGetTrack(track, out _);

    public bool IsPlaying(MusicTrackHandle track)
        => TryGetTrack(track, out var entry) && _service.IsPlaying(entry.Voice);

    /// <summary>Volume asked for on that track, before the bus gain.</summary>
    public float GetVolume(MusicTrackHandle track)
        => TryGetTrack(track, out var entry) ? _service.GetVoiceVolume(entry.Voice) : 0f;

    /// <summary>Ramps the track volume, without stopping it.</summary>
    public void FadeVolume(MusicTrackHandle track, float targetVolume, float durationSeconds)
    {
        if (TryGetTrack(track, out var entry))
        {
            _service.FadeVoice(entry.Voice, targetVolume, durationSeconds);
        }
    }

    /// <summary>How far the decoder has read into the file. Loops back to the loop start of the track on a seam.</summary>
    public TimeSpan GetPosition(MusicTrackHandle track)
    {
        if (!TryGetTrack(track, out var entry) || entry.BytesPerSecond <= 0)
        {
            return TimeSpan.Zero;
        }

        // With the worker the reader is not ours: the position is the one after the last block handed out.
        var position = entry.Reader != null ? entry.Reader.Position : entry.HandedPosition;
        return TimeSpan.FromSeconds((double)position / entry.BytesPerSecond);
    }

    public int GetPendingBufferCount(MusicTrackHandle track)
        => TryGetTrack(track, out var entry) ? _service.GetPendingBufferCount(entry.Voice) : 0;

    /// <summary>Tops up every queue and drops the tracks that reached their end.</summary>
    public void Update(float elapsedSeconds)
    {
        if (_isDisposed)
        {
            return;
        }

        for (var i = 0; i < _tracks.Count; i++)
        {
            var track = _tracks[i];
            if (!track.InUse)
            {
                continue;
            }

            // The voice may have been released elsewhere, typically at the end of a fade out.
            if (!_service.IsAlive(track.Voice))
            {
                ReleaseTrack(track);
                continue;
            }

            if (track.Channel != null)
            {
                FillQueueFromRing(track);
            }
            else
            {
                FillQueue(track);
            }

            if (track.IsFinishing && _service.GetPendingBufferCount(track.Voice) == 0)
            {
                _service.Stop(track.Voice);
                ReleaseTrack(track);
            }
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        StopAll();
        _isDisposed = true;
        _worker?.Dispose();
        _worker = null;
    }

    /// <summary>The worker thread, for tests; null in the inline mode or before the first track.</summary>
    internal bool IsWorkerThreadAlive => _worker is { IsThreadAlive: true };

    /// <summary>
    /// Worker mode: copies ready blocks from the ring to the voice, at most one queue's worth per call. No
    /// file access, no allocation.
    /// </summary>
    private void FillQueueFromRing(Track track)
    {
        var channel = track.Channel;
        var submitted = 0;

        while (submitted < _queuedBufferTarget
               && !track.IsFinishing
               && _service.GetPendingBufferCount(track.Voice) < _queuedBufferTarget)
        {
            // Read before peeking: a producer that is done had published every block before it said so.
            var isDone = channel.IsProducerDone;

            if (!channel.TryPeek(out var buffer, out var offset, out var length, out var endPosition))
            {
                if (isDone)
                {
                    track.IsFinishing = true;
                }
                else if (track.IsStarted && !track.IsStarved && _service.GetPendingBufferCount(track.Voice) == 0)
                {
                    ReportUnderrun(track);
                }

                break;
            }

            _service.SubmitStreamBuffer(track.Voice, buffer, offset, length);
            track.HandedPosition = endPosition;
            track.IsStarved = false;
            channel.Pop();
            submitted++;
        }

        if (submitted > 0)
        {
            _worker.NotifySpaceFreed();
        }
    }

    /// <summary>Counts one silence per episode, and warns once per track.</summary>
    private void ReportUnderrun(Track track)
    {
        track.IsStarved = true;
        UnderrunCount++;

        if (!track.HasWarnedUnderrun)
        {
            track.HasWarnedUnderrun = true;
            Logs.WriteWarning(
                $"Audio: music '{track.Name}' ran out of data, its file is read too slowly. It goes silent, then resumes where it stopped.");
        }
    }

    private void FillQueue(Track track)
    {
        // At most one queue's worth of buffers per call: a pending count that does not go up (a refused
        // or dropped submit) must not turn the loop into an endless read of the file.
        for (var submitted = 0;
             submitted < _queuedBufferTarget && !track.IsFinishing && _service.GetPendingBufferCount(track.Voice) < _queuedBufferTarget;
             submitted++)
        {
            int read;
            try
            {
                read = track.Reader.Read(_scratchBuffer, 0, _scratchBuffer.Length);

                if (read == 0 && track.IsLooped)
                {
                    // Loop: go back to the loop start and keep feeding, without submitting a partial buffer first.
                    track.Reader.SeekToSample(track.LoopStartSample);
                    read = track.Reader.Read(_scratchBuffer, 0, _scratchBuffer.Length);
                }
            }
            catch (Exception exception)
            {
                // As on the streaming thread: a bad file stops its music, never the game.
                Logs.WriteError($"Audio: reading the streamed music '{track.Name}' failed, the track is stopped. {exception.GetType().Name}: {exception.Message}");
                track.IsFinishing = true;
                return;
            }

            if (read == 0)
            {
                track.IsFinishing = true;
                return;
            }

            _service.SubmitStreamBuffer(track.Voice, _scratchBuffer, 0, read);
            track.HandedPosition = track.Reader.Position;
        }
    }

    /// <summary>
    /// Takes a track slot for a voice that exists, queues the first buffers before the voice starts so its first frame
    /// cannot starve, hands the reader to the worker when there is one, and starts the voice unless told not to.
    /// </summary>
    private MusicTrackHandle AttachTrack(
        IMusicStreamReader reader,
        AudioVoiceHandle voice,
        bool isLooped,
        long loopStartSample,
        string name,
        bool start)
    {
        var index = TakeTrackSlot();
        var track = _tracks[index];
        track.Reader = reader;
        track.Name = name;
        track.IsStarved = false;
        track.HasWarnedUnderrun = false;
        track.BytesPerSecond = reader.SampleRate * reader.ChannelCount * sizeof(short);
        track.HandedPosition = 0;
        track.Voice = voice;
        track.IsLooped = isLooped;
        track.LoopStartSample = loopStartSample;
        track.IsFinishing = false;
        track.IsStarted = false;
        track.InUse = true;
        ActiveTrackCount++;

        FillQueue(track);

        if (_useWorker && !track.IsFinishing)
        {
            // From here on only the worker touches the reader.
            _worker ??= new StreamingWorker(_scratchBuffer.Length, _queuedBufferTarget * 2);
            track.Channel = _worker.Acquire(reader, track.IsLooped, track.LoopStartSample, name);
            track.Reader = null;
        }

        var handle = new MusicTrackHandle(index, track.Generation);

        if (start)
        {
            Start(handle);
        }

        return handle;
    }

    /// <summary>
    /// The frame a looped track goes back to, checked once here (never in <see cref="Update"/>): the loop start of the
    /// asset, or 0 with a warning when it is at or past the end of the data. Not looped: 0, the field is not read.
    /// </summary>
    private long ResolveLoopStart(SoundAsset asset, IMusicStreamReader reader)
    {
        if (!asset.IsLooped || asset.LoopStartSample == 0)
        {
            return 0;
        }

        var frameCount = reader.SampleFrameCount;
        if (asset.LoopStartSample < frameCount)
        {
            return asset.LoopStartSample;
        }

        _log.WriteWarning(
            $"Audio: music '{asset.Name}' has loop start {asset.LoopStartSample}, at or past its {frameCount} frames; it loops from the start.");
        return 0;
    }

    private IMusicStreamReader OpenReader(SoundAsset asset)
    {
        var provider = _service.ClipProvider;
        if (provider == null)
        {
            _log.WriteWarning($"Audio: no clip provider is wired, music '{asset.Name}' cannot be played.");
            return null;
        }

        var stream = provider.OpenStream(asset.AudioFileAssetId);
        if (stream == null)
        {
            _log.WriteWarning($"Audio: the audio file of music '{asset.Name}' ({asset.AudioFileAssetId}) could not be opened.");
            return null;
        }

        try
        {
            // The content decides, not the extension.
            return StartsWithOggMagic(stream) ? new OggStreamReader(stream, asset.Name) : new WavStreamReader(stream);
        }
        catch (Exception exception)
        {
            stream.Dispose();
            _log.WriteError($"Audio: music '{asset.Name}' cannot be streamed. {exception.Message}");
            return null;
        }
    }

    /// <summary>Reads the "OggS" capture pattern, then puts the stream back where it was.</summary>
    private static bool StartsWithOggMagic(Stream stream)
    {
        if (!stream.CanSeek)
        {
            return false;
        }

        var start = stream.Position;
        Span<byte> magic = stackalloc byte[4];
        var read = stream.Read(magic);
        stream.Position = start;

        return read == 4 && magic[0] == (byte)'O' && magic[1] == (byte)'g' && magic[2] == (byte)'g' && magic[3] == (byte)'S';
    }

    private int TakeTrackSlot()
    {
        for (var i = 0; i < _tracks.Count; i++)
        {
            if (!_tracks[i].InUse)
            {
                return i;
            }
        }

        _tracks.Add(new Track());
        return _tracks.Count - 1;
    }

    private bool TryGetTrack(MusicTrackHandle handle, out Track track)
    {
        track = null;

        if (_isDisposed || !handle.IsValid || handle.Index >= _tracks.Count)
        {
            return false;
        }

        var candidate = _tracks[handle.Index];
        if (!candidate.InUse || candidate.Generation != handle.Generation)
        {
            return false;
        }

        track = candidate;
        return true;
    }

    private void ReleaseTrack(Track track)
    {
        if (!track.InUse)
        {
            return;
        }

        if (track.Channel != null)
        {
            _worker.Release(track.Channel);
            track.Channel = null;
        }

        track.Reader?.Dispose();
        track.Reader = null;
        track.Voice = AudioVoiceHandle.None;
        track.InUse = false;
        track.IsFinishing = false;
        track.IsStarted = false;
        track.IsLooped = false;
        track.LoopStartSample = 0;
        track.Generation++;
        ActiveTrackCount--;
    }

    private sealed class Track
    {
        public IMusicStreamReader Reader;
        public StreamingWorker.Channel Channel;
        public int BytesPerSecond;
        public long HandedPosition;
        public AudioVoiceHandle Voice;
        public bool IsLooped;
        public long LoopStartSample;
        public bool IsFinishing;
        public bool IsStarted;
        public bool InUse;
        public int Generation;
        public string Name;
        public bool IsStarved;
        public bool HasWarnedUnderrun;
    }
}
