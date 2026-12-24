using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.CameraShakes;

/// <summary>The law of a camera shake (ADR-0417 D2), a function of the time since its start with no state.</summary>
internal static class CameraShakeLaw
{
    /// <summary>The offset of the shake <paramref name="seconds"/> after its start: exactly zero before the start and from its end on.</summary>
    public static CameraShakeOffset Evaluate(in CameraShakeSettings settings, double seconds)
    {
        if (!(seconds > 0d) || seconds >= settings.Seconds)
        {
            return default;
        }

        float envelope = (float)GetEnvelope(in settings, seconds);
        double cycles = settings.Frequency * seconds;
        if (settings.Waveform == CameraShakeWaveform.Sine)
        {
            float wave = (float)Math.Sin(2d * Math.PI * cycles) * envelope;
            return new CameraShakeOffset(settings.PositionAmplitude * wave, settings.RotationAmplitudeDegrees * wave);
        }

        return new CameraShakeOffset(
            settings.PositionAmplitude * GetNoise(settings.Seed, 0, cycles) * envelope,
            settings.RotationAmplitudeDegrees * GetNoise(settings.Seed, 3, cycles) * envelope);
    }

    /// <summary>The strength of the shake, from 0 to 1: the fade in, the damping and the fade out multiplied.</summary>
    public static double GetEnvelope(in CameraShakeSettings settings, double seconds)
    {
        double envelope = settings.FadeInSeconds > 0f ? Math.Min(seconds / settings.FadeInSeconds, 1d) : 1d;
        if (settings.HalfLifeSeconds is { } halfLife)
        {
            envelope *= Math.Pow(0.5, seconds / halfLife);
        }

        if (settings.FadeOutSeconds > 0f)
        {
            envelope *= Math.Clamp((settings.Seconds - seconds) / settings.FadeOutSeconds, 0d, 1d);
        }

        return envelope;
    }

    private static Vector3 GetNoise(int seed, int firstAxis, double cycles)
        => new(GetNoiseOfAxis(seed, firstAxis, cycles), GetNoiseOfAxis(seed, firstAxis + 1, cycles), GetNoiseOfAxis(seed, firstAxis + 2, cycles));

    // One random value per cycle, joined by a smooth curve: continuous, and never outside the range of the values it joins.
    private static float GetNoiseOfAxis(int seed, int axis, double cycles)
    {
        double cell = Math.Floor(cycles);
        double within = cycles - cell;
        double weight = within * within * (3d - (2d * within));
        long index = (long)cell;
        double from = GetCellValue(seed, axis, index);
        return (float)(from + ((GetCellValue(seed, axis, index + 1) - from) * weight));
    }

    // The first value is 0, so that a shake leaves from rest. The mix is written here so that a seed gives the same shake on
    // every machine and in every version.
    private static double GetCellValue(int seed, int axis, long index)
    {
        if (index == 0)
        {
            return 0d;
        }

        unchecked
        {
            ulong value = ((ulong)(uint)seed << 32) ^ ((ulong)index * 0x9E3779B97F4A7C15UL) ^ ((ulong)(axis + 1) * 0xD1B54A32D192ED03UL);
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            value ^= value >> 31;
            return ((value >> 11) * (2d / (1UL << 53))) - 1d;
        }
    }
}
