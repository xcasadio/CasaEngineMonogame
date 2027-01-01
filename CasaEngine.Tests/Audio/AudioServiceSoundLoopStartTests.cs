using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using CasaEngine.Framework.Audio.Output;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// A looped sound kept in memory plays its attack once, then repeats from <see cref="SoundAsset.LoopStartSample"/> to the
/// end of its data (ADR-0419). The rendered tests compare it with the same sound written out turn after turn in one clip.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class AudioServiceSoundLoopStartTests
{
    private const int Rate = 48000;
    private const int Block = 480;
    private const int Frames = 1000;
    private const int LoopStart = 300;

    private sealed class CapturingOutput : IAudioOutput
    {
        private AudioRenderCallback _callback;
        private readonly float[] _buffer = new float[Block * 2];

        public bool IsAvailable { get; private set; }

        public int SampleRate => Rate;

        public int BufferFrames => Block;

        public int BufferCount => 4;

        public int UnderrunCount => 0;

        public bool TryOpen()
        {
            IsAvailable = true;
            return true;
        }

        public void Start(AudioRenderCallback callback)
        {
            _callback = callback;
        }

        public float[] Pump()
        {
            _callback(_buffer, Block);
            return _buffer;
        }

        public void Dispose()
        {
            IsAvailable = false;
        }
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg)
        {
        }

        public void WriteWarning(string msg) => Warnings.Add(msg);

        public void WriteError(string msg)
        {
        }

        public void Close()
        {
        }
    }

    /// <summary>Every frame has its own value, so a turn that is one frame off cannot go unseen.</summary>
    private static short SampleOf(int frame, int channel) => (short)(4000 + (frame * 13) + (channel * 5000));

    private static PcmAudioClip Clip(int channels, int frames = Frames)
    {
        var samples = new short[frames * channels];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = SampleOf(i / channels, i % channels);
        }

        return new PcmAudioClip(samples, Rate, channels);
    }

    /// <summary>The attack, then the loop written again and again: what the looped sound must be heard as.</summary>
    private static PcmAudioClip Unrolled(int channels, int frames)
    {
        var samples = new short[frames * channels];
        for (var i = 0; i < samples.Length; i++)
        {
            var frame = i / channels;
            var source = frame < Frames ? frame : LoopStart + ((frame - Frames) % (Frames - LoopStart));
            samples[i] = SampleOf(source, i % channels);
        }

        return new PcmAudioClip(samples, Rate, channels);
    }

    private static float[] Render(PcmAudioClip clip, bool isLooped, long loopStart, int blocks, float pitchAfterFirstBlock = 0f)
    {
        var output = new CapturingOutput();
        using var backend = new SoftwareAudioBackend(output, 8);
        var provider = new FakeAudioClipProvider();
        var service = new AudioService(backend) { ClipProvider = provider };
        var asset = new SoundAsset
        {
            Name = "loop",
            AudioFileAssetId = provider.Register(clip),
            IsLooped = isLooped,
            LoopStartSample = loopStart,
        };

        var voice = service.PlaySound(asset);
        Assert.True(voice.IsValid);

        var rendered = new float[blocks * Block * 2];
        for (var block = 0; block < blocks; block++)
        {
            output.Pump().CopyTo(rendered, block * Block * 2);
            service.Update(0.01f);

            if (block == 0 && pitchAfterFirstBlock != 0f)
            {
                service.SetVoicePitch(voice, pitchAfterFirstBlock);
            }
        }

        return rendered;
    }

    private static AudioVoiceParameters Start(SoundAsset asset, IAudioClip clip, in SoundPlaybackOverrides overrides = default)
    {
        var backend = new FakeAudioBackend();
        var provider = new FakeAudioClipProvider();
        var service = new AudioService(backend) { ClipProvider = provider };
        asset.AudioFileAssetId = provider.Register(clip);

        return backend.GetParameters(service.PlaySound(asset, overrides));
    }

    private static void AssertRegion(AudioVoiceParameters parameters, int start, int end)
    {
        Assert.True(parameters.IsLooped);
        Assert.True(parameters.HasLoopRegion);
        Assert.Equal(start, parameters.LoopStartFrame);
        Assert.Equal(end, parameters.LoopEndFrame);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ALoopedSound_PlaysItsAttackOnceThenRepeatsFromTheLoopStart(int channels)
    {
        const int blocks = 12;

        var looped = Render(Clip(channels), isLooped: true, LoopStart, blocks);
        var reference = Render(Unrolled(channels, blocks * Block * 2), isLooped: false, 0, blocks);

        Assert.True(reference[^1] > 0.05f, "the reference must be audible to the last frame");
        Assert.Equal(reference, looped);
    }

    [Fact]
    public void ALoopedSound_KeepsItsRegionWhenThePitchChanges()
    {
        const int blocks = 12;

        var looped = Render(Clip(1), isLooped: true, LoopStart, blocks, pitchAfterFirstBlock: 0.5f);
        var reference = Render(Unrolled(1, blocks * Block * 4), isLooped: false, 0, blocks, pitchAfterFirstBlock: 0.5f);

        for (var i = 0; i < looped.Length; i++)
        {
            Assert.True(MathF.Abs(reference[i] - looped[i]) < 0.002f, $"sample {i}: {looped[i]} instead of {reference[i]}");
        }
    }

    [Fact]
    public void ALoopedSound_WithoutALoopStart_SendsTheSameParametersAsBefore()
    {
        var parameters = Start(new SoundAsset { IsLooped = true, Volume = 0.5f }, Clip(1));

        Assert.Equal(AudioVoiceParameters.Default.WithVolume(0.5f).WithLooping(true), parameters);
    }

    [Fact]
    public void ASoundThatDoesNotLoop_IgnoresItsLoopStart()
    {
        var parameters = Start(new SoundAsset { LoopStartSample = LoopStart }, Clip(1));

        Assert.Equal(AudioVoiceParameters.Default, parameters);
    }

    [Fact]
    public void TheLoopAskedByTheCall_DecidesWhetherTheRegionIsUsed()
    {
        var looped = Start(new SoundAsset { LoopStartSample = LoopStart }, Clip(1), new SoundPlaybackOverrides(isLooped: true));
        var once = Start(new SoundAsset { IsLooped = true, LoopStartSample = LoopStart }, Clip(1), new SoundPlaybackOverrides(isLooped: false));

        AssertRegion(looped, LoopStart, Frames);
        Assert.False(once.IsLooped);
        Assert.False(once.HasLoopRegion);
    }

    [Fact]
    public void TheRegion_CountsFramesNotSamplesOfAStereoClip()
    {
        AssertRegion(Start(new SoundAsset { IsLooped = true, LoopStartSample = 999 }, Clip(2)), 999, Frames);
    }

    [Theory]
    [InlineData(200L)] // the length of the clip, as for a variation shorter than the start
    [InlineData(300L)]
    [InlineData(4_294_967_296L)] // 0 once cut to an int
    public void ALoopStartPastTheData_LoopsTheWholeClipAndWarnsOnce(long loopStart)
    {
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            var backend = new FakeAudioBackend();
            var provider = new FakeAudioClipProvider();
            var service = new AudioService(backend) { ClipProvider = provider };
            var asset = new SoundAsset
            {
                Name = "short one",
                AudioFileAssetId = provider.Register(Clip(1, frames: 200)),
                IsLooped = true,
                LoopStartSample = loopStart,
            };

            for (var i = 0; i < 3; i++)
            {
                var parameters = backend.GetParameters(service.PlaySound(asset));
                Assert.True(parameters.IsLooped);
                Assert.False(parameters.HasLoopRegion);
            }
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Contains("short one", Assert.Single(logger.Warnings));
    }

    [Fact]
    public void AClipWithoutAFrameCount_LoopsWhole()
    {
        var parameters = Start(new SoundAsset { IsLooped = true, LoopStartSample = LoopStart }, new FakeAudioClip());

        Assert.True(parameters.IsLooped);
        Assert.False(parameters.HasLoopRegion);
    }
}
