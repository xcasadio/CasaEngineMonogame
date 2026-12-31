using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A document that left the docked tree (floating window, auto-hidden strip) is still the document of its asset.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DetachedDocumentTests : IDisposable
{
    private const string RelativeFile = "Main.audioMixer";

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-detached-document-" + Guid.NewGuid().ToString("N"));
    private readonly UninitializedGameEditor _editor = new();
    private readonly MGDockHost _dockHost;
    private readonly DockTabGroupNode _documents = new() { IsDocumentArea = true };
    private readonly string _fullPath;
    private readonly string _panelId;

    public DetachedDocumentTests()
    {
        Directory.CreateDirectory(_directory);
        EngineEnvironment.ProjectPath = _directory;
        AssetCatalog.ClearInternal();

        var asset = AudioMixerAsset.CreateDefault("Main");
        asset.FileName = RelativeFile;
        AssetCatalog.AddInternal(new AssetInfo(asset.Id) { Name = "Main", FileName = RelativeFile });
        EditorAssetWriterService.SaveAsset(RelativeFile, asset, EditorAssetSaveSource.AudioMixerEditorPanel);
        _fullPath = Path.Combine(_directory, RelativeFile);
        _panelId = $"{EditorPanelIds.AudioMixerAssetDocumentPrefix}{asset.Id:N}";

        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 480);
        _documents.AddPanel(new DockPanelNode("world") { Title = "World" }, -1);
        _dockHost = new MGDockHost(window) { LayoutModel = new DockLayoutModel(_documents) };
        window.SetContent(_dockHost);

        _editor.PrepareUpdate();
        _editor.Set("_mainWindow", window);
        _editor.Set("_dockHost", _dockHost);
        _editor.Set("_editorDirtyState", EditorDirtyStateService.Current);
    }

    public void Dispose()
    {
        var context = new EditorHistoryContext(EditorHistoryContextKind.AudioMixer, _panelId);
        EditorHistoryService.Current.Remove(context);
        EditorHistoryService.Current.Deactivate();
        EditorDirtyStateService.Current.Remove(context);
        _editor.Dispose();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void Opening_A_Floating_Document_Again_Keeps_One_Tab_And_Brings_It_To_The_Front()
    {
        Open();
        var panel = _documents.Panels.Single(node => node.Id == _panelId);
        var window = _dockHost.CreateFloatingWindow(panel, 10, 10);
        window.GroupNode.AddPanel(new DockPanelNode("other") { Title = "Other" }, -1);
        window.GroupNode.SetActivePanel("other");

        Open();

        Assert.Single(AllPanels(), node => node.Id == _panelId);
        Assert.Equal(_panelId, window.GroupNode.ActivePanelId);
    }

    [Fact]
    public void Opening_An_Auto_Hidden_Document_Again_Keeps_One_Tab()
    {
        Open();
        var panel = _documents.Panels.Single(node => node.Id == _panelId);
        DockOperation.RemovePanel(_dockHost.LayoutModel, panel);
        _dockHost.LayoutModel.AddToAutoHide(panel, AutoHideSide.Left);

        Open();

        Assert.Single(AllPanels(), node => node.Id == _panelId);
    }

    [Fact]
    public void A_Modified_Floating_Document_Shows_The_Mark_In_Its_Title()
    {
        Open();
        var panel = _documents.Panels.Single(node => node.Id == _panelId);
        _dockHost.CreateFloatingWindow(panel, 10, 10);

        Modify();

        Assert.EndsWith(" *", panel.Title);
    }

    private void Open() => Assert.True((bool)_editor.Call("TryOpenAudioMixerAsset", _fullPath)!);

    private void Modify()
    {
        var panels = (Dictionary<string, AudioMixerPanel>)_editor.Get("_audioMixerPanels")!;
        Assert.True(panels[_panelId].Document!.TryAddBus("Narration", null, out string error), error);
    }

    private IEnumerable<DockPanelNode> AllPanels()
        => _dockHost.LayoutModel.GetAllTabGroups().SelectMany(group => group.Panels)
            .Concat(_dockHost.LayoutModel.GetAllAutoHidePanels())
            .Concat(_dockHost.FloatingWindows.SelectMany(floating => floating.GroupNode.Panels));
}
