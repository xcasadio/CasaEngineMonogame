using CasaEngine.Framework.AI.Navigation;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>The steering agent keeps its values in <see cref="SteeringAgentComponent.Settings"/>, which the generic section cannot open.</summary>
public sealed class SteeringAgentComponentEditor : ComponentEditorBase
{
    private SteeringAgentComponent Agent => (SteeringAgentComponent)Component;

    public SteeringAgentComponentEditor(MGWindow window, SteeringAgentComponent component)
        : base(window, component)
    {
    }

    protected override void BuildInspector(InspectorBuilder builder)
    {
        SteeringAgentSettings settings = Agent.Settings;
        AddGenericSection(builder, settings, "Steering");
        // A bit mask: the editor's generic filter has no unsigned type.
        builder.Category("Steering").Property(
            nameof(SteeringAgentSettings.NeighborhoodParticipationMask),
            CreateProperty("Neighborhood Participation Mask", () => settings.NeighborhoodParticipationMask, value => settings.NeighborhoodParticipationMask = value),
            "Neighborhood Participation Mask");
        AddGenericSection(builder, Agent, "Properties");
    }
}
