using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using CasaEngine.Framework.Audio.Mixing;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// A looped resident sound loops back to <see cref="SoundAsset.LoopStartSample"/> (ADR-0401), observed through the rendered
/// output of the software backend. Most clips run at the output rate and are played at a constant gain, so an output frame is
/// one source frame times that gain. The process-global <see cref="Logs"/> are captured, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class ResidentSoundLoopStartTests
{
    private const int Rate = 48000;
    private const int Block = 480;

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    private sealed class FixedRandom : Random
    {
        private readonly int _index;

        public FixedRandom(int index)
        {
            _index = index;
        }

        public override int Next(int maxValue) => _index;
    }

    private sealed class Host : IDisposable
    {
        public OfflineAudioOutput Output { get; } = new();

        public SoftwareAudioBackend Backend { get; }

        public FakeAudioClipProvider Provider { get; } = new();

        public AudioService Service { get; }

        public Host()
        {
            Backend = new SoftwareAudioBackend(Output, 8);
            Service = new AudioService(Backend) { ClipProvider = Provider };
            Service.MasterLimiter.IsEnabled = false;
        }

        /// <summary>Renders <paramref name="frames"/> frames block by block and returns the interleaved stereo output.</summary>
        public float[] Render(int frames)
        {
            var result = new float[frames * 2];
            for (var done = 0; done < frames; done += Block)
            {
                var count = Math.Min(Block, frames - done);
                Output.Pump(count);
                Output.LastBlock.CopyTo(result.AsSpan(done * 2));
            }

            return result;
        }

        public void Dispose()
        {
            Service.Dispose();
            Backend.Dispose();
        }
    }

    /// <summary>Frame f holds 1000 + f on the left and, in stereo, 12000 + f on the right: a frame identifies its own index.</summary>
    private static PcmAudioClip Ramp(int frames, int channels = 1)
    {
        var samples = new short[frames * channels];
        for (var f = 0; f < frames; f++)
        {
            samples[f * channels] = (short)(1000 + f);
            if (channels == 2)
            {
                samples[(f * 2) + 1] = (short)(12000 + f);
            }
        }

        return new PcmAudioClip(samples, Rate, channels);
    }

    private static SoundAsset CreateAsset(Host host, PcmAudioClip clip, long loopStart, bool looped = true)
    {
        return new SoundAsset
        {
            Name = "engine_loop",
            AudioFileAssetId = host.Provider.Register(clip),
            BusName = AudioBusNames.Sfx,
            IsLooped = looped,
            LoopStartSample = loopStart,
        };
    }

    private static int ExpectedFrame(int outputFrame, int frames, int loopStart)
    {
        return outputFrame < frames ? outputFrame : loopStart + ((outputFrame - frames) % (frames - loopStart));
    }

    /// <summary>Checks the source frame heard at every output frame from <paramref name="first"/>, whatever the constant gain.</summary>
    private static void AssertLoop(float[] output, int frames, int loopStart, int channels = 1, int first = 0, int skip = 0)
    {
        for (var channel = 0; channel < 2; channel++)
        {
            var origin = channels == 2 && channel == 1 ? 12000 : 1000;
            var gain = output[(skip * 2) + channel] / (origin + ExpectedFrame(first + skip, frames, loopStart));
            Assert.True(gain > 0f);

            for (var i = skip; i < output.Length / 2; i++)
            {
                var heard = (output[(i * 2) + channel] / gain) - origin;
                Assert.True(
                    Math.Abs(heard - ExpectedFrame(first + i, frames, loopStart)) < 0.25f,
                    $"output frame {first + i}, channel {channel}: heard source frame {heard}");
            }
        }
    }

    private static List<string> CaptureWarnings(Action action)
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            action();
        }
        finally
        {
            Logs.Close();
        }

        return logger.Warnings;
    }

    [Theory]
    [InlineData(1, 1000)]
    [InlineData(2, 1000)]
    [InlineData(1, 2999)]
    [InlineData(1, 1)]
    public void ALoopedSound_PlaysItsAttackOnceThenRepeatsFromItsLoopStart(int channels, int loopStart)
    {
        using var host = new Host();
        var voice = host.Service.PlaySound(CreateAsset(host, Ramp(3000, channels), loopStart));

        Assert.True(voice.IsValid);
        AssertLoop(host.Render(12000), 3000, loopStart, channels);
        Assert.True(host.Service.IsAlive(voice));
    }

    [Fact]
    public void ALoopStartOfZero_SendsNoRegion()
    {
        var backend = new FakeAudioBackend();
        var provider = new FakeAudioClipProvider();
        var service = new AudioService(backend) { ClipProvider = provider };
        var asset = new SoundAsset { AudioFileAssetId = provider.Register(Ramp(3000)), IsLooped = true };

        var voice = service.PlaySound(asset);

        // Exactly the parameters of before the change, so an existing sound cannot sound different.
        Assert.Equal(new AudioVoiceParameters(1f, 0f, 0f, true), backend.GetParameters(voice));
    }

    [Theory]
    [InlineData(3000)]
    [InlineData(5_000_000_000)]
    public void ALoopStartAtOrPastTheEnd_WarnsWithTheNameAndLoopsWhole(long loopStart)
    {
        using var host = new Host();
        var asset = CreateAsset(host, Ramp(3000), loopStart);

        var warnings = CaptureWarnings(() => host.Service.PlaySound(asset));

        Assert.Contains("'engine_loop'", Assert.Single(warnings));
        AssertLoop(host.Render(7000), 3000, 0);
    }

    [Fact]
    public void TheLoopAskedByTheCall_UsesTheLoopStartOfTheAsset()
    {
        using var host = new Host();
        var asset = CreateAsset(host, Ramp(3000), 1000, looped: false);

        host.Service.PlaySound(asset, new SoundPlaybackOverrides(isLooped: true));

        AssertLoop(host.Render(7000), 3000, 1000);
    }

    [Fact]
    public void ASoundThatDoesNotLoop_EndsAtTheEndOfItsFileWithoutAWarning()
    {
        using var host = new Host();
        var asset = CreateAsset(host, Ramp(3000), 9999);
        var output = Array.Empty<float>();

        var warnings = CaptureWarnings(() =>
        {
            host.Service.PlaySound(asset, new SoundPlaybackOverrides(isLooped: false));
            output = host.Render(3840);
        });

        Assert.Empty(warnings);
        Assert.NotEqual(0f, output[2999 * 2]);
        Assert.Equal(0f, output[3100 * 2]);
    }

    [Fact]
    public void AVariationFile_LoopsToItsOwnEnd()
    {
        using var host = new Host();
        var asset = CreateAsset(host, Ramp(3000), 1000);
        asset.VariationAudioFileAssetIds.Add(host.Provider.Register(Ramp(2000)));
        host.Service.VariationRandom = new FixedRandom(1);

        host.Service.PlaySound(asset);

        AssertLoop(host.Render(7000), 2000, 1000);
    }

    [Fact]
    public void AnOctaveUp_RepeatsTheSamePartTwiceAsFast()
    {
        using var host = new Host();
        host.Service.PlaySound(CreateAsset(host, Ramp(3000), 1000), new SoundPlaybackOverrides(pitch: 1f));

        var output = host.Render(6000);
        var gain = output[0] / 1000f;

        for (var i = 0; i < 6000; i++)
        {
            Assert.Equal(ExpectedFrame(i * 2, 3000, 1000), (output[i * 2] / gain) - 1000f, 0.25f);
        }
    }

    [Fact]
    public void APauseInTheRepeatedPart_ResumesWhereItStopped()
    {
        using var host = new Host();
        var voice = host.Service.PlaySound(CreateAsset(host, Ramp(3000), 1000));
        host.Render(4800);

        host.Service.Pause(voice);
        Assert.All(host.Render(960), sample => Assert.Equal(0f, sample));
        host.Service.Resume(voice);

        AssertLoop(host.Render(6000), 3000, 1000, first: 4800);
    }

    [Fact]
    public void AFade_KeepsTheLoopStart()
    {
        using var host = new Host();
        var voice = host.Service.PlaySound(CreateAsset(host, Ramp(3000), 1000));

        host.Service.FadeVoice(voice, 0.5f, 0.05f);
        for (var i = 0; i < 10; i++)
        {
            host.Service.Update(0.01f);
            host.Render(Block);
        }

        AssertLoop(host.Render(6000), 3000, 1000, first: 4800);
    }

    [Fact]
    public void TheOutput_IsTheSameAt30And60And144UpdatesPerSecond()
    {
        var at30 = RenderFiveSeconds(30);

        Assert.Contains(at30, sample => sample != 0f);
        Assert.Equal(at30, RenderFiveSeconds(60));
        Assert.Equal(at30, RenderFiveSeconds(144));

        // The comparison above also holds for a whole-file loop: the loop start must be what was rendered.
        Assert.NotEqual(at30, RenderFiveSeconds(30, loopStart: 0));
    }

    /// <summary>
    /// Five seconds of a 44.1 kHz sound (a fractional step) with a fade, updated at <paramref name="updatesPerSecond"/>. The device
    /// asks for blocks of 480 frames on its own clock, as it does in a game.
    /// </summary>
    private static float[] RenderFiveSeconds(int updatesPerSecond, long loopStart = 1000)
    {
        using var host = new Host();
        var samples = new short[3000];
        var random = new Random(1234);
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = (short)random.Next(-20000, 20000);
        }

        var voice = host.Service.PlaySound(CreateAsset(host, new PcmAudioClip(samples, 44100, 1), loopStart));
        host.Service.FadeVoice(voice, 0.5f, 1f);

        const int seconds = 5;
        var output = new float[seconds * Rate * 2];
        var updates = 0;
        for (var done = 0; done < seconds * Rate; done += Block)
        {
            while (updates * (long)Rate < (long)done * updatesPerSecond)
            {
                host.Service.Update(1f / updatesPerSecond);
                updates++;
            }

            host.Output.Pump(Block);
            host.Output.LastBlock.CopyTo(output.AsSpan(done * 2));
        }

        return output;
    }

    [Fact]
    public void PlayingALoopedSound_DoesNotAllocateOnceWarm()
    {
        var backend = new FakeAudioBackend();
        var provider = new FakeAudioClipProvider();
        var service = new AudioService(backend) { ClipProvider = provider };
        var withLoopStart = new SoundAsset { AudioFileAssetId = provider.Register(Ramp(3000)), IsLooped = true, LoopStartSample = 1000 };
        var without = new SoundAsset { AudioFileAssetId = provider.Register(Ramp(3000)), IsLooped = true };

        MeasurePlays(service, without);
        MeasurePlays(service, withLoopStart);

        // The test backend may allocate on its own: only what the loop start adds is measured.
        Assert.Equal(MeasurePlays(service, without), MeasurePlays(service, withLoopStart));

        var parameters = backend.GetParameters(service.PlaySound(withLoopStart));
        Assert.True(parameters.HasLoopRegion);
        Assert.Equal(1000, parameters.LoopStartFrame);
        Assert.Equal(3000, parameters.LoopEndFrame);
    }

    private static long MeasurePlays(AudioService service, SoundAsset asset)
    {
        var before = AllocationWindow.Start();
        for (var i = 0; i < 200; i++)
        {
            service.Stop(service.PlaySound(asset));
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Theory]
    [InlineData(true, 1000, 3000, 3000, true)]
    [InlineData(true, 0, 2000, 3000, true)]
    [InlineData(true, 0, 3000, 3000, false)]
    [InlineData(false, 1000, 3000, 3000, false)]
    public void TheMonoGameBackend_ReportsOnlyTheRegionsItCannotLoop(bool looped, int start, int end, int frames, bool expected)
    {
        var parameters = AudioVoiceParameters.Default.WithLooping(looped).WithLoopRegion(start, end);

        Assert.Equal(expected, MonoGameAudioBackend.IgnoresLoopRegion(parameters, frames));
        Assert.False(MonoGameAudioBackend.IgnoresLoopRegion(parameters.WithoutLoopRegion(), frames));
    }
}
