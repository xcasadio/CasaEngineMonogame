using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Audio.Streaming;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// <see cref="MusicPlayer.Play(WavStreamReader, string, object, bool)"/>, <see cref="MusicPlayer.Start"/> and
/// <see cref="MusicPlayer.TryGetPlayedFrames"/>: a track played from a reader the caller opened (video sound T1.2).
/// </summary>
public class MusicPlayerReaderPlayTests
{
    private const int SampleRate = 22050;

    private static AudioService CreateService(out FakeAudioBackend backend)
    {
        backend = new FakeAudioBackend();
        return new AudioService(backend);
    }

    /// <summary>A reader on a wav stored behind some other bytes, as a container section is.</summary>
    private static WavStreamReader CreateReader(
        out MemoryStream container,
        int sampleCount = 4096,
        int sampleRate = SampleRate,
        int channelCount = 2)
    {
        var wav = WavBuilder.CreatePcm16(sampleRate, channelCount, sampleCount);
        var bytes = new byte[32 + wav.Length + 16];
        wav.CopyTo(bytes, 32);
        container = new MemoryStream(bytes);

        return new WavStreamReader(new WindowedReadStream(container, 32, wav.Length, ownsInner: true));
    }

    private static WavStreamReader CreateReader(int sampleCount = 4096) => CreateReader(out _, sampleCount);

    private static readonly AudioVoiceHandle FirstVoice = new(0, 0);

    [Fact]
    public void Play_WithoutStart_CreatesAVoiceThatIsNotStartedAndHasNoPlayedFrames()
    {
        var service = CreateService(out var backend);

        var track = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: false);

        Assert.True(track.IsValid);
        Assert.True(service.Music.IsAlive(track));
        Assert.Equal(1, backend.StreamingVoiceCount);
        Assert.Equal(AudioVoiceState.Stopped, backend.GetState(FirstVoice));
        Assert.False(service.Music.IsPlaying(track));

        Assert.True(service.Music.TryGetPlayedFrames(track, out var frames));
        Assert.Equal(0, frames);
        Assert.Equal(0, service.Music.GetPlayedFrames(track));
    }

    [Fact]
    public void Play_WithoutStart_StillQueuesTheFirstBuffers()
    {
        var service = CreateService(out var backend);

        var track = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: false);

        Assert.True(service.Music.GetPendingBufferCount(track) > 0);
        Assert.True(backend.GetSubmittedBytes(FirstVoice) > 0);
    }

    [Fact]
    public void Play_UsesTheFormatOfTheReader()
    {
        var service = CreateService(out var backend);

        service.Music.Play(CreateReader(out _, sampleRate: 11025, channelCount: 1), AudioBusNames.Music, null, start: false);

        Assert.Equal(11025, backend.GetSampleRate(FirstVoice));
        Assert.Equal(1, backend.GetChannelCount(FirstVoice));
    }

    [Fact]
    public void Start_StartsTheVoiceAndItsPlayedFramesFollowTheBackend()
    {
        var service = CreateService(out var backend);
        var track = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: false);

        service.Music.Start(track);

        Assert.True(service.Music.IsPlaying(track));
        Assert.Equal(AudioVoiceState.Playing, backend.GetState(FirstVoice));

        backend.AdvancePlayedFrames(FirstVoice, 500);

        Assert.True(service.Music.TryGetPlayedFrames(track, out var frames));
        Assert.Equal(500, frames);
        Assert.Equal(500, service.Music.GetPlayedFrames(track));
    }

    [Fact]
    public void Play_WithStart_StartsAtOnce()
    {
        var service = CreateService(out var backend);

        var track = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: true);

        Assert.True(service.Music.IsPlaying(track));
        Assert.Equal(AudioVoiceState.Playing, backend.GetState(FirstVoice));
    }

    [Fact]
    public void Start_TwiceDoesNotResumeAPausedTrack()
    {
        var service = CreateService(out var backend);
        var track = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: false);

        service.Music.Start(track);
        service.Music.Pause(track);
        service.Music.Start(track);

        Assert.Equal(AudioVoiceState.Paused, backend.GetState(FirstVoice));

        service.Music.Resume(track);

        Assert.Equal(AudioVoiceState.Playing, backend.GetState(FirstVoice));
    }

    [Fact]
    public void Start_AStaleOrEmptyHandleDoesNothing()
    {
        var service = CreateService(out var backend);
        var track = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: false);
        service.Music.Stop(track);

        service.Music.Start(track);
        service.Music.Start(MusicTrackHandle.None);

        Assert.Equal(0, service.Music.ActiveTrackCount);
        Assert.Equal(AudioVoiceState.Stopped, backend.GetState(FirstVoice));
    }

    [Fact]
    public void ATrackStartedAfterTheSlotWasReused_IsNotTheOldOne()
    {
        var service = CreateService(out _);
        var first = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: false);
        service.Music.Stop(first);
        var second = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: false);

        service.Music.Start(first);

        Assert.False(service.Music.IsPlaying(second));

        service.Music.Start(second);

        Assert.True(service.Music.IsPlaying(second));
    }

    [Fact]
    public void Play_UsesTheBusAndTheOwnerThatWereGiven()
    {
        var service = CreateService(out _);
        var owner = new object();
        var otherOwner = new object();

        var track = service.Music.Play(CreateReader(), AudioBusNames.Voice, owner, start: false);

        Assert.Equal(AudioBusNames.Voice, service.GetVoiceBus(FirstVoice));

        service.StopVoicesOwnedBy(otherOwner);
        Assert.True(service.Music.IsAlive(track));
        Assert.True(service.IsAlive(FirstVoice));

        service.StopVoicesOwnedBy(owner);
        Assert.False(service.IsAlive(FirstVoice));

        // The track notices the voice is gone on its next update.
        service.Update(0.016f);
        Assert.False(service.Music.IsAlive(track));
        Assert.Equal(0, service.Music.ActiveTrackCount);
    }

    [Fact]
    public void ATrackWithoutOwner_IsLeftAloneByAnOwnerCleanup()
    {
        var service = CreateService(out _);
        var track = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: false);

        service.StopVoicesOwnedBy(new object());

        Assert.True(service.Music.IsAlive(track));
    }

    [Fact]
    public void TheTrackIsNeverLooped()
    {
        var service = CreateService(out var backend);
        const int sampleCount = 1024;
        var track = service.Music.Play(CreateReader(sampleCount), AudioBusNames.Music, null, start: true);

        // The first queue fill read the whole file; a looped track would read it again.
        Assert.Equal(sampleCount * 2 * 2, backend.GetSubmittedBytes(FirstVoice));

        for (var i = 0; i < 200 && service.Music.IsAlive(track); i++)
        {
            backend.ConsumeBuffers(FirstVoice, 3);
            service.Update(0.016f);
        }

        Assert.False(service.Music.IsAlive(track));
        Assert.Equal(0, service.Music.ActiveTrackCount);
    }

    [Fact]
    public void Stop_ReleasesTheVoiceAndDisposesTheReader()
    {
        var service = CreateService(out _);
        var reader = CreateReader(out var container);
        var track = service.Music.Play(reader, AudioBusNames.Music, null, start: false);

        Assert.True(container.CanRead);

        service.Music.Stop(track);

        Assert.False(service.Music.IsAlive(track));
        Assert.False(service.IsAlive(FirstVoice));
        Assert.False(container.CanRead);
    }

    [Fact]
    public void Play_WhenTheServiceRefusesTheVoice_ReturnsNoneAndDisposesTheReader()
    {
        var service = CreateService(out var backend);
        backend.SupportsStreaming = false;
        var reader = CreateReader(out var container);

        var track = service.Music.Play(reader, AudioBusNames.Music, null, start: true);

        Assert.False(track.IsValid);
        Assert.Equal(0, service.Music.ActiveTrackCount);
        Assert.False(container.CanRead);
    }

    [Fact]
    public void Play_WhenThePlayerIsDisposed_ReturnsNoneAndDisposesTheReader()
    {
        var service = CreateService(out _);
        var player = new MusicPlayer(service);
        player.Dispose();
        var reader = CreateReader(out var container);

        var track = player.Play(reader, AudioBusNames.Music, null, start: true);

        Assert.False(track.IsValid);
        Assert.False(container.CanRead);
    }

    [Fact]
    public void Play_RejectsANullReaderAndAnEmptyBus()
    {
        var service = CreateService(out _);

        Assert.Throws<ArgumentNullException>(() => service.Music.Play(null, AudioBusNames.Music, null, start: true));
        Assert.Throws<ArgumentException>(() => service.Music.Play(CreateReader(), "", null, start: true));
        Assert.Throws<ArgumentNullException>(() => service.Music.Play(CreateReader(), null, null, start: true));
    }

    [Fact]
    public void TryGetPlayedFrames_ReportsNoPositionWhenTheBackendHasNone()
    {
        var service = CreateService(out var backend);
        backend.ReportsPlayedFrames = false;
        var track = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: true);
        backend.AdvancePlayedFrames(FirstVoice, 100);

        Assert.False(service.Music.TryGetPlayedFrames(track, out var frames));
        Assert.Equal(0, frames);
        Assert.Equal(0, service.Music.GetPlayedFrames(track));
    }

    [Fact]
    public void TryGetPlayedFrames_ReportsNoPositionForAStaleOrEmptyHandle()
    {
        var service = CreateService(out var backend);
        var track = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: true);
        backend.AdvancePlayedFrames(FirstVoice, 100);
        service.Music.Stop(track);

        Assert.False(service.Music.TryGetPlayedFrames(track, out var frames));
        Assert.Equal(0, frames);
        Assert.False(service.Music.TryGetPlayedFrames(MusicTrackHandle.None, out frames));
        Assert.Equal(0, frames);
    }

    [Fact]
    public void ThePlayerCommandsApplyToTheTrack()
    {
        var service = CreateService(out _);
        var track = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: true);

        service.Music.FadeVolume(track, 0.25f, 0f);
        Assert.Equal(0.25f, service.Music.GetVolume(track), 3);

        service.Music.Pause(track);
        Assert.False(service.Music.IsPlaying(track));
        Assert.True(service.Music.IsAlive(track));

        service.Music.Resume(track);
        Assert.True(service.Music.IsPlaying(track));
    }

    [Fact]
    public void TryGetPlayedFrames_DoesNotAllocate()
    {
        var service = CreateService(out var backend);
        var track = service.Music.Play(CreateReader(), AudioBusNames.Music, null, start: true);
        backend.AdvancePlayedFrames(FirstVoice, 100);
        service.Music.TryGetPlayedFrames(track, out _);

        var before = AllocationWindow.Start();
        long total = 0;

        for (var i = 0; i < 1000; i++)
        {
            service.Music.TryGetPlayedFrames(track, out var frames);
            total += frames + service.Music.GetPlayedFrames(track);
        }

        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(before, after);
        Assert.Equal(200_000, total);
    }

    [Fact]
    public void OnTheSoftwareBackend_ThePlayedFramesStayAtZeroUntilStartThenFollowTheMixer()
    {
        var output = new OfflineAudioOutput();
        using var backend = new SoftwareAudioBackend(output, 2);
        var service = new AudioService(backend);

        // One second of 11 025 Hz mono, played on a 48 kHz output.
        var track = service.Music.Play(CreateReader(out _, sampleCount: 11025, sampleRate: 11025, channelCount: 1), AudioBusNames.Music, null, start: false);
        Assert.True(track.IsValid);

        output.Pump(4800);

        Assert.True(service.Music.TryGetPlayedFrames(track, out var beforeStart));
        Assert.Equal(0, beforeStart);

        service.Music.Start(track);
        output.Pump(4800);

        // 0.1 s of output pulls 1102.5 source frames, plus the two of the interpolation window.
        Assert.True(service.Music.TryGetPlayedFrames(track, out var played));
        Assert.InRange(played, 1100, 1110);
    }
}
