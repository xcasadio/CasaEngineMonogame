using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Extensibility.Registries;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;

namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// The contents of the plugin panels that are open. The docks hold an element of the editor, and the content of the plugin is inside
/// it: a plugin that stops leaves nothing of its own in the docks, and its panels keep their places until it comes back.
/// </summary>
internal sealed class PluginPanelViews
{
    private readonly MGWindow _window;
    private readonly PluginPanels _panels;
    private readonly Func<string, MGElement> _createUnavailable;
    private readonly Dictionary<string, MGContentPresenter> _views = new(StringComparer.Ordinal);

    /// <param name="createUnavailable">Creates what is shown for a panel without its plugin, or whose content could not be created.</param>
    public PluginPanelViews(MGWindow window, PluginPanels panels, Func<string, MGElement> createUnavailable)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _panels = panels ?? throw new ArgumentNullException(nameof(panels));
        _createUnavailable = createUnavailable ?? throw new ArgumentNullException(nameof(createUnavailable));
    }

    /// <summary>The ids of the panels that have a view, in a list of its own.</summary>
    public IReadOnlyList<string> PanelIds => _views.Keys.ToList();

    /// <summary>The element to dock for a panel, created on the first call.</summary>
    public MGElement GetOrCreate(string panelId)
    {
        if (!_views.TryGetValue(panelId, out var view))
        {
            view = new MGContentPresenter(_window);
            _views.Add(panelId, view);
            Fill(panelId, view);
        }

        return view;
    }

    /// <summary>Creates every content again, after the plugins started or stopped.</summary>
    public void Refresh()
    {
        foreach (var (panelId, view) in _views)
        {
            Fill(panelId, view);
        }
    }

    /// <summary>Forgets a closed panel and disposes its content.</summary>
    public void Release(string panelId)
    {
        if (_views.Remove(panelId, out var view))
        {
            var content = view.Content;

            // Replaced and not only removed: the element keeps its last content as a template part.
            view.SetContent(new MGSpacer(_window, 0, 0));
            DisposeContent(panelId, content);
        }
    }

    /// <summary>Releases the panels that a new layout does not have.</summary>
    public void ReleaseAbsent(Func<string, bool> isPresent)
    {
        foreach (var panelId in _views.Keys.Where(panelId => !isPresent(panelId)).ToList())
        {
            Release(panelId);
        }
    }

    private void Fill(string panelId, MGContentPresenter view)
    {
        var previous = view.Content;
        view.SetContent(CreateContent(panelId) ?? _createUnavailable(panelId));
        DisposeContent(panelId, previous);
    }

    private MGElement CreateContent(string panelId)
    {
        if (_panels.Find(panelId) is not { } entry)
        {
            return null;
        }

        try
        {
            return entry.Contribution.CreateContent(_window) ?? throw new InvalidOperationException("The factory returned no content.");
        }
        catch (Exception exception)
        {
            Logs.WriteError($"Plugin '{entry.PluginId}': panel '{entry.Contribution.Id}' could not be created: {exception}");
            return null;
        }
    }

    private static void DisposeContent(string panelId, MGElement content)
    {
        try
        {
            (content as IDisposable)?.Dispose();
        }
        catch (Exception exception)
        {
            Logs.WriteError($"Panel '{panelId}': its content could not be disposed: {exception}");
        }
    }
}
