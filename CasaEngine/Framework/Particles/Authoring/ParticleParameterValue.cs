using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>A value of one of the three parameter types, as an entity keeps it and the runtime reads it (ADR-0657).</summary>
public readonly record struct ParticleParameterValue
{
    private ParticleParameterValue(ParticleParameterType type, float number, Vector3 vector, Color color)
    {
        Type = type;
        Number = number;
        Vector = vector;
        Color = color;
    }

    public ParticleParameterType Type { get; }

    /// <summary>The value of a <see cref="ParticleParameterType.Number"/>.</summary>
    public float Number { get; }

    /// <summary>The value of a <see cref="ParticleParameterType.Vector"/>.</summary>
    public Vector3 Vector { get; }

    /// <summary>The value of a <see cref="ParticleParameterType.Color"/>.</summary>
    public Color Color { get; }

    public static ParticleParameterValue From(float value)
        => float.IsFinite(value)
            ? new ParticleParameterValue(ParticleParameterType.Number, value, default, default)
            : throw new ArgumentOutOfRangeException(nameof(value), value, "A parameter value must be finite.");

    public static ParticleParameterValue From(Vector3 value)
        => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z)
            ? new ParticleParameterValue(ParticleParameterType.Vector, 0f, value, default)
            : throw new ArgumentOutOfRangeException(nameof(value), value, "A parameter value must be finite.");

    public static ParticleParameterValue From(Color value) => new(ParticleParameterType.Color, 0f, default, value);

    /// <summary>The default an effect declares, brought back between the limits of the parameter.</summary>
    internal static ParticleParameterValue DefaultOf(ParticleParameter parameter)
        => parameter.Type switch
        {
            ParticleParameterType.Number => From(parameter.Limit(parameter.DefaultNumber)),
            ParticleParameterType.Vector => From(parameter.DefaultVector),
            _ => From(parameter.DefaultColor),
        };
}
