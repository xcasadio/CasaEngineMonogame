using CasaEngine.Framework.Common;
using CasaEngine.Framework.Particles.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>
/// Serializable authoring asset describing a complete particle effect.
/// </summary>
public sealed class ParticleEffectAsset : ObjectBase
{
    public const int CurrentVersion = ModuleStackVersion;

    /// <summary>The version that holds the module stack of each emitter (ADR-0656). The editor writes this one.</summary>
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

        if (ResolveSubEmitters(out _, out _) is { } subEmitterError)
        {
            errors.Add(subEmitterError);
        }

        return errors.Count == 0 ? Array.Empty<string>() : errors.ToArray();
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