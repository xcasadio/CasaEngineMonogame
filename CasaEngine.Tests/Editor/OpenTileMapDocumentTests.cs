#nullable enable

using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Opening a tile map that is already open shows its tab: the document is not loaded a second time.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class OpenTileMapDocumentTests : IDisposable
{
    private const string RelativeFile = "Level.tileMap";

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly EditorDocumentContext _previousDocument = EditorContextService.Current.ActiveDocument;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-open-tilemap-" + Guid.NewGuid().ToString("N"));
    private readonly UninitializedGameEditor _editor = new();
    private readonly DockTabGroupNode _documents = new() { IsDocumentArea = true };
    private readonly Guid _assetId;

    public OpenTileMapDocumentTests()
    {
        Directory.CreateDirectory(_directory);
        EngineEnvironment.ProjectPath = _directory;
        AssetCatalog.ClearInternal();

        _assetId = Guid.NewGuid();
        AssetCatalog.AddInternal(new AssetInfo(_assetId) { Name = "Level", FileName = RelativeFile });
        File.WriteAllText(Path.Combine(_directory, RelativeFile),
            $$"""{ "id": "{{_assetId}}", "name": "Level", "map_size": { "w": 1, "h": 1 }, "tile_set_asset_ids": ["{{Guid.NewGuid()}}"], "layers": [] }""");

        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 480);
        _documents.AddPanel(new DockPanelNode("world") { Title = "World" }, -1);
        var dockHost = new MGDockHost(window) { LayoutModel = new DockLayoutModel(_documents) };
        window.SetContent(dockHost);

        _editor.PrepareUpdate();
        _editor.Set("_mainWindow", window);
        _editor.Set("_dockHost", dockHost);
        _editor.Set("_editorDirtyState", EditorDirtyStateService.Current);
    }

    [Fact]
    public void OpeningItAgain_KeepsTheOpenDocumentAndShowsItsTab()
    {
        string panelId = $"{EditorPanelIds.TileMapAssetDocumentPrefix}{_assetId:N}";
        var panel = new TileMapEditorPanel(null, null, null);
        var held = new TileMapData { Name = "Level" };
        // Loading a map needs a hosted game: what the document holds is set directly.
        typeof(TileMapEditorPanel).GetField("_tileMapData", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(panel, held);
        ((Dictionary<string, TileMapEditorPanel>)_editor.Get("_tileMapEditorPanels")!).Add(panelId, panel);
        _documents.AddPanel(new DockPanelNode(panelId) { Title = "Level" }, -1);
        _documents.SetActivePanel("world");

        Assert.Equal(true, _editor.Call("TryOpenTileMapAsset", Path.Combine(_directory, RelativeFile)));

        Assert.Same(held, panel.LoadedTileMap);
        Assert.Equal(panelId, _documents.ActivePanelId);
    }

    public void Dispose()
    {
        EditorContextService.Current.SetActiveDocument(_previousDocument);
        EditorHistoryService.Current.Deactivate();
        _editor.Dispose();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();
        Directory.Delete(_directory, recursive: true);
    }
}
