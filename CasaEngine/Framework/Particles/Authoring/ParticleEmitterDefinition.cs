using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>
/// Serializable authoring definition for a particle emitter inside an effect.
/// </summary>
public sealed class ParticleEmitterDefinition
{
    public string Name { get; set; } = "Emitter";

    /// <summary>Stable identifier for emitters participating in sub-emission; independent of name and list order.</summary>
    public Guid EmitterId { get; set; }

    /// <summary>Rules are dispatched in declaration order. Referenced targets cannot have rules of their own.</summary>
    public List<ParticleSubEmitterRule> SubEmitters { get; } = new();

    public bool Enabled { get; set; } = true;

    public float Duration { get; set; } = 5.0f;

    public bool Looping { get; set; } = true;

    public float StartDelay { get; set; }

    public int MaxParticles { get; set; } = 1000;

    public ParticleEmissionModule Emission { get; set; } = new();

    public ParticleShapeModule Shape { get; set; } = new();

    public ParticleInitialModule Initial { get; set; } = new();

    /// <summary>The chance, drawn when a particle is born, that it is mirrored (default: never).</summary>
    public ParticleFlipModule Flip { get; set; } = new();

    public ParticleSimulationModule Simulation { get; set; } = new();

    /// <summary>Optional point collision against a world Y plane. Null disables collision.</summary>
    public ParticleGroundCollisionModule Collision { get; set; }

    public ParticleRendererModule Renderer { get; set; } = new();

    /// <summary>The ribbon behind each particle (ADR-0409). Null, the default, draws none.</summary>
    public ParticleTrailModule Trail { get; set; }

    internal void Validate(List<string> errors, int emitterIndex)
    {
        string label = string.IsNullOrWhiteSpace(Name)
            ? $"Emitter[{emitterIndex}]"
            : $"Emitter '{Name}'";

        if (!IsFinite(Duration) || Duration <= 0.0f)
        {
            errors.Add($"{label} duration must be greater than zero.");
        }

        if (!IsFinite(StartDelay) || StartDelay < 0.0f)
        {
            errors.Add($"{label} start delay must be finite and non-negative.");
        }

        if (MaxParticles <= 0)
        {
            errors.Add($"{label} max particles must be greater than zero.");
        }

        if (Emission == null)
        {
            errors.Add($"{label} emission module is missing.");
        }
        else
        {
            Emission.Validate(errors, label);
        }

        if (Shape == null)
        {
            errors.Add($"{label} shape module is missing.");
        }
        else
        {
            Shape.Validate(errors, label);
        }

        if (Initial == null)
        {
            errors.Add($"{label} initial module is missing.");
        }

        if (Flip == null)
        {
            errors.Add($"{label} flip module is missing.");
        }
        else
        {
            Flip.Validate(errors, label);
        }

        if (Simulation == null)
        {
            errors.Add($"{label} simulation module is missing.");
        }
        else
        {
            Simulation.Validate(errors, label);
        }

        if (GetCollisionConfigurationError() is { } collisionError)
        {
            errors.Add($"{label} collision: {collisionError}");
        }

        if (Renderer == null)
        {
            errors.Add($"{label} renderer module is missing.");
        }
        else
        {
            Renderer.Validate(errors, label);
            if (GetRenderConfigurationError() is { } renderError)
            {
                errors.Add($"{label}: {renderError}");
            }
        }

        if (Trail?.GetConfigurationError(MaxParticles) is { } trailError)
        {
            errors.Add($"{label} trail.{trailError}");
        }
    }

    internal string GetCollisionConfigurationError()
    {
        if (Collision is not { } collision)
        {
            return null;
        }
        if (Simulation?.SimulationSpace != ParticleSimulationSpace.World)
        {
            return "ground collision requires World simulation space.";
        }
        if (!float.IsFinite(collision.GroundHeight))
        {
            return "ground_height must be finite.";
        }
        if (!(collision.Restitution >= 0f && collision.Restitution <= 1f))
        {
            return "restitution must be in [0, 1].";
        }
        if (!(collision.TangentialRetention >= 0f && collision.TangentialRetention <= 1f))
        {
            return "tangential_retention must be in [0, 1].";
        }
        if (!(collision.AngularRetention >= 0f && collision.AngularRetention <= 1f))
        {
            return "angular_retention must be in [0, 1].";
        }
        if (collision.ContactLimit < 0)
        {
            return "contact_limit must be zero or positive.";
        }
        if (collision.RestSpeed is { } restSpeed && (!float.IsFinite(restSpeed) || restSpeed < 0f))
        {
            return "rest_speed must be finite and non-negative.";
        }

        var curve = Simulation.VelocityOverLifetime;
        if (curve == null)
        {
            return "velocity_over_lifetime must be present for ground collision.";
        }
        for (int index = 0; index < curve.Count; index++)
        {
            if (curve.Keys[index].Value < 0f)
            {
                return "velocity_over_lifetime cannot have negative values with ground collision.";
            }
        }

        return null;
    }

    /// <summary>What the render mode of the emitter does not accept, or null.</summary>
    internal string GetRenderConfigurationError()
        => GetMeshConfigurationError() ?? Renderer.GetStretchConfigurationError();

    internal string GetMeshConfigurationError()
    {
        if (Renderer.RenderMode != ParticleRenderMode.Mesh)
        {
            return Renderer.ModelAssetId == Guid.Empty ? GetMeshRotationConfigurationError() : "a model asset requires Mesh render mode.";
        }

        if (Renderer.ModelAssetId == Guid.Empty)
        {
            return "Mesh rendering requires a static model asset.";
        }
        if (Renderer.BillboardPivot != Vector2.Zero)
        {
            return "Mesh rendering does not support a nonzero billboard_pivot.";
        }
        if (Renderer.TextureFilter != ParticleTextureFilter.Linear)
        {
            return "Mesh rendering does not support texture_filter; the filter comes from the material of the model.";
        }
        if (Renderer.TextureAssetId != Guid.Empty || Flip is { IsDefault: false }
            || Renderer.Flipbook is { IsDefault: false })
        {
            return "Mesh rendering does not support quad textures, flipbooks or mirroring; textures come from the model.";
        }
        if (Renderer.BlendMode is not (ParticleBlendMode.Alpha or ParticleBlendMode.Additive or ParticleBlendMode.Subtractive)
            || !Renderer.DepthTest || Renderer.DepthWrite)
        {
            return "Mesh rendering requires Alpha, Additive or Subtractive blending and read-only depth.";
        }

        return GetMeshRotationConfigurationError();
    }

    /// <summary>The key of the first rotation setting of a mesh particle (ADR-0408) that is not at its default, or null.</summary>
    internal string FirstMeshRotationKey
        => Initial is { MeshRotationDegrees.IsZero: false } ? "mesh_rotation_degrees"
            : Initial is { MeshAngularVelocity.IsZero: false } ? "mesh_angular_velocity"
            : Simulation != null && Simulation.MeshAngularDamping != 0f ? "mesh_angular_damping"
            : Simulation is { MeshAngularVelocityOverLifetime: not { IsOne: true } } ? "mesh_angular_velocity_over_lifetime"
            : Collision != null && Collision.AngularRetention != 1f ? "angular_retention"
            : Renderer != null && Renderer.MeshAlignment != ParticleMeshAlignment.Emitter ? "mesh_alignment"
            : null;

    internal string GetMeshRotationConfigurationError()
    {
        if (FirstMeshRotationKey is not { } key)
        {
            return null;
        }
        if (Renderer.RenderMode != ParticleRenderMode.Mesh)
        {
            return $"{key} requires Mesh render mode.";
        }
        if (!float.IsFinite(Simulation.MeshAngularDamping) || Simulation.MeshAngularDamping < 0f)
        {
            return "mesh_angular_damping must be finite and non-negative.";
        }
        if (Simulation.MeshAngularVelocityOverLifetime == null)
        {
            return "mesh_angular_velocity_over_lifetime is missing.";
        }

        return Enum.IsDefined(Renderer.MeshAlignment) ? null : "mesh_alignment must be emitter, velocity or camera_plane.";
    }

    /// <summary>Puts every rotation setting of a mesh particle (ADR-0408) back to its default, for an emitter that leaves Mesh mode.</summary>
    public void ClearMeshRotation()
    {
        Initial.MeshRotationDegrees = default;
        Initial.MeshAngularVelocity = default;
        Simulation.MeshAngularDamping = 0f;
        Simulation.MeshAngularVelocityOverLifetime = FloatCurve.Constant(1f);
        Renderer.MeshAlignment = ParticleMeshAlignment.Emitter;
        if (Collision is { } collision)
        {
            collision.AngularRetention = 1f;
        }
    }

    private static bool IsFinite(float value)
        => !float.IsNaN(value) && !float.IsInfinity(value);
}

public enum ParticleEventKind
{
    Birth,
    Contact,
    Death,
}

/// <summary>Emit <see cref="Count"/> particles at the event position in the dedicated target emitter.</summary>
public readonly record struct ParticleSubEmitterRule(ParticleEventKind Event, Guid TargetEmitterId, int Count);

internal readonly record struct ResolvedParticleSubEmitter(ParticleEventKind Event, int TargetIndex, int Count);

/// <summary>Collision settings for the horizontal plane <c>Y = GroundHeight</c> in World simulation space.</summary>
public sealed class ParticleGroundCollisionModule
{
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
/// Authoring data for continuous and burst emission.
/// </summary>
public sealed class ParticleEmissionModule
{
    public float RateOverTime { get; set; } = 10.0f;

    public List<ParticleBurst> Bursts { get; } = new();

    internal void Validate(List<string> errors, string label)
    {
        if (!IsFinite(RateOverTime) || RateOverTime < 0.0f)
        {
            errors.Add($"{label} rate over time must be finite and non-negative.");
        }

        for (int burstIndex = 0; burstIndex < Bursts.Count; burstIndex++)
        {
            ParticleBurst burst = Bursts[burstIndex];
            if (burst == null)
            {
                errors.Add($"{label} burst {burstIndex} is null.");
                continue;
            }

            if (!IsFinite(burst.Time) || burst.Time < 0.0f)
            {
                errors.Add($"{label} burst {burstIndex} time must be finite and non-negative.");
            }

            if (burst.CountMin < 0 || burst.CountMax < 0)
            {
                errors.Add($"{label} burst {burstIndex} counts must be non-negative.");
            }
        }
    }

    private static bool IsFinite(float value)
        => !float.IsNaN(value) && !float.IsInfinity(value);
}

/// <summary>
/// Authoring data for emitter shape sampling.
/// </summary>
public sealed class ParticleShapeModule
{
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

    internal void Validate(List<string> errors, string label)
    {
        if (!IsFinite(ArcDegrees) || ArcDegrees <= 0.0f || ArcDegrees > 360.0f)
        {
            errors.Add($"{label} shape arc must be greater than 0 and at most 360 degrees.");
        }

        if (!IsFinite(RotationDegrees.X) || !IsFinite(RotationDegrees.Y) || !IsFinite(RotationDegrees.Z))
        {
            errors.Add($"{label} shape rotation must be finite.");
        }

        if (!IsFinite(Size.X) || !IsFinite(Size.Y) || !IsFinite(Size.Z)
            || Size.X < 0.0f || Size.Y < 0.0f || Size.Z < 0.0f)
        {
            errors.Add($"{label} shape size must be finite and non-negative.");
        }

        if (!IsFinite(Radius) || Radius < 0.0f)
        {
            errors.Add($"{label} shape radius must be finite and non-negative.");
        }

        if (!IsFinite(AngleDegrees) || AngleDegrees < 0.0f || AngleDegrees > 180.0f)
        {
            errors.Add($"{label} shape angle must be between 0 and 180 degrees.");
        }
    }

    private static bool IsFinite(float value)
        => !float.IsNaN(value) && !float.IsInfinity(value);
}

/// <summary>
/// Authoring data for initial particle attributes.
/// </summary>
public sealed class ParticleInitialModule
{
    public FloatRange Lifetime { get; set; } = new(1.0f, 2.0f);

    public FloatRange Speed { get; set; } = new(1.0f, 3.0f);

    public FloatRange Rotation { get; set; } = new(0.0f, 360.0f);

    public FloatRange AngularVelocity { get; set; } = new(-90.0f, 90.0f);

    public Vector2Range Size { get; set; } = Vector2Range.Constant(Vector2.One);

    /// <summary>
    /// A velocity drawn per axis, in the axes of the emitter, and added to the start velocity (<c>direction * speed</c>); in
    /// <see cref="ParticleSimulationSpace.World"/> space it is turned by the rotation of the entity, without its scale. The zero
    /// range (default) draws nothing and adds nothing.
    /// </summary>
    public Vector3Range VelocityAdd { get; set; }

    /// <summary>Optional local mesh yaw in degrees, sampled at birth independently of billboard rotation.</summary>
    public DiscreteFloatRange MeshYawDegrees { get; set; }

    /// <summary>
    /// The start rotation of a mesh particle, in degrees drawn per axis (ADR-0408), added after <see cref="MeshYawDegrees"/> in the
    /// axes of <see cref="ParticleRendererModule.MeshAlignment"/>: Z, then X, then Y, as the rotation of a mesh effect element.
    /// </summary>
    public Vector3Range MeshRotationDegrees { get; set; }

    /// <summary>
    /// The angular velocity of a mesh particle, in degrees per second drawn per axis (ADR-0408): one vector in the axes of
    /// <see cref="ParticleRendererModule.MeshAlignment"/>, whose direction is the axis of the turn and whose length is its rate.
    /// </summary>
    public Vector3Range MeshAngularVelocity { get; set; }

    /// <summary>When set, replaces the continuous velocity addition on the X axis, in world units per second.</summary>
    public DiscreteFloatRange VelocityAddXGrid { get; set; }

    /// <summary>When set, replaces the continuous velocity addition on the Y axis, in world units per second.</summary>
    public DiscreteFloatRange VelocityAddYGrid { get; set; }

    /// <summary>When set, replaces the continuous velocity addition on the Z axis, in world units per second.</summary>
    public DiscreteFloatRange VelocityAddZGrid { get; set; }

    internal bool HasVelocityAddGrid => VelocityAddXGrid != null || VelocityAddYGrid != null || VelocityAddZGrid != null;

    /// <summary>
    /// True draws the start size once, <c>t</c> in [0, 1[, and uses <c>lerp(min, max, t)</c> on both axes of <see cref="Size"/>, so
    /// a range whose two axes are proportional gives quads of one shape (a square range gives squares). False (default) draws
    /// each axis on its own.
    /// </summary>
    public bool UniformSize { get; set; }

    public ColorGradient StartColor { get; set; } = ColorGradient.White;
}

/// <summary>
/// Authoring data for the random mirroring of particles. Each particle draws, once, when it is born, whether it is mirrored
/// horizontally and whether it is mirrored vertically. A probability of 0 never mirrors (and draws no random number, so
/// an effect without this module keeps its particles), 1 always mirrors.
/// </summary>
public sealed class ParticleFlipModule
{
    /// <summary>The chance, between 0 and 1, that a particle is mirrored along X.</summary>
    public float XProbability { get; set; }

    /// <summary>The chance, between 0 and 1, that a particle is mirrored along Y.</summary>
    public float YProbability { get; set; }

    /// <summary>True when neither axis can be mirrored.</summary>
    public bool IsDefault => XProbability <= 0.0f && YProbability <= 0.0f;

    internal void Validate(List<string> errors, string label)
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

/// <summary>
/// Authoring data for particle integration over lifetime.
/// </summary>
public sealed class ParticleSimulationModule
{
    public ParticleSimulationSpace SimulationSpace { get; set; } = ParticleSimulationSpace.Local;

    public Vector3 Gravity { get; set; } = new(0.0f, -9.81f, 0.0f);

    public float GravityScale { get; set; }

    public float Drag { get; set; }

    /// <summary>
    /// An exponential damping per axis, in 1/s, in the axes of the simulation (default zero): after a particle has moved, its velocity
    /// is multiplied by <c>exp(-k * dt)</c> on each axis. At a step clock of <c>c</c> steps per second, that is the exact factor
    /// <c>exp(-k / c)</c> per step. <see cref="Drag"/> is unchanged: it is applied before the move, on the three axes together.
    /// </summary>
    public Vector3 Damping { get; set; }

    /// <summary>
    /// The forces of the emitter, applied in the order of the list (ADR-0439): attractions and vortices accelerate a particle like
    /// the gravity does, orbits and radials then move it without changing its velocity. Read when the runtime is built.
    /// </summary>
    public List<ParticleForce> Forces { get; } = new();

    public FloatCurve SizeOverLifetime { get; set; } = FloatCurve.Constant(1.0f);

    public FloatCurve AlphaOverLifetime { get; set; } = FloatCurve.Constant(1.0f);

    public FloatCurve VelocityOverLifetime { get; set; } = FloatCurve.Constant(1.0f);

    public ColorGradient ColorOverLifetime { get; set; } = ColorGradient.White;

    /// <summary>An exponential damping of the angular velocity of a mesh particle, in 1/s (ADR-0408): <c>exp(-k * dt)</c> after each turn.</summary>
    public float MeshAngularDamping { get; set; }

    /// <summary>Multiplies the angular velocity of a mesh particle over its life (ADR-0408).</summary>
    public FloatCurve MeshAngularVelocityOverLifetime { get; set; } = FloatCurve.Constant(1.0f);

    internal void Validate(List<string> errors, string label)
    {
        if (!IsFinite(Gravity.X) || !IsFinite(Gravity.Y) || !IsFinite(Gravity.Z))
        {
            errors.Add($"{label} gravity must be finite.");
        }

        if (!IsFinite(GravityScale))
        {
            errors.Add($"{label} gravity scale must be finite.");
        }

        if (!IsFinite(Drag) || Drag < 0.0f)
        {
            errors.Add($"{label} drag must be finite and non-negative.");
        }

        if (!IsFinite(Damping.X) || !IsFinite(Damping.Y) || !IsFinite(Damping.Z)
            || Damping.X < 0.0f || Damping.Y < 0.0f || Damping.Z < 0.0f)
        {
            errors.Add($"{label} damping must be finite and non-negative on every axis.");
        }

        if (ParticleForce.GetConfigurationError(Forces) is { } forceError)
        {
            errors.Add($"{label} {forceError}");
        }

        if (SizeOverLifetime == null)
        {
            errors.Add($"{label} size over lifetime curve is missing.");
        }

        if (AlphaOverLifetime == null)
        {
            errors.Add($"{label} alpha over lifetime curve is missing.");
        }

        if (VelocityOverLifetime == null)
        {
            errors.Add($"{label} velocity over lifetime curve is missing.");
        }

        if (ColorOverLifetime == null)
        {
            errors.Add($"{label} color over lifetime gradient is missing.");
        }
    }

    private static bool IsFinite(float value)
        => !float.IsNaN(value) && !float.IsInfinity(value);
}

/// <summary>
/// Authoring data for particle rendering.
/// </summary>
public sealed class ParticleRendererModule
{
    public ParticleRenderMode RenderMode { get; set; } = ParticleRenderMode.Billboard;

    /// <summary>The shared static model used by <see cref="ParticleRenderMode.Mesh"/>.</summary>
    public Guid ModelAssetId { get; set; }

    /// <summary>What a mesh particle is oriented by, before its own rotation (ADR-0408).</summary>
    public ParticleMeshAlignment MeshAlignment { get; set; }

    public Guid TextureAssetId { get; set; } = Guid.Empty;

    public ParticleFlipbookModule Flipbook { get; set; } = new();

    /// <summary>How the texture is read when a quad is drawn larger or smaller than it (default <see cref="ParticleTextureFilter.Linear"/>).</summary>
    public ParticleTextureFilter TextureFilter { get; set; }

    public ParticleBlendMode BlendMode { get; set; } = ParticleBlendMode.Alpha;

    public ParticleSortMode SortMode { get; set; } = ParticleSortMode.None;

    public bool DepthTest { get; set; } = true;

    public bool DepthWrite { get; set; }

    public int RenderQueue { get; set; } = 3000;

    public int Layer { get; set; }

    public bool AlwaysVisible { get; set; }

    /// <summary>
    /// How far, in world units, a particle is drawn closer to the eye along the line from the eye to the particle (default 0).
    /// Its place on the screen does not change; it wins the depth test against what is close behind it.
    /// </summary>
    public float CameraOffset { get; set; }

    /// <summary>The anchored point in the unflipped billboard, in signed fractions of its current size from the center.</summary>
    public Vector2 BillboardPivot { get; set; }

    /// <summary>In <see cref="ParticleRenderMode.StretchedBillboard"/>, the length of the quad in multiples of the size Y of its particle (default 1, not negative).</summary>
    public float LengthScale { get; set; } = 1f;

    /// <summary>In <see cref="ParticleRenderMode.StretchedBillboard"/>, the seconds of motion added to the length of the quad: 0.05 adds 0.5 at a speed of 10 (default 0, not negative).</summary>
    public float SpeedScale { get; set; }

    /// <summary>In <see cref="ParticleRenderMode.StretchedBillboard"/>, multiplies the color of the particle at the front of the quad (default white).</summary>
    public Color StretchFrontColor { get; set; } = Color.White;

    /// <summary>In <see cref="ParticleRenderMode.StretchedBillboard"/>, multiplies the color of the particle at the back of the quad (default white).</summary>
    public Color StretchBackColor { get; set; } = Color.White;

    /// <summary>The key of the first setting of a stretched quad (ADR-0409) that is not at its default, or null.</summary>
    internal string FirstStretchKey
        => LengthScale != 1f ? "length_scale"
            : SpeedScale != 0f ? "speed_scale"
            : StretchFrontColor != Color.White ? "stretch_front_color"
            : StretchBackColor != Color.White ? "stretch_back_color"
            : null;

    internal string GetStretchConfigurationError()
    {
        if (FirstStretchKey is not { } key)
        {
            return null;
        }
        if (RenderMode != ParticleRenderMode.StretchedBillboard)
        {
            return $"{key} requires StretchedBillboard render mode.";
        }

        return !(LengthScale >= 0f && float.IsFinite(LengthScale)) ? "length_scale must be finite and non-negative."
            : !(SpeedScale >= 0f && float.IsFinite(SpeedScale)) ? "speed_scale must be finite and non-negative."
            : null;
    }

    /// <summary>Puts every setting of a stretched quad (ADR-0409) back to its default, for an emitter that leaves this mode.</summary>
    public void ClearStretch()
    {
        LengthScale = 1f;
        SpeedScale = 0f;
        StretchFrontColor = Color.White;
        StretchBackColor = Color.White;
    }

    internal void Validate(List<string> errors, string label)
    {
        if (RenderQueue < 0)
        {
            errors.Add($"{label} render queue must be non-negative.");
        }

        if (float.IsNaN(CameraOffset) || float.IsInfinity(CameraOffset))
        {
            errors.Add($"{label} camera offset must be finite.");
        }

        if (!float.IsFinite(BillboardPivot.X) || !float.IsFinite(BillboardPivot.Y))
        {
            errors.Add($"{label} billboard_pivot components must be finite.");
        }

        if (!Enum.IsDefined(TextureFilter))
        {
            errors.Add($"{label} texture filter {(int)TextureFilter} is not a texture filter.");
        }

        if (Flipbook == null)
        {
            errors.Add($"{label} flipbook module is missing.");
        }
        else
        {
            Flipbook.Validate(errors, label);
        }
    }
}

/// <summary>What a particle flipbook plays (ADR-0384).</summary>
public enum ParticleFlipbookAnimation
{
    /// <summary>The cells of the whole sheet, row by row from the top (the default).</summary>
    WholeSheet,

    /// <summary>The cells of one row: <see cref="ParticleFlipbookModule.FrameCount"/> counts the cells of a row.</summary>
    SingleRow,
}

/// <summary>Which row a <see cref="ParticleFlipbookAnimation.SingleRow"/> flipbook plays (ADR-0384).</summary>
public enum ParticleFlipbookRowMode
{
    /// <summary>The row <see cref="ParticleFlipbookModule.Row"/> for every particle (the default).</summary>
    Fixed,

    /// <summary>A row drawn at the birth of each particle, from 0 to <c>Rows - 1</c>.</summary>
    Random,
}

/// <summary>
/// Authoring data for texture-sheet particle animation.
/// </summary>
public sealed class ParticleFlipbookModule
{
    public int Columns { get; set; } = 1;

    public int Rows { get; set; } = 1;

    public int FrameCount { get; set; } = 1;

    public bool RandomStartFrame { get; set; }

    public float FramesPerSecond { get; set; }

    public FloatCurve FrameOverLifetime { get; set; } = FloatCurve.Constant(0.0f);

    /// <summary>The whole sheet (default) or one row (ADR-0384).</summary>
    public ParticleFlipbookAnimation Animation { get; set; }

    /// <summary>In <see cref="ParticleFlipbookAnimation.SingleRow"/>: a fixed row (default) or a row drawn at birth.</summary>
    public ParticleFlipbookRowMode RowMode { get; set; }

    /// <summary>The row of <see cref="ParticleFlipbookRowMode.Fixed"/>, from 0 (top, the default) to <c>Rows - 1</c>.</summary>
    public int Row { get; set; }

    /// <summary>True when the module uses a key of particle version 6: a row animation, a row mode or a row (ADR-0384).</summary>
    internal bool UsesRowKeys => Animation != ParticleFlipbookAnimation.WholeSheet || RowMode != ParticleFlipbookRowMode.Fixed || Row != 0;

    /// <summary>True when the row of each particle is drawn at its birth.</summary>
    internal bool DrawsRandomRow => Animation == ParticleFlipbookAnimation.SingleRow && RowMode == ParticleFlipbookRowMode.Random;

    internal bool IsDefault
    {
        get
        {
            if (Columns != 1 || Rows != 1 || FrameCount != 1 || RandomStartFrame || FramesPerSecond != 0f || UsesRowKeys)
            {
                return false;
            }
            var keys = FrameOverLifetime?.Keys;
            for (int i = 0; keys != null && i < keys.Count; i++)
            {
                if (keys[i].Value != 0f)
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// The frames the flipbook plays: <see cref="FrameCount"/>, at most the cells of the sheet, or of a row in
    /// <see cref="ParticleFlipbookAnimation.SingleRow"/>.
    /// </summary>
    public int EffectiveFrameCount
    {
        get
        {
            int capacity = Animation == ParticleFlipbookAnimation.SingleRow ? Math.Max(1, Columns) : GetAtlasCapacity();
            return Math.Clamp(FrameCount, 1, capacity);
        }
    }

    internal void Validate(List<string> errors, string label)
    {
        if (Columns <= 0)
        {
            errors.Add($"{label} flipbook columns must be greater than zero.");
        }

        if (Rows <= 0)
        {
            errors.Add($"{label} flipbook rows must be greater than zero.");
        }

        int atlasCapacity = GetAtlasCapacity();
        if (FrameCount <= 0 || FrameCount > atlasCapacity)
        {
            errors.Add($"{label} flipbook frame count must be between 1 and atlas capacity.");
        }

        if (float.IsNaN(FramesPerSecond) || float.IsInfinity(FramesPerSecond) || FramesPerSecond < 0.0f)
        {
            errors.Add($"{label} flipbook FPS must be finite and non-negative.");
        }

        if (FrameOverLifetime == null)
        {
            errors.Add($"{label} flipbook frame-over-lifetime curve is missing.");
        }

        if (!Enum.IsDefined(Animation))
        {
            errors.Add($"{label} flipbook animation {(int)Animation} is not an animation.");
        }

        if (!Enum.IsDefined(RowMode))
        {
            errors.Add($"{label} flipbook row mode {(int)RowMode} is not a row mode.");
        }

        if (Animation == ParticleFlipbookAnimation.SingleRow)
        {
            if (Columns > 0 && FrameCount > Columns)
            {
                errors.Add($"{label} flipbook single_row frame count ({FrameCount}) must not exceed the columns ({Columns}).");
            }

            if (RowMode == ParticleFlipbookRowMode.Fixed && (Row < 0 || (Rows > 0 && Row >= Rows)))
            {
                errors.Add($"{label} flipbook row ({Row}) must be from 0 to rows - 1 ({Rows - 1}).");
            }
            else if (RowMode == ParticleFlipbookRowMode.Random && Row != 0)
            {
                errors.Add($"{label} flipbook row is only read with row_mode fixed: a random row is drawn at birth.");
            }
        }
        else if (RowMode != ParticleFlipbookRowMode.Fixed || Row != 0)
        {
            errors.Add($"{label} flipbook row_mode and row need animation single_row.");
        }
    }

    private int GetAtlasCapacity()
    {
        long columns = Math.Max(1, Columns);
        long rows = Math.Max(1, Rows);
        long capacity = columns * rows;
        return capacity > int.MaxValue ? int.MaxValue : (int)capacity;
    }
}