using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Effects;
using CasaEngine.Framework.Audio.Software;
using Xunit;

namespace CasaEngine.Tests.Audio.Software;

/// <summary>The mono fold of the mixer output (change add-audio-mono-output), rendered offline.</summary>
public class SoftwareMixerMonoOutputTests
{
    private const int OutputRate = 48000;
    private const int FadeFrames = 480;

    private static float[] Render(SoftwareMixer mixer, int frames, int blockFrames = 480)
    {
        var buffer = new float[frames * 2];

        for (var done = 0; done < frames; done += blockFrames)
        {
            var count = Math.Min(blockFrames, frames - done);
            mixer.Render(buffer.AsSpan(done * 2, count * 2), count);
        }

        return buffer;
    }

    private static PcmAudioClip Stereo(Func<int, short> left, Func<int, short> right, int frames)
    {
        var samples = new short[frames * 2];

        for (var i = 0; i < frames; i++)
        {
            samples[i * 2] = left(i);
            samples[(i * 2) + 1] = right(i);
        }

        return new PcmAudioClip(samples, OutputRate, 2);
    }

    private static SoftwareMixer Playing(PcmAudioClip clip)
    {
        var mixer = new SoftwareMixer(OutputRate);
        Assert.True(mixer.TryStartResidentVoice(0, 1, clip, AudioVoiceParameters.Default));
        return mixer;
    }

    private static PcmAudioClip Music(int frames = 9600)
    {
        return Stereo(i => (short)(12000 * Math.Sin(i * 0.05)), i => (short)(9000 * Math.Sin(i * 0.031)), frames);
    }

    [Fact]
    public void Mono_GivesBothChannelsTheMeanOfTheStereoMix()
    {
        var stereo = Render(Playing(Music()), 2400);
        var mixer = Playing(Music());
        Assert.True(mixer.TrySetMonoOutput(true));

        var mono = Render(mixer, 2400);

        for (var i = FadeFrames; i < 2400; i++)
        {
            Assert.Equal((stereo[i * 2] + stereo[(i * 2) + 1]) * 0.5f, mono[i * 2], 1e-6f);
            Assert.Equal(mono[i * 2], mono[(i * 2) + 1]);
        }
    }

    [Fact]
    public void Mono_KeepsTheLevelOfACenteredSound_FadeIncluded()
    {
        var mixer = Playing(Stereo(_ => 13107, _ => 13107, 4800));
        var before = Render(mixer, 480)[^1];
        Assert.True(mixer.TrySetMonoOutput(true));

        Assert.All(Render(mixer, 960), sample => Assert.Equal(before, sample));
    }

    [Fact]
    public void Mono_GivesHalfTheAmplitudeOfASoundOnOneSideToBothSides()
    {
        var mixer = Playing(Stereo(_ => 26214, _ => 0, 4800));
        Assert.Equal(0.8f, Render(mixer, 480)[^2], 1e-3f);
        Assert.True(mixer.TrySetMonoOutput(true));

        var output = Render(mixer, 960);

        Assert.Equal(0.4f, output[^2], 1e-3f);
        Assert.Equal(output[^2], output[^1]);
    }

    [Fact]
    public void Stereo_IsTheSameSampleForSample_WhenRequestedAndAfterARoundTrip()
    {
        var expected = Render(Playing(Music()), 4800);
        var mixer = Playing(Music());

        Assert.True(mixer.TrySetMonoOutput(false));
        var requested = Render(mixer, 960);
        Assert.True(mixer.TrySetMonoOutput(true));
        Render(mixer, 960);
        Assert.True(mixer.TrySetMonoOutput(false));
        Render(mixer, 480);
        var back = Render(mixer, 960);

        Assert.Equal(expected.AsSpan(0, 960 * 2).ToArray(), requested);
        Assert.Equal(expected.AsSpan(2400 * 2, 960 * 2).ToArray(), back);
    }

    [Fact]
    public void Stereo_ByDefault_IsTheClipItself_SampleForSample()
    {
        var output = Render(Playing(Music()), 4800);

        for (var i = 0; i < 4800; i++)
        {
            Assert.Equal((short)(12000 * Math.Sin(i * 0.05)) / 32768f, output[i * 2]);
            Assert.Equal((short)(9000 * Math.Sin(i * 0.031)) / 32768f, output[(i * 2) + 1]);
        }
    }

    [Fact]
    public void TheFold_RunsBeforeTheCountOfOversAndTheOutputMeter()
    {
        // Two voices at 0.95 on the left only: 1.9 on the left in stereo, 0.95 on both sides once folded.
        var clip = Stereo(_ => 31130, _ => 0, 9600);
        var mixer = Playing(clip);
        Assert.True(mixer.TryStartResidentVoice(1, 1, clip, AudioVoiceParameters.Default));
        var cursor = new AudioMeterCursor();
        Render(mixer, 960);
        mixer.ReadLevels(ref cursor, Span<AudioLevel>.Empty, out var stereo);
        Assert.True(stereo.Overs > 0);
        Assert.Equal(0f, stereo.PeakRight);

        Assert.True(mixer.TrySetMonoOutput(true));
        Render(mixer, 480);
        mixer.ReadLevels(ref cursor, Span<AudioLevel>.Empty, out _);
        Render(mixer, 960);
        mixer.ReadLevels(ref cursor, Span<AudioLevel>.Empty, out var mono);

        Assert.Equal(0, mono.Overs);
        Assert.Equal(0.95f, mono.PeakLeft, 1e-3f);
        Assert.Equal(mono.PeakLeft, mono.PeakRight);
    }

    [Fact]
    public void TheFade_LastsTenMilliseconds_AndIsTheSameForAnyBlockSize()
    {
        var small = Playing(Stereo(_ => 26214, _ => 0, 9600));
        var large = Playing(Stereo(_ => 26214, _ => 0, 9600));
        Assert.True(small.TrySetMonoOutput(true));
        Assert.True(large.TrySetMonoOutput(true));

        var bySmallBlocks = Render(small, 2048, 128);
        var byLargeBlocks = Render(large, 2048, 1024);

        Assert.Equal(byLargeBlocks, bySmallBlocks);
        Assert.NotEqual(byLargeBlocks[(FadeFrames - 2) * 2], byLargeBlocks[((FadeFrames - 2) * 2) + 1]);
        Assert.Equal(byLargeBlocks[(FadeFrames - 1) * 2], byLargeBlocks[((FadeFrames - 1) * 2) + 1]);
    }

    [Fact]
    public void AChangeDuringTheFade_StartsFromWhereItIs_WithoutAJump()
    {
        var mixer = Playing(Stereo(_ => 26214, _ => 0, 9600));
        var previous = Render(mixer, 480)[^2];
        var largestStep = 0f;

        foreach (var isMono in new[] { true, false, true })
        {
            Assert.True(mixer.TrySetMonoOutput(isMono));
            var output = Render(mixer, 200);

            for (var i = 0; i < 200; i++)
            {
                largestStep = Math.Max(largestStep, Math.Abs(output[i * 2] - previous));
                previous = output[i * 2];
            }
        }

        Assert.InRange(largestStep, 1e-5f, (0.4f / FadeFrames) + 1e-5f);
    }

    [Fact]
    public void TheFold_RunsBeforeTheMasterLimiter()
    {
        // 0.95 on the left only: over the ceiling of the limiter in stereo, well under it once folded.
        var mixer = Playing(Stereo(_ => 31130, _ => 0, 48000));
        Assert.True(mixer.TrySetMasterLimiter(new LimiterEffect()));
        Assert.True(mixer.TrySetMonoOutput(true));

        Assert.Equal(0.475f, Render(mixer, 24000)[^1], 1e-3f);
    }

    [Fact]
    public void Folding_AllocatesNothing()
    {
        var mixer = Playing(Music(48000));
        var buffer = new float[480 * 2];
        mixer.Render(buffer, 480);
        Assert.True(mixer.TrySetMonoOutput(true));

        var before = AllocationWindow.Start();

        for (var round = 0; round < 20; round++)
        {
            mixer.Render(buffer, 480);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
