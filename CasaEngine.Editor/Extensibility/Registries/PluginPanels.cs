using System;
using System.Collections.Generic;

namespace CasaEngine.Editor.Extensibility.Registries;

/// <param name="PanelId">The id in the layout, prefixed by the plugin.</param>
internal sealed record PluginPanelEntry(string PluginId, string PanelId, EditorPanelContribution Contribution);

/// <summary>The tool panels of every plugin, in registration order.</summary>
internal sealed class PluginPanels
{
    private const string PanelIdPrefix = "plugin:";

    private readonly List<PluginPanelEntry> _entries = new();

    public IReadOnlyList<PluginPanelEntry> Entries => _entries;

    /// <summary>The id of a panel in the layout: <c>plugin:[plugin]:[panel]</c>.</summary>
    public static string GetPanelId(string pluginId, string id) => $"{PanelIdPrefix}{pluginId}:{id}";

    /// <summary>True for the id of a plugin panel, registered or not.</summary>
    public static bool IsPluginPanelId(string panelId)
        => panelId != null && panelId.StartsWith(PanelIdPrefix, StringComparison.Ordinal);

    public IDisposable Register(string pluginId, EditorPanelContribution panel)
    {
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentException.ThrowIfNullOrWhiteSpace(panel.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(panel.Title);
        ArgumentNullException.ThrowIfNull(panel.CreateContent);

        var panelId = GetPanelId(pluginId, panel.Id);
        if (Find(panelId) != null)
        {
            throw new InvalidOperationException($"Plugin '{pluginId}' already has a panel '{panel.Id}'.");
        }

        var entry = new PluginPanelEntry(pluginId, panelId, panel);
        _entries.Add(entry);
        return new PluginRegistrationToken(() => _entries.Remove(entry));
    }

    public PluginPanelEntry Find(string panelId)
        => _entries.Find(entry => string.Equals(entry.PanelId, panelId, StringComparison.Ordinal));
}
