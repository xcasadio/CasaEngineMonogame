using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Streaming;
using CasaEngine.Framework.Audio.Decoding;
using CasaEngine.Framework.Audio.Mixing;
using Xunit;

namespace CasaEngine.Tests.Audio;

public class MusicPlayerTests
{
    // Big enough that the queue can hold the default depth (24 buffers) plus two: one 16 KB buffer is
    // 4096 stereo 16 bit samples, so 26 buffers are 106 496 samples and a shorter file would end before
    // the queue is full.
    private const int SampleCount = 106496;

    private static AudioService CreateService(out FakeAudioBackend backend, out FakeAudioClipProvider provider)
    {
        backend = new FakeAudioBackend();
        provider = new FakeAudioClipProvider();
        return new AudioService(backend) { ClipProvider = provider };
    }

    private static SoundAsset CreateStreamingAsset(
        FakeAudioClipProvider provider,
        string name = "theme",
        bool isLooped = false,
        int sampleCount = SampleCount)
    {
        var wav = WavBuilder.CreatePcm16(sampleRate: 22050, channelCount: 2, sampleCount: sampleCount, formatChunkSize: 18);

        return new SoundAsset
        {
            Name = name,
            AudioFileAssetId = provider.RegisterStream(wav),
            BusName = AudioBusNames.Music,
            IsStreaming = true,
            IsLooped = isLooped,
        };
    }

    private const string LoopOgg = "sweep-noise-stereo-44100-q10.ogg";

    private static SoundAsset CreateOggAsset(FakeAudioClipProvider provider, string fileName = LoopOgg, bool isLooped = true)
    {
        return new SoundAsset
        {
            Name = "ogg-theme",
            AudioFileAssetId = provider.RegisterStream(AudioFixtures.ReadBytes(fileName)),
            BusName = AudioBusNames.Music,
            IsStreaming = true,
            IsLooped = isLooped,
        };
    }

    [Fact]
    public void Play_StreamsAnOggFileWithItsFormat()
    {
        var service = CreateService(out var backend, out var provider);

        var track = service.Music.Play(CreateOggAsset(provider, AudioFixtures.MonoOgg22050));

        Assert.True(track.IsValid);
        Assert.Equal(1, backend.StreamingVoiceCount);
        var voice = new AudioVoiceHandle(0, 0);
        Assert.Equal(22050, backend.GetSampleRate(voice));
        Assert.Equal(1, backend.GetChannelCount(voice));
    }

    [Fact]
    public void ALoopingOgg_PlaysTheDecodedFileOverSeveralTurns_FromItsLoopStart()
    {
        const int loopStartFrame = 100_000;
        var decoded = OggDecoder.Decode(AudioFixtures.ReadBytes(LoopOgg), LoopOgg);
        var service = CreateService(out var backend, out var provider);
        backend.RecordSubmittedBuffers = true;
        var asset = CreateOggAsset(provider);
        asset.LoopStartSample = loopStartFrame;

        service.Music.Play(asset);
        var voice = new AudioVoiceHandle(0, 0);
        var turnBytes = decoded.Samples.Length * sizeof(short);
        for (var i = 0; i < 2000 && backend.GetSubmittedBytes(voice) < 4L * turnBytes; i++)
        {
            backend.ConsumeBuffers(voice, 4);
            service.Update(0.016f);
        }

        var submitted = backend.GetSubmittedBuffers(voice).SelectMany(buffer => buffer).ToArray();
        Assert.True(submitted.Length >= 4 * turnBytes);

        var sample = 0;
        for (var i = 0; i + 1 < submitted.Length; i += 2)
        {
            var actual = (short)(submitted[i] | (submitted[i + 1] << 8));
            // One step of tolerance: the two decoders do not round the last bit alike.
            Assert.True(Math.Abs(actual - decoded.Samples[sample]) <= 1, $"byte {i}: {actual} for {decoded.Samples[sample]}");
            if (++sample == decoded.Samples.Length)
            {
                sample = loopStartFrame * 2;
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADamagedLoopingOgg_WithALoopStartPastTheDamage_PlaysOnWithoutThrowing(bool useWorker)
    {
        var bytes = AudioFixtures.ReadBytes(LoopOgg);
        Array.Clear(bytes, 120_000, 100);
        var backend = new FakeAudioBackend();
        var provider = new FakeAudioClipProvider();
        var service = new AudioService(backend) { ClipProvider = provider };
        var player = new MusicPlayer(service, useWorker);
        var voice = new AudioVoiceHandle(0, 0);

        try
        {
            var track = player.Play(new SoundAsset
            {
                Name = "damaged-theme",
                AudioFileAssetId = provider.RegisterStream(bytes),
                BusName = AudioBusNames.Music,
                IsStreaming = true,
                IsLooped = true,
                LoopStartSample = 200_000,
            });

            Assert.True(SpinWait.SpinUntil(
                () =>
                {
                    backend.ConsumeBuffers(voice, 4);
                    player.Update(0.016f);
                    return backend.GetSubmittedBytes(voice) > 4_000_000;
                },
                TimeSpan.FromSeconds(10)), $"submitted {backend.GetSubmittedBytes(voice)} alive {player.IsAlive(track)}");
            Assert.True(player.IsAlive(track), "dead");
        }
        finally
        {
            player.Dispose();
        }
    }

    [Fact]
    public void ALoopingOggReadOnTheStreamingThread_PlaysTheDecodedFileOverItsTurns()
    {
        var decoded = OggDecoder.Decode(AudioFixtures.ReadBytes(LoopOgg), LoopOgg);
        var backend = new FakeAudioBackend { RecordSubmittedBuffers = true };
        var provider = new FakeAudioClipProvider();
        var service = new AudioService(backend) { ClipProvider = provider };
        var player = new MusicPlayer(service, useWorker: true);
        var voice = new AudioVoiceHandle(0, 0);

        try
        {
            player.Play(CreateOggAsset(provider));
            Assert.True(SpinWait.SpinUntil(
                () =>
                {
                    backend.ConsumeBuffers(voice, 4);
                    player.Update(0.016f);
                    return backend.GetSubmittedBytes(voice) > 3L * decoded.Samples.Length * sizeof(short);
                },
                TimeSpan.FromSeconds(10)));

            var submitted = backend.GetSubmittedBuffers(voice).SelectMany(buffer => buffer).ToArray();
            var wrong = 0;
            for (var i = 0; i + 1 < submitted.Length; i += 2)
            {
                var actual = (short)(submitted[i] | (submitted[i + 1] << 8));
                if (Math.Abs(actual - decoded.Samples[i / 2 % decoded.Samples.Length]) > 1)
                {
                    wrong++;
                }
            }

            Assert.Equal(0, wrong);
        }
        finally
        {
            player.Dispose();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Crossfade_GoesFromAWavToAnOggAndBack(bool wavFirst)
    {
        var service = CreateService(out _, out var provider);
        var wav = CreateStreamingAsset(provider, "wav", isLooped: true);
        var ogg = CreateOggAsset(provider);
        var first = service.Music.Play(wavFirst ? wav : ogg);

        var second = service.Music.Crossfade(first, wavFirst ? ogg : wav, 1f);

        Assert.True(second.IsValid);
        service.Update(0.5f);
        Assert.Equal(2, service.Music.ActiveTrackCount);
        service.Update(0.5f);
        Assert.False(service.Music.IsAlive(first));
        Assert.True(service.Music.IsPlaying(second));
    }

    [Fact]
    public void AnOggTrack_PausesTellsItsPositionAndClosesItsFileWhenStopped()
    {
        var backend = new FakeAudioBackend();
        var provider = new TrackedStreamProvider(AudioFixtures.ReadBytes(LoopOgg));
        var service = new AudioService(backend) { ClipProvider = provider };
        var asset = new SoundAsset
        {
            Name = "ogg-theme", AudioFileAssetId = Guid.NewGuid(), BusName = AudioBusNames.Music, IsStreaming = true, IsLooped = true,
        };

        var track = service.Music.Play(asset);
        service.Music.Pause(track);
        Assert.False(service.Music.IsPlaying(track));
        service.Music.Resume(track);
        Assert.True(service.Music.IsPlaying(track));

        // Twenty-four 16 KB buffers were queued at 176 400 bytes per second.
        Assert.Equal(24 * 16384 / 176400d, service.Music.GetPosition(track).TotalSeconds, 2);
        Assert.True(provider.Stream.CanRead);

        service.Music.Stop(track);

        Assert.False(service.Music.IsAlive(track));
        Assert.False(provider.Stream.CanRead);
    }

    [Fact]
    public void ADamagedOggThatCannotBeOpened_IsRefusedInsteadOfThrowing()
    {
        var service = CreateService(out var backend, out var provider);
        var bytes = new byte[2048];
        "OggS"u8.CopyTo(bytes);
        var asset = new SoundAsset { Name = "fake", IsStreaming = true, AudioFileAssetId = provider.RegisterStream(bytes) };

        Assert.False(service.Music.Play(asset).IsValid);
        Assert.Equal(0, backend.StreamingVoiceCount);
    }

    [Fact]
    public void AMusicReadTooSlowly_GoesSilentResumesWhereItStoppedAndWarnsOnce()
    {
        const int headerLength = 46;
        var wav = WavBuilder.CreatePcm16(sampleRate: 22050, channelCount: 2, sampleCount: 1_000_000, formatChunkSize: 18);
        // The first queue, read by Play on the calling thread, then nothing more.
        var stream = new GatedStream(wav, headerLength + 24 * 16384);
        var backend = new FakeAudioBackend { RecordSubmittedBuffers = true };
        var service = new AudioService(backend) { ClipProvider = new SingleStreamProvider(stream) };
        var player = new MusicPlayer(service, useWorker: true);
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        var voice = new AudioVoiceHandle(0, 0);

        try
        {
            player.Play(new SoundAsset
            {
                Name = "slow-music", AudioFileAssetId = Guid.NewGuid(), BusName = AudioBusNames.Music, IsStreaming = true,
            });

            backend.ConsumeBuffers(voice, 100);
            player.Update(0.016f);
            player.Update(0.016f);
            Assert.Equal(1, player.UnderrunCount);

            var submittedBefore = backend.GetSubmittedBytes(voice);
            stream.Limit = long.MaxValue;
            Assert.True(SpinWait.SpinUntil(
                () =>
                {
                    player.Update(0.016f);
                    return backend.GetSubmittedBytes(voice) > submittedBefore;
                },
                TimeSpan.FromSeconds(5)));

            stream.Limit = 0;
            Assert.True(SpinWait.SpinUntil(
                () =>
                {
                    backend.ConsumeBuffers(voice, 100);
                    player.Update(0.016f);
                    return player.UnderrunCount == 2;
                },
                TimeSpan.FromSeconds(5)));

            // Nothing skipped, nothing played twice.
            var submitted = backend.GetSubmittedBuffers(voice).SelectMany(buffer => buffer).ToArray();
            Assert.Equal(wav.AsSpan(headerLength, submitted.Length).ToArray(), submitted);
            Assert.Single(logger.Warnings, warning => warning.Contains("slow-music"));
        }
        finally
        {
            Logs.RemoveLogger(logger);
            stream.Limit = long.MaxValue;
            player.Dispose();
        }
    }

    /// <summary>A stream whose reads wait while they would go past <see cref="Limit"/>: a slow disk.</summary>
    private sealed class GatedStream : MemoryStream
    {
        private long _limit;

        public GatedStream(byte[] content, long limit)
            : base(content, writable: false)
        {
            _limit = limit;
        }

        public long Limit
        {
            set => Interlocked.Exchange(ref _limit, value);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            while (Position + count > Interlocked.Read(ref _limit))
            {
                Thread.Sleep(1);
            }

            return base.Read(buffer, offset, count);
        }

        public override int Read(Span<byte> buffer)
        {
            var copy = new byte[buffer.Length];
            var read = Read(copy, 0, copy.Length);
            copy.AsSpan(0, read).CopyTo(buffer);
            return read;
        }
    }

    private sealed class SingleStreamProvider : IAudioClipProvider
    {
        private readonly Stream _stream;

        public SingleStreamProvider(Stream stream) => _stream = stream;

        public IAudioClip GetClip(Guid audioFileAssetId) => null;

        public Stream OpenStream(Guid audioFileAssetId) => _stream;
    }

    private sealed class WarningLogger : ILogger
    {
        private readonly object _gate = new();
        private readonly List<string> _warnings = new();

        public string[] Warnings
        {
            get
            {
                lock (_gate)
                {
                    return _warnings.ToArray();
                }
            }
        }

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg)
        {
        }

        public void WriteWarning(string msg)
        {
            lock (_gate)
            {
                _warnings.Add(msg);
            }
        }

        public void WriteError(string msg)
        {
        }

        public void Close()
        {
        }
    }

    private sealed class TrackedStreamProvider : IAudioClipProvider
    {
        private readonly byte[] _content;

        public TrackedStreamProvider(byte[] content) => _content = content;

        public MemoryStream Stream { get; private set; }

        public IAudioClip GetClip(Guid audioFileAssetId) => null;

        public Stream OpenStream(Guid audioFileAssetId) => Stream = new MemoryStream(_content, writable: false);
    }

    [Fact]
    public void Play_StartsAStreamAndQueuesAhead()
    {
        var service = CreateService(out var backend, out var provider);
        var asset = CreateStreamingAsset(provider);

        var track = service.Music.Play(asset);

        Assert.True(track.IsValid);
        Assert.True(service.Music.IsPlaying(track));
        Assert.Equal(1, service.Music.ActiveTrackCount);
        Assert.Equal(1, backend.StreamingVoiceCount);

        // Buffers are queued before the voice starts, so it cannot starve on the first frame.
        Assert.Equal(24, service.Music.GetPendingBufferCount(track));
    }

    [Fact]
    public void Play_UsesTheFormatOfTheFile()
    {
        var service = CreateService(out var backend, out var provider);
        var asset = CreateStreamingAsset(provider);

        service.Music.Play(asset);

        var voice = new AudioVoiceHandle(0, 0);
        Assert.Equal(22050, backend.GetSampleRate(voice));
        Assert.Equal(2, backend.GetChannelCount(voice));
    }

    [Fact]
    public void Update_TopsTheQueueBackUpAsBuffersAreConsumed()
    {
        var service = CreateService(out var backend, out var provider);
        var track = service.Music.Play(CreateStreamingAsset(provider));
        var voice = new AudioVoiceHandle(0, 0);

        backend.ConsumeBuffers(voice, 2);
        Assert.Equal(22, service.Music.GetPendingBufferCount(track));

        service.Update(0.016f);

        Assert.Equal(24, service.Music.GetPendingBufferCount(track));
    }

    [Fact]
    public void ANonLoopingTrack_EndsOnceEverythingHasBeenPlayed()
    {
        var service = CreateService(out var backend, out var provider);
        var track = service.Music.Play(CreateStreamingAsset(provider, sampleCount: 2048));
        var voice = new AudioVoiceHandle(0, 0);

        for (var i = 0; i < 200 && service.Music.IsAlive(track); i++)
        {
            backend.ConsumeBuffers(voice, 3);
            service.Update(0.016f);
        }

        Assert.False(service.Music.IsAlive(track));
        Assert.Equal(0, service.Music.ActiveTrackCount);
    }

    [Fact]
    public void ALoopingTrack_RewindsInsteadOfEnding()
    {
        var service = CreateService(out var backend, out var provider);
        var track = service.Music.Play(CreateStreamingAsset(provider, isLooped: true, sampleCount: 1024));
        var voice = new AudioVoiceHandle(0, 0);

        var fileBytes = 1024 * 2 * 2;

        for (var i = 0; i < 50; i++)
        {
            backend.ConsumeBuffers(voice, 3);
            service.Update(0.016f);
        }

        Assert.True(service.Music.IsAlive(track));
        // More bytes went out than the file holds: it looped.
        Assert.True(backend.GetSubmittedBytes(voice) > fileBytes);
    }

    [Fact]
    public void Play_WithAFadeIn_StartsSilentAndRampsUp()
    {
        var service = CreateService(out var backend, out var provider);
        var track = service.Music.Play(CreateStreamingAsset(provider, isLooped: true), fadeInSeconds: 1f);
        var voice = new AudioVoiceHandle(0, 0);

        Assert.Equal(0f, backend.GetParameters(voice).Volume, 4);

        service.Update(0.5f);
        Assert.Equal(0.5f, backend.GetParameters(voice).Volume, 4);

        service.Update(0.5f);
        Assert.Equal(1f, backend.GetParameters(voice).Volume, 4);
        Assert.True(service.Music.IsAlive(track));
    }

    [Fact]
    public void Stop_WithAFadeOut_KeepsTheTrackUntilTheRampEnds()
    {
        var service = CreateService(out _, out var provider);
        var track = service.Music.Play(CreateStreamingAsset(provider, isLooped: true));

        service.Music.Stop(track, 1f);

        service.Update(0.5f);
        Assert.True(service.Music.IsAlive(track));

        service.Update(0.5f);
        Assert.False(service.Music.IsAlive(track));
        Assert.Equal(0, service.Music.ActiveTrackCount);
    }

    [Fact]
    public void Stop_WithoutFade_DropsTheTrackImmediately()
    {
        var service = CreateService(out _, out var provider);
        var track = service.Music.Play(CreateStreamingAsset(provider));

        service.Music.Stop(track);

        Assert.False(service.Music.IsAlive(track));
        Assert.Equal(0, service.Music.ActiveTrackCount);
    }

    [Fact]
    public void Crossfade_PlaysBothTracksDuringTheTransitionThenKeepsOnlyTheNewOne()
    {
        var service = CreateService(out _, out var provider);
        var first = service.Music.Play(CreateStreamingAsset(provider, "first", isLooped: true));

        var second = service.Music.Crossfade(first, CreateStreamingAsset(provider, "second", isLooped: true), 1f);

        Assert.True(second.IsValid);
        Assert.NotEqual(first, second);
        Assert.Equal(2, service.Music.ActiveTrackCount);

        service.Update(0.5f);
        Assert.Equal(2, service.Music.ActiveTrackCount);
        Assert.True(service.Music.GetVolume(first) > 0f);
        Assert.True(service.Music.GetVolume(second) > 0f);

        service.Update(0.5f);
        Assert.False(service.Music.IsAlive(first));
        Assert.True(service.Music.IsAlive(second));
        Assert.Equal(1, service.Music.ActiveTrackCount);
        Assert.Equal(1f, service.Music.GetVolume(second), 4);
    }

    [Fact]
    public void Crossfade_KeepsTheCurrentTrackWhenTheNewOneCannotStart()
    {
        var service = CreateService(out _, out var provider);
        var first = service.Music.Play(CreateStreamingAsset(provider, "first", isLooped: true));
        var broken = new SoundAsset { Name = "broken", IsStreaming = true, AudioFileAssetId = Guid.NewGuid() };

        var second = service.Music.Crossfade(first, broken, 1f);

        Assert.False(second.IsValid);
        Assert.True(service.Music.IsAlive(first));
    }

    [Fact]
    public void ANonStreamingAsset_IsRefused()
    {
        var service = CreateService(out _, out var provider);
        var asset = CreateStreamingAsset(provider);
        asset.IsStreaming = false;

        Assert.False(service.Music.Play(asset).IsValid);
    }

    [Fact]
    public void AnUnreadableFile_IsRefusedInsteadOfThrowing()
    {
        var service = CreateService(out _, out _);
        var asset = new SoundAsset { Name = "dangling", IsStreaming = true, AudioFileAssetId = Guid.NewGuid() };

        Assert.False(service.Music.Play(asset).IsValid);
        Assert.Equal(0, service.Music.ActiveTrackCount);
    }

    [Fact]
    public void AWavThatCannotBeStreamed_IsRefusedInsteadOfThrowing()
    {
        var service = CreateService(out _, out var provider);
        var eightBitWav = WavBuilder.Create(WavBuilder.PcmFormatTag, 22050, 1, 8, new byte[256]);
        var asset = new SoundAsset
        {
            Name = "8bit",
            IsStreaming = true,
            AudioFileAssetId = provider.RegisterStream(eightBitWav),
        };

        Assert.False(service.Music.Play(asset).IsValid);
    }

    [Fact]
    public void TheMusicBusScalesTheTrack()
    {
        var service = CreateService(out var backend, out var provider);
        service.Mixer.GetBus(AudioBusNames.Music).Volume = 0.25f;

        service.Music.Play(CreateStreamingAsset(provider, isLooped: true));

        Assert.Equal(0.25f, backend.GetParameters(new AudioVoiceHandle(0, 0)).Volume, 4);
    }

    [Fact]
    public void PauseAndResume_MoveTheTrackState()
    {
        var service = CreateService(out _, out var provider);
        var track = service.Music.Play(CreateStreamingAsset(provider, isLooped: true));

        service.Music.Pause(track);
        Assert.False(service.Music.IsPlaying(track));

        service.Music.Resume(track);
        Assert.True(service.Music.IsPlaying(track));
    }

    [Fact]
    public void StopAll_DropsEveryTrack()
    {
        var service = CreateService(out _, out var provider);
        service.Music.Play(CreateStreamingAsset(provider, "a", isLooped: true));
        service.Music.Play(CreateStreamingAsset(provider, "b", isLooped: true));

        service.Music.StopAll();

        Assert.Equal(0, service.Music.ActiveTrackCount);
    }

    [Fact]
    public void GetPosition_FollowsTheDecoder()
    {
        var service = CreateService(out _, out var provider);
        var track = service.Music.Play(CreateStreamingAsset(provider, isLooped: true));

        // Twenty-four 16 KB buffers were queued at 88200 bytes per second.
        Assert.True(service.Music.GetPosition(track) > TimeSpan.Zero);
    }

    [Fact]
    public void OperationsOnAStaleTrackHandle_AreIgnored()
    {
        var service = CreateService(out _, out var provider);
        var track = service.Music.Play(CreateStreamingAsset(provider));
        service.Music.Stop(track);

        service.Music.Stop(track);
        service.Music.Pause(track);
        service.Music.Resume(track);
        service.Music.FadeVolume(track, 0.5f, 1f);

        Assert.False(service.Music.IsAlive(track));
        Assert.Equal(0f, service.Music.GetVolume(track));
        Assert.Equal(TimeSpan.Zero, service.Music.GetPosition(track));
    }

    [Fact]
    public void Update_DoesNotAllocateWhileStreaming()
    {
        var service = CreateService(out var backend, out var provider);
        service.Music.Play(CreateStreamingAsset(provider, isLooped: true, sampleCount: 65536));
        var voice = new AudioVoiceHandle(0, 0);

        for (var i = 0; i < 10; i++)
        {
            backend.ConsumeBuffers(voice, 2);
            service.Update(0.016f);
        }

        var before = AllocationWindow.Start();
        for (var i = 0; i < 200; i++)
        {
            backend.ConsumeBuffers(voice, 2);
            service.Update(0.016f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
