using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>What a keyed property track holds. Every value is stored in a <see cref="Vector4"/>; the kind says which components count.</summary>
public enum EffectTrackKind
{
    /// <summary>One number (component X).</summary>
    Number,

    /// <summary>A vector of three numbers (components X, Y, Z).</summary>
    Vector3,

    /// <summary>A color without alpha, three numbers (components X, Y, Z = red, green, blue).</summary>
    Color,

    /// <summary>A boolean (component X, true when 0.5 or more). Always read as a step.</summary>
    Boolean,

    /// <summary>An integer choice, such as a blend mode (component X, rounded). Always read as a step.</summary>
    Enum,

    /// <summary>A vector of two numbers (components X, Y; ADR-0414).</summary>
    Vector2,
}

/// <summary>How a track goes from one key to the next.</summary>
public enum EffectTrackInterpolation
{
    /// <summary>The value of a key holds until the next key.</summary>
    Step,

    /// <summary>Straight line between two keys.</summary>
    Linear,

    /// <summary>Half cosine between two keys: slow at both ends.</summary>
    Ease,

    /// <summary>Constant acceleration from rest (ADR-0437): <c>t * t</c>, the way down of a jump.</summary>
    Accelerate,

    /// <summary>Constant deceleration to rest (ADR-0437): <c>1 - (1 - t) * (1 - t)</c>, the way up of a jump.</summary>
    Decelerate,

    /// <summary>
    /// A monotone cubic through the keys (ADR-0638): the speed does not jump at the keys between two such segments, and each
    /// component stays between the values of the two keys. Allowed in a cutscene only: a visual effect refuses it.
    /// </summary>
    Smooth,
}

/// <summary>The names and the weights of the curves of a track, shared by every format that has keyed tracks.</summary>
public static class EffectTrackInterpolations
{
    /// <summary>The names of the curves of a visual effect file, as a message lists them.</summary>
    public const string NamesText = "step, linear, ease, accelerate, decelerate";

    /// <summary>The names of the curves of a cutscene file, which also takes <see cref="EffectTrackInterpolation.Smooth"/>.</summary>
    public const string CutsceneNamesText = NamesText + ", smooth";

    /// <summary>The name of a curve in a file.</summary>
    public static string GetName(EffectTrackInterpolation interpolation)
    {
        return interpolation switch
        {
            EffectTrackInterpolation.Step => "step",
            EffectTrackInterpolation.Linear => "linear",
            EffectTrackInterpolation.Ease => "ease",
            EffectTrackInterpolation.Accelerate => "accelerate",
            EffectTrackInterpolation.Decelerate => "decelerate",
            EffectTrackInterpolation.Smooth => "smooth",
            _ => throw new ArgumentOutOfRangeException(nameof(interpolation), interpolation, "Unknown track interpolation."),
        };
    }

    /// <summary>The curve of a file name, or false when the name is none of them.</summary>
    public static bool TryParse(string? name, out EffectTrackInterpolation interpolation)
    {
        foreach (EffectTrackInterpolation candidate in Enum.GetValues<EffectTrackInterpolation>())
        {
            if (GetName(candidate) == name)
            {
                interpolation = candidate;
                return true;
            }
        }

        interpolation = EffectTrackInterpolation.Linear;
        return false;
    }

    /// <summary>
    /// The part of the way made at <paramref name="t"/>, the part of the time from 0 to 1 (clamped): exactly 0 at 0 and, but for
    /// a step, which holds until the end, exactly 1 at 1. <see cref="EffectTrackInterpolation.Smooth"/> depends on the
    /// neighbouring keys, so it has no weight of its own and reads here as linear: <see cref="EffectTrack"/> computes it.
    /// </summary>
    public static double GetWeight(EffectTrackInterpolation interpolation, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return interpolation switch
        {
            EffectTrackInterpolation.Step => 0.0,
            EffectTrackInterpolation.Ease => EffectTrack.EaseWeight(t),
            EffectTrackInterpolation.Accelerate => t * t,
            EffectTrackInterpolation.Decelerate => 1.0 - (1.0 - t) * (1.0 - t),
            _ => t,
        };
    }
}

/// <summary>One key of an <see cref="EffectTrack"/>: a time in seconds, a value, and the curve to the next key when it has its own.</summary>
public readonly struct EffectTrackKey
{
    public EffectTrackKey(double time, Vector4 value, EffectTrackInterpolation? interpolation = null)
    {
        Time = time;
        Value = value;
        Interpolation = interpolation;
    }

    /// <summary>The time of the key, in seconds from the start of the effect.</summary>
    public double Time { get; }

    /// <summary>The value of the key. Only the components of the track kind count.</summary>
    public Vector4 Value { get; }

    /// <summary>The curve of the segment this key opens (ADR-0437 D3), or null for the one of the track. On the last key it has no effect.</summary>
    public EffectTrackInterpolation? Interpolation { get; }
}

/// <summary>
/// A property of a visual effect element animated by keys in seconds. Before the first key the track holds the value of the
/// first key, after the last key the value of the last key. Between two keys it follows the curve of the first of them, or
/// <see cref="Interpolation"/> when that key has none.
/// Evaluating allocates nothing.<para/>
/// A track can be read at a time in seconds (<see cref="Evaluate"/>) or at a whole step of a game-driven clock
/// (<see cref="EvaluateAtStep"/>): the time of step <c>k</c> is <c>k / stepsPerSecond</c> as a double, and a key time that lies
/// within <see cref="StepSnapSeconds"/> of a step is moved to that step, so a key written at <c>k / stepsPerSecond</c> is reached
/// exactly at step <c>k</c>.
/// </summary>
public sealed class EffectTrack
{
    /// <summary>A key time closer than this to a step of the clock (seconds) counts as that step.</summary>
    public const double StepSnapSeconds = 1e-6;

    private readonly List<EffectTrackKey> _keys = new();

    public EffectTrack(EffectTrackKind kind, EffectTrackInterpolation interpolation)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown track kind.");
        }

        if (!Enum.IsDefined(interpolation))
        {
            throw new ArgumentOutOfRangeException(nameof(interpolation), interpolation, "Unknown track interpolation.");
        }

        Kind = kind;
        Interpolation = interpolation;
    }

    public EffectTrackKind Kind { get; }

    /// <summary>The law between two keys, for the keys without one of their own. A <see cref="EffectTrackKind.Boolean"/> or <see cref="EffectTrackKind.Enum"/> track is always read as a step.</summary>
    public EffectTrackInterpolation Interpolation { get; }

    /// <summary>
    /// The name of the play parameter that multiplies the value of the track, or null. The track only keeps the name; the player
    /// resolves the parameter and passes the multiplier to <see cref="Evaluate"/>.
    /// </summary>
    public string? ScaleByParameter { get; set; }

    /// <summary>Lower bound of every component of the value, applied after the multiplier, or null for none. Ignored for a boolean or enum track.</summary>
    public float? Min { get; set; }

    /// <summary>Upper bound of every component of the value, applied after the multiplier, or null for none. Ignored for a boolean or enum track.</summary>
    public float? Max { get; set; }

    public int KeyCount => _keys.Count;

    /// <summary>The keys, sorted by strictly increasing time.</summary>
    public IReadOnlyList<EffectTrackKey> Keys => _keys;

    /// <summary>The time of the last key, or 0 for an empty track.</summary>
    public double LastKeyTime => _keys.Count == 0 ? 0.0 : _keys[^1].Time;

    /// <summary>Adds a key. Keys may be added in any order; two keys cannot share a time.</summary>
    /// <param name="interpolation">The curve to the next key, or null for the one of the track.</param>
    /// <exception cref="ArgumentException">
    /// The time or a component of the value is not finite, a key already exists at this time, or a curve is given to a key of a
    /// track of booleans or choices, always read as steps.
    /// </exception>
    public void AddKey(double time, Vector4 value, EffectTrackInterpolation? interpolation = null)
    {
        if (interpolation is { } curve && (!IsContinuousKind() || !Enum.IsDefined(curve)))
        {
            throw new ArgumentException("A key of a track of booleans or choices has no curve, and the curve of another key must exist.", nameof(interpolation));
        }

        if (!double.IsFinite(time))
        {
            throw new ArgumentException("A key time must be finite.", nameof(time));
        }

        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z) || !float.IsFinite(value.W))
        {
            throw new ArgumentException("A key value must be finite.", nameof(value));
        }

        int index = _keys.Count;
        while (index > 0 && _keys[index - 1].Time > time)
        {
            index--;
        }

        if (index > 0 && _keys[index - 1].Time == time)
        {
            throw new ArgumentException($"A key already exists at {time} seconds.", nameof(time));
        }

        _keys.Insert(index, new EffectTrackKey(time, value, interpolation));
    }

    public void AddNumberKey(double time, float value) => AddKey(time, new Vector4(value, 0f, 0f, 0f));

    public void AddVector2Key(double time, Vector2 value) => AddKey(time, new Vector4(value, 0f, 0f));

    public void AddVectorKey(double time, Vector3 value) => AddKey(time, new Vector4(value, 0f));

    public void AddBooleanKey(double time, bool value) => AddKey(time, new Vector4(value ? 1f : 0f, 0f, 0f, 0f));

    public void AddEnumKey(double time, int value) => AddKey(time, new Vector4(value, 0f, 0f, 0f));

    /// <summary>
    /// The value at <paramref name="timeSeconds"/>, multiplied by <paramref name="multiplier"/> then bounded by <see cref="Min"/>
    /// and <see cref="Max"/> (number, vector and color tracks only). Key times are used as written.
    /// </summary>
    /// <exception cref="InvalidOperationException">The track has no key.</exception>
    public Vector4 Evaluate(double timeSeconds, float multiplier = 1f)
    {
        return EvaluateCore(timeSeconds, 0, multiplier);
    }

    /// <summary>
    /// The value at the whole step <paramref name="step"/> of a clock of <paramref name="stepsPerSecond"/> steps per second:
    /// the time is <c>step / stepsPerSecond</c> and the key times are snapped to the steps (see the type remarks).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="stepsPerSecond"/> is zero or less.</exception>
    /// <exception cref="InvalidOperationException">The track has no key.</exception>
    public Vector4 EvaluateAtStep(int step, int stepsPerSecond, float multiplier = 1f)
    {
        if (stepsPerSecond <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(stepsPerSecond), stepsPerSecond, "The clock must have at least one step per second.");
        }

        return EvaluateCore(step / (double)stepsPerSecond, stepsPerSecond, multiplier);
    }

    /// <summary>The number of the track at <paramref name="timeSeconds"/> (component X).</summary>
    public float EvaluateNumber(double timeSeconds, float multiplier = 1f) => Evaluate(timeSeconds, multiplier).X;

    /// <summary>The vector or color of the track at <paramref name="timeSeconds"/> (components X, Y, Z).</summary>
    public Vector3 EvaluateVector3(double timeSeconds, float multiplier = 1f)
    {
        Vector4 value = Evaluate(timeSeconds, multiplier);
        return new Vector3(value.X, value.Y, value.Z);
    }

    /// <summary>The boolean of the track at <paramref name="timeSeconds"/>.</summary>
    public bool EvaluateBoolean(double timeSeconds) => Evaluate(timeSeconds).X >= 0.5f;

    /// <summary>The integer of the track at <paramref name="timeSeconds"/>.</summary>
    public int EvaluateEnum(double timeSeconds) => (int)MathF.Round(Evaluate(timeSeconds).X);

    /// <summary>The weight of the half-cosine law at <paramref name="t"/> (clamped to 0..1): exactly 0 at 0 and exactly 1 at 1.</summary>
    public static double EaseWeight(double t)
    {
        if (t <= 0.0)
        {
            return 0.0;
        }

        if (t >= 1.0)
        {
            return 1.0;
        }

        return 0.5 - 0.5 * Math.Cos(Math.PI * t);
    }

    /// <summary>
    /// True when the value jumps on the way from the step before to <paramref name="step"/>: a key whose segment before it is read as
    /// a step lies between them. A value that is drawn between two steps does not slide across a jump.
    /// </summary>
    internal bool JumpsAtStep(int step, int stepsPerSecond)
    {
        double before = (double)(step - 1) / stepsPerSecond;
        double now = (double)step / stepsPerSecond;
        for (int index = 1; index < _keys.Count; index++)
        {
            double time = KeyTime(index, stepsPerSecond);
            if (time > now)
            {
                break;
            }

            if (time > before && CurveOf(index - 1) == EffectTrackInterpolation.Step)
            {
                return true;
            }
        }

        return false;
    }

    private Vector4 EvaluateCore(double time, int stepsPerSecond, float multiplier)
    {
        int count = _keys.Count;
        if (count == 0)
        {
            throw new InvalidOperationException("A track without key has no value.");
        }

        // Last key whose (snapped) time is not after the evaluation time.
        int index = -1;
        for (int i = 0; i < count; i++)
        {
            if (KeyTime(i, stepsPerSecond) > time)
            {
                break;
            }

            index = i;
        }

        Vector4 value;
        if (index < 0)
        {
            value = _keys[0].Value;
        }
        else if (index == count - 1 || CurveOf(index) == EffectTrackInterpolation.Step)
        {
            value = _keys[index].Value;
        }
        else if (CurveOf(index) == EffectTrackInterpolation.Smooth)
        {
            value = EvaluateSmooth(index, time, stepsPerSecond);
        }
        else
        {
            double t0 = KeyTime(index, stepsPerSecond);
            double t1 = KeyTime(index + 1, stepsPerSecond);
            double fraction = (time - t0) / (t1 - t0);
            float weight = (float)EffectTrackInterpolations.GetWeight(CurveOf(index), fraction);
            Vector4 a = _keys[index].Value;
            Vector4 b = _keys[index + 1].Value;
            value = a + (b - a) * weight;
        }

        return IsContinuousKind() ? Apply(value, multiplier) : value;
    }

    // A monotone cubic between the keys index and index + 1, component by component. A neighbouring segment read with another
    // curve does not count: at the edge of a run of smooth segments the slope is that of the edge segment.
    private Vector4 EvaluateSmooth(int index, double time, int stepsPerSecond)
    {
        bool hasBefore = index > 0 && CurveOf(index - 1) == EffectTrackInterpolation.Smooth;
        bool hasAfter = index + 2 < _keys.Count && CurveOf(index + 1) == EffectTrackInterpolation.Smooth;
        double t0 = KeyTime(index, stepsPerSecond);
        double t1 = KeyTime(index + 1, stepsPerSecond);
        double span = t1 - t0;
        double spanBefore = hasBefore ? t0 - KeyTime(index - 1, stepsPerSecond) : 0.0;
        double spanAfter = hasAfter ? KeyTime(index + 2, stepsPerSecond) - t1 : 0.0;
        Vector4 from = _keys[index].Value;
        Vector4 to = _keys[index + 1].Value;
        Vector4 before = hasBefore ? _keys[index - 1].Value : from;
        Vector4 after = hasAfter ? _keys[index + 2].Value : to;
        double u = (time - t0) / span;

        return new Vector4(
            Smooth(before.X, from.X, to.X, after.X, spanBefore, span, spanAfter, u),
            Smooth(before.Y, from.Y, to.Y, after.Y, spanBefore, span, spanAfter, u),
            Smooth(before.Z, from.Z, to.Z, after.Z, spanBefore, span, spanAfter, u),
            Smooth(before.W, from.W, to.W, after.W, spanBefore, span, spanAfter, u));

        // A span of zero before or after says that there is no smooth neighbour on that side.
        static float Smooth(double before, double from, double to, double after, double spanBefore, double span, double spanAfter, double u)
        {
            double slope = (to - from) / span;
            double start = spanBefore > 0.0 ? Between(spanBefore, (from - before) / spanBefore, span, slope) : slope;
            double end = spanAfter > 0.0 ? Between(span, slope, spanAfter, (after - to) / spanAfter) : slope;
            double u2 = u * u;
            double u3 = u2 * u;
            double value = (2 * u3 - 3 * u2 + 1) * from
                + (u3 - 2 * u2 + u) * span * start
                + (-2 * u3 + 3 * u2) * to
                + (u3 - u2) * span * end;
            return (float)Math.Clamp(value, Math.Min(from, to), Math.Max(from, to));
        }

        // The slope at a key between two smooth segments: their weighted harmonic mean, zero where the value turns back or
        // holds, which keeps each segment monotone.
        static double Between(double spanBefore, double slopeBefore, double spanAfter, double slopeAfter)
        {
            if (slopeBefore * slopeAfter <= 0.0)
            {
                return 0.0;
            }

            double weightBefore = 2.0 * spanAfter + spanBefore;
            double weightAfter = spanAfter + 2.0 * spanBefore;
            return (weightBefore + weightAfter) / (weightBefore / slopeBefore + weightAfter / slopeAfter);
        }
    }

    private double KeyTime(int index, int stepsPerSecond)
    {
        double time = _keys[index].Time;
        if (stepsPerSecond <= 0)
        {
            return time;
        }

        double nearestStep = Math.Round(time * stepsPerSecond) / stepsPerSecond;
        return Math.Abs(time - nearestStep) < StepSnapSeconds ? nearestStep : time;
    }

    // The curve of the segment the key opens.
    private EffectTrackInterpolation CurveOf(int index)
    {
        return IsContinuousKind() ? _keys[index].Interpolation ?? Interpolation : EffectTrackInterpolation.Step;
    }

    private bool IsContinuousKind()
    {
        return Kind is EffectTrackKind.Number or EffectTrackKind.Vector2 or EffectTrackKind.Vector3 or EffectTrackKind.Color;
    }

    private Vector4 Apply(Vector4 value, float multiplier)
    {
        value.X = ApplyComponent(value.X, multiplier);
        if (Kind != EffectTrackKind.Number)
        {
            value.Y = ApplyComponent(value.Y, multiplier);
        }

        if (Kind is EffectTrackKind.Vector3 or EffectTrackKind.Color)
        {
            value.Z = ApplyComponent(value.Z, multiplier);
        }

        return value;
    }

    private float ApplyComponent(float component, float multiplier)
    {
        component *= multiplier;
        if (Min.HasValue)
        {
            component = MathF.Max(component, Min.Value);
        }

        if (Max.HasValue)
        {
            component = MathF.Min(component, Max.Value);
        }

        return component;
    }
}
