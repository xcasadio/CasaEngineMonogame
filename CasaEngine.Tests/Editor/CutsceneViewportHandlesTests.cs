#nullable enable
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Editor.ViewportHandles.Cutscenes;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Tests.ContentBrowser;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0638: the handles of a <c>FollowPath</c> in the preview of its cutscene, without any graphics object.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneViewportHandlesTests : IDisposable
{
    private const string ContextId = CasaEngine.Editor.Workspaces.EditorPanelIds.CutsceneAssetDocumentPrefix + "handles";

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Cutscene, ContextId);

    private readonly string _projectDirectory;
    private readonly string _previousProjectPath;
    private readonly CutsceneAssetInspectorPanel _panel;
    private readonly CutsceneViewportHandles _handles;
    private int _documentChanges;

    public CutsceneViewportHandlesTests()
    {
        _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-cutscene-handles-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_projectDirectory);
        _previousProjectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();

        var points = new JArray
        {
            Point(0, 0, 0, 0), Point(1, 2, 0, 0), Point(3, 2, 0, 4),
        };
        var document = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Walk",
            ["type"] = "CutsceneAsset",
            ["version"] = CutsceneAsset.CurrentVersion,
            ["schema_version"] = CutsceneAsset.CurrentVersion,
            ["root_action"] = new JObject { ["type"] = "FollowPath", ["entity"] = "hero", ["points"] = points },
        };
        string fullPath = Path.Combine(_projectDirectory, "Walk.cutscene");
        File.WriteAllText(fullPath, document.ToString());
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(fullPath, out var session));

        var harness = ContentBrowserViewTestHarness.Create(900, 900);
        _panel = new CutsceneAssetInspectorPanel(harness.Window);
        _panel.SetHistoryContextId(ContextId);
        EditorHistoryService.Current.SetActiveContext(Context);
        _panel.LoadAsset(session!, fullPath);
        _handles = new CutsceneViewportHandles(_panel, EditorHistoryService.Current);
        _panel.DocumentChanged += _ => _documentChanges++;
    }

    public void Dispose()
    {
        _handles.Dispose();
        _panel.Dispose();
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EditorDirtyStateService.Current.Remove(Context);
        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();
        try
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is harmless.
        }
    }

    private static JObject Point(float time, float x, float y, float z)
        => new() { ["time"] = time, ["position"] = new JObject { ["x"] = x, ["y"] = y, ["z"] = z } };

    private FollowPathCutsceneActionData Path_ => (FollowPathCutsceneActionData)_panel.Session!.Asset.RootAction!;

    private CutsceneMovementKey Key(int index) => new(Path_, CutsceneMovementKeyKind.Point, index);

    private void Show()
    {
        Assert.True(_panel.SelectAction(Path_));
        _handles.Refresh(true);
    }

    private bool StartDrag(int index)
    {
        Assert.True(_panel.SelectKey(Key(index)));
        _handles.Refresh(true);
        Assert.True(_handles.TryGetSelectedHandle(out var target, out var handle));
        return _handles.Session.Arm(target!, handle.Id);
    }

    [Fact]
    public void TheChosenFollowPath_ShowsItsPointsItsSegmentsAndItsTimeMarks()
    {
        _handles.Refresh(true);
        Assert.Empty(_handles.Items);

        Show();

        Assert.Equal(new[] { Vector3.Zero, new Vector3(2, 0, 0), new Vector3(2, 0, 4) }, _handles.Items.Select(item => item.Handle.WorldPosition));
        Assert.All(_handles.Items, item => Assert.True(item.Handle.CanMove));
        Assert.Equal(2, _handles.Lines.Count);
        // Every 0.1 s between 0 and 3 s, the ends excluded: they are points.
        Assert.Equal(29, _handles.Marks.Count);
        Assert.Equal(new Vector3(0.2f, 0, 0), _handles.Marks[0]);
    }

    [Fact]
    public void ADrag_MovesTheDrawnPathOnly_ThenWritesOneEntryThatReplaysOnce()
    {
        Show();
        Assert.True(StartDrag(1));

        Assert.True(_handles.Session.Move(new Vector3(0, 0, 1)));
        Assert.True(_handles.Session.Move(new Vector3(0, 0, 2.5f)));
        _handles.Refresh(true);

        Assert.Equal(new Vector3(2, 0, 2.5f), _handles.Items[1].Handle.WorldPosition);
        Assert.Equal(new Vector3(2, 0, 2.5f), _handles.Lines[0].End);
        Assert.Equal(new Vector3(2, 0, 0), Path_.Points[1].Position);
        Assert.Equal(0, _documentChanges);

        Assert.True(_handles.Session.Commit());
        _handles.Refresh(true);

        Assert.Equal(new Vector3(2, 0, 2.5f), Path_.Points[1].Position);
        Assert.Equal(1, _documentChanges);
        Assert.Equal(Key(1), _panel.SelectedKey);
        Assert.Equal(FollowPathHandleContent.Point(1), _handles.Selection.Handle);

        EditorHistoryService.Current.Undo();
        _handles.Refresh(true);

        Assert.Equal(new Vector3(2, 0, 0), Path_.Points[1].Position);
        Assert.Equal(new Vector3(2, 0, 0), _handles.Items[1].Handle.WorldPosition);
        Assert.Equal(2, _documentChanges);
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
        Assert.False(_panel.IsDirty);
    }

    [Fact]
    public void ACancelledDrag_LeavesTheDocumentAndTheHistoryAsBefore()
    {
        Show();
        Assert.True(StartDrag(1));
        _handles.Session.Move(new Vector3(0, 0, 2));

        _handles.Session.Cancel();
        _handles.Refresh(true);

        Assert.Equal(new Vector3(2, 0, 0), Path_.Points[1].Position);
        Assert.Equal(new Vector3(2, 0, 0), _handles.Items[1].Handle.WorldPosition);
        Assert.Equal(0, _documentChanges);
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
    }

    [Fact]
    public void TheChosenKeyAndTheSelectedHandle_FollowEachOther()
    {
        Show();

        _panel.SelectKey(Key(2));
        Assert.Equal(FollowPathHandleContent.Point(2), _handles.Selection.Handle);

        _handles.Selection.Select(_handles.Items[0].Target, FollowPathHandleContent.Point(0));
        Assert.Equal(Key(0), _panel.SelectedKey);

        _handles.Selection.Clear();
        Assert.Null(_panel.SelectedKey);

        _panel.SelectKey(Key(1));
        _panel.SelectAction(null);
        _handles.Refresh(true);
        Assert.False(_handles.Selection.HasHandle);
        Assert.Empty(_handles.Items);
        Assert.Empty(_handles.Lines);
        Assert.Empty(_handles.Marks);
    }

    [Fact]
    public void WhenTheViewCannotShowHandles_NothingIsShown_AndAGestureEnds()
    {
        Show();
        Assert.True(StartDrag(1));
        _handles.Session.Move(new Vector3(0, 0, 2));

        _handles.Refresh(false);

        Assert.Empty(_handles.Items);
        Assert.Empty(_handles.Lines);
        Assert.False(_handles.Session.IsActive);
        Assert.False(_handles.TryGetSelectedHandle(out _, out _));
        Assert.Equal(Key(1), _panel.SelectedKey);
        _handles.Refresh(true);
        Assert.Equal(new Vector3(2, 0, 0), _handles.Items[1].Handle.WorldPosition);
    }

    [Fact]
    public void WhenNothingChanges_ARefreshFillsNothing_AndAllocatesNothing()
    {
        Show();
        int collections = _handles.CollectionCount;
        _handles.Refresh(true);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int index = 0; index < 1000; index++)
        {
            _handles.Refresh(true);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(collections, _handles.CollectionCount);
    }

    [Theory]
    [InlineData(true, false, true, false, true, true)]
    [InlineData(true, false, true, false, false, false)]
    [InlineData(true, false, true, true, true, false)]
    [InlineData(true, true, true, false, true, false)]
    public void APreview_TakesHandlesOnlyWithItsOwnSource_AndNeverThroughTheWorldCamera(
        bool requested, bool playing, bool preview, bool camera, bool ownSource, bool expected)
        => Assert.Equal(expected, ViewportHandleRules.AreHandlesAvailable(requested, playing, preview, camera, ownSource));
}
