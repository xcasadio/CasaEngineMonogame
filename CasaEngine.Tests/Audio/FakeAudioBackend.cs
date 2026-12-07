using CasaEngine.Framework.Audio;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// In-memory <see cref="IAudioBackend"/> used by every audio test: buses, voice pool, fades and
/// music streaming are all verified against it, because no OpenAL device can be opened in CI.
/// It records what the engine asked for and lets a test drive the voices (finish them, saturate
/// the backend) with no timing dependency.
/// </summary>
public sealed class FakeAudioBackend : IAudioBackend, IAudioStreamPositionBackend
{
    private readonly List<Slot> _slots = new();

    public FakeAudioBackend(int voiceCapacity = 8)
    {
        VoiceCapacity = voiceCapacity;
        IsAvailable = true;
    }

    public bool IsAvailable { get; set; }

    public int VoiceCapacity { get; set; }

    /// <summary>True makes <see cref="Play"/> refuse every call while the backend still reports itself available (a Play refused after a voice was freed).</summary>
    public bool RefusesPlay { get; set; }

    public int ActiveVoiceCount
    {
        get
        {
            var count = 0;
            foreach (var slot in _slots)
            {
                if (slot.InUse)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Total number of accepted Play calls since creation.</summary>
    public int PlayCount { get; private set; }

    /// <summary>Total number of Play calls refused because no voice was available.</summary>
    public int RefusedPlayCount { get; private set; }

    /// <summary>Total number of <see cref="SetParameters"/> calls received (also those for a stale handle).</summary>
    public int SetParametersCount { get; private set; }

    /// <summary>Total number of <see cref="SetVolume"/> calls received (also those for a stale handle).</summary>
    public int SetVolumeCount { get; private set; }

    public bool IsDisposed { get; private set; }

    public AudioVoiceHandle Play(IAudioClip clip, in AudioVoiceParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(clip);

        if (IsDisposed || !IsAvailable || RefusesPlay || ActiveVoiceCount >= VoiceCapacity)
        {
            RefusedPlayCount++;
            return AudioVoiceHandle.None;
        }

        var index = FindFreeSlot();
        if (index < 0)
        {
            _slots.Add(new Slot());
            index = _slots.Count - 1;
        }

        var slot = _slots[index];
        slot.InUse = true;
        slot.Clip = clip;
        slot.Parameters = parameters;
        slot.State = AudioVoiceState.Playing;

        PlayCount++;
        return new AudioVoiceHandle(index, slot.Generation);
    }

    public void SetParameters(AudioVoiceHandle voice, in AudioVoiceParameters parameters)
    {
        SetParametersCount++;
        if (TryGetSlot(voice, out var slot))
        {
            slot.Parameters = parameters;
        }
    }

    public void SetVolume(AudioVoiceHandle voice, float volume)
    {
        SetVolumeCount++;
        if (TryGetSlot(voice, out var slot))
        {
            slot.Parameters = slot.Parameters.WithVolume(volume);
        }
    }

    public AudioVoiceState GetState(AudioVoiceHandle voice)
    {
        return TryGetSlot(voice, out var slot) ? slot.State : AudioVoiceState.Stopped;
    }

    public void Pause(AudioVoiceHandle voice)
    {
        if (TryGetSlot(voice, out var slot) && slot.State == AudioVoiceState.Playing)
        {
            slot.State = AudioVoiceState.Paused;
        }
    }

    public void Resume(AudioVoiceHandle voice)
    {
        if (TryGetSlot(voice, out var slot) && slot.State == AudioVoiceState.Paused)
        {
            slot.State = AudioVoiceState.Playing;
        }
    }

    public void Stop(AudioVoiceHandle voice)
    {
        if (TryGetSlot(voice, out var slot))
        {
            slot.State = AudioVoiceState.Stopped;
        }
    }

    public void Release(AudioVoiceHandle voice)
    {
        if (!TryGetSlot(voice, out var slot))
        {
            return;
        }

        slot.State = AudioVoiceState.Stopped;
        slot.InUse = false;
        slot.Clip = null;
        slot.IsStreaming = false;
        slot.PendingBuffers = 0;
        slot.SubmittedBuffers.Clear();
        slot.Generation++;
    }

    public void StopAll()
    {
        for (var i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            if (!slot.InUse)
            {
                continue;
            }

            slot.State = AudioVoiceState.Stopped;
            slot.InUse = false;
            slot.Clip = null;
            slot.Generation++;
        }
    }

    public bool SupportsStreaming { get; set; } = true;

    public AudioVoiceHandle CreateStreamingVoice(int sampleRate, int channelCount, in AudioVoiceParameters parameters)
    {
        if (IsDisposed || !IsAvailable || !SupportsStreaming)
        {
            RefusedPlayCount++;
            return AudioVoiceHandle.None;
        }

        // Same observable contract as the real backends: a bad channel count is a developer
        // error, a non-positive rate is refused like any stream the platform cannot play.
        if (channelCount is not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(nameof(channelCount), channelCount, "Only mono and stereo are supported.");
        }

        if (sampleRate <= 0 || ActiveVoiceCount >= VoiceCapacity)
        {
            RefusedPlayCount++;
            return AudioVoiceHandle.None;
        }

        var index = FindFreeSlot();
        if (index < 0)
        {
            _slots.Add(new Slot());
            index = _slots.Count - 1;
        }

        var slot = _slots[index];
        slot.InUse = true;
        slot.Clip = null;
        slot.Parameters = parameters;
        slot.State = AudioVoiceState.Stopped;
        slot.IsStreaming = true;
        slot.SampleRate = sampleRate;
        slot.ChannelCount = channelCount;
        slot.PendingBuffers = 0;
        slot.SubmittedBytes = 0;
        slot.PlayedFrames = 0;
        slot.SubmittedBuffers.Clear();

        StreamingVoiceCount++;
        return new AudioVoiceHandle(index, slot.Generation);
    }

    /// <summary>
    /// True copies every submitted buffer for inspection (see <see cref="GetSubmittedBuffers"/>).
    /// Defaults to false, so the allocation-free tests of streamed playback stay meaningful: only
    /// a test that actually needs to read the bytes back pays for the copy.
    /// </summary>
    public bool RecordSubmittedBuffers { get; set; }

    public void SubmitBuffer(AudioVoiceHandle voice, byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);

        if (!TryGetSlot(voice, out var slot) || !slot.IsStreaming || count <= 0)
        {
            return;
        }

        slot.PendingBuffers++;
        slot.SubmittedBytes += count;

        if (RecordSubmittedBuffers)
        {
            var copy = new byte[count];
            Buffer.BlockCopy(buffer, offset, copy, 0, count);
            slot.SubmittedBuffers.Add(copy);
        }
    }

    /// <summary>
    /// True makes <see cref="GetPendingBufferCount"/> always answer 0, regardless of what was
    /// submitted: simulates a backend that never reports its queue, to check that a feeder still
    /// bounds how many buffers it submits per <c>Update</c>.
    /// </summary>
    public bool ReportsZeroPendingBuffers { get; set; }

    public int GetPendingBufferCount(AudioVoiceHandle voice)
    {
        if (ReportsZeroPendingBuffers)
        {
            return 0;
        }

        return TryGetSlot(voice, out var slot) ? slot.PendingBuffers : 0;
    }

    public void Start(AudioVoiceHandle voice)
    {
        if (TryGetSlot(voice, out var slot) && slot.State != AudioVoiceState.Playing)
        {
            slot.State = AudioVoiceState.Playing;
        }
    }

    public void Dispose()
    {
        IsDisposed = true;
        StopAll();
    }

    // ---- test helpers -------------------------------------------------------

    /// <summary>Number of streaming voices created since construction.</summary>
    public int StreamingVoiceCount { get; private set; }

    /// <summary>Simulates the hardware consuming queued buffers.</summary>
    public void ConsumeBuffers(AudioVoiceHandle voice, int count = 1)
    {
        if (TryGetSlot(voice, out var slot))
        {
            slot.PendingBuffers = Math.Max(0, slot.PendingBuffers - count);
        }
    }

    /// <summary>
    /// False makes <see cref="TryGetPlayedFrames"/> report no position, as a backend without a position for streams does
    /// (the capability is still implemented: the type test cannot be switched off).
    /// </summary>
    public bool ReportsPlayedFrames { get; set; } = true;

    public bool TryGetPlayedFrames(AudioVoiceHandle voice, out long frames)
    {
        if (ReportsPlayedFrames && TryGetSlot(voice, out var slot) && slot.IsStreaming)
        {
            frames = slot.PlayedFrames;
            return true;
        }

        frames = 0;
        return false;
    }

    /// <summary>Simulates the hardware playing <paramref name="frames"/> more source frames of a streaming voice.</summary>
    public void AdvancePlayedFrames(AudioVoiceHandle voice, long frames)
    {
        if (TryGetSlot(voice, out var slot) && slot.IsStreaming)
        {
            slot.PlayedFrames += frames;
        }
    }

    /// <summary>Total bytes submitted on that voice.</summary>
    public long GetSubmittedBytes(AudioVoiceHandle voice)
    {
        return TryGetSlot(voice, out var slot) ? slot.SubmittedBytes : 0;
    }

    /// <summary>Every buffer submitted on that voice so far, each a separate copy, in order.</summary>
    public IReadOnlyList<byte[]> GetSubmittedBuffers(AudioVoiceHandle voice)
    {
        return TryGetSlot(voice, out var slot) ? slot.SubmittedBuffers : Array.Empty<byte[]>();
    }

    public bool IsStreamingVoice(AudioVoiceHandle voice)
    {
        return TryGetSlot(voice, out var slot) && slot.IsStreaming;
    }

    public int GetSampleRate(AudioVoiceHandle voice)
    {
        return TryGetSlot(voice, out var slot) ? slot.SampleRate : 0;
    }

    public int GetChannelCount(AudioVoiceHandle voice)
    {
        return TryGetSlot(voice, out var slot) ? slot.ChannelCount : 0;
    }

    /// <summary>Simulates a voice reaching the end of its clip, without releasing its slot.</summary>
    public void CompleteVoice(AudioVoiceHandle voice)
    {
        if (TryGetSlot(voice, out var slot))
        {
            slot.State = AudioVoiceState.Stopped;
        }
    }

    /// <summary>Simulates every playing voice reaching the end of its clip.</summary>
    public void CompleteAllVoices()
    {
        foreach (var slot in _slots)
        {
            if (slot.InUse)
            {
                slot.State = AudioVoiceState.Stopped;
            }
        }
    }

    public AudioVoiceParameters GetParameters(AudioVoiceHandle voice)
    {
        return TryGetSlot(voice, out var slot) ? slot.Parameters : default;
    }

    public IAudioClip GetClip(AudioVoiceHandle voice)
    {
        return TryGetSlot(voice, out var slot) ? slot.Clip : null;
    }

    public bool IsVoiceAlive(AudioVoiceHandle voice) => TryGetSlot(voice, out _);

    // ------------------------------------------------------------------------

    private int FindFreeSlot()
    {
        for (var i = 0; i < _slots.Count; i++)
        {
            if (!_slots[i].InUse)
            {
                return i;
            }
        }

        return -1;
    }

    private bool TryGetSlot(AudioVoiceHandle voice, out Slot slot)
    {
        slot = null;

        if (!voice.IsValid || voice.Index >= _slots.Count)
        {
            return false;
        }

        var candidate = _slots[voice.Index];
        if (!candidate.InUse || candidate.Generation != voice.Generation)
        {
            return false;
        }

        slot = candidate;
        return true;
    }

    private sealed class Slot
    {
        public bool InUse;
        public int Generation;
        public IAudioClip Clip;
        public AudioVoiceParameters Parameters;
        public AudioVoiceState State;

        public bool IsStreaming;
        public int SampleRate;
        public int ChannelCount;
        public int PendingBuffers;
        public long SubmittedBytes;
        public long PlayedFrames;
        public readonly List<byte[]> SubmittedBuffers = new();
    }
}
