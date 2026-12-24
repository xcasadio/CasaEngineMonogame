using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>What a force of an emitter does to its particles (ADR-0439).</summary>
public enum ParticleForceType
{
    /// <summary>An acceleration towards the centre or the axis, in m/s²; a negative strength pushes away.</summary>
    Attraction,

    /// <summary>An acceleration around the axis, in m/s², counterclockwise seen from the tip of the axis when positive.</summary>
    Vortex,

    /// <summary>A rotation of the position around the axis, in degrees per second; the stored velocity does not turn.</summary>
    Orbit,

    /// <summary>A displacement away from the centre or the axis, in m/s; a negative strength brings closer and stops at the centre.</summary>
    Radial,
}

/// <summary>What an <see cref="ParticleForceType.Attraction"/> or a <see cref="ParticleForceType.Radial"/> is measured from.</summary>
public enum ParticleForceOrigin
{
    Point,
    Axis,
}

/// <summary>
/// One force of an emitter (ADR-0439). The centre and the axis are in the axes of the emitter: in
/// <see cref="ParticleSimulationSpace.World"/> space its current matrix places them at every step, so a ring follows an
/// emitter that moves.
/// </summary>
public sealed class ParticleForce
{
    public ParticleForceType Type { get; set; }

    public Vector3 Center { get; set; }

    /// <summary>The direction of the axis through <see cref="Center"/>; its length is not used but cannot be zero.</summary>
    public Vector3 Axis { get; set; } = Vector3.Up;

    /// <summary>Read by <see cref="ParticleForceType.Attraction"/> and <see cref="ParticleForceType.Radial"/> only: the others always turn around the axis.</summary>
    public ParticleForceOrigin From { get; set; }

    /// <summary>Drawn once per particle at its birth, in the unit of the type; a range of one value draws nothing.</summary>
    public FloatRange Strength { get; set; } = FloatRange.Constant(1f);

    /// <summary>Multiplies the strength over the life of the particle.</summary>
    public FloatCurve OverLifetime { get; set; } = FloatCurve.Constant(1f);

    /// <summary>Whether the type reads <see cref="From"/>; the others always act around the axis.</summary>
    public bool ReadsFrom => Type is ParticleForceType.Attraction or ParticleForceType.Radial;

    /// <summary>The first configuration error of a list of forces, with the index and the type of the force, or null.</summary>
    internal static string GetConfigurationError(List<ParticleForce> forces)
    {
        for (int index = 0; index < forces.Count; index++)
        {
            ParticleForce force = forces[index];
            string error = force == null ? "is missing."
                : !Enum.IsDefined(force.Type) ? "is not an attraction, a vortex, an orbit or a radial."
                : !Enum.IsDefined(force.From) ? "from must be a point or an axis."
                : !IsFinite(force.Center) ? "center must be finite."
                : !IsFinite(force.Axis) ? "axis must be finite."
                : force.Axis == Vector3.Zero ? "axis cannot be zero."
                : force.OverLifetime == null ? "over_lifetime is missing."
                : null;
            if (error != null)
            {
                return $"forces[{index}] ({force?.Type.ToString().ToLowerInvariant() ?? "null"}) {error}";
            }
        }

        return null;
    }

    private static bool IsFinite(Vector3 value)
        => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
