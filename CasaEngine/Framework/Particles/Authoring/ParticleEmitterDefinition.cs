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

    public ParticleSimulationSpace SimulationSpace { get; set; } = ParticleSimulationSpace.Local;

    /// <summary>
    /// The modules of the emitter (ADR-0656): so far those of its emission, of the birth of its particles and of their update.
    /// Read when the runtime is built. The groups run in a fixed order; within a group, in the order of the list.
    /// </summary>
    public List<EmitterModule> Modules { get; } = new() { new ParticleModule(), new MoveModule() };

    /// <summary>The first module of type <typeparamref name="T"/>, enabled or not, or null.</summary>
    public T FindModule<T>() where T : EmitterModule
    {
        foreach (EmitterModule module in Modules)
        {
            if (module is T found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The first module of type <typeparamref name="T"/>, added to the stack when there is none.</summary>
    public T GetOrAddModule<T>() where T : EmitterModule, new()
    {
        if (FindModule<T>() is { } found)
        {
            return found;
        }

        var added = new T();
        Modules.Add(added);
        return added;
    }

    /// <summary>The first enabled module of type <typeparamref name="T"/>, or null.</summary>
    internal T FindEnabled<T>() where T : EmitterModule
    {
        foreach (EmitterModule module in Modules)
        {
            if (module is T { Enabled: true } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The enabled modules of type <typeparamref name="T"/>, in the order of the stack.</summary>
    internal T[] GetEnabled<T>() where T : EmitterModule
        => Modules.OfType<T>().Where(static module => module.Enabled).ToArray();

    /// <summary>What the stack itself does not accept, or null.</summary>
    internal string GetStackError()
    {
        var types = new HashSet<EmitterModuleType>();
        for (int index = 0; index < Modules.Count; index++)
        {
            EmitterModule module = Modules[index];
            if (module == null)
            {
                return $"modules[{index}] is missing.";
            }

            if (!types.Add(module.Type) && !module.Type.AllowsMany)
            {
                return $"modules[{index}]: an emitter takes one {module.Type.Key} module.";
            }

            if (module.Type.IsFixed && !module.Enabled)
            {
                return $"modules[{index}]: the {module.Type.Key} module cannot be switched off.";
            }
        }

        if (!types.Contains(EmitterModuleType.Particle))
        {
            return "modules: the particle module is missing.";
        }

        return types.Contains(EmitterModuleType.Move) ? null : "modules: the move module is missing.";
    }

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

        if (GetStackError() is { } stackError)
        {
            errors.Add($"{label} {stackError}");
        }

        foreach (EmitterModule module in Modules)
        {
            module?.Validate(errors, label);
        }

        if (ForceModule.GetConfigurationError(Modules.OfType<ForceModule>().ToList()) is { } forceError)
        {
            errors.Add($"{label} {forceError}");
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
        if (FindEnabled<GroundModule>() is not { } collision)
        {
            return null;
        }
        if (SimulationSpace != ParticleSimulationSpace.World)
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

        foreach (SpeedOverLifeModule speed in GetEnabled<SpeedOverLifeModule>())
        {
            FloatCurve curve = speed.Curve;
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
        if (Renderer.TextureAssetId != Guid.Empty || FindEnabled<FlipModule>() is { IsDefault: false }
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
        => FindEnabled<MeshRotationModule>() is { RotationDegrees.IsZero: false } ? "mesh_rotation_degrees"
            : FindEnabled<MeshRotationModule>() is { AngularVelocity.IsZero: false } ? "mesh_angular_velocity"
            : FindEnabled<MeshRotationModule>() is { } rotation && rotation.AngularDamping != 0f ? "mesh_angular_damping"
            : FindEnabled<MeshRotationModule>() is { AngularVelocityOverLife: not { IsOne: true } } ? "mesh_angular_velocity_over_lifetime"
            : FindEnabled<GroundModule>() is { } ground && ground.AngularRetention != 1f ? "angular_retention"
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
        if (FindEnabled<MeshRotationModule>() is { } rotation)
        {
            if (!float.IsFinite(rotation.AngularDamping) || rotation.AngularDamping < 0f)
            {
                return "mesh_angular_damping must be finite and non-negative.";
            }
            if (rotation.AngularVelocityOverLife == null)
            {
                return "mesh_angular_velocity_over_lifetime is missing.";
            }
        }

        return Enum.IsDefined(Renderer.MeshAlignment) ? null : "mesh_alignment must be emitter, velocity or camera_plane.";
    }

    /// <summary>Puts every rotation setting of a mesh particle (ADR-0408) back to its default, for an emitter that leaves Mesh mode.</summary>
    public void ClearMeshRotation()
    {
        Renderer.MeshAlignment = ParticleMeshAlignment.Emitter;
        foreach (EmitterModule module in Modules)
        {
            if (module is MeshRotationModule rotation)
            {
                rotation.RotationDegrees = default;
                rotation.AngularVelocity = default;
                rotation.AngularDamping = 0f;
                rotation.AngularVelocityOverLife = FloatCurve.Constant(1f);
            }
            else if (module is GroundModule ground)
            {
                ground.AngularRetention = 1f;
            }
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