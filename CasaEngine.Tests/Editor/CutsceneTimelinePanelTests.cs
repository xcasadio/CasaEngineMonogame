using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Cutscenes;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Editing;
using CasaEngine.Editor.Controls.Timeline.Menu;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Tests.ContentBrowser;
using Microsoft.Xna.Framework;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Newtonsoft.Json.Linq;
using Xunit;
using Keys = Microsoft.Xna.Framework.Input.Keys;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The read-only timeline panel of the cutscene document (ADR-0137), on panels without a preview and without a graphics
/// device: its model mirrors the projection, every item can be picked, and the selection is shared with the document.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneTimelinePanelTests : IDisposable
{
    private const string ContextId = CasaEngine.Editor.Workspaces.EditorPanelIds.CutsceneAssetDocumentPrefix + "timeline-1";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Cutscene, ContextId);

    private readonly string _projectDirectory;
    private readonly string _previousProjectPath;
    private readonly List<CutsceneAssetInspectorPanel> _panels = [];

    public CutsceneTimelinePanelTests()
    {
        _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-cutscene-timeline-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_projectDirectory);
        _previousProjectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();
    }

    public void Dispose()
    {
        foreach (var panel in _panels)
        {
            panel.Dispose();
        }

        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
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

    private static string FindSampleCutscene()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return Path.Combine(directory.FullName, "Projects", "SpriteCutsceneSample", "Cutscenes", "loop.cutscene");
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }

    private (ContentBrowserViewTestHarness Harness, CutsceneTimelinePanel Panel, CutsceneAssetInspectorPanel Document, CutsceneEditSession Session) OpenSample()
        => Open(FindSampleCutscene());

    private (ContentBrowserViewTestHarness Harness, CutsceneTimelinePanel Panel, CutsceneAssetInspectorPanel Document, CutsceneEditSession Session) Open(string path)
    {
        var harness = ContentBrowserViewTestHarness.Create(900, 400);
        var panel = new CutsceneTimelinePanel(harness.Window);
        harness.Window.SetContent(panel.CreateContent());

        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(path, out var session));
        var document = new CutsceneAssetInspectorPanel(harness.Window);
        _panels.Add(document);
        document.SetHistoryContextId(ContextId);
        document.LoadAsset(session!, path);
        panel.SetEditorPanel(document);
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);
        return (harness, panel, document, session!);
    }

    private static TimelineItem FindItem(CutsceneTimelinePanel panel, CutsceneActionData action, CutsceneTimelineItemRole role = CutsceneTimelineItemRole.Action)
    {
        foreach (var item in panel.Timeline!.Model!.Items)
        {
            var source = ((CutsceneTimelineItemInfo)item.Source!).Item;
            if (ReferenceEquals(source.Action, action) && source.Role == role)
            {
                return item;
            }
        }

        throw new InvalidOperationException("No item for the action.");
    }

    private static IEnumerable<CutsceneActionData> Flatten(CutsceneActionData action)
    {
        yield return action;
        foreach (var child in CutsceneActionCatalog.GetChildren(action))
        {
            foreach (var nested in Flatten(child))
            {
                yield return nested;
            }
        }
    }

    private static T First<T>(CutsceneEditSession session) where T : CutsceneActionData
    {
        return Flatten(session.Asset.RootAction!).OfType<T>().First();
    }

    [Fact]
    public void TheModel_ReflectsTheProjectionOfTheSample_AndIsReadOnly()
    {
        var (_, panel, _, session) = OpenSample();
        var layout = CutsceneTimelineProjection.Build(session.Asset.RootAction);
        var model = panel.Timeline!.Model!;

        int expectedTracks = 0;
        foreach (var row in layout.Rows)
        {
            expectedTracks += row.SubRowCount;
        }

        Assert.Equal(expectedTracks, model.Tracks.Count);
        Assert.Equal(layout.Items.Count, model.Items.Count);
        // The first action of each At of the loop can be dragged, so the timeline keeps room after its end.
        Assert.Equal((float)CutsceneTimelinePanel.GetDisplayedDuration(layout.DurationSeconds, true), model.DurationSeconds);
        Assert.Equal(3, model.Items.Count(item => item.CanMove));
        Assert.All(model.Tracks, track => Assert.False(track.IsEditable));
        Assert.All(model.Items, item =>
        {
            var source = ((CutsceneTimelineItemInfo)item.Source!).Item;
            Assert.Equal(source.IsPrimary, item.IsEditable);
            Assert.False(item.CanResizeStart);
            Assert.Equal(
                source.Role == CutsceneTimelineItemRole.Action
                    && source.Shape == CutsceneTimelineItemShape.Bar
                    && CutsceneActionDuration.HasDeclaredDuration(source.Action),
                item.CanResizeEnd);
        });
        Assert.Null(panel.Timeline.Adapter);
        Assert.True(panel.Timeline.VerticalScrollEnabled);
        Assert.True(panel.Timeline.PreciseHitTestEnabled);
    }

    [Fact]
    public void AMeasureThatKeepsTheStructure_WritesOnlyTheTimes_AsARebuildWould()
    {
        var (harness, panel, _, session) = OpenSample();
        Settle(harness, panel);
        var root = session.Asset.RootAction!;
        var timeline = panel.Timeline!;
        var model = timeline.Model!;
        var items = model.Items.ToArray();
        var tracks = model.Tracks.ToArray();

        // A measure: every bar of an action lasts 0.05 s less than projected, which keeps the rows and sub-rows.
        var durations = new Dictionary<CutsceneActionData, double>(ReferenceEqualityComparer.Instance);
        foreach (var item in CutsceneTimelineProjection.Build(root).Items)
        {
            if (item.Role == CutsceneTimelineItemRole.Action && item.Shape == CutsceneTimelineItemShape.Bar)
            {
                durations[item.Action] = item.DurationSeconds - 0.05;
            }
        }

        var measured = CutsceneTimelineProjection.Build(root, durations);
        Assert.True(panel.ApplyMeasuredLayout(measured));
        Assert.Same(model, timeline.Model);
        Assert.Equal(items, model.Items.ToArray());
        Assert.Equal(tracks, model.Tracks.ToArray());

        var times = model.Items.Select(Snapshot).ToArray();
        float duration = model.DurationSeconds;

        panel.RebuildFrom(measured);
        Assert.NotSame(model, timeline.Model);
        Assert.Equal(duration, timeline.Model!.DurationSeconds);
        Assert.Equal(times, timeline.Model.Items.Select(Snapshot).ToArray());
    }

    [Fact]
    public void AMeasureThatChangesTheStructure_RebuildsTheModel()
    {
        var (harness, panel, _, _) = OpenSample();
        Settle(harness, panel);
        var model = panel.Timeline!.Model;

        Assert.False(panel.ApplyMeasuredLayout(CutsceneTimelineLayout.Empty));
        Assert.NotSame(model, panel.Timeline.Model);
    }

    private static (float Start, float Duration, string ToolTip, double Next, float Inset, double LabelEnd, float Lowest, double SourceStart) Snapshot(TimelineItem item)
    {
        var info = (CutsceneTimelineItemInfo)item.Source!;
        return (item.StartTime, item.Duration, item.ToolTipText, info.NextStartSeconds, info.LabelInset, info.LabelEndSeconds, info.LowestInstantSeconds, info.Item.StartSeconds);
    }

    [Fact]
    public void EveryItemOfTheSample_CanBePickedByThePreciseHitTest()
    {
        var (_, panel, _, _) = OpenSample();
        var model = panel.Timeline!.Model!;
        var transform = new TimelineViewTransform { PixelsPerSecond = 100f };
        var trackBounds = new Rectangle(0, 0, 4000, TimelineControlMetrics.TrackRowHeight);

        foreach (var item in model.Items)
        {
            var track = model.Tracks.Single(candidate => candidate.Id == item.TrackId);
            bool picked = false;
            float end = item.Kind == TimelineItemKind.Instant ? item.StartTime : item.StartTime + item.Duration;
            for (float time = item.StartTime; time <= end + 0.0001f && !picked; time += 0.01f)
            {
                int x = (int)MathF.Round(transform.TimeToViewportX(time));
                var result = TimelineHitTest.HitTestTrackPrecise(
                    model.Items, transform, 0f, track, trackBounds, TimelineControlMetrics.ItemHitRadius,
                    TimelineControlMetrics.ResizeHandleWidth, new Point(x, trackBounds.Center.Y));
                picked = ReferenceEquals(result.Item, item);
            }

            Assert.True(picked, $"Item '{item.DisplayName}' at {item.StartTime} s cannot be picked.");
        }
    }

    [Fact]
    public void AClickOnAnItem_SelectsItsActionInTheDocument_AndTheSelectionSurvivesARebuild()
    {
        var (_, panel, document, session) = OpenSample();
        var wait = First<WaitCutsceneActionData>(session);
        var item = FindItem(panel, wait);

        // A click in the track area calls exactly this.
        panel.Timeline!.SetSelectedItemId(item.Id, true);
        Assert.Same(wait, document.SelectedAction);

        var property = CutsceneActionPropertyEditor.FindProperty(wait, "seconds")!;
        EditorHistoryService.Current.Execute(Context, new SetCutsceneActionPropertyCommand(session, wait, property, wait.Seconds + 0.5f));

        Assert.Equal(item.Id, panel.Timeline.ViewState.SelectedItemId);
        Assert.Same(wait, document.SelectedAction);
    }

    [Fact]
    public void ASelectionOfTheDocument_SelectsTheItemWithoutLooping_AndNoSelectionClearsIt()
    {
        var (_, panel, document, session) = OpenSample();
        int documentEvents = 0;
        document.SelectionChanged += _ => documentEvents++;
        var tint = First<TintSpriteCutsceneActionData>(session);

        document.SelectAction(tint);

        Assert.Equal(1, documentEvents);
        Assert.Equal(FindItem(panel, tint).Id, panel.Timeline!.ViewState.SelectedItemId);

        // A click in the empty space does not clear the selection of the document.
        panel.Timeline.SetSelectedItemId(null, true);
        Assert.Same(tint, document.SelectedAction);

        document.SelectAction(null);
        Assert.Null(panel.Timeline.ViewState.SelectedItemId);
    }

    [Fact]
    public void ARepeat_IsSelectedThroughItsLap()
    {
        var (_, panel, document, session) = OpenSample();
        var repeat = First<RepeatCutsceneActionData>(session);

        document.SelectAction(repeat);

        Assert.Equal(FindItem(panel, repeat, CutsceneTimelineItemRole.RepeatLap).Id, panel.Timeline!.ViewState.SelectedItemId);
    }

    [Fact]
    public void ADocumentChange_RebuildsTheModel_WithTheSameItemIds()
    {
        var (_, panel, _, session) = OpenSample();
        var wait = First<WaitCutsceneActionData>(session);
        var before = panel.Timeline!.Model;
        var idBefore = FindItem(panel, wait).Id;

        var property = CutsceneActionPropertyEditor.FindProperty(wait, "seconds")!;
        EditorHistoryService.Current.Execute(Context, new SetCutsceneActionPropertyCommand(session, wait, property, wait.Seconds + 1f));

        Assert.NotSame(before, panel.Timeline.Model);
        Assert.Equal(idBefore, FindItem(panel, wait).Id);
    }

    [Fact]
    public void ADetachedPanel_NoLongerFollowsTheDocument()
    {
        var (_, panel, document, session) = OpenSample();
        panel.SetEditorPanel(null);
        Assert.Null(panel.Timeline!.Model);
        Assert.Null(panel.Document);

        var wait = First<WaitCutsceneActionData>(session);
        var property = CutsceneActionPropertyEditor.FindProperty(wait, "seconds")!;
        EditorHistoryService.Current.Execute(Context, new SetCutsceneActionPropertyCommand(session, wait, property, 9f));
        document.SelectAction(wait);

        Assert.Null(panel.Timeline.Model);
    }

    [Fact]
    public void ScrubbingTheRuler_DoesNotMoveThePlayhead()
    {
        var (_, panel, _, _) = OpenSample();
        panel.Update();
        Assert.Equal(0f, panel.Timeline!.CurrentTimeSeconds);

        panel.Timeline.SetCurrentTimeSeconds(2f, false);
        panel.Timeline.NotifyTimeScrubbed(2f);

        Assert.Equal(0f, panel.Timeline.CurrentTimeSeconds);
    }

    [Fact]
    public void ScrubbingTheRuler_WithoutPreview_RecordsTheRequestAndRefusesIt()
    {
        var (_, panel, _, _) = OpenSample();
        panel.Update();
        Assert.Null(panel.LastSeekRequestSeconds);

        panel.Timeline!.NotifyTimeScrubbed(1.25f);

        Assert.Equal(1.25f, panel.LastSeekRequestSeconds);
        Assert.False(panel.LastSeekRequestAccepted);
        Assert.Equal(0f, panel.Timeline.CurrentTimeSeconds);
    }

    [Fact]
    public void ScrubbingTheRuler_BoundsTheRequestToTheProjection()
    {
        var (_, panel, _, _) = OpenSample();
        panel.Update();
        float duration = (float)panel.Layout.DurationSeconds;
        Assert.True(duration > 0f);

        panel.Timeline!.NotifyTimeScrubbed(duration + 50f);
        Assert.Equal(duration, panel.LastSeekRequestSeconds);

        panel.Timeline.NotifyTimeScrubbed(-3f);
        Assert.Equal(0f, panel.LastSeekRequestSeconds);
    }

    [Fact]
    public void TheProvider_GivesTheStructureMenuForAnItem_AndSelectsItsAction()
    {
        var (_, panel, document, session) = OpenSample();
        var wait = First<WaitCutsceneActionData>(session);
        var tint = First<TintSpriteCutsceneActionData>(session);
        document.SelectAction(tint);
        var item = FindItem(panel, wait);
        var track = panel.Timeline!.Model!.Tracks.Single(candidate => candidate.Id == item.TrackId);

        var provider = Assert.IsAssignableFrom<ITimelineContextMenuProvider>(panel.Timeline.ContextMenuProvider);
        var menu = provider.CreateContextMenu(panel.Timeline, track, item, 0f);

        Assert.NotNull(menu);
        Assert.Same(wait, document.SelectedAction);
        var labels = CutsceneMenuProbe.Labels(menu!);
        Assert.Contains("Copy", labels);
        Assert.Contains("Delete", labels);
        Assert.Contains("Wrap in", labels);
    }

    [Fact]
    public void TheMenuOfTheControl_ComesFromTheProvider_AndAnEntryDoesItsOperation()
    {
        var (_, panel, document, session) = OpenSample();
        var wait = First<WaitCutsceneActionData>(session);
        int before = CutsceneActionTree.CountActions(session.Asset.RootAction!);
        var item = FindItem(panel, wait);
        var track = panel.Timeline!.Model!.Tracks.Single(candidate => candidate.Id == item.TrackId);

        var menu = panel.Timeline.CreateContextMenu(track, item, 0f);

        Assert.NotNull(menu);
        CutsceneMenuProbe.Trigger(CutsceneMenuProbe.Button(menu!, "Delete"));
        Assert.Equal(before - 1, CutsceneActionTree.CountActions(session.Asset.RootAction!));
        Assert.False(CutsceneActionTree.Contains(session.Asset.RootAction!, wait));
    }

    private string WriteRoleCutscene()
    {
        string path = Path.Combine(_projectDirectory, "roles.cutscene");
        File.WriteAllText(path, """
            {
              "id": "5d0c3c8e-7e64-4e43-9a51-2a3f2f7f6b10",
              "name": "Roles",
              "type": "CutsceneAsset",
              "version": 2,
              "schema_version": 2,
              "roles": [ "self", "target", "idle" ],
              "root_action": {
                "type": "Sequence",
                "actions": [
                  { "type": "PlayClip", "entity": "$target", "clip": "Hurt", "wait": "end" },
                  { "type": "Event", "name": "hit" },
                  { "type": "PlayClip", "entity": "Prop", "clip": "Spin", "wait": "end" }
                ]
              }
            }
            """);
        return path;
    }

    [Fact]
    public void ADeclaredRole_HasItsOwnTrack_AndAClipIsNamedByItsClip_WithTheSummaryInTheTooltip()
    {
        var (_, panel, _, session) = Open(WriteRoleCutscene());
        var model = panel.Timeline!.Model!;
        var hurt = First<PlayClipCutsceneActionData>(session);
        var hit = First<EventCutsceneActionData>(session);

        var labels = model.Tracks.Select(track => track.Label).Where(label => label.Length > 0).ToArray();
        Assert.Equal(["Flow", "self", "target", "idle", "Prop"], labels);

        var hurtItem = FindItem(panel, hurt);
        Assert.Equal("Hurt", hurtItem.DisplayName);
        Assert.StartsWith(CutsceneActionSummary.Describe(hurt), hurtItem.ToolTipText, StringComparison.Ordinal);
        Assert.Equal("target", model.Tracks.Single(track => track.Id == hurtItem.TrackId).Label);
        Assert.Equal("hit", FindItem(panel, hit).DisplayName);
    }

    private string WriteRetargetCutscene()
    {
        string path = Path.Combine(_projectDirectory, "retarget.cutscene");
        File.WriteAllText(path, """
            {
              "id": "8f1d6f0e-0c1b-4a8e-9d55-0b5d0c6a2e31",
              "name": "Retarget",
              "type": "CutsceneAsset",
              "version": 2,
              "schema_version": 2,
              "roles": [ "self", "target" ],
              "root_action": {
                "type": "Parallel",
                "actions": [
                  { "type": "At", "seconds": 0.5, "actions": [ { "type": "PlayClip", "entity": "$self", "clip": "Swing", "wait": "end" } ] },
                  { "type": "Wait", "seconds": 2 }
                ]
              }
            }
            """);
        return path;
    }

    private string WriteDurationsCutscene()
    {
        string path = Path.Combine(_projectDirectory, "durations.cutscene");
        File.WriteAllText(path, """
            {
              "id": "3c5e2d71-6b0a-4f4e-8a8c-2f1b7d9e4a10",
              "name": "Durations",
              "type": "CutsceneAsset",
              "version": 2,
              "schema_version": 2,
              "root_action": {
                "type": "Sequence",
                "actions": [
                  { "type": "Wait", "seconds": 1 },
                  { "type": "FadeScreen", "r": 0, "g": 0, "b": 0, "duration_seconds": 0.5 },
                  { "type": "FadeScreen", "from": [0, 0, 0, 0], "to": [0, 0, 0, 255], "layer": "BelowUI", "blend_mode": "AlphaBlend", "duration_seconds": 0.25 }
                ]
              }
            }
            """);
        return path;
    }

    private static TimelineTrack TrackLabelled(CutsceneTimelinePanel panel, string label)
        => panel.Timeline!.Model!.Tracks.Single(track => track.Label == label);

    [Fact]
    public void ADropOnAnotherRoleRow_GivesTheActionThatRole_AndOneUndoGivesItBack()
    {
        var (_, panel, _, session) = Open(WriteRetargetCutscene());
        var clip = First<PlayClipCutsceneActionData>(session);
        var at = First<AtCutsceneActionData>(session);
        var item = FindItem(panel, clip);
        Assert.True(panel.Timeline!.TrackChangeEnabled);

        panel.Timeline.CommitDraggedItem(item.Id, 1.0f, TrackLabelled(panel, "target").Id);

        Assert.Null(panel.LastRetargetRefusal);
        Assert.Equal("$target", panel.LastRetargetRequest);
        Assert.Equal("$target", clip.EntityName);
        Assert.Equal(1.0f, at.Seconds, 4);

        Undo();
        Assert.Equal("$self", clip.EntityName);
        Assert.Equal(0.5f, at.Seconds, 4);
    }

    [Fact]
    public void AddHere_OnARoleOrAnEntityRow_FillsTheEntity_AndOnARowOfAKindOrForATypeWithoutEntity_AddsAsBefore()
    {
        string path = Path.Combine(_projectDirectory, "addhere.cutscene");
        File.WriteAllText(path, """
            {
              "id": "5b7c0d2e-4f1a-4c3b-8e6d-2a9f1b0c7d44",
              "name": "AddHere",
              "type": "CutsceneAsset",
              "version": 2,
              "schema_version": 2,
              "roles": [ "self", "target" ],
              "root_action": {
                "type": "Parallel",
                "actions": [
                  { "type": "At", "seconds": 0.5, "actions": [ { "type": "PlayClip", "entity": "$self", "clip": "Swing", "wait": "end" } ] },
                  { "type": "PlayClip", "entity": "Guard", "clip": "Idle" },
                  { "type": "Wait", "seconds": 2 }
                ]
              }
            }
            """);
        var (_, panel, document, session) = Open(path);
        var root = (ParallelCutsceneActionData)session.Asset.RootAction!;

        Assert.Equal("$target", panel.GetRowEntity(TrackLabelled(panel, "target")));
        Assert.Equal("Guard", panel.GetRowEntity(TrackLabelled(panel, "Guard")));
        Assert.Null(panel.GetRowEntity(TrackLabelled(panel, "Flow")));
        Assert.Null(panel.GetRowEntity(null));

        PlayClipCutsceneActionData Added() => (PlayClipCutsceneActionData)((AtCutsceneActionData)root.Actions[^1]).Actions[0];

        document.SelectAction(root);
        Assert.Null(document.AddActionAt(CutsceneActionTypes.PlayClip, 1.0, panel.GetRowEntity(TrackLabelled(panel, "target"))));
        Assert.Equal("$target", Added().EntityName);

        // One entry: one undo takes the new action out.
        int count = root.Actions.Count;
        Undo();
        Assert.Equal(count - 1, root.Actions.Count);

        document.SelectAction(root);
        Assert.Null(document.AddActionAt(CutsceneActionTypes.PlayClip, 1.0, panel.GetRowEntity(TrackLabelled(panel, "Guard"))));
        Assert.Equal("Guard", Added().EntityName);

        string defaultEntity = new PlayClipCutsceneActionData().EntityName;
        document.SelectAction(root);
        Assert.Null(document.AddActionAt(CutsceneActionTypes.PlayClip, 1.0, panel.GetRowEntity(TrackLabelled(panel, "Flow"))));
        Assert.Equal(defaultEntity, Added().EntityName);

        document.SelectAction(root);
        Assert.Null(document.AddActionAt(CutsceneActionTypes.Wait, 1.0, "$target"));
        Assert.IsType<WaitCutsceneActionData>(((AtCutsceneActionData)root.Actions[^1]).Actions[0]);
    }

    [Fact]
    public void ARowChangeAtTheSameInstant_OfAChildOfAParallel_ChangesTheEntityOnly_WithoutWrappingItInAnAt()
    {
        string path = Path.Combine(_projectDirectory, "samerow.cutscene");
        File.WriteAllText(path, """
            {
              "id": "c3e8a1f4-6b2d-4d7e-9a10-5f2e8b3c1d77",
              "name": "SameInstant",
              "type": "CutsceneAsset",
              "version": 2,
              "schema_version": 2,
              "roles": [ "self", "target" ],
              "root_action": {
                "type": "Parallel",
                "actions": [
                  { "type": "PlayClip", "entity": "$self", "clip": "Swing" },
                  { "type": "Wait", "seconds": 2 }
                ]
              }
            }
            """);
        var (_, panel, document, session) = Open(path);
        var root = (ParallelCutsceneActionData)session.Asset.RootAction!;
        var clip = (PlayClipCutsceneActionData)root.Actions[0];
        var item = FindItem(panel, clip);

        panel.Timeline!.CommitDraggedItem(item.Id, item.StartTime, TrackLabelled(panel, "target").Id);

        Assert.Null(panel.LastRetargetRefusal);
        Assert.Equal("$target", clip.EntityName);
        Assert.Same(clip, root.Actions[0]);
        Assert.Null(document.RetargetActionAt(clip, "$self", 0));
        Assert.Same(clip, root.Actions[0]);
        Assert.Equal("$self", clip.EntityName);
    }

    [Fact]
    public void ADropOnARowOfAKind_IsRefused_AndChangesNothing()
    {
        var (_, panel, _, session) = Open(WriteRetargetCutscene());
        var clip = First<PlayClipCutsceneActionData>(session);
        var item = FindItem(panel, clip);

        panel.Timeline!.CommitDraggedItem(item.Id, 0.5f, TrackLabelled(panel, "Flow").Id);

        Assert.Equal("Only a role row or an entity row can receive an action, not 'Flow'.", panel.LastRetargetRefusal);
        Assert.Equal("$self", clip.EntityName);
    }

    [Fact]
    public void AClipBar_HasARightEdgeBeforeItsLengthIsKnown_AMeasureWithTheLengthWritesOnlyTheTimes_AndTheResizeWritesTheSpeed()
    {
        var (_, panel, document, session) = Open(WriteRetargetCutscene());
        var clip = First<PlayClipCutsceneActionData>(session);
        var item = FindItem(panel, clip);
        Assert.True(item.CanResizeEnd);

        // Without a length the release is refused, and nothing changes.
        panel.Timeline!.CommitDraggedItemResize(item.Id, item.StartTime, 0.75f);
        Assert.StartsWith("The length of the clip is not known", panel.LastResizeRefusal, StringComparison.Ordinal);
        Assert.Equal(1f, clip.Speed);

        // The clip length arrives (a world, a binding): the same rows, labels and shapes, so only the times are written.
        document.SetTimelineClipDurationsForTests((entity, name) => entity == "$self" && name == "Swing" ? 1.5 : null);
        var measured = CutsceneTimelineProjection.Build(session.Asset.RootAction, null, document.TimelineClipDurations, null, session.Asset.Roles);
        Assert.True(panel.ApplyMeasuredLayout(measured));
        item = FindItem(panel, clip);
        Assert.True(item.CanResizeEnd);
        Assert.Equal(1.5f, item.Duration, 3);

        panel.Timeline.CommitDraggedItemResize(item.Id, item.StartTime, 0.75f);

        Assert.Null(panel.LastResizeRefusal);
        Assert.Equal(2f, clip.Speed, 4);
    }

    [Fact]
    public void TheBarsOfAWaitAndOfAFadeScreen_AreInSeconds_AndNotEstimated()
    {
        var (_, panel, _, session) = Open(WriteDurationsCutscene());
        var actions = ((SequenceCutsceneActionData)session.Asset.RootAction!).Actions;

        float[] expectedStarts = [0f, 1f, 1.5f];
        float[] expectedDurations = [1f, 0.5f, 0.25f];
        for (int index = 0; index < actions.Count; index++)
        {
            var item = FindItem(panel, actions[index]);
            Assert.Equal(expectedStarts[index], item.StartTime, 5);
            Assert.Equal(expectedDurations[index], item.Duration, 5);
            Assert.False(((CutsceneTimelineItemInfo)item.Source!).Item.IsEstimated);
            Assert.True(item.CanResizeEnd);
        }
    }

    [Theory]
    [InlineData(0, 0.26f, 16f / 60f)]
    [InlineData(1, 0.71f, 43f / 60f)]
    [InlineData(2, 1.004f, 1f)]
    public void ResizingTheRightEdgeOfAWaitOrOfAFadeScreen_WritesSecondsAlignedOnTheSnappingRate_InOneEntry_AndUndoes(int index, float dragged, float written)
    {
        var (_, panel, document, session) = Open(WriteDurationsCutscene());
        var action = ((SequenceCutsceneActionData)session.Asset.RootAction!).Actions[index];
        float before = Seconds(action);
        var item = FindItem(panel, action);

        panel.Timeline!.CommitDraggedItemResize(item.Id, item.StartTime, dragged);

        Assert.Null(panel.LastResizeRefusal);
        Assert.Equal(written, Seconds(action), 6);
        Assert.True(document.IsDirty);
        var stack = EditorHistoryService.Current.GetOrCreate(Context);
        stack.Undo();
        Assert.Equal(before, Seconds(action));
        Assert.False(stack.CanUndo);

        static float Seconds(CutsceneActionData action) => action switch
        {
            WaitCutsceneActionData wait => wait.Seconds,
            FadeScreenCutsceneActionData fade => fade.DurationSeconds,
            _ => throw new InvalidOperationException(),
        };
    }

    [Fact]
    public void TheTimeline_SnapsOnTheFramesOfTheSnappingRate_OnlyAsADisplayAndAlignmentUnit()
    {
        var (_, panel, _, _) = Open(WriteDurationsCutscene());

        Assert.Equal(TimelineSnapMode.Frame, panel.Timeline!.SnapSettings.Mode);
        Assert.Equal((float)CutsceneTimelineProjection.FramesPerSecond, panel.Timeline.SnapSettings.FrameRate);
        Assert.Equal(60d, CutsceneTimelineProjection.FramesPerSecond);
    }

    [Fact]
    public void TheProvider_GivesNoMenuForTheEmptySpace_ForATrackHeader_OrWithoutDocument()
    {
        var (_, panel, document, session) = OpenSample();
        var wait = First<WaitCutsceneActionData>(session);
        var item = FindItem(panel, wait);
        var track = panel.Timeline!.Model!.Tracks.Single(candidate => candidate.Id == item.TrackId);
        var provider = (ITimelineContextMenuProvider)panel.Timeline.ContextMenuProvider!;
        document.SelectAction(null);

        Assert.Null(provider.CreateContextMenu(panel.Timeline, track, null, 0f));
        Assert.Null(provider.CreateContextMenu(panel.Timeline, null, null, 0f));
        Assert.Null(provider.CreateTrackHeaderContextMenu(panel.Timeline, track));
        Assert.Null(panel.Timeline.CreateTrackHeaderContextMenu(track));
        Assert.Null(document.SelectedAction);

        panel.SetEditorPanel(null);
        Assert.Null(provider.CreateContextMenu(panel.Timeline, track, item, 0f));
    }

    [Fact]
    public void TheAnimationTimeline_KeepsItsOwnMenu_AndTheDefaultControlHasNoProvider()
    {
        var (harness, panel, _, _) = OpenSample();
        var animation = new Animation2dTimelineControl(harness.Window);
        var plain = new TimelineControl(harness.Window);

        Assert.Same(animation, animation.ContextMenuProvider);
        Assert.Null(plain.ContextMenuProvider);
        Assert.Same(panel, panel.Timeline!.ContextMenuProvider);
    }

    private static void Settle(ContentBrowserViewTestHarness harness, CutsceneTimelinePanel panel, int frames = 6)
    {
        for (int index = 0; index < frames; index++)
        {
            panel.Update();
            harness.AdvanceFrame(16);
        }
    }

    [Fact]
    public void WhenBoundToADocument_TheZoomFitsTheProjectionInTheWidth()
    {
        var (harness, panel, _, _) = OpenSample();
        Settle(harness, panel);
        var timeline = panel.Timeline!;

        float width = timeline.VisibleTimeAreaWidth;
        Assert.True(width > 0f);
        float expected = Math.Clamp(width / (timeline.Model!.DurationSeconds * 1.04f), timeline.MinimumPixelsPerSecond, timeline.MaximumPixelsPerSecond);
        Assert.Equal(expected, timeline.PixelsPerSecond, 0.5f);
        Assert.True(timeline.Model!.DurationSeconds * timeline.PixelsPerSecond <= width + 0.5f);
        Assert.True(timeline.Model!.DurationSeconds * timeline.PixelsPerSecond >= width * 0.9f);
        Assert.Equal(0f, timeline.ViewState.ScrollX);
    }

    [Fact]
    public void ARebuildOfTheSameDocument_KeepsTheZoomOfTheUser_AndAnotherBindingFitsAgain()
    {
        var (harness, panel, document, session) = OpenSample();
        Settle(harness, panel);
        var timeline = panel.Timeline!;
        float fitted = timeline.PixelsPerSecond;

        timeline.PixelsPerSecond = fitted * 1.5f;
        Assert.NotEqual(fitted, timeline.PixelsPerSecond);
        float zoomed = timeline.PixelsPerSecond;

        var wait = First<WaitCutsceneActionData>(session);
        var property = CutsceneActionPropertyEditor.FindProperty(wait, "seconds")!;
        EditorHistoryService.Current.Execute(Context, new SetCutsceneActionPropertyCommand(session, wait, property, wait.Seconds + 0.5f));
        Settle(harness, panel);
        Assert.Equal(zoomed, timeline.PixelsPerSecond);

        panel.SetEditorPanel(null);
        panel.SetEditorPanel(document);
        Settle(harness, panel);
        float expected = Math.Clamp(timeline.VisibleTimeAreaWidth / (timeline.Model!.DurationSeconds * 1.04f), timeline.MinimumPixelsPerSecond, timeline.MaximumPixelsPerSecond);
        Assert.Equal(expected, timeline.PixelsPerSecond, 0.5f);
    }

    [Fact]
    public void TheSelectedTrack_IsBroughtIntoView_WhenThePanelIsAttachedAfterTheSelection()
    {
        // A window too low for all rows: the last row is out of view until the panel reveals it.
        var harness = ContentBrowserViewTestHarness.Create(900, 130);
        var panel = new CutsceneTimelinePanel(harness.Window);
        harness.Window.SetContent(panel.CreateContent());
        string path = FindSampleCutscene();
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(path, out var session));
        var document = new CutsceneAssetInspectorPanel(harness.Window);
        _panels.Add(document);
        document.SetHistoryContextId(ContextId);
        document.LoadAsset(session!, path);
        var tint = Flatten(session!.Asset.RootAction!).OfType<TintSpriteCutsceneActionData>().Last();
        document.SelectAction(tint);

        panel.SetEditorPanel(document);
        Settle(harness, panel, 10);

        var timeline = panel.Timeline!;
        Assert.True(timeline.TrackAreaContentHeight > timeline.TrackAreaViewportHeight, "The window must be too low for every row.");
        var item = FindItem(panel, tint);
        Assert.Equal(item.Id, timeline.ViewState.SelectedItemId);
        int trackIndex = timeline.GetTrackIndex(item.TrackId);
        float rowTop = TimelineControlMetrics.ViewportVerticalPadding + (trackIndex * timeline.TrackRowHeight);
        Assert.True(timeline.ScrollY > 0f);
        Assert.True(rowTop >= timeline.ScrollY - 0.5f);
        Assert.True(rowTop + timeline.TrackRowHeight <= timeline.ScrollY + timeline.TrackAreaViewportHeight + 0.5f);
    }

    [Fact]
    public void WithNoSelection_NoTrackIsSelected()
    {
        var (harness, panel, document, session) = OpenSample();
        Settle(harness, panel);
        Assert.Null(panel.Timeline!.ViewState.SelectedItemId);
        Assert.Null(panel.Timeline.ViewState.SelectedTrackId);

        document.SelectAction(First<TintSpriteCutsceneActionData>(session));
        Assert.NotNull(panel.Timeline.ViewState.SelectedTrackId);

        document.SelectAction(null);
        Assert.Null(panel.Timeline.ViewState.SelectedTrackId);
    }

    [Fact]
    public void TheCutsceneTimeline_UsesCompactRows_WhileTheDefaultControlKeepsTheStandardHeight()
    {
        var (harness, panel, _, _) = OpenSample();
        var bounds = new Rectangle(0, 0, 400, 400);

        Assert.Equal(23, panel.Timeline!.TrackRowHeight);
        Assert.Equal(23, panel.Timeline.GetTrackBounds(bounds, 1).Top - panel.Timeline.GetTrackBounds(bounds, 0).Top);

        var standard = new TimelineControl(harness.Window);
        var twoTracks = new TimelineModel();
        twoTracks.Tracks.Add(new TimelineTrack { Label = "a" });
        twoTracks.Tracks.Add(new TimelineTrack { Label = "b" });
        standard.SetModel(twoTracks);
        Assert.Equal(TimelineControlMetrics.TrackRowHeight, standard.TrackRowHeight);
        Assert.Equal(34, standard.GetTrackBounds(bounds, 1).Top - standard.GetTrackBounds(bounds, 0).Top);
        Assert.Equal(TimelineControlMetrics.TrackRowHeight, new TimelineControl(harness.Window, true, true).TrackRowHeight);
    }

    [Fact]
    public void AllRowsOfTheSample_FitWithoutScrolling_InAWindowOfModestHeight()
    {
        var (harness, panel, _, _) = OpenSample();
        Settle(harness, panel);
        var timeline = panel.Timeline!;

        int rowsHeight = (TimelineControlMetrics.ViewportVerticalPadding * 2) + (timeline.Model!.Tracks.Count * timeline.TrackRowHeight);
        Assert.True(timeline.TrackAreaViewportHeight >= rowsHeight, $"viewport {timeline.TrackAreaViewportHeight}, rows {rowsHeight}");
        Assert.False(timeline.IsVerticalScrollBarVisible);
    }

    // ---- Dragging in time (ADR-0141, P5 to P8, P12) -------------------------------------------------------------------

    private static JObject Node(string type, params JObject[] children)
    {
        var node = new JObject { ["type"] = type };
        if (children.Length > 0 || type is "Sequence" or "Parallel" or "At" or "Repeat")
        {
            node["actions"] = new JArray(children);
        }

        return node;
    }

    private static JObject WaitNode(double seconds) => new() { ["type"] = "Wait", ["seconds"] = seconds };

    private static JObject AtNode(double seconds, params JObject[] children)
    {
        var at = Node("At", children);
        at["seconds"] = seconds;
        return at;
    }

    // The tree of the drag tests:
    // Sequence[ Wait 1, Parallel[ At 0.5 [ a: Wait 1 ], b: Wait 2, Sequence[ c1: Wait 1, c2: Wait 1 ] ] ]: the Parallel starts at
    /// 1 s and the cutscene lasts 3 s.
    /// </summary>
    private sealed class DragRig
    {
        public required ContentBrowserViewTestHarness Harness { get; init; }

        public required CutsceneTimelinePanel Panel { get; init; }

        public required CutsceneAssetInspectorPanel Document { get; init; }

        public required CutsceneEditSession Session { get; init; }

        public TimelineControl Timeline => Panel.Timeline!;

        public SequenceCutsceneActionData Root => (SequenceCutsceneActionData)Session.Asset.RootAction!;

        public ParallelCutsceneActionData Parallel => (ParallelCutsceneActionData)Root.Actions[1];

        public AtCutsceneActionData At => (AtCutsceneActionData)Parallel.Actions[0];

        public CutsceneActionData A => At.Actions[0];

        public CutsceneActionData B => Parallel.Actions[1];

        public SequenceCutsceneActionData C => (SequenceCutsceneActionData)Parallel.Actions[2];

        public CutsceneActionData C1 => C.Actions[0];

        public CutsceneActionData C2 => C.Actions[1];

        public int Time { get; set; } = 100;
    }

    /// <summary>ADR-0544: the branch the preview does not pick stays selectable and says so; a varying wait gives its two bounds.</summary>
    [Fact]
    public void ARandomChoice_ShowsItsDraws_AndKeepsTheOtherBranchesSelectable()
    {
        var never = WaitNode(9);
        never["weight"] = 0;
        var varying = WaitNode(1);
        varying["random_extra_seconds"] = 2;
        var rig = OpenDragTree(rootNode: Node("Sequence", Node("RandomChoice", never, varying)));
        var choice = (RandomChoiceCutsceneActionData)((SequenceCutsceneActionData)rig.Session.Asset.RootAction!).Actions[0];

        var range = FindItem(rig.Panel, choice);
        var dimmed = FindItem(rig.Panel, choice.Actions[0]);
        var picked = FindItem(rig.Panel, choice.Actions[1]);

        Assert.Equal("Random: 2 of 2 (100 %)", range.DisplayName);
        Assert.False(InfoOf(dimmed).Item.IsPicked);
        Assert.Contains("does not pick", dimmed.ToolTipText);
        Assert.InRange(picked.Duration, 1f, 3f);
        Assert.Contains("Lasts 1 to 3 s", picked.ToolTipText);
        Assert.False(rig.Document.IsPlayPastDrawnLap);
        rig.Document.SelectAction(choice.Actions[0]);
        Assert.Equal(dimmed.Id, rig.Timeline.ViewState.SelectedItemId);
        var state = new System.Text.StringBuilder();
        rig.Panel.AppendAutomationState(state);
        Assert.Contains("exact, not picked", state.ToString());
    }

    private DragRig OpenDragTree(bool historyContext = true, bool focusableNeighbours = false, JObject? rootNode = null, string[]? roles = null)
    {
        var root = rootNode ?? Node("Sequence",
            WaitNode(1),
            Node("Parallel",
                AtNode(0.5, WaitNode(1)),
                WaitNode(2),
                Node("Sequence", WaitNode(1), WaitNode(1))));
        var document = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Drag",
            ["type"] = "CutsceneAsset",
            ["version"] = 2,
            ["schema_version"] = 2,
            ["root_action"] = root,
        };
        if (roles != null)
        {
            document["roles"] = new JArray(roles);
        }

        string path = Path.Combine(_projectDirectory, "Drag-" + Guid.NewGuid().ToString("N") + ".cutscene");
        File.WriteAllText(path, document.ToString());
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(path, out var session));

        var harness = ContentBrowserViewTestHarness.Create(900, 400);
        var panel = new CutsceneTimelinePanel(harness.Window);
        var content = panel.CreateContent();
        if (focusableNeighbours)
        {
            // A focusable element on each side of the timeline, so that a navigation action that is not taken has a neighbour to go to.
            var dock = new MGDockPanel(harness.Window);
            dock.TryAddChild(new MGButton(harness.Window), Dock.Left);
            dock.TryAddChild(new MGButton(harness.Window), Dock.Right);
            dock.TryAddChild(content, Dock.Left);
            content = dock;
        }

        harness.Window.SetContent(content);
        var inspector = new CutsceneAssetInspectorPanel(harness.Window);
        _panels.Add(inspector);
        if (historyContext)
        {
            inspector.SetHistoryContextId(ContextId);
            EditorHistoryService.Current.SetActiveContext(Context);
        }

        inspector.LoadAsset(session!, path);
        panel.SetEditorPanel(inspector);
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);
        panel.Update();
        harness.AdvanceFrame(32);
        return new DragRig { Harness = harness, Panel = panel, Document = inspector, Session = session! };
    }

    // Sequence[ Wait 1, FollowPath Walker with points at 0, 1 and 2 s ]: the points are at 1, 2 and 3 s of the cutscene.
    private DragRig OpenKeyTree()
    {
        static JObject Point(double time) => new() { ["time"] = time, ["position"] = new JObject { ["x"] = time, ["y"] = 0.0, ["z"] = 0.0 } };
        var path = new JObject { ["type"] = "FollowPath", ["entity"] = "Walker", ["points"] = new JArray { Point(0), Point(1), Point(2) } };
        return OpenDragTree(rootNode: Node("Sequence", WaitNode(1), path));
    }

    private static FollowPathCutsceneActionData PathOf(DragRig rig) => (FollowPathCutsceneActionData)rig.Root.Actions[1];

    private static TimelineItem KeyItem(DragRig rig, int index)
        => rig.Timeline.Model!.Items.Single(item => item.Source is CutsceneTimelineKeyInfo info && info.Key.Key.Index == index);

    [Fact]
    public void ThePointsOfAPath_HaveARowUnderTheirEntity_ThatTheKeysButtonHides()
    {
        var rig = OpenKeyTree();

        Assert.Equal(["Flow", "Walker", "  points"], rig.Timeline.Model!.Tracks.Select(track => track.Label).ToArray());
        Assert.Equal([1f, 2f, 3f], Enumerable.Range(0, 3).Select(index => KeyItem(rig, index).StartTime).ToArray());

        rig.Panel.SetShowKeys(false);
        Assert.Equal(["Flow", "Walker"], rig.Timeline.Model!.Tracks.Select(track => track.Label).ToArray());
        Assert.DoesNotContain(rig.Timeline.Model!.Items, item => item.Source is CutsceneTimelineKeyInfo);
        rig.Panel.SetShowKeys(true);
        Assert.Equal(3, rig.Timeline.Model!.Tracks.Count);
    }

    [Fact]
    public void DraggingAKey_ChangesItsTimeOnly_InOneEntry_AndKeepsItChosen()
    {
        var rig = OpenKeyTree();
        var path = PathOf(rig);
        var position = path.Points[1].Position;

        Drag(rig, KeyItem(rig, 1), 2f, 2.5f);

        Assert.InRange(path.Points[1].Time!.Value, 1.48f, 1.52f);
        Assert.Equal(MathF.Round(path.Points[1].Time!.Value * 60f), path.Points[1].Time!.Value * 60f, 3);
        Assert.Equal(position, path.Points[1].Position);
        var key = new CutsceneMovementKey(path, CutsceneMovementKeyKind.Point, 1);
        Assert.Equal(key, rig.Document.SelectedKey);
        Assert.Equal(KeyItem(rig, 1).Id, rig.Timeline.ViewState.SelectedItemId);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(1f, path.Points[1].Time);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void ADraggedKey_StopsBeforeItsNeighbour_AndAtTheStartOfItsAction()
    {
        var rig = OpenKeyTree();
        var path = PathOf(rig);

        Drag(rig, KeyItem(rig, 1), 2f, 3.4f);
        Assert.Equal(2f - FollowPathEditing.MinimumGapSeconds, path.Points[1].Time!.Value, 4);
        Assert.Equal(2f, path.Points[2].Time);

        Drag(rig, KeyItem(rig, 0), 1f, 0.2f);
        Assert.Equal(0f, path.Points[0].Time);
    }

    [Fact]
    public void TheBarAndItsKeys_AreSelectedAndEditedApart()
    {
        var rig = OpenKeyTree();
        var path = PathOf(rig);
        var bar = rig.Timeline.Model!.Items.Single(item => item.Source is CutsceneTimelineItemInfo info && ReferenceEquals(info.Item.Action, path));
        Assert.True(bar.CanResizeEnd);

        Assert.True(rig.Document.SelectKey(new CutsceneMovementKey(path, CutsceneMovementKeyKind.Point, 2)));
        Assert.Equal(KeyItem(rig, 2).Id, rig.Timeline.ViewState.SelectedItemId);
        Assert.Null(rig.Document.RemoveKey(rig.Document.SelectedKey!.Value));

        Assert.Equal(2, path.Points.Count);
        Assert.Equal(new CutsceneMovementKey(path, CutsceneMovementKeyKind.Point, 1), rig.Document.SelectedKey);
        Assert.Same(path, rig.Document.SelectedAction);
    }

    [Fact]
    public void AKeyReleasedOnAnotherRow_MovesInTime_AsOnItsOwnRow()
    {
        var rig = OpenKeyTree();
        var path = PathOf(rig);

        DragToRow(rig, KeyItem(rig, 1), 2f, TrackLabelled(rig.Panel, "Walker"));

        Assert.InRange(path.Points[1].Time!.Value, 1.05f, 2f - FollowPathEditing.MinimumGapSeconds);
        Assert.Equal(new CutsceneMovementKey(path, CutsceneMovementKeyKind.Point, 1), rig.Document.SelectedKey);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(1f, path.Points[1].Time);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void TheDeleteKeyPressedTwiceOnAPoint_RemovesTwoPoints_AndKeepsTheAction()
    {
        var rig = OpenKeyTree();
        var path = PathOf(rig);
        Point mouse = ClickAt(rig, KeyItem(rig, 1), 2f);

        PressKey(rig, mouse, Keys.Delete);
        Assert.Equal(new CutsceneMovementKey(path, CutsceneMovementKeyKind.Point, 1), rig.Document.SelectedKey);
        PressKey(rig, mouse, Keys.Delete);

        Assert.Contains(path, Flatten(rig.Session.Asset.RootAction!));
        Assert.Equal(0f, Assert.Single(path.Points).Time);
        Assert.Equal(new CutsceneMovementKey(path, CutsceneMovementKeyKind.Point, 0), rig.Document.SelectedKey);

        // The last point stays, and stays chosen: one more press does not reach the action.
        PressKey(rig, mouse, Keys.Delete);
        Assert.Contains(path, Flatten(rig.Session.Asset.RootAction!));
        Assert.Single(path.Points);
        Assert.NotNull(rig.Panel.LastDeleteRefusal);
    }

    [Fact]
    public void DraggingAKeySelectedWithAnotherAction_MovesTheKeyOnly()
    {
        var rig = OpenKeyTree();
        var path = PathOf(rig);
        var wait = rig.Timeline.Model!.Items.Single(item => item.Source is CutsceneTimelineItemInfo info && info.Item.Action is WaitCutsceneActionData);
        rig.Timeline.SetSelectedItemId(KeyItem(rig, 1).Id, notify: true);
        rig.Timeline.ToggleItemSelection(wait.Id, notify: true);

        Drag(rig, KeyItem(rig, 1), 2f, 2.5f);

        Assert.InRange(path.Points[1].Time!.Value, 1.48f, 1.52f);
        Assert.Equal(1f, ((WaitCutsceneActionData)rig.Root.Actions[0]).Seconds);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Theory]
    [InlineData(1000.6f, 1000.1, 0.5)]
    [InlineData(7.8f, 7.3, 0.5)]
    public void TheTimeOfADraggedKey_IsExactlyOnItsFrame_FarFromTheStart(float seconds, double actionStart, double expected)
        => Assert.Equal(expected, CutsceneTimelinePanel.GetKeyTime(seconds, actionStart));

    [Fact]
    public void SnappingADraggedKey_AllocatesNothing()
    {
        var rig = OpenKeyTree();
        var item = KeyItem(rig, 1);
        var policy = rig.Timeline.EditPolicy;
        var context = new CasaEngine.Editor.Controls.Timeline.Editing.TimelineSnapContext { Model = rig.Timeline.Model!, Item = item, SnapSettings = rig.Timeline.SnapSettings };
        policy.SnapTime(2.3f, context);

        long before = AllocationWindow.Start();
        float last = 0f;
        for (int step = 0; step < 100; step++)
        {
            last = policy.SnapTime(1f + (step * 0.02f), context);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(3f - FollowPathEditing.MinimumGapSeconds, last, 4);
    }

    private static MGElement ViewportOf(TimelineControl timeline)
    {
        var field = typeof(TimelineControl).GetField("_viewport", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return (MGElement)field!.GetValue(timeline)!;
    }

    /// <summary>The screen position of a time on the row of an item, the way the track area reads it.</summary>
    private static Point ScreenPoint(DragRig rig, TimelineItem item, float timeSeconds)
    {
        var viewport = ViewportOf(rig.Timeline);
        Rectangle layoutBounds = viewport.LayoutBounds;
        Rectangle row = rig.Timeline.GetTrackBounds(layoutBounds, rig.Timeline.GetTrackIndex(item.TrackId));
        int x = layoutBounds.Left + TimelineControlMetrics.TimeAreaPaddingLeft + (int)MathF.Round(rig.Timeline.ViewTransform.TimeToViewportX(timeSeconds));
        return viewport.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, new Point(x, row.Center.Y));
    }

    /// <summary>Presses the item at <paramref name="grabSeconds"/>, moves to <paramref name="dropSeconds"/> in steps and releases there.</summary>
    private static void Drag(DragRig rig, TimelineItem item, float grabSeconds, float dropSeconds, Microsoft.Xna.Framework.Input.Keys[]? keys = null)
    {
        Point from = ScreenPoint(rig, item, grabSeconds);
        Point to = ScreenPoint(rig, item, dropSeconds);
        var harness = rig.Harness;

        harness.AdvanceFrame(rig.Time += 16, from, MGUI.Shared.Input.Mouse.MouseButton.Left, keys);
        const int steps = 8;
        for (int step = 1; step <= steps; step++)
        {
            var position = new Point(from.X + ((to.X - from.X) * step / steps), from.Y);
            harness.AdvanceFrame(rig.Time += 16, position, MGUI.Shared.Input.Mouse.MouseButton.Left, keys);
        }

        harness.AdvanceFrame(rig.Time += 16, to, MGUI.Shared.Input.Mouse.MouseButton.Left, keys);
        harness.AdvanceFrame(rig.Time += 16, to, null, keys);
        harness.AdvanceFrame(rig.Time += 16, to);
    }

    /// <summary>Presses the item at <paramref name="grabSeconds"/>, moves down or up to the row of <paramref name="target"/> (and
    /// 40 pixels to the right) in steps and releases there.</summary>
    private static void DragToRow(DragRig rig, TimelineItem item, float grabSeconds, TimelineTrack target)
    {
        var viewport = ViewportOf(rig.Timeline);
        Point from = ScreenPoint(rig, item, grabSeconds);
        Rectangle row = rig.Timeline.GetTrackBounds(viewport.LayoutBounds, rig.Timeline.GetTrackIndex(target.Id));
        Point rowCenter = viewport.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, new Point(0, row.Center.Y));
        var to = new Point(from.X + 40, rowCenter.Y);
        var harness = rig.Harness;

        harness.AdvanceFrame(rig.Time += 16, from, MGUI.Shared.Input.Mouse.MouseButton.Left);
        const int steps = 8;
        for (int step = 1; step <= steps; step++)
        {
            var position = new Point(from.X + ((to.X - from.X) * step / steps), from.Y + ((to.Y - from.Y) * step / steps));
            harness.AdvanceFrame(rig.Time += 16, position, MGUI.Shared.Input.Mouse.MouseButton.Left);
        }

        harness.AdvanceFrame(rig.Time += 16, to, MGUI.Shared.Input.Mouse.MouseButton.Left);
        harness.AdvanceFrame(rig.Time += 16, to, null);
        harness.AdvanceFrame(rig.Time += 16, to);
    }

    // Parallel[ Sequence[ PlayClip $self Swing, second: PlayClip $self Slash ], Wait 2 ]: the second clip is not the first of its
    // Sequence, so no drag places it in time.
    private DragRig OpenTimeLockedClip()
    {
        static JObject Clip(string name) => new() { ["type"] = "PlayClip", ["entity"] = "$self", ["clip"] = name, ["wait"] = "end" };
        var root = Node("Parallel", Node("Sequence", Clip("Swing"), Clip("Slash")), WaitNode(2));
        return OpenDragTree(rootNode: root, roles: ["self", "target"]);
    }

    private static float GrabSecondsOf(TimelineItem item) => item.StartTime + (item.Duration / 2f);

    [Fact]
    public void AnActionThatNoDragPlacesInTime_WithAnEntity_ChangesRowByAVerticalDrag_AtItsOwnTime_AndOneUndoGivesItBack()
    {
        var rig = OpenTimeLockedClip();
        var sequence = (SequenceCutsceneActionData)((ParallelCutsceneActionData)rig.Session.Asset.RootAction!).Actions[0];
        var second = (PlayClipCutsceneActionData)sequence.Actions[1];
        var item = FindItem(rig.Panel, second);
        Assert.False(item.CanMove);
        Assert.True(item.CanChangeTrack);
        Assert.Contains("Drag to another row: changes its entity, keeps its time.", item.ToolTipText, StringComparison.Ordinal);
        float start = item.StartTime;

        DragToRow(rig, item, GrabSecondsOf(item), TrackLabelled(rig.Panel, "target"));

        Assert.Null(rig.Panel.LastRetargetRefusal);
        Assert.Equal("$target", second.EntityName);
        Assert.Same(second, sequence.Actions[1]);
        Assert.Equal(2, sequence.Actions.Count);
        var moved = FindItem(rig.Panel, second);
        Assert.Equal(start, moved.StartTime, 4);
        Assert.Equal(TrackLabelled(rig.Panel, "target").Id, moved.TrackId);

        Undo();
        Assert.Equal("$self", second.EntityName);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void ATimeLockedAction_DroppedOnARowOfAKind_IsRefused_AndAnotherTimeIsNeverWritten()
    {
        var rig = OpenTimeLockedClip();
        var sequence = (SequenceCutsceneActionData)((ParallelCutsceneActionData)rig.Session.Asset.RootAction!).Actions[0];
        var second = (PlayClipCutsceneActionData)sequence.Actions[1];
        var item = FindItem(rig.Panel, second);

        DragToRow(rig, item, GrabSecondsOf(item), TrackLabelled(rig.Panel, "Flow"));
        Assert.Equal("Only a role row or an entity row can receive an action, not 'Flow'.", rig.Panel.LastRetargetRefusal);
        Assert.Equal("$self", second.EntityName);

        // A release at another time than its own is refused by the policy: nothing reaches the document.
        item = FindItem(rig.Panel, second);
        rig.Timeline.CommitDraggedItem(item.Id, item.StartTime + 0.5f, TrackLabelled(rig.Panel, "target").Id);
        Assert.Equal("$self", second.EntityName);
        Assert.Same(second, sequence.Actions[1]);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void OnlyATimeLockedActionWithAnEntity_ChangesTrackWithItsTimeLocked()
    {
        var rig = OpenDragTree();

        // c2 has no entity; a has a drag in time, which already changes row.
        Assert.False(FindItem(rig.Panel, rig.C2).CanChangeTrack);
        Assert.False(FindItem(rig.Panel, rig.A).CanChangeTrack);
        Assert.DoesNotContain("Drag to another row", FindItem(rig.Panel, rig.C2).ToolTipText, StringComparison.Ordinal);
    }

    private static CutsceneTimelineItemInfo InfoOf(TimelineItem item) => (CutsceneTimelineItemInfo)item.Source!;

    private static void Undo()
    {
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void OnlyTheItemsThePlacementRuleAllows_AreEditableAndMovable_WithNoResize_AndTheTracksStayReadOnly()
    {
        var rig = OpenDragTree();
        var model = rig.Timeline.Model!;

        // a: first child of an At; b: direct child of a Parallel; c1: first of a Sequence that is a child of a Parallel.
        foreach (var draggable in new[] { rig.A, rig.B, rig.C1 })
        {
            var item = FindItem(rig.Panel, draggable);
            Assert.True(item.IsEditable);
            Assert.True(item.CanMove);
            Assert.True(InfoOf(item).CanDrag);
        }

        // c2: second child of a Sequence; the first Wait of the root: child of the root.
        foreach (var fixedAction in new[] { rig.C2, rig.Root.Actions[0] })
        {
            var item = FindItem(rig.Panel, fixedAction);
            Assert.True(item.IsEditable);
            Assert.False(item.CanMove);
            Assert.False(InfoOf(item).CanDrag);
        }

        // Every item of this tree is a Wait with a duration: the right edge of each can be resized, never the left one.
        Assert.All(model.Items, item =>
        {
            Assert.False(item.CanResizeStart);
            Assert.True(item.CanResizeEnd);
        });
        Assert.All(model.Tracks, track => Assert.False(track.IsEditable));
        Assert.IsType<CutsceneTimelineEditPolicy>(rig.Timeline.EditPolicy);
    }

    [Fact]
    public void TheLowestInstantOfAnItem_IsWhereTheDelayOfItsAtWouldBeZero()
    {
        var rig = OpenDragTree();

        // The Parallel starts at 1 s: a is at 1.5 s through an At of 0.5 s; b and c1 are at 1 s and would be wrapped (delay 0).
        Assert.Equal(1f, InfoOf(FindItem(rig.Panel, rig.A)).LowestInstantSeconds, 4);
        Assert.Equal(1f, InfoOf(FindItem(rig.Panel, rig.B)).LowestInstantSeconds, 4);
        Assert.Equal(1f, InfoOf(FindItem(rig.Panel, rig.C1)).LowestInstantSeconds, 4);
        Assert.Equal(1.5f, FindItem(rig.Panel, rig.A).StartTime, 4);
    }

    [Fact]
    public void TheToolTipOfAnItemThatCanBeDragged_SaysSo_AndTheOthersAreUnchanged()
    {
        var rig = OpenDragTree();

        Assert.Contains("Drag in time: changes the delay of its At (now 0.5 s).", FindItem(rig.Panel, rig.A).ToolTipText);
        Assert.Contains("Drag in time: wraps it in an At.", FindItem(rig.Panel, rig.B).ToolTipText);
        Assert.DoesNotContain("Drag in time", FindItem(rig.Panel, rig.C2).ToolTipText);
        Assert.StartsWith("Wait", FindItem(rig.Panel, rig.C2).ToolTipText);
    }

    [Fact]
    public void ThePolicy_AlignsOnFrames_StopsAtTheLowestInstant_AndLeavesOtherItemsAlone()
    {
        var rig = OpenDragTree();
        var policy = new CutsceneTimelineEditPolicy();
        var model = rig.Timeline.Model!;
        TimelineSnapContext Snap(TimelineItem? item) => new() { Model = model, Item = item, SnapSettings = rig.Timeline.SnapSettings };
        var a = FindItem(rig.Panel, rig.A);
        var c2 = FindItem(rig.Panel, rig.C2);

        Assert.Equal(2f + (1f / 60f), policy.SnapTime(2.0f + (1f / 60f) + 0.004f, Snap(a)), 4);
        Assert.Equal(1f, policy.SnapTime(0.2f, Snap(a)), 4);
        Assert.Equal(1f, policy.SnapTime(1f - 0.001f, Snap(a)), 4);

        // An item that is not dragged, or no item: the time is returned as it is.
        Assert.Equal(0.1234f, policy.SnapTime(0.1234f, Snap(c2)));
        Assert.Equal(0.1234f, policy.SnapTime(0.1234f, Snap(null)));

        Assert.True(policy.CanMoveItem(a, model.Tracks[0], 2f));
        Assert.False(policy.CanMoveItem(c2, model.Tracks[0], 2f));
        Assert.True(policy.CanResizeItem(a, 1f, 2f));
        Assert.False(policy.CanInsertItem(model.Tracks[0], 1f));
        Assert.True(policy.ValidateMove(model, a, model.Tracks[0], 2f, 1f).IsValid);

        // The control only calls the policy while the snapping is enabled.
        Assert.True(rig.Timeline.SnapSettings.IsEnabled);
        Assert.Equal(1f, rig.Timeline.SnapTime(0.3f, a), 4);
    }

    [Fact]
    public void DraggingTheFirstChildOfAnAt_WritesTheDelayOfTheAt_ToAFrame_InOneEntry_AndUndoes()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);
        Assert.Equal(0.5f, rig.At.Seconds);

        // The bar starts at 1.5 s and is grabbed 0.3 s after its start: it keeps that gap, so its start goes to 1.9 s.
        Drag(rig, a, 1.8f, 2.2f);

        Assert.Equal(0.9f, rig.At.Seconds, 1f / 60f);
        Assert.Equal(1.9f, FindItem(rig.Panel, rig.A).StartTime, 1f / 60f);
        Assert.Same(rig.A, rig.Document.SelectedAction);
        Assert.True(rig.Document.IsDirty);
        Assert.Null(rig.Panel.LastPlaceRefusal);
        Assert.NotNull(rig.Panel.LastPlaceRequestSeconds);

        Undo();
        Assert.Equal(0.5f, rig.At.Seconds);
        Assert.False(EditorHistoryService.Current.CanUndo);
        Assert.False(rig.Document.IsDirty);
    }

    [Fact]
    public void DraggingADirectChildOfAParallel_WrapsItInAnAt_InOneEntry_AndKeepsTheInstance()
    {
        var rig = OpenDragTree();
        var b = FindItem(rig.Panel, rig.B);
        var b0 = rig.B;
        int count = rig.Parallel.Actions.Count;
        Assert.Equal(1f, b.StartTime, 4);

        // The bar starts at 1 s and is grabbed 0.3 s after its start: it keeps that gap, so its start goes to 1.3 s.
        Drag(rig, b, 1.3f, 1.6f);

        Assert.Equal(count, rig.Parallel.Actions.Count);
        var wrapper = Assert.IsType<AtCutsceneActionData>(rig.Parallel.Actions[1]);
        Assert.Equal(0.3f, wrapper.Seconds, 1f / 60f);
        Assert.Same(b0, Assert.Single(wrapper.Actions));
        Assert.Equal(1.3f, FindItem(rig.Panel, b0).StartTime, 1f / 60f);

        Undo();
        Assert.Same(b0, rig.Parallel.Actions[1]);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void DraggingTheSecondChildOfASequence_ChangesNothing()
    {
        var rig = OpenDragTree();
        var c2 = FindItem(rig.Panel, rig.C2);
        float start = c2.StartTime;

        Drag(rig, c2, start + 0.3f, start + 1.0f);

        Assert.False(EditorHistoryService.Current.CanUndo);
        Assert.False(rig.Document.IsDirty);
        Assert.Null(rig.Panel.LastPlaceRequestSeconds);
        Assert.Equal(start, FindItem(rig.Panel, rig.C2).StartTime, 4);
    }

    [Fact]
    public void DraggingBeforeTheStartOfTheBlock_StopsAtTheLowestInstant()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);

        Drag(rig, a, 1.8f, 0.1f);

        Assert.Equal(0f, rig.At.Seconds);
        Assert.Equal(1f, FindItem(rig.Panel, rig.A).StartTime, 1f / 60f);
    }

    [Fact]
    public void DraggingBeyondTheRealEnd_IsPossible_ThanksToTheRoomAfterIt()
    {
        var rig = OpenDragTree();
        double real = rig.Panel.Layout.DurationSeconds;
        Assert.Equal(3d, real, 4);
        Assert.Equal(real + 2d, rig.Timeline.Model!.DurationSeconds, 4);

        // Zoom out so that the displayed duration is in the window.
        rig.Timeline.PixelsPerSecond = rig.Timeline.VisibleTimeAreaWidth / 6f;
        rig.Harness.AdvanceFrame(rig.Time += 16);
        var a = FindItem(rig.Panel, rig.A);

        // The bar starts at 1.5 s and is grabbed 0.3 s after its start: its start goes to 4.1 s.
        Drag(rig, a, 1.8f, 4.4f);

        Assert.Equal(0.5f + (4.1f - 1.5f), rig.At.Seconds, 1f / 60f);
        Assert.True(FindItem(rig.Panel, rig.A).StartTime > (float)real);
    }

    [Fact]
    public void ThePanel_KeepsTheGrabOffsetOfTheBarsItDrags()
    {
        var rig = OpenDragTree();

        Assert.True(rig.Timeline.KeepGrabOffsetEnabled);
    }

    [Fact]
    public void GrabbingABarInTheMiddle_AndDraggingItByHalfASecond_MovesItByHalfASecond_NotByItsLength()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);
        Assert.Equal(1f, a.Duration, 4);

        // The bar of a is 1 s long, starts at 1.5 s and is grabbed in its middle (2 s): the delay grows by 0.5 s, not by 1 s.
        Drag(rig, a, 2.0f, 2.5f);

        Assert.Equal(1.0f, rig.At.Seconds, 1f / 60f);
        Assert.Equal(2.0f, FindItem(rig.Panel, rig.A).StartTime, 1f / 60f);
    }

    [Fact]
    public void GrabbingABarAtItsStart_PutsItsStartUnderTheCursor_AsBefore()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);

        Drag(rig, a, 1.5f, 2.2f);

        Assert.Equal(1.2f, rig.At.Seconds, 1f / 60f);
        Assert.Equal(2.2f, FindItem(rig.Panel, rig.A).StartTime, 1f / 60f);
    }

    [Fact]
    public void AShakyClickInTheMiddleOfABar_DoesNotJumpByHalfItsLength()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);
        Point from = ScreenPoint(rig, a, 2.0f);
        var harness = rig.Harness;

        // Press in the middle of the bar, move by 4 px (the drag starts after 3 px), then by one more pixel, and release.
        harness.AdvanceFrame(rig.Time += 16, from, MGUI.Shared.Input.Mouse.MouseButton.Left);
        harness.AdvanceFrame(rig.Time += 16, new Point(from.X + 4, from.Y), MGUI.Shared.Input.Mouse.MouseButton.Left);
        var moved = new Point(from.X + 5, from.Y);
        harness.AdvanceFrame(rig.Time += 16, moved, MGUI.Shared.Input.Mouse.MouseButton.Left);
        harness.AdvanceFrame(rig.Time += 16, moved);
        harness.AdvanceFrame(rig.Time += 16, moved);

        // Without the grab offset the delay would be 0.5 s further (half of the bar); now it moves by the 5 px at most, to a frame.
        Assert.NotNull(rig.Panel.LastPlaceRequestSeconds);
        float movedSeconds = 5f / rig.Timeline.PixelsPerSecond;
        Assert.InRange(rig.At.Seconds, 0.5f, 0.5f + movedSeconds + (1f / 60f));
    }

    [Fact]
    public void ADragThatEndsWhereItStarted_ChangesNothing()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);

        Drag(rig, a, 2.0f, 2.0f);

        Assert.Equal(0.5f, rig.At.Seconds);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void ControlDragging_DoesNothing()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);
        int actions = CutsceneActionTree.CountActions(rig.Session.Asset.RootAction!);

        Drag(rig, a, 1.8f, 2.4f, [Microsoft.Xna.Framework.Input.Keys.LeftControl]);

        Assert.Equal(0.5f, rig.At.Seconds);
        Assert.Equal(actions, CutsceneActionTree.CountActions(rig.Session.Asset.RootAction!));
        Assert.False(EditorHistoryService.Current.CanUndo);
        Assert.Null(rig.Panel.LastPlaceRequestSeconds);
    }

    [Fact]
    public void TheGenericShortcutsOnADraggableItem_AreTakenWithoutDoingAnything()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);
        rig.Timeline.SetSelectedItemId(a.Id, true);
        int actions = CutsceneActionTree.CountActions(rig.Session.Asset.RootAction!);

        // The control marks these as handled while a draggable item is selected, but no one listens to its requests.
        Assert.True(rig.Timeline.TryDuplicateSelectedItem(1f));
        Assert.True(rig.Timeline.TryCopySelectedItem());
        Assert.False(rig.Timeline.TryPasteToSelectedTrack(1f));
        Assert.False(rig.Timeline.TryInsertAtSelectedTrack(1f));

        Assert.Equal(actions, CutsceneActionTree.CountActions(rig.Session.Asset.RootAction!));
        Assert.False(EditorHistoryService.Current.CanUndo);

        // ADR-0280 (P11): the panel listens to the delete request, which removes the action, in one entry of the history.
        var removed = rig.A;
        Assert.True(rig.Timeline.TryDeleteSelectedItem());
        Assert.DoesNotContain(removed, Flatten(rig.Session.Asset.RootAction!));
        Assert.True(EditorHistoryService.Current.CanUndo);
        Undo();
        Assert.Contains(removed, Flatten(rig.Session.Asset.RootAction!));
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void ARefusedDrop_ChangesNothing_AndRecordsTheMessage()
    {
        var rig = OpenDragTree(historyContext: false);
        var a = FindItem(rig.Panel, rig.A);

        // The same call the release of a drag makes.
        rig.Timeline.CommitDraggedItemTime(a.Id, 2.2f);

        Assert.Equal(0.5f, rig.At.Seconds);
        Assert.NotNull(rig.Panel.LastPlaceRefusal);
        Assert.Equal(2.2f, rig.Panel.LastPlaceRequestSeconds);
        Assert.False(rig.Document.IsDirty);
    }

    [Fact]
    public void TheModelShowsTheRealDurationPlusRoom_ButThePlayheadAndTheSeeksKeepTheRealDuration()
    {
        var rig = OpenDragTree();
        double real = rig.Panel.Layout.DurationSeconds;

        Assert.Equal(real + Math.Max(real / 4d, 2d), CutsceneTimelinePanel.GetDisplayedDuration(real, true), 6);
        Assert.Equal(2d + 2d, CutsceneTimelinePanel.GetDisplayedDuration(2d, true), 6);
        Assert.Equal(20d + 5d, CutsceneTimelinePanel.GetDisplayedDuration(20d, true), 6);
        Assert.Equal((float)CutsceneTimelinePanel.GetDisplayedDuration(real, true), rig.Timeline.Model!.DurationSeconds);

        // A request in the room after the end is bounded to the real duration, and the playhead stays there.
        rig.Timeline.NotifyTimeScrubbed((float)real + 1.5f);
        Assert.Equal((float)real, rig.Panel.LastSeekRequestSeconds);
        rig.Panel.Update();
        Assert.True(rig.Panel.PlayheadSeconds <= (float)real);
    }

    [Fact]
    public void TheZoomFit_ReadsTheDisplayedDuration_RoomIncludedWhenTheModelHasRoom()
    {
        var rig = OpenDragTree();
        Settle(rig.Harness, rig.Panel);
        var timeline = rig.Timeline;

        float width = timeline.VisibleTimeAreaWidth;
        Assert.True(timeline.Model!.DurationSeconds > (float)rig.Panel.Layout.DurationSeconds);
        float expected = Math.Clamp(width / (timeline.Model.DurationSeconds * 1.04f), timeline.MinimumPixelsPerSecond, timeline.MaximumPixelsPerSecond);
        Assert.Equal(expected, timeline.PixelsPerSecond, 0.5f);
    }

    private static float GetMaxScrollX(TimelineControl timeline)
    {
        return timeline.ViewTransform.GetMaxScrollX(timeline.GetTimelineEndSeconds(), timeline.VisibleTimeAreaWidth);
    }

    [Fact]
    public void TheSample_HasNoRoomAfterItsEnd_AndItsContentFitsTheVisibleWidthAfterTheFit()
    {
        var (harness, panel, _, _) = Open(Path.Combine(Path.GetDirectoryName(FindSampleCutscene())!, "exit.cutscene"));
        Settle(harness, panel);
        var timeline = panel.Timeline!;

        // The fit leaves nothing to scroll: no horizontal overflow, so the bar does not take the height of a row.
        Assert.True(timeline.VisibleTimeAreaWidth > 0f);
        Assert.True(GetMaxScrollX(timeline) <= 0.5f, $"horizontal overflow of {GetMaxScrollX(timeline)} px");
        Assert.True(timeline.ViewTransform.GetContentWidth(timeline.GetTimelineEndSeconds()) <= timeline.VisibleTimeAreaWidth + 0.5f);
        Assert.False(timeline.IsVerticalScrollBarVisible);

        // No item of exit.cutscene can be dragged: the model shows the real duration.
        Assert.All(timeline.Model!.Items, item => Assert.False(item.CanMove));
        Assert.Equal((float)panel.Layout.DurationSeconds, timeline.Model.DurationSeconds);
    }

    [Fact]
    public void ADocumentWithADraggableItem_KeepsTheRoomAfterItsEnd_AndItsContentFitsTheVisibleWidthAfterTheFit()
    {
        var rig = OpenDragTree();
        Settle(rig.Harness, rig.Panel);
        var timeline = rig.Timeline;
        double real = rig.Panel.Layout.DurationSeconds;

        Assert.Contains(timeline.Model!.Items, item => item.CanMove);
        Assert.Equal((float)CutsceneTimelinePanel.GetDisplayedDuration(real, true), timeline.Model.DurationSeconds);
        Assert.Equal((float)(real + 2d), timeline.Model.DurationSeconds);
        Assert.True(GetMaxScrollX(timeline) <= 0.5f, $"horizontal overflow of {GetMaxScrollX(timeline)} px");
        Assert.True(timeline.ViewTransform.GetContentWidth(timeline.Model.DurationSeconds) <= timeline.VisibleTimeAreaWidth + 0.5f);
    }

    [Fact]
    public void TheDisplayedDuration_HasRoomOnlyWhenAnItemCanBeDragged()
    {
        Assert.Equal(3d, CutsceneTimelinePanel.GetDisplayedDuration(3d, false), 6);
        Assert.Equal(3d + 2d, CutsceneTimelinePanel.GetDisplayedDuration(3d, true), 6);
        Assert.Equal(20d + 5d, CutsceneTimelinePanel.GetDisplayedDuration(20d, true), 6);
        Assert.Equal(0d, CutsceneTimelinePanel.GetDisplayedDuration(double.NaN, false), 6);
    }

    [Fact]
    public void AfterTheFit_ABarCanStillBeDraggedBeyondTheRealEnd_WithoutAnyZoom()
    {
        var rig = OpenDragTree();
        Settle(rig.Harness, rig.Panel);
        rig.Time += 200;
        double real = rig.Panel.Layout.DurationSeconds;
        var a = FindItem(rig.Panel, rig.A);

        // The bar starts at 1.5 s and is grabbed 0.3 s after its start: its start goes to 4.1 s, after the real end (3 s).
        Drag(rig, a, 1.8f, 4.4f);

        Assert.Equal(0.5f + (4.1f - 1.5f), rig.At.Seconds, 1f / 60f);
        Assert.True(FindItem(rig.Panel, rig.A).StartTime > (float)real);
    }

    // ---- Adding at the cursor time (ADR-0141, P9) ---------------------------------------------------------------------

    private static MGContextMenu? EmptySpaceMenu(DragRig rig, float cursorSeconds)
    {
        var track = rig.Timeline.Model!.Tracks[0];
        return rig.Timeline.CreateContextMenu(track, null, cursorSeconds);
    }

    private static MGContextMenuButton FindAddHereEntry(MGContextMenu menu, string category, string type)
    {
        var categoryButton = CutsceneMenuProbe.Button(CutsceneMenuProbe.Button(menu, "Add here").Submenu!, category);
        return CutsceneMenuProbe.Button(categoryButton.Submenu!, type);
    }

    [Fact]
    public void TheEmptySpaceWithAParallelSelected_OffersAddHere_AndAnEntryAddsAnAtAtTheCursorTime()
    {
        var rig = OpenDragTree();
        rig.Document.SelectAction(rig.Parallel);
        int count = rig.Parallel.Actions.Count;

        var menu = EmptySpaceMenu(rig, 2.5f);

        Assert.NotNull(menu);
        Assert.Equal(["Add here"], CutsceneMenuProbe.Labels(menu!));
        var categories = CutsceneMenuProbe.Labels(CutsceneMenuProbe.Button(menu!, "Add here").Submenu!);
        Assert.Contains(CutsceneActionCatalog.FlowCategory, categories);
        Assert.Contains(CutsceneActionCatalog.TimingCategory, categories);

        CutsceneMenuProbe.Trigger(FindAddHereEntry(menu!, CutsceneActionCatalog.TimingCategory, CutsceneActionTypes.Wait));

        // The Parallel starts at 1 s: the At waits 1.5 s, at the end of the Parallel, and holds a new Wait; the action is selected.
        Assert.Equal(count + 1, rig.Parallel.Actions.Count);
        var added = Assert.IsType<AtCutsceneActionData>(rig.Parallel.Actions[^1]);
        Assert.Equal(1.5f, added.Seconds, 3);
        var wait = Assert.IsType<WaitCutsceneActionData>(Assert.Single(added.Actions));
        Assert.Same(wait, rig.Document.SelectedAction);

        // One entry of the history: a single undo removes it.
        Undo();
        Assert.Equal(count, rig.Parallel.Actions.Count);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void TheEmptySpaceBeforeTheParallel_AddsAnAtWithNoDelay()
    {
        var rig = OpenDragTree();
        rig.Document.SelectAction(rig.Parallel);

        var menu = EmptySpaceMenu(rig, 0.25f);

        Assert.NotNull(menu);
        CutsceneMenuProbe.Trigger(FindAddHereEntry(menu!, CutsceneActionCatalog.TimingCategory, CutsceneActionTypes.Wait));
        Assert.Equal(0f, Assert.IsType<AtCutsceneActionData>(rig.Parallel.Actions[^1]).Seconds);
    }

    [Fact]
    public void TheEmptySpaceWithAnActionInsideAnAtInAParallelSelected_AddsToThatParallel()
    {
        var rig = OpenDragTree();
        rig.Document.SelectAction(rig.A);
        int count = rig.Parallel.Actions.Count;

        var menu = EmptySpaceMenu(rig, 3f);

        Assert.NotNull(menu);
        CutsceneMenuProbe.Trigger(FindAddHereEntry(menu!, CutsceneActionCatalog.TimingCategory, CutsceneActionTypes.Wait));
        Assert.Equal(count + 1, rig.Parallel.Actions.Count);
        Assert.Equal(2f, Assert.IsType<AtCutsceneActionData>(rig.Parallel.Actions[^1]).Seconds, 3);
    }

    [Fact]
    public void TheEmptySpaceWithNoParallelToReceiveTheAction_HasNoMenu_AndChangesNothing()
    {
        var rig = OpenDragTree();
        var track = rig.Timeline.Model!.Tracks[0];
        int actions = CutsceneActionTree.CountActions(rig.Root);

        // The root Sequence, an action of the root, and no selection: none is in a Parallel.
        foreach (CutsceneActionData? selection in new CutsceneActionData?[] { rig.Root, rig.Root.Actions[0], null })
        {
            rig.Document.SelectAction(selection);
            Assert.Null(rig.Timeline.CreateContextMenu(track, null, 2f));
        }

        Assert.Equal(actions, CutsceneActionTree.CountActions(rig.Root));
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void TheEmptySpaceWithoutDocumentOrHistoryContext_HasNoMenu()
    {
        var rig = OpenDragTree(historyContext: false);
        var track = rig.Timeline.Model!.Tracks[0];
        rig.Document.SelectAction(rig.Parallel);
        Assert.Null(rig.Timeline.CreateContextMenu(track, null, 2f));

        rig.Panel.SetEditorPanel(null);
        Assert.Null(rig.Timeline.CreateContextMenu(track, null, 2f));
    }

    [Fact]
    public void TheMenuOfAnItem_IsStillTheStructureMenu_WithoutAddHere()
    {
        var rig = OpenDragTree();
        rig.Document.SelectAction(rig.Parallel);
        var item = FindItem(rig.Panel, rig.B);
        var track = rig.Timeline.Model!.Tracks.Single(candidate => candidate.Id == item.TrackId);

        var menu = rig.Timeline.CreateContextMenu(track, item, 2f);

        Assert.NotNull(menu);
        Assert.Same(rig.B, rig.Document.SelectedAction);
        var labels = CutsceneMenuProbe.Labels(menu!);
        Assert.Contains("Add", labels);
        Assert.Contains("Wrap in", labels);
        Assert.Contains("Delete", labels);
        Assert.DoesNotContain("Add here", labels);
    }

    [Fact]
    public void TheDiagnostics_SayForEachItemWhatDraggingItDoes_TheLowestInstant_AndWhereEachParallelStarts()
    {
        var rig = OpenDragTree();
        var builder = new System.Text.StringBuilder();

        rig.Panel.AppendAutomationState(builder);
        string text = builder.ToString();
        var lines = text.Split((char)10);

        var itemLines = lines.Where(line => line.StartsWith("  - Item track", StringComparison.Ordinal)).ToArray();

        // a: first child of the At at actions[0] of the Parallel (actions[1] of the root), delay 0.5 s, lowest instant 1 s.
        var changeLine = Assert.Single(itemLines, line => line.Contains("drag: changes the At root_action.actions[1].actions[0] (seconds 0.5); lowest 1 s"));
        Assert.Contains("start 1.5 s", changeLine);
        // b: direct child of the Parallel; c1: first of a Sequence in the Parallel, so the Sequence is wrapped.
        Assert.Single(itemLines, line => line.Contains("drag: wraps root_action.actions[1].actions[1] in an At (in the Parallel root_action.actions[1]); lowest 1 s"));
        Assert.Single(itemLines, line => line.Contains("drag: wraps root_action.actions[1].actions[2] in an At (in the Parallel root_action.actions[1]); lowest 1 s"));
        // The first Wait of the root and c2 (second of a Sequence): nothing.
        Assert.Equal(2, itemLines.Count(line => line.Contains("drag: none")));
        Assert.Contains("  - Parallel root_action.actions[1] starts at 1 s", text);
        Assert.Contains("  - Last drop: <none>; refusal: <none>", text);
    }

    // ---- Resizing a bar (ADR-0280, P1 to P5) --------------------------------------------------------------------------

    private DragRig OpenTree(JObject root)
    {
        var document = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Resize",
            ["type"] = "CutsceneAsset",
            ["version"] = 2,
            ["schema_version"] = 2,
            ["root_action"] = root,
        };
        string path = Path.Combine(_projectDirectory, "Resize-" + Guid.NewGuid().ToString("N") + ".cutscene");
        File.WriteAllText(path, document.ToString());
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(path, out var session));

        var harness = ContentBrowserViewTestHarness.Create(900, 400);
        var panel = new CutsceneTimelinePanel(harness.Window);
        harness.Window.SetContent(panel.CreateContent());
        var inspector = new CutsceneAssetInspectorPanel(harness.Window);
        _panels.Add(inspector);
        inspector.SetHistoryContextId(ContextId);
        EditorHistoryService.Current.SetActiveContext(Context);
        inspector.LoadAsset(session!, path);
        panel.SetEditorPanel(inspector);
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);
        panel.Update();
        harness.AdvanceFrame(32);
        return new DragRig { Harness = harness, Panel = panel, Document = inspector, Session = session! };
    }

    private static JObject SequenceOf(params JObject[] children) => Node("Sequence", children);

    private static JObject MoveSpriteNode() => new() { ["type"] = "MoveSprite", ["entity"] = "hero", ["x"] = 1, ["y"] = 1, ["speed"] = 1 };

    private static T ChildOf<T>(DragRig rig, int index) where T : CutsceneActionData => (T)rig.Root.Actions[index];

    [Fact]
    public void DraggingTheRightEdgeOfAWait_WritesTheSeconds_InOneEntry_TheFollowingItemsStartLater_AndUndoes()
    {
        var rig = OpenTree(SequenceOf(WaitNode(0.5), WaitNode(1)));
        var first = ChildOf<WaitCutsceneActionData>(rig, 0);
        var second = ChildOf<WaitCutsceneActionData>(rig, 1);
        Assert.Equal(0.5f, FindItem(rig.Panel, second).StartTime, 4);
        Assert.True(FindItem(rig.Panel, first).CanResizeEnd);

        // The bars touch and the second is longer: the end of the first is still what is grabbed.
        Drag(rig, FindItem(rig.Panel, first), 0.5f, 1.0f);

        Assert.Equal(1f, first.Seconds, 1f / 60f);
        Assert.Equal(1f, second.Seconds);
        Assert.Equal(first.Seconds, FindItem(rig.Panel, second).StartTime, 4);
        Assert.Equal(MathF.Round(first.Seconds * 60f), first.Seconds * 60f, 0.001f);
        Assert.Same(first, rig.Document.SelectedAction);
        Assert.True(rig.Document.IsDirty);
        Assert.NotNull(rig.Panel.LastResizeRequestSeconds);
        Assert.Null(rig.Panel.LastResizeRefusal);
        Assert.Null(rig.Panel.LastPlaceRequestSeconds);

        Undo();
        Assert.Equal(0.5f, first.Seconds);
        Assert.Equal(0.5f, FindItem(rig.Panel, second).StartTime, 4);
        Assert.False(EditorHistoryService.Current.CanUndo);
        Assert.False(rig.Document.IsDirty);
    }

    [Fact]
    public void TwoWaitsOfTheSameDurationThatTouch_TheRightEdgeOfTheFirstChangesTheFirst()
    {
        var rig = OpenTree(SequenceOf(WaitNode(1), WaitNode(1)));
        var first = ChildOf<WaitCutsceneActionData>(rig, 0);
        var second = ChildOf<WaitCutsceneActionData>(rig, 1);
        var firstItem = FindItem(rig.Panel, first);
        Assert.Equal(FindItem(rig.Panel, second).TrackId, firstItem.TrackId);

        Drag(rig, firstItem, 1.0f, 1.5f);

        Assert.Equal(1.5f, first.Seconds, 1f / 60f);
        Assert.Equal(1f, second.Seconds);
        Assert.True(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void DraggingTheRightEdgeOfATintSprite_DoesNotMoveTheItemThatFollows()
    {
        var rig = OpenTree(SequenceOf(
            new JObject { ["type"] = "TintSprite", ["entity"] = "hero", ["duration"] = 0.5 },
            WaitNode(2)));
        var tint = ChildOf<TintSpriteCutsceneActionData>(rig, 0);
        var wait = ChildOf<WaitCutsceneActionData>(rig, 1);
        var tintItem = FindItem(rig.Panel, tint);
        Assert.True(tintItem.CanResizeEnd);
        Assert.Equal(0f, FindItem(rig.Panel, wait).StartTime, 4);

        Drag(rig, tintItem, 0.5f, 1.2f);

        Assert.NotNull(tint.Duration);
        Assert.Equal(1.2f, tint.Duration!.Value, 1f / 60f);
        Assert.Equal(0f, FindItem(rig.Panel, wait).StartTime, 4);
    }

    [Fact]
    public void AMeasuredBarAndTheOpenBarOfExitOnInput_HaveNoResizeHandle_AndDraggingTheirRightEdgeChangesNothing()
    {
        var rig = OpenTree(SequenceOf(
            new JObject { ["type"] = "ExitOnInput", ["inputs"] = new JArray("confirm") },
            WaitNode(2),
            MoveSpriteNode()));
        var exit = ChildOf<ExitOnInputCutsceneActionData>(rig, 0);
        var move = ChildOf<MoveSpriteCutsceneActionData>(rig, 2);
        var exitItem = FindItem(rig.Panel, exit);
        var moveItem = FindItem(rig.Panel, move);

        Assert.False(exitItem.CanResizeEnd);
        Assert.False(InfoOf(exitItem).CanResize);
        Assert.False(moveItem.CanResizeEnd);
        Assert.False(InfoOf(moveItem).CanResize);
        Assert.True(exitItem.IsEditable);

        Drag(rig, exitItem, exitItem.StartTime + exitItem.Duration, exitItem.StartTime + exitItem.Duration + 0.5f);
        Drag(rig, moveItem, moveItem.StartTime + moveItem.Duration, moveItem.StartTime + moveItem.Duration + 0.5f);

        Assert.False(EditorHistoryService.Current.CanUndo);
        Assert.False(rig.Document.IsDirty);
        Assert.Null(rig.Panel.LastResizeRequestSeconds);
        Assert.Null(rig.Panel.LastPlaceRequestSeconds);
    }

    [Fact]
    public void APlacedClip_MovesByItsBody_AndIsResizedByItsRightEdge()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);
        Assert.True(a.CanMove);
        Assert.True(a.CanResizeEnd);
        float start = a.StartTime;
        float end = a.StartTime + a.Duration;

        // The right edge resizes: the delay of the At stays, only the duration of the Wait changes.
        Drag(rig, a, end, end + 0.5f);

        var wait = Assert.IsType<WaitCutsceneActionData>(rig.A);
        Assert.Equal(1.5f, wait.Seconds, 1f / 60f);
        Assert.Equal(0.5f, rig.At.Seconds);
        Assert.Equal(start, FindItem(rig.Panel, rig.A).StartTime, 4);
        Assert.Null(rig.Panel.LastPlaceRequestSeconds);

        Undo();
        Assert.Equal(1f, wait.Seconds);

        // The body still moves the clip, by the delay of the At.
        Drag(rig, FindItem(rig.Panel, rig.A), start + 0.3f, start + 0.8f);
        Assert.Equal(1.0f, rig.At.Seconds, 1f / 60f);
        Assert.Equal(1f, wait.Seconds);
    }

    [Fact]
    public void ABarNarrowerThanTenPixels_CannotBeResizedByTheMouse_ButStaysMovable()
    {
        var rig = OpenTree(SequenceOf(WaitNode(1), Node("Parallel", AtNode(0.5, WaitNode(0.1)), WaitNode(2))));
        var a = FindItem(rig.Panel, rig.A);

        // At the lowest zoom the bar is 4.8 px wide: below two handle widths the control gives no resize zone, so its end is only
        // the body of the bar, which a drag moves.
        rig.Timeline.PixelsPerSecond = rig.Timeline.MinimumPixelsPerSecond;
        rig.Harness.AdvanceFrame(rig.Time += 16);
        Assert.True(a.Duration * rig.Timeline.PixelsPerSecond < 10f);
        float end = a.StartTime + a.Duration;
        Drag(rig, a, end - (1f / rig.Timeline.PixelsPerSecond), end + 0.5f);

        Assert.Equal(0.1f, Assert.IsType<WaitCutsceneActionData>(rig.A).Seconds, 1f / 60f);
        Assert.Null(rig.Panel.LastResizeRequestSeconds);
        Assert.NotNull(rig.Panel.LastPlaceRequestSeconds);
        Assert.True(rig.At.Seconds > 0.5f);
    }

    [Fact]
    public void ThePolicy_AlignsTheDurationOnTheFrames_AtLeastOneFrameAfterTheStart_ForTheEndOfAResizableBar()
    {
        var rig = OpenDragTree();
        var policy = new CutsceneTimelineEditPolicy();
        var model = rig.Timeline.Model!;
        TimelineSnapContext Snap(TimelineItem? item, TimelineSnapEdge edge) => new() { Model = model, Item = item, SnapSettings = rig.Timeline.SnapSettings, Edge = edge };
        var a = FindItem(rig.Panel, rig.A);
        var c2 = FindItem(rig.Panel, rig.C2);
        Assert.True(InfoOf(a).CanResize);

        // a starts at 1.5 s: the end is the start plus a whole number of frames, never less than one.
        Assert.Equal(1.5f + (90f / 60f), policy.SnapTime(1.5f + 1.5f + 0.004f, Snap(a, TimelineSnapEdge.End)), 4);
        Assert.Equal(1.5f + (1f / 60f), policy.SnapTime(1.5f, Snap(a, TimelineSnapEdge.End)), 4);
        Assert.Equal(1.5f + (1f / 60f), policy.SnapTime(0.2f, Snap(a, TimelineSnapEdge.End)), 4);

        // The start edge of an item is still aligned the way a move is.
        Assert.Equal(1f, policy.SnapTime(0.3f, Snap(a, TimelineSnapEdge.Start)), 4);

        // An item that cannot be dragged keeps the time as it is for a start edge, and its right edge can be resized.
        Assert.Equal(0.1234f, policy.SnapTime(0.1234f, Snap(c2, TimelineSnapEdge.Start)));
        Assert.True(policy.CanResizeItem(c2, c2.StartTime, 2f));

        // A measured bar is not resized, and its time is returned as it is.
        var measured = OpenTree(SequenceOf(WaitNode(1), MoveSpriteNode()));
        var move = FindItem(measured.Panel, ChildOf<MoveSpriteCutsceneActionData>(measured, 1));
        Assert.False(policy.CanResizeItem(move, move.StartTime, 2f));
        var moveContext = new TimelineSnapContext { Model = measured.Timeline.Model!, Item = move, SnapSettings = measured.Timeline.SnapSettings, Edge = TimelineSnapEdge.End };
        Assert.Equal(0.1234f, policy.SnapTime(0.1234f, moveContext));
    }

    [Fact]
    public void ResizeActionTo_IsRefusedOnAnActionWithoutDuration_WhenTheDurationIsTheSame_AndInAPlaySession()
    {
        var rig = OpenTree(SequenceOf(WaitNode(1), MoveSpriteNode()));
        var wait = ChildOf<WaitCutsceneActionData>(rig, 0);
        var move = ChildOf<MoveSpriteCutsceneActionData>(rig, 1);

        Assert.NotNull(rig.Document.ResizeActionTo(move, 2d));
        Assert.NotNull(rig.Document.ResizeActionTo(wait, 1d));
        Assert.NotNull(rig.Document.ResizeActionTo(wait, double.NaN));
        Assert.NotNull(rig.Document.ResizeActionTo(new WaitCutsceneActionData(), 2d));
        Assert.False(EditorHistoryService.Current.CanUndo);

        EditorHistoryService.Current.IsSuspended = true;
        Assert.Contains("play session", rig.Document.ResizeActionTo(wait, 2d));
        Assert.Equal(1f, wait.Seconds);
        EditorHistoryService.Current.IsSuspended = false;

        Assert.Null(rig.Document.ResizeActionTo(wait, 2d));
        Assert.Equal(2f, wait.Seconds);
        Assert.Same(wait, rig.Document.SelectedAction);
    }

    [Fact]
    public void ARefusedResize_ChangesNothing_AndTheDiagnosticsSayWhat()
    {
        var rig = OpenTree(SequenceOf(WaitNode(1), WaitNode(2)));
        var wait = ChildOf<WaitCutsceneActionData>(rig, 0);
        var item = FindItem(rig.Panel, wait);
        var builder = new System.Text.StringBuilder();
        rig.Panel.AppendAutomationState(builder);
        Assert.Contains("  - Last resize: <none>; refusal: <none>", builder.ToString());

        // The same call the release of a drag makes, in a play session where the edits are refused.
        EditorHistoryService.Current.IsSuspended = true;
        rig.Timeline.CommitDraggedItemResize(item.Id, item.StartTime, 1.5f);
        EditorHistoryService.Current.IsSuspended = false;

        Assert.Equal(1f, wait.Seconds);
        Assert.Equal(1.5f, rig.Panel.LastResizeRequestSeconds);
        Assert.NotNull(rig.Panel.LastResizeRefusal);
        Assert.False(rig.Document.IsDirty);
        builder.Clear();
        rig.Panel.AppendAutomationState(builder);
        Assert.Contains("  - Last resize: 1.500 s; refusal: Cutscene edits are disabled during a play session.", builder.ToString());
    }

    // ---- Snapping to the other items and to the playhead (ADR-0280, P6 to P8) -----------------------------------------------

    private const float HalfFrameSeconds = 1f / 120f;

    private static float PixelsToSeconds(DragRig rig, float pixels) => pixels / rig.Timeline.PixelsPerSecond;

    [Fact]
    public void APlacedClipReleasedFourPixelsFromTheStartOfANeighbour_TakesThatTime_AndAtTwentyPixelsTakesTheAlignedCursorTime()
    {
        // The Parallel starts at 1 s; the clip a (0.3 s) is at 1.5 s; the Wait b lasts from 1 s to 3 s.
        var rig = OpenTree(SequenceOf(WaitNode(1), Node("Parallel", AtNode(0.5, WaitNode(0.3)), WaitNode(2))));
        Assert.True(rig.Timeline.PixelsPerSecond > 40f);
        var a = FindItem(rig.Panel, rig.A);
        var b = FindItem(rig.Panel, rig.B);
        Assert.Equal(1.5f, a.StartTime, 4);
        float bEnd = b.StartTime + b.Duration;
        float grab = a.StartTime + 0.1f;

        // The start of the clip is released 4 px after the end of b: it takes that time, to half a frame (P7).
        Drag(rig, a, grab, bEnd + PixelsToSeconds(rig, 4f) + 0.1f);
        float start = rig.Parallel.Actions.Count > 0 ? 1f + rig.At.Seconds : 0f;
        Assert.InRange(MathF.Abs(start - bEnd), 0f, HalfFrameSeconds + 1e-3f);
        Assert.Null(rig.Panel.LastPlaceRefusal);
        Undo();
        Assert.Equal(0.5f, rig.At.Seconds);

        // Released 20 px after it: nothing is near, the time is the cursor time aligned on the frames.
        float wanted = bEnd + PixelsToSeconds(rig, 20f);
        Drag(rig, FindItem(rig.Panel, rig.A), grab, wanted + 0.1f);
        start = 1f + rig.At.Seconds;
        Assert.InRange(MathF.Abs(start - wanted), 0f, PixelsToSeconds(rig, 1f) + (1f / 60f));
        Assert.True(MathF.Abs(start - bEnd) > 2f / 60f, "the clip was snapped from 20 px");
        Assert.Equal(MathF.Round(start * 60f), start * 60f, 0.01f);
    }

    [Fact]
    public void TheRightEdgeOfAWaitReleasedFourPixelsFromThePlayhead_SnapsToIt_WhenThePreviewIsNotPlaying()
    {
        var rig = OpenTree(SequenceOf(WaitNode(1), WaitNode(3)));
        var first = ChildOf<WaitCutsceneActionData>(rig, 0);
        var item = FindItem(rig.Panel, first);
        rig.Timeline.SetCurrentTimeSeconds(2f);

        // The Wait that follows is not a candidate (it moves with the new end): only the playhead is within reach.
        Drag(rig, item, 1.0f, 2f + PixelsToSeconds(rig, 4f));
        Assert.InRange(MathF.Abs(first.Seconds - 2f), 0f, HalfFrameSeconds + 1e-3f);
        Assert.Null(rig.Panel.LastResizeRefusal);
        Undo();
        Assert.Equal(1f, first.Seconds);

        // 20 px from the playhead: no snapping.
        float wanted = 2f + PixelsToSeconds(rig, 20f);
        Drag(rig, FindItem(rig.Panel, first), 1.0f, wanted);
        Assert.InRange(MathF.Abs(first.Seconds - wanted), 0f, PixelsToSeconds(rig, 1f) + (1f / 60f));
        Assert.True(MathF.Abs(first.Seconds - 2f) > 2f / 60f, "the edge was snapped from 20 px");
    }

    [Fact]
    public void AClipWhoseAtHoldsTwoActions_DoesNotSnapToTheSecondOne()
    {
        var rig = OpenTree(SequenceOf(WaitNode(1), Node("Parallel", AtNode(0.5, WaitNode(0.5), WaitNode(0.5)), WaitNode(3))));
        var a = FindItem(rig.Panel, rig.A);
        var second = FindItem(rig.Panel, rig.At.Actions[1]);
        float secondStart = second.StartTime;
        float grab = a.StartTime + 0.1f;

        // The start of the dragged clip is released 6 px after the start of the second action of its own At, which moves with it.
        float wanted = secondStart + PixelsToSeconds(rig, 6f);
        Drag(rig, a, grab, wanted + 0.1f);

        float start = 1f + rig.At.Seconds;
        Assert.InRange(MathF.Abs(start - wanted), 0f, PixelsToSeconds(rig, 1f) + (1f / 60f));
        Assert.True(MathF.Abs(start - secondStart) > 1.5f / 60f, "the clip snapped to the action that moves with it");
    }

    [Fact]
    public void TheRightEdgeOfAWait_DoesNotSnapToTheStartOfTheItemThatFollowsIt()
    {
        var rig = OpenTree(SequenceOf(WaitNode(1), WaitNode(2)));
        var first = ChildOf<WaitCutsceneActionData>(rig, 0);
        var second = ChildOf<WaitCutsceneActionData>(rig, 1);
        float followerStart = FindItem(rig.Panel, second).StartTime;
        Assert.Equal(1f, followerStart, 4);

        // Released 6 px after the current end, which is where the follower starts: the follower moves with the new end, so it
        // is not a candidate and the duration is the aligned cursor time, not 1 s (which would be no change at all).
        float wanted = 1f + PixelsToSeconds(rig, 6f);
        Drag(rig, FindItem(rig.Panel, first), 1.0f, wanted);

        Assert.True(first.Seconds > 1f + (0.5f / 60f), $"the edge snapped to the follower: {first.Seconds}");
        Assert.InRange(MathF.Abs(first.Seconds - wanted), 0f, PixelsToSeconds(rig, 1f) + (1f / 60f));
        Assert.True(EditorHistoryService.Current.CanUndo);
    }

    // ---- The keyboard (ADR-0280, P10 to P14): the keys go through the MGUI desktop of the harness, like the keys of the editor. ----

    private static Point ClickAt(DragRig rig, TimelineItem item, float timeSeconds)
    {
        Point point = ScreenPoint(rig, item, timeSeconds);
        rig.Time = rig.Harness.Click(rig.Time + 16, point);
        return point;
    }

    /// <summary>Holds the modifiers one frame, presses the key on the next, then releases everything: one press edge for the desktop.</summary>
    private static void PressKey(DragRig rig, Point mouse, Keys key, params Keys[] held)
    {
        var harness = rig.Harness;
        if (held.Length > 0)
        {
            harness.AdvanceFrame(rig.Time += 16, mouse, null, held);
        }

        var down = new Keys[held.Length + 1];
        held.CopyTo(down, 0);
        down[^1] = key;
        harness.AdvanceFrame(rig.Time += 16, mouse, null, down);
        harness.AdvanceFrame(rig.Time += 16, mouse, null, held.Length > 0 ? held : null);
        harness.AdvanceFrame(rig.Time += 16, mouse);
    }

    private static MGElement? FocusedElement(DragRig rig) => rig.Harness.Desktop.FocusedKeyboardHandler;

    // ---- Several selected actions (ADR-0314, P8). ----

    /// <summary>A click with Ctrl held from the frame before the press to the frame after the release.</summary>
    private static void CtrlClick(DragRig rig, CutsceneActionData action, float timeSeconds)
    {
        Point point = ScreenPoint(rig, FindItem(rig.Panel, action), timeSeconds);
        Keys[] ctrl = [Keys.LeftControl];
        var harness = rig.Harness;
        harness.AdvanceFrame(rig.Time += 16, point, null, ctrl);
        harness.AdvanceFrame(rig.Time += 16, point, MGUI.Shared.Input.Mouse.MouseButton.Left, ctrl);
        harness.AdvanceFrame(rig.Time += 16, point, null, ctrl);
        harness.AdvanceFrame(rig.Time += 16, point);
    }

    private static void SelectAAndB(DragRig rig)
    {
        ClickAt(rig, FindItem(rig.Panel, rig.A), 1.6f);
        CtrlClick(rig, rig.B, 1.2f);
        Assert.Same(rig.B, rig.Document.SelectedAction);
        Assert.Equal([rig.A], rig.Panel.ExtraSelectedActions);
    }

    [Fact]
    public void CtrlClick_AddsAnActionAndTakesItOut_AndAClickWithoutCtrl_LeavesOneAction()
    {
        var rig = OpenDragTree();
        SelectAAndB(rig);
        Assert.True(rig.Timeline.IsItemSelected(FindItem(rig.Panel, rig.A).Id));
        Assert.True(rig.Timeline.IsItemSelected(FindItem(rig.Panel, rig.B).Id));

        // The last clicked leaves: the one added before it becomes the action of the document.
        CtrlClick(rig, rig.B, 1.2f);
        Assert.Same(rig.A, rig.Document.SelectedAction);
        Assert.Empty(rig.Panel.ExtraSelectedActions);
        Assert.False(rig.Timeline.IsItemSelected(FindItem(rig.Panel, rig.B).Id));

        CtrlClick(rig, rig.B, 1.2f);
        Assert.Equal([rig.A], rig.Panel.ExtraSelectedActions);
        ClickAt(rig, FindItem(rig.Panel, rig.B), 1.2f);
        Assert.Same(rig.B, rig.Document.SelectedAction);
        Assert.Empty(rig.Panel.ExtraSelectedActions);
        Assert.False(rig.Timeline.IsItemSelected(FindItem(rig.Panel, rig.A).Id));
    }

    [Fact]
    public void DraggingOneOfTwoSelectedActions_MovesBothByTheSameOffset_InOneEntry_AndTheSelectionSurvivesTheRebuild()
    {
        var rig = OpenDragTree();
        SelectAAndB(rig);
        var at = rig.At;
        var b = rig.B;
        Assert.Equal(1.5f, FindItem(rig.Panel, rig.A).StartTime, 3);
        Assert.Equal(1.0f, FindItem(rig.Panel, b).StartTime, 3);

        Drag(rig, FindItem(rig.Panel, rig.A), 1.6f, 2.1f);
        rig.Panel.Update();

        Assert.Null(rig.Panel.LastGroupMoveRefusal);
        float offset = FindItem(rig.Panel, at.Actions[0]).StartTime - 1.5f;
        Assert.InRange(offset, 0.4f, 0.6f);
        Assert.Equal(1.0f + offset, FindItem(rig.Panel, b).StartTime, 3);
        Assert.Same(b, rig.Document.SelectedAction);
        Assert.Equal([at.Actions[0]], rig.Panel.ExtraSelectedActions);
        Assert.True(rig.Timeline.IsItemSelected(FindItem(rig.Panel, at.Actions[0]).Id));

        Undo();
        rig.Panel.Update();
        Assert.Equal(0.5f, at.Seconds);
        Assert.Same(b, rig.Parallel.Actions[1]);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    private static float RenderedTimeOf(DragRig rig, TimelineItem item)
    {
        var method = ViewportOf(rig.Timeline).GetType().GetMethod("GetRenderedItemTime", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return (float)method!.Invoke(ViewportOf(rig.Timeline), [item])!;
    }

    [Fact]
    public void WhileTwoSelectedActionsAreDragged_BothAreDrawnMovedByTheSameOffset_AndAnUnselectedOneStays()
    {
        var rig = OpenDragTree();
        SelectAAndB(rig);
        var a = FindItem(rig.Panel, rig.A);
        var bAction = rig.B;
        var b = FindItem(rig.Panel, rig.B);
        var c1 = FindItem(rig.Panel, rig.C1);

        // Press on a and move half a second to the right, without releasing.
        Point from = ScreenPoint(rig, a, 1.6f);
        Point to = ScreenPoint(rig, a, 2.1f);
        rig.Harness.AdvanceFrame(rig.Time += 16, from, MGUI.Shared.Input.Mouse.MouseButton.Left);
        for (int step = 1; step <= 8; step++)
        {
            rig.Harness.AdvanceFrame(rig.Time += 16, new Point(from.X + ((to.X - from.X) * step / 8), from.Y), MGUI.Shared.Input.Mouse.MouseButton.Left);
        }

        float offset = RenderedTimeOf(rig, a) - a.StartTime;
        Assert.InRange(offset, 0.4f, 0.6f);
        Assert.Equal(b.StartTime + offset, RenderedTimeOf(rig, b), 4);
        Assert.Equal(c1.StartTime, RenderedTimeOf(rig, c1));

        // The release moves both, as drawn.
        rig.Harness.AdvanceFrame(rig.Time += 16, to, null);
        rig.Harness.AdvanceFrame(rig.Time += 16, to);
        rig.Panel.Update();
        Assert.Null(rig.Panel.LastGroupMoveRefusal);
        Assert.Equal(1.0f + offset, FindItem(rig.Panel, bAction).StartTime, 3);
        Assert.Equal(FindItem(rig.Panel, bAction).StartTime, RenderedTimeOf(rig, FindItem(rig.Panel, bAction)));
    }

    [Fact]
    public void AGroupMoveWithAnActionThatCannotMove_IsRefusedByName_AndTheTreeAndTheHistoryAreUnchanged()
    {
        var rig = OpenDragTree();
        ClickAt(rig, FindItem(rig.Panel, rig.A), 1.6f);
        var c2 = rig.C2;
        CtrlClick(rig, c2, 2.5f);
        Assert.Equal([rig.A], rig.Panel.ExtraSelectedActions);

        Drag(rig, FindItem(rig.Panel, rig.A), 1.6f, 2.1f);

        Assert.StartsWith($"'{CutsceneActionSummary.Describe(c2)}' cannot be placed in time", rig.Panel.LastGroupMoveRefusal, StringComparison.Ordinal);
        Assert.Equal(0.5f, rig.At.Seconds);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void Delete_RemovesEverySelectedAction_InOneEntry()
    {
        var rig = OpenDragTree();
        SelectAAndB(rig);
        var a = rig.A;
        var b = rig.B;
        Point mouse = ScreenPoint(rig, FindItem(rig.Panel, b), 1.2f);

        PressKey(rig, mouse, Keys.Delete);

        Assert.Null(rig.Panel.LastDeleteRefusal);
        Assert.False(CutsceneActionTree.Contains(rig.Root, a));
        Assert.False(CutsceneActionTree.Contains(rig.Root, b));
        Undo();
        Assert.True(CutsceneActionTree.Contains(rig.Root, a));
        Assert.True(CutsceneActionTree.Contains(rig.Root, b));
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void APressInTheTrackArea_GivesTheKeyboardFocusToTheTimeline()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);
        Assert.True(rig.Timeline.IsFocusable);
        Assert.NotSame(rig.Timeline, FocusedElement(rig));

        ClickAt(rig, a, 1.8f);

        Assert.Same(rig.Timeline, FocusedElement(rig));
    }

    [Fact]
    public void TheDeleteKey_RemovesTheSelectedAction_InOneEntryOfTheHistory()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);
        var removed = rig.A;
        Point mouse = ClickAt(rig, a, 1.8f);
        Assert.Same(removed, rig.Document.SelectedAction);
        Assert.False(EditorHistoryService.Current.CanUndo);

        PressKey(rig, mouse, Keys.Delete);

        Assert.DoesNotContain(removed, Flatten(rig.Session.Asset.RootAction!));
        Assert.Null(rig.Panel.LastDeleteRefusal);
        Assert.True(EditorHistoryService.Current.CanUndo);
        Undo();
        Assert.Contains(removed, Flatten(rig.Session.Asset.RootAction!));
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void TheDeleteKeyInAPlaySession_ChangesNothing_AndRecordsTheRefusal()
    {
        var rig = OpenDragTree();
        var a = FindItem(rig.Panel, rig.A);
        var kept = rig.A;
        Point mouse = ClickAt(rig, a, 1.8f);

        EditorHistoryService.Current.IsSuspended = true;
        PressKey(rig, mouse, Keys.Delete);
        EditorHistoryService.Current.IsSuspended = false;

        Assert.Contains(kept, Flatten(rig.Session.Asset.RootAction!));
        Assert.Contains("play session", rig.Panel.LastDeleteRefusal);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void TheArrows_AreRecordedAsFrameSteps_RefusedWithoutAPreview_AndTheTimelineKeepsTheFocus()
    {
        // A focusable element sits on each side: a navigation action that the timeline did not take would give it the focus.
        var rig = OpenDragTree(focusableNeighbours: true);
        var a = FindItem(rig.Panel, rig.A);
        Point mouse = ClickAt(rig, a, 1.8f);
        Assert.Same(rig.Timeline, FocusedElement(rig));
        Assert.Null(rig.Panel.LastKeyRequest);

        PressKey(rig, mouse, Keys.Right);

        var forward = rig.Panel.LastKeyRequest;
        Assert.NotNull(forward);
        Assert.Equal(CutsceneTimelineKeyAction.StepForward, forward!.Action);
        Assert.False(forward.Accepted);
        Assert.NotNull(forward.Refusal);
        Assert.Same(rig.Timeline, FocusedElement(rig));

        PressKey(rig, mouse, Keys.Left);

        var back = rig.Panel.LastKeyRequest;
        Assert.Equal(CutsceneTimelineKeyAction.StepBack, back!.Action);
        Assert.False(back.Accepted);
        Assert.Same(rig.Timeline, FocusedElement(rig));
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void AltAndTheRightArrow_MoveAPlacedClipByOneFrame_InOneEntryOfTheHistory_AndTheTimelineKeepsTheFocus()
    {
        var rig = OpenDragTree(focusableNeighbours: true);
        var a = FindItem(rig.Panel, rig.A);
        Point mouse = ClickAt(rig, a, 1.8f);
        Assert.Equal(0.5, rig.At.Seconds, 4);

        PressKey(rig, mouse, Keys.Right, Keys.LeftAlt);

        Assert.Equal(0.5 + (1d / 60d), rig.At.Seconds, 3);
        Assert.Same(rig.Timeline, FocusedElement(rig));
        var request = rig.Panel.LastKeyRequest;
        Assert.Equal(CutsceneTimelineKeyAction.NudgeForward, request!.Action);
        Assert.True(request.Accepted);
        Assert.Null(request.Refusal);
        Assert.True(EditorHistoryService.Current.CanUndo);
        Undo();
        Assert.Equal(0.5, rig.At.Seconds, 4);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void AltAndTheLeftArrow_MoveAPlacedClipBackByOneFrame()
    {
        var rig = OpenDragTree(focusableNeighbours: true);
        var a = FindItem(rig.Panel, rig.A);
        Point mouse = ClickAt(rig, a, 1.8f);

        PressKey(rig, mouse, Keys.Left, Keys.LeftAlt);

        Assert.Equal(0.5 - (1d / 60d), rig.At.Seconds, 3);
        Assert.Same(rig.Timeline, FocusedElement(rig));
        Assert.Equal(CutsceneTimelineKeyAction.NudgeBack, rig.Panel.LastKeyRequest!.Action);
    }

    [Theory]
    [InlineData(nameof(Keys.Space), nameof(CutsceneTimelineKeyAction.PlayPause))]
    [InlineData(nameof(Keys.Home), nameof(CutsceneTimelineKeyAction.GoToStart))]
    [InlineData(nameof(Keys.End), nameof(CutsceneTimelineKeyAction.GoToEnd))]
    public void TheSpaceBar_Home_AndEnd_AreRecordedWithTheirTarget_AndTheTimelineKeepsTheFocus(string keyName, string expectedName)
    {
        var expected = Enum.Parse<CutsceneTimelineKeyAction>(expectedName);
        var rig = OpenDragTree(focusableNeighbours: true);
        var a = FindItem(rig.Panel, rig.A);
        Point mouse = ClickAt(rig, a, 1.8f);

        PressKey(rig, mouse, Enum.Parse<Keys>(keyName));

        var request = rig.Panel.LastKeyRequest;
        Assert.NotNull(request);
        Assert.Equal(expected, request!.Action);
        // No document of these tests has a preview: the request is refused, and the key is taken all the same.
        Assert.False(request.Accepted);
        Assert.NotNull(request.Refusal);
        switch (expected)
        {
            case CutsceneTimelineKeyAction.PlayPause:
                Assert.Null(request.TargetSeconds);
                break;
            case CutsceneTimelineKeyAction.GoToStart:
                Assert.Equal(0d, request.TargetSeconds!.Value, 6);
                break;
            default:
                Assert.Equal(rig.Panel.Layout.DurationSeconds, request.TargetSeconds!.Value, 6);
                Assert.True(request.TargetSeconds.Value > 0d);
                break;
        }

        Assert.Same(rig.Timeline, FocusedElement(rig));
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void AltAndAnArrow_OnAClipThatIsAtItsLowestInstant_ChangeNothing_AndKeepARefusal()
    {
        var rig = OpenDragTree();
        // b is a direct child of the Parallel and not yet wrapped: its start is the start of the Parallel, the lowest instant.
        var b = rig.B;
        var item = FindItem(rig.Panel, b);
        Assert.Equal(1f, InfoOf(item).LowestInstantSeconds, 4);
        Assert.Equal(1f, item.StartTime, 4);
        int actions = CutsceneActionTree.CountActions(rig.Session.Asset.RootAction!);
        rig.Timeline.SetSelectedItemId(item.Id, true);

        Assert.True(rig.Panel.HandleTimelineKey(Keys.Left, altDown: true));

        var request = rig.Panel.LastKeyRequest;
        Assert.Equal(CutsceneTimelineKeyAction.NudgeBack, request!.Action);
        Assert.False(request.Accepted);
        Assert.NotNull(request.Refusal);
        Assert.Same(b, rig.Parallel.Actions[1]);
        Assert.Equal(actions, CutsceneActionTree.CountActions(rig.Session.Asset.RootAction!));
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void AltAndAnArrow_OnAnActionThatCannotBePlaced_ChangeNothing()
    {
        var rig = OpenDragTree();
        // The first Wait of the root sequence is neither the first child of an At nor a child of a Parallel: no drag moves it.
        var item = FindItem(rig.Panel, rig.Root.Actions[0]);
        Assert.False(InfoOf(item).CanDrag);
        int actions = CutsceneActionTree.CountActions(rig.Session.Asset.RootAction!);
        rig.Timeline.SetSelectedItemId(item.Id, true);

        Assert.True(rig.Panel.HandleTimelineKey(Keys.Right, altDown: true));

        Assert.False(rig.Panel.LastKeyRequest!.Accepted);
        Assert.NotNull(rig.Panel.LastKeyRequest.Refusal);
        Assert.Equal(actions, CutsceneActionTree.CountActions(rig.Session.Asset.RootAction!));
        Assert.False(EditorHistoryService.Current.CanUndo);
    }

    [Fact]
    public void AKeyOutsideTheList_IsNotTaken_AndRecordsNothing()
    {
        var rig = OpenDragTree();

        Assert.False(rig.Panel.HandleTimelineKey(Keys.A, altDown: false));
        Assert.False(rig.Panel.HandleTimelineKey(Keys.Up, altDown: true));

        Assert.Null(rig.Panel.LastKeyRequest);
    }

    [Fact]
    public void TheDiagnostics_WriteTheLastKeyRequestAndTheLastDeleteRefusal()
    {
        var rig = OpenDragTree();
        var text = new System.Text.StringBuilder();
        rig.Panel.AppendAutomationState(text);
        Assert.Contains("  - Last key request: <none>", text.ToString());
        Assert.Contains("  - Last delete: refusal: <none>", text.ToString());

        rig.Panel.HandleTimelineKey(Keys.Home, altDown: false);
        text.Clear();
        rig.Panel.AppendAutomationState(text);

        Assert.Contains("  - Last key request: GoToStart; target: 0.000 s; accepted: False; refusal: This document has no preview.", text.ToString());
    }

    [Fact]
    public void WithoutAPreview_ThePlayheadIsASnapTarget_AndTheDiagnosticsSayIt()
    {
        var rig = OpenDragTree();

        Assert.True(rig.Panel.IsPlayheadSnapTarget);

        var text = new System.Text.StringBuilder();
        rig.Panel.AppendAutomationState(text);
        Assert.Contains("  - Playhead is a snap target: True", text.ToString());
    }
}
