using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>The type of the value of a parameter of an effect (ADR-0657).</summary>
public enum ParticleParameterType
{
    Number,
    Vector,
    Color,
}

/// <summary>How a setting of a module uses the parameter it is bound to.</summary>
public enum ParticleBindingMode
{
    /// <summary>The value of the setting, a range or a curve included, is multiplied by the parameter.</summary>
    Multiply,

    /// <summary>A plain setting takes the value of the parameter.</summary>
    Replace,
}

/// <summary>A value an effect declares by name, that its modules read and that a game, an entity or an effect can set.</summary>
public sealed class ParticleParameter
{
    public string Name { get; set; } = string.Empty;

    public ParticleParameterType Type { get; set; }

    /// <summary>The default of a <see cref="ParticleParameterType.Number"/>.</summary>
    public float DefaultNumber { get; set; } = 1.0f;

    /// <summary>The default of a <see cref="ParticleParameterType.Vector"/>.</summary>
    public Vector3 DefaultVector { get; set; } = Vector3.One;

    /// <summary>The default of a <see cref="ParticleParameterType.Color"/>.</summary>
    public Color DefaultColor { get; set; } = Color.White;

    /// <summary>The lowest value of a number, or null. Every value received is brought back to it.</summary>
    public float? Minimum { get; set; }

    /// <summary>The highest value of a number, or null.</summary>
    public float? Maximum { get; set; }

    /// <summary>A number brought back between <see cref="Minimum"/> and <see cref="Maximum"/>.</summary>
    public float Limit(float value)
    {
        if (Minimum is { } minimum && value < minimum)
        {
            return minimum;
        }

        return Maximum is { } maximum && value > maximum ? maximum : value;
    }

    // What is wrong with the declaration itself, as the key of the parameter and a message, or null.
    internal string GetDeclarationError()
    {
        if (!Cutscenes.CutscenePlayParameters.IsValidName(Name))
        {
            return $"name: '{Name}' is not a parameter name: use ASCII letters, digits, '-' and '_'.";
        }

        if (!Enum.IsDefined(Type))
        {
            return "type: expected number, vector or color.";
        }

        if (Type != ParticleParameterType.Number)
        {
            if (Minimum != null || Maximum != null)
            {
                return $"{(Minimum != null ? "min" : "max")}: only a number has limits.";
            }

            return Type == ParticleParameterType.Vector
                && !(float.IsFinite(DefaultVector.X) && float.IsFinite(DefaultVector.Y) && float.IsFinite(DefaultVector.Z))
                ? "default: must be finite."
                : null;
        }

        if (!float.IsFinite(DefaultNumber))
        {
            return "default: must be finite.";
        }

        if (Minimum is { } low && !float.IsFinite(low))
        {
            return "min: must be finite.";
        }

        if (Maximum is { } high && !float.IsFinite(high))
        {
            return "max: must be finite.";
        }

        return Minimum > Maximum ? "min: is above max." : null;
    }
}

/// <summary>The link of one setting of a module to a parameter of its effect.</summary>
public readonly record struct ParticleParameterBinding(string Parameter, ParticleBindingMode Mode);
