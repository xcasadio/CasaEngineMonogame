using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>
/// Emits particles at a steady rate while the emitter is active. The rates of several modules add. An emitter without a rate
/// module emits nothing on its own.
/// </summary>
public sealed class RateModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Rate;

    /// <summary>Particles per second.</summary>
    public float Rate { get; set; } = 10.0f;

    internal override void Validate(List<string> errors, string label)
    {
        if (!float.IsFinite(Rate) || Rate < 0.0f)
        {
            errors.Add($"{label} rate over time must be finite and non-negative.");
        }
    }
}

/// <summary>Emits particles at given times of a cycle. The bursts of several modules are taken in the order of the stack.</summary>
public sealed class BurstsModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Bursts;

    public List<ParticleBurst> Bursts { get; } = new();

    internal override void Validate(List<string> errors, string label)
    {
        for (int burstIndex = 0; burstIndex < Bursts.Count; burstIndex++)
        {
            ParticleBurst burst = Bursts[burstIndex];
            if (burst == null)
            {
                errors.Add($"{label} burst {burstIndex} is null.");
                continue;
            }

            if (!float.IsFinite(burst.Time) || burst.Time < 0.0f)
            {
                errors.Add($"{label} burst {burstIndex} time must be finite and non-negative.");
            }

            if (burst.CountMin < 0 || burst.CountMax < 0)
            {
                errors.Add($"{label} burst {burstIndex} counts must be non-negative.");
            }
        }
    }
}

/// <summary>
/// Places each particle at its birth and gives it its start direction. Without this module a particle is born at the origin of
/// the emitter and leaves upward, as with a point shape.
/// </summary>
public sealed class ShapeModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Shape;

    public ParticleShapeType ShapeType { get; set; } = ParticleShapeType.Point;

    public Vector3 Size { get; set; } = Vector3.One;

    public float Radius { get; set; } = 1.0f;

    public float AngleDegrees { get; set; } = 25.0f;

    public bool EmitFromShell { get; set; }

    /// <summary>
    /// The arc of a <see cref="ParticleShapeType.Circle"/>, in degrees, in ]0, 360] (default 360, the whole circle): the angle of a
    /// birth is drawn in [0, arc[. Other shapes ignore it.
    /// </summary>
    public float ArcDegrees { get; set; } = 360.0f;

    /// <summary>
    /// The orientation of the shape, in degrees about X (pitch), Y (yaw) and Z (roll), default zero. It turns the position and the
    /// direction of a birth, before the matrix of the entity. Every shape uses it.
    /// </summary>
    public Vector3 RotationDegrees { get; set; }

    /// <summary>
    /// True makes a <see cref="ParticleShapeType.Circle"/> emit along its drawn angle, <c>(cos a, sin a, 0)</c>, even for a
    /// radius of zero; false (default) emits away from the centre, along the position of the birth.
    /// </summary>
    public bool DirectionFromAngle { get; set; }

    internal override void Validate(List<string> errors, string label)
    {
        if (!float.IsFinite(ArcDegrees) || ArcDegrees <= 0.0f || ArcDegrees > 360.0f)
        {
            errors.Add($"{label} shape arc must be greater than 0 and at most 360 degrees.");
        }

        if (!float.IsFinite(RotationDegrees.X) || !float.IsFinite(RotationDegrees.Y) || !float.IsFinite(RotationDegrees.Z))
        {
            errors.Add($"{label} shape rotation must be finite.");
        }

        if (!float.IsFinite(Size.X) || !float.IsFinite(Size.Y) || !float.IsFinite(Size.Z)
            || Size.X < 0.0f || Size.Y < 0.0f || Size.Z < 0.0f)
        {
            errors.Add($"{label} shape size must be finite and non-negative.");
        }

        if (!float.IsFinite(Radius) || Radius < 0.0f)
        {
            errors.Add($"{label} shape radius must be finite and non-negative.");
        }

        if (!float.IsFinite(AngleDegrees) || AngleDegrees < 0.0f || AngleDegrees > 180.0f)
        {
            errors.Add($"{label} shape angle must be between 0 and 180 degrees.");
        }
    }
}

/// <summary>What every particle is born with. Every emitter has this module once.</summary>
public sealed class ParticleModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Particle;

    public FloatRange Lifetime { get; set; } = new(1.0f, 2.0f);

    public FloatRange Speed { get; set; } = new(1.0f, 3.0f);

    public FloatRange Rotation { get; set; } = new(0.0f, 360.0f);

    public FloatRange AngularVelocity { get; set; } = new(-90.0f, 90.0f);

    public Vector2Range Size { get; set; } = Vector2Range.Constant(Vector2.One);

    /// <summary>
    /// True draws the start size once, <c>t</c> in [0, 1[, and uses <c>lerp(min, max, t)</c> on both axes of <see cref="Size"/>, so
    /// a range whose two axes are proportional gives quads of one shape (a square range gives squares). False (default) draws
    /// each axis on its own.
    /// </summary>
    public bool UniformSize { get; set; }

    public ColorGradient StartColor { get; set; } = ColorGradient.White;
}

/// <summary>A velocity added to the start velocity of each particle. Several modules add.</summary>
public sealed class AddVelocityModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.AddVelocity;

    /// <summary>
    /// A velocity drawn per axis, in the axes of the emitter, and added to the start velocity (<c>direction * speed</c>); in
    /// <see cref="ParticleSimulationSpace.World"/> space it is turned by the rotation of the entity, without its scale. The zero
    /// range (default) draws nothing and adds nothing.
    /// </summary>
    public Vector3Range Velocity { get; set; }

    /// <summary>When set, replaces the continuous velocity addition on the X axis, in world units per second.</summary>
    public DiscreteFloatRange XGrid { get; set; }

    /// <summary>When set, replaces the continuous velocity addition on the Y axis, in world units per second.</summary>
    public DiscreteFloatRange YGrid { get; set; }

    /// <summary>When set, replaces the continuous velocity addition on the Z axis, in world units per second.</summary>
    public DiscreteFloatRange ZGrid { get; set; }

    internal bool HasGrid => XGrid != null || YGrid != null || ZGrid != null;
}

/// <summary>
/// The chance that a particle is mirrored. Each particle draws, once, when it is born, whether it is mirrored horizontally and
/// whether it is mirrored vertically. A probability of 0 never mirrors and draws no random number, 1 always mirrors.
/// </summary>
public sealed class FlipModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Flip;

    /// <summary>The chance, between 0 and 1, that a particle is mirrored along X.</summary>
    public float XProbability { get; set; }

    /// <summary>The chance, between 0 and 1, that a particle is mirrored along Y.</summary>
    public float YProbability { get; set; }

    /// <summary>True when neither axis can be mirrored.</summary>
    public bool IsDefault => XProbability <= 0.0f && YProbability <= 0.0f;

    internal override void Validate(List<string> errors, string label)
    {
        if (!IsProbability(XProbability))
        {
            errors.Add($"{label} flip X probability must be between 0 and 1.");
        }

        if (!IsProbability(YProbability))
        {
            errors.Add($"{label} flip Y probability must be between 0 and 1.");
        }
    }

    private static bool IsProbability(float value)
        => !float.IsNaN(value) && value >= 0.0f && value <= 1.0f;
}
