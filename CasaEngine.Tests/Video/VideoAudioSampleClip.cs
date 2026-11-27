namespace CasaEngine.Tests.Video;

/// <summary>
/// The synthetic clip with sound of Projects/VideoAudioSample (ADR-0162): 160x112 pixels, 60 frames at 15 per second
/// (4 seconds) and a mono 22050 Hz wav track of 4 seconds. Each second starts with a 100 ms beep and, on the same
/// frames, a bright flash of the whole picture; between flashes a bar sweeps from left to right once per second on a
/// dark picture whose tint changes every second. Picture and sound are aligned by construction: the beep of second
/// <c>s</c> starts at sample <c>s * 22050</c>, which is the start of frame <c>s * 15</c>. Every number is an integer
/// (the beep is an integer triangle wave), so the bytes are the same on every machine; a data test compares them with
/// the committed file.
/// </summary>
internal static class VideoAudioSampleClip
{
    public const int Width = 160;
    public const int Height = 112;
    public const int FrameCount = 60;
    public const uint FramesPerSecond = 15;
    public const int SampleRate = 22050;
    public const int Seconds = FrameCount / (int)FramesPerSecond;

    /// <summary>Frames of the flash at the start of each second (2 frames, about 133 ms).</summary>
    public const int FlashFrames = 2;

    private const int QuantScale = 2;
    private const int MacroblockColumns = Width / 16;
    private const int MacroblockRows = Height / 16;
    private const int BeepSamples = SampleRate / 10;
    private const int BeepPeriodSamples = 25;
    private const int BeepAmplitude = 12000;

    /// <summary>The whole <c>.mdecvideo</c> file.</summary>
    public static byte[] Build()
    {
        var frames = new List<byte[]>(FrameCount);
        for (var frame = 0; frame < FrameCount; frame++)
        {
            frames.Add(BuildFrame(frame));
        }

        return MdecTestContainerWriter.Write(frames, Width, Height, FramesPerSecond, 1, BuildAudio());
    }

    /// <summary>The wav file of the audio section.</summary>
    public static byte[] BuildAudio()
    {
        var samples = new short[Seconds * SampleRate];
        for (var second = 0; second < Seconds; second++)
        {
            for (var i = 0; i < BeepSamples; i++)
            {
                samples[second * SampleRate + i] = (short)Triangle(i, BeepPeriodSamples, BeepAmplitude);
            }
        }

        var wav = new byte[44 + samples.Length * 2];
        "RIFF"u8.CopyTo(wav);
        BitConverter.TryWriteBytes(wav.AsSpan(4), wav.Length - 8);
        "WAVEfmt "u8.CopyTo(wav.AsSpan(8));
        BitConverter.TryWriteBytes(wav.AsSpan(16), 16);
        BitConverter.TryWriteBytes(wav.AsSpan(20), (short)1);
        BitConverter.TryWriteBytes(wav.AsSpan(22), (short)1);
        BitConverter.TryWriteBytes(wav.AsSpan(24), SampleRate);
        BitConverter.TryWriteBytes(wav.AsSpan(28), SampleRate * 2);
        BitConverter.TryWriteBytes(wav.AsSpan(32), (short)2);
        BitConverter.TryWriteBytes(wav.AsSpan(34), (short)16);
        "data"u8.CopyTo(wav.AsSpan(36));
        BitConverter.TryWriteBytes(wav.AsSpan(40), samples.Length * 2);
        for (var i = 0; i < samples.Length; i++)
        {
            BitConverter.TryWriteBytes(wav.AsSpan(44 + i * 2), samples[i]);
        }

        return wav;
    }

    /// <summary>True for the frames that carry the flash, the ones whose start is the start of a beep.</summary>
    public static bool IsFlashFrame(int frame) => frame % (int)FramesPerSecond < FlashFrames;

    /// <summary>One version 2 frame. Macroblocks are stored column by column.</summary>
    private static byte[] BuildFrame(int frame)
    {
        var second = frame / (int)FramesPerSecond;
        var sweepColumn = frame % (int)FramesPerSecond * MacroblockColumns / (int)FramesPerSecond;
        var cr = (second * 30 - 45) * 4;
        var blocks = new List<MdecTestBlock>(MacroblockColumns * MacroblockRows * 6);

        for (var column = 0; column < MacroblockColumns; column++)
        {
            for (var row = 0; row < MacroblockRows; row++)
            {
                var luma = IsFlashFrame(frame) ? 80 : column == sweepColumn ? 40 : -80;
                var chroma = IsFlashFrame(frame) ? 0 : cr;

                blocks.Add(new MdecTestBlock(chroma));
                blocks.Add(new MdecTestBlock(0));
                for (var i = 0; i < 4; i++)
                {
                    blocks.Add(new MdecTestBlock(luma * 4));
                }
            }
        }

        return MdecTestEncoder.Encode(2, QuantScale, blocks);
    }

    /// <summary>A triangle wave of the given period, from -amplitude to +amplitude, for any integer position.</summary>
    private static int Triangle(int position, int period, int amplitude)
    {
        var p = ((position % period) + period) % period;
        var up = p * 2 < period ? p * 2 : (period - p) * 2;
        return (up * 2 - period) * amplitude / period;
    }
}
