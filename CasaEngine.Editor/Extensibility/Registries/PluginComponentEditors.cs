using System;
using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Editor.Extensibility.Registries;

internal sealed record PluginComponentEditorEntry(string PluginId, Type ComponentType, Func<IComponentEditor> Factory);

/// <summary>The component editors of every plugin: one per component type.</summary>
internal sealed class PluginComponentEditors
{
    private readonly Dictionary<Type, PluginComponentEditorEntry> _entries = new();

    public int Count => _entries.Count;

    public IDisposable Register(string pluginId, Type componentType, Func<IComponentEditor> factory)
    {
        ArgumentNullException.ThrowIfNull(componentType);
        ArgumentNullException.ThrowIfNull(factory);
        if (!typeof(EntityComponent).IsAssignableFrom(componentType))
        {
            throw new ArgumentException($"'{componentType.FullName}' is not a component type.", nameof(componentType));
        }

        if (_entries.TryGetValue(componentType, out var existing))
        {
            throw new InvalidOperationException(
                $"Plugin '{pluginId}' cannot register an editor for '{componentType.FullName}': plugin '{existing.PluginId}' already did.");
        }

        _entries.Add(componentType, new PluginComponentEditorEntry(pluginId, componentType, factory));
        return new PluginRegistrationToken(() => _entries.Remove(componentType));
    }

    /// <summary>The entry of the closest base type of <paramref name="componentType"/>, itself included, or null.</summary>
    public PluginComponentEditorEntry Find(Type componentType)
    {
        for (var type = componentType; type != null; type = type.BaseType)
        {
            if (_entries.TryGetValue(type, out var entry))
            {
                return entry;
            }
        }

        return null;
    }
}
