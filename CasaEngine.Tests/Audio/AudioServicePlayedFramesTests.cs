using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using CasaEngine.Framework.Audio.Mixing;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// <see cref="AudioService.TryGetPlayedFrames"/> and the <see cref="IAudioStreamPositionBackend"/> capability of the
/// software backend, driven with an offline output (video sound T1.1).
/// </summary>
public class AudioServicePlayedFramesTests
{
    private const int Rate = 48000;

    private static byte[] MonoBytes(int frames)
    {
        var bytes = new byte[frames * 2];
        for (var i = 0; i < frames; i++)
        {
            BitConverter.TryWriteBytes(bytes.AsSpan(i * 2, 2), (short)(1000 + i % 100));
        }

        return bytes;
    }

    /// <summary>A backend that delegates to a <see cref="FakeAudioBackend"/> without implementing the position capability.</summary>
    private sealed class NoPositionBackend : IAudioBackend
    {
        private readonly FakeAudioBackend _inner = new();

        public bool IsAvailable => _inner.IsAvailable;

        public int VoiceCapacity => _inner.VoiceCapacity;

        public int ActiveVoiceCount => _inner.ActiveVoiceCount;

        public bool SupportsStreaming => _inner.SupportsStreaming;

        public AudioVoiceHandle Play(IAudioClip clip, in AudioVoiceParameters parameters) => _inner.Play(clip, parameters);

        public void SetParameters(AudioVoiceHandle voice, in AudioVoiceParameters parameters) => _inner.SetParameters(voice, parameters);

        public void SetVolume(AudioVoiceHandle voice, float volume) => _inner.SetVolume(voice, volume);

        public AudioVoiceState GetState(AudioVoiceHandle voice) => _inner.GetState(voice);

        public void Pause(AudioVoiceHandle voice) => _inner.Pause(voice);

        public void Resume(AudioVoiceHandle voice) => _inner.Resume(voice);

        public void Stop(AudioVoiceHandle voice) => _inner.Stop(voice);

        public void Release(AudioVoiceHandle voice) => _inner.Release(voice);

        public void StopAll() => _inner.StopAll();

        public AudioVoiceHandle CreateStreamingVoice(int sampleRate, int channelCount, in AudioVoiceParameters parameters)
            => _inner.CreateStreamingVoice(sampleRate, channelCount, parameters);

        public void SubmitBuffer(AudioVoiceHandle voice, byte[] buffer, int offset, int count) => _inner.SubmitBuffer(voice, buffer, offset, count);

        public int GetPendingBufferCount(AudioVoiceHandle voice) => _inner.GetPendingBufferCount(voice);

        public void Start(AudioVoiceHandle voice) => _inner.Start(voice);

        public void Dispose() => _inner.Dispose();
    }

    [Fact]
    public void TheSoftwareBackend_HasTheCapability_AndTheMonoGameAndNullBackendsDoNot()
    {
        Assert.True(typeof(IAudioStreamPositionBackend).IsAssignableFrom(typeof(SoftwareAudioBackend)));
        Assert.False(typeof(IAudioStreamPositionBackend).IsAssignableFrom(typeof(MonoGameAudioBackend)));
        Assert.False(typeof(IAudioStreamPositionBackend).IsAssignableFrom(typeof(NullAudioBackend)));
    }

    [Fact]
    public void SoftwareBackend_ReportsTheFramesTheMixerPulled()
    {
        var output = new OfflineAudioOutput();
        using var backend = new SoftwareAudioBackend(output, 2);
        var service = new AudioService(backend);
        var voice = service.PlayStream(Rate, 1, AudioBusNames.Music, AudioVoiceParameters.Default);
        service.SubmitStreamBuffer(voice, MonoBytes(4000), 0, 4000 * 2);

        Assert.True(service.TryGetPlayedFrames(voice, out var frames));
        Assert.Equal(0, frames);

        output.Pump(100);
        Assert.True(service.TryGetPlayedFrames(voice, out frames));
        Assert.Equal(0, frames);

        service.StartVoice(voice);
        output.Pump(500);
        Assert.True(service.TryGetPlayedFrames(voice, out frames));
        Assert.Equal(502, frames);
    }

    [Fact]
    public void SoftwareBackend_DoesNotAdvanceInPause()
    {
        var output = new OfflineAudioOutput();
        using var backend = new SoftwareAudioBackend(output, 2);
        var service = new AudioService(backend);
        var voice = service.PlayStream(Rate, 1, AudioBusNames.Music, AudioVoiceParameters.Default);
        service.SubmitStreamBuffer(voice, MonoBytes(4000), 0, 4000 * 2);
        service.StartVoice(voice);
        output.Pump(200);
        service.TryGetPlayedFrames(voice, out var before);

        service.Pause(voice);
        output.Pump(300);
        service.TryGetPlayedFrames(voice, out var paused);

        service.Resume(voice);
        output.Pump(100);
        service.TryGetPlayedFrames(voice, out var resumed);

        Assert.Equal(before, paused);
        Assert.Equal(before + 100, resumed);
    }

    [Fact]
    public void SoftwareBackend_DoesNotAdvanceOnAnUnderrun()
    {
        var output = new OfflineAudioOutput();
        using var backend = new SoftwareAudioBackend(output, 2);
        var service = new AudioService(backend);
        var voice = service.PlayStream(Rate, 1, AudioBusNames.Music, AudioVoiceParameters.Default);
        service.SubmitStreamBuffer(voice, MonoBytes(100), 0, 100 * 2);
        service.StartVoice(voice);

        output.Pump(1000);
        service.TryGetPlayedFrames(voice, out var starved);
        output.Pump(1000);
        service.TryGetPlayedFrames(voice, out var stillStarved);

        Assert.Equal(100, starved);
        Assert.Equal(100, stillStarved);
    }

    [Fact]
    public void SoftwareBackend_ARecycledVoiceStartsAgainFromZero()
    {
        var output = new OfflineAudioOutput();
        using var backend = new SoftwareAudioBackend(output, 1);
        var service = new AudioService(backend);
        var first = service.PlayStream(Rate, 1, AudioBusNames.Music, AudioVoiceParameters.Default);
        service.SubmitStreamBuffer(first, MonoBytes(4000), 0, 4000 * 2);
        service.StartVoice(first);
        output.Pump(300);
        service.TryGetPlayedFrames(first, out var firstFrames);
        Assert.True(firstFrames > 0);
        service.Stop(first);
        output.Pump(10);

        var second = service.PlayStream(Rate, 1, AudioBusNames.Music, AudioVoiceParameters.Default);
        Assert.True(second.IsValid);
        Assert.Equal(first.Index, second.Index);

        Assert.True(service.TryGetPlayedFrames(second, out var frames));
        Assert.Equal(0, frames);

        output.Pump(10);
        Assert.True(service.TryGetPlayedFrames(second, out frames));
        Assert.Equal(0, frames);

        // The handle of the stopped voice is stale.
        Assert.False(service.TryGetPlayedFrames(first, out frames));
        Assert.Equal(0, frames);
    }

    [Fact]
    public void AResidentVoiceAndAnInvalidHandle_HaveNoPosition()
    {
        var output = new OfflineAudioOutput();
        using var backend = new SoftwareAudioBackend(output, 2);
        var service = new AudioService(backend);
        var clip = new PcmAudioClip(new short[1000], Rate, 1);
        var resident = service.PlayClip(clip, AudioBusNames.Sfx, AudioVoiceParameters.Default);
        Assert.True(resident.IsValid);

        Assert.False(service.TryGetPlayedFrames(resident, out var frames));
        Assert.Equal(0, frames);
        Assert.False(service.TryGetPlayedFrames(AudioVoiceHandle.None, out frames));
        Assert.Equal(0, frames);
    }

    [Fact]
    public void ABackendWithoutTheCapability_ReportsNoPosition()
    {
        var service = new AudioService(new NoPositionBackend());
        var voice = service.PlayStream(Rate, 1, AudioBusNames.Music, AudioVoiceParameters.Default);
        Assert.True(voice.IsValid);

        Assert.False(service.TryGetPlayedFrames(voice, out var frames));
        Assert.Equal(0, frames);
    }

    [Fact]
    public void FakeBackend_ReportsTheFramesATestAdvances_AndCanReportNone()
    {
        var backend = new FakeAudioBackend();
        var service = new AudioService(backend);
        var voice = service.PlayStream(Rate, 1, AudioBusNames.Music, AudioVoiceParameters.Default);

        Assert.True(service.TryGetPlayedFrames(voice, out var frames));
        Assert.Equal(0, frames);

        backend.AdvancePlayedFrames(voice, 1234);
        Assert.True(service.TryGetPlayedFrames(voice, out frames));
        Assert.Equal(1234, frames);

        backend.ReportsPlayedFrames = false;
        Assert.False(service.TryGetPlayedFrames(voice, out frames));
        Assert.Equal(0, frames);
    }

    [Fact]
    public void TryGetPlayedFrames_DoesNotAllocate()
    {
        var output = new OfflineAudioOutput();
        using var backend = new SoftwareAudioBackend(output, 2);
        var service = new AudioService(backend);
        var voice = service.PlayStream(Rate, 1, AudioBusNames.Music, AudioVoiceParameters.Default);
        service.SubmitStreamBuffer(voice, MonoBytes(1000), 0, 1000 * 2);
        service.StartVoice(voice);
        output.Pump(100);
        service.TryGetPlayedFrames(voice, out _);

        var before = AllocationWindow.Start();
        long total = 0;

        for (var i = 0; i < 1000; i++)
        {
            service.TryGetPlayedFrames(voice, out var frames);
            total += frames;
        }

        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(before, after);
        Assert.True(total > 0);
    }
}
