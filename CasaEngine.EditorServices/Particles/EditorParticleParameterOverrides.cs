using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.EditorServices.Particles;

/// <summary>The parameter values an entity keeps for its particle effect, as the editor changes them (ADR-0657).</summary>
public static class EditorParticleParameterOverrides
{
    public static ParticleParameterValue DefaultOf(ParticleParameter parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        return parameter.Type switch
        {
            ParticleParameterType.Number => ParticleParameterValue.From(parameter.Limit(parameter.DefaultNumber)),
            ParticleParameterType.Vector => ParticleParameterValue.From(parameter.DefaultVector),
            _ => ParticleParameterValue.From(parameter.DefaultColor),
        };
    }

    /// <summary>What the entity plays: its own value when it has one of the right type, else the default of the effect.</summary>
    public static ParticleParameterValue ValueOf(ParticleSystemComponent component, ParticleParameter parameter)
        => component.ParameterOverrides.TryGetValue(parameter.Name, out ParticleParameterValue value) && value.Type == parameter.Type
            ? value
            : DefaultOf(parameter);

    /// <summary>What the entity keeps for a value: nothing when it is the default of the effect; a number within its limits.</summary>
    public static ParticleParameterValue? ToStored(ParticleParameter parameter, ParticleParameterValue value)
    {
        if (value.Type == ParticleParameterType.Number)
        {
            value = ParticleParameterValue.From(parameter.Limit(value.Number));
        }

        return value == DefaultOf(parameter) ? null : value;
    }

    public static ParticleParameterValue? Stored(ParticleSystemComponent component, string name)
        => component.ParameterOverrides.TryGetValue(name, out ParticleParameterValue value) ? value : null;

    /// <summary>Keeps or removes the value of the entity and gives the running effect the value it now has.</summary>
    public static void Apply(ParticleSystemComponent component, string name, ParticleParameterValue? stored)
    {
        if (stored is { } value)
        {
            component.ParameterOverrides[name] = value;
        }
        else
        {
            component.ParameterOverrides.Remove(name);
        }

        component.ResetParameter(name);
    }

    /// <summary>The particle components of an entity: the root, the listed ones and what hangs under either, as a cutscene counts them.</summary>
    public static List<ParticleSystemComponent> FindComponents(Entity entity)
    {
        var found = new List<ParticleSystemComponent>();
        Collect(entity.RootComponent, found);
        foreach (EntityComponent listed in entity.Components)
        {
            Collect(listed, found);
        }

        return found;
    }

    private static void Collect(EntityComponent component, List<ParticleSystemComponent> found)
    {
        if (component is ParticleSystemComponent particles)
        {
            found.Add(particles);
        }

        if (component is SceneComponent scene)
        {
            foreach (SceneComponent child in scene.Children)
            {
                Collect(child, found);
            }
        }
    }

    /// <summary>The particle effect of the catalog read from its file, or null when it cannot be read.</summary>
    public static ParticleEffectAsset TryReadEffect(Guid assetId)
    {
        if (assetId == Guid.Empty || AssetCatalog.Get(assetId) is not { } info)
        {
            return null;
        }

        try
        {
            var asset = new ParticleEffectAsset();
            asset.Load(JsonHelper.ParseObject(File.ReadAllText(Path.Combine(EngineEnvironment.ProjectPath, info.FileName))));
            return asset;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException
            or ArgumentException or Newtonsoft.Json.JsonException)
        {
            return null;
        }
    }
}
