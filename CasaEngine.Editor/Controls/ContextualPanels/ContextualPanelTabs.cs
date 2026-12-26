#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using MGUI.Core.UI.Docking.DockLayout;

namespace CasaEngine.Editor.Controls.ContextualPanels;

/// <summary>
/// Where the panels that come and go with the active document sit in the dock model, and whether each was the tab in front
/// when it left, so that it comes back the way the user left it (ADR-0551). A panel in a floating window is present but has
/// no tab to remember.
/// </summary>
internal sealed class ContextualPanelTabs
{
    private readonly HashSet<string> _inFront = new(StringComparer.Ordinal);

    /// <summary>Docked or floating.</summary>
    public static bool IsPresent(DockLayoutModel model, string panelId)
        => model.FindPanelById(panelId) != null || model.FindFloatingGroupOf(panelId) != null;

    /// <summary>Makes the panel the active tab of its docked group; nothing for a floating or absent panel.</summary>
    public static void ShowInFront(DockLayoutModel model, string panelId)
    {
        var group = GroupOf(model, panelId);
        if (group != null && group.ActivePanelId != panelId)
        {
            group.SetActivePanel(panelId);
        }
    }

    /// <summary>Called before the panel is removed: keeps whether it was in front.</summary>
    public void Remember(DockLayoutModel model, string panelId)
    {
        var group = GroupOf(model, panelId);
        if (group == null)
        {
            return;
        }

        if (group.ActivePanelId == panelId)
        {
            _inFront.Add(panelId);
        }
        else
        {
            _inFront.Remove(panelId);
        }
    }

    /// <summary>Called after the panel was added again.</summary>
    public void Restore(DockLayoutModel model, string panelId)
    {
        if (_inFront.Contains(panelId))
        {
            ShowInFront(model, panelId);
        }
    }

    private static DockTabGroupNode? GroupOf(DockLayoutModel model, string panelId)
        => model.GetAllTabGroups().FirstOrDefault(group => group.Panels.Any(panel => panel.Id == panelId));
}
