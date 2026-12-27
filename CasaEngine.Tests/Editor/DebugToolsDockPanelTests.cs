using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The "Debug Tools" panel of the editor, over the registry of the game it hosts.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class DebugToolsDockPanelTests
{
    private const string NoSession = "No play session is running.";

    [Fact]
    public void ItSaysWhyAToolIsUnavailable_AndShowsAToolOfTheGameForTheLengthOfItsSession()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorPreview);
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop(800, 600);
        var window = new MGWindow(desktop, 0, 0, 500, 560);
        var panel = new DebugToolsDockPanel(window, () => rig.Game.DebugTools);
        window.SetContent(panel.CreateContent());
        desktop.Windows.Add(window);
        int time = 0;

        void Frame()
        {
            panel.Update();
            HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, time += 16);
        }

        string[] Titles() => panel.Inspector.VisibleNodes.Select(node => node.DisplayName).ToArray();

        IInspectorProperty FreeCamera() => (IInspectorProperty)panel.Inspector.VisibleNodes
            .Single(node => node.DisplayName == "Free camera").Property;

        Frame();
        Assert.False(FreeCamera().IsEnabled);
        Assert.Equal(NoSession, FreeCamera().ErrorMessage);

        rig.Game.BeginGameSession(new HeadlessGameRig.StandInHost(HeadlessGameRig.NewView("Host")));
        rig.Game.DebugTools.Register(new DebugToggle("game.own", "Own tool", "Game", "Added by a game.", () => false, _ => { }));
        Frame();
        Assert.True(FreeCamera().IsEnabled);
        Assert.Contains("Own tool", Titles());

        rig.Game.EndGameSession();
        Frame();
        Assert.DoesNotContain("Own tool", Titles());
        Assert.Equal(NoSession, FreeCamera().ErrorMessage);
    }

    [Fact]
    public void WithoutAGame_ItIsEmpty()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(800, 600);
        var panel = new DebugToolsDockPanel(new MGWindow(desktop, 0, 0, 500, 560), () => null);

        panel.CreateContent();
        panel.Update();

        Assert.Null(panel.Inspector);
    }
}
