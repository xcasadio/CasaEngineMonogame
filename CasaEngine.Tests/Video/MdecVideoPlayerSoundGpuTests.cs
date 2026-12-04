using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Video;
using CasaEngine.Tests.Audio;
using CasaEngine.Tests.UI.Backend;
using Xunit;

namespace CasaEngine.Tests.Video;

/// <summary>
/// The sound of <see cref="MdecVideoPlayer"/> (video sound T2.1): the track made from the audio section of the container,
/// the clock that follows the frames it has played, and the fall back to the time given to <c>Advance</c> (plan decision D4).
/// The audio is a <see cref="FakeAudioBackend"/> whose played frames the test drives; the player runs on the real device.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class MdecVideoPlayerSoundGpuTests : IDisposable
{
    private const int SoundRate = 22050;

    // 10 images per second at 22050 Hz: one image lasts 2205 frames of the sound.
    private const int FramesPerImage = 2205;

    private readonly List<string> _files = new();

    public void Dispose()
    {
        foreach (var file in _files)
        {
            File.Delete(file);
        }
    }

    private static byte[] Frame(int index)
    {
        var luma = -300 + index * 20;
        var blocks = new[]
        {
            new MdecTestBlock(index % 5 * 8 - 16),
            new MdecTestBlock(16 - index % 3 * 8),
            new MdecTestBlock(luma),
            new MdecTestBlock(luma),
            new MdecTestBlock(luma),
            new MdecTestBlock(luma),
        };
        return MdecTestEncoder.Encode(1 + index % 3, index % 4 + 1, blocks);
    }

    private static byte[] Wav(int sampleCount) => WavBuilder.CreatePcm16(SoundRate, 1, sampleCount);

    /// <summary>A video of <paramref name="frameCount"/> images at 10 per second, with the given audio section, if any.</summary>
    private string WriteVideo(int frameCount, byte[] audio, uint rateNumerator = 10, uint rateDenominator = 1)
    {
        var frames = new List<byte[]>();
        for (var i = 0; i < frameCount; i++)
        {
            frames.Add(Frame(i));
        }

        var path = Path.Combine(Path.GetTempPath(), $"player-sound-{Guid.NewGuid():N}.mdecvideo");
        File.WriteAllBytes(path, MdecTestContainerWriter.Write(frames, 16, 16, rateNumerator, rateDenominator, audio));
        _files.Add(path);
        return path;
    }

    private static MdecVideoPlayer NewPlayer(
        string path, AudioService service, string bus = null, object owner = null)
        => new(GpuDeviceHost.Instance.GraphicsDevice, MdecVideoAsset.Load(path), null, service, bus, owner);

    private static AudioService NewService(out FakeAudioBackend backend, int voiceCapacity = 8)
    {
        backend = new FakeAudioBackend(voiceCapacity);
        return new AudioService(backend);
    }

    /// <summary>The streaming voice the backend holds in its first slot, whatever its generation.</summary>
    private static AudioVoiceHandle Voice(FakeAudioBackend backend)
    {
        for (var generation = 0; generation < 8; generation++)
        {
            var handle = new AudioVoiceHandle(0, generation);
            if (backend.IsStreamingVoice(handle))
            {
                return handle;
            }
        }

        throw new InvalidOperationException("The backend holds no streaming voice.");
    }

    private static void Advance(MdecVideoPlayer player, double seconds) => player.Advance(TimeSpan.FromSeconds(seconds));

    private static void Step(MdecVideoPlayer player) => player.Advance(TimeSpan.FromMilliseconds(1));

    [GpuFact]
    public void Constructor_CreatesTheTrackWithoutStartingIt_AndTheFirstAdvanceStartsIt()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);

            Assert.True(player.HasSound);
            Assert.Equal(1, service.Music.ActiveTrackCount);
            var voice = Voice(backend);
            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));

            player.Advance(TimeSpan.Zero);
            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));

            Step(player);
            Assert.Equal(AudioVoiceState.Playing, backend.GetState(voice));
            Assert.Equal(SoundRate, backend.GetSampleRate(voice));
            Assert.Equal(1, backend.GetChannelCount(voice));
        });
    }

    [GpuFact]
    public void Picture_FollowsThePlayedFrames_NotTheTimeReceived()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);
            var voice = Voice(backend);

            // The time given means nothing while nothing was played.
            Advance(player, 0.5);
            Assert.True(player.IsSoundClock);
            Assert.Equal(0, player.CurrentFrameIndex);

            // Frame k is shown for the played frames in [k * 2205, (k + 1) * 2205).
            backend.AdvancePlayedFrames(voice, FramesPerImage - 1);
            Step(player);
            Assert.Equal(0, player.CurrentFrameIndex);

            backend.AdvancePlayedFrames(voice, 1);
            Step(player);
            Assert.Equal(1, player.CurrentFrameIndex);

            backend.AdvancePlayedFrames(voice, FramesPerImage * 2 + 7);
            Step(player);
            Assert.Equal(3, player.CurrentFrameIndex);

            // Time that goes by without sound does not move the picture.
            Advance(player, 3);
            Assert.Equal(3, player.CurrentFrameIndex);
            Assert.False(player.IsEnded);
        });
    }

    [GpuFact]
    public void Clock_UsesTheRationalRateAndTheSoundRate_WithoutRounding()
    {
        // 30000 / 1001 images per second at 22050 Hz: image k starts at k * 1001 * 22050 / 30000 = k * 735.735 frames.
        var path = WriteVideo(4, Wav(SoundRate), 30000, 1001);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);
            var voice = Voice(backend);

            backend.AdvancePlayedFrames(voice, 735);
            Step(player);
            Assert.Equal(0, player.CurrentFrameIndex);

            backend.AdvancePlayedFrames(voice, 1);
            Step(player);
            Assert.Equal(1, player.CurrentFrameIndex);

            // Three images start at 2207.2 frames.
            backend.AdvancePlayedFrames(voice, 2207 - 736);
            Step(player);
            Assert.Equal(2, player.CurrentFrameIndex);
            backend.AdvancePlayedFrames(voice, 1);
            Step(player);
            Assert.Equal(3, player.CurrentFrameIndex);
            Assert.False(player.IsEnded);
        });
    }

    [GpuFact]
    public void TheEndOfThePicture_StopsTheSound_EvenWhenTheSoundIsLonger()
    {
        // 6 images last 13230 frames; the sound has 22050.
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);
            var voice = Voice(backend);

            Step(player);
            backend.AdvancePlayedFrames(voice, FramesPerImage * 6 - 1);
            Step(player);
            Assert.False(player.IsEnded);
            Assert.Equal(5, player.CurrentFrameIndex);
            Assert.Equal(1, service.Music.ActiveTrackCount);

            backend.AdvancePlayedFrames(voice, 1);
            Step(player);

            Assert.True(player.IsEnded);
            Assert.Equal(5, player.CurrentFrameIndex);
            Assert.Equal(0, service.Music.ActiveTrackCount);
            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));
            Assert.False(player.IsSoundClock);
            Assert.True(player.HasSound);
        });
    }

    [GpuFact]
    public void ASoundShorterThanThePicture_HandsTheClockBackToTheTimeOfAdvance_FromTheLastPosition()
    {
        // The sound lasts 0.2 s (4410 frames), the picture 0.6 s.
        var path = WriteVideo(6, Wav(2 * FramesPerImage));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);
            var voice = Voice(backend);

            Step(player);
            backend.AdvancePlayedFrames(voice, 2 * FramesPerImage);
            Step(player);
            Assert.Equal(2, player.CurrentFrameIndex);
            Assert.True(player.IsSoundClock);

            // The sound is over: the player drops the track at its next update.
            backend.ConsumeBuffers(voice, 100);
            service.Update(0f);
            Assert.Equal(0, service.Music.ActiveTrackCount);
            Assert.False(player.IsSoundClock);

            // 0.2 s are behind: 0.1 s more is 0.3 s, then 0.3 s more is 0.6 s, the end.
            Advance(player, 0.1);
            Assert.Equal(3, player.CurrentFrameIndex);
            Assert.False(player.IsEnded);

            Advance(player, 0.29);
            Assert.Equal(5, player.CurrentFrameIndex);
            Assert.False(player.IsEnded);

            Advance(player, 0.02);
            Assert.True(player.IsEnded);
        });
    }

    [GpuFact]
    public void OnTheSoftwareBackend_ThePictureFollowsTheAudioThatWasRendered()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var output = new OfflineAudioOutput();
            using var backend = new SoftwareAudioBackend(output, 2);
            var service = new AudioService(backend);
            using var player = NewPlayer(path, service);

            // The time given is a millisecond each call: only the rendered audio can move the picture.
            Step(player);
            output.Pump(48000 / 10 * 3);
            Step(player);

            // 0.3 s of output pulls about 6615 source frames: image 3 starts at 6615.
            Assert.True(player.IsSoundClock);
            Assert.InRange(player.CurrentFrameIndex, 2, 3);

            output.Pump(48000 / 10 * 2);
            Step(player);
            Assert.InRange(player.CurrentFrameIndex, 4, 5);
            Assert.False(player.IsEnded);

            output.Pump(48000 / 10 * 2);
            Step(player);
            Assert.True(player.IsEnded);
            Assert.Equal(0, service.Music.ActiveTrackCount);
        });
    }

    [GpuFact]
    public void WithABackendThatHasNoPosition_TheSoundPlaysAndThePictureKeepsTheTimeOfAdvance()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            backend.ReportsPlayedFrames = false;
            using var player = NewPlayer(path, service);
            var voice = Voice(backend);

            Advance(player, 0.25);

            Assert.True(player.HasSound);
            Assert.False(player.IsSoundClock);
            Assert.Equal(AudioVoiceState.Playing, backend.GetState(voice));
            Assert.Equal(2, player.CurrentFrameIndex);

            Advance(player, 0.1);
            Assert.Equal(3, player.CurrentFrameIndex);

            // The end of the picture still stops the sound.
            Advance(player, 1);
            Assert.True(player.IsEnded);
            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));
            Assert.Equal(0, service.Music.ActiveTrackCount);
        });
    }

    [GpuFact]
    public void AContainerWithoutAudio_PlaysNoSound_AndKeepsTheTimeOfAdvance()
    {
        var path = WriteVideo(6, null);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);

            Assert.False(player.HasSound);
            Assert.False(player.IsSoundClock);
            Assert.Equal(0, backend.StreamingVoiceCount);

            Advance(player, 0.25);
            Assert.Equal(2, player.CurrentFrameIndex);
            Advance(player, 1);
            Assert.True(player.IsEnded);
            Assert.Equal(3, player.DecodedFrameCount);
        });
    }

    [GpuFact]
    public void WithoutAnAudioService_TheVideoIsSilent_WithoutError()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        var errors = new List<string>();
        var warnings = new List<string>();
        Logs.AddLogger(new CapturingLogger(errors, warnings));
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                using var player = NewPlayer(path, null);

                Assert.False(player.HasSound);
                Assert.False(player.IsSoundClock);
                Advance(player, 0.25);
                Assert.Equal(2, player.CurrentFrameIndex);

                player.PauseSound();
                player.ResumeSound();
                player.StopSound();
                player.SoundVolume = 0.4f;
                player.FadeSoundVolume(0f, 1f);
                Assert.Equal(0f, player.SoundVolume);
                player.Restart();
                Advance(player, 0.25);
                Assert.Equal(2, player.CurrentFrameIndex);
            });
        }
        finally
        {
            Logs.Close();
        }

        Assert.Empty(errors);
        Assert.Empty(warnings);
    }

    [GpuFact]
    public void AnAudioSectionThatIsNotAWav_LoadsAndPlaysSilent_WithOneWarning()
    {
        var path = WriteVideo(6, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 });
        var warnings = new List<string>();
        Logs.AddLogger(new CapturingLogger(null, warnings));
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                var service = NewService(out var backend);
                using var player = NewPlayer(path, service);

                Assert.False(player.HasSound);
                Assert.Equal(0, backend.StreamingVoiceCount);
                Advance(player, 0.25);
                Assert.Equal(2, player.CurrentFrameIndex);

                player.Restart();
                Assert.Equal(0, backend.StreamingVoiceCount);
                Advance(player, 0.35);
                Assert.Equal(3, player.CurrentFrameIndex);
            });
        }
        finally
        {
            Logs.Close();
        }

        Assert.Single(warnings);
        Assert.Contains(path, warnings[0]);
    }

    [GpuFact]
    public void AWavThatIsNot16BitPcm_PlaysSilent_WithOneWarning()
    {
        var wav = WavBuilder.Create(WavBuilder.IeeeFloatFormatTag, SoundRate, 1, 32, new byte[400]);
        var path = WriteVideo(6, wav);
        var warnings = new List<string>();
        Logs.AddLogger(new CapturingLogger(null, warnings));
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                var service = NewService(out var backend);
                using var player = NewPlayer(path, service);

                Assert.False(player.HasSound);
                Assert.Equal(0, backend.StreamingVoiceCount);
                Advance(player, 0.25);
                Assert.Equal(2, player.CurrentFrameIndex);
            });
        }
        finally
        {
            Logs.Close();
        }

        Assert.Single(warnings);
    }

    [GpuFact]
    public void AVoiceTheServiceRefuses_LeavesThePlayerSilent_OnTheTimeOfAdvance()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend, voiceCapacity: 0);
            using var player = NewPlayer(path, service);

            Assert.False(player.HasSound);
            Assert.False(player.IsSoundClock);
            Assert.Equal(0, service.Music.ActiveTrackCount);

            Advance(player, 0.25);
            Assert.Equal(2, player.CurrentFrameIndex);
            Advance(player, 1);
            Assert.True(player.IsEnded);
        });
    }

    [GpuFact]
    public void TheSoundOpensItsOwnHandle_AndTheBusAndTheOwnerAreTheOnesGiven()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            var owner = new object();
            using var player = NewPlayer(path, service, AudioBusNames.Ui, owner);
            var voice = Voice(backend);

            Assert.Equal(AudioBusNames.Ui, service.GetVoiceBus(voice));

            // The image and the sound read the same file at once.
            Step(player);
            backend.AdvancePlayedFrames(voice, FramesPerImage);
            Step(player);
            Assert.Equal(1, player.CurrentFrameIndex);

            service.StopVoicesOwnedBy(owner);
            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));
        });
    }

    [GpuFact]
    public void WithoutABusName_TheSoundGoesToTheMusicBus()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);

            Assert.Equal(AudioBusNames.Music, service.GetVoiceBus(Voice(backend)));

            using var emptyBus = NewPlayer(path, service, string.Empty);
            Assert.Equal(2, backend.StreamingVoiceCount);
        });
    }

    [GpuFact]
    public void Restart_PlaysTheSoundFromTheStart_OnANewTrackStartedByTheNextAdvance()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);
            var first = Voice(backend);

            Step(player);
            backend.AdvancePlayedFrames(first, FramesPerImage * 3);
            Step(player);
            Assert.Equal(3, player.CurrentFrameIndex);

            player.Restart();

            Assert.Equal(0, player.CurrentFrameIndex);
            Assert.False(player.IsEnded);
            Assert.True(player.HasSound);
            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(first));
            Assert.Equal(1, service.Music.ActiveTrackCount);
            Assert.Equal(2, backend.StreamingVoiceCount);

            var second = Voice(backend);
            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(second));

            Step(player);
            Assert.Equal(AudioVoiceState.Playing, backend.GetState(second));
            Assert.Equal(0, player.CurrentFrameIndex);

            backend.AdvancePlayedFrames(second, FramesPerImage);
            Step(player);
            Assert.Equal(1, player.CurrentFrameIndex);
        });
    }

    [GpuFact]
    public void Restart_AfterTheEnd_PlaysTheVideoAndItsSoundAgain()
    {
        var path = WriteVideo(3, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);

            Step(player);
            backend.AdvancePlayedFrames(Voice(backend), FramesPerImage * 3);
            Step(player);
            Assert.True(player.IsEnded);
            Assert.Equal(0, service.Music.ActiveTrackCount);

            player.Restart();
            Assert.False(player.IsEnded);
            Assert.Equal(1, service.Music.ActiveTrackCount);

            Step(player);
            Assert.True(player.IsSoundClock);
            backend.AdvancePlayedFrames(Voice(backend), FramesPerImage * 2);
            Step(player);
            Assert.Equal(2, player.CurrentFrameIndex);
        });
    }

    [GpuFact]
    public void Dispose_StopsTheSound_ReleasesTheFile_AndIsIdempotent()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            var player = NewPlayer(path, service);
            var voice = Voice(backend);
            Step(player);
            Assert.Equal(AudioVoiceState.Playing, backend.GetState(voice));

            player.Dispose();
            player.Dispose();

            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));
            Assert.Equal(0, service.Music.ActiveTrackCount);

            // Both handles on the file are closed.
            File.Delete(path);
            Assert.False(File.Exists(path));

            player.Restart();
            Step(player);
            Assert.Equal(0, service.Music.ActiveTrackCount);
        });
    }

    [GpuFact]
    public void Volume_StartsAtOne_IsSettable_AndSurvivesARestart()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);

            Assert.Equal(1f, player.SoundVolume);

            player.SoundVolume = 0.4f;
            Assert.Equal(0.4f, player.SoundVolume);
            Assert.Equal(0.4f, service.GetVoiceVolume(Voice(backend)));

            player.SoundVolume = 7f;
            Assert.Equal(AudioVoiceParameters.MaxVolume, player.SoundVolume);

            player.SoundVolume = 0.3f;
            player.Restart();
            Assert.Equal(0.3f, player.SoundVolume);
            Assert.Equal(0.3f, service.GetVoiceVolume(Voice(backend)));
        });
    }

    [GpuFact]
    public void FadeSoundVolume_RampsWithTheServiceUpdate_AndTheTargetSurvivesTheStop()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);
            Step(player);

            player.FadeSoundVolume(0f, 1f);
            Assert.Equal(1f, player.SoundVolume);

            service.Update(0.5f);
            Assert.InRange(player.SoundVolume, 0.45f, 0.55f);

            service.Update(0.5f);
            Assert.Equal(0f, player.SoundVolume, 3);

            player.StopSound();
            Assert.Equal(0f, player.SoundVolume);
        });
    }

    [GpuFact]
    public void PauseSound_FreezesThePicture_AndResumeSound_LetsItGoOn()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);
            var voice = Voice(backend);
            Step(player);
            backend.AdvancePlayedFrames(voice, FramesPerImage);
            Step(player);
            Assert.Equal(1, player.CurrentFrameIndex);

            player.PauseSound();
            Assert.Equal(AudioVoiceState.Paused, backend.GetState(voice));

            // A real backend plays nothing while paused, and the picture follows.
            Advance(player, 5);
            Assert.Equal(1, player.CurrentFrameIndex);

            player.ResumeSound();
            Assert.Equal(AudioVoiceState.Playing, backend.GetState(voice));
            backend.AdvancePlayedFrames(voice, FramesPerImage);
            Step(player);
            Assert.Equal(2, player.CurrentFrameIndex);
        });
    }

    [GpuFact]
    public void ASoundPausedBeforeItStarted_StartsAtTheFirstAdvanceAfterTheResume()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);
            var voice = Voice(backend);

            player.PauseSound();
            Advance(player, 0.5);
            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));
            Assert.Equal(0, player.CurrentFrameIndex);

            player.ResumeSound();
            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));

            Step(player);
            Assert.Equal(AudioVoiceState.Playing, backend.GetState(voice));
        });
    }

    [GpuFact]
    public void StopSound_StopsTheVoice_AndThePictureGoesOnOnTheTimeOfAdvance()
    {
        var path = WriteVideo(6, Wav(SoundRate));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);
            var voice = Voice(backend);
            Step(player);
            backend.AdvancePlayedFrames(voice, FramesPerImage);
            Step(player);
            Assert.Equal(1, player.CurrentFrameIndex);

            player.StopSound();

            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));
            Assert.Equal(0, service.Music.ActiveTrackCount);
            Assert.False(player.IsSoundClock);
            Assert.True(player.HasSound);

            // From the last position, 0.1 s: 0.1 s and 0.2 s are 2 images.
            Advance(player, 0.1);
            Assert.Equal(2, player.CurrentFrameIndex);

            // The sound is not started again.
            Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));
        });
    }

    [GpuFact]
    public void ACorruptFrame_EndsTheVideo_AndStopsTheSound()
    {
        var path = WriteVideo(4, Wav(SoundRate));
        var asset = MdecVideoAsset.Load(path);
        var bytes = File.ReadAllBytes(path);
        bytes[(int)asset.GetFrameOffset(2) + 2] ^= 0xFF;
        File.WriteAllBytes(path, bytes);

        var errors = new List<string>();
        Logs.AddLogger(new CapturingLogger(errors, null));
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                var service = NewService(out var backend);
                using var player = new MdecVideoPlayer(GpuDeviceHost.Instance.GraphicsDevice, asset, audio: service);
                var voice = Voice(backend);

                Step(player);
                backend.AdvancePlayedFrames(voice, FramesPerImage * 2);
                Step(player);

                Assert.True(player.IsEnded);
                Assert.Equal(AudioVoiceState.Stopped, backend.GetState(voice));
                Assert.Equal(0, service.Music.ActiveTrackCount);
            });
        }
        finally
        {
            Logs.Close();
        }

        Assert.Single(errors);
    }

    [GpuFact]
    public void Advance_WithTheSound_AllocatesNothing()
    {
        var path = WriteVideo(60, Wav(SoundRate * 4));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out var backend);
            using var player = NewPlayer(path, service);
            var voice = Voice(backend);
            var step = TimeSpan.FromSeconds(1.0 / 30);

            player.Advance(step);
            backend.AdvancePlayedFrames(voice, SoundRate / 30);
            player.Advance(step);

            var decodedBefore = player.DecodedFrameCount;
            var before = AllocationWindow.Start();
            for (var i = 0; i < 30; i++)
            {
                backend.AdvancePlayedFrames(voice, SoundRate / 30);
                player.Advance(step);
            }

            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.True(player.DecodedFrameCount - decodedBefore >= 8, "the loop must decode new frames");
            Assert.True(player.IsSoundClock);
            Assert.Equal(0, allocated);
        });
    }

    [GpuFact]
    public void Advance_OfASilentPlayer_StillAllocatesNothing()
    {
        var path = WriteVideo(40, null, 30);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var service = NewService(out _);
            using var player = NewPlayer(path, service);
            var step = TimeSpan.FromSeconds(1.0 / 30);

            player.Advance(step);
            player.Advance(step);

            var before = AllocationWindow.Start();
            for (var i = 0; i < 30; i++)
            {
                player.Advance(step);
            }

            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        });
    }

    private sealed class CapturingLogger : ILogger
    {
        private readonly List<string> _errors;
        private readonly List<string> _warnings;

        public CapturingLogger(List<string> errors, List<string> warnings)
        {
            _errors = errors;
            _warnings = warnings;
        }

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => _warnings?.Add(msg);
        public void WriteError(string msg) => _errors?.Add(msg);
    }
}
