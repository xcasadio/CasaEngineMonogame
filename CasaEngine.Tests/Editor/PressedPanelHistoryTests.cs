#nullable enable

using CasaEngine.Editor;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Undo and redo follow the panel the author presses in, also when its tab was shown without ever being activated.</summary>
public sealed class PressedPanelHistoryTests : IDisposable
{
    private readonly UninitializedGameEditor _editor = new();
    private readonly EditorDocumentContext _previousDocument = EditorContextService.Current.ActiveDocument;
    private readonly Dictionary<string, MGButton> _pressed = new();
    private readonly MGWindow _window;

    public PressedPanelHistoryTests()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        _window = new MGWindow(desktop, 0, 0, 640, 480);

        var documents = new DockTabGroupNode { IsDocumentArea = true };
        documents.AddPanel(Panel(EditorPanelIds.WorldViewport), -1);
        var bottom = new DockTabGroupNode();
        bottom.AddPanel(Panel(EditorPanelIds.ContentBrowser), -1);
        bottom.AddPanel(Panel(EditorPanelIds.Output), -1);
        var root = new DockSplitNode { Orientation = Orientation.Vertical, FirstChild = documents, SecondChild = bottom };
        var layout = new DockLayoutModel(root);
        var floating = new DockTabGroupNode();
        floating.AddPanel(Panel(EditorPanelIds.Hierarchy), -1);
        layout.AddFloatingGroup(new DockFloatingGroup(floating, 10, 10, 200, 200));
        layout.AddToAutoHide(Panel(EditorPanelIds.Inspector), AutoHideSide.Right);
        var dockHost = new MGDockHost(_window) { LayoutModel = layout };
        _window.SetContent(dockHost);

        _editor.Set("_dockHost", dockHost);
        EditorContextService.Current.SetActiveDocument(new EditorDocumentContext(EditorDocumentKind.World, EditorPanelIds.WorldViewport, "World"));
        EditorHistoryService.Current.SetActiveContext(World);
    }

    private static EditorHistoryContext World { get; } = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    [Fact]
    public void APressInTheContentBrowser_GivesItTheHistory_AndOneInTheViewportGivesItBack()
    {
        Press(EditorPanelIds.ContentBrowser);
        Assert.Equal(EditorHistoryContext.ContentBrowser, EditorHistoryService.Current.ActiveContext);

        Press(EditorPanelIds.WorldViewport);
        Assert.Equal(World, EditorHistoryService.Current.ActiveContext);
    }

    [Theory]
    [InlineData(EditorPanelIds.Hierarchy)]
    [InlineData(EditorPanelIds.Inspector)]
    public void APressInAFloatingOrHiddenPanel_GivesTheHistoryBackToTheWorld(string panelId)
    {
        Press(EditorPanelIds.ContentBrowser);

        Press(panelId);

        Assert.Equal(World, EditorHistoryService.Current.ActiveContext);
    }

    [Fact]
    public void APressElsewhere_LeavesTheHistoryWhereItIs()
    {
        Press(EditorPanelIds.ContentBrowser);

        // The logs have no history of their own, and the menu bar and the dialogs are in no panel.
        Press(EditorPanelIds.Output);
        _editor.Call("FollowPressedElement", new MGButton(_window, _ => { }));

        Assert.Equal(EditorHistoryContext.ContentBrowser, EditorHistoryService.Current.ActiveContext);
    }

    public void Dispose()
    {
        EditorContextService.Current.SetActiveDocument(_previousDocument);
        EditorHistoryService.Current.Deactivate();
        _editor.Dispose();
    }

    private void Press(string panelId) => _editor.Call("FollowPressedElement", _pressed[panelId]);

    // A button inside the content of the panel, as the author presses something in it and not the panel itself.
    private DockPanelNode Panel(string panelId)
    {
        var content = new MGStackPanel(_window, Orientation.Vertical);
        _pressed[panelId] = new MGButton(_window, _ => { });
        content.TryAddChild(_pressed[panelId]);
        var node = new DockPanelNode(panelId) { Title = panelId, ContentFactory = () => content };
        node.GetOrCreateContent();
        return node;
    }
}
