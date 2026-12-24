using System;
using System.Collections.Generic;

namespace CasaEngine.Editor.Extensibility.Registries;

internal sealed record PluginMenuEntry(string PluginId, string PluginDisplayName, EditorMenuCommand Command);

/// <summary>The menu commands of every plugin, in registration order.</summary>
internal sealed class PluginMenus
{
    private readonly List<PluginMenuEntry> _entries = new();

    public IReadOnlyList<PluginMenuEntry> Entries => _entries;

    public IDisposable Register(string pluginId, string pluginDisplayName, EditorMenuCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Label);
        ArgumentNullException.ThrowIfNull(command.Execute);
        if (_entries.Exists(other => string.Equals(other.PluginId, pluginId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(other.Command.Label, command.Label, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException($"Plugin '{pluginId}' already has a command '{command.Label}'.");
        }

        var entry = new PluginMenuEntry(pluginId, pluginDisplayName, command);
        _entries.Add(entry);
        return new PluginRegistrationToken(() => _entries.Remove(entry));
    }
}
