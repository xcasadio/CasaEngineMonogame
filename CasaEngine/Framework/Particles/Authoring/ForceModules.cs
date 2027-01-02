using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using static CasaEngine.Core.Math.Extensions.MathUtils;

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

    /// <summary>An acceleration along the axis, the same everywhere, in m/s²; a negative strength pushes the other way (ADR-0548).</summary>
    Directional,
}

/// <summary>What an <see cref="ParticleForceType.Attraction"/> or a <see cref="ParticleForceType.Radial"/> is measured from.</summary>
public enum ParticleForceOrigin
{
    Point,
    Axis,
}

/// <summary>
/// A force of an emitter (ADR-0439), one class per type. The centre and the axis are in the axes of the emitter: in
/// <see cref="ParticleSimulationSpace.World"/> space its current matrix places them at every step, so a ring follows an
/// emitter that moves. Only a <see cref="DirectionalModule"/> can be in the axes of the world (<see cref="Space"/>). The settings
/// of a force are read when the runtime is built. The strengths of the forces are drawn in the order of the stack, whatever their type.
/// </summary>
public abstract class ForceModule : EmitterModule
{
    public abstract ParticleForceType ForceType { get; }

    /// <summary>Not read by a directional force, which acts the same way everywhere.</summary>
    public Vector3 Center { get; set; }

    /// <summary>
    /// The direction of the axis through <see cref="Center"/>, or of the push of a directional force; its length is not used but
    /// cannot be zero.
    /// </summary>
    public Vector3 Axis { get; set; } = Vector3.Up;

    /// <summary>
    /// The axes <see cref="Axis"/> is written in, read by a directional force only: the current ones of the emitter, or those of
    /// the world, whatever the simulation space of the emitter (ADR-0548).
    /// </summary>
    public ParticleSimulationSpace Space { get; set; } = ParticleSimulationSpace.Local;

    /// <summary>Read by an attraction and a radial force only.</summary>
    public ParticleForceOrigin From { get; set; }

    /// <summary>Drawn once per particle at its birth, in the unit of the type; a range of one value draws nothing.</summary>
    public FloatRange Strength { get; set; } = FloatRange.Constant(1f);

    /// <summary>Multiplies the strength over the life of the particle.</summary>
    public FloatCurve OverLifetime { get; set; } = FloatCurve.Constant(1f);

    /// <summary>Whether the type reads <see cref="From"/>.</summary>
    public bool ReadsFrom => ForceType is ParticleForceType.Attraction or ParticleForceType.Radial;

    /// <summary>Whether the force moves a particle without changing its velocity: an orbit or a radial force.</summary>
    public bool IsMotion => ForceType is ParticleForceType.Orbit or ParticleForceType.Radial;

    /// <summary>
    /// The direction of <see cref="Axis"/> in the world, of length 1, for an emitter placed by <paramref name="emitterWorldMatrix"/>:
    /// the scale does not tilt it, a mirror mirrors it.
    /// </summary>
    public Vector3 GetWorldAxis(Matrix emitterWorldMatrix)
        => Vector3.Normalize(ForceType == ParticleForceType.Directional && Space == ParticleSimulationSpace.World
            ? Axis
            : ParticleEmitterProgram.RotateWithoutScale(Axis, emitterWorldMatrix));

    /// <summary>A new force of <paramref name="type"/>.</summary>
    public static ForceModule Create(ParticleForceType type) => type switch
    {
        ParticleForceType.Attraction => new AttractionModule(),
        ParticleForceType.Vortex => new VortexModule(),
        ParticleForceType.Orbit => new OrbitModule(),
        ParticleForceType.Radial => new RadialModule(),
        ParticleForceType.Directional => new DirectionalModule(),
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown force type."),
    };

    /// <summary>What the settings of this force do not accept, or null.</summary>
    internal string GetSettingError()
        => !Enum.IsDefined(From) ? "from must be a point or an axis."
            : !Enum.IsDefined(Space) ? "space must be local or world."
            : !IsFinite(Center) ? "center must be finite."
            : !IsFinite(Axis) ? "axis must be finite."
            : Axis == Vector3.Zero ? "axis cannot be zero."
            : OverLifetime == null ? "over_lifetime is missing."
            : null;

    /// <summary>The first configuration error of a list of forces, with the index and the type of the force, or null.</summary>
    internal static string GetConfigurationError(IReadOnlyList<ForceModule> forces)
    {
        for (int index = 0; index < forces.Count; index++)
        {
            ForceModule force = forces[index];
            if (force.GetSettingError() is { } error)
            {
                return $"forces[{index}] ({force.ForceType.ToString().ToLowerInvariant()}) {error}";
            }
        }

        return null;
    }
}

/// <summary>An acceleration towards the centre or the axis, in m/s²; a negative strength pushes away.</summary>
public sealed class AttractionModule : ForceModule
{
    public override EmitterModuleType Type => EmitterModuleType.Attraction;

    public override ParticleForceType ForceType => ParticleForceType.Attraction;
}

/// <summary>An acceleration around the axis, in m/s², counterclockwise seen from the tip of the axis when positive.</summary>
public sealed class VortexModule : ForceModule
{
    public override EmitterModuleType Type => EmitterModuleType.Vortex;

    public override ParticleForceType ForceType => ParticleForceType.Vortex;
}

/// <summary>An acceleration along the axis, the same everywhere, in m/s²; a negative strength pushes the other way (ADR-0548).</summary>
public sealed class DirectionalModule : ForceModule
{
    public override EmitterModuleType Type => EmitterModuleType.Directional;

    public override ParticleForceType ForceType => ParticleForceType.Directional;
}

/// <summary>A rotation of the position around the axis, in degrees per second; the stored velocity does not turn.</summary>
public sealed class OrbitModule : ForceModule
{
    public override EmitterModuleType Type => EmitterModuleType.Orbit;

    public override ParticleForceType ForceType => ParticleForceType.Orbit;
}

/// <summary>A displacement away from the centre or the axis, in m/s; a negative strength brings closer and stops at the centre.</summary>
public sealed class RadialModule : ForceModule
{
    public override EmitterModuleType Type => EmitterModuleType.Radial;

    public override ParticleForceType ForceType => ParticleForceType.Radial;
}
