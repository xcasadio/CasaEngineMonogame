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

    private static readonly string[] EffectKeys = { "id", "name", "type", "version", "schema_version", "seed", "parameters", "emitters" };

    private static readonly string[] EmitterKeys =
        { "name", "enabled", "duration", "looping", "start_delay", "max_particles", "simulation_space", "modules", "emitter_id", "subemitters" };

    // A key the reader ignores would be gone from the file at the next save.
    private static void RefuseOtherEffectKeys(JObject node)
    {
        foreach (JProperty property in node.Properties())
        {
            if (Array.IndexOf(EffectKeys, property.Name) < 0)
            {
                throw new JsonSerializationException($"{property.Name}: is not a key of a particle effect.");
            }
        }
    }

    private static void LoadStack(ParticleEmitterDefinition emitter, JObject node, int version, int emitterIndex)
    {
        string path = $"emitters[{emitterIndex}]";
        foreach (string key in FixedGroupKeys)
        {
            if (node[key] != null)
            {
                throw new JsonSerializationException($"{path}.{key}: is not read by particle version {ParticleEffectAsset.ModuleStackVersion}, which holds it in modules.");
            }
        }

        foreach (JProperty property in node.Properties())
        {
            if (Array.IndexOf(EmitterKeys, property.Name) < 0)
            {
                throw new JsonSerializationException($"{path}.{property.Name}: is not a key of an emitter.");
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
            emitter.Modules.Add(LoadModule(entries[index], version, $"{path}.modules[{index}]"));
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

    // The paths name the module of the file by its index, switched-off modules counted.
    private static void RefuseStackConfiguration(ParticleEmitterDefinition emitter, int emitterIndex)
    {
        string PathOf(EmitterModule module) => $"emitters[{emitterIndex}].modules[{emitter.Modules.IndexOf(module)}]";

        if (emitter.GetRenderConfigurationError() is { } error)
        {
            throw new JsonSerializationException($"{PathOf(ModuleOfRenderError(emitter, error))}: {error}");
        }

        if (emitter.GetCollisionConfigurationError() is { } collisionError)
        {
            throw new JsonSerializationException($"{PathOf(emitter.FindEnabled<GroundModule>())}: {collisionError}");
        }

        foreach (ForceModule force in emitter.GetEnabled<ForceModule>())
        {
            if (force.GetSettingError() is { } forceError)
            {
                throw new JsonSerializationException($"{PathOf(force)} ({force.Type.Key}) {forceError}");
            }
        }

        if (emitter.FindEnabled<RibbonModule>() is { } ribbon && ribbon.GetConfigurationError(emitter.MaxParticles) is { } ribbonError)
        {
            throw new JsonSerializationException($"{PathOf(ribbon)}.{ribbonError}");
        }
    }

    // A setting of the rotation of a mesh is named where it is; anything else about the drawing, at the draw module.
    private static EmitterModule ModuleOfRenderError(ParticleEmitterDefinition emitter, string error)
    {
        if (error != emitter.GetMeshRotationConfigurationError())
        {
            return emitter.Draw;
        }

        return emitter.FirstMeshRotationKey switch
        {
            "mesh_alignment" => emitter.Draw,
            "angular_retention" => emitter.FindEnabled<GroundModule>(),
            _ => emitter.FindEnabled<MeshRotationModule>(),
        };
    }

    private static EmitterModule LoadModule(JToken token, int version, string path)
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
            if (property.Name == "bindings")
            {
                RequireParameters(version, settingPath);
                LoadBindings(module, property.Value, settingPath);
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

    private static void RequireParameters(int version, string path)
    {
        if (version < ParticleEffectAsset.ParameterVersion)
        {
            throw new JsonSerializationException($"{path}: requires particle version {ParticleEffectAsset.ParameterVersion}.");
        }
    }

    private static void LoadParameters(ParticleEffectAsset asset, JObject node, int version)
    {
        asset.Parameters.Clear();
        if (node["parameters"] is not { } token)
        {
            return;
        }

        RequireParameters(version, "parameters");
        if (token is not JArray entries)
        {
            throw new JsonSerializationException("parameters: expected an array of parameters.");
        }

        for (int index = 0; index < entries.Count; index++)
        {
            asset.Parameters.Add(LoadParameter(entries[index], $"parameters[{index}]"));
        }
    }

    private static ParticleParameter LoadParameter(JToken token, string path)
    {
        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected an object.");
        }

        RefuseOtherKeys(node, path, "name", "type", "default", "min", "max");
        var parameter = new ParticleParameter
        {
            Name = node["name"] is { Type: JTokenType.String } name
                ? name.Value<string>()
                : throw new JsonSerializationException($"{path}.name: expected a parameter name."),
            Type = (node["type"] is { Type: JTokenType.String } type ? type.Value<string>() : null) switch
            {
                "number" => ParticleParameterType.Number,
                "vector" => ParticleParameterType.Vector,
                "color" => ParticleParameterType.Color,
                _ => throw new JsonSerializationException($"{path}.type: expected number, vector or color."),
            },
        };

        JToken value = node["default"] ?? throw new JsonSerializationException($"{path}.default: is missing.");
        switch (parameter.Type)
        {
            case ParticleParameterType.Number:
                parameter.DefaultNumber = ReadFiniteFloat(value, $"{path}.default");
                break;
            case ParticleParameterType.Vector:
                parameter.DefaultVector = ReadStackVector3(value, $"{path}.default");
                break;
            default:
                parameter.DefaultColor = ReadStackColor(value, $"{path}.default");
                break;
        }

        if (node["min"] is { } minimum)
        {
            parameter.Minimum = ReadFiniteFloat(minimum, $"{path}.min");
        }
        if (node["max"] is { } maximum)
        {
            parameter.Maximum = ReadFiniteFloat(maximum, $"{path}.max");
        }

        return parameter;
    }

    private static void LoadBindings(EmitterModule module, JToken token, string path)
    {
        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected an object.");
        }

        foreach (JProperty property in node.Properties())
        {
            string bindingPath = $"{path}.{property.Name}";
            if (property.Value is not JObject binding)
            {
                throw new JsonSerializationException($"{bindingPath}: expected an object with parameter and mode.");
            }

            RefuseOtherKeys(binding, bindingPath, "parameter", "mode");
            string parameter = binding["parameter"] is { Type: JTokenType.String } name
                ? name.Value<string>()
                : throw new JsonSerializationException($"{bindingPath}.parameter: expected a parameter name.");
            ParticleBindingMode mode = (binding["mode"] is { Type: JTokenType.String } read ? read.Value<string>() : null) switch
            {
                "multiply" => ParticleBindingMode.Multiply,
                "replace" => ParticleBindingMode.Replace,
                _ => throw new JsonSerializationException($"{bindingPath}.mode: expected multiply or replace."),
            };
            module.Bindings[property.Name] = new ParticleParameterBinding(parameter, mode);
        }
    }

    internal static object ReadValue(EmitterModuleSetting setting, JToken token, string path)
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
            return ReadStackVector2(token, path);
        }
        if (type == typeof(Vector3))
        {
            return ReadStackVector3(token, path);
        }
        if (type == typeof(FloatRange))
        {
            RefuseOtherKeys(token, path, "min", "max");
            return ReadFiniteRange(token, path);
        }
        if (type == typeof(Vector2Range))
        {
            RefuseOtherKeys(token, path, "min", "max");
            return token is JObject range
                ? new Vector2Range(ReadStackVector2(range["min"], $"{path}.min"), ReadStackVector2(range["max"], $"{path}.max"))
                : throw new JsonSerializationException($"{path}: expected an object with min and max.");
        }
        if (type == typeof(Vector3Range))
        {
            RefuseOtherKeys(token, path, "min", "max");
            if (token is JObject range)
            {
                RefuseOtherKeys(range["min"], $"{path}.min", "x", "y", "z");
                RefuseOtherKeys(range["max"], $"{path}.max", "x", "y", "z");
            }

            return ReadFiniteVector3Range(token, path, ParticleEffectAsset.ModuleStackVersion);
        }
        if (type == typeof(DiscreteFloatRange))
        {
            RefuseOtherKeys(token, path, "origin", "step", "count");
            return LoadDiscreteRange(token, path, ParticleEffectAsset.ModuleStackVersion);
        }
        if (type == typeof(FloatCurve))
        {
            return ReadStackCurve(token, path);
        }
        if (type == typeof(ColorGradient))
        {
            return ReadStackGradient(token, path);
        }
        if (type == typeof(Color))
        {
            return ReadStackColor(token, path);
        }
        if (type == typeof(RibbonSmoothing))
        {
            RefuseOtherKeys(token, path, "max_segment_length", "max_subdivisions");
            return LoadRibbonSmoothing(token, path);
        }
        if (type == typeof(List<ParticleBurst>))
        {
            return ReadBursts(token, path);
        }

        throw new InvalidOperationException($"{path}: no reader for a setting of type {type.Name}.");
    }

    // A key the reader ignores would be gone from the file at the next save.
    private static void RefuseOtherKeys(JToken token, string path, params string[] keys)
    {
        if (token is not JObject node)
        {
            return;
        }

        foreach (JProperty property in node.Properties())
        {
            if (Array.IndexOf(keys, property.Name) < 0)
            {
                throw new JsonSerializationException($"{path}.{property.Name}: is not a key of this object.");
            }
        }
    }

    private static Vector2 ReadStackVector2(JToken token, string path)
    {
        RefuseOtherKeys(token, path, "x", "y");
        return ReadFiniteVector2(token, path);
    }

    private static Vector3 ReadStackVector3(JToken token, string path)
    {
        RefuseOtherKeys(token, path, "x", "y", "z");
        return ReadFiniteVector3(token, path);
    }

    private static Color ReadStackColor(JToken token, string path)
    {
        RefuseOtherKeys(token, path, "r", "g", "b", "a");
        return ReadColor(token, path);
    }

    // Every key of a curve is read whole: a missing time or value would be written back as 0.
    private static FloatCurve ReadStackCurve(JToken token, string path)
    {
        if (token is not JObject node || node["keys"] is not JArray keys)
        {
            throw new JsonSerializationException($"{path}: expected an object with keys.");
        }

        RefuseOtherKeys(node, path, "keys");
        if (keys.Count == 0)
        {
            throw new JsonSerializationException($"{path}.keys: expected at least one key.");
        }

        var curve = new FloatCurve();
        for (int index = 0; index < keys.Count; index++)
        {
            string keyPath = $"{path}.keys[{index}]";
            if (keys[index] is not JObject key)
            {
                throw new JsonSerializationException($"{keyPath}: expected an object with time and value.");
            }

            RefuseOtherKeys(key, keyPath, "time", "value");
            curve.AddKey(ReadFiniteFloat(key["time"], $"{keyPath}.time"), ReadFiniteFloat(key["value"], $"{keyPath}.value"));
        }

        return curve;
    }

    // A list of keys may be empty or absent: a gradient without colour keys is white, one without alpha keys keeps their alpha.
    private static ColorGradient ReadStackGradient(JToken token, string path)
    {
        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected an object with color_keys and alpha_keys.");
        }

        RefuseOtherKeys(node, path, "color_keys", "alpha_keys");
        var gradient = new ColorGradient();
        JArray colorKeys = ReadKeyList("color_keys");
        for (int index = 0; index < colorKeys?.Count; index++)
        {
            string keyPath = $"{path}.color_keys[{index}]";
            JObject key = ReadKey(colorKeys[index], keyPath, "time", "color", "intensity");
            Color color = ReadStackColor(key["color"], $"{keyPath}.color");
            float intensity = 1.0f;
            if (key["intensity"] is { } read
                && (!TryReadFiniteComponent(read, out intensity) || !ColorGradientKey.IsValidIntensity(intensity)))
            {
                throw new JsonSerializationException($"{keyPath}.intensity: must be a finite number, 0 or more.");
            }

            gradient.AddColorKey(ReadFiniteFloat(key["time"], $"{keyPath}.time"), color, intensity);
        }

        JArray alphaKeys = ReadKeyList("alpha_keys");
        for (int index = 0; index < alphaKeys?.Count; index++)
        {
            string keyPath = $"{path}.alpha_keys[{index}]";
            JObject key = ReadKey(alphaKeys[index], keyPath, "time", "alpha");
            gradient.AddAlphaKey(ReadFiniteFloat(key["time"], $"{keyPath}.time"), ReadFiniteFloat(key["alpha"], $"{keyPath}.alpha"));
        }

        return gradient;

        JArray ReadKeyList(string name)
            => node[name] is not { } list ? null
                : list as JArray ?? throw new JsonSerializationException($"{path}.{name}: expected an array of keys.");

        static JObject ReadKey(JToken entry, string keyPath, params string[] keys)
        {
            if (entry is not JObject key)
            {
                throw new JsonSerializationException($"{keyPath}: expected an object.");
            }

            RefuseOtherKeys(key, keyPath, keys);
            return key;
        }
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

            RefuseOtherKeys(node, burstPath, "time", "count_min", "count_max");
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
