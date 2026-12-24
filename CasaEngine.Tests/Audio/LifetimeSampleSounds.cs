namespace CasaEngine.Tests.Audio;

/// <summary>
/// The three synthetic sounds of Projects/CutsceneAudioLifetimeSample, built with <see cref="WavBuilder"/>. They are integer
/// triangle waves whose lengths hold a whole number of periods, so the bytes are the same on every machine and the loop
/// seam has no click; a data test compares them with the committed files.
/// </summary>
internal static class LifetimeSampleSounds
{
    public const int SampleRate = 22050;

    private const int Amplitude = 6000;

    /// <summary>A two-note phrase (441 Hz then 551 Hz), a little under two seconds, played as music.</summary>
    public static byte[] BuildTheme()
    {
        var samples = new List<short>();
        AppendTriangle(samples, 50, 20000);
        AppendTriangle(samples, 40, 20000);
        return Build(samples);
    }

    /// <summary>A one-second 882 Hz tone, looped by its sound asset, played as a world sound.</summary>
    public static byte[] BuildDrone()
    {
        var samples = new List<short>();
        AppendTriangle(samples, 25, SampleRate);
        return Build(samples);
    }

    /// <summary>The samples of the attack of <see cref="BuildCharge"/>, which its sound asset plays once before its loop.</summary>
    public const int ChargeLoopStart = SampleRate;

    /// <summary>A one-second 441 Hz attack, then a loop of half a second of two notes (551 Hz then 735 Hz), held by a cutscene.</summary>
    public static byte[] BuildCharge()
    {
        var samples = new List<short>();
        AppendTriangle(samples, 50, ChargeLoopStart);
        AppendTriangle(samples, 40, 5520);
        AppendTriangle(samples, 30, 5520);
        return Build(samples);
    }

    private static void AppendTriangle(List<short> samples, int period, int count)
    {
        var quarter = period / 4;
        for (var i = 0; i < count; i++)
        {
            var phase = i % period;
            var level = phase < period / 2 ? phase - quarter : 3 * quarter - phase;
            samples.Add((short)(level * Amplitude / quarter));
        }
    }

    private static byte[] Build(List<short> samples)
    {
        var data = new byte[samples.Count * 2];
        for (var i = 0; i < samples.Count; i++)
        {
            data[i * 2] = (byte)(samples[i] & 0xFF);
            data[i * 2 + 1] = (byte)((samples[i] >> 8) & 0xFF);
        }

        return WavBuilder.Create(WavBuilder.PcmFormatTag, SampleRate, 1, 16, data);
    }
}
