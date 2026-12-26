#nullable enable

namespace CasaEngine.Framework.Effects;

/// <summary>What an element does once it reached the end of its path (ADR-0411).</summary>
public enum EffectPathArrival
{
    /// <summary>It stays on the arrival until its own end: the default.</summary>
    Hold,

    /// <summary>It ends at the first update at which it is there.</summary>
    End,
}

/// <summary>What orients an element along its path (ADR-0411).</summary>
public enum EffectPathOrientation
{
    /// <summary>Its own rotation: the default.</summary>
    None,

    /// <summary>
    /// The forward of the model (−Z) follows the tangent of the path, arc included and wave excluded, its top staying close to the
    /// up of the world. The own rotation of the element applies first.
    /// </summary>
    Along,
}

/// <summary>
/// The way an element with an end anchor goes from one anchor to the other (ADR-0411). Without it, or with every value at its
/// default, the element goes in a straight line, from its start to its end.
/// </summary>
public sealed class EffectPathData
{
    /// <summary>
    /// Metres per second, above 0: the element arrives after the distance at its start divided by this speed, even when an anchor moves
    /// meanwhile. Null (default): the <c>path_progress</c> track, or the life of the element without it.
    /// </summary>
    public float? Speed { get; set; }

    /// <summary>What the element does once it is there. <see cref="EffectPathArrival.Hold"/> by default.</summary>
    public EffectPathArrival AtArrival { get; set; }

    /// <summary>What orients the element. <see cref="EffectPathOrientation.None"/> by default.</summary>
    public EffectPathOrientation Orient { get; set; }

    /// <summary>The curve added to the line, or null.</summary>
    public EffectPathArcData? Arc { get; set; }

    /// <summary>The oscillation added to the line, or null.</summary>
    public EffectPathWaveData? Wave { get; set; }
}

/// <summary>An arc (ADR-0411): the distance to the line at the middle of the path, zero at both ends (<c>4p(1 − p)</c>).</summary>
public sealed class EffectPathArcData
{
    /// <summary>Metres to the right when one looks at the arrival.</summary>
    public float Side { get; set; }

    /// <summary>Metres upwards, square to the path.</summary>
    public float Up { get; set; }

    /// <summary>A play parameter that multiplies both values, or null.</summary>
    public string? ScaleByParameter { get; set; }
}

/// <summary>
/// An oscillation about the path (ADR-0411): <c>sin(2π × age × frequency + phase)</c>, the age being counted from the start of the
/// element. Both axes share the frequency and the phase, so the element moves on a segment, straight or slanted.
/// </summary>
public sealed class EffectPathWaveData
{
    /// <summary>The amplitude to the right when one looks at the arrival, in metres.</summary>
    public float Side { get; set; }

    /// <summary>The amplitude upwards, square to the path, in metres.</summary>
    public float Up { get; set; }

    /// <summary>Oscillations per second, above 0.</summary>
    public float FrequencyHz { get; set; }

    /// <summary>The phase at the start of the element, in degrees.</summary>
    public float PhaseDegrees { get; set; }

    /// <summary>True multiplies the amplitude by <c>4p(1 − p)</c>, so that the element leaves and arrives exactly on its anchors.</summary>
    public bool Taper { get; set; }

    /// <summary>A play parameter that multiplies both amplitudes, or null.</summary>
    public string? ScaleByParameter { get; set; }
}
