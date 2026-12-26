using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.CameraShakes;

/// <summary>The movement a camera shake repeats.</summary>
public enum CameraShakeWaveform
{
    /// <summary>A continuous noise between -1 and 1, different on each axis, drawn from <see cref="CameraShakeSettings.Seed"/>.</summary>
    Noise,

    /// <summary>A regular oscillation, the same on every axis.</summary>
    Sine,
}

/// <summary>
/// A camera shake (ADR-0417 D2): per axis, amplitude x waveform(frequency x t) x envelope(t). It depends on the time since its start
/// only, never exceeds the amplitude on an axis, starts at rest and is exactly zero from <see cref="Seconds"/> on.
/// </summary>
public readonly record struct CameraShakeSettings
{
    public CameraShakeSettings()
    {
    }

    /// <summary>How long the shake lasts, above 0.</summary>
    public float Seconds { get; init; }

    /// <summary>The largest offset on each axis of the camera (right, up, back), in metres, 0 or more.</summary>
    public Vector3 PositionAmplitude { get; init; }

    /// <summary>The largest turn about each axis of the camera (pitch, yaw, roll), in degrees, 0 or more.</summary>
    public Vector3 RotationAmplitudeDegrees { get; init; }

    /// <summary>Cycles per second, above 0.</summary>
    public float Frequency { get; init; }

    /// <summary>The movement that is repeated.</summary>
    public CameraShakeWaveform Waveform { get; init; }

    /// <summary>Chooses the noise: the same seed gives the same shake.</summary>
    public int Seed { get; init; }

    /// <summary>Seconds the shake takes to reach its full strength; 0 (default) starts at it.</summary>
    public float FadeInSeconds { get; init; }

    /// <summary>The strength is halved every that many seconds, from the start. Null (default) does not damp.</summary>
    public float? HalfLifeSeconds { get; init; }

    /// <summary>The last seconds of the shake, over which its strength goes down to 0; 0 (default) stops it at once.</summary>
    public float FadeOutSeconds { get; init; }

    /// <summary>
    /// The first rule of the format these settings break, or null: the message starts with the JSON key it is about. Allocates nothing.
    /// </summary>
    public string GetError()
    {
        for (int rule = 0; rule < RuleCount; rule++)
        {
            if (CheckRule(rule) is { } error)
            {
                return error;
            }
        }

        return null;
    }

    /// <summary>Every rule of the format these settings break, each as in <see cref="GetError"/>.</summary>
    public IEnumerable<string> GetErrors()
    {
        for (int rule = 0; rule < RuleCount; rule++)
        {
            if (CheckRule(rule) is { } error)
            {
                yield return error;
            }
        }
    }

    private const int RuleCount = 10;

    private string CheckRule(int rule) => rule switch
    {
        0 when !IsAboveZero(Seconds) => "seconds must be greater than zero.",
        1 when !IsAmplitude(PositionAmplitude) => "position_amplitude must be three numbers greater than or equal to zero.",
        2 when !IsAmplitude(RotationAmplitudeDegrees) => "rotation_amplitude_degrees must be three numbers greater than or equal to zero.",
        3 when PositionAmplitude == Vector3.Zero && RotationAmplitudeDegrees == Vector3.Zero =>
            "position_amplitude or rotation_amplitude_degrees must be above zero on an axis: the shake would not move.",
        4 when !IsAboveZero(Frequency) => "frequency must be greater than zero.",
        5 when Waveform is not (CameraShakeWaveform.Noise or CameraShakeWaveform.Sine) => "waveform must be noise or sine.",
        6 when !IsZeroOrMore(FadeInSeconds) => "fade_in_seconds must be greater than or equal to zero.",
        7 when HalfLifeSeconds is { } halfLife && !IsAboveZero(halfLife) => "half_life_seconds must be greater than zero.",
        8 when !IsZeroOrMore(FadeOutSeconds) => "fade_out_seconds must be greater than or equal to zero.",

        // Only between valid values; in double precision with a tolerance, so that 0.1 + 0.7 fits in 0.8.
        9 when IsAboveZero(Seconds) && IsZeroOrMore(FadeInSeconds) && IsZeroOrMore(FadeOutSeconds)
            && (double)FadeInSeconds + FadeOutSeconds > Seconds + 1e-6 => "fade_in_seconds and fade_out_seconds must fit in seconds.",
        _ => null,
    };

    private static bool IsAboveZero(float value) => value > 0f && float.IsFinite(value);

    private static bool IsZeroOrMore(float value) => value >= 0f && float.IsFinite(value);

    private static bool IsAmplitude(Vector3 value) => IsZeroOrMore(value.X) && IsZeroOrMore(value.Y) && IsZeroOrMore(value.Z);
}
