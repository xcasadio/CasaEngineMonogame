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
    private readonly Dictionary<string, PluginContentGuard> _views = new(StringComparer.Ordinal);

    /// <param name="createUnavailable">Creates what is shown for a panel without its plugin, or whose content could not be created.</param>
    public PluginPanelViews(MGWindow window, PluginPanels panels, Func<string, MGElement> createUnavailable)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _panels = panels ?? throw new ArgumentNullException(nameof(panels));
        _createUnavailable = createUnavailable ?? throw new ArgumentNullException(nameof(createUnavailable));
    }

    /// <summary>True between <see cref="Suspend"/> and <see cref="Resume"/>.</summary>
    public bool IsSuspended { get; private set; }

    /// <summary>Shows nothing in the panels until <see cref="Resume"/>: the world their contents will read is not open yet.</summary>
    public void Suspend()
    {
        IsSuspended = true;
        Refresh();
    }

    /// <summary>Creates the contents of the panels that wait. Does nothing when none does.</summary>
    public void Resume()
    {
        if (IsSuspended)
        {
            IsSuspended = false;
            Refresh();
        }
    }

    /// <summary>The ids of the panels that have a view, in a list of its own.</summary>
    public IReadOnlyList<string> PanelIds => _views.Keys.ToList();

    /// <summary>The element to dock for a panel, created on the first call.</summary>
    public MGElement GetOrCreate(string panelId)
    {
        if (!_views.TryGetValue(panelId, out var view))
        {
            view = new PluginContentGuard(_window, $"Panel '{panelId}'", guard => Replace(panelId, guard, null));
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
            // Replaced and not only removed: the element keeps its last content as a template part.
            Replace(panelId, view, new MGSpacer(_window, 0, 0));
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

    private void Fill(string panelId, PluginContentGuard view) => Replace(panelId, view, IsSuspended ? new MGSpacer(_window, 0, 0) : CreateContent(panelId));

    /// <param name="content">Null to say that the panel is unavailable.</param>
    private void Replace(string panelId, PluginContentGuard view, MGElement content)
    {
        var previous = view.Content;
        view.SetContent(content ?? _createUnavailable(panelId));
        view.Reset();
        PluginContentGuard.Dispose($"Panel '{panelId}'", previous);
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
}
