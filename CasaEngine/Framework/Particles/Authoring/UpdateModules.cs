using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>A constant acceleration, in the axes of the simulation. The gravities of a stack add up.</summary>
public sealed class GravityModule : EmitterModule
{
    // The current format and its editor hold an acceleration and a factor; the module is their product until the format of the stack.
    internal Vector3 Vector = new(0.0f, -9.81f, 0.0f);
    internal float Factor = 1.0f;

    public override EmitterModuleType Type => EmitterModuleType.Gravity;

    /// <summary>In m/s².</summary>
    public Vector3 Acceleration
    {
        get => Vector * Factor;
        set
        {
            Vector = value;
            Factor = 1.0f;
        }
    }

    internal override void Validate(List<string> errors, string label)
    {
        if (!float.IsFinite(Vector.X) || !float.IsFinite(Vector.Y) || !float.IsFinite(Vector.Z))
        {
            errors.Add($"{label} gravity must be finite.");
        }

        if (!float.IsFinite(Factor))
        {
            errors.Add($"{label} gravity scale must be finite.");
        }
    }
}

/// <summary>A drag, in 1/s, applied to the velocity before the move, on the three axes together.</summary>
public sealed class DragModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Drag;

    public float Drag { get; set; }

    internal override void Validate(List<string> errors, string label)
    {
        if (!float.IsFinite(Drag) || Drag < 0.0f)
        {
            errors.Add($"{label} drag must be finite and non-negative.");
        }
    }
}

/// <summary>The move of the particles: every emitter has it once.</summary>
public sealed class MoveModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Move;
}

/// <summary>Multiplies the move of a particle over its life, without changing its velocity.</summary>
public sealed class SpeedOverLifeModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.SpeedOverLife;

    public FloatCurve Curve { get; set; } = FloatCurve.Constant(1.0f);

    internal override void Validate(List<string> errors, string label)
    {
        if (Curve == null)
        {
            errors.Add($"{label} velocity over lifetime curve is missing.");
        }
    }
}

/// <summary>Collision with the horizontal plane <c>Y = GroundHeight</c>, in World simulation space.</summary>
public sealed class GroundModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Ground;

    public float GroundHeight { get; set; }

    public float Restitution { get; set; }

    public float TangentialRetention { get; set; } = 1f;

    /// <summary>What a mesh particle keeps of its angular velocity at each contact, in [0, 1] (ADR-0408). At rest it stops turning.</summary>
    public float AngularRetention { get; set; } = 1f;

    /// <summary>The number of contacts that ends the particle, or zero for no limit.</summary>
    public int ContactLimit { get; set; }

    /// <summary>Outgoing normal speed in world m/s at or below which the particle rests; null uses the automatic threshold.</summary>
    public float? RestSpeed { get; set; }

    /// <summary>Optional signed velocity perturbations in world units per second, sampled in X, Y, Z order on nonterminal contacts.</summary>
    public DiscreteFloatRange JitterX { get; set; }
    public DiscreteFloatRange JitterY { get; set; }
    public DiscreteFloatRange JitterZ { get; set; }
}

/// <summary>
/// An exponential damping per axis, in 1/s, in the axes of the simulation: after a particle has moved, its velocity is multiplied
/// by <c>exp(-k * dt)</c> on each axis. At a step clock of <c>c</c> steps per second, that is the exact factor <c>exp(-k / c)</c>
/// per step. A <see cref="DragModule"/> is applied before the move instead.
/// </summary>
public sealed class DampingModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Damping;

    public Vector3 Damping { get; set; }

    internal override void Validate(List<string> errors, string label)
    {
        if (!float.IsFinite(Damping.X) || !float.IsFinite(Damping.Y) || !float.IsFinite(Damping.Z)
            || Damping.X < 0.0f || Damping.Y < 0.0f || Damping.Z < 0.0f)
        {
            errors.Add($"{label} damping must be finite and non-negative on every axis.");
        }
    }
}

/// <summary>Multiplies the size a particle is born with, over its life. The curves of a stack multiply.</summary>
public sealed class SizeOverLifeModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.SizeOverLife;

    public FloatCurve Curve { get; set; } = FloatCurve.Constant(1.0f);

    internal override void Validate(List<string> errors, string label)
    {
        if (Curve == null)
        {
            errors.Add($"{label} size over lifetime curve is missing.");
        }
    }
}

/// <summary>Multiplies the opacity of a particle over its life. The curves of a stack multiply.</summary>
public sealed class AlphaOverLifeModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.AlphaOverLife;

    public FloatCurve Curve { get; set; } = FloatCurve.Constant(1.0f);

    internal override void Validate(List<string> errors, string label)
    {
        if (Curve == null)
        {
            errors.Add($"{label} alpha over lifetime curve is missing.");
        }
    }
}

/// <summary>Multiplies the colour a particle is born with, over its life. The gradients of a stack multiply.</summary>
public sealed class ColorOverLifeModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.ColorOverLife;

    public ColorGradient Gradient { get; set; } = ColorGradient.White;

    internal override void Validate(List<string> errors, string label)
    {
        if (Gradient == null)
        {
            errors.Add($"{label} color over lifetime gradient is missing.");
        }
    }
}

/// <summary>The rotation of the mesh particles (ADR-0408).</summary>
public sealed class MeshRotationModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.MeshRotation;

    /// <summary>Optional local mesh yaw in degrees, sampled at birth independently of billboard rotation.</summary>
    public DiscreteFloatRange YawDegrees { get; set; }

    /// <summary>
    /// The start rotation of a mesh particle, in degrees drawn per axis (ADR-0408), added after <see cref="YawDegrees"/> in the
    /// axes of <see cref="ParticleRendererModule.MeshAlignment"/>: Z, then X, then Y, as the rotation of a mesh effect element.
    /// </summary>
    public Vector3Range RotationDegrees { get; set; }

    /// <summary>
    /// The angular velocity of a mesh particle, in degrees per second drawn per axis (ADR-0408): one vector in the axes of
    /// <see cref="ParticleRendererModule.MeshAlignment"/>, whose direction is the axis of the turn and whose length is its rate.
    /// </summary>
    public Vector3Range AngularVelocity { get; set; }

    /// <summary>An exponential damping of the angular velocity, in 1/s: <c>exp(-k * dt)</c> after each turn.</summary>
    public float AngularDamping { get; set; }

    /// <summary>Multiplies the angular velocity over the life of the particle.</summary>
    public FloatCurve AngularVelocityOverLife { get; set; } = FloatCurve.Constant(1.0f);
}
