using System;
using System.Collections.Generic;

namespace CasaEngine.Editor.Workspaces;

public sealed class EditorPanelRegistry
{
    private readonly Dictionary<string, EditorPanelDescriptor> _descriptors;
    private readonly Func<string, EditorPanelDescriptor> _findAddedPanel;

    /// <param name="findAddedPanel">
    /// Finds a panel that comes and goes with the open project, or returns null; asked when <paramref name="descriptors"/> has not
    /// the id. Such a panel is not in <see cref="Descriptors"/>.
    /// </param>
    public EditorPanelRegistry(IEnumerable<EditorPanelDescriptor> descriptors, Func<string, EditorPanelDescriptor> findAddedPanel = null)
    {
        _findAddedPanel = findAddedPanel;
        ArgumentNullException.ThrowIfNull(descriptors);
        _descriptors = new Dictionary<string, EditorPanelDescriptor>(StringComparer.Ordinal);

        foreach (var descriptor in descriptors)
        {
            _descriptors[descriptor.Id] = descriptor;
        }
    }

    public IReadOnlyCollection<EditorPanelDescriptor> Descriptors => _descriptors.Values;

    public bool TryGetDescriptor(string panelId, out EditorPanelDescriptor descriptor)
        => _descriptors.TryGetValue(panelId, out descriptor!) || (descriptor = _findAddedPanel?.Invoke(panelId)) != null;

    public EditorPanelDescriptor GetDescriptor(string panelId)
    {
        if (!TryGetDescriptor(panelId, out var descriptor))
        {
            throw new KeyNotFoundException($"Editor panel descriptor not found: {panelId}");
        }

        return descriptor;
    }
}