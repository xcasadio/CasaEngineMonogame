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
    /// The modules of the emitter (ADR-0656): its emission, the birth of its particles, their update and their drawing.
    /// Read when the runtime is built. The groups run in a fixed order; within a group, in the order of the list.
    /// </summary>
    public List<EmitterModule> Modules { get; } = new() { new ParticleModule(), new MoveModule(), new DrawModule() };

    // The draw module, which every valid stack holds.
    internal DrawModule Draw => FindModule<DrawModule>();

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

        if (!types.Contains(EmitterModuleType.Draw))
        {
            return "modules: the draw module is missing.";
        }

        if (!types.Contains(EmitterModuleType.Particle))
        {
            return "modules: the particle module is missing.";
        }

        return types.Contains(EmitterModuleType.Move) ? null : "modules: the move module is missing.";
    }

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

        if (Draw != null && GetRenderConfigurationError() is { } renderError)
        {
            errors.Add($"{label}: {renderError}");
        }

        if (FindEnabled<RibbonModule>()?.GetConfigurationError(MaxParticles) is { } ribbonError)
        {
            errors.Add($"{label} trail.{ribbonError}");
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
        => GetMeshConfigurationError() ?? Draw.GetStretchConfigurationError();

    internal string GetMeshConfigurationError()
    {
        if (Draw.RenderMode != ParticleRenderMode.Mesh)
        {
            return Draw.ModelAssetId == Guid.Empty ? GetMeshRotationConfigurationError() : "a model asset requires Mesh render mode.";
        }

        if (Draw.ModelAssetId == Guid.Empty)
        {
            return "Mesh rendering requires a static model asset.";
        }
        if (Draw.BillboardPivot != Vector2.Zero)
        {
            return "Mesh rendering does not support a nonzero billboard_pivot.";
        }
        if (Draw.TextureAssetId != Guid.Empty || FindEnabled<FlipModule>() is { IsDefault: false }
            || FindEnabled<FlipbookModule>() is { IsDefault: false })
        {
            return "Mesh rendering does not support quad textures, flipbooks or mirroring; textures come from the model.";
        }
        if (Draw.BlendMode is not (ParticleBlendMode.Alpha or ParticleBlendMode.Additive or ParticleBlendMode.Subtractive)
            || !Draw.DepthTest || Draw.DepthWrite)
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
            : Draw != null && Draw.MeshAlignment != ParticleMeshAlignment.Emitter ? "mesh_alignment"
            : null;

    internal string GetMeshRotationConfigurationError()
    {
        if (FirstMeshRotationKey is not { } key)
        {
            return null;
        }
        if (Draw.RenderMode != ParticleRenderMode.Mesh)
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

        return Enum.IsDefined(Draw.MeshAlignment) ? null : "mesh_alignment must be emitter, velocity or camera_plane.";
    }

    /// <summary>Puts every rotation setting of a mesh particle (ADR-0408) back to its default, for an emitter that leaves Mesh mode.</summary>
    public void ClearMeshRotation()
    {
        Draw.MeshAlignment = ParticleMeshAlignment.Emitter;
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
