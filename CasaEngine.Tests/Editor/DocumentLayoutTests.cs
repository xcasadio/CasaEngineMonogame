using System.Collections;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Loading a saved layout gives every document its content back and keeps the documents that are open.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DocumentLayoutTests : IDisposable
{
    private const string RelativeFile = "Main.audioMixer";

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-document-layout-" + Guid.NewGuid().ToString("N"));
    private readonly UninitializedGameEditor _editor = new();
    private readonly MGWindow _window;
    private readonly MGDockHost _dockHost;
    private readonly DockTabGroupNode _documents = new() { IsDocumentArea = true };
    private readonly string _fullPath;
    private readonly string _panelId;

    public DocumentLayoutTests()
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
        _window = new MGWindow(desktop, 0, 0, 640, 480);
        _documents.AddPanel(new DockPanelNode("world") { Title = "World" }, -1);
        _dockHost = new MGDockHost(_window) { LayoutModel = new DockLayoutModel(_documents) };
        _window.SetContent(_dockHost);

        _editor.PrepareUpdate();
        _editor.Set("_mainWindow", _window);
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

    [Theory]
    [InlineData(EditorPanelIds.UIScreenDocumentPrefix, "_screenPreviewPanels", typeof(UIScreenPreviewPanel), "CreateContent")]
    [InlineData(EditorPanelIds.AnimationClipAssetDocumentPrefix, "_animationClipPreviewPanels", typeof(AnimationClipPreviewPanel), "CreateContent")]
    [InlineData(EditorPanelIds.CutsceneAssetDocumentPrefix, "_cutsceneInspectorPanels", typeof(CutsceneAssetInspectorPanel), "CreateContent")]
    [InlineData(EditorPanelIds.EntityAssetDocumentPrefix, "_entityAssetEditorPanels", typeof(EntityAssetEditorPanel), "CreateContent")]
    [InlineData(EditorPanelIds.TileMapAssetDocumentPrefix, "_tileMapEditorPanels", typeof(TileMapEditorPanel), "CreateContent")]
    [InlineData(EditorPanelIds.AudioMixerAssetDocumentPrefix, "_audioMixerPanels", typeof(AudioMixerPanel), "CreateContent")]
    [InlineData(EditorPanelIds.SpriteAssetDocumentPrefix, "_spriteInspectorPanels", typeof(SpriteAssetInspectorPanel), "CreateDocumentContent")]
    [InlineData(EditorPanelIds.ParticleAssetDocumentPrefix, "_particleInspectorPanels", typeof(ParticleAssetInspectorPanel), "CreateWorkspaceContent")]
    [InlineData(EditorPanelIds.Animation2dAssetDocumentPrefix, "_animation2dInspectorPanels", typeof(Animation2dAssetInspectorPanel), "CreateContent")]
    [InlineData(EditorPanelIds.SoundAssetDocumentPrefix, "_soundInspectorPanels", typeof(SoundAssetInspectorPanel), "CreateContent")]
    [InlineData(EditorPanelIds.TextureAssetDocumentPrefix, "_textureDocumentPanels", typeof(TextureAssetDocumentPanel), "CreateContent")]
    [InlineData(EditorPanelIds.StaticModelAssetDocumentPrefix, "_staticModelDocumentPanels", typeof(StaticModelAssetDocumentPanel), "CreateContent")]
    [InlineData(EditorPanelIds.VisualEffectAssetDocumentPrefix, "_visualEffectDocumentPanels", typeof(VisualEffectAssetInspectorPanel), "CreateWorkspaceContent")]
    [InlineData(EditorPanelIds.AssetPreviewDocumentPrefix, "_assetPreviewPanels", typeof(AssetPreviewPanel), "CreateContent")]
    public void The_Content_Of_An_Open_Document_Comes_From_Its_Panel(string prefix, string table, Type panelType, string method)
    {
        var panel = RuntimeHelpers.GetUninitializedObject(panelType);
        GC.SuppressFinalize(panel);
        ((IDictionary)_editor.Get(table)!).Add(prefix + "layout-tests", panel);

        var factory = (Func<MGElement>)_editor.Call("GetPanelContentFactory", prefix + "layout-tests")!;

        Assert.Same(panel, factory.Target);
        Assert.Equal(method, factory.Method.Name);
    }

    [Fact]
    public void Loading_A_Layout_Opens_The_Documents_It_Names()
    {
        Open();
        string json = _dockHost.SaveLayoutToJson();
        Close();

        Load(json);

        var node = Assert.Single(AllPanels(), panel => panel.Id == _panelId);
        var mixer = ((Dictionary<string, AudioMixerPanel>)_editor.Get("_audioMixerPanels")!)[_panelId];
        Assert.Same(mixer.CreateContent(), node.GetOrCreateContent());
    }

    [Fact]
    public void Loading_A_Layout_Removes_The_Panel_Of_A_Document_Whose_File_Is_Gone()
    {
        Open();
        string json = _dockHost.SaveLayoutToJson();
        Close();
        File.Delete(_fullPath);

        Load(json);

        Assert.DoesNotContain(AllPanels(), panel => panel.Id == _panelId);
    }

    [Fact]
    public void Loading_A_Layout_Keeps_An_Open_Document_That_It_Does_Not_Name()
    {
        string json = _dockHost.SaveLayoutToJson();
        Open();
        var content = AllPanels().Single(panel => panel.Id == _panelId).GetOrCreateContent();

        Load(json);

        var node = Assert.Single(AllPanels(), panel => panel.Id == _panelId);
        Assert.Same(content, node.GetOrCreateContent());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Resetting_The_Layout_Keeps_A_Modified_Document_Docked_Or_Floating(bool floating)
    {
        Open();
        var panel = AllPanels().Single(node => node.Id == _panelId);
        var content = panel.GetOrCreateContent();
        if (floating)
        {
            _dockHost.CreateFloatingWindow(panel, 10, 10);
        }

        var mixer = ((Dictionary<string, AudioMixerPanel>)_editor.Get("_audioMixerPanels")!)[_panelId];
        Assert.True(mixer.Document!.TryAddBus("Narration", null, out string error), error);

        // The editor builds this registry from its graphics device; the default layout only needs the descriptors.
        _editor.Set("_panelRegistry", CreateDefaultLayoutRegistry());
        _editor.Call("ResetDockLayoutToDefault");
        _window.UpdateLayout(new Microsoft.Xna.Framework.Rectangle(0, 0, 640, 480));

        var node = Assert.Single(AllPanels(), kept => kept.Id == _panelId);
        Assert.Contains(node, _dockHost.LayoutModel.GetAllTabGroups().Single(group => group.IsDocumentArea).Panels);
        Assert.Empty(_dockHost.FloatingWindows);
        Assert.Same(content, node.GetOrCreateContent());
        Assert.EndsWith(" *", node.Title);
        Assert.True(mixer.IsDirty);
    }

    [Fact]
    public void A_Folder_That_Cannot_Be_Listed_Does_Not_Stop_The_Search_Of_A_Document()
    {
        var locked = new DirectoryInfo(Path.Combine(_directory, "Locked"));
        locked.Create();
        var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        var security = locked.GetAccessControl();
        security.AddAccessRule(rule);
        locked.SetAccessControl(security);
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => locked.GetFiles());

            Assert.Equal(_fullPath, FindDocumentFile(_fullPath));
        }
        finally
        {
            security.RemoveAccessRule(rule);
            locked.SetAccessControl(security);
        }
    }

    [Theory]
    [InlineData(".git")]
    [InlineData(".casaeditor")]
    public void The_Search_Of_A_Document_Does_Not_Enter_The_Folders_Of_Tools(string folder)
    {
        string file = Path.Combine(_directory, folder, "Hidden.audioMixer");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "{}");

        Assert.Null(FindDocumentFile(file));
    }

    /// <summary>The file of a document whose panel is keyed by its path.</summary>
    private static string? FindDocumentFile(string file)
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var key = (string)typeof(GameEditor).GetMethod("CreateAssetPreviewDocumentKey", flags)!.Invoke(null, [file])!;
        return (string?)typeof(GameEditor).GetMethod("FindDocumentFile", flags)!
            .Invoke(null, BindingFlags.DoNotWrapExceptions, null, [EditorPanelIds.TextureAssetDocumentPrefix + key, null], null);
    }

    [Fact]
    public void Loading_A_Layout_Removes_The_Panel_Of_A_Corrupted_Document()
    {
        Open();
        string json = _dockHost.SaveLayoutToJson();
        Close();
        File.WriteAllText(_fullPath, "{ not json");

        Load(json);

        Assert.DoesNotContain(AllPanels(), panel => panel.Id == _panelId);
    }

    // Opening this image throws in this editor, which is built without the fields its routes read.
    [Fact]
    public void A_Document_Whose_Opening_Throws_Does_Not_Stop_The_Layout()
    {
        string file = Path.Combine(_directory, "broken.png");
        File.WriteAllText(file, "not an image");
        var key = (string)typeof(GameEditor).GetMethod("CreateAssetPreviewDocumentKey", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [file])!;
        string textureId = EditorPanelIds.TextureAssetDocumentPrefix + key;
        Open();
        _documents.AddPanel(new DockPanelNode(textureId) { Title = "broken" }, -1);
        string json = _dockHost.SaveLayoutToJson();
        Close();
        _documents.RemovePanel(_documents.Panels.Single(panel => panel.Id == textureId));

        Load(json);

        Assert.DoesNotContain(AllPanels(), panel => panel.Id == textureId);
        Assert.Single(AllPanels(), panel => panel.Id == _panelId);
    }

    [Fact]
    public void The_Documents_Of_A_Project_Do_Not_Follow_Into_The_Next_One()
    {
        Open();
        _dockHost.PanelRemoved += (_, panel) => _editor.Call("ReleaseDocumentPanel", panel.Id);

        _editor.Call("CloseAllDocumentsOfCurrentProject");
        Load(_dockHost.SaveLayoutToJson());

        Assert.DoesNotContain(AllPanels(), panel => panel.Id == _panelId);
        Assert.Empty((IDictionary)_editor.Get("_audioMixerPanels")!);
    }

    // Besides the audio mixer, the sound is the kind whose panel opens without a graphics device.
    [Fact]
    public void Loading_A_Layout_Opens_A_Sound_Again_And_Its_Reload_Asks_The_Editor()
    {
        var asset = new SoundAsset { Name = "Other", FileName = "Other.sound" };
        AssetCatalog.AddInternal(new AssetInfo(asset.Id) { Name = "Other", FileName = asset.FileName });
        EditorAssetWriterService.SaveAsset(asset.FileName, asset, EditorAssetSaveSource.Unknown);
        _dockHost.PanelRemoved += (_, panel) => _editor.Call("ReleaseDocumentPanel", panel.Id);

        Assert.True((bool)_editor.Call("TryOpenEditorAsset", Path.Combine(_directory, asset.FileName))!);
        var opened = (Dictionary<string, SoundAssetInspectorPanel>)_editor.Get("_soundInspectorPanels")!;
        string panelId = opened.Keys.Single();
        string json = _dockHost.SaveLayoutToJson();
        _editor.Call("CloseAllDocumentsOfCurrentProject");
        Assert.Empty(opened);

        Load(json);

        Assert.Single(AllPanels(), panel => panel.Id == panelId);
        var reopened = opened[panelId];
        var asked = new List<EditorMessageBoxQueue.Request>();
        typeof(EditorMessageBoxes).GetField("_queue", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(_editor.MessageBoxes, new EditorMessageBoxQueue((request, _) => asked.Add(request)));
        reopened.AskDiscardChanges!(() => { });
        Assert.Contains("'Other.sound' has unsaved changes", Assert.Single(asked).Message);
        Assert.NotNull(reopened.IsModifiedSource);
    }

    private EditorPanelRegistry CreateDefaultLayoutRegistry()
    {
        string[] ids =
        [
            EditorPanelIds.WorldViewport, EditorPanelIds.Hierarchy, EditorPanelIds.Inspector,
            EditorPanelIds.Toolbox, EditorPanelIds.ContentBrowser, EditorPanelIds.Output,
        ];
        return new EditorPanelRegistry(ids.Select(id => new EditorPanelDescriptor
        {
            Id = id,
            Title = id,
            Kind = id == EditorPanelIds.WorldViewport ? EditorPanelKind.Document : EditorPanelKind.Tool,
            ContentFactory = () => new MGTextBlock(_window, id),
        }));
    }

    private void Open() => Assert.True((bool)_editor.Call("TryOpenAudioMixerAsset", _fullPath)!);

    private void Close()
    {
        Assert.True(_dockHost.ClosePanel(AllPanels().Single(panel => panel.Id == _panelId)));
        // The editor hooks this to the dock host when it creates it.
        _editor.Call("ReleaseDocumentPanel", _panelId);
    }

    private void Load(string json)
    {
        _editor.Call("ApplyPersistedDockLayout", json);
        _window.UpdateLayout(new Microsoft.Xna.Framework.Rectangle(0, 0, 640, 480));
    }

    private IEnumerable<DockPanelNode> AllPanels()
        => _dockHost.LayoutModel.GetAllTabGroups().SelectMany(group => group.Panels)
            .Concat(_dockHost.LayoutModel.GetAllAutoHidePanels())
            .Concat(_dockHost.FloatingWindows.SelectMany(floating => floating.GroupNode.Panels));
}
