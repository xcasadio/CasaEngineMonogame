using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Particles;

/// <summary>Writes the <c>.particle</c> effect that <see cref="ParticleEffectAssetJsonSerializer"/> reads (ADR-0527).</summary>
public static class ParticleEffectAssetJsonWriter
{
    public static void Save(ParticleEffectAsset asset, JObject node)
        => Save(asset, node, preserveEditorIds: false);

    internal static void Save(ParticleEffectAsset asset, JObject node, bool preserveEditorIds)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(node);

        node["id"] = asset.Id.ToString();
        node["name"] = asset.Name;
        node["type"] = nameof(ParticleEffectAsset);
        var subEmitterTargets = GetSubEmitterTargets(asset);
        // An effect without a parameter is written in the version it was before parameters existed (ADR-0657).
        ParticleEffectAssetJsonSerializer.WriteVersion(node, GetWrittenVersion(asset));

        // Additive keys (ADR-0351): written only when they differ from their default, so an effect that does not use them
        // is written exactly as before.
        if (asset.Seed != ParticleEffectAsset.DefaultSeed)
        {
            node["seed"] = asset.Seed;
        }

        if (asset.Parameters.Count > 0)
        {
            var parameters = new JArray();
            foreach (ParticleParameter parameter in asset.Parameters)
            {
                parameters.Add(SaveParameter(parameter));
            }
            node["parameters"] = parameters;
        }
        else
        {
            node.Remove("parameters");
        }

        var emittersNode = new JArray();
        for (int emitterIndex = 0; emitterIndex < asset.Emitters.Count; emitterIndex++)
        {
            var emitterNode = new JObject();
            ParticleEmitterDefinition emitter = asset.Emitters[emitterIndex];
            SaveEmitter(emitter, emitterNode);
            if (preserveEditorIds || (subEmitterTargets != null && (emitter.SubEmitters.Count > 0 || subEmitterTargets.Contains(emitter.EmitterId))))
            {
                SaveSubEmitters(emitter, emitterNode);
            }
            emittersNode.Add(emitterNode);
        }

        node["emitters"] = emittersNode;
    }

    // A binding without a parameter is a draft of the editor: it is kept in version 12 too.
    /// <summary>The version a save of this effect writes: an effect without a parameter keeps the one without them.</summary>
    public static int GetWrittenVersion(ParticleEffectAsset asset)
        => asset.Parameters.Count > 0
            || asset.Emitters.Exists(static emitter => emitter.Modules.Exists(static module => module.Bindings.Count > 0))
                ? ParticleEffectAsset.ParameterVersion
                : ParticleEffectAsset.ModuleStackVersion;

    private static JObject SaveParameter(ParticleParameter parameter)
    {
        var node = new JObject
        {
            ["name"] = parameter.Name,
            ["type"] = parameter.Type.ToString().ToLowerInvariant(),
            ["default"] = parameter.Type switch
            {
                ParticleParameterType.Number => parameter.DefaultNumber,
                ParticleParameterType.Vector => SaveVector3(parameter.DefaultVector),
                _ => SaveColor(parameter.DefaultColor),
            },
        };
        if (parameter.Minimum is { } minimum)
        {
            node["min"] = minimum;
        }
        if (parameter.Maximum is { } maximum)
        {
            node["max"] = maximum;
        }

        return node;
    }

    private static void SaveEmitter(ParticleEmitterDefinition emitter, JObject node)
    {
        // A stack the reader would refuse is not written.
        if (emitter.GetStackError() is { } error)
        {
            throw new InvalidOperationException($"Emitter '{emitter.Name}': {error}");
        }

        node["name"] = emitter.Name;
        node["enabled"] = emitter.Enabled;
        node["duration"] = emitter.Duration;
        node["looping"] = emitter.Looping;
        node["start_delay"] = emitter.StartDelay;
        node["max_particles"] = emitter.MaxParticles;
        node["simulation_space"] = emitter.SimulationSpace.ToString();

        var modules = new JArray();
        foreach (EmitterModule module in emitter.Modules)
        {
            modules.Add(SaveModule(module));
        }
        node["modules"] = modules;
    }

    internal static JObject SaveModule(EmitterModule module)
    {
        var node = new JObject { ["type"] = module.Type.Key };
        if (!module.Enabled)
        {
            node["enabled"] = false;
        }

        foreach (EmitterModuleSetting setting in module.Type.Settings)
        {
            object value = setting.GetValue(module);
            if (value != null)
            {
                node[setting.Key] = SaveValue(setting, value);
            }
            else if (!setting.IsOptional)
            {
                throw new InvalidOperationException($"The {setting.Key} setting of a {module.Type.Key} module is missing.");
            }
        }

        if (module.Bindings.Count > 0)
        {
            var bindings = new JObject();
            // In the order of the settings, so that two saves of the same effect give the same bytes.
            foreach (EmitterModuleSetting setting in module.Type.Settings)
            {
                if (module.Bindings.TryGetValue(setting.Key, out ParticleParameterBinding binding))
                {
                    bindings[setting.Key] = new JObject { ["parameter"] = binding.Parameter, ["mode"] = binding.Mode.ToString().ToLowerInvariant() };
                }
            }
            node["bindings"] = bindings;
        }

        return node;
    }

    private static JToken SaveValue(EmitterModuleSetting setting, object value)
    {
        if (setting.Choices is { } choices)
        {
            foreach ((string name, object choice) in choices)
            {
                if (choice.Equals(value))
                {
                    return name;
                }
            }

            throw new InvalidOperationException($"{value} is not a value of the {setting.Key} setting.");
        }

        return value switch
        {
            float number => number,
            int number => number,
            bool flag => flag,
            Guid id => id.ToString(),
            Vector2 vector => SaveVector2(vector),
            Vector3 vector => SaveVector3(vector),
            FloatRange range => SaveFloatRange(range),
            Vector2Range range => SaveVector2Range(range),
            Vector3Range range => SaveVector3Range(range),
            DiscreteFloatRange grid => SaveDiscreteRange(grid),
            FloatCurve { Count: > 0 } curve => SaveFloatCurve(curve),
            FloatCurve => throw new InvalidOperationException($"The {setting.Key} curve has no key."),
            ColorGradient gradient => SaveColorGradient(gradient),
            Color color => SaveColor(color),
            RibbonSmoothing smoothing => new JObject { ["max_segment_length"] = smoothing.MaxSegmentLength, ["max_subdivisions"] = smoothing.MaxSubdivisions },
            List<ParticleBurst> bursts => SaveBursts(bursts),
            _ => throw new InvalidOperationException($"No writer for the {setting.Key} setting of type {value.GetType().Name}."),
        };
    }

    private static JArray SaveBursts(List<ParticleBurst> bursts)
    {
        var node = new JArray();
        foreach (ParticleBurst burst in bursts)
        {
            node.Add(new JObject
            {
                ["time"] = burst.Time,
                ["count_min"] = burst.CountMin,
                ["count_max"] = burst.CountMax,
            });
        }

        return node;
    }

    private static JObject SaveDiscreteRange(DiscreteFloatRange grid)
        => new()
        {
            ["origin"] = grid.Origin,
            ["step"] = grid.Step,
            ["count"] = grid.Count,
        };

    private static HashSet<Guid> GetSubEmitterTargets(ParticleEffectAsset asset)
    {
        HashSet<Guid> targets = null;
        foreach (ParticleEmitterDefinition emitter in asset.Emitters)
        {
            foreach (ParticleSubEmitterRule rule in emitter.SubEmitters)
            {
                (targets ??= new HashSet<Guid>()).Add(rule.TargetEmitterId);
            }
        }
        return targets;
    }

    private static void SaveSubEmitters(ParticleEmitterDefinition emitter, JObject node)
    {
        if (emitter.EmitterId != Guid.Empty)
        {
            node["emitter_id"] = emitter.EmitterId.ToString();
        }
        if (emitter.SubEmitters.Count > 0)
        {
            var rules = new JArray();
            foreach (ParticleSubEmitterRule rule in emitter.SubEmitters)
            {
                rules.Add(new JObject
                {
                    ["event"] = rule.Event.ToString(),
                    ["target_emitter_id"] = rule.TargetEmitterId.ToString(),
                    ["count"] = rule.Count,
                });
            }
            node["subemitters"] = rules;
        }
    }

    private static JObject SaveFloatRange(FloatRange range)
        => new()
        {
            ["min"] = range.Min,
            ["max"] = range.Max,
        };

    private static JObject SaveVector2Range(Vector2Range range)
        => new()
        {
            ["min"] = SaveVector2(range.Min),
            ["max"] = SaveVector2(range.Max),
        };

    private static JObject SaveVector3Range(Vector3Range range)
        => new()
        {
            ["min"] = SaveVector3(range.Min),
            ["max"] = SaveVector3(range.Max),
        };

    internal static JObject SaveFloatCurve(FloatCurve curve)
    {
        var node = new JObject();
        var keysNode = new JArray();
        for (int keyIndex = 0; keyIndex < curve.Keys.Count; keyIndex++)
        {
            FloatCurveKey key = curve.Keys[keyIndex];
            keysNode.Add(new JObject
            {
                ["time"] = key.Time,
                ["value"] = key.Value,
            });
        }

        node["keys"] = keysNode;
        return node;
    }

    internal static JObject SaveColorGradient(ColorGradient gradient)
    {
        var node = new JObject();
        var colorKeysNode = new JArray();
        for (int keyIndex = 0; keyIndex < gradient.ColorKeys.Count; keyIndex++)
        {
            ColorGradientKey key = gradient.ColorKeys[keyIndex];
            var keyNode = new JObject
            {
                ["time"] = key.Time,
                ["color"] = SaveColor(key.Color),
            };

            // ADR-0397: written only when it differs from 1, so a gradient without intensity is written exactly as before.
            if (key.Intensity != 1.0f)
            {
                keyNode["intensity"] = key.Intensity;
            }

            colorKeysNode.Add(keyNode);
        }

        var alphaKeysNode = new JArray();
        for (int keyIndex = 0; keyIndex < gradient.AlphaKeys.Count; keyIndex++)
        {
            AlphaGradientKey key = gradient.AlphaKeys[keyIndex];
            alphaKeysNode.Add(new JObject
            {
                ["time"] = key.Time,
                ["alpha"] = key.Alpha,
            });
        }

        node["color_keys"] = colorKeysNode;
        node["alpha_keys"] = alphaKeysNode;
        return node;
    }

    private static JObject SaveVector2(Vector2 value)
        => new()
        {
            ["x"] = value.X,
            ["y"] = value.Y,
        };

    private static JObject SaveVector3(Vector3 value)
        => new()
        {
            ["x"] = value.X,
            ["y"] = value.Y,
            ["z"] = value.Z,
        };

    private static JObject SaveColor(Color color)
        => new()
        {
            ["r"] = color.R,
            ["g"] = color.G,
            ["b"] = color.B,
            ["a"] = color.A,
        };
}
