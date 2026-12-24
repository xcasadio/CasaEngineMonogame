using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The document of a <c>.vfx</c> visual effect (ADR-0351, plan T2.1): its Inspector shows the effect, its elements, the problems and
/// the settings of the preview; every edit is one entry of the snapshot history that undo and redo put back, and the effect is saved
/// through the asset writer. The project path and the editor history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectAssetInspectorPanelTests : IDisposable
{
    private const string HistoryId = "visual-effect-panel-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.VisualEffect, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-vfx-panel-" + Guid.NewGuid().ToString("N"));

    public VisualEffectAssetInspectorPanelTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private (VisualEffectAssetInspectorPanel Panel, MGElement Content) Open(bool duplicate = false, MGWindow? window = null)
    {
        if (window == null)
        {
            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            window = new MGWindow(desktop, 0, 0, 640, 900);
            desktop.Windows.Add(window);
        }

        var effect = new VisualEffectAsset { Name = "impact", DurationSeconds = 1.0 };
        var mesh = new VisualEffectMeshElement { Name = "flash", ModelAssetId = Guid.NewGuid(), Anchor = new EffectAnchorData { Position = Vector3.Zero } };
        var track = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        track.AddNumberKey(0.0, 1f);
        track.AddNumberKey(0.5, 0f);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, track));
        effect.Elements.Add(mesh);
        if (duplicate)
        {
            effect.Elements.Add(new VisualEffectMeshElement { Name = mesh.Name, ModelAssetId = mesh.ModelAssetId });
        }

        var panel = new VisualEffectAssetInspectorPanel(window, null, null);
        panel.SetHistoryContextId(HistoryId);
        MGElement content = panel.CreateInspectorContent();
        panel.LoadAsset(effect, Path.Combine(_projectDirectory, "impact.vfx"));
        return (panel, content);
    }

    [Fact]
    public void Hierarchy_Reveals_The_Selected_Homonym_And_Follows_Its_Identity_Through_History()
    {
        var (panel, content) = Open(duplicate: true);
        using var document = panel;
        var hierarchy = new EffectHierarchyPanel(content.SelfOrParentWindow, "No elements.");
        hierarchy.SetSelection(panel.Selection);
        var second = hierarchy.Tree.Items[1];
        Guid secondId = panel.Selection.GetId("elements/element1");
        Assert.NotEqual(Guid.Empty, secondId);
        Assert.True(panel.Inspector!.Tree.TryFind("elements/element1", out var group));
        panel.Inspector.SetExpanded(group, false);

        hierarchy.Tree.SelectItem(second);
        Assert.Equal(secondId, panel.Selection.SelectedId);
        Assert.True(panel.Inspector.IsExpanded(group));
        Assert.False(panel.IsModified);
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());

        Assert.True(panel.MoveElement(1, -1));
        Assert.Same(hierarchy.Tree.Items[0], hierarchy.Tree.SelectedItem);
        Assert.Equal(secondId, panel.Selection.SelectedId);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Same(hierarchy.Tree.Items[1], hierarchy.Tree.SelectedItem);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Same(hierarchy.Tree.Items[0], hierarchy.Tree.SelectedItem);
        Assert.True(panel.RemoveElement(0));
        Assert.Null(hierarchy.Tree.SelectedItem);
        Assert.Equal(Guid.Empty, panel.Selection.SelectedId);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Null(hierarchy.Tree.SelectedItem);
    }

    [Fact]
    public void Key_Selection_Follows_Reordering_And_Falls_Back_To_The_Track_On_Removal()
    {
        var (panel, _) = Open();
        using var document = panel;
        const string track = "elements/element0/tracks/track_opacity";
        Guid key = panel.Selection.GetId(track + "/key0");
        Assert.NotEqual(Guid.Empty, key);
        Assert.True(panel.Selection.Select(key));

        Assert.True(panel.SetKeyTime(0, VisualEffectProperty.Opacity, 0, 0.75));
        Assert.Equal(key, panel.Selection.GetId(track + "/key1"));
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(key, panel.Selection.GetId(track + "/key0"));
        Assert.Equal(key, panel.Selection.SelectedId);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(key, panel.Selection.GetId(track + "/key1"));
        Assert.True(panel.RemoveKey(0, VisualEffectProperty.Opacity, 1));
        Assert.Equal(panel.Selection.GetId(track), panel.Selection.SelectedId);
    }

    [Fact]
    public void Effect_Timeline_Insertion_Preserves_The_Identity_Of_The_Following_Key()
    {
        var (document, _) = Open();
        using var loaded = document;
        Guid first = document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 0);
        Guid following = document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 1);
        EditorHistoryService.Current.SetActiveContext(Context);

        Assert.True(document.AddTimelineKey(0, VisualEffectProperty.Opacity, 0.25));
        Guid inserted = document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 1);
        Assert.NotEqual(following, inserted);
        Assert.Equal(inserted, document.Selection.SelectedId);
        Assert.Equal(first, document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 0));
        Assert.Equal(following, document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 2));
        Assert.Equal(new[] { 0d, 0.25d, 0.5d },
            document.Asset!.Elements[0].FindTrack(VisualEffectProperty.Opacity)!.Keys.Select(key => key.Time));

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(following, document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 1));
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(inserted, document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 1));
        Assert.Equal(following, document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 2));
    }

    [Fact]
    public void Effect_Timeline_Projects_Absolute_Seconds_And_Shares_Selection_Across_Views_And_Tabs()
    {
        var (document, content) = Open(duplicate: true);
        using var first = document;
        var (second, _) = Open();
        using var secondDocument = second;
        Assert.True(document.ResizeTimelineLifetime(0, 0.125, 0.375));
        var hierarchy = new EffectHierarchyPanel(content.SelfOrParentWindow, "No elements.");
        hierarchy.SetSelection(document.Selection);
        var panel = new VisualEffectTimelinePanel(content.SelfOrParentWindow);
        panel.SetDocument(document);
        var timeline = panel.Timeline;
        var model = timeline.Model!;
        var bar = model.Items[0];
        Assert.Equal(TimelineTimeUnit.Seconds, model.TimeUnit);
        Assert.Equal((0.125f, 0.25f), (bar.StartTime, bar.Duration));
        Assert.Contains("exclusive", bar.ToolTipText);
        var trackId = document.GetTimelineTrackId(0, VisualEffectProperty.Opacity);
        Assert.Equal(new[] { 0f, 0.5f }, model.Items.Where(item => item.TrackId == trackId).Select(item => item.StartTime));

        Guid key = document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 1);
        timeline.SetSelectedItemId(key, notify: true);
        Assert.Equal(key, document.Selection.SelectedId);
        Assert.Same(hierarchy.Tree.Items[0], hierarchy.Tree.SelectedItem);
        Assert.True(document.Inspector!.Tree.TryFind("elements/element0/tracks/track_opacity/key1", out var group));
        Assert.True(document.Inspector.IsExpanded(group));

        hierarchy.Tree.SelectItem(hierarchy.Tree.Items[1]);
        Assert.True(timeline.IsItemSelected(document.Selection.Entries[1].Id));
        panel.SetDocument(second);
        Assert.Null(timeline.FindItem(key));
        Assert.Null(timeline.ViewState.SelectedItemId);
        panel.SetDocument(document);
        Assert.True(timeline.IsItemSelected(document.Selection.Entries[1].Id));
    }

    [Fact]
    public void System_Overview_Projects_Only_Effect_Elements_And_Preserves_Their_Stack_Identities()
    {
        var (panel, _) = Open(duplicate: true);
        using var document = panel;
        var effect = panel.Asset!;
        var particle = new AssetInfo { Name = "Sparks", FileName = "Particles/Sparks.particle", AssetType = "particle" };
        var particleId = particle.Id;
        effect.Elements.Add(new VisualEffectParticlesElement { Name = "flash", ParticleAssetId = particleId });
        effect.Elements.Add(new VisualEffectBoundMeshesElement { Name = "flash" });
        panel.LoadAsset(effect, Path.Combine(_projectDirectory, "impact.vfx"));
        panel.CreateWorkspaceContent();
        var graph = panel.SystemOverview!;
        var nodes = graph.Nodes;

        Assert.Equal(4, nodes.Count);
        Assert.NotEqual(nodes[0].Id, nodes[1].Id);
        Assert.Equal(new[] { "Anchor", "Resources", "Tracks" }, nodes[1].Rows.Select(row => row.Label));
        Assert.StartsWith("Missing .particle", nodes[2].Rows[1].Label);
        Assert.Equal(new[] { "Binding", "Tracks" }, nodes[3].Rows.Select(row => row.Label));

        try
        {
            EditorAssetCatalogService.Add(particle);
            Assert.Equal("Sparks.particle", graph.Nodes[2].Rows[1].Label);
            Assert.Equal(4, graph.Nodes.Count);
            Guid anchorId = graph.Nodes[1].Rows[0].Id;
            Assert.True(panel.Selection.Select(anchorId));
            Assert.True(panel.MoveElement(1, -1));
            Assert.Equal(anchorId, graph.Nodes[0].Rows[0].Id);
            EditorHistoryService.Current.SetActiveContext(Context);
            Assert.True(EditorHistoryService.Current.Undo());
            Assert.Equal(anchorId, graph.Nodes[1].Rows[0].Id);
            Assert.Equal(anchorId, panel.Selection.SelectedId);
            Assert.False(panel.IsModified);
        }
        finally
        {
            EditorAssetCatalogService.TryRemoveEntry(particleId, out _);
        }
    }

    [Fact]
    public void System_Overview_Honors_Pointer_Clipping_And_Keeps_View_And_Selection_Per_Tab()
    {
        var harness = ContentBrowserViewTestHarness.Create(640, 480);
        var (panel, _) = Open(duplicate: true, window: harness.Window);
        using var document = panel;
        var workspace = panel.CreateWorkspaceContent();
        harness.Window.SetContent(workspace);
        harness.AdvanceFrame(16);
        harness.AdvanceFrame(32);
        var graph = panel.SystemOverview!;
        Guid target = graph.Nodes[1].Rows[0].Id;
        Point anchorRow = FindGraphPoint(graph, target);
        Point anchorScreen = graph.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, anchorRow);
        harness.Click(48, anchorScreen);
        Assert.Equal(target, panel.Selection.SelectedId);
        Assert.Same(graph, harness.Desktop.FocusedKeyboardHandler);

        var hierarchy = new EffectHierarchyPanel(harness.Window, "No elements.");
        hierarchy.SetSelection(panel.Selection);
        Assert.Same(hierarchy.Tree.Items[1], hierarchy.Tree.SelectedItem);
        var timeline = new VisualEffectTimelinePanel(harness.Window);
        timeline.SetDocument(panel);
        Guid key = panel.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 1);
        timeline.Timeline.SetSelectedItemId(key, notify: true);
        Assert.True(panel.Selection.IsSelectedOrAncestor(graph.Nodes[0].Rows[2].Id));
        Assert.False(panel.Selection.IsSelectedOrAncestor(target));

        harness.AdvanceFrame(80, anchorScreen, scrollWheelValue: 120);
        Assert.Equal(target, graph.HitTest(anchorRow));
        var outside = new Point(graph.ActualLayoutBounds.Right + 24, anchorRow.Y);
        var outsideScreen = graph.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, outside);
        harness.AdvanceFrame(96, anchorScreen, MouseButton.Middle, scrollWheelValue: 120);
        harness.AdvanceFrame(112, anchorScreen + new Point(14, 0), MouseButton.Middle, scrollWheelValue: 120);
        harness.AdvanceFrame(128, outsideScreen, MouseButton.Middle, scrollWheelValue: 120);
        harness.AdvanceFrame(144, outsideScreen, scrollWheelValue: 120);
        Assert.Equal(Guid.Empty, graph.HitTest(outside));
        Assert.NotEqual(target, graph.HitTest(anchorRow));
        Assert.Equal(key, panel.Selection.SelectedId);

        var (second, _) = Open(duplicate: true, window: harness.Window);
        using var secondDocument = second;
        harness.Window.SetContent(second.CreateWorkspaceContent());
        harness.AdvanceFrame(160, scrollWheelValue: 120);
        var secondGraph = second.SystemOverview!;
        Assert.Equal(secondGraph.Nodes[1].Rows[0].Id, secondGraph.HitTest(anchorRow));
        Assert.Equal(Guid.Empty, second.Selection.SelectedId);
        harness.Window.SetContent(workspace);
        harness.AdvanceFrame(176, scrollWheelValue: 120);
        Assert.NotEqual(target, graph.HitTest(anchorRow));

        Point background = graph.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, graph.ActualLayoutBounds.Location + new Point(2, 2));
        harness.Click(192, background);
        harness.AdvanceFrame(224, background, pressedKeys: [Keys.F], scrollWheelValue: 120);
        Assert.Equal(target, graph.HitTest(anchorRow));
        Assert.False(panel.IsModified);
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());
        timeline.SetDocument(null);
        hierarchy.SetSelection(null);
    }

    [Fact]
    public void Selecting_The_Overview_Root_Clears_The_Effect_Timeline_Selection()
    {
        var (document, content) = Open();
        using var panel = document;
        var timeline = new VisualEffectTimelinePanel(content.SelfOrParentWindow);
        timeline.SetDocument(panel);
        Guid key = panel.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 1);
        timeline.Timeline.SetSelectedItemId(key, notify: true);
        Assert.True(timeline.Timeline.IsItemSelected(key));
        Assert.NotNull(timeline.Timeline.ViewState.SelectedTrackId);

        Assert.True(panel.Selection.Select(panel.Selection.GetId("effect")));

        Assert.False(timeline.Timeline.IsItemSelected(key));
        Assert.Null(timeline.Timeline.ViewState.SelectedTrackId);
        timeline.SetDocument(null);
    }

    [Fact]
    public void Inspector_Group_Press_Selects_The_Stack_Row_Without_Overriding_Collapse()
    {
        var harness = ContentBrowserViewTestHarness.Create(640, 900, surfaceHeight: 900);
        var (panel, content) = Open(window: harness.Window);
        using var document = panel;
        harness.Window.SetContent(content);
        harness.AdvanceFrame(16);
        harness.AdvanceFrame(32);
        var inspector = panel.Inspector!;
        Assert.True(inspector.Tree.TryFind("elements/element0/anchor", out var anchor));
        int index = inspector.VisibleNodes.ToList().IndexOf(anchor);
        var rows = Assert.IsAssignableFrom<MGStackPanel>(inspector.ScrollViewer.Content);
        var row = rows.Children[index];
        Point screen = row.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, row.LayoutBounds.Center);
        harness.Click(48, screen);

        Assert.Equal(panel.Selection.GetId(anchor.Id), panel.Selection.SelectedId);
        Assert.False(inspector.IsExpanded(anchor));
        Assert.False(panel.IsModified);
    }

    private static Point FindGraphPoint(SystemOverviewCanvas graph, Guid id)
    {
        Rectangle bounds = graph.ActualLayoutBounds;
        for (int y = bounds.Top + 2; y < bounds.Bottom; y += 3)
        {
            for (int x = bounds.Left + 2; x < bounds.Right; x += 3)
            {
                var point = new Point(x, y);
                if (graph.HitTest(point) == id)
                {
                    return point + new Point(4, 4);
                }
            }
        }

        throw new InvalidOperationException($"Expected a visible graph target for {id}.");
    }

    [Fact]
    public void Effect_Timeline_Adds_At_The_Effect_End_And_Rejects_Conflicts_Without_Touching_History()
    {
        var (document, content) = Open();
        using var loaded = document;
        var panel = new VisualEffectTimelinePanel(content.SelfOrParentWindow);
        panel.SetDocument(document);
        Guid trackId = document.GetTimelineTrackId(0, VisualEffectProperty.Opacity);
        Guid firstKey = document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 0);
        Guid lastKey = document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 1);
        string before = VisualEffectAssetEditing.Capture(document.Asset!);
        EditorHistoryService.Current.SetActiveContext(Context);

        panel.InsertKey(trackId, 0f);
        Assert.Contains("already", panel.Message);
        panel.InsertKey(trackId, 1.125f);
        Assert.Contains("duration", panel.Message);
        panel.Timeline.CommitDraggedItemTime(firstKey, 0.5f);
        Assert.Contains("already", panel.Message);
        panel.Timeline.CommitDraggedItemTime(lastKey, -0.125f);
        Assert.Contains("duration", panel.Message);
        Assert.False(EditorHistoryService.Current.Undo());
        Assert.Equal(before, VisualEffectAssetEditing.Capture(document.Asset!));

        panel.InsertKey(trackId, 1f);
        var added = document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 2);
        Assert.True(panel.Timeline.IsItemSelected(added));
        var value = InspectorAdoptionAssert.Property<float>(document.Inspector!, "elements/element0/tracks/track_opacity/key2/value");
        Assert.True(value.TrySetValue(0.75f));
        var track = document.Asset!.Elements[0].FindTrack(VisualEffectProperty.Opacity)!;
        Assert.Equal(new[] { (0d, 1f), (0.5d, 0f), (1d, 0.75f) }, track.Keys.Select(key => (key.Time, key.Value.X)));
        string edited = VisualEffectAssetEditing.Capture(document.Asset);
        Assert.True(panel.Timeline.TryDeleteSelectedItem());
        Assert.Equal(trackId, document.Selection.SelectedId);

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(edited, VisualEffectAssetEditing.Capture(document.Asset));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(before, VisualEffectAssetEditing.Capture(document.Asset));
        Assert.False(document.IsModified);
        document.FlushPendingRefresh();
        Assert.Equal("Effect is as saved", document.StatusMessage);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(edited, VisualEffectAssetEditing.Capture(document.Asset));
    }

    [Fact]
    public void Effect_Timeline_Ruler_Without_A_Preview_Leaves_The_Playhead_And_History_Unchanged()
    {
        var (document, content) = Open();
        using var loaded = document;
        var panel = new VisualEffectTimelinePanel(content.SelfOrParentWindow);
        panel.SetDocument(document);
        EditorHistoryService.Current.SetActiveContext(Context);

        panel.Timeline.SetCurrentTimeSeconds(0.75f);
        panel.Timeline.NotifyTimeScrubbed(0.75f);

        Assert.Equal(0f, panel.Timeline.CurrentTimeSeconds);
        Assert.False(document.IsModified);
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void Effect_Timeline_Refuses_Crossed_Lifetime_Edges_And_Preserves_Implicit_End_On_Start_Edit()
    {
        var (document, content) = Open();
        using var loaded = document;
        var panel = new VisualEffectTimelinePanel(content.SelfOrParentWindow);
        panel.SetDocument(document);
        Guid barId = document.Selection.Entries[0].Id;
        EditorHistoryService.Current.SetActiveContext(Context);
        panel.Timeline.CommitDraggedItemResize(barId, 1f, 0f);
        Assert.Contains("before", panel.Message);
        panel.Timeline.CommitDraggedItemResize(barId, 0f, 1.125f);
        Assert.Contains("no later", panel.Message);
        Assert.False(EditorHistoryService.Current.Undo());
        panel.Timeline.CommitDraggedItemResize(barId, 0.25f, 0.75f);
        Assert.Equal(0.25, document.Asset!.Elements[0].StartSeconds);
        Assert.Null(document.Asset.Elements[0].EndSeconds);
        panel.Timeline.CommitDraggedItemResize(barId, 0.25f, 0.5f);
        Assert.Equal(0.75, document.Asset.Elements[0].EndSeconds);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Null(document.Asset.Elements[0].EndSeconds);
        Assert.Equal(0.25, document.Asset.Elements[0].StartSeconds);
    }

    [Fact]
    public void Effect_Timeline_Drag_Escape_Leaves_History_Empty_And_A_Commit_Undoes_In_One_Step()
    {
        var harness = ContentBrowserViewTestHarness.Create(600, 240);
        var (document, _) = Open(window: harness.Window);
        using var loaded = document;
        var panel = new VisualEffectTimelinePanel(harness.Window);
        harness.Window.SetContent(panel.CreateContent());
        panel.SetDocument(document);
        var timeline = panel.Timeline;
        timeline.PixelsPerSecond = 128;
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);

        var viewportField = typeof(TimelineControl).GetField("_viewport", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var viewport = (MGElement)viewportField!.GetValue(timeline)!;
        Rectangle bounds = viewport.LayoutBounds;
        Guid keyId = document.GetTimelineKeyId(0, VisualEffectProperty.Opacity, 1);
        var row = timeline.GetTrackBounds(bounds, 1);
        int left = bounds.Left + TimelineControlMetrics.TimeAreaPaddingLeft;
        Point from = viewport.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, new Point(left + 64, row.Center.Y));
        Point to = new(from.X + 32, from.Y);
        int now = 16;
        string original = VisualEffectAssetEditing.Capture(document.Asset!);
        EditorHistoryService.Current.SetActiveContext(Context);

        void Drag(bool cancel)
        {
            harness.AdvanceFrame(now += 16, from, MouseButton.Left);
            harness.AdvanceFrame(now += 16, new Point(from.X + 8, from.Y), MouseButton.Left);
            harness.AdvanceFrame(now += 16, to, MouseButton.Left);
            if (cancel)
            {
                harness.AdvanceFrame(now += 16, to, MouseButton.Left, [Keys.Escape]);
            }

            harness.AdvanceFrame(now += 16, to);
            harness.AdvanceFrame(now += 16, to);
        }

        Drag(cancel: true);
        Assert.Equal(keyId, document.Selection.SelectedId);
        Assert.Equal(original, VisualEffectAssetEditing.Capture(document.Asset!));
        Assert.False(EditorHistoryService.Current.Undo());
        Drag(cancel: false);
        Assert.Equal(0.75, document.Asset!.Elements[0].FindTrack(VisualEffectProperty.Opacity)!.Keys[1].Time);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(original, VisualEffectAssetEditing.Capture(document.Asset));
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void The_Inspector_Shows_The_Effect_The_Elements_The_Problems_And_The_Preview()
    {
        var (panel, content) = Open();

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(content);
        Assert.Same(panel.Inspector, inspector);
        Assert.Equal(new[] { "effect", "elements", "problems", "preview" }, InspectorAdoptionAssert.CategoryIds(inspector));
        Assert.Equal("impact", InspectorAdoptionAssert.Property<string>(inspector, "effect/name").GetValue());
        Assert.Equal(1.0, InspectorAdoptionAssert.Property<double>(inspector, "effect/duration").GetValue());
        Assert.Equal("flash", InspectorAdoptionAssert.Property<string>(inspector, "elements/element0/name").GetValue());
        Assert.Equal(1f, InspectorAdoptionAssert.Property<float>(inspector, "elements/element0/tracks/track_opacity/key0/value").GetValue());
        Assert.Equal(0.5, InspectorAdoptionAssert.Property<double>(inspector, "elements/element0/tracks/track_opacity/key1/time").GetValue());
        Assert.Equal(VisualEffectPreviewPlaybackDefaults.Cadence, InspectorAdoptionAssert.Property<int>(inspector, "preview/cadence").GetValue());
        Assert.True(InspectorAdoptionAssert.HasNode(inspector, "problems/state"));
        Assert.False(InspectorAdoptionAssert.HasNode(inspector, "problems/problem0"));
        Assert.False(panel.IsModified);
    }

    [Fact]
    public void The_Preview_Clip_Rows_Are_Preview_Settings_And_Not_Document_Edits()
    {
        var (panel, _) = Open();
        MGInspector inspector = panel.Inspector!;
        var clip = InspectorAdoptionAssert.Property<CutsceneChoice>(inspector, "preview/clip");
        var speed = InspectorAdoptionAssert.Property<float>(inspector, "preview/clip_speed");
        var loop = InspectorAdoptionAssert.Property<bool>(inspector, "preview/clip_loop");

        // Without a stand-in, the list offers only "(none)", the default.
        Assert.Equal(new[] { "(none)" }, ((ICutsceneChoiceSource)clip).Choices.Select(choice => choice.Label));
        Assert.Equal("(none)", clip.GetValue().Label);
        Assert.False(clip.CanResetToDefault);
        Assert.Equal(1f, speed.GetValue());
        Assert.False(loop.GetValue());

        Assert.False(speed.TrySetValue(0f));
        Assert.False(speed.TrySetValue(-1f));
        Assert.False(speed.TrySetValue(float.NaN));
        Assert.True(speed.TrySetValue(3f));
        Assert.True(loop.TrySetValue(true));
        Assert.Equal(3f, speed.GetValue());
        Assert.True(loop.GetValue());

        Assert.False(panel.IsModified);
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());
        Assert.Equal(3f, speed.GetValue());
    }

    [Fact]
    public void The_Preview_Clip_Keeps_A_Clip_The_Stand_In_Does_Not_Have_Marked_Missing()
    {
        string? stored = "Run";
        var property = new VisualEffectAssetInspectorPanel.PreviewClipProperty(["Walk", "Idle"], () => stored, value => stored = value);

        Assert.Equal(new[] { "(none)", "Walk", "Idle" }, property.Choices.Select(choice => choice.Label));
        Assert.Equal(new CutsceneChoice("Run (missing)", "Run"), property.GetValue());
        Assert.Same(property.GetValue().Label, property.GetValue().Label);
        Assert.True(property.TrySetValue(property.GetValue()));
        Assert.Equal("Run", stored);

        Assert.True(property.TrySetValue(property.Choices[1]));
        Assert.Equal("Walk", stored);
        Assert.Equal(property.Choices[1], property.GetValue());
        Assert.True(property.CanResetToDefault);
        property.ResetToDefault();
        Assert.Null(stored);
        Assert.Equal("(none)", property.GetValue().Label);
        Assert.True(property.TrySetValue(property.Choices[2]));
        Assert.True(property.TrySetValue(property.Choices[0]));
        Assert.Null(stored);
    }

    [Fact]
    public void An_Edit_Is_One_History_Entry_That_Undo_And_Redo_Put_Back()
    {
        var (panel, _) = Open();
        Assert.True(InspectorAdoptionAssert.Property<double>(panel.Inspector!, "effect/duration").TrySetValue(2.5));
        Assert.Equal(2.5, panel.Asset!.DurationSeconds);
        Assert.True(panel.IsModified);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(1.0, panel.Asset!.DurationSeconds);
        Assert.False(panel.IsModified);

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(2.5, panel.Asset!.DurationSeconds);
        Assert.True(panel.IsModified);
    }

    [Fact]
    public void Adding_An_Element_Is_One_Entry_And_Shows_At_The_Next_Frame()
    {
        var (panel, _) = Open();

        Assert.True(panel.AddElement(VisualEffectElementType.Particles));
        Assert.Equal(2, panel.Asset!.Elements.Count);
        panel.FlushPendingRefresh();
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, "elements/element1/name"));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Single(panel.Asset!.Elements);
        panel.FlushPendingRefresh();
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, "elements/element1/name"));
    }

    [Fact]
    public void A_Refused_Edit_Leaves_The_Effect_And_Writes_The_Reason()
    {
        var (panel, _) = Open();

        Assert.False(panel.RemoveKey(0, VisualEffectProperty.Opacity, 5));
        Assert.False(panel.SetKeyTime(0, VisualEffectProperty.Opacity, 0, 0.5));

        Assert.Equal(2, panel.Asset!.Elements[0].FindTrack(VisualEffectProperty.Opacity)!.KeyCount);
        Assert.Equal(0.0, panel.Asset!.Elements[0].FindTrack(VisualEffectProperty.Opacity)!.Keys[0].Time);
        Assert.NotEmpty(panel.StatusMessage);
    }

    [Fact]
    public void Renaming_A_Parameter_To_A_Name_Another_Parameter_Has_Is_Refused()
    {
        var (panel, _) = Open();
        Assert.True(panel.AddParameter());
        Assert.True(panel.AddParameter());
        panel.FlushPendingRefresh();
        string first = panel.Asset!.Parameters[0].Name;
        string second = panel.Asset!.Parameters[1].Name;

        Assert.False(panel.RenameParameter(1, first));
        Assert.Equal(second, panel.Asset!.Parameters[1].Name);
        Assert.NotEmpty(panel.StatusMessage);

        Assert.True(panel.RenameParameter(1, "power"));
        Assert.Equal(["power"], panel.Asset!.Parameters.Skip(1).Select(parameter => parameter.Name));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(second, panel.Asset!.Parameters[1].Name);
        Assert.Equal(2, panel.Asset!.Parameters.Count);
    }

    [Fact]
    public void A_Key_Edit_Writes_Through_The_History()
    {
        var (panel, _) = Open();

        Assert.True(InspectorAdoptionAssert.Property<float>(panel.Inspector!, "elements/element0/tracks/track_opacity/key0/value").TrySetValue(0.5f));
        Assert.Equal(0.5f, panel.Asset!.Elements[0].FindTrack(VisualEffectProperty.Opacity)!.Keys[0].Value.X);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(1f, panel.Asset!.Elements[0].FindTrack(VisualEffectProperty.Opacity)!.Keys[0].Value.X);
    }

    [Fact]
    public void A_Problem_Is_Listed_And_The_Effect_Is_Saved_Anyway()
    {
        var (panel, _) = Open();
        panel.Asset!.Elements[0].Tracks.Clear();
        Assert.True(panel.AddElement(VisualEffectElementType.Mesh));
        panel.FlushPendingRefresh();

        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, "problems/state"));
        Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
        Assert.False(panel.IsModified);
        Assert.True(File.Exists(Path.Combine(_projectDirectory, "impact.vfx")));
    }

    [Fact]
    public void Child_Paths_Are_Saved_And_Survive_Neighboring_Edits()
    {
        var (panel, _) = Open();
        const string anchor = "elements/element0/anchor";
        const string bound = "elements/element1/binding";
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{anchor}/child_path"));
        Assert.True(InspectorAdoptionAssert.Property<VisualEffectAnchorSource>(panel.Inspector!, $"{anchor}/source").TrySetValue(VisualEffectAnchorSource.Target));
        Assert.True(panel.AddElement(VisualEffectElementType.BoundMeshes));
        panel.FlushPendingRefresh();

        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{anchor}/child_path").TrySetValue("Rig/Lamp"));
        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{bound}/child_path").TrySetValue("Rig/Body"));
        Assert.True(InspectorAdoptionAssert.Property<bool>(panel.Inspector!, $"{anchor}/follow").TrySetValue(false));
        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{bound}/filter").TrySetValue("Cloth"));
        VisualEffectAsset loaded = SaveAndRead(panel);
        Assert.Equal("Rig/Lamp", Assert.IsType<VisualEffectMeshElement>(loaded.Elements[0]).Anchor!.ChildPath);
        Assert.Equal("Rig/Body", Assert.IsType<VisualEffectBoundMeshesElement>(loaded.Elements[1]).ChildPath);

        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{anchor}/child_path").TrySetValue(string.Empty));
        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{bound}/child_path").TrySetValue(string.Empty));
        loaded = SaveAndRead(panel);
        Assert.Null(Assert.IsType<VisualEffectMeshElement>(loaded.Elements[0]).Anchor!.ChildPath);
        Assert.Null(Assert.IsType<VisualEffectBoundMeshesElement>(loaded.Elements[1]).ChildPath);
        Assert.DoesNotContain("\"child_path\"", File.ReadAllText(Path.Combine(_projectDirectory, "impact.vfx")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Changing_To_A_Fixed_Or_Multiple_Anchor_Clears_The_Child_Path_In_The_Same_Edit(bool multiple)
    {
        var (panel, _) = Open();
        const string anchor = "elements/element0/anchor";
        Assert.True(InspectorAdoptionAssert.Property<VisualEffectAnchorSource>(panel.Inspector!, $"{anchor}/source").TrySetValue(VisualEffectAnchorSource.Target));
        panel.FlushPendingRefresh();
        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{anchor}/child_path").TrySetValue("Rig/Lamp"));

        VisualEffectAnchorSource source = multiple ? VisualEffectAnchorSource.Targets : VisualEffectAnchorSource.Position;
        Assert.True(InspectorAdoptionAssert.Property<VisualEffectAnchorSource>(panel.Inspector!, $"{anchor}/source").TrySetValue(source));
        panel.FlushPendingRefresh();
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{anchor}/child_path"));
        Assert.Null(Assert.IsType<VisualEffectMeshElement>(SaveAndRead(panel).Elements[0]).Anchor!.ChildPath);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        panel.FlushPendingRefresh();
        Assert.Equal("Rig/Lamp", InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{anchor}/child_path").GetValue());
    }

    private VisualEffectAsset SaveAndRead(VisualEffectAssetInspectorPanel panel)
    {
        Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(Path.Combine(_projectDirectory, "impact.vfx"), out VisualEffectAsset? loaded, out string loadError), loadError);
        return Assert.IsType<VisualEffectAsset>(loaded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Both_Anchor_Stacks_Edit_Pose_Offset_Space_And_Projection_Through_History(bool particles)
    {
        var (panel, _) = Open();
        using var document = panel;
        int index = particles ? 1 : 0;
        if (particles)
        {
            Assert.True(panel.AddElement(VisualEffectElementType.Particles));
            panel.FlushPendingRefresh();
        }

        const float height = 1.25f;
        string path = $"elements/element{index}/anchor";
        Assert.True(Property<VisualEffectAnchorSource>("source").TrySetValue(VisualEffectAnchorSource.Target));
        panel.FlushPendingRefresh();
        Assert.True(Property<string>("bone").TrySetValue("Hand"));
        var stack = EditorHistoryService.Current;
        stack.SetActiveContext(Context);

        Edit("inherit_bone_rotation", true);
        Edit("offset_in_bone_space", true);
        Assert.False(Property<float>("ground_height").IsEnabled);
        Edit("project_to_height", true);
        Edit("ground_height", height);

        var loaded = SaveAndRead(panel);
        EffectAnchorData? anchor = loaded.Elements[index] switch
        {
            VisualEffectMeshElement mesh => mesh.Anchor,
            VisualEffectParticlesElement effect => effect.Anchor,
            _ => null,
        };
        Assert.NotNull(anchor);
        Assert.True(anchor.InheritBoneRotation);
        Assert.True(anchor.OffsetInBoneSpace);
        Assert.Equal(height, anchor.GroundHeight);

        Edit("project_to_height", false);
        Assert.False(Property<float>("ground_height").IsEnabled);
        var noProjection = SaveAndRead(panel).Elements[index];
        Assert.Null(noProjection is VisualEffectMeshElement noProjectionMesh
            ? noProjectionMesh.Anchor!.GroundHeight
            : Assert.IsType<VisualEffectParticlesElement>(noProjection).Anchor!.GroundHeight);

        panel.CreateWorkspaceContent();
        var anchorRow = Assert.Single(panel.SystemOverview!.Nodes[index].Rows, row => row.Label == "Anchor");
        Assert.Equal(panel.Selection.GetId(path), anchorRow.Id);
        Assert.True(panel.Inspector!.Tree.TryFind(path, out var group));
        panel.Inspector.SetExpanded(group, false);
        Assert.True(panel.Selection.Select(anchorRow.Id));
        Assert.True(panel.Inspector.IsExpanded(group));

        IInspectorProperty<T> Property<T>(string field) => InspectorAdoptionAssert.Property<T>(panel.Inspector!, $"{path}/{field}");
        void Edit<T>(string field, T value)
        {
            T previous = Property<T>(field).GetValue();
            Assert.True(Property<T>(field).TrySetValue(value));
            Assert.Equal(value, Property<T>(field).GetValue());
            Assert.True(stack.Undo());
            panel.FlushPendingRefresh();
            Assert.Equal(previous, Property<T>(field).GetValue());
            Assert.True(stack.Redo());
            panel.FlushPendingRefresh();
            Assert.Equal(value, Property<T>(field).GetValue());
        }
    }

    [Fact]
    public void OnlyParticleElementsEditTheVelocityFrameIndependentlyAndKeepItThroughHistoryAndSave()
    {
        var (panel, _) = Open();
        using var document = panel;
        const string path = "elements/element1/velocity_frame";
        Assert.True(panel.AddElement(VisualEffectElementType.Particles));
        panel.FlushPendingRefresh();
        Assert.False(panel.Inspector!.Tree.TryFind("elements/element0/velocity_frame", out _));
        Assert.True(panel.Inspector.Tree.TryFind(path, out _));
        Assert.False(panel.Inspector.Tree.TryFind($"{path}/follow", out _));

        var stack = EditorHistoryService.Current;
        stack.SetActiveContext(Context);
        Assert.True(Edit("separate", true));
        panel.FlushPendingRefresh();
        Assert.True(Edit("target", "$aim"));
        Assert.True(Edit("child_path", "Rig/Soldier"));
        Assert.True(Edit("bone", "Chest"));
        Assert.True(Edit("follow", false));
        Assert.False(Particle().VelocityFrame!.Follow);
        Assert.Null(Particle().Anchor);
        Assert.True(stack.Undo());
        panel.FlushPendingRefresh();
        Assert.True(Particle().VelocityFrame!.Follow);
        Assert.True(stack.Redo());
        panel.FlushPendingRefresh();

        var loaded = Assert.IsType<VisualEffectParticlesElement>(SaveAndRead(panel).Elements[1]);
        Assert.Null(loaded.Anchor);
        Assert.Equal("$aim", loaded.VelocityFrame!.Target);
        Assert.Equal("Rig/Soldier", loaded.VelocityFrame.ChildPath);
        Assert.Equal("Chest", loaded.VelocityFrame.Bone);
        Assert.False(loaded.VelocityFrame.Follow);

        panel.CreateWorkspaceContent();
        var row = Assert.Single(panel.SystemOverview!.Nodes[1].Rows, row => row.Label == "Initial Velocity Frame");
        Assert.Equal(panel.Selection.GetId(path), row.Id);
        Assert.True(Edit("separate", false));
        panel.FlushPendingRefresh();
        Assert.Null(Particle().VelocityFrame);
        Assert.False(panel.Inspector!.Tree.TryFind($"{path}/follow", out _));

        bool Edit<T>(string field, T value) => InspectorAdoptionAssert.Property<T>(panel.Inspector!, $"{path}/{field}").TrySetValue(value);
        VisualEffectParticlesElement Particle() => Assert.IsType<VisualEffectParticlesElement>(panel.Asset!.Elements[1]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BonePoseSampleEditsResetAndRestoreTheBindingInOneHistoryEntry(bool particles)
    {
        var (panel, _) = Open();
        using var document = panel;
        int index = particles ? 1 : 0;
        if (particles)
        {
            Assert.True(panel.AddElement(VisualEffectElementType.Particles));
            panel.FlushPendingRefresh();
        }

        string path = $"elements/element{index}/anchor";
        string file = Path.Combine(_projectDirectory, "impact.vfx");
        Assert.True(Property<VisualEffectAnchorSource>("source").TrySetValue(VisualEffectAnchorSource.Target));
        panel.FlushPendingRefresh();
        Assert.False(HasSampleRow());
        Assert.True(Property<string>("bone").TrySetValue("Hand"));
        panel.FlushPendingRefresh();
        Assert.True(HasSampleRow());
        Assert.True(Property<EffectBonePoseSample>("bone_pose_sample").TrySetValue(EffectBonePoseSample.StepStart));

        var history = EditorHistoryService.Current;
        history.SetActiveContext(Context);
        Assert.True(history.Undo());
        panel.FlushPendingRefresh();
        Assert.Equal(EffectBonePoseSample.CurrentLogicalPose, Property<EffectBonePoseSample>("bone_pose_sample").GetValue());
        Assert.True(history.Redo());
        panel.FlushPendingRefresh();
        Assert.Equal(EffectBonePoseSample.StepStart, SavedSample());
        Assert.Equal(4, JObject.Parse(File.ReadAllText(file)).Value<int>("version"));

        Property<EffectBonePoseSample>("bone_pose_sample").ResetToDefault();
        Assert.Equal(EffectBonePoseSample.CurrentLogicalPose, SavedSample());
        Assert.Equal(1, JObject.Parse(File.ReadAllText(file)).Value<int>("version"));
        Assert.DoesNotContain("\"bone_pose_sample\"", File.ReadAllText(file));
        Assert.True(history.Undo());
        panel.FlushPendingRefresh();
        Assert.Equal(EffectBonePoseSample.StepStart, Property<EffectBonePoseSample>("bone_pose_sample").GetValue());

        if (particles)
        {
            Assert.True(Property<VisualEffectAnchorSource>("source").TrySetValue(VisualEffectAnchorSource.Position));
        }
        else
        {
            Assert.True(Property<string>("bone").TrySetValue(string.Empty));
        }

        panel.FlushPendingRefresh();
        Assert.False(HasSampleRow());
        Assert.Equal(EffectBonePoseSample.CurrentLogicalPose, SavedSample());
        Assert.True(history.Undo());
        panel.FlushPendingRefresh();
        Assert.Equal("Hand", Property<string>("bone").GetValue());
        Assert.Equal(EffectBonePoseSample.StepStart, Property<EffectBonePoseSample>("bone_pose_sample").GetValue());

        bool HasSampleRow() => InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{path}/bone_pose_sample");
        IInspectorProperty<T> Property<T>(string field) => InspectorAdoptionAssert.Property<T>(panel.Inspector!, $"{path}/{field}");
        EffectBonePoseSample SavedSample() => SaveAndRead(panel).Elements[index] switch
        {
            VisualEffectMeshElement mesh => mesh.Anchor!.BonePoseSample,
            VisualEffectParticlesElement element => element.Anchor!.BonePoseSample,
            _ => throw new InvalidOperationException("Expected an anchored element."),
        };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheAxesRow_ShowsWithAnAxesOption_EditsThroughHistory_AndRefusesWhatTheFormatRefuses(bool particles)
    {
        var (panel, _) = Open();
        using var document = panel;
        int index = particles ? 1 : 0;
        if (particles)
        {
            Assert.True(panel.AddElement(VisualEffectElementType.Particles));
            panel.FlushPendingRefresh();
        }

        string path = $"elements/element{index}/anchor";
        string file = Path.Combine(_projectDirectory, "impact.vfx");
        Assert.True(Property<VisualEffectAnchorSource>("source").TrySetValue(VisualEffectAnchorSource.Target));
        panel.FlushPendingRefresh();
        Assert.False(HasAxesRow());
        Assert.True(Property<bool>("inherit_bone_rotation").TrySetValue(true));
        panel.FlushPendingRefresh();
        Assert.True(HasAxesRow());

        // Without a bone the root already gives the axes: Root is refused with its reason, the effect is left as it was.
        Assert.False(Property<EffectAnchorAxes>("axes").TrySetValue(EffectAnchorAxes.Root));
        Assert.Contains("root needs a bone", panel.StatusMessage);
        Assert.Equal(EffectAnchorAxes.Bone, Property<EffectAnchorAxes>("axes").GetValue());

        Assert.True(Property<string>("bone").TrySetValue("Hand"));
        panel.FlushPendingRefresh();
        Assert.True(Property<EffectAnchorAxes>("axes").TrySetValue(EffectAnchorAxes.Root));
        var history = EditorHistoryService.Current;
        history.SetActiveContext(Context);
        Assert.True(history.Undo());
        panel.FlushPendingRefresh();
        Assert.Equal(EffectAnchorAxes.Bone, Property<EffectAnchorAxes>("axes").GetValue());
        Assert.True(history.Redo());
        panel.FlushPendingRefresh();
        Assert.Equal(EffectAnchorAxes.Root, SavedAxes());
        Assert.Equal(9, JObject.Parse(File.ReadAllText(file)).Value<int>("version"));

        // Clearing the bone leaves Root without a bone: one entry clears it and puts back the bone axes; undo restores both.
        Assert.True(Property<string>("bone").TrySetValue(string.Empty));
        panel.FlushPendingRefresh();
        Assert.Equal(EffectAnchorAxes.Bone, Property<EffectAnchorAxes>("axes").GetValue());
        Assert.True(history.Undo());
        panel.FlushPendingRefresh();
        Assert.Equal("Hand", Property<string>("bone").GetValue());
        Assert.Equal(EffectAnchorAxes.Root, Property<EffectAnchorAxes>("axes").GetValue());

        // Turning the last axes option off hides the row and puts back the bone axes.
        Assert.True(Property<bool>("inherit_bone_rotation").TrySetValue(false));
        panel.FlushPendingRefresh();
        Assert.False(HasAxesRow());
        Assert.Equal(EffectAnchorAxes.Bone, SavedAxes());
        Assert.Equal(1, JObject.Parse(File.ReadAllText(file)).Value<int>("version"));
        Assert.DoesNotContain("\"axes\"", File.ReadAllText(file));

        bool HasAxesRow() => InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{path}/axes");
        IInspectorProperty<T> Property<T>(string field) => InspectorAdoptionAssert.Property<T>(panel.Inspector!, $"{path}/{field}");
        EffectAnchorAxes SavedAxes() => SaveAndRead(panel).Elements[index] switch
        {
            VisualEffectMeshElement mesh => mesh.Anchor!.Axes,
            VisualEffectParticlesElement element => element.Anchor!.Axes,
            _ => throw new InvalidOperationException("Expected an anchored element."),
        };
    }

    [Fact]
    public void A_Saved_Effect_Reads_Back_And_Opens_As_A_Document()
    {
        var (panel, _) = Open();
        Assert.True(InspectorAdoptionAssert.Property<double>(panel.Inspector!, "effect/duration").TrySetValue(3.0));
        Assert.True(panel.TrySaveLoadedAsset(out string? error), error);

        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(Path.Combine(_projectDirectory, "impact.vfx"), out VisualEffectAsset? loaded, out string loadError), loadError);

        Assert.Equal(3.0, loaded!.DurationSeconds);
        Assert.Single(loaded.Elements);
        Assert.Equal(2, loaded.Elements[0].FindTrack(VisualEffectProperty.Opacity)!.KeyCount);
        Assert.False(VisualEffectAssetInspectorPanel.TryLoadAsset(Path.Combine(_projectDirectory, "missing.vfx"), out _, out _));
    }

    // ---- Bone lists of the anchors and velocity frames (ADR-0381) ----------------------------------------------------------------

    private const string JointAnchor = "elements/element0/anchor";
    private const string JointFrame = "elements/element0/velocity_frame";

    /// <summary>
    /// A particles element anchored on <c>$target</c>, bone "tip_socket", with a velocity frame on <c>$target</c>, bone "arm",
    /// opened as the document "joints.vfx".
    /// </summary>
    private VisualEffectAssetInspectorPanel OpenJoints(Action<EffectAnchorData>? anchor = null)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 900);
        desktop.Windows.Add(window);
        var effect = new VisualEffectAsset { Name = "joints", DurationSeconds = 1.0 };
        var particles = new VisualEffectParticlesElement
        {
            Name = "sparks",
            ParticleAssetId = Guid.NewGuid(),
            Anchor = new EffectAnchorData { Target = "$target", Bone = "tip_socket" },
            VelocityFrame = new EffectVelocityFrameData { Target = "$target", Bone = "arm" },
        };
        anchor?.Invoke(particles.Anchor);
        effect.Elements.Add(particles);
        var panel = new VisualEffectAssetInspectorPanel(window, null, null);
        panel.SetHistoryContextId(HistoryId);
        panel.CreateInspectorContent();
        panel.LoadAsset(effect, Path.Combine(_projectDirectory, "joints.vfx"));
        return panel;
    }

    private static CasaEngine.Framework.Scene.Entities.Entity RigStandIn(List<string> probes)
    {
        string probe = CasaEngine.Tests.Cutscenes.AttachPointJointTests.CreateAttachPointGltfProbe();
        probes.Add(probe);
        return new CasaEngine.Framework.Scene.Entities.Entity { Name = "Rig", RootComponent = CasaEngine.Tests.Cutscenes.AttachPointJointTests.CreateRig(probe) };
    }

    private static CasaEngine.Framework.Scene.Entities.Components.SkinnedMeshComponent ActorMesh(string secondJoint = "Hand")
        => new() { SkinnedMesh = CasaEngine.Tests.Cutscenes.PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(secondJoint) };

    private static List<string> JointLabels(IInspectorProperty<CutsceneChoice> property)
        => ((ICutsceneChoiceSource)property).Choices.Select(choice => choice.Label).ToList();

    private static void DeleteProbes(List<string> probes)
    {
        foreach (string probe in probes)
        {
            CasaEngine.Tests.Cutscenes.AttachPointJointTests.DeleteProbeDirectory(probe);
        }
    }

    [Fact]
    public void The_Anchor_Bone_Lists_The_Joints_Of_The_Stand_In_A_Point_Under_Its_Label()
    {
        var probes = new List<string>();
        try
        {
            using var panel = OpenJoints();
            Assert.Equal(string.Empty.GetType(), InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{JointAnchor}/bone").ValueType);

            panel.SetStandInForTests(RigStandIn(probes));
            panel.FlushPendingRefresh();
            var bone = InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointAnchor}/bone");

            Assert.Equal("(none)", JointLabels(bone)[0]);
            Assert.Contains("arm", JointLabels(bone));
            Assert.Equal(new CutsceneChoice("tip_socket (point)", "tip_socket"), bone.GetValue());
            Assert.Equal("arm", InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointFrame}/bone").GetValue().Label);

            Assert.True(bone.TrySetValue(((ICutsceneChoiceSource)bone).Choices.Single(choice => choice.Label == "arm")));
            Assert.Equal("arm", ((VisualEffectParticlesElement)panel.Asset!.Elements[0]).Anchor!.Bone);
            Assert.True(panel.IsModified);
            EditorHistoryService.Current.SetActiveContext(Context);
            Assert.True(EditorHistoryService.Current.Undo());
            Assert.Equal("tip_socket", ((VisualEffectParticlesElement)panel.Asset!.Elements[0]).Anchor!.Bone);

            panel.FlushPendingRefresh();
            bone = InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointAnchor}/bone");
            Assert.True(bone.TrySetValue(((ICutsceneChoiceSource)bone).Choices[0]));
            Assert.Null(((VisualEffectParticlesElement)panel.Asset!.Elements[0]).Anchor!.Bone);
        }
        finally
        {
            DeleteProbes(probes);
        }
    }

    [Fact]
    public void A_Bone_The_Stand_In_Lacks_Is_Kept_And_Marked_Missing()
    {
        using var panel = OpenJoints();
        panel.SetStandInForTests(new CasaEngine.Framework.Scene.Entities.Entity { Name = "Actor", RootComponent = ActorMesh() });
        panel.FlushPendingRefresh();

        var bone = InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointAnchor}/bone");

        Assert.Equal(new CutsceneChoice("tip_socket (missing)", "tip_socket"), bone.GetValue());
        Assert.True(bone.TrySetValue(bone.GetValue()));
        Assert.Equal("tip_socket", ((VisualEffectParticlesElement)panel.Asset!.Elements[0]).Anchor!.Bone);
        Assert.False(panel.IsModified);
    }

    [Fact]
    public void A_Named_Target_Targets_Or_No_Stand_In_Keep_The_Bone_A_Text()
    {
        using (var named = OpenJoints(anchor => anchor.Target = "Hero"))
        {
            named.SetStandInForTests(new CasaEngine.Framework.Scene.Entities.Entity { Name = "Hero", RootComponent = ActorMesh() });
            named.FlushPendingRefresh();
            Assert.Equal(typeof(string), InspectorAdoptionAssert.Property<string>(named.Inspector!, $"{JointAnchor}/bone").ValueType);
        }

        // Targets next to target is invalid, and a bone is never valid under targets (D9): the stored text stays shown.
        using (var targets = OpenJoints(anchor => anchor.Targets.Add("$target")))
        {
            targets.SetStandInForTests(new CasaEngine.Framework.Scene.Entities.Entity { Name = "Actor", RootComponent = ActorMesh() });
            targets.FlushPendingRefresh();
            Assert.Equal("tip_socket", InspectorAdoptionAssert.Property<string>(targets.Inspector!, $"{JointAnchor}/bone").GetValue());
        }

        using var none = OpenJoints();
        none.SetStandInForTests(null);
        none.FlushPendingRefresh();
        Assert.Equal("tip_socket", InspectorAdoptionAssert.Property<string>(none.Inspector!, $"{JointAnchor}/bone").GetValue());
    }

    [Fact]
    public void The_Child_Path_Of_The_Anchor_Rebuilds_The_List_On_The_Child()
    {
        using var panel = OpenJoints();
        var standIn = new CasaEngine.Framework.Scene.Entities.Entity { Name = "Body", RootComponent = ActorMesh() };
        standIn.AddChild(new CasaEngine.Framework.Scene.Entities.Entity { Name = "Weapon", RootComponent = ActorMesh("Blade") });
        panel.SetStandInForTests(standIn);
        panel.FlushPendingRefresh();
        Assert.Contains("Hand", JointLabels(InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointAnchor}/bone")));

        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{JointAnchor}/child_path").TrySetValue("Weapon"));
        panel.FlushPendingRefresh();

        List<string> labels = JointLabels(InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointAnchor}/bone"));
        Assert.Contains("Blade", labels);
        Assert.DoesNotContain("Hand", labels);
    }

    [Fact]
    public void The_Target_And_The_Child_Path_Of_The_Velocity_Frame_Rebuild_Its_List()
    {
        using var panel = OpenJoints();
        var standIn = new CasaEngine.Framework.Scene.Entities.Entity { Name = "Body", RootComponent = ActorMesh() };
        standIn.AddChild(new CasaEngine.Framework.Scene.Entities.Entity { Name = "Weapon", RootComponent = ActorMesh("Blade") });
        panel.SetStandInForTests(standIn);
        panel.FlushPendingRefresh();
        Assert.Equal("arm (missing)", InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointFrame}/bone").GetValue().Label);

        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{JointFrame}/child_path").TrySetValue("Weapon"));
        panel.FlushPendingRefresh();
        Assert.Contains("Blade", JointLabels(InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointFrame}/bone")));

        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{JointFrame}/target").TrySetValue("Hero"));
        panel.FlushPendingRefresh();
        Assert.Equal("arm", InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{JointFrame}/bone").GetValue());
    }

    [Fact]
    public void Another_Stand_In_Gives_Its_Own_Joints()
    {
        var probes = new List<string>();
        try
        {
            using var panel = OpenJoints();
            panel.SetStandInForTests(new CasaEngine.Framework.Scene.Entities.Entity { Name = "Actor", RootComponent = ActorMesh() });
            panel.FlushPendingRefresh();
            Assert.Equal("tip_socket (missing)", InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointAnchor}/bone").GetValue().Label);

            panel.SetStandInForTests(RigStandIn(probes));
            panel.FlushPendingRefresh();
            Assert.Equal("tip_socket (point)", InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointAnchor}/bone").GetValue().Label);
        }
        finally
        {
            DeleteProbes(probes);
        }
    }

    // ---- The joints the selection cites (T3.2) ----

    private static EditorJointHighlight Highlight(CasaEngine.Framework.Scene.Entities.Entity standIn, string joint)
    {
        var mesh = Assert.IsType<CasaEngine.Framework.Scene.Entities.Components.SkinnedMeshComponent>(standIn.RootComponent);
        Assert.True(mesh.CurrentModelPose.Skeleton.TryGetJointIndex(joint, out int index));
        return new EditorJointHighlight(mesh, index);
    }

    [Fact]
    public void Selecting_An_Element_Highlights_The_Joints_Of_Its_Anchor_And_Velocity_Frame_On_The_Stand_In()
    {
        var probes = new List<string>();
        try
        {
            using var panel = OpenJoints();
            var standIn = RigStandIn(probes);
            panel.SetStandInForTests(standIn);
            panel.FlushPendingRefresh();
            Assert.Empty(panel.HighlightedJoints);

            Assert.True(panel.Selection.Select(panel.Selection.GetId("elements/element0")));
            panel.FlushPendingRefresh();
            Assert.Equal([Highlight(standIn, "tip_socket"), Highlight(standIn, "arm")], panel.HighlightedJoints);

            // A row of the element keeps it selected.
            Assert.True(panel.Selection.Select(panel.Selection.GetId("elements/element0/anchor")));
            panel.FlushPendingRefresh();
            Assert.Equal(2, panel.HighlightedJoints.Count);

            Assert.True(panel.Selection.Select(panel.Selection.GetId("effect")));
            panel.FlushPendingRefresh();
            Assert.Empty(panel.HighlightedJoints);
        }
        finally
        {
            DeleteProbes(probes);
        }
    }

    [Fact]
    public void The_Highlight_Follows_The_Bone_And_The_Stand_In_And_Never_Keeps_The_Old_One()
    {
        var probes = new List<string>();
        try
        {
            using var panel = OpenJoints();
            var first = RigStandIn(probes);
            panel.SetStandInForTests(first);
            Assert.True(panel.Selection.Select(panel.Selection.GetId("elements/element0")));
            panel.FlushPendingRefresh();

            var bone = InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointAnchor}/bone");
            Assert.True(bone.TrySetValue(((ICutsceneChoiceSource)bone).Choices.Single(choice => choice.Label == "root")));
            panel.FlushPendingRefresh();
            Assert.Equal([Highlight(first, "root"), Highlight(first, "arm")], panel.HighlightedJoints);

            var second = RigStandIn(probes);
            panel.SetStandInForTests(second);
            panel.FlushPendingRefresh();
            Assert.Equal([Highlight(second, "root"), Highlight(second, "arm")], panel.HighlightedJoints);
            Assert.DoesNotContain(panel.HighlightedJoints, joint => ReferenceEquals(joint.Mesh, first.RootComponent));

            // A stand-in that lacks the joints, and no stand-in, highlight nothing.
            panel.SetStandInForTests(new CasaEngine.Framework.Scene.Entities.Entity { Name = "Actor", RootComponent = ActorMesh() });
            panel.FlushPendingRefresh();
            Assert.Empty(panel.HighlightedJoints);
            panel.SetStandInForTests(null);
            panel.FlushPendingRefresh();
            Assert.Empty(panel.HighlightedJoints);
        }
        finally
        {
            DeleteProbes(probes);
        }
    }

    [Fact]
    public void An_Anchor_Under_Targets_Or_On_A_Named_Entity_Cites_No_Joint()
    {
        var probes = new List<string>();
        try
        {
            using var panel = OpenJoints(anchor => anchor.Targets.Add("$other"));
            var standIn = RigStandIn(probes);
            panel.SetStandInForTests(standIn);
            Assert.True(panel.Selection.Select(panel.Selection.GetId("elements/element0")));
            panel.FlushPendingRefresh();
            Assert.Equal([Highlight(standIn, "arm")], panel.HighlightedJoints);

            using var named = OpenJoints(anchor => anchor.Target = "Rig");
            named.SetStandInForTests(standIn);
            Assert.True(named.Selection.Select(named.Selection.GetId("elements/element0")));
            named.FlushPendingRefresh();
            Assert.Equal([Highlight(standIn, "arm")], named.HighlightedJoints);
        }
        finally
        {
            DeleteProbes(probes);
        }
    }

    [Fact]
    public void Choosing_The_Bone_Already_Written_In_A_Sample_Effect_Saves_The_Same_Bytes()
    {
        string sample = Path.Combine(CasaEngine.Tests.Scene.LegacyCameraEntityDataTests.FindRepositoryRoot(), "Projects", "SkinnedAnimationSample", "Effects", "HandSparkPreview.vfx");
        string path = Path.Combine(_projectDirectory, "joints.vfx");
        File.Copy(sample, path);
        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(path, out VisualEffectAsset? effect, out string error), error);
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 900);
        desktop.Windows.Add(window);
        using var panel = new VisualEffectAssetInspectorPanel(window, null, null);
        panel.SetHistoryContextId(HistoryId);
        panel.CreateInspectorContent();
        panel.LoadAsset(effect!, path);
        Assert.True(panel.TrySaveLoadedAsset(out string? saveError), saveError);
        byte[] saved = File.ReadAllBytes(path);

        // The stand-in of the sample: the soldier under Rig/Soldier, with the left hand the anchor cites.
        var standIn = new CasaEngine.Framework.Scene.Entities.Entity { Name = "Actor" };
        var rig = new CasaEngine.Framework.Scene.Entities.Entity { Name = "Rig" };
        rig.AddChild(new CasaEngine.Framework.Scene.Entities.Entity { Name = "Soldier", RootComponent = ActorMesh("mixamorig:LeftHand") });
        standIn.AddChild(rig);
        panel.SetStandInForTests(standIn);
        panel.FlushPendingRefresh();
        var bone = InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointAnchor}/bone");
        Assert.Equal("mixamorig:LeftHand", bone.GetValue().Label);

        Assert.True(bone.TrySetValue(((ICutsceneChoiceSource)bone).Choices.Single(choice => choice.Value == "mixamorig:LeftHand")));
        Assert.False(panel.IsModified);
        Assert.True(panel.TrySaveLoadedAsset(out saveError), saveError);

        Assert.Equal(saved, File.ReadAllBytes(path));
    }

    private static class VisualEffectPreviewPlaybackDefaults
    {
        public const int Cadence = CasaEngine.EditorServices.Effects.VisualEffectPreviewPlayback.DefaultStepsPerSecond;
    }

    // ---- Group tint (ADR-0436) ----------------------------------------------------------------------------------

    [Fact]
    public void A_Group_Tint_Is_Added_Named_And_Undone_And_Its_Preview_Floor_Is_Never_Saved()
    {
        const string node = "elements/element1";
        var (panel, _) = Open();
        Assert.True(panel.AddElement(VisualEffectElementType.GroupTint));
        panel.FlushPendingRefresh();
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{node}/tracks/track_tint_color/key0"));

        IInspectorProperty<string> group = InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{node}/binding/group");
        Assert.Equal("scenery", group.GetValue());
        Assert.True(group.TrySetValue(" walls "));
        Assert.Equal("walls", TintOf().Group);
        string saved = VisualEffectAssetEditing.Capture(panel.Asset!);

        Assert.False(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{node}/binding/group").TrySetValue(string.Empty));
        Assert.Equal(saved, VisualEffectAssetEditing.Capture(panel.Asset!));

        IInspectorProperty<bool> floor = InspectorAdoptionAssert.Property<bool>(panel.Inspector!, "preview/group_floor");
        Assert.True(floor.GetValue());
        Assert.True(floor.TrySetValue(false));
        Assert.Equal(saved, VisualEffectAssetEditing.Capture(panel.Asset!));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal("scenery", TintOf().Group);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Single(panel.Asset!.Elements);

        VisualEffectGroupTintElement TintOf() => Assert.IsType<VisualEffectGroupTintElement>(panel.Asset!.Elements[1]);
    }

    // ---- Screen veil (ADR-0434) ---------------------------------------------------------------------------------

    [Fact]
    public void A_Screen_Veil_Is_Added_Set_And_Undone()
    {
        const string node = "elements/element1";
        var (panel, _) = Open();
        Assert.True(panel.AddElement(VisualEffectElementType.ScreenVeil));
        panel.FlushPendingRefresh();
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{node}/tracks/track_color/key0"));
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{node}/tracks/track_opacity/key0"));
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{node}/appearance/order"));
        string added = VisualEffectAssetEditing.Capture(panel.Asset!);

        Assert.True(InspectorAdoptionAssert.Property<SpriteBlendMode>(panel.Inspector!, $"{node}/appearance/blend").TrySetValue(SpriteBlendMode.Additive));
        Assert.True(InspectorAdoptionAssert.Property<ScreenEffectLayer>(panel.Inspector!, $"{node}/appearance/layer").TrySetValue(ScreenEffectLayer.AboveUI));
        Assert.True(InspectorAdoptionAssert.Property<bool>(panel.Inspector!, $"{node}/appearance/hasorder").TrySetValue(true));
        panel.FlushPendingRefresh();
        IInspectorProperty<int> order = InspectorAdoptionAssert.Property<int>(panel.Inspector!, $"{node}/appearance/order");
        Assert.Equal(100, order.GetValue());
        Assert.True(order.TrySetValue(300));
        VisualEffectScreenVeilElement veil = VeilOf();
        Assert.Equal((SpriteBlendMode.Additive, ScreenEffectLayer.AboveUI, 300), (veil.Blend, veil.Layer, veil.SortOrder));

        // A blend the format does not have is refused and changes nothing.
        string saved = VisualEffectAssetEditing.Capture(panel.Asset!);
        Assert.False(InspectorAdoptionAssert.Property<SpriteBlendMode>(panel.Inspector!, $"{node}/appearance/blend").TrySetValue(SpriteBlendMode.Opaque));
        Assert.Equal(saved, VisualEffectAssetEditing.Capture(panel.Asset!));

        EditorHistoryService.Current.SetActiveContext(Context);
        for (int edit = 0; edit < 4; edit++)
        {
            Assert.True(EditorHistoryService.Current.Undo());
        }

        Assert.Equal(added, VisualEffectAssetEditing.Capture(panel.Asset!));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Single(panel.Asset!.Elements);

        VisualEffectScreenVeilElement VeilOf() => Assert.IsType<VisualEffectScreenVeilElement>(panel.Asset!.Elements[1]);
    }

    // ---- Trail (ADR-0380) ---------------------------------------------------------------------------------------

    private const string TrailNode = "elements/element1";

    private VisualEffectAssetInspectorPanel OpenWithTrail()
    {
        var (panel, _) = Open();
        Assert.True(panel.AddElement(VisualEffectElementType.Trail));
        panel.FlushPendingRefresh();
        return panel;
    }

    private static VisualEffectTrailElement TrailOf(VisualEffectAssetInspectorPanel panel)
        => Assert.IsType<VisualEffectTrailElement>(panel.Asset!.Elements[1]);

    [Fact]
    public void A_Trail_Is_Added_With_Its_Binding_Ribbon_Appearance_And_Tracks()
    {
        VisualEffectAssetInspectorPanel panel = OpenWithTrail();

        foreach (string row in new[]
        {
            "binding/target", "binding/child_path", "binding/bone", "ribbon/base", "ribbon/tip", "ribbon/lifetime", "ribbon/max_samples",
            "appearance/texture", "appearance/uv_rect", "appearance/texture_mode", "appearance/blend", "appearance/age_gradient",
            "tracks/addtrack",
        })
        {
            Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{TrailNode}/{row}"), row);
        }

        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{TrailNode}/binding/bone_pose_sample"));
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{TrailNode}/appearance/age_start"));
        Assert.Equal("$actor", InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{TrailNode}/binding/target").GetValue());
    }

    [Fact]
    public void A_Row_Of_Each_Category_Of_A_Trail_Edits_Through_The_History()
    {
        VisualEffectAssetInspectorPanel panel = OpenWithTrail();

        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{TrailNode}/binding/bone").TrySetValue("Hand"));
        Assert.True(InspectorAdoptionAssert.Property<double>(panel.Inspector!, $"{TrailNode}/ribbon/lifetime").TrySetValue(0.25));
        Assert.True(InspectorAdoptionAssert.Property<VisualEffectTrailTextureMode>(panel.Inspector!, $"{TrailNode}/appearance/texture_mode")
            .TrySetValue(VisualEffectTrailTextureMode.RepeatPerSegment));
        Assert.True(InspectorAdoptionAssert.Property<bool>(panel.Inspector!, $"{TrailNode}/appearance/age_gradient").TrySetValue(true));
        panel.FlushPendingRefresh();

        VisualEffectTrailElement trail = TrailOf(panel);
        Assert.Equal("Hand", trail.Anchor!.Bone);
        Assert.Equal(0.25, trail.SegmentLifetimeSeconds);
        Assert.Equal(VisualEffectTrailTextureMode.RepeatPerSegment, trail.TextureMode);
        Assert.Equal(Vector4.One, trail.AgeColorStart);
        Assert.Equal(new Vector4(1f, 1f, 1f, 0f), trail.AgeColorEnd);
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{TrailNode}/binding/bone_pose_sample"));
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{TrailNode}/appearance/age_start"));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(EditorHistoryService.Current.Undo());
        trail = TrailOf(panel);
        Assert.Null(trail.AgeColorStart);
        Assert.Equal(VisualEffectTrailTextureMode.Stretch, trail.TextureMode);
        Assert.Equal(0.1, trail.SegmentLifetimeSeconds);
        Assert.Equal("Hand", trail.Anchor!.Bone);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Null(TrailOf(panel).Anchor!.Bone);
    }

    [Fact]
    public void A_Trail_Value_The_Format_Refuses_Leaves_The_Effect_And_Writes_The_Reason()
    {
        VisualEffectAssetInspectorPanel panel = OpenWithTrail();
        string before = VisualEffectAssetEditing.Capture(panel.Asset!);

        Assert.False(InspectorAdoptionAssert.Property<Vector3>(panel.Inspector!, $"{TrailNode}/ribbon/tip").TrySetValue(Vector3.Zero));
        Assert.Contains("must differ from base", panel.StatusMessage);
        Assert.False(InspectorAdoptionAssert.Property<RiggedMaterialBlendMode>(panel.Inspector!, $"{TrailNode}/appearance/blend")
            .TrySetValue(RiggedMaterialBlendMode.Subtractive));
        Assert.Contains("alpha or additive", panel.StatusMessage);
        Assert.False(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{TrailNode}/binding/target").TrySetValue(string.Empty));

        Assert.Equal(before, VisualEffectAssetEditing.Capture(panel.Asset!));

        // The refused edits left no entry: the next undo removes the trail.
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Single(panel.Asset!.Elements);
    }

    [Fact]
    public void The_Tracks_Of_A_Trail_Offer_Only_The_Four_Properties_It_Allows()
    {
        VisualEffectAssetInspectorPanel panel = OpenWithTrail();

        Assert.Equal(
            [VisualEffectProperty.Color, VisualEffectProperty.Opacity, VisualEffectProperty.Blend, VisualEffectProperty.Visible],
            VisualEffectAssetEditing.GetAddableProperties(TrailOf(panel)).OrderBy(property => property));
        Assert.False(panel.AddTrack(1, VisualEffectProperty.Scale));
        Assert.False(panel.AddTrack(1, VisualEffectProperty.TintColor));
        Assert.True(panel.AddTrack(1, VisualEffectProperty.Opacity));
        panel.FlushPendingRefresh();
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{TrailNode}/tracks/track_opacity"));
    }

    [Fact]
    public void The_Trail_Bone_Lists_The_Joints_Of_The_Stand_In_And_Its_Joint_Is_Highlighted()
    {
        VisualEffectAssetInspectorPanel panel = OpenWithTrail();
        Assert.Equal(typeof(string), InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{TrailNode}/binding/bone").ValueType);

        var standIn = new CasaEngine.Framework.Scene.Entities.Entity { Name = "Actor", RootComponent = ActorMesh() };
        panel.SetStandInForTests(standIn);
        panel.FlushPendingRefresh();
        var bone = InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{TrailNode}/binding/bone");
        Assert.Equal("(none)", JointLabels(bone)[0]);
        Assert.Contains("Hand", JointLabels(bone));

        Assert.True(bone.TrySetValue(new CutsceneChoice("Hand", "Hand")));
        panel.FlushPendingRefresh();
        Assert.Equal("Hand", TrailOf(panel).Anchor!.Bone);
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{TrailNode}/binding/bone_pose_sample"));

        Assert.True(panel.Selection.Select(panel.Selection.GetId(TrailNode)));
        panel.FlushPendingRefresh();
        Assert.Equal([Highlight(standIn, "Hand")], panel.HighlightedJoints);

        // The list writes through the row of the trail: one history entry.
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Null(TrailOf(panel).Anchor!.Bone);
    }

    // ---- Mesh rotation track and mesh flipbook (ADR-0384) -------------------------------------------------------

    private const string MeshNode = "elements/element0";

    private static VisualEffectMeshElement MeshOf(VisualEffectAssetInspectorPanel panel)
        => Assert.IsType<VisualEffectMeshElement>(panel.Asset!.Elements[0]);

    private static IInspectorProperty<T> MeshRow<T>(VisualEffectAssetInspectorPanel panel, string row)
        => InspectorAdoptionAssert.Property<T>(panel.Inspector!, $"{MeshNode}/{row}");

    [Fact]
    public void A_Mesh_Animates_Its_Rotation_With_Vector_Keys_Through_The_History()
    {
        var (panel, _) = Open();
        Assert.Contains(VisualEffectProperty.Rotation, VisualEffectAssetEditing.GetAddableProperties(MeshOf(panel)));

        Assert.True(panel.AddTrack(0, VisualEffectProperty.Rotation));
        panel.FlushPendingRefresh();
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{MeshNode}/tracks/track_rotation"));
        Assert.Equal(Vector3.Zero, MeshRow<Vector3>(panel, "tracks/track_rotation/key0/value").GetValue());
        Assert.True(MeshRow<Vector3>(panel, "tracks/track_rotation/key0/value").TrySetValue(new Vector3(0f, 90f, 45f)));
        Assert.Equal(new Vector4(0f, 90f, 45f, 0f), MeshOf(panel).FindTrack(VisualEffectProperty.Rotation)!.Keys[0].Value);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(Vector4.Zero, MeshOf(panel).FindTrack(VisualEffectProperty.Rotation)!.Keys[0].Value);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Null(MeshOf(panel).FindTrack(VisualEffectProperty.Rotation));
    }

    [Fact]
    public void A_Key_Chooses_The_Curve_To_The_Next_One_Through_The_History()
    {
        var (panel, _) = Open();
        Assert.True(panel.AddTrack(0, VisualEffectProperty.Position));
        Assert.True(panel.AddKey(0, VisualEffectProperty.Position));
        panel.FlushPendingRefresh();
        EffectTrack Track() => MeshOf(panel).FindTrack(VisualEffectProperty.Position)!;

        // The last key opens no segment: it offers no curve.
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{MeshNode}/tracks/track_position/key1/curve"));
        IInspectorProperty<EffectKeyCurve> curve = MeshRow<EffectKeyCurve>(panel, "tracks/track_position/key0/curve");
        Assert.Equal(EffectKeyCurve.Track, curve.GetValue());
        Assert.False(curve.CanResetToDefault);
        Assert.True(curve.TrySetValue(EffectKeyCurve.Decelerate));
        Assert.Equal(EffectTrackInterpolation.Decelerate, Track().Keys[0].Interpolation);
        Assert.True(curve.CanResetToDefault);

        curve.ResetToDefault();
        Assert.Null(Track().Keys[0].Interpolation);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(EffectTrackInterpolation.Decelerate, Track().Keys[0].Interpolation);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Null(Track().Keys[0].Interpolation);
        Assert.Equal(2, Track().KeyCount);
    }

    [Fact]
    public void Every_Interpolation_Of_A_Track_Is_A_Curve_Of_The_Drop_Down()
    {
        foreach (EffectTrackInterpolation interpolation in Enum.GetValues<EffectTrackInterpolation>())
        {
            Assert.Equal(interpolation, EffectTrackRows.ToInterpolation(EffectTrackRows.ToChoice(interpolation)));
        }

        Assert.Null(EffectTrackRows.ToInterpolation(EffectTrackRows.ToChoice(null)));
        Assert.Equal(Enum.GetValues<EffectTrackInterpolation>().Length + 1, Enum.GetValues<EffectKeyCurve>().Length);
    }

    [Fact]
    public void A_Mesh_Places_Its_Pivot_With_A_Position_Track_In_The_Inspector_And_On_The_Timeline()
    {
        var (panel, _) = Open();
        using var document = panel;
        string file = Path.Combine(_projectDirectory, "impact.vfx");
        Assert.True(panel.AddTrack(0, VisualEffectProperty.Position));
        panel.FlushPendingRefresh();
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{MeshNode}/tracks/track_position"));
        Assert.Equal(Vector3.Zero, MeshRow<Vector3>(panel, "tracks/track_position/key0/value").GetValue());
        Assert.True(MeshRow<Vector3>(panel, "tracks/track_position/key0/value").TrySetValue(new Vector3(0f, 1f, 0f)));
        Assert.Equal(new Vector4(0f, 1f, 0f, 0f), MeshOf(panel).FindTrack(VisualEffectProperty.Position)!.Keys[0].Value);

        // The generic timeline shows the track and adds a key that holds the value of the track there.
        Assert.True(panel.AddTimelineKey(0, VisualEffectProperty.Position, 0.25));
        EffectTrack track = MeshOf(panel).FindTrack(VisualEffectProperty.Position)!;
        Assert.Equal(new[] { 0d, 0.25d }, track.Keys.Select(key => key.Time));
        Assert.Equal(new Vector4(0f, 1f, 0f, 0f), track.Keys[1].Value);
        Assert.NotEqual(Guid.Empty, panel.GetTimelineTrackId(0, VisualEffectProperty.Position));

        Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
        Assert.Equal(9, JObject.Parse(File.ReadAllText(file)).Value<int>("version"));

        var history = EditorHistoryService.Current;
        history.SetActiveContext(Context);
        Assert.True(history.Undo());
        Assert.Equal(1, MeshOf(panel).FindTrack(VisualEffectProperty.Position)!.KeyCount);
        Assert.True(history.Undo());
        Assert.Equal(Vector4.Zero, MeshOf(panel).FindTrack(VisualEffectProperty.Position)!.Keys[0].Value);
        Assert.True(history.Undo());
        Assert.Null(MeshOf(panel).FindTrack(VisualEffectProperty.Position));
        Assert.True(history.Redo());
        Assert.NotNull(MeshOf(panel).FindTrack(VisualEffectProperty.Position));
    }

    [Fact]
    public void A_Mesh_Animates_Its_Texture_Offset_And_Scale_In_The_Inspector_And_On_The_Timeline()
    {
        var (panel, _) = Open();
        using var document = panel;
        string file = Path.Combine(_projectDirectory, "impact.vfx");
        Assert.True(panel.AddTrack(0, VisualEffectProperty.UvScale));
        panel.FlushPendingRefresh();
        Assert.Equal(Vector2.One, MeshRow<Vector2>(panel, "tracks/track_uv_scale/key0/value").GetValue());
        Assert.True(MeshRow<Vector2>(panel, "tracks/track_uv_scale/key0/value").TrySetValue(new Vector2(1f / 12f, 0.5f)));
        Assert.Equal(new Vector4(0.083333f, 0.5f, 0f, 0f), MeshOf(panel).FindTrack(VisualEffectProperty.UvScale)!.Keys[0].Value);

        Assert.True(panel.AddTrack(0, VisualEffectProperty.UvOffset));
        panel.FlushPendingRefresh();
        Assert.Equal(Vector2.Zero, MeshRow<Vector2>(panel, "tracks/track_uv_offset/key0/value").GetValue());
        Assert.True(MeshRow<EffectTrackInterpolation>(panel, "tracks/track_uv_offset/interpolation").TrySetValue(EffectTrackInterpolation.Step));
        Assert.Equal(EffectTrackInterpolation.Step, MeshOf(panel).FindTrack(VisualEffectProperty.UvOffset)!.Interpolation);
        Assert.True(panel.AddTimelineKey(0, VisualEffectProperty.UvOffset, 0.25));
        Assert.Equal(new[] { 0d, 0.25d }, MeshOf(panel).FindTrack(VisualEffectProperty.UvOffset)!.Keys.Select(key => key.Time));
        Assert.NotEqual(Guid.Empty, panel.GetTimelineTrackId(0, VisualEffectProperty.UvOffset));

        Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
        Assert.Equal(13, JObject.Parse(File.ReadAllText(file)).Value<int>("version"));

        var history = EditorHistoryService.Current;
        history.SetActiveContext(Context);
        for (int undo = 0; undo < 3; undo++)
        {
            Assert.True(history.Undo());
        }

        Assert.Null(MeshOf(panel).FindTrack(VisualEffectProperty.UvOffset));
        Assert.True(history.Undo());
        Assert.Equal(new Vector4(1f, 1f, 0f, 0f), MeshOf(panel).FindTrack(VisualEffectProperty.UvScale)!.Keys[0].Value);
        Assert.True(history.Undo());
        Assert.Null(MeshOf(panel).FindTrack(VisualEffectProperty.UvScale));
        Assert.True(history.Redo());
        Assert.NotNull(MeshOf(panel).FindTrack(VisualEffectProperty.UvScale));
    }

    [Fact]
    public void A_Mesh_Flipbook_Is_Turned_On_Edited_And_Undone_Through_The_History()
    {
        var (panel, _) = Open();
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{MeshNode}/flipbook/columns"));

        Assert.True(MeshRow<bool>(panel, "flipbook/enabled").TrySetValue(true));
        panel.FlushPendingRefresh();
        Assert.Equal(VisualEffectAssetEditing.DefaultMeshFlipbookFramesPerSecond, MeshOf(panel).Flipbook!.FramesPerSecond);
        Assert.True(MeshRow<int>(panel, "flipbook/columns").TrySetValue(2));
        Assert.True(MeshRow<int>(panel, "flipbook/rows").TrySetValue(4));
        Assert.Equal(8, MeshRow<int>(panel, "flipbook/cells_per_page").GetValue());
        Assert.True(MeshRow<int>(panel, "flipbook/cells_per_page").TrySetValue(4));
        Assert.True(MeshRow<int>(panel, "flipbook/frames_per_page").TrySetValue(8));
        Assert.True(MeshRow<double>(panel, "flipbook/frames_per_second").TrySetValue(15.0));
        Assert.True(MeshRow<int>(panel, "flipbook/start_frame").TrySetValue(3));

        VisualEffectMeshFlipbook flipbook = MeshOf(panel).Flipbook!;
        Assert.Equal((2, 4, 4, 8, 15.0, 3), (flipbook.Columns, flipbook.Rows, flipbook.CellsPerPage, flipbook.FramesPerPage, flipbook.FramesPerSecond, flipbook.StartFrame));

        // All the cells of the atlas is the default page, which the file does not write.
        Assert.True(MeshRow<int>(panel, "flipbook/cells_per_page").TrySetValue(8));
        Assert.Null(MeshOf(panel).Flipbook!.CellsPerPage);

        EditorHistoryService.Current.SetActiveContext(Context);
        for (int entry = 0; entry < 7; entry++)
        {
            Assert.True(EditorHistoryService.Current.Undo());
        }

        Assert.Equal((1, 1, (int?)null), (MeshOf(panel).Flipbook!.Columns, MeshOf(panel).Flipbook!.Rows, MeshOf(panel).Flipbook!.CellsPerPage));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Null(MeshOf(panel).Flipbook);
    }

    [Fact]
    public void A_Mesh_Flipbook_Value_The_Format_Refuses_Leaves_The_Effect_And_Writes_The_Reason()
    {
        var (panel, _) = Open();
        Assert.True(MeshRow<bool>(panel, "flipbook/enabled").TrySetValue(true));
        panel.FlushPendingRefresh();
        Assert.True(MeshRow<int>(panel, "flipbook/columns").TrySetValue(4));
        string before = VisualEffectAssetEditing.Capture(panel.Asset!);

        Assert.False(MeshRow<int>(panel, "flipbook/cells_per_page").TrySetValue(3));
        Assert.Contains("does not divide columns", panel.StatusMessage);
        Assert.False(MeshRow<double>(panel, "flipbook/frames_per_second").TrySetValue(0.0));
        Assert.Contains("greater than zero", panel.StatusMessage);
        Assert.False(MeshRow<int>(panel, "flipbook/rows").TrySetValue(0));
        Assert.False(MeshRow<int>(panel, "flipbook/start_frame").TrySetValue(-1));
        Assert.Contains("zero or more", panel.StatusMessage);

        Assert.Equal(before, VisualEffectAssetEditing.Capture(panel.Asset!));

        // The refused edits left no entry: the next undo puts back one column.
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(1, MeshOf(panel).Flipbook!.Columns);
    }

    // ---- Bone walks and the bone source of an anchor (ADR-0385) ----

    private const string FirstWalk = "effect/bone_walks/walk0";

    [Fact]
    public void A_Bone_Walk_Is_Added_Edited_And_Undone_From_The_Effect_Rows()
    {
        using var panel = OpenJoints();
        Assert.True(panel.AddBoneWalk());
        panel.FlushPendingRefresh();

        Assert.Equal("walk1", InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{FirstWalk}/name").GetValue());
        Assert.Equal("$target", InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{FirstWalk}/target").GetValue());
        Assert.Equal(VisualEffectBoneWalkLaw.Walk, InspectorAdoptionAssert.Property<VisualEffectBoneWalkLaw>(panel.Inspector!, $"{FirstWalk}/law").GetValue());
        Assert.True(InspectorAdoptionAssert.Property<int>(panel.Inspector!, $"{FirstWalk}/step_max").TrySetValue(16));
        Assert.Equal(16, panel.Asset!.BoneWalks[0].StepMax);

        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{FirstWalk}/bones").TrySetValue("Root, Hand"));
        Assert.Equal(["Root", "Hand"], panel.Asset!.BoneWalks[0].Bones!);

        // Going uniform clears the fields of the walk law, which the format refuses with it.
        Assert.True(InspectorAdoptionAssert.Property<VisualEffectBoneWalkLaw>(panel.Inspector!, $"{FirstWalk}/law").TrySetValue(VisualEffectBoneWalkLaw.Uniform));
        VisualEffectBoneWalk walk = panel.Asset!.BoneWalks[0];
        Assert.Equal((VisualEffectBoneWalkLaw.Uniform, VisualEffectBoneWalk.DefaultStepMin, (int?)null, 0), (walk.Law, walk.StepMin, walk.StepMax, walk.Initial));
        Assert.Empty(panel.Asset!.Validate().Errors);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal((VisualEffectBoneWalkLaw.Walk, (int?)16), (panel.Asset!.BoneWalks[0].Law, panel.Asset!.BoneWalks[0].StepMax));

        Assert.True(panel.RemoveBoneWalk(0));
        Assert.Empty(panel.Asset!.BoneWalks);
    }

    [Fact]
    public void The_Bone_Source_Of_An_Anchor_Takes_A_Bone_Walk_And_Gives_The_Bone_Back_On_Undo()
    {
        using var panel = OpenJoints();
        var source = InspectorAdoptionAssert.Property<VisualEffectBoneSource>(panel.Inspector!, $"{JointAnchor}/bone_source");
        Assert.Equal(VisualEffectBoneSource.Bone, source.GetValue());

        // No walk to draw from: refused, the bone stays.
        source.TrySetValue(VisualEffectBoneSource.Walk);
        Assert.Equal("tip_socket", ((VisualEffectParticlesElement)panel.Asset!.Elements[0]).Anchor!.Bone);
        Assert.Contains("bone walk", panel.StatusMessage);

        Assert.True(panel.AddBoneWalk());
        panel.FlushPendingRefresh();
        InspectorAdoptionAssert.Property<VisualEffectBoneSource>(panel.Inspector!, $"{JointAnchor}/bone_source").TrySetValue(VisualEffectBoneSource.Walk);
        EffectAnchorData anchor = ((VisualEffectParticlesElement)panel.Asset!.Elements[0]).Anchor!;
        Assert.Equal(("walk1", (string?)null, "$target"), (anchor.BoneWalk, anchor.Bone, anchor.Target));
        Assert.Empty(panel.Asset!.Validate().Errors);

        panel.FlushPendingRefresh();
        var walk = InspectorAdoptionAssert.Property<CutsceneChoice>(panel.Inspector!, $"{JointAnchor}/bone_walk");
        Assert.Equal(new CutsceneChoice("walk1", "walk1"), walk.GetValue());
        Assert.Equal(["(none)", "walk1"], JointLabels(walk));
        Assert.Equal("(not drawn yet)", InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{JointAnchor}/drawn_bone").GetValue());

        // The walk is cited: removing it is refused, renaming it renames the citation.
        Assert.False(panel.RemoveBoneWalk(0));
        Assert.Single(panel.Asset!.BoneWalks);
        Assert.True(panel.RenameBoneWalk(0, "sparks"));
        Assert.Equal("sparks", anchor.BoneWalk);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(EditorHistoryService.Current.Undo());
        anchor = ((VisualEffectParticlesElement)panel.Asset!.Elements[0]).Anchor!;
        Assert.Equal(((string?)null, "tip_socket"), (anchor.BoneWalk, anchor.Bone));
    }

    [Fact]
    public void Selecting_An_Element_On_A_Bone_Walk_Highlights_The_Candidates_Of_The_Walk()
    {
        using var panel = OpenJoints();
        var standIn = new CasaEngine.Framework.Scene.Entities.Entity { Name = "Actor", RootComponent = ActorMesh() };
        Assert.True(panel.AddBoneWalk());
        panel.FlushPendingRefresh();
        InspectorAdoptionAssert.Property<VisualEffectBoneSource>(panel.Inspector!, $"{JointAnchor}/bone_source").TrySetValue(VisualEffectBoneSource.Walk);
        panel.SetStandInForTests(standIn);
        panel.FlushPendingRefresh();

        Assert.True(panel.Selection.Select(panel.Selection.GetId("elements/element0")));
        panel.FlushPendingRefresh();
        // The skin bones of the stand-in; the velocity frame cites "arm", which it lacks.
        Assert.Equal([Highlight(standIn, "Root"), Highlight(standIn, "Hand")], panel.HighlightedJoints);

        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector!, $"{FirstWalk}/bones").TrySetValue("Hand"));
        Assert.True(panel.Selection.Select(panel.Selection.GetId("elements/element0")));
        panel.FlushPendingRefresh();
        Assert.Equal([Highlight(standIn, "Hand")], panel.HighlightedJoints);
    }

    /// <summary>The preview highlights what the runtime can draw: not a joint of the skin declared an attach point (ADR-0395).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_Candidates_Of_A_Skin_Walk_Leave_Out_A_Declared_Attach_Point(bool declared)
    {
        string prop = CasaEngine.Tests.Animation.GltfAttachPointMarkTests.Prop;
        string probe = CasaEngine.Tests.Animation.GltfAttachPointMarkTests.CreateProbe(declared ? [(prop, true)] : []);
        try
        {
            using var panel = OpenJoints();
            var standIn = new CasaEngine.Framework.Scene.Entities.Entity { Name = "Rig", RootComponent = CasaEngine.Tests.Cutscenes.AttachPointJointTests.CreateRig(probe) };
            Assert.True(panel.AddBoneWalk());
            panel.FlushPendingRefresh();
            InspectorAdoptionAssert.Property<VisualEffectBoneSource>(panel.Inspector!, $"{JointAnchor}/bone_source").TrySetValue(VisualEffectBoneSource.Walk);
            panel.SetStandInForTests(standIn);
            panel.FlushPendingRefresh();

            Assert.True(panel.Selection.Select(panel.Selection.GetId("elements/element0")));
            panel.FlushPendingRefresh();

            Assert.Contains(Highlight(standIn, "root"), panel.HighlightedJoints);
            Assert.Contains(Highlight(standIn, "arm"), panel.HighlightedJoints);
            Assert.Equal(!declared, panel.HighlightedJoints.Contains(Highlight(standIn, prop)));
            Assert.True(panel.Inspector!.Tree.TryFind($"{FirstWalk}/bones", out InspectorNode bones));
            Assert.Contains("skeleton bones of the skin of the target, by palette index, without the declared attach points", bones.ToolTip);
        }
        finally
        {
            CasaEngine.Tests.Cutscenes.AttachPointJointTests.DeleteProbeDirectory(probe);
        }
    }

    // ---- HDR colours (ADR-0397) ---------------------------------------------------------------------------------

    private static IInspectorProperty<Vector3> KeyValueRow(VisualEffectAssetInspectorPanel panel, int element, VisualEffectProperty property)
        => InspectorAdoptionAssert.Property<Vector3>(panel.Inspector!, $"elements/element{element}/tracks/track_{VisualEffectProperties.GetName(property)}/key0/value");

    [Fact]
    public void The_Colour_Keys_Of_A_Mesh_And_Of_Particles_Use_The_Hdr_Picker_And_Keep_Components_Above_One()
    {
        var (panel, _) = Open();
        using var document = panel;
        Assert.True(panel.AddTrack(0, VisualEffectProperty.Color));
        Assert.True(panel.AddTrack(0, VisualEffectProperty.TintColor));
        Assert.True(panel.AddElement(VisualEffectElementType.Particles));
        Assert.True(panel.AddTrack(1, VisualEffectProperty.Color));
        Assert.True(panel.AddElement(VisualEffectElementType.Trail));
        Assert.True(panel.AddTrack(2, VisualEffectProperty.Color));
        panel.FlushPendingRefresh();

        IInspectorProperty<Vector3> mesh = KeyValueRow(panel, 0, VisualEffectProperty.Color);
        IInspectorProperty<Vector3> particles = KeyValueRow(panel, 1, VisualEffectProperty.Color);
        Assert.Equal(EditorInspectorOptions.HdrColorEditorKey, mesh.EditorKey);
        Assert.Equal(EditorInspectorOptions.HdrColorEditorKey, particles.EditorKey);

        // No HDR for the base tint nor for a trail: they keep the colour picker that stops at 1.
        Assert.Equal(InspectorEditorRegistry.ColorEditorKey, KeyValueRow(panel, 0, VisualEffectProperty.TintColor).EditorKey);
        Assert.Equal(InspectorEditorRegistry.ColorEditorKey, KeyValueRow(panel, 2, VisualEffectProperty.Color).EditorKey);

        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 320, 200);
        Assert.IsType<EditorHdrColorValueEditor>(EditorInspectorOptions.CreateEditorRegistry().Resolve(mesh)(window));

        Vector4 particlesBefore = panel.Asset!.Elements[1].FindTrack(VisualEffectProperty.Color)!.Keys[0].Value;
        Assert.True(mesh.TrySetValue(new Vector3(4f, 2f, 0.5f)));
        Assert.True(particles.TrySetValue(new Vector3(2f, 1f, 0f)));
        Assert.Equal(new Vector4(4f, 2f, 0.5f, 0f), MeshOf(panel).FindTrack(VisualEffectProperty.Color)!.Keys[0].Value);
        Assert.Equal(new Vector4(2f, 1f, 0f, 0f), panel.Asset!.Elements[1].FindTrack(VisualEffectProperty.Color)!.Keys[0].Value);

        var history = EditorHistoryService.Current;
        history.SetActiveContext(Context);
        Assert.True(history.Undo());
        Assert.Equal(particlesBefore, panel.Asset!.Elements[1].FindTrack(VisualEffectProperty.Color)!.Keys[0].Value);
        Assert.Equal(new Vector4(4f, 2f, 0.5f, 0f), panel.Asset!.Elements[0].FindTrack(VisualEffectProperty.Color)!.Keys[0].Value);
    }
}
