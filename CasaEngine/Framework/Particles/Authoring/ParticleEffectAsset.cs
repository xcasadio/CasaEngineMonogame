using CasaEngine.Framework.Common;
using CasaEngine.Framework.Particles.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>
/// Serializable authoring asset describing a complete particle effect.
/// </summary>
public sealed class ParticleEffectAsset : ObjectBase
{
    public const int CurrentVersion = ParameterVersion;

    /// <summary>The version that adds the parameters of an effect and their bindings (ADR-0657). Written only for an effect that has one.</summary>
    internal const int ParameterVersion = 12;

    /// <summary>The version that holds the module stack of each emitter (ADR-0656). The editor writes it for an effect without parameters.</summary>
    internal const int ModuleStackVersion = 11;
    internal const int LegacyWriteVersion = 2;

    /// <summary>The version that adds the intensity of the colour keys of a gradient (ADR-0397).</summary>
    internal const int HdrColorVersion = 7;

    /// <summary>The version that adds the subtractive blend (ADR-0438).</summary>
    internal const int MotionModulesVersion = 8;

    /// <summary>The version that adds the directional force (ADR-0548).</summary>
    internal const int DirectionalForceVersion = 10;

    /// <summary>The seed of an effect that does not set one: the seed every instance used before the asset had a field for it.</summary>
    public const uint DefaultSeed = 1u;

    public ParticleEffectAsset()
    {
        Name = $"Particle Effect {Id}";
    }

    public int Version { get; set; } = CurrentVersion;

    /// <summary>
    /// The seed of the random numbers of a playing instance of this effect (each emitter derives its own from it and from
    /// its index). The same seed gives the same particles. Zero is read as <see cref="DefaultSeed"/> by the runtime.
    /// </summary>
    public uint Seed { get; set; } = DefaultSeed;

    public List<ParticleEmitterDefinition> Emitters { get; } = new();

    /// <summary>The values this effect declares by name (ADR-0657).</summary>
    public List<ParticleParameter> Parameters { get; } = new();

    /// <summary>The parameter of that name, or null.</summary>
    public ParticleParameter FindParameter(string name)
    {
        for (int index = 0; index < Parameters.Count; index++)
        {
            if (string.Equals(Parameters[index].Name, name, StringComparison.Ordinal))
            {
                return Parameters[index];
            }
        }

        return null;
    }

    public override void Load(JObject element) => Load(element, allowIncompleteConfiguration: false);

    internal void Load(JObject element, bool allowIncompleteConfiguration)
    {
        base.Load(element);
        ParticleEffectAssetJsonSerializer.Load(this, element, allowIncompleteConfiguration);
    }

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();

        if (Version <= 0)
        {
            errors.Add("Particle effect version must be greater than zero.");
        }

        if (Emitters.Count == 0)
        {
            errors.Add($"Particle effect '{Name}' must contain at least one emitter.");
        }

        for (int emitterIndex = 0; emitterIndex < Emitters.Count; emitterIndex++)
        {
            ParticleEmitterDefinition emitter = Emitters[emitterIndex];
            if (emitter == null)
            {
                errors.Add($"Particle effect '{Name}' has a null emitter at index {emitterIndex}.");
                continue;
            }

            emitter.Validate(errors, emitterIndex);
        }

        if (GetParameterError() is { } parameterError)
        {
            errors.Add(parameterError);
        }

        if (ResolveSubEmitters(out _, out _) is { } subEmitterError)
        {
            errors.Add(subEmitterError);
        }

        return errors.Count == 0 ? Array.Empty<string>() : errors.ToArray();
    }

    // The first wrong declaration or binding, with its path in the file, or null.
    internal string GetParameterError()
    {
        for (int index = 0; index < Parameters.Count; index++)
        {
            ParticleParameter parameter = Parameters[index];
            if (parameter == null)
            {
                return $"parameters[{index}]: expected a parameter.";
            }

            if (parameter.GetDeclarationError() is { } error)
            {
                return $"parameters[{index}].{error}";
            }

            if (FindParameter(parameter.Name) != parameter)
            {
                return $"parameters[{index}].name: '{parameter.Name}' is declared twice.";
            }
        }

        for (int emitterIndex = 0; emitterIndex < Emitters.Count; emitterIndex++)
        {
            List<EmitterModule> modules = Emitters[emitterIndex]?.Modules;
            for (int moduleIndex = 0; moduleIndex < modules?.Count; moduleIndex++)
            {
                if (GetBindingError(modules[moduleIndex]) is { } error)
                {
                    return $"emitters[{emitterIndex}].modules[{moduleIndex}].bindings.{error}";
                }
            }
        }

        return null;
    }

    private string GetBindingError(EmitterModule module)
    {
        foreach ((string key, ParticleParameterBinding binding) in module.Bindings)
        {
            EmitterModuleSetting setting = null;
            foreach (EmitterModuleSetting candidate in module.Type.Settings)
            {
                if (candidate.Key == key)
                {
                    setting = candidate;
                    break;
                }
            }

            if (setting == null)
            {
                return $"{key}: is not a setting of a {module.Type.Key} module.";
            }

            if (!setting.IsBindable)
            {
                return $"{key}: this setting cannot be bound to a parameter.";
            }

            if (FindParameter(binding.Parameter) is not { } parameter)
            {
                return $"{key}.parameter: the effect declares no parameter '{binding.Parameter}'.";
            }

            if (!setting.Accepts(parameter.Type, binding.Mode))
            {
                return $"{key}: a {parameter.Type.ToString().ToLowerInvariant()} parameter cannot {binding.Mode.ToString().ToLowerInvariant()} this setting.";
            }
        }

        return null;
    }

    internal string ResolveSubEmitters(out ResolvedParticleSubEmitter[][] routes, out bool[] targets)
    {
        routes = null;
        targets = null;
        if (!Emitters.Exists(static emitter => emitter?.SubEmitters.Count > 0))
        {
            return null;
        }

        var indicesById = new Dictionary<Guid, int>();
        for (int index = 0; index < Emitters.Count; index++)
        {
            if (Emitters[index] is { } emitter && emitter.EmitterId != Guid.Empty
                && !indicesById.TryAdd(emitter.EmitterId, index))
            {
                return $"emitters[{index}].emitter_id: duplicate emitter identifier '{emitter.EmitterId}'.";
            }
        }

        routes = new ResolvedParticleSubEmitter[Emitters.Count][];
        targets = new bool[Emitters.Count];
        for (int sourceIndex = 0; sourceIndex < Emitters.Count; sourceIndex++)
        {
            if (Emitters[sourceIndex] is not { } source || source.SubEmitters.Count == 0)
            {
                continue;
            }
            if (source.EmitterId == Guid.Empty)
            {
                return $"emitters[{sourceIndex}].emitter_id: a sub-emitter source requires a non-empty identifier.";
            }

            var sourceRoutes = new ResolvedParticleSubEmitter[source.SubEmitters.Count];
            for (int ruleIndex = 0; ruleIndex < sourceRoutes.Length; ruleIndex++)
            {
                ParticleSubEmitterRule rule = source.SubEmitters[ruleIndex];
                string path = $"emitters[{sourceIndex}].subemitters[{ruleIndex}]";
                if (rule.Event is not (ParticleEventKind.Birth or ParticleEventKind.Contact or ParticleEventKind.Death))
                {
                    return $"{path}.event: expected Birth, Contact or Death.";
                }
                if (rule.Count <= 0)
                {
                    return $"{path}.count: expected a positive number of children.";
                }
                if (!indicesById.TryGetValue(rule.TargetEmitterId, out int targetIndex))
                {
                    return $"{path}.target_emitter_id: unknown emitter identifier '{rule.TargetEmitterId}'.";
                }
                if (targetIndex == sourceIndex)
                {
                    return $"{path}.target_emitter_id: an emitter cannot target itself.";
                }
                ParticleEmitterDefinition target = Emitters[targetIndex];
                if (target.SubEmitters.Count != 0)
                {
                    return $"{path}.target_emitter_id: a target cannot also be a sub-emitter source.";
                }
                if (target.SimulationSpace != ParticleSimulationSpace.World)
                {
                    return $"{path}.target_emitter_id: a target requires World simulation space.";
                }

                targets[targetIndex] = true;
                sourceRoutes[ruleIndex] = new ResolvedParticleSubEmitter(rule.Event, targetIndex, rule.Count);
            }
            routes[sourceIndex] = sourceRoutes;
        }
        return null;
    }
}