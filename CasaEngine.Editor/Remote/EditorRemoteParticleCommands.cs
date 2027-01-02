using System;
using System.Linq;
using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Remote;
using static CasaEngine.Editor.Remote.EditorRemoteGuards;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Remote;

/// <summary>Particle commands (ADR-0093, plan T2.3).</summary>
internal static class EditorRemoteParticleCommands
{
    private const string AssetArgument = "{\"type\":\"string\",\"description\":\"Particle asset id (GUID) or project-relative .particle file.\"}";

    public static void Register(RemoteCommandRegistry registry, IEditorRemoteHost host)
    {
        registry.Register(new RemoteCommand(
            "particle.create",
            "Creates <folder>/<name>.particle from a preset (default, fire, smoke, spark…) and adds it to the asset catalog. Never overwrites a file or reuses a catalogued name.",
            "{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"},\"folder\":{\"type\":\"string\",\"description\":\"Existing project folder, '' for the root.\"},\"preset\":{\"type\":\"string\"}},\"required\":[\"name\",\"folder\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RemoteNewAssetFile file = EditorRemoteAssetCreation.Prepare(host.ProjectDirectory, call.GetString("folder", 260), call.GetString("name", 64), EditorRemoteAssetTypes.Particle);
                if (!host.CreateParticleAsset(file, call.GetOptionalString("preset", 64), out Guid assetId, out string error))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.Failed, error ?? "The particle asset was not created.");
                }

                call.Succeed(new { asset_id = assetId, file = file.RelativeFile.Replace('\\', '/') });
            }));

        registry.Register(new RemoteCommand(
            "particle.get",
            "Opens a particle asset in its panel and reads its emitters and their module stacks.",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + "},\"required\":[\"asset\"],\"additionalProperties\":false}",
            readOnly: true,
            destructive: false,
            call =>
            {
                RemoteAssetReference asset = OpenParticle(call, host);
                ParticleEffectAsset effect = host.GetParticleAsset(asset.Info.Id)
                    ?? throw new RemoteRefusedException(RemoteErrorReasons.Failed, "The particle asset is not loaded.");
                call.Succeed(new
                {
                    asset_id = asset.Info.Id,
                    name = RemoteWorldModel.Truncate(effect.Name),
                    seed = effect.Seed,
                    parameters = effect.Parameters.Select((parameter, index) => new
                    {
                        address = $"parameters[{index}]",
                        name = parameter.Name,
                        type = parameter.Type.ToString().ToLowerInvariant(),
                        @default = DescribeDefault(parameter),
                        min = parameter.Minimum,
                        max = parameter.Maximum,
                    }).ToList(),
                    emitters = effect.Emitters.Select((emitter, index) => new
                    {
                        index,
                        name = RemoteWorldModel.Truncate(emitter.Name),
                        enabled = emitter.Enabled,
                        duration = emitter.Duration,
                        start_delay = emitter.StartDelay,
                        looping = emitter.Looping,
                        max_particles = emitter.MaxParticles,
                        simulation_space = emitter.SimulationSpace.ToString(),
                        modules = emitter.Modules.Select((module, moduleIndex) => new
                        {
                            address = $"emitter{index}.modules[{moduleIndex}]",
                            type = module.Type.Key,
                            enabled = module.Enabled,
                            @fixed = module.Type.IsFixed,
                            keys = module.Type.Settings.Select(setting => setting.Key).ToList(),
                            settings = DescribeSettings(module),
                            bindings = module.Bindings.ToDictionary(
                                static binding => binding.Key,
                                static binding => new { parameter = binding.Value.Parameter, mode = binding.Value.Mode.ToString().ToLowerInvariant() }),
                        }).ToList(),
                    }).ToList(),
                });
            }));

        registry.Register(new RemoteCommand(
            "particle.set_property",
            "Sets a particle value through the particle panel's undo history (history.undo with context = the particle id). Address: 'asset.name', 'asset.seed', 'parameters[N].<key>' (name, type, default, min, max), 'emitterN.modules[M].bindings.<setting>' (value {\"parameter\":\"name\",\"mode\":\"multiply\"|\"replace\"}, or null to unbind; null also removes a min or a max), 'emitterN.<setting>' (name, enabled, duration, start_delay, looping, max_particles, simulation_space) or 'emitterN.modules[M].<setting>' (a key particle.get lists, or enabled). The value is written as in a .particle file; a curve or a gradient also takes the name of a preset. Bounded like the inspector fields. The answer of a module switched off warns of what no longer works without it.",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + ",\"property\":{\"type\":\"string\"},\"value\":{}},\"required\":[\"asset\",\"property\",\"value\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RemoteAssetReference asset = OpenParticle(call, host);
                string property = call.GetString("property", 128);
                bool removable = property.Contains(".bindings.", StringComparison.Ordinal)
                    || (property.StartsWith("parameters[", StringComparison.Ordinal)
                        && (property.EndsWith(".min", StringComparison.Ordinal) || property.EndsWith(".max", StringComparison.Ordinal)));
                JsonElement value = removable ? ValueOrNull(call) : call.GetArgument("value");
                // An object, an array or null is the text of the file; the rest reads as for the other set_property commands.
                string raw = value.ValueKind is JsonValueKind.Object or JsonValueKind.Array or JsonValueKind.Null
                    ? CheckLength(value.GetRawText())
                    : EditorRemoteMaterialCommands.ToRawValue(value);
                if (!host.TrySetParticleProperty(asset.Info.Id, property, raw, out string warning, out string error))
                {
                    throw new RemoteArgumentException(error);
                }

                call.Succeed(new { asset_id = asset.Info.Id, property, warning });
            }));

        registry.Register(new RemoteCommand(
            "particle.add_parameter",
            "Declares a parameter of a particle effect, as one history entry. Its default is set with particle.set_property on parameters[N].default.",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + ",\"name\":{\"type\":\"string\"},\"type\":{\"type\":\"string\",\"enum\":[\"number\",\"vector\",\"color\"]}},\"required\":[\"asset\",\"name\",\"type\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RemoteAssetReference asset = OpenParticle(call, host);
                string name = call.GetString("name", 128);
                if (!host.TryAddParticleParameter(asset.Info.Id, name, call.GetString("type", 16), out string error))
                {
                    throw new RemoteArgumentException(error);
                }

                call.Succeed(new { asset_id = asset.Info.Id, name });
            }));

        registry.Register(new RemoteCommand(
            "particle.remove_parameter",
            "Removes a parameter of a particle effect, as one history entry. Refused, with the list, while a setting reads it.",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + ",\"name\":{\"type\":\"string\"}},\"required\":[\"asset\",\"name\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RemoteAssetReference asset = OpenParticle(call, host);
                string name = call.GetString("name", 128);
                if (!host.TryRemoveParticleParameter(asset.Info.Id, name, out string error))
                {
                    throw new RemoteArgumentException(error);
                }

                call.Succeed(new { asset_id = asset.Info.Id, name });
            }));

        registry.Register(new RemoteCommand(
            "particle.add_module",
            "Adds a module to an emitter, after the last one of its group, as one history entry. type is the key particle.get shows (gravity, vortex, ground...).",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + ",\"emitter\":{\"type\":\"integer\",\"minimum\":0},\"type\":{\"type\":\"string\"}},\"required\":[\"asset\",\"emitter\",\"type\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RemoteAssetReference asset = OpenParticle(call, host);
                int emitter = ReadIndex(call, "emitter");
                if (!host.TryAddParticleModule(asset.Info.Id, emitter, call.GetString("type", 64), out int module, out string error))
                {
                    throw new RemoteArgumentException(error);
                }

                call.Succeed(new { asset_id = asset.Info.Id, address = $"emitter{emitter}.modules[{module}]" });
            }));

        registry.Register(new RemoteCommand(
            "particle.remove_module",
            "Removes a module of an emitter, as one history entry. The answer warns of what no longer works without it.",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + ",\"emitter\":{\"type\":\"integer\",\"minimum\":0},\"module\":{\"type\":\"integer\",\"minimum\":0}},\"required\":[\"asset\",\"emitter\",\"module\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RemoteAssetReference asset = OpenParticle(call, host);
                if (!host.TryRemoveParticleModule(asset.Info.Id, ReadIndex(call, "emitter"), ReadIndex(call, "module"), out string warning, out string error))
                {
                    throw new RemoteArgumentException(error);
                }

                call.Succeed(new { asset_id = asset.Info.Id, warning });
            }));

        registry.Register(new RemoteCommand(
            "particle.move_module",
            "Moves a module one place up or down within its group, as one history entry. The forces act in the order of the stack.",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + ",\"emitter\":{\"type\":\"integer\",\"minimum\":0},\"module\":{\"type\":\"integer\",\"minimum\":0},\"direction\":{\"type\":\"string\",\"enum\":[\"up\",\"down\"]}},\"required\":[\"asset\",\"emitter\",\"module\",\"direction\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RemoteAssetReference asset = OpenParticle(call, host);
                int emitter = ReadIndex(call, "emitter");
                int delta = call.GetString("direction", 8) switch
                {
                    "up" => -1,
                    "down" => 1,
                    _ => throw new RemoteArgumentException("'direction' is up or down."),
                };
                if (!host.TryMoveParticleModule(asset.Info.Id, emitter, ReadIndex(call, "module"), delta, out int module, out string error))
                {
                    throw new RemoteArgumentException(error);
                }

                call.Succeed(new { asset_id = asset.Info.Id, address = $"emitter{emitter}.modules[{module}]" });
            }));

        registry.Register(new RemoteCommand(
            "particle.save",
            "Saves one particle asset from its open panel.",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + "},\"required\":[\"asset\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RemoteAssetReference asset = OpenParticle(call, host);
                if (!host.TrySaveAsset(asset.Info.Id, out string error))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.Failed, error ?? "The particle asset was not saved.");
                }

                call.Succeed(new { saved = true });
            }));

        registry.Register(new RemoteCommand(
            "particle.drop",
            "Puts a particle asset on an entity: its particle system component takes the asset, or one is added. Undoable in the world history.",
            "{\"type\":\"object\",\"properties\":{\"entity_id\":{\"type\":\"string\"},\"asset\":" + AssetArgument + "},\"required\":[\"entity_id\",\"asset\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                Entity entity = EditorRemoteReadCommands.RequireEntity(host, call.GetGuid("entity_id"));
                RemoteAssetReference asset = EditorRemoteAssets.Resolve(host.ProjectDirectory, call.GetString("asset", 260), EditorRemoteAssetTypes.Particle);
                var component = EditorWorldOperations.DropParticleAsset(
                    EditorRemoteEditCommands.WorldContext,
                    entity,
                    asset.Info.Id,
                    c => host.Select(entity, c),
                    () => host.Select(entity, null));
                host.RefreshWorldViews();
                call.Succeed(new { component_id = component.Id });
            }));

        RegisterEntityParameter(registry, host);
    }

    private static void RegisterEntityParameter(RemoteCommandRegistry registry, IEditorRemoteHost host)
        => registry.Register(new RemoteCommand(
            "particle.set_entity_parameter",
            "Gives the particle component of an entity its own value of a parameter of the effect, or removes it with null (the default of the effect). value: a number, {x,y,z} or {r,g,b,a}, after the type of the parameter. Undoable in the world history.",
            "{\"type\":\"object\",\"properties\":{\"entity_id\":{\"type\":\"string\"},\"parameter\":{\"type\":\"string\"},\"value\":{}},\"required\":[\"entity_id\",\"parameter\",\"value\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                Entity entity = EditorRemoteReadCommands.RequireEntity(host, call.GetGuid("entity_id"));
                System.Collections.Generic.List<ParticleSystemComponent> components = EditorParticleParameterOverrides.FindComponents(entity);
                if (components.Count != 1)
                {
                    throw new RemoteArgumentException($"The entity has {components.Count} particle system components: exactly one is needed.");
                }

                string name = call.GetString("parameter", 128);
                ParticleEffectAsset effect = components[0].ParticleEffectAsset;
                ParticleParameter parameter = effect?.FindParameter(name);
                JsonElement given = ValueOrNull(call);
                string description = $"Set particle parameter {name}";
                if (parameter == null)
                {
                    if (given.ValueKind != JsonValueKind.Null || !components[0].ParameterOverrides.ContainsKey(name))
                    {
                        throw new RemoteArgumentException(effect == null
                            ? "The particle system component of the entity has no effect loaded."
                            : $"The particle effect of the entity declares no parameter '{name}'.");
                    }

                    EditorWorldOperations.RemoveParticleParameter(EditorRemoteEditCommands.WorldContext, components[0], name, description);
                }
                else
                {
                    ParticleParameterValue value = given.ValueKind == JsonValueKind.Null
                        ? ParticleParameterValue.DefaultOf(parameter)
                        : ReadValue(parameter, given);
                    EditorWorldOperations.SetParticleParameter(
                        EditorRemoteEditCommands.WorldContext, components[0], parameter, value, description);
                }

                host.RefreshWorldViews();
                call.Succeed(new { component_id = components[0].Id, parameter = name });
            }));

    // The protocol reads a null argument as an absent one; here an explicit null removes what is there.
    private static JsonElement ValueOrNull(RemoteCall call)
        => call.Request.Params is { } parameters && parameters.TryGetProperty("value", out JsonElement value)
            ? value
            : call.GetArgument("value");

    private static ParticleParameterValue ReadValue(ParticleParameter parameter, JsonElement value)
    {
        switch (parameter.Type)
        {
            case ParticleParameterType.Number when value.ValueKind == JsonValueKind.Number && float.IsFinite(value.GetSingle()):
                return ParticleParameterValue.From(value.GetSingle());
            case ParticleParameterType.Vector when TryReadNumber(value, "x", out float x) && TryReadNumber(value, "y", out float y)
                && TryReadNumber(value, "z", out float z):
                return ParticleParameterValue.From(new Vector3(x, y, z));
            case ParticleParameterType.Color when TryReadByte(value, "r", out byte r) && TryReadByte(value, "g", out byte g)
                && TryReadByte(value, "b", out byte b) && TryReadByte(value, "a", out byte a):
                return ParticleParameterValue.From(new Color(r, g, b, a));
            default:
                throw new RemoteArgumentException($"'value' does not fit a {parameter.Type.ToString().ToLowerInvariant()} parameter.");
        }
    }

    private static bool TryReadNumber(JsonElement value, string key, out float number)
    {
        number = 0f;
        return value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out JsonElement item)
            && item.ValueKind == JsonValueKind.Number && item.TryGetSingle(out number) && float.IsFinite(number);
    }

    private static bool TryReadByte(JsonElement value, string key, out byte number)
    {
        number = 0;
        return value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out JsonElement item)
            && item.ValueKind == JsonValueKind.Number && item.TryGetByte(out number);
    }

    private static object DescribeDefault(ParticleParameter parameter)
        => parameter.Type switch
        {
            ParticleParameterType.Number => parameter.DefaultNumber,
            ParticleParameterType.Vector => new { x = parameter.DefaultVector.X, y = parameter.DefaultVector.Y, z = parameter.DefaultVector.Z },
            _ => new { r = parameter.DefaultColor.R, g = parameter.DefaultColor.G, b = parameter.DefaultColor.B, a = parameter.DefaultColor.A },
        };

    // The settings of a module as a file writes them; an optional one without a value is absent.
    private static JsonElement DescribeSettings(EmitterModule module)
    {
        var node = EmitterModuleStackEditing.Write(module);
        node.Remove("type");
        node.Remove("enabled");
        using JsonDocument document = JsonDocument.Parse(node.ToString(Newtonsoft.Json.Formatting.None));
        return document.RootElement.Clone();
    }

    private static string CheckLength(string text)
        => text.Length <= EditorRemoteValidation.MaxPropertyTextLength
            ? text
            : throw new RemoteArgumentException($"'value' is limited to {EditorRemoteValidation.MaxPropertyTextLength} characters.");

    private static int ReadIndex(RemoteCall call, string name)
    {
        JsonElement value = call.GetArgument(name);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int index) && index >= 0
            ? index
            : throw new RemoteArgumentException($"'{name}' is an index, 0 or more.");
    }

    private static RemoteAssetReference OpenParticle(RemoteCall call, IEditorRemoteHost host)
    {
        RemoteAssetReference asset = EditorRemoteAssets.Resolve(host.ProjectDirectory, call.GetString("asset", 260), EditorRemoteAssetTypes.Particle);
        if (host.OpenAsset(asset.FullPath, asset.Type) == null)
        {
            throw new RemoteRefusedException(RemoteErrorReasons.Failed, $"'{asset.Info.FileName}' could not be opened: see logs.read.");
        }

        return asset;
    }
}
