using CasaEngine.Framework.Application;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>What the in-game menu and the editor panel show: the tools, and the entities of the game in a second tab.</summary>
internal sealed class DebugToolsTabs
{
    private readonly MGTabControl _tabs;
    private readonly MGTabItem _toolsTab;
    private readonly MGTabItem _entitiesTab;

    public DebugToolsTabs(MGWindow window, DebugToolRegistry registry, Func<CasaEngine.Framework.Scene.World.World> world)
    {
        Tools = new DebugToolsPanel(window, registry);
        Entities = new EntityInspectorPanel(window, world, chosen: entity => registry.Selection.SetTarget(entity));
        _tabs = new MGTabControl(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _toolsTab = _tabs.AddTab("Tools", Tools.Root);
        _entitiesTab = _tabs.AddTab("Entities", Entities.Root);
    }

    public MGElement Root => _tabs;

    public DebugToolsPanel Tools { get; }

    public EntityInspectorPanel Entities { get; }

    public bool IsEntitiesShown => ReferenceEquals(_tabs.SelectedTab, _entitiesTab);

    public void ShowEntities() => _tabs.TrySelectTab(_entitiesTab);

    public void ShowTools() => _tabs.TrySelectTab(_toolsTab);

    /// <summary>Each frame while it is shown; the entities are read only while their tab is.</summary>
    public void Update()
    {
        Tools.Update();
        if (IsEntitiesShown)
        {
            Entities.Update();
        }
        else
        {
            Entities.Follow();
        }
    }
}
