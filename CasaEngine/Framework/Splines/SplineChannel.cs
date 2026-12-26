namespace CasaEngine.Framework.Splines;

/// <summary>How a <see cref="SplineChannel"/> goes from the value of a point to the value of the next one.</summary>
public enum SplineChannelInterpolation
{
    /// <summary>The value of the first point of the segment, up to the next point.</summary>
    Step,

    /// <summary>A straight blend between the two values.</summary>
    Linear,

    /// <summary>Uniform Catmull-Rom through the values: smooth, and it may go beyond them.</summary>
    CatmullRom,
}

/// <summary>
/// A named value along a <see cref="Spline"/>, one per control point: a width, a roll. The engine gives no meaning to any name.
/// This is a read-only view, only the <see cref="Splines.Spline"/> changes it. A view of a channel that was removed, or that a
/// cancelled session or <see cref="Splines.Spline.CopyFrom"/> took away, no longer follows the curve: ask for it again.
/// </summary>
public sealed class SplineChannel
{
    internal SplineChannel(string name, float defaultValue, SplineChannelInterpolation interpolation)
    {
        Name = name;
        DefaultValue = defaultValue;
        Interpolation = interpolation;
    }

    /// <summary>Unique in the curve, compared by ordinal.</summary>
    public string Name { get; internal set; }

    /// <summary>The value of a point added to a curve that has none.</summary>
    public float DefaultValue { get; internal set; }

    public SplineChannelInterpolation Interpolation { get; internal set; }

    /// <summary>Always the number of points of the curve.</summary>
    public int ValueCount => Values.Count;

    internal List<float> Values { get; } = new();

    public float GetValue(int pointIndex)
    {
        if ((uint)pointIndex >= (uint)Values.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(pointIndex), pointIndex, $"The channel '{Name}' has {Values.Count} values.");
        }

        return Values[pointIndex];
    }
}
