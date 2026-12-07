using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Software;
using Xunit;

namespace CasaEngine.Tests.Audio.Software;

/// <summary>The published (generation, pulled source frames) value of <see cref="SoftwareMixer"/> (video sound T1.1).</summary>
public class SoftwareMixerPlayedFramesTests
{
    private const int OutputRate = 48000;

    // The first output frame of a streaming voice pulls the three frames that fill its interpolation window, then one source
    // frame is pulled per output frame at a source rate equal to the output rate.
    private const int WindowFrames = 2;

    private static void Render(SoftwareMixer mixer, int frames)
    {
        mixer.Render(new float[frames * 2], frames);
    }

    private static byte[] MonoBytes(int frames)
    {
        var bytes = new byte[frames * 2];
        for (var i = 0; i < frames; i++)
        {
            BitConverter.TryWriteBytes(bytes.AsSpan(i * 2, 2), (short)(1000 + i % 100));
        }

        return bytes;
    }

    private static SoftwareMixer StartedVoice(int sampleRate, int frames, int voiceCapacity = 1)
    {
        var mixer = new SoftwareMixer(OutputRate, voiceCapacity: voiceCapacity);
        Assert.True(mixer.TryCreateStreamingVoice(0, 1, 1, sampleRate, AudioVoiceParameters.Default));
        Assert.True(mixer.TrySubmitStreamingBuffer(0, 1, MonoBytes(frames), 0));
        Assert.True(mixer.TryStartStreamingVoice(0, 1));
        return mixer;
    }

    [Fact]
    public void BeforeTheStart_TheCountIsZero()
    {
        var mixer = new SoftwareMixer(OutputRate, voiceCapacity: 1);
        Assert.Equal(0, mixer.GetPulledFrameCount(0, 1));

        mixer.TryCreateStreamingVoice(0, 1, 1, OutputRate, AudioVoiceParameters.Default);
        mixer.TrySubmitStreamingBuffer(0, 1, MonoBytes(1000), 0);
        Render(mixer, 500);

        Assert.Equal(0, mixer.GetPulledFrameCount(0, 1));
    }

    [Fact]
    public void AtTheOutputRate_TheCountAdvancesByTheRenderedFrames()
    {
        var mixer = StartedVoice(OutputRate, 4000);

        Render(mixer, 100);
        Assert.Equal(100 + WindowFrames, mixer.GetPulledFrameCount(0, 1));

        Render(mixer, 900);
        Assert.Equal(1000 + WindowFrames, mixer.GetPulledFrameCount(0, 1));
    }

    [Fact]
    public void ABlockLargerThanTheMaximumBlock_IsCountedWhole()
    {
        var mixer = StartedVoice(OutputRate, 8000);

        Render(mixer, 3 * SoftwareMixer.DefaultMaxBlockFrames + 10);

        Assert.Equal(3 * SoftwareMixer.DefaultMaxBlockFrames + 10 + WindowFrames, mixer.GetPulledFrameCount(0, 1));
    }

    [Fact]
    public void ASourceAtHalfTheOutputRate_CountsSourceFrames()
    {
        var mixer = StartedVoice(OutputRate / 2, 4000);

        Render(mixer, 2000);

        // One source frame per two output frames, plus the window.
        Assert.InRange(mixer.GetPulledFrameCount(0, 1), 1000 + WindowFrames - 1, 1000 + WindowFrames + 1);
    }

    [Fact]
    public void ThePitchOfAVoice_ChangesTheSourceFramesPulledPerOutputFrame()
    {
        var mixer = new SoftwareMixer(OutputRate, voiceCapacity: 1);
        mixer.TryCreateStreamingVoice(0, 1, 1, OutputRate, AudioVoiceParameters.Default.WithPitch(1f));
        mixer.TrySubmitStreamingBuffer(0, 1, MonoBytes(8000), 0);
        mixer.TryStartStreamingVoice(0, 1);

        Render(mixer, 1000);

        // An octave up reads two source frames per output frame.
        Assert.InRange(mixer.GetPulledFrameCount(0, 1), 2000, 2006);
    }

    [Fact]
    public void InPause_TheCountDoesNotAdvance()
    {
        var mixer = StartedVoice(OutputRate, 4000);
        Render(mixer, 100);
        var before = mixer.GetPulledFrameCount(0, 1);

        mixer.TryPause(0, 1);
        Render(mixer, 500);
        Assert.Equal(before, mixer.GetPulledFrameCount(0, 1));

        mixer.TryResume(0, 1);
        Render(mixer, 50);
        Assert.Equal(before + 50, mixer.GetPulledFrameCount(0, 1));
    }

    [Fact]
    public void OnAnUnderrun_TheCountStopsAtTheFramesSubmittedAndResumesWithTheNextBuffer()
    {
        var mixer = StartedVoice(OutputRate, 100);

        Render(mixer, 1000);
        Assert.Equal(100, mixer.GetPulledFrameCount(0, 1));

        Render(mixer, 1000);
        Assert.Equal(100, mixer.GetPulledFrameCount(0, 1));

        mixer.TrySubmitStreamingBuffer(0, 1, MonoBytes(300), 1);
        Render(mixer, 1000);
        Assert.Equal(400, mixer.GetPulledFrameCount(0, 1));
    }

    [Fact]
    public void ARecycledSlot_StartsAgainFromZero_AndTheOldGenerationReadsZero()
    {
        var mixer = StartedVoice(OutputRate, 4000);
        Render(mixer, 300);
        Assert.True(mixer.GetPulledFrameCount(0, 1) > 0);

        mixer.TryCreateStreamingVoice(0, 2, 1, OutputRate, AudioVoiceParameters.Default);
        mixer.TrySubmitStreamingBuffer(0, 2, MonoBytes(4000), 0);

        // Before the audio thread applied the creation, the value of the old voice is not the new voice's.
        Assert.Equal(0, mixer.GetPulledFrameCount(0, 2));

        Render(mixer, 10);
        Assert.Equal(0, mixer.GetPulledFrameCount(0, 2));
        Assert.Equal(0, mixer.GetPulledFrameCount(0, 1));

        mixer.TryStartStreamingVoice(0, 2);
        Render(mixer, 10);
        Assert.Equal(10 + WindowFrames, mixer.GetPulledFrameCount(0, 2));
    }

    [Fact]
    public void ASlotOutOfRange_ReadsZero()
    {
        var mixer = new SoftwareMixer(OutputRate, voiceCapacity: 1);

        Assert.Equal(0, mixer.GetPulledFrameCount(-1, 1));
        Assert.Equal(0, mixer.GetPulledFrameCount(5, 1));
    }

    [Fact]
    public void Render_WithAStreamingVoice_DoesNotAllocateWhileCounting()
    {
        const int block = 480;
        var mixer = new SoftwareMixer(OutputRate, voiceCapacity: 1, initialChunkCount: 64);
        mixer.TryCreateStreamingVoice(0, 1, 1, OutputRate, AudioVoiceParameters.Default);
        mixer.TryStartStreamingVoice(0, 1);
        var bytes = MonoBytes(block);
        var output = new float[block * 2];
        var sequence = 0;

        void Step()
        {
            mixer.TrySubmitStreamingBuffer(0, 1, bytes, sequence++);
            mixer.Render(output, block);

            while (mixer.TryDequeueEvent(out _))
            {
            }
        }

        for (var i = 0; i < 20; i++)
        {
            Step();
        }

        var before = AllocationWindow.Start();

        for (var i = 0; i < 500; i++)
        {
            Step();
        }

        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(before, after);
        Assert.True(mixer.GetPulledFrameCount(0, 1) > 500 * block);
    }
}
