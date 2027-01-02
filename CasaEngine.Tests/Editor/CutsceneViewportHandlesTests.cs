#nullable enable
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Editor.ViewportHandles.Cutscenes;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.ViewportHandles;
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
    public void AReplacedPreviewWorld_KeepsTheChosenKey()
    {
        Show();
        _panel.SelectKey(Key(1));

        ((IViewportHandleSource)_handles).WorldReplaced();

        Assert.Equal(Key(1), _panel.SelectedKey);
        Assert.Equal(FollowPathHandleContent.Point(1), _handles.Selection.Handle);
    }

    [Fact]
    public void WhileAddingPoints_NoGizmoTakesTheClickBesideThem()
    {
        Show();
        _panel.SelectKey(Key(1));
        var source = (IViewportHandleSource)_handles;
        Assert.False(source.HidesGizmo);

        _handles.SetAdding(true);

        Assert.True(source.HidesGizmo);
        Assert.True(source.CancelMode());
        Assert.False(source.HidesGizmo);
        Assert.Equal(Key(1), _panel.SelectedKey);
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

    private static bool PickAt(in Ray ray, float depth, string entityName, out Vector3 point)
    {
        point = new Vector3(ray.Position.X, ray.Position.Y, depth);
        return ray.Position.X < 100f;
    }

    private static Ray At(float x, float y) => new(new Vector3(x, y, 10f), Vector3.Forward);

    [Fact]
    public void WhileAdding_AClickBesideTheHandles_AppendsAPointOneSecondLaterAndChoosesIt()
    {
        _handles.PickGround = PickAt;
        Show();
        _handles.PickedBeside(At(5, 6));
        Assert.Equal(3, Path_.Points.Count);

        _handles.SetAdding(true);
        _handles.PickedBeside(At(5, 6));
        _handles.Refresh(true);

        Assert.Equal(4, Path_.Points.Count);
        Assert.Equal(4f, Path_.Points[3].Time);
        Assert.Equal(new Vector3(5, 6, 4), Path_.Points[3].Position);
        Assert.Equal(Key(3), _panel.SelectedKey);
        Assert.Equal(4, _handles.Items.Count);
        Assert.True(_handles.IsAdding);
        EditorHistoryService.Current.Undo();
        Assert.Equal(3, Path_.Points.Count);
    }

    [Fact]
    public void AClickThatMeetsNothing_AddsNoPoint_AndEscapeOrAnotherActionEndsTheMode()
    {
        _handles.PickGround = PickAt;
        Show();
        _handles.SetAdding(true);

        _handles.PickedBeside(At(500, 0));

        Assert.Equal(3, Path_.Points.Count);
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
        Assert.True(_handles.CancelMode());
        Assert.False(_handles.IsAdding);
        Assert.False(_handles.CancelMode());

        _handles.SetAdding(true);
        _panel.SelectAction(null);
        Assert.False(_handles.IsAdding);
        _handles.SetAdding(true);
        Assert.False(_handles.IsAdding);
    }

    [Fact]
    public void AKeyAddedAtThePlayhead_IsOnThePath_WhichDoesNotChange()
    {
        Show();
        var before = new CutscenePath();
        before.SetPoints(Path_.Points);
        _panel.SetPreviewSecondsForTests(2d);

        Assert.Null(_handles.AddKeyAtPlayhead());

        Assert.Equal(4, Path_.Points.Count);
        Assert.Equal(2f, Path_.Points[2].Time);
        Assert.Equal(new Vector3(2, 0, 2), Path_.Points[2].Position);
        Assert.Equal(Key(2), _panel.SelectedKey);
        var after = new CutscenePath();
        after.SetPoints(Path_.Points);
        for (int step = 0; step <= 30; step++)
        {
            Assert.True(Vector3.Distance(before.PositionAt(step / 10d), after.PositionAt(step / 10d)) < 1e-4f);
        }
    }

    [Theory]
    [InlineData(3.5d)]
    [InlineData(1d)]
    public void AKeyAtThePlayheadOutsideTheActionOrOnAPoint_IsRefused(double seconds)
    {
        Show();
        _panel.SetPreviewSecondsForTests(seconds);

        Assert.NotNull(_handles.AddKeyAtPlayhead());

        Assert.Equal(3, Path_.Points.Count);
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
    }

    [Fact]
    public void TheDeleteAction_RemovesTheChosenPoint_AndKeepsAPointChosen_NeverTheAction()
    {
        Show();
        _panel.SelectKey(Key(2));
        _handles.Refresh(true);

        for (int press = 0; press < 5; press++)
        {
            _handles.ExecuteAction(ViewportHandleAction.DeleteId);
            _handles.Refresh(true);
        }

        Assert.Same(Path_, _panel.SelectedAction);
        Assert.Single(Path_.Points);
        Assert.Equal(Key(0), _panel.SelectedKey);
    }

    private void Set(string key, object value)
    {
        var property = CutsceneActionPropertyEditor.GetProperties(Path_).Single(candidate => candidate.Key == key);
        Assert.Null(_panel.SetProperty(Path_, property, value));
        _handles.Refresh(true);
    }

    // Every end of a drawn line is a place the game goes through: the path it plays is CutscenePath with the same settings.
    private void AssertDrawnCurveIsThePlayedOne(IReadOnlyList<FollowPathPoint> points)
    {
        var played = new CutscenePath();
        played.SetPoints(points, Path_.Shape, Path_.Ease, Vector3.Up, Path_.TurnSeconds);
        const int steps = FollowPathHandleContent.CurveSteps;
        Assert.Equal((points.Count - 1) * steps, _handles.Lines.Count);
        for (int line = 0; line < _handles.Lines.Count; line++)
        {
            int segment = line / steps;
            double from = points[segment].Time!.Value;
            double span = points[segment + 1].Time!.Value - from;
            Vector3 expected = played.PositionAt(from + span * (line % steps + 1) / steps);
            Assert.True(Vector3.Distance(expected, _handles.Lines[line].End) < 1e-4f, $"line {line}");
        }
    }

    [Theory]
    [InlineData("shape", FollowPathShape.Smooth)]
    [InlineData("ease", FollowPathEase.InOut)]
    [InlineData("turn_seconds", 0.5f)]
    public void AShapeOrSpeedField_IsWrittenAsOneEntryThatUndoes(string key, object value)
    {
        Show();
        var property = CutsceneActionPropertyEditor.GetProperties(Path_).Single(candidate => candidate.Key == key);
        object? before = property.GetValue(Path_);

        Set(key, value);
        Assert.Equal(value, property.GetValue(Path_));

        EditorHistoryService.Current.Undo();
        Assert.Equal(before, property.GetValue(Path_));
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
    }

    [Fact]
    public void ASmoothPath_IsDrawnAsItIsPlayed_AlsoDuringADrag()
    {
        Show();
        Set("ease", FollowPathEase.InOut);
        Assert.Equal(2, _handles.Lines.Count);

        Set("shape", FollowPathShape.Smooth);
        AssertDrawnCurveIsThePlayedOne(Path_.Points);
        // The curve leaves the chord of its first segment.
        Assert.Contains(_handles.Lines, line => line.End.X < 2f && line.End.Z != 0f);

        Assert.True(StartDrag(1));
        Assert.True(_handles.Session.Move(new Vector3(0, 0, -3)));
        _handles.Refresh(true);

        var moved = FollowPathEditing.Copy(Path_.Points);
        moved[1].Position = new Vector3(2, 0, -3);
        AssertDrawnCurveIsThePlayedOne(moved);
    }

    [Fact]
    public void AKeyAddedAtThePlayheadOfASmoothPath_IsOnTheDrawnCurve()
    {
        Show();
        Set("shape", FollowPathShape.Smooth);
        var before = new CutscenePath();
        before.SetPoints(Path_.Points, FollowPathShape.Smooth);
        _panel.SetPreviewSecondsForTests(2d);

        Assert.Null(_handles.AddKeyAtPlayhead());

        Assert.Equal(before.PositionAt(2d), Path_.Points[2].Position);
        Assert.NotEqual(new Vector3(2, 0, 2), Path_.Points[2].Position);
    }

    [Fact]
    public void DistributingTheTimes_IsOneEntry()
    {
        Show();

        Assert.Null(_panel.DistributeTimes(Path_));
        // Lengths 2 then 4 over 3 s.
        Assert.Equal(new float?[] { 0f, 1f, 3f }, Path_.Points.Select(point => point.Time));
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);

        Set("shape", FollowPathShape.Smooth);
        _panel.SetPreviewWorldForTests(new CasaEngine.Framework.Scene.World.World(), CutscenePreviewBinding.None);
        Assert.Null(_panel.DistributeTimes(Path_));
        Assert.NotEqual(1f, Path_.Points[1].Time);

        EditorHistoryService.Current.Undo();
        Assert.Equal(1f, Path_.Points[1].Time);
    }

    [Theory]
    [InlineData(1f, 2f)]     // a block of the file copied twice: same time, same place
    [InlineData(1f, 5f)]     // same time, another place
    [InlineData(float.NaN, 2f)]
    [InlineData(2f, float.PositiveInfinity)]
    public void APointThatAFileWroteWrong_NeverThrowsInTheEditor(float time, float x)
    {
        Path_.Points.Insert(2, new FollowPathPoint { Time = time, Position = new Vector3(x, 0, 0) });
        Path_.Shape = FollowPathShape.Smooth;
        Show();

        _handles.Refresh(true);
        _panel.SetPreviewSecondsForTests(1.5d);
        _handles.AddKeyAtPlayhead();
        _panel.SetPreviewWorldForTests(new CasaEngine.Framework.Scene.World.World(), CutscenePreviewBinding.None);
        _panel.DistributeTimes(Path_);
        _handles.Refresh(true);
    }

    [Fact]
    public void ASmoothPath_IsNotDistributedWithoutAPreviewWorld_WhoseVerticalAxisShapesIt()
    {
        Show();
        Set("shape", FollowPathShape.Smooth);

        string? refusal = _panel.DistributeTimes(Path_);

        Assert.Contains("preview world", refusal);
        Assert.Equal(new float?[] { 0f, 1f, 3f }, Path_.Points.Select(point => point.Time));
    }

    [Fact]
    public void APathWithoutDuration_IsNotDistributed_AndSaysWhy()
    {
        _panel.SetPreviewWorldForTests(new CasaEngine.Framework.Scene.World.World(), CutscenePreviewBinding.None);
        foreach (var point in Path_.Points)
        {
            point.Time = 1f;
        }

        string? refusal = _panel.DistributeTimes(Path_);

        Assert.Contains("later than the first", refusal);
    }

    [Fact]
    public void WhenNothingChanges_ARefreshFillsNothing_AndAllocatesNothing()
    {
        Show();
        int collections = _handles.CollectionCount;
        _handles.Refresh(true);

        long before = AllocationWindow.Start();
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
