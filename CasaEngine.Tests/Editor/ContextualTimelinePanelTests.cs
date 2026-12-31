using System.Linq;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls.ContextualPanels;
using CasaEngine.Editor.Workspaces;
using MGUI.Core.UI.Docking.DockLayout;
using Xunit;

namespace CasaEngine.Tests.Editor;

public class ContextualTimelinePanelTests
{
    private const string Logs = "logs";
    private const string Timeline = "timeline";

    private static (DockLayoutModel Model, DockTabGroupNode Group) CreateLayout()
    {
        var group = new DockTabGroupNode("bottom");
        group.AddPanel(new DockPanelNode(Logs));
        group.SetActivePanel(Logs);
        return (new DockLayoutModel(group), group);
    }

    private static void Add(DockTabGroupNode group) => group.AddPanel(new DockPanelNode(Timeline));

    private static void Remove(ContextualPanelTabs tabs, DockLayoutModel model, DockTabGroupNode group)
    {
        tabs.Remember(model, Timeline);
        group.RemovePanelById(Timeline);
        group.SetActivePanel(Logs);
    }

    [Fact]
    public void Showing_PutsTheTimelineInFront()
    {
        var (model, group) = CreateLayout();
        Add(group);

        ContextualPanelTabs.ShowInFront(model, Timeline);

        Assert.Equal(Timeline, group.ActivePanelId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ComingBack_KeepsTheTabTheUserHadChosen(bool timelineWasInFront)
    {
        var (model, group) = CreateLayout();
        var tabs = new ContextualPanelTabs();
        Add(group);
        group.SetActivePanel(timelineWasInFront ? Timeline : Logs);

        Remove(tabs, model, group);
        Add(group);
        tabs.Restore(model, Timeline);

        Assert.Equal(timelineWasInFront ? Timeline : Logs, group.ActivePanelId);
    }

    [Fact]
    public void AFloatingTimeline_IsPresent_AndIsNotTouched()
    {
        var (model, group) = CreateLayout();
        var floating = new DockTabGroupNode("floating");
        floating.AddPanel(new DockPanelNode(Timeline));
        model.AddFloatingGroup(new DockFloatingGroup(floating, 10, 10, 400, 300));
        var tabs = new ContextualPanelTabs();

        Assert.True(ContextualPanelTabs.IsPresent(model, Timeline));
        tabs.Remember(model, Timeline);
        ContextualPanelTabs.ShowInFront(model, Timeline);
        tabs.Restore(model, Timeline);

        Assert.Equal(Logs, group.ActivePanelId);
        Assert.DoesNotContain(group.Panels, panel => panel.Id == Timeline);
    }

    [Fact]
    public void AClosedTimeline_IsNotPresent()
    {
        var (model, _) = CreateLayout();

        Assert.False(ContextualPanelTabs.IsPresent(model, Timeline));
    }

    [Theory]
    [InlineData("animation2dtimeline", EditorPanelIds.Animation2dTimeline)]
    [InlineData("cutscenetimeline", EditorPanelIds.CutsceneTimeline)]
    [InlineData("effecttimeline", EditorPanelIds.VisualEffectTimeline)]
    [InlineData("particletimeline", EditorPanelIds.ParticleTimeline)]
    public void AutomationNames_ReachEveryTimeline(string name, string panelId)
    {
        Assert.Equal(panelId, GameEditor.ResolveAutomationPanelId(name));
    }

    [Theory]
    [InlineData(EditorDocumentKind.Animation2d, EditorPanelIds.Animation2dTimeline)]
    [InlineData(EditorDocumentKind.World, null)]
    public void TheRegistry_NamesTheTimelineOfADocumentKind(EditorDocumentKind kind, string panelId)
    {
        var registry = new ContextualToolPanelRegistry();
        registry.Register(EditorDocumentKind.Animation2d, EditorPanelIds.Animation2dTimeline);

        Assert.Equal(panelId, registry.GetPanelId(kind));
        Assert.Single(registry.ManagedPanelIds.ToList());
    }
}
