using CasaEngine.Framework.AI.Navigation;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>The navigation agent keeps its path request in objects (<see cref="NavigationAgentComponent.Query"/>), one section each.</summary>
public sealed class NavigationAgentComponentEditor : ComponentEditorBase
{
    private NavigationAgentComponent Agent => (NavigationAgentComponent)Component;

    public NavigationAgentComponentEditor(MGWindow window, NavigationAgentComponent component)
        : base(window, component)
    {
    }

    protected override void BuildInspector(InspectorBuilder builder)
    {
        AddGenericSection(builder, Agent, "Properties");
        AddGenericSection(builder, Agent.Query, "Path query");
        AddGenericSection(builder, Agent.Query.AgentSettings, "Path agent");
    }
}
