using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Serialization;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.PlayMode;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Animations;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Tests.Editor.Inspector;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// What the editor does around a clip document (ADR-0557): the title, the question before closing, a second opening, a
/// reimport, a save during Play. The editor is not constructed; the clip goes through its real file and asset loader.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameEditorAnimationClipWiringTests : IDisposable
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-clip-wiring-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _clipId = Guid.NewGuid();
    private readonly Guid _skeletonId = Guid.NewGuid();
    private readonly UninitializedGameEditor _editor = new();
    private readonly AssetContentManager _assets;
    private readonly AnimationClipPreviewPanel _document;
    private readonly string _panelId;
    private readonly EditorHistoryContext _context;
    private readonly Dictionary<Guid, AssetInfo> _infos;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly MGWindow _window;

    public GameEditorAnimationClipWiringTests()
    {
        Directory.CreateDirectory(_directory);
        EngineEnvironment.ProjectPath = _directory;
        _panelId = $"{EditorPanelIds.AnimationClipAssetDocumentPrefix}{_clipId:N}";
        _context = new EditorHistoryContext(EditorHistoryContextKind.AnimationClip, _panelId);
        File.WriteAllText(FileOf("Walk"), ClipDocument().ToString());

        _infos = new Dictionary<Guid, AssetInfo>
        {
            [_skeletonId] = new AssetInfo(_skeletonId) { Name = "Skeleton", FileName = "Hero.skeleton" },
            [_clipId] = new AssetInfo(_clipId) { Name = "Walk", FileName = "Walk.skeletonAnim" },
        };
        _assets = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _directory, id => _infos.GetValueOrDefault(id)),
        };
        _assets.RegisterAssetLoader(typeof(SkeletonDefinition), new FixedLoader(
            new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) })));
        _assets.RegisterAssetLoader(typeof(AnimationClip), new AnimationClipLoader());

        // Every table of documents of the editor, empty: the editor was not constructed.
        foreach (FieldInfo field in typeof(GameEditor).GetFields(Members))
        {
            if (field.FieldType.IsGenericType && (field.FieldType.GetGenericTypeDefinition() == typeof(Dictionary<,>)
                                                 || field.FieldType.GetGenericTypeDefinition() == typeof(HashSet<>)))
            {
                field.SetValue(_editor.Instance, Activator.CreateInstance(field.FieldType));
            }
        }

        _editor.Set("_editorDirtyState", EditorDirtyStateService.Current);
        object runtime = Get(_editor.Instance, "_editorRuntime");
        SetField(typeof(CasaEngineGame), runtime, "<AssetContentManager>k__BackingField", _assets);
        SetField(typeof(CasaEngineGame), runtime, "_materialDependencyIndex",
            Activator.CreateInstance(typeof(CasaEngineGame).GetField("_materialDependencyIndex", Members)!.FieldType, nonPublic: true)!);

        var (desktop, uiRuntime) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        _runtime = uiRuntime;
        _window = window;
        _document = new AnimationClipPreviewPanel(window, null, (HostedEditorGameAdapter)runtime);
        _document.SetHistoryContextId(_panelId);
        window.SetContent(_document.CreateInspectorContent());

        // A preview world already there: building one needs a game with its physics, and the document only asks that it exists.
        object driver = typeof(AnimationClipPreviewPanel).GetField("_previewWorldDriver", Members)!.GetValue(_document)!;
        SetField(driver.GetType(), driver, "<World>k__BackingField", new CasaEngine.Framework.Scene.World.World { Name = "Preview" });
        _document.LoadAsset(ReadAsset("Walk"), FileOf("Walk"));
        Table<AnimationClipPreviewPanel>("_animationClipPreviewPanels")[_panelId] = _document;
        Table<string>("_animationClipPreviewPanelTitles")[_panelId] = "Walk";
        EditorHistoryService.Current.SetActiveContext(_context);
    }

    public void Dispose()
    {
        _document.Dispose();
        EditorHistoryService.Current.Remove(_context);
        EditorHistoryService.Current.Deactivate();
        EditorDirtyStateService.Current.Remove(_context);
        AssetCatalog.RemoveInternal(_clipId, out _);
        _editor.Dispose();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void TheTitleIsMarkedFromTheFirstChangeToTheSave()
    {
        Assert.Equal("Walk", Title());

        Add("Step");
        Assert.Equal("Walk *", Title());

        Assert.True((bool)Call("TrySaveAnimationClipDocument", _panelId, _document)!);
        Assert.Equal("Walk", Title());
        Assert.Contains("Step", File.ReadAllText(FileOf("Walk")));
    }

    [Fact]
    public void AModifiedClipIsAskedAboutBeforeClosingAndQuitting()
    {
        Assert.False((bool)Call("IsDocumentModifiedBeforeClose", _panelId)!);
        Add("Step");

        Assert.True((bool)Call("IsDocumentAskedBeforeClose", _panelId)!);
        Assert.True((bool)Call("IsDocumentModifiedBeforeClose", _panelId)!);
        // The list of the question asked when the editor quits or another project opens, the world left out.
        var documents = new List<EditorSavableDocument>();
        Call("CollectSavableDocuments", documents, false);
        Assert.Equal(new[] { "Animation Clip: Walk" }, ModifiedDocuments.GetModifiedTitles(documents));
        Assert.True((bool)Call("TrySaveDocumentBeforeClose", _panelId)!);
        Assert.False((bool)Call("IsDocumentModifiedBeforeClose", _panelId)!);
    }

    [Fact]
    public void AModifiedClipOpenedAgainKeepsItsChanges()
    {
        Add("Step");

        Call("LoadAnimationClipDocument", _panelId, _document, ReadAsset("Walk"), FileOf("Walk"));

        Assert.Equal("Step", Assert.Single(_document.ClipEvents).EventName);
        Assert.True(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void AnUnmodifiedClipOpenedAgainReadsItsFile()
    {
        WriteEvent("Walk", "FromFile");

        Call("LoadAnimationClipDocument", _panelId, _document, ReadAsset("Walk"), FileOf("Walk"));

        Assert.Equal("FromFile", Assert.Single(_document.ClipEvents).EventName);
    }

    [Fact]
    public void ARenamedAssetIsSavedUnderTheNameTheCatalogGivesIt()
    {
        File.Move(FileOf("Walk"), FileOf("Stroll"));
        AssetCatalog.AddInternal(_clipId, "Stroll", "Stroll.skeletonAnim");
        Add("Step");

        Assert.True(_document.TrySaveDocument(out string error), error);

        Assert.False(File.Exists(FileOf("Walk")));
        Assert.Contains("Step", File.ReadAllText(FileOf("Stroll")));
    }

    [Fact]
    public void AModifiedClipIsNamedToAReimport()
    {
        Assert.Empty(ReimportModifiedDocuments());

        Add("Step");

        Assert.Equal(("Walk", FileOf("Walk")), Assert.Single(ReimportModifiedDocuments()));
    }

    [Fact]
    public void AValueBeingTypedIsAChangeForAReimport()
    {
        Add("Step");
        Assert.True(_document.TrySaveDocument(out string error), error);
        EditorDirtyStateService.Current.MarkSaved(_context);
        _document.SelectEvents(new[] { _document.EditableEvents[0].Id });
        Assert.True(_document.Inspector.Tree.TryFind("event/name", out InspectorNode name));
        HeadlessUiTestHarness.AdvanceFrame(_runtime, _window.Desktop, 0);
        HeadlessUiTestHarness.AdvanceFrame(_runtime, _window.Desktop, 16);
        Assert.True(_document.Inspector.TryGetRow(name, out InspectorRow row));
        InspectorAdoptionAssert.TypeWithoutEnter(row.Editor, "Stomp");

        Assert.Single(ReimportModifiedDocuments());
        Assert.Equal("Stomp", _document.ClipEvents[0].EventName);
    }

    [Fact]
    public void AReimportedClipIsReadAgainByItsUnmodifiedDocument()
    {
        WriteEvent("Walk", "Reimported");
        ShowPreviewModel();

        Call("ReloadModelAssets", (IReadOnlyCollection<Guid>)new[] { _clipId });

        Assert.Equal("Reimported", Assert.Single(_document.ClipEvents).EventName);
    }

    [Fact]
    public void ASaveKeepsTheHistoryOverTheReloadItAsksFor()
    {
        ShowPreviewModel();
        Add("Step");

        Assert.True((bool)Call("TrySaveAnimationClipDocument", _panelId, _document)!);

        Assert.Equal("Step", Assert.Single(_document.ClipEvents).EventName);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Empty(_document.ClipEvents);
    }

    [Fact]
    public void ASaveTakesTheNewEventsToTheLoadedClip()
    {
        using var before = _assets.Acquire<AnimationClip>(_clipId);
        Add("Step");

        Assert.True((bool)Call("TrySaveAnimationClipDocument", _panelId, _document)!);

        using var after = _assets.Acquire<AnimationClip>(_clipId);
        Assert.Equal("Step", after.Asset.EventTrack!.GetKeyframe(0).EventName);
    }

    [Fact]
    public void ASaveDuringPlayReloadsTheClipWhenTheSessionEnds()
    {
        var controller = (EditorPlaySessionController)RuntimeHelpers.GetUninitializedObject(typeof(EditorPlaySessionController));
        SetField(typeof(EditorPlaySessionController), controller, "_host",
            RuntimeHelpers.GetUninitializedObject(typeof(EditorPlaySessionController).GetField("_host", Members)!.FieldType));
        _editor.Set("_playSessionController", controller);
        using var before = _assets.Acquire<AnimationClip>(_clipId);
        Add("Step");

        Assert.True((bool)Call("TrySaveAnimationClipDocument", _panelId, _document)!);
        using (var during = _assets.Acquire<AnimationClip>(_clipId))
        {
            Assert.Same(before.Asset, during.Asset);
        }

        _editor.Set("_playSessionController", null);
        Call("OnPlaySessionStopped");

        using var after = _assets.Acquire<AnimationClip>(_clipId);
        Assert.Equal("Step", after.Asset.EventTrack!.GetKeyframe(0).EventName);
    }

    private string FileOf(string name) => Path.Combine(_directory, name + ".skeletonAnim");

    private JObject ClipDocument() => new()
    {
        ["id"] = _clipId.ToString(),
        ["name"] = "Walk",
        ["skeleton_asset_id"] = _skeletonId.ToString(),
        ["duration_seconds"] = 2.0,
        ["joint_tracks"] = new JArray(),
    };

    private void WriteEvent(string clip, string eventName)
    {
        JObject document = ClipDocument();
        document["events"] = new JArray(AnimationEventAssetJsonWriter.Save(new AnimationEventAsset(0.5f, eventName)));
        File.WriteAllText(FileOf(clip), document.ToString());
    }

    private AnimationClipAsset ReadAsset(string clip)
    {
        var asset = new AnimationClipAsset();
        asset.Load(JsonHelper.ParseObject(File.ReadAllText(FileOf(clip))));
        return asset;
    }

    private void Add(string eventName)
        => _document.ApplyEventEdit("Add event", AnimationEventListEdits.Insert(
            _document.EditableEvents, new[] { new AnimationEventAsset(0.5f, eventName) }, 0.5f, 2f));

    // What a preview with a character holds, which the reload of a document asks for; there is no graphics device here.
    private void ShowPreviewModel()
        => SetField(typeof(AnimationClipPreviewPanel), _document, "_resolvedPreviewMeshAssetInfo",
            new AssetInfo(Guid.NewGuid()) { Name = "Model", FileName = "Hero.model" });

    private string Title() => (string)Call("GetAnimationClipDocumentTitle", _panelId)!;

    private (string Title, string FullPath)[] ReimportModifiedDocuments()
        => ((ModelReimportHost)Call("CreateModelReimportHost")!).ModifiedDocuments().ToArray();

    private Dictionary<string, T> Table<T>(string field) => (Dictionary<string, T>)Get(_editor.Instance, field);

    private object? Call(string method, params object[] arguments)
        => typeof(GameEditor).GetMethods(Members)
            .Single(info => info.Name == method && info.GetParameters().Length == arguments.Length)
            .Invoke(_editor.Instance, arguments);

    private static object Get(GameEditor editor, string field) => typeof(GameEditor).GetField(field, Members)!.GetValue(editor)!;

    private static void SetField(Type type, object target, string field, object value) => type.GetField(field, Members)!.SetValue(target, value);

    private sealed class FixedLoader : IAssetLoader
    {
        private readonly object _asset;

        public FixedLoader(object asset) => _asset = asset;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => _asset;

        public bool IsFileSupported(string fileName) => true;
    }
}
