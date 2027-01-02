using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Particles.Serialization;

// The module stack of version 11 (ADR-0656).
public static partial class ParticleEffectAssetJsonSerializer
{
    // The objects of the versions before the stack, which the stack replaces.
    private static readonly string[] FixedGroupKeys = { "emission", "shape", "initial", "flip", "simulation", "collision", "renderer", "trail" };

    private static void LoadStack(ParticleEmitterDefinition emitter, JObject node, int emitterIndex)
    {
        string path = $"emitters[{emitterIndex}]";
        foreach (string key in FixedGroupKeys)
        {
            if (node[key] != null)
            {
                throw new JsonSerializationException($"{path}.{key}: is not read by particle version {ParticleEffectAsset.ModuleStackVersion}, which holds it in modules.");
            }
        }

        if (node["simulation_space"] is { } space)
        {
            emitter.SimulationSpace = space.GetEnum<ParticleSimulationSpace>();
        }

        if (node["modules"] is not JArray entries)
        {
            throw new JsonSerializationException($"{path}.modules: expected an array of modules.");
        }

        emitter.Modules.Clear();
        for (int index = 0; index < entries.Count; index++)
        {
            emitter.Modules.Add(LoadModule(entries[index], $"{path}.modules[{index}]"));
        }

        // The modules every emitter has are there even when the file does not name them.
        if (emitter.FindModule<ParticleModule>() == null)
        {
            emitter.Modules.Add(new ParticleModule());
        }
        if (emitter.FindModule<MoveModule>() == null)
        {
            emitter.Modules.Add(new MoveModule());
        }
        if (emitter.FindModule<DrawModule>() == null)
        {
            emitter.Modules.Add(new DrawModule());
        }

        if (emitter.GetStackError() is { } error)
        {
            throw new JsonSerializationException($"{path}.{error}");
        }
    }

    private static EmitterModule LoadModule(JToken token, string path)
    {
        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected an object.");
        }

        string key = node["type"] is { Type: JTokenType.String } typeToken ? typeToken.Value<string>() : null;
        EmitterModuleType type = null;
        foreach (EmitterModuleType candidate in EmitterModuleType.All)
        {
            if (candidate.Key == key)
            {
                type = candidate;
                break;
            }
        }

        if (type == null)
        {
            throw new JsonSerializationException($"{path}.type: {node["type"]?.ToString(Formatting.None) ?? "missing"} is not a module type.");
        }

        EmitterModule module = type.Create();
        foreach (JProperty property in node.Properties())
        {
            if (property.Name == "type")
            {
                continue;
            }

            string settingPath = $"{path}.{property.Name}";
            if (property.Name == "enabled")
            {
                module.Enabled = ReadBoolean(property.Value, settingPath);
                continue;
            }

            EmitterModuleSetting setting = null;
            foreach (EmitterModuleSetting candidate in type.Settings)
            {
                if (candidate.Key == property.Name)
                {
                    setting = candidate;
                    break;
                }
            }

            // Ignoring it would remove it from the file at the next save.
            if (setting == null)
            {
                throw new JsonSerializationException($"{settingPath}: is not a setting of a {type.Key} module.");
            }

            setting.SetValue(module, ReadValue(setting, property.Value, settingPath));
        }

        return module;
    }

    private static object ReadValue(EmitterModuleSetting setting, JToken token, string path)
    {
        if (setting.Choices is { } choices)
        {
            if (token is { Type: JTokenType.String })
            {
                string read = token.Value<string>();
                foreach ((string name, object value) in choices)
                {
                    if (name == read)
                    {
                        return value;
                    }
                }
            }

            throw new JsonSerializationException($"{path}: must be {string.Join(", ", choices.Select(static choice => choice.Name))}, but is {token.ToString(Formatting.None)}.");
        }

        Type type = setting.ValueType;
        if (type == typeof(float) || type == typeof(float?))
        {
            return ReadFiniteFloat(token, path);
        }
        if (type == typeof(int))
        {
            return ReadInteger(token, path);
        }
        if (type == typeof(bool))
        {
            return ReadBoolean(token, path);
        }
        if (type == typeof(Guid))
        {
            return token.Type == JTokenType.String && Guid.TryParse(token.Value<string>(), out Guid id)
                ? id
                : throw new JsonSerializationException($"{path}: expected the id of an asset.");
        }
        if (type == typeof(Vector2))
        {
            return ReadFiniteVector2(token, path);
        }
        if (type == typeof(Vector3))
        {
            return ReadFiniteVector3(token, path);
        }
        if (type == typeof(FloatRange))
        {
            return ReadFiniteRange(token, path);
        }
        if (type == typeof(Vector2Range))
        {
            return token is JObject range
                ? new Vector2Range(ReadFiniteVector2(range["min"], $"{path}.min"), ReadFiniteVector2(range["max"], $"{path}.max"))
                : throw new JsonSerializationException($"{path}: expected an object with min and max.");
        }
        if (type == typeof(Vector3Range))
        {
            return ReadFiniteVector3Range(token, path, ParticleEffectAsset.ModuleStackVersion);
        }
        if (type == typeof(DiscreteFloatRange))
        {
            return LoadDiscreteRange(token, path, ParticleEffectAsset.ModuleStackVersion);
        }
        if (type == typeof(FloatCurve))
        {
            return token is JObject { } curve && curve["keys"] is JArray
                ? LoadFloatCurve(curve, null)
                : throw new JsonSerializationException($"{path}: expected an object with keys.");
        }
        if (type == typeof(ColorGradient))
        {
            return token is JObject gradient
                ? LoadColorGradient(gradient, new ColorGradient(), ParticleEffectAsset.ModuleStackVersion, path)
                : throw new JsonSerializationException($"{path}: expected an object with color_keys and alpha_keys.");
        }
        if (type == typeof(Color))
        {
            return ReadColor(token, path);
        }
        if (type == typeof(RibbonSmoothing))
        {
            return LoadRibbonSmoothing(token, path);
        }
        if (type == typeof(List<ParticleBurst>))
        {
            return ReadBursts(token, path);
        }

        throw new InvalidOperationException($"{path}: no reader for a setting of type {type.Name}.");
    }

    private static bool ReadBoolean(JToken token, string path)
        => token.Type == JTokenType.Boolean ? token.Value<bool>() : throw new JsonSerializationException($"{path}: expected true or false.");

    private static Vector2 ReadFiniteVector2(JToken token, string path)
        => token is JObject node
            ? new Vector2(ReadFiniteFloat(node["x"], $"{path}.x"), ReadFiniteFloat(node["y"], $"{path}.y"))
            : throw new JsonSerializationException($"{path}: expected an object with x and y.");

    private static List<ParticleBurst> ReadBursts(JToken token, string path)
    {
        if (token is not JArray entries)
        {
            throw new JsonSerializationException($"{path}: expected an array of bursts.");
        }

        var bursts = new List<ParticleBurst>(entries.Count);
        for (int index = 0; index < entries.Count; index++)
        {
            string burstPath = $"{path}[{index}]";
            if (entries[index] is not JObject node)
            {
                throw new JsonSerializationException($"{burstPath}: expected an object.");
            }

            var burst = new ParticleBurst();
            if (node["time"] is { } time)
            {
                burst.Time = ReadFiniteFloat(time, $"{burstPath}.time");
            }
            burst.CountMin = node["count_min"] is { } min ? ReadInteger(min, $"{burstPath}.count_min") : 1;
            burst.CountMax = node["count_max"] is { } max ? ReadInteger(max, $"{burstPath}.count_max") : 1;
            bursts.Add(burst);
        }

        return bursts;
    }

    // The conversion of an older file lists the modules by section. The forces stay together, in their order: a force of one
    // group and a force of another draw their strengths in the order of the list.
    private static void OrderConvertedStack(List<EmitterModule> modules)
    {
        EmitterModule[] ordered = modules
            .OrderBy(static module => module is ForceModule ? EmitterModuleGroup.Forces : module.Type.Group)
            .ToArray();
        modules.Clear();
        modules.AddRange(ordered);
    }
}
