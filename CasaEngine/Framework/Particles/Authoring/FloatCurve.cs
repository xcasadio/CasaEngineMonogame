namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>
/// Key on a normalized particle curve.
/// </summary>
public readonly struct FloatCurveKey : IEquatable<FloatCurveKey>
{
    public FloatCurveKey(float time, float value)
    {
        if (float.IsNaN(time) || float.IsInfinity(time))
        {
            throw new ArgumentOutOfRangeException(nameof(time), time, "Curve key time must be finite.");
        }

        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Curve key value must be finite.");
        }

        Time = Clamp01(time);
        Value = value;
    }

    public float Time { get; }

    public float Value { get; }

    public bool Equals(FloatCurveKey other)
        => Time.Equals(other.Time) && Value.Equals(other.Value);

    public override bool Equals(object obj)
        => obj is FloatCurveKey other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(Time, Value);

    public static bool operator ==(FloatCurveKey left, FloatCurveKey right)
        => left.Equals(right);

    public static bool operator !=(FloatCurveKey left, FloatCurveKey right)
        => !left.Equals(right);

    private static float Clamp01(float value)
    {
        if (value < 0.0f)
        {
            return 0.0f;
        }

        return value > 1.0f ? 1.0f : value;
    }
}

/// <summary>
/// Normalized linear curve used by particle lifetime modules.
/// </summary>
public sealed class FloatCurve
{
    private readonly List<FloatCurveKey> _keys = new();

    public IReadOnlyList<FloatCurveKey> Keys => _keys;

    public int Count => _keys.Count;

    /// <summary>True for a curve that multiplies by 1 everywhere, whatever its keys.</summary>
    internal bool IsOne => _keys.Count > 0 && _keys.TrueForAll(static key => key.Value == 1.0f);

    public float Evaluate(float time)
    {
        if (_keys.Count == 0)
        {
            return 0.0f;
        }

        float normalizedTime = Clamp01(time);
        FloatCurveKey firstKey = _keys[0];
        if (normalizedTime <= firstKey.Time)
        {
            return firstKey.Value;
        }

        int lastIndex = _keys.Count - 1;
        FloatCurveKey lastKey = _keys[lastIndex];
        if (normalizedTime >= lastKey.Time)
        {
            return lastKey.Value;
        }

        FloatCurveKey previousKey = firstKey;
        for (int keyIndex = 1; keyIndex <= lastIndex; keyIndex++)
        {
            FloatCurveKey nextKey = _keys[keyIndex];
            if (normalizedTime > nextKey.Time)
            {
                previousKey = nextKey;
                continue;
            }

            float segmentLength = nextKey.Time - previousKey.Time;
            if (segmentLength <= 0.0f)
            {
                return nextKey.Value;
            }

            float segmentT = (normalizedTime - previousKey.Time) / segmentLength;
            return previousKey.Value + (nextKey.Value - previousKey.Value) * segmentT;
        }

        return lastKey.Value;
    }

    /// <summary>
    /// The exact mean of the curve between two times, the values before the first key and after the last one being held. The means of
    /// the parts of an interval, weighted by their lengths, give the mean of the whole, so what is integrated with it over
    /// a life does not depend on the number of steps. An empty interval gives the value at <paramref name="from"/>.
    /// </summary>
    public float Average(float from, float to)
    {
        if (_keys.Count == 0 || !(to > from))
        {
            return Evaluate(from);
        }

        FloatCurveKey first = _keys[0];
        FloatCurveKey last = _keys[_keys.Count - 1];
        double area = Math.Max(0.0, Math.Min((double)to, first.Time) - from) * first.Value
            + Math.Max(0.0, to - Math.Max((double)from, last.Time)) * last.Value;
        for (int keyIndex = 1; keyIndex < _keys.Count; keyIndex++)
        {
            FloatCurveKey previous = _keys[keyIndex - 1];
            FloatCurveKey next = _keys[keyIndex];
            double start = Math.Max((double)from, previous.Time);
            double end = Math.Min((double)to, next.Time);
            if (end > start)
            {
                double middle = ((start + end) * 0.5 - previous.Time) / ((double)next.Time - previous.Time);
                area += (end - start) * (previous.Value + ((double)next.Value - previous.Value) * middle);
            }
        }

        return (float)(area / ((double)to - from));
    }

    /// <summary>
    /// The exact mean between two times of the curve multiplied by a ramp that goes from 0 at <paramref name="from"/> to 1 at
    /// <paramref name="to"/>. An acceleration a that follows the curve moves a particle by a * h² * (Average - RampAverage) during
    /// a step of h seconds. An empty interval gives half of the value at <paramref name="from"/>.
    /// </summary>
    internal float RampAverage(float from, float to)
    {
        if (_keys.Count == 0 || !(to > from))
        {
            return Evaluate(from) * 0.5f;
        }

        FloatCurveKey first = _keys[0];
        FloatCurveKey last = _keys[_keys.Count - 1];
        double length = (double)to - from;
        double area = Part(from, Math.Min((double)to, first.Time), first.Value, first.Value)
            + Part(Math.Max((double)from, last.Time), to, last.Value, last.Value);
        for (int keyIndex = 1; keyIndex < _keys.Count; keyIndex++)
        {
            FloatCurveKey previous = _keys[keyIndex - 1];
            FloatCurveKey next = _keys[keyIndex];
            double start = Math.Max((double)from, previous.Time);
            double end = Math.Min((double)to, next.Time);
            if (end > start)
            {
                double slope = ((double)next.Value - previous.Value) / ((double)next.Time - previous.Time);
                area += Part(start, end, previous.Value + slope * (start - previous.Time), previous.Value + slope * (end - previous.Time));
            }
        }

        return (float)(area / length);

        // The area under the ramp times a linear part of the curve: a parabola, which Simpson's rule integrates exactly.
        double Part(double start, double end, double startValue, double endValue)
        {
            if (!(end > start))
            {
                return 0.0;
            }

            double startRamp = (start - from) / length;
            double endRamp = (end - from) / length;
            return (end - start) / 6.0 * (startRamp * startValue + (startRamp + endRamp) * (startValue + endValue) + endRamp * endValue);
        }
    }

    public void AddKey(float time, float value)
        => AddKey(new FloatCurveKey(time, value));

    public void AddKey(FloatCurveKey key)
    {
        for (int keyIndex = 0; keyIndex < _keys.Count; keyIndex++)
        {
            if (key.Time < _keys[keyIndex].Time)
            {
                _keys.Insert(keyIndex, key);
                return;
            }
        }

        _keys.Add(key);
    }

    public bool RemoveKeyAt(int index)
    {
        if (index < 0 || index >= _keys.Count)
        {
            return false;
        }

        _keys.RemoveAt(index);
        return true;
    }

    public void Clear()
    {
        _keys.Clear();
    }

    public static FloatCurve Constant(float value)
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, value);
        curve.AddKey(1.0f, value);
        return curve;
    }

    public static FloatCurve FadeIn()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, 0.0f);
        curve.AddKey(1.0f, 1.0f);
        return curve;
    }

    public static FloatCurve FadeOut()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, 1.0f);
        curve.AddKey(1.0f, 0.0f);
        return curve;
    }

    public static FloatCurve Bell()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, 0.0f);
        curve.AddKey(0.5f, 1.0f);
        curve.AddKey(1.0f, 0.0f);
        return curve;
    }

    public static FloatCurve Pulse()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, 0.0f);
        curve.AddKey(0.1f, 1.0f);
        curve.AddKey(0.9f, 1.0f);
        curve.AddKey(1.0f, 0.0f);
        return curve;
    }

    public static FloatCurve EaseOut()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, 1.0f);
        curve.AddKey(0.35f, 0.65f);
        curve.AddKey(1.0f, 0.0f);
        return curve;
    }

    public static FloatCurve Pop()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, 0.45f);
        curve.AddKey(0.25f, 1.25f);
        curve.AddKey(1.0f, 0.65f);
        return curve;
    }

    private static float Clamp01(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            return 0.0f;
        }

        if (value < 0.0f)
        {
            return 0.0f;
        }

        return value > 1.0f ? 1.0f : value;
    }
}