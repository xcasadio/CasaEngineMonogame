using CasaEngine.Tests.Audio;

namespace CasaEngine.Tests.Video;

/// <summary>
/// The synthetic clip of Projects/VideoSample (plan choice C8): 160x112 pixels, 60 frames at 15 per second, built with
/// <see cref="MdecTestEncoder"/> and <see cref="MdecTestContainerWriter"/>, with a sound track (plan P6). Every number is an
/// integer, so the bytes are the same on every machine; a data test compares them with the committed file.
/// </summary>
/// <remarks>
/// The sound track is a mono 16 bit PCM wav of the same length as the images: a soft low triangle tone all along, and one
/// louder, higher marker at the start of every second, that is at the images 0, 15, 30 and 45. Each marker is a
/// decaying triangle burst whose pitch rises with the second, so a listener can tell which second is playing and can
/// check that the marker falls on the image the clip shows at that instant.
/// </remarks>
internal static class VideoSampleClip
{
    public const int Width = 160;
    public const int Height = 112;
    public const int FrameCount = 60;
    public const uint FramesPerSecond = 15;

    /// <summary>Sample rate of the sound track, a multiple of the frame rate: an image is 1470 samples.</summary>
    public const int SoundSampleRate = 22050;

    /// <summary>Samples of the sound track, the exact length of the images.</summary>
    public const int SoundSampleCount = FrameCount * SoundSampleRate / (int)FramesPerSecond;

    /// <summary>Samples of the background tone's period: 220.5 Hz.</summary>
    public const int ToneSamplesPerPeriod = 100;

    /// <summary>Peak of the background tone.</summary>
    public const int ToneAmplitude = 3000;

    /// <summary>Peak of a marker at its first sample.</summary>
    public const int MarkerAmplitude = 12000;

    /// <summary>Length of a marker, a tenth of a second.</summary>
    public const int MarkerSampleCount = SoundSampleRate / 10;

    /// <summary>Number of markers: one per second of the clip.</summary>
    public const int MarkerCount = FrameCount / (int)FramesPerSecond;

    private const int QuantScale = 2;
    private const int MacroblockColumns = Width / 16;
    private const int MacroblockRows = Height / 16;

    /// <summary>The whole <c>.mdecvideo</c> file.</summary>
    public static byte[] Build()
    {
        var frames = new List<byte[]>(FrameCount);
        for (var frame = 0; frame < FrameCount; frame++)
        {
            frames.Add(BuildFrame(frame));
        }

        return MdecTestContainerWriter.Write(frames, Width, Height, FramesPerSecond, 1, BuildSound());
    }

    /// <summary>The sound track: a whole mono 16 bit PCM wav file, as it is stored in the audio section.</summary>
    public static byte[] BuildSound()
    {
        var data = new byte[SoundSampleCount * 2];
        for (var sample = 0; sample < SoundSampleCount; sample++)
        {
            var value = SoundSample(sample);
            data[sample * 2] = (byte)value;
            data[sample * 2 + 1] = (byte)(value >> 8);
        }

        return WavBuilder.Create(WavBuilder.PcmFormatTag, SoundSampleRate, 1, 16, data);
    }

    /// <summary>First sample of the marker of the given second (0 to <see cref="MarkerCount"/> - 1).</summary>
    public static int MarkerStartSample(int second) => second * SoundSampleRate;

    /// <summary>Samples in one period of the marker of the given second: 36, 30, 24 and 18, from 612 Hz to 1225 Hz.</summary>
    public static int MarkerSamplesPerPeriod(int second) => 36 - second * 6;

    /// <summary>One sample of the sound track, in the range of a 16 bit signed integer.</summary>
    public static short SoundSample(int sample)
    {
        var value = Triangle(sample, ToneSamplesPerPeriod, ToneAmplitude);
        var second = sample / SoundSampleRate;
        var inMarker = sample - MarkerStartSample(second);
        if (second < MarkerCount && inMarker < MarkerSampleCount)
        {
            var peak = MarkerAmplitude * (MarkerSampleCount - inMarker) / MarkerSampleCount;
            value += Triangle(inMarker, MarkerSamplesPerPeriod(second), peak);
        }

        return (short)value;
    }

    /// <summary>
    /// One version 2 frame. Macroblocks are stored column by column. Luma runs in diagonal bars that move with the frame
    /// number, chroma drifts with the frame number along the rows and the columns, and a few luma blocks carry one AC
    /// coefficient, so the picture changes everywhere at every frame.
    /// </summary>
    private static byte[] BuildFrame(int frame)
    {
        var blocks = new List<MdecTestBlock>(MacroblockColumns * MacroblockRows * 6);

        for (var column = 0; column < MacroblockColumns; column++)
        {
            for (var row = 0; row < MacroblockRows; row++)
            {
                var luma = Triangle(column * 7 + row * 7 + frame * 5, 70, 80);
                var cr = Triangle(frame * 4 + column * 9 + 24, 96, 60);
                var cb = Triangle(frame * 4 + row * 12, 96, 60);
                var hasAc = (column + row + frame) % 3 == 0;

                blocks.Add(new MdecTestBlock(cr * 4));
                blocks.Add(new MdecTestBlock(cb * 4));
                blocks.Add(new MdecTestBlock((luma - 12) * 4));
                blocks.Add(hasAc
                    ? new MdecTestBlock((luma + 12) * 4, MdecTestAc.Of(0, 6))
                    : new MdecTestBlock((luma + 12) * 4));
                blocks.Add(new MdecTestBlock((luma + 12) * 4));
                blocks.Add(hasAc
                    ? new MdecTestBlock((luma - 12) * 4, MdecTestAc.Of(1, -5))
                    : new MdecTestBlock((luma - 12) * 4));
            }
        }

        return MdecTestEncoder.Encode(2, QuantScale, blocks);
    }

    /// <summary>A triangle wave of the given period, from -amplitude to +amplitude, for any integer position.</summary>
    private static int Triangle(int position, int period, int amplitude)
    {
        var p = ((position % period) + period) % period;
        var half = period / 2;
        var v = p < half ? p : period - p;
        return v * 2 * amplitude / half - amplitude;
    }
}
