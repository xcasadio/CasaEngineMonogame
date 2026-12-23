using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>
/// Inclusive three-dimensional range used by particle authoring data: each axis is drawn on its own between its minimum and its
/// maximum. The default value is the zero range.
/// </summary>
public readonly struct Vector3Range : IEquatable<Vector3Range>
{
    public Vector3Range(Vector3 min, Vector3 max)
    {
        ThrowIfInvalid(min, nameof(min));
        ThrowIfInvalid(max, nameof(max));

        Min = new Vector3(MathF.Min(min.X, max.X), MathF.Min(min.Y, max.Y), MathF.Min(min.Z, max.Z));
        Max = new Vector3(MathF.Max(min.X, max.X), MathF.Max(min.Y, max.Y), MathF.Max(min.Z, max.Z));
    }

    public Vector3 Min { get; }

    public Vector3 Max { get; }

    public bool IsConstant => Min == Max;

    /// <summary>True when every bound is zero: such a range draws nothing and adds nothing.</summary>
    public bool IsZero => Min == Vector3.Zero && Max == Vector3.Zero;

    /// <summary>Draws x, then y, then z; an axis whose bounds are equal draws no random number.</summary>
    public Vector3 Sample(ref ParticleRandom random)
        => new(random.NextFloat(Min.X, Max.X), random.NextFloat(Min.Y, Max.Y), random.NextFloat(Min.Z, Max.Z));

    public static Vector3Range Constant(Vector3 value) => new(value, value);

    public bool Equals(Vector3Range other)
        => Min.Equals(other.Min) && Max.Equals(other.Max);

    public override bool Equals(object obj)
        => obj is Vector3Range other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(Min, Max);

    public static bool operator ==(Vector3Range left, Vector3Range right)
        => left.Equals(right);

    public static bool operator !=(Vector3Range left, Vector3Range right)
        => !left.Equals(right);

    private static void ThrowIfInvalid(Vector3 value, string parameterName)
    {
        if (float.IsNaN(value.X) || float.IsInfinity(value.X)
            || float.IsNaN(value.Y) || float.IsInfinity(value.Y)
            || float.IsNaN(value.Z) || float.IsInfinity(value.Z))
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Particle vector ranges require finite values.");
        }
    }
}
