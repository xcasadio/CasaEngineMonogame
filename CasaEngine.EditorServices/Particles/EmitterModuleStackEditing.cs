using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Particles;

/// <summary>
/// The changes the editor makes to the module stack of an emitter (ADR-0656). None of them changes the relative order of the
/// modules it does not name, so the forces keep their draw order.
/// </summary>
internal static class EmitterModuleStackEditing
{
    /// <summary>The value of a setting, read and refused as the file reader does; <paramref name="path"/> names it in the refusal.</summary>
    internal static object ReadValue(EmitterModuleSetting setting, JToken token, string path)
        => ParticleEffectAssetJsonSerializer.ReadValue(setting, token, path);

    /// <summary>A module as a file writes it.</summary>
    internal static JObject Write(EmitterModule module) => ParticleEffectAssetJsonWriter.SaveModule(module);

    /// <summary>Why a module of <paramref name="type"/> cannot be added to <paramref name="emitter"/>, or null.</summary>
    internal static string GetUnavailableReason(ParticleEmitterDefinition emitter, EmitterModuleType type)
    {
        if (!type.AllowsMany && emitter.Modules.Exists(module => module.Type == type))
        {
            return "already in the emitter";
        }

        return type == EmitterModuleType.Ground && emitter.SimulationSpace != ParticleSimulationSpace.World
            ? "needs World space"
            : null;
    }

    /// <summary>Adds a module after the last one of its group, or else at the end, and returns its index.</summary>
    internal static int Add(ParticleEmitterDefinition emitter, EmitterModule module)
    {
        int index = emitter.Modules.FindLastIndex(other => other.Type.Group == module.Type.Group) + 1;
        if (index == 0)
        {
            index = emitter.Modules.Count;
        }

        emitter.Modules.Insert(index, module);
        return index;
    }

    /// <summary>Adds a copy of the module at <paramref name="moduleIndex"/> right after it.</summary>
    internal static void Duplicate(ParticleEffectAsset asset, int emitterIndex, int moduleIndex)
    {
        // The copy goes through the file format, which holds every setting: nothing stays shared with the original.
        EmitterModule copy = ParticleAssetEditing.Restore(ParticleAssetEditing.Capture(asset)).Emitters[emitterIndex].Modules[moduleIndex];
        asset.Emitters[emitterIndex].Modules.Insert(moduleIndex + 1, copy);
    }

    /// <summary>
    /// The index the module at <paramref name="moduleIndex"/> takes when it moves one place up (-1) or down (+1) within its group,
    /// or -1 when it cannot.
    /// </summary>
    internal static int GetMoveTarget(ParticleEmitterDefinition emitter, int moduleIndex, int delta)
    {
        EmitterModuleType type = emitter.Modules[moduleIndex].Type;
        if (type.IsFixed)
        {
            return -1;
        }

        for (int index = moduleIndex + delta; index >= 0 && index < emitter.Modules.Count; index += delta)
        {
            if (emitter.Modules[index].Type.Group == type.Group)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>Moves a module to <paramref name="target"/>, a result of <see cref="GetMoveTarget"/>; the others keep their order.</summary>
    internal static void Move(ParticleEmitterDefinition emitter, int moduleIndex, int target)
    {
        EmitterModule module = emitter.Modules[moduleIndex];
        emitter.Modules.RemoveAt(moduleIndex);
        emitter.Modules.Insert(target, module);
    }

    /// <summary>What stops working once <paramref name="module"/> no longer runs in <paramref name="emitter"/>, or null.</summary>
    internal static string GetDependencyWarning(ParticleEmitterDefinition emitter, EmitterModule module)
        => module is GroundModule
           && !emitter.Modules.Exists(other => other != module && other is GroundModule { Enabled: true })
           && emitter.SubEmitters.Exists(static rule => rule.Event == ParticleEventKind.Contact)
            ? "the Contact sub-emitter rule of this emitter no longer fires without a ground"
            : null;
}
