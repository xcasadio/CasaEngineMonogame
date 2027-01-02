using CasaEngine.EditorServices.Particles;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Styling;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Serialization;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of a <c>.particle</c> document shows the asset and one group per emitter in one <see cref="MGInspector"/>
/// (ADR-0315, plan T1.7); every row writes through the snapshot history of the panel, so each edit, add and remove is one entry
/// that undo and redo put back. Undo replaces the asset by one rebuilt from the snapshot, hence <c>Panel.LoadedAsset</c> is read
/// again after each. The project path and the editor history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParticleAssetInspectorPanelTests : IDisposable
{
    private const string HistoryId = "particle-panel-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Particle, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-particle-panel-" + Guid.NewGuid().ToString("N"));

    public ParticleAssetInspectorPanelTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
    }

    private string ParticleFile(string text)
    {
        string path = Path.Combine(_projectDirectory, "wrong-" + Guid.NewGuid().ToString("N") + ".particle");
        File.WriteAllText(path, text);
        return path;
    }

    [Theory]
    [InlineData("{ \"emitters\": [", "does not open")]
    [InlineData("{ \"name\": \"x\" }", "'emitters'")]
    [InlineData("{ \"id\": \"11111111-1111-1111-1111-111111111111\", \"name\": \"new\", \"version\": 99, \"emitters\": [] }", "99")]
    public void AnEffectThatDoesNotOpen_SaysItsFileAndTheCause(string text, string cause)
    {
        string path = ParticleFile(text);
        using var warnings = WarningCapture.Start();

        Assert.False(ParticleAssetInspectorPanel.TryLoadAsset(path, out _));

        Assert.Contains(cause, Assert.Single(warnings.Containing(path)));
    }

    [Fact]
    public void TheThumbnailOfAnInvalidEffect_WarnsOnce()
    {
        string path = ParticleFile("{ \"id\": \"11111111-1111-1111-1111-111111111111\", \"name\": \"empty\", \"emitters\": [] }");
        using var warnings = WarningCapture.Start();

        Assert.Null(ParticleSceneThumbnailRenderer.TryLoadParticleAsset(path));

        Assert.Single(warnings.Containing(path));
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

    private sealed class Rig
    {
        public ContentBrowserViewTestHarness Harness { get; init; } = null!;

        public ParticleAssetInspectorPanel Panel { get; init; } = null!;

        public MGElement Content { get; init; } = null!;

        public ParticleEffectAsset Asset => Panel.LoadedAsset!;

        public ParticleEmitterDefinition Emitter(int index) => Asset.Emitters[index];
    }

    private Rig Open(int emitterCount = 2, bool duplicateNames = false, string historyId = HistoryId)
    {
        var harness = ContentBrowserViewTestHarness.Create(900, 3000, surfaceHeight: 3000);
        var asset = new ParticleEffectAsset { Name = "Fire" };
        for (int index = 0; index < emitterCount; index++)
        {
            var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = duplicateNames ? "Flame" : $"Flame{index}" };
            emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.5f, CountMin = 2, CountMax = 4 });
            asset.Emitters.Add(emitter);
        }

        var panel = new ParticleAssetInspectorPanel(harness.Window);
        panel.SetHistoryContextId(historyId);
        MGElement content = panel.CreateContent();
        harness.Window.SetContent(content);
        panel.LoadAsset(asset, Path.Combine(_projectDirectory, "fire.particle"));
        return new Rig { Harness = harness, Panel = panel, Content = content };
    }

    [Fact]
    public void Hierarchy_Selection_Is_Tab_Local_And_A_Reload_Invalidates_Old_Ids()
    {
        var first = Open(duplicateNames: true);
        var second = Open(duplicateNames: true, historyId: HistoryId + "-second");
        using var firstPanel = first.Panel;
        using var secondPanel = second.Panel;
        var hierarchy = new EffectHierarchyPanel(first.Harness.Window, "No emitters.");
        hierarchy.SetSelection(first.Panel.Selection);
        var firstId = first.Panel.Selection.GetId("emitters/emitter1");
        Assert.NotEqual(Guid.Empty, firstId);
        var group = FindNode(first, "emitters/emitter1");
        first.Panel.Inspector.SetExpanded(group, false);

        hierarchy.Tree.SelectItem(hierarchy.Tree.Items[1]);
        Assert.True(first.Panel.Inspector.IsExpanded(group));
        Assert.False(first.Panel.IsDirty);
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));
        hierarchy.SetSelection(second.Panel.Selection);
        hierarchy.Tree.SelectItem(hierarchy.Tree.Items[0]);
        Guid selectedInSecondTab = second.Panel.Selection.SelectedId;
        Assert.NotEqual(firstId, selectedInSecondTab);
        Assert.Equal(firstId, first.Panel.Selection.SelectedId);

        Assert.True(first.Panel.TrySaveLoadedAsset(out var error, force: true), error);
        Assert.True(first.Panel.ReloadFromDisk());
        Assert.False(first.Panel.Selection.Select(firstId));
        Assert.Equal(selectedInSecondTab, second.Panel.Selection.SelectedId);
        Assert.Same(hierarchy.Tree.Items[0], hierarchy.Tree.SelectedItem);
        hierarchy.SetSelection(first.Panel.Selection);
        Assert.Null(hierarchy.Tree.SelectedItem);
        hierarchy.SetSelection(second.Panel.Selection);
        Assert.Same(hierarchy.Tree.Items[0], hierarchy.Tree.SelectedItem);
        hierarchy.SetSelection(null);
        Assert.Empty(hierarchy.Tree.Items);
        Assert.Null(hierarchy.Tree.SelectedItem);
    }

    [Fact]
    public void Duplicate_Emitters_And_Bursts_Keep_Their_Identity_When_An_Earlier_Row_Is_Removed()
    {
        var rig = Open(duplicateNames: true);
        using var panel = rig.Panel;
        panel.AddBurst(1);
        Guid burst = panel.GetBurstId(1, 1);
        var emitter = panel.Selection.GetId("emitters/emitter1");
        Assert.NotEqual(Guid.Empty, burst);
        Assert.True(panel.Selection.Select(burst));

        panel.RemoveEmitter(0);
        Assert.Equal(emitter, panel.Selection.GetId("emitters/emitter0"));
        Assert.Equal(burst, panel.GetBurstId(0, 1));
        panel.RemoveBurst(0, 0);
        Assert.Equal(burst, panel.GetBurstId(0, 0));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(burst, panel.GetBurstId(0, 1));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(burst, panel.GetBurstId(1, 1));
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(burst, panel.GetBurstId(0, 1));
        Assert.Equal(burst, panel.Selection.SelectedId);
    }

    [Fact]
    public void A_Command_Sets_The_Simulation_Space_As_One_Undoable_Entry()
    {
        var rig = Open();
        using var panel = rig.Panel;

        Assert.True(panel.TryApplyPropertyValue("emitter0.simulation_space", "World", EditorRemoteParticleCommands.Validate, out var error), error);
        Assert.Equal(ParticleSimulationSpace.World, panel.LoadedAsset.Emitters[0].SimulationSpace);
        Assert.False(panel.TryApplyPropertyValue("emitter0.simulationspace", "1", EditorRemoteParticleCommands.Validate, out _));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(ParticleSimulationSpace.Local, panel.LoadedAsset.Emitters[0].SimulationSpace);
    }

    [Fact]
    public void Replacing_A_Gradient_By_Preset_Does_Not_Retarget_A_Selected_Key()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string gradient = "emitters/emitter0/curves/colorlifetime";
        const string firstColor = gradient + "/color0";
        Guid previousKey = panel.Selection.GetId(firstColor);
        Assert.NotEqual(Guid.Empty, previousKey);
        Assert.True(panel.Selection.Select(previousKey));

        Assert.True(panel.TryApplyPropertyValue("emitter0.colorgradientpreset", "fire", (_, _) => null!, out var error), error);
        Assert.NotEqual(previousKey, panel.Selection.GetId(firstColor));
        Assert.Equal(panel.Selection.GetId(gradient), panel.Selection.SelectedId);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(previousKey, panel.Selection.GetId(firstColor));
        Assert.Equal(panel.Selection.GetId(gradient), panel.Selection.SelectedId);
    }

    [Fact]
    public void Start_Gradient_Offers_Only_Presets_Visible_At_Birth()
    {
        var rig = Open();
        using var panel = rig.Panel;

        Assert.Equal(["White", "Spark", "Ember", "Reset"], PresetLabels(rig, "startgradient"));
        Assert.Equal(["White", "Fire", "Smoke", "Magic", "Spark", "Ember", "Reset"], PresetLabels(rig, "colorlifetime"));
    }

    private static string[] PresetLabels(Rig rig, string gradient)
    {
        Assert.True(rig.Panel.Selection.Select(rig.Panel.Selection.GetId("emitters/emitter0/curves/" + gradient)));
        Layout(rig);
        return Buttons(CustomRow(rig, $"emitters/emitter0/curves/{gradient}/editor"))
            .Select(button => button.Content is MGTextBlock text ? text.Text : null)
            .Where(label => label is "White" or "Fire" or "Smoke" or "Magic" or "Spark" or "Ember" or "Reset")
            .ToArray()!;
    }

    [Theory]
    [InlineData("startgradient", "fire")]
    [InlineData("startgradient", "smoke")]
    [InlineData("startgradient", "magic")]
    [InlineData("startgradient", "magicblue")]
    [InlineData("startcolorgradient", "Fire")]
    [InlineData("startcolorpreset", "Magic Blue")]
    public void SetProperty_Refuses_A_Start_Gradient_That_Is_Transparent_At_Birth(string key, string value)
    {
        var rig = Open();
        using var panel = rig.Panel;
        ColorGradient before = rig.Emitter(0).FindModule<ParticleModule>().StartColor;

        Assert.False(panel.TryApplyPropertyValue("emitter0." + key, value, EditorRemoteParticleCommands.Validate, out string error));

        Assert.Contains("colorlifetime", error);
        Assert.Contains(value, error);
        Assert.Same(before, rig.Emitter(0).FindModule<ParticleModule>().StartColor);
        Assert.False(panel.IsDirty);
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));
    }

    [Theory]
    [InlineData("startgradient", "spark")]
    [InlineData("startgradient", "ember")]
    [InlineData("startgradient", "white")]
    [InlineData("color", "255,0,0")]
    [InlineData("colorlifetime", "fire")]
    public void SetProperty_Keeps_The_Other_Gradient_Values(string key, string value)
    {
        var rig = Open();
        using var panel = rig.Panel;

        Assert.True(panel.TryApplyPropertyValue("emitter0." + key, value, EditorRemoteParticleCommands.Validate, out string error), error);
    }

    private static IInspectorProperty<T> Prop<T>(Rig rig, string id) => InspectorAdoptionAssert.Property<T>(rig.Panel.Inspector!, id);

    private static InspectorNode FindNode(Rig rig, string id)
    {
        Assert.True(rig.Panel.Inspector!.Tree.TryFind(id, out InspectorNode node), $"No node '{id}'.");
        return node;
    }

    private static MGElement CustomRow(Rig rig, string id)
    {
        InspectorNode node = FindNode(rig, id);
        Assert.Equal(InspectorNodeKind.CustomRow, node.Kind);
        return node.CustomElement;
    }

    private static IEnumerable<MGButton> Buttons(MGElement element)
    {
        foreach (MGElement child in element.GetVisualTreeChildren(true, true))
        {
            if (child is MGButton button)
            {
                yield return button;
            }

            foreach (MGButton nested in Buttons(child))
            {
                yield return nested;
            }
        }
    }

    private static void Layout(Rig rig)
    {
        for (int frame = 0; frame < 4; frame++)
        {
            rig.Harness.AdvanceFrame(frame * 2);
        }
    }

    private static void Click(Rig rig, MGElement element)
    {
        // A frame to lay out the tree, one to hover the element, then press and release on it.
        Layout(rig);
        var bounds = element.ActualLayoutBounds;
        Assert.False(bounds.IsEmpty, $"bounds={bounds} visible={element.Visibility} parent={element.Parent?.GetType().Name}");
        rig.Harness.AdvanceFrame(32, bounds.Center);
        rig.Harness.Click(48, bounds.Center);
    }

    private static EditorHistoryStack Stack()
    {
        Assert.True(EditorHistoryService.Current.TryGet(Context, out var stack));
        return stack;
    }

    private static int UndoAll()
    {
        var stack = Stack();
        var undone = 0;
        while (stack.CanUndo)
        {
            stack.Undo();
            undone++;
        }

        return undone;
    }

    [Fact]
    public void The_Inspector_Shows_The_Asset_And_A_Group_Per_Emitter_In_An_Inspector_Control()
    {
        var rig = Open();

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(rig.Content);
        Assert.Same(rig.Panel.Inspector, inspector);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(rig.Content);
        Assert.True(inspector.IsSearchBoxVisible);
        Assert.Equal(new[] { "asset", "emitters", "problems" }, InspectorAdoptionAssert.CategoryIds(inspector));
        Assert.True(InspectorAdoptionAssert.HasNode(inspector, "problems/state"));

        Assert.Equal("Fire", Prop<string>(rig, "asset/name").GetValue());
        Assert.IsType<MGButton>(CustomRow(rig, "emitters/add"));

        Assert.Equal(InspectorNodeKind.Group, FindNode(rig, "emitters/emitter1").Kind);
        Assert.Equal("2. Flame1", FindNode(rig, "emitters/emitter1").DisplayName);
        Assert.IsType<MGButton>(CustomRow(rig, "emitters/emitter1/remove"));
        Assert.Equal("Flame1", Prop<string>(rig, "emitters/emitter1/name").GetValue());
        Assert.True(Prop<bool>(rig, "emitters/emitter1/enabled").GetValue());
        Assert.Equal(100000d, Prop<int>(rig, "emitters/emitter1/emission/maxparticles").Metadata.Maximum);
        Assert.Equal(0.01f, (float)Prop<float>(rig, "emitters/emitter1/emission/duration").Metadata.Minimum!);
        Assert.Equal(Guid.Empty, Prop<Guid>(rig, "emitters/emitter1/rendering/texture").GetValue());
        Assert.Equal(ParticleShapeType.Point, Prop<ParticleShapeType>(rig, "emitters/emitter1/shape/shape").GetValue());
        Assert.IsType<Vector2>(Prop<Vector2>(rig, "emitters/emitter1/initialization/sizemin").GetValue());
        Assert.IsType<Color>(Prop<Color>(rig, "emitters/emitter1/initialization/color").GetValue());

        // Curves and gradients are custom editors across the whole row; each burst is a group.
        Assert.NotNull(CustomRow(rig, "emitters/emitter1/curves/sizecurve/editor"));
        Assert.NotNull(CustomRow(rig, "emitters/emitter1/curves/colorlifetime/editor"));
        Assert.Equal(0.5f, Prop<float>(rig, "emitters/emitter1/emission/bursts/burst0/time").GetValue());
        Assert.Equal(4, Prop<int>(rig, "emitters/emitter1/emission/bursts/burst0/max").GetValue());
        Assert.IsType<MGButton>(CustomRow(rig, "emitters/emitter1/emission/bursts/add"));
        Assert.False(rig.Panel.IsDirty);
    }

    [Fact]
    public void System_Overview_Shares_Emitter_And_Group_Selection_With_The_Existing_Editor()
    {
        var rig = Open(duplicateNames: true);
        using var panel = rig.Panel;
        var graphContent = panel.CreateWorkspaceContent();
        var graph = panel.SystemOverview;
        var hierarchy = new EffectHierarchyPanel(rig.Harness.Window, "No emitters.");
        var timeline = new ParticleTimelinePanel(rig.Harness.Window);
        hierarchy.SetSelection(panel.Selection);
        timeline.SetDocument(panel);
        var second = graph.Nodes[1];
        Assert.NotEqual(graph.Nodes[0].Id, second.Id);
        Assert.Equal(panel.Selection.Entries[1].Id, second.Id);
        Assert.Equal(new[] { "Emission", "Shape", "Initialization", "Simulation", "Forces", "Collision", "Sub Emitters", "Rendering", "Trail", "Curves" },
            second.Rows.Select(row => row.Label));
        foreach (var row in second.Rows)
        {
            var group = FindNode(rig, "emitters/emitter1/" + row.Label.Replace(" ", "").ToLowerInvariant());
            Assert.Equal(InspectorNodeKind.Group, group.Kind);
            Assert.Equal(panel.Selection.GetId(group.Id), row.Id);
            Assert.NotEqual(Guid.Empty, row.Id);
        }

        var emission = FindNode(rig, "emitters/emitter1/emission");
        panel.Inspector.SetExpanded(emission, false);
        rig.Harness.Window.SetContent(graphContent);
        rig.Harness.AdvanceFrame(16);
        rig.Harness.AdvanceFrame(32);
        ClickGraph(second.Rows[0].Id, 48);
        Assert.Equal(second.Rows[0].Id, panel.Selection.SelectedId);
        Assert.Same(hierarchy.Tree.Items[1], hierarchy.Tree.SelectedItem);
        Assert.Equal(second.Id, timeline.Timeline.ViewState.SelectedTrackId);
        Assert.True(panel.Inspector.IsExpanded(emission));

        foreach (var (id, timestamp) in new[] { ("collision", 80), ("subemitters", 112) })
        {
            var group = FindNode(rig, "emitters/emitter1/" + id);
            panel.Inspector.SetExpanded(group, false);
            var row = Assert.Single(second.Rows, row => row.Id == panel.Selection.GetId(group.Id));
            ClickGraph(row.Id, timestamp);
            Assert.Equal(row.Id, panel.Selection.SelectedId);
            Assert.True(panel.Inspector.IsExpanded(group));
        }

        hierarchy.Tree.SelectItem(hierarchy.Tree.Items[0]);
        Assert.True(panel.Selection.IsSelectedOrAncestor(graph.Nodes[0].Id));
        var burst = panel.GetBurstId(1, 0);
        timeline.Timeline.SetSelectedItemId(burst, notify: true);
        Assert.True(panel.Selection.IsSelectedOrAncestor(second.Rows[0].Id));
        ClickGraph(panel.Selection.GetId("asset"), 144);
        Assert.Null(timeline.Timeline.ViewState.SelectedTrackId);
        Assert.Null(hierarchy.Tree.SelectedItem);

        rig.Harness.Window.SetContent(rig.Content);
        Assert.True(panel.Selection.Select(second.Rows[0].Id));
        rig.Harness.AdvanceFrame(176);
        rig.Harness.AdvanceFrame(192);
        Assert.True(panel.Selection.Select(Guid.Empty));
        var index = panel.Inspector.VisibleNodes.ToList().IndexOf(emission);
        var rows = Assert.IsAssignableFrom<MGStackPanel>(panel.Inspector.ScrollViewer.Content);
        var rowElement = rows.Children[index];
        Point screen = rows.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, rowElement.LayoutBounds.Center);
        rig.Harness.AdvanceFrame(208, screen);
        rig.Harness.Click(224, screen);
        Assert.Equal(second.Rows[0].Id, panel.Selection.SelectedId);
        Assert.False(panel.Inspector.IsExpanded(emission));
        Assert.False(panel.IsDirty);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());
        Assert.True(Prop<float>(rig, "emitters/emitter1/emission/rate").TrySetValue(30));
        Assert.Equal(30, rig.Emitter(1).FindModule<RateModule>().Rate);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.False(panel.IsDirty);
        Assert.Equal(second.Rows[0].Id, panel.Selection.SelectedId);
        Assert.Equal(second.Rows[0].Id, graph.Nodes[1].Rows[0].Id);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(30, rig.Emitter(1).FindModule<RateModule>().Rate);
        Assert.Equal(second.Id, timeline.Timeline.ViewState.SelectedTrackId);
        timeline.SetDocument(null);
        hierarchy.SetSelection(null);

        void ClickGraph(Guid id, int time)
        {
            var bounds = graph.ActualLayoutBounds;
            for (int y = bounds.Top + 2; y < bounds.Bottom; y += 4)
            {
                for (int x = bounds.Left + 2; x < bounds.Right; x += 4)
                {
                    var point = new Point(x, y);
                    if (graph.HitTest(point) == id)
                    {
                        rig.Harness.Click(time, graph.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, point));
                        return;
                    }
                }
            }

            Assert.Fail($"No visible graph row for {id}.");
        }
    }

    [Fact]
    public void System_Overview_Refreshes_After_Emitter_Edits_And_Undo()
    {
        var rig = Open(emitterCount: 1);
        using var panel = rig.Panel;
        panel.CreateWorkspaceContent();
        var graph = panel.SystemOverview;
        Guid originalId = Assert.Single(graph.Nodes).Id;
        Assert.Equal("1. Flame0", graph.Nodes[0].Label);

        panel.AddEmitter();
        Assert.Equal(2, graph.Nodes.Count);
        Guid addedId = panel.Selection.GetId("emitters/emitter1");
        Assert.NotEqual(Guid.Empty, addedId);
        Assert.NotEqual(originalId, addedId);
        Assert.Equal(originalId, graph.Nodes[0].Id);
        Assert.Equal(addedId, graph.Nodes[1].Id);
        Assert.Equal("2. Emitter 2", graph.Nodes[1].Label);

        Assert.True(Prop<string>(rig, "emitters/emitter1/name").TrySetValue("Sparks"));
        Assert.Equal(addedId, graph.Nodes[1].Id);
        Assert.Equal("2. Sparks", graph.Nodes[1].Label);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(2, graph.Nodes.Count);
        Assert.Equal(addedId, graph.Nodes[1].Id);
        Assert.Equal("2. Emitter 2", graph.Nodes[1].Label);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(originalId, Assert.Single(graph.Nodes).Id);
        Assert.Equal("1. Flame0", graph.Nodes[0].Label);
    }

    [Fact]
    public void Particle_Timeline_Edits_Cycle_Relative_Bursts_Without_Changing_Lifetime_Keys_Or_Another_Tab()
    {
        var first = Open(duplicateNames: true);
        var second = Open(duplicateNames: true, historyId: HistoryId + "-second");
        using var firstPanel = first.Panel;
        using var secondPanel = second.Panel;
        Assert.True(Prop<float>(first, "emitters/emitter1/emission/startdelay").TrySetValue(0.25f));
        EditorHistoryService.Current.Clear(Context);
        EditorHistoryService.Current.SetActiveContext(Context);

        var panel = new ParticleTimelinePanel(first.Harness.Window);
        panel.SetDocument(firstPanel);
        var timeline = panel.Timeline;
        Guid emitterId = firstPanel.Selection.Entries[1].Id;
        Guid burstId = firstPanel.GetBurstId(1, 0);
        var cycle = timeline.FindItem(emitterId)!;
        Assert.Equal(TimelineTimeUnit.Seconds, timeline.Model!.TimeUnit);
        Assert.Equal(0.25f, cycle.StartTime);
        Assert.Equal("Cycle (repeats)", cycle.DisplayName);
        Assert.Equal(0.75f, timeline.FindItem(burstId)!.StartTime);
        Assert.Equal(4, timeline.Model.Items.Count);

        timeline.SetSelectedItemId(burstId, notify: true);
        Assert.Equal(emitterId, firstPanel.Selection.SelectedEntryId);
        Assert.True(firstPanel.Inspector.IsExpanded(FindNode(first, "emitters/emitter1/emission/bursts/burst0")));
        timeline.CommitDraggedItemTime(burstId, 0.125f);
        timeline.CommitDraggedItemResize(emitterId, 0.25f, 0.25f);
        Assert.False(EditorHistoryService.Current.Undo());

        timeline.CommitDraggedItemTime(burstId, cycle.StartTime + cycle.Duration);
        Assert.Equal(cycle.Duration, first.Emitter(1).GetOrAddModule<BurstsModule>().Bursts[0].Time);
        Assert.True(Prop<int>(first, "emitters/emitter1/emission/bursts/burst0/max").TrySetValue(9));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(0.75f, timeline.FindItem(burstId)!.StartTime);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(9, first.Emitter(1).GetOrAddModule<BurstsModule>().Bursts[0].CountMax);
        Assert.Equal(first.Emitter(1).Duration, first.Emitter(1).GetOrAddModule<BurstsModule>().Bursts[0].Time);

        panel.SetDocument(secondPanel);
        Assert.Null(timeline.FindItem(burstId));
        Assert.Equal(0.5f, second.Emitter(1).GetOrAddModule<BurstsModule>().Bursts[0].Time);
        Assert.False(secondPanel.IsDirty);
        panel.SetDocument(firstPanel);
        Assert.True(timeline.IsItemSelected(burstId));
        panel.SetDocument(null);
    }

    [Fact]
    public void Particle_Preview_Uses_One_Step_Clock_For_Playback_And_Cancellable_Seeded_Seek()
    {
        var harness = ContentBrowserViewTestHarness.Create(620, 480);
        var runtime = CreateRuntime();
        using var panel = new ParticleAssetInspectorPanel(harness.Window, runtime, null);
        var asset = new ParticleEffectAsset { Name = "Seek", Seed = 42u };
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Looping = true, Duration = 0.25f, StartDelay = 1f / 60 };
        emitter.GetOrAddModule<RateModule>().Rate = 0f;
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0f, CountMin = 1, CountMax = 1 });
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = emitter.Duration, CountMin = 2, CountMax = 2 });
        asset.Emitters.Add(emitter);
        panel.LoadAsset(asset, Path.Combine(_projectDirectory, "seek.particle"));
        var preview = panel.Preview;
        var component = Assert.IsType<ParticleSystemComponent>(preview.PreviewEntity.RootComponent);
        var tick = new GameTime(TimeSpan.Zero, TimeSpan.FromTicks(166667));
        Assert.True(component.OwnerDriven);
        Assert.Equal(1, preview.PreviewStep);
        Assert.Equal(1, component.RuntimeInstance.Metrics.LastEmittedCount);
        preview.Update(tick);
        Assert.Equal(1, component.RuntimeInstance.Emitters[0].StepIndex);

        while (preview.PreviewStep < 15)
        {
            preview.StepPreview();
        }
        Assert.Equal(2, component.RuntimeInstance.Metrics.LastEmittedCount);
        preview.StepPreview();
        Assert.Equal(1, component.RuntimeInstance.Metrics.LastEmittedCount);
        var expected = CaptureParticles();

        preview.Seek(20f);
        preview.Update(tick);
        Assert.True(preview.IsSeeking);
        Assert.Equal(16 + ParticlePreviewViewport.MaxStepsPerUpdate, preview.PreviewStep);
        preview.PlayPreview();
        Assert.True(preview.IsSeeking);
        preview.CancelSeek();
        preview.Update(tick);
        Assert.False(preview.IsSeeking);
        Assert.Equal(24, preview.PreviewStep);

        preview.Seek(0f);
        preview.Update(tick);
        Assert.Equal(0, preview.PreviewStep);
        Assert.Equal(0, component.RuntimeInstance.Metrics.AliveCount);
        preview.Seek(16f / 60);
        while (preview.IsSeeking)
        {
            preview.Update(tick);
        }
        Assert.Equal(16, preview.PreviewStep);
        Assert.Equal(expected, CaptureParticles());

        preview.PlayPreview();
        preview.Update(tick);
        preview.PausePreview();
        Assert.Equal(17, preview.PreviewStep);
        Assert.Equal(17, component.RuntimeInstance.Emitters[0].StepIndex);
        Assert.Equal(0, component.RuntimeInstance.Metrics.LastEmittedCount);
        Assert.False(panel.IsDirty);

        (Vector3 Position, Vector3 Velocity, int Age)[] CaptureParticles()
        {
            var actual = component.RuntimeInstance.Emitters[0];
            var particles = new List<(Vector3, Vector3, int)>();
            foreach (int i in actual.AliveParticleIndices)
            {
                ref var particle = ref actual.GetParticle(i);
                particles.Add((particle.Position, particle.Velocity, particle.AgeSteps));
            }
            return particles.ToArray();
        }
    }

    [Fact]
    public void Editing_Child_Count_Replays_The_Preview_To_The_Same_Birth_Step()
    {
        var harness = ContentBrowserViewTestHarness.Create(620, 480);
        using var panel = new ParticleAssetInspectorPanel(harness.Window, CreateRuntime(), null);
        panel.CreateContent();
        Guid targetId = Guid.NewGuid();
        var source = new ParticleEmitterDefinition { Modules = { new RateModule() }, EmitterId = Guid.NewGuid(), StartDelay = 1f / 60 };
        source.GetOrAddModule<RateModule>().Rate = 0f;
        source.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { CountMin = 1, CountMax = 1 });
        source.SubEmitters.Add(new ParticleSubEmitterRule(ParticleEventKind.Birth, targetId, 1));
        var target = new ParticleEmitterDefinition { Modules = { new RateModule() }, EmitterId = targetId };
        target.SimulationSpace = ParticleSimulationSpace.World;
        var asset = new ParticleEffectAsset { Emitters = { source, target } };
        panel.LoadAsset(asset, Path.Combine(_projectDirectory, "events.particle"));
        var preview = panel.Preview;
        var component = Assert.IsType<ParticleSystemComponent>(preview.PreviewEntity.RootComponent);
        var tick = new GameTime(TimeSpan.Zero, TimeSpan.FromTicks(166667));
        preview.Seek(1f / 60);
        preview.Update(tick);
        int step = preview.PreviewStep;
        Assert.Equal(1, step);
        Assert.Equal(1, component.RuntimeInstance.Emitters[1].AliveCount);

        var count = InspectorAdoptionAssert.Property<int>(panel.Inspector!, "emitters/emitter0/subemitters/rule0/count");
        Assert.True(count.TrySetValue(3));
        preview.Update(tick);
        Assert.False(preview.IsSeeking);
        Assert.Equal(step, preview.PreviewStep);
        var children = component.RuntimeInstance.Emitters[1];
        Assert.Equal(3, children.AliveCount);
        foreach (int child in children.AliveParticleIndices)
        {
            Assert.Equal(0, children.GetParticle(child).AgeSteps);
        }
    }

    [Fact]
    public void Scrolling_Over_A_Curve_Field_Scrolls_The_Inspector_Without_Editing_Or_Playing()
    {
        var harness = ContentBrowserViewTestHarness.Create(620, 480);
        var runtime = CreateRuntime();
        using var panel = new ParticleAssetInspectorPanel(harness.Window, runtime, null);
        var preview = Assert.IsType<ParticlePreviewViewport>(typeof(ParticleAssetInspectorPanel)
            .GetField("_particlePreview", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(panel));
        var root = new MGDockPanel(harness.Window);
        int frames = 0;
        var toolbar = preview.CreateViewportToolbar(() => frames++);
        root.TryAddChild(toolbar, Dock.Top);
        var content = panel.CreateContent();
        root.TryAddChild(content, Dock.Top);
        harness.Window.SetContent(root);

        var asset = new ParticleEffectAsset { Name = "Scroll" };
        for (int index = 0; index < 5; index++)
        {
            var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
            emitter.GetOrAddModule<RateModule>().Rate = 60f;
            asset.Emitters.Add(emitter);
        }

        panel.LoadAsset(asset, Path.Combine(_projectDirectory, "scroll.particle"));
        var rig = new Rig { Harness = harness, Panel = panel, Content = content };
        var inspector = panel.Inspector!;
        inspector.SearchText = "Size Curve";
        preview.PausePreview();
        Assert.Contains("Preview Playback: Paused", panel.GetAutomationStateSnapshot());
        harness.AdvanceFrame(16, Point.Zero);
        harness.AdvanceFrame(32, Point.Zero);

        var curveEditor = CustomRow(rig, "emitters/emitter0/curves/sizecurve/editor");
        var valueField = curveEditor.GetVisualTreeChildren(true, true).OfType<MGStackPanel>()
            .SelectMany(row => row.GetVisualTreeChildren(true, true).OfType<NumericField>())
            .First(field => field.Label == "V");
        var textBox = Assert.Single(valueField.GetVisualTreeChildren(true, true).OfType<MGTextBox>());
        Point mouse = textBox.ActualLayoutBounds.Center;
        Assert.True(inspector.ScrollViewer.ActualLayoutBounds.Contains(mouse));
        harness.AdvanceFrame(80, mouse);
        harness.AdvanceFrame(96, mouse, scrollWheelValue: -120);
        harness.AdvanceFrame(112, mouse, scrollWheelValue: -120);
        Assert.Contains("Preview Playback: Paused", panel.GetAutomationStateSnapshot());
        Assert.False(panel.IsDirty);
        Assert.True(inspector.ScrollViewer.VerticalOffset > 0);

        Point frame = FindButton("Frame effect").ActualLayoutBounds.Center;
        harness.AdvanceFrame(128, frame, scrollWheelValue: -120);
        harness.Click(144, frame);
        Assert.Equal(1, frames);

        MGButton FindButton(string label) => Buttons(toolbar).Single(button => ((MGTextBlock)button.Content).Text == label);
    }

    private HostedEditorGameAdapter CreateRuntime() => CreateRuntime(_projectDirectory);

    internal static HostedEditorGameAdapter CreateRuntime(string projectDirectory)
    {
        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        runtime.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(runtime, new GameComponentCollection());
        SetGameField(nameof(CasaEngineGame.PhysicsSystemComponent), new PhysicsSystemComponent(runtime));
        SetGameField(nameof(CasaEngineGame.AssetContentManager),
            new AssetContentManager { RuntimeContext = new EngineRuntimeContext(null, projectDirectory, _ => null) });
        return runtime;

        void SetGameField(string property, object value)
            => typeof(CasaEngineGame).GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(runtime, value);
    }

    [Fact]
    public void Start_Delay_Is_Editable_Per_Emitter_And_Survives_Save_And_Reload()
    {
        var rig = Open();
        const string id = "emitters/emitter1/emission/startdelay";
        Assert.Equal("Start Delay", FindNode(rig, id).DisplayName);
        Assert.Equal(0f, Prop<float>(rig, id).GetValue());
        Assert.True(Prop<float>(rig, id).TrySetValue(3.5f));
        Assert.Equal(0f, rig.Emitter(0).StartDelay);
        Assert.Equal(3.5f, rig.Emitter(1).StartDelay);
        Assert.Equal("Set Start Delay", Stack().UndoDescription);
        Assert.True(rig.Panel.IsDirty);

        Stack().Undo();
        Assert.Equal(0f, Prop<float>(rig, id).GetValue());
        Assert.False(rig.Panel.IsDirty);
        Stack().Redo();
        Assert.Equal(3.5f, Prop<float>(rig, id).GetValue());

        Assert.True(rig.Panel.TrySaveLoadedAsset(out string? error, force: true), error);
        Assert.True(rig.Panel.ReloadFromDisk());
        Assert.Equal(3.5f, Prop<float>(rig, id).GetValue());
        Assert.False(rig.Panel.IsDirty);
    }

    [Fact]
    public void Mesh_Gravity_And_Collision_Settings_Round_Trip_Through_Each_History_Entry()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/";
        var checkAfterReload = new List<Action>();

        Edit("simulation/space", ParticleSimulationSpace.World);
        Edit("simulation/gravity", new Vector3(1, -8, 2));
        Edit("rendering/mode", ParticleRenderMode.Mesh);
        Assert.False(panel.TrySaveLoadedAsset(out string? error));
        Assert.Contains("requires a static model", error);
        Edit("rendering/model", Guid.NewGuid());
        Edit("collision/enabled", true);
        Edit("collision/height", -0.5f);
        Edit("collision/restitution", 0.5f);
        Edit("collision/retention", 0.8f);
        Edit("collision/limit", 3);

        foreach (string grid in new[] { "initialization/meshyaw", "initialization/velocityxgrid", "initialization/velocityygrid",
            "initialization/velocityzgrid", "collision/jitterx", "collision/jittery", "collision/jitterz" })
        {
            Edit($"{grid}/enabled", true);
            Edit($"{grid}/origin", -3f);
            Edit($"{grid}/step", 2f);
            Edit($"{grid}/count", 4);
            var step = Prop<float>(rig, prefix + $"{grid}/step");
            Assert.False(step.TrySetValue(0f));
            Assert.Contains("positive", step.ErrorMessage);
            Assert.Equal(2f, step.GetValue());
        }

        Assert.True(panel.TrySaveLoadedAsset(out error), error);
        Assert.True(panel.ReloadFromDisk());
        foreach (var verify in checkAfterReload)
        {
            verify();
        }

        void Edit<T>(string row, T value)
        {
            string path = prefix + row;
            T before = Prop<T>(rig, path).GetValue();
            Assert.True(Prop<T>(rig, path).TrySetValue(value));
            Assert.Equal(value, Prop<T>(rig, path).GetValue());
            Stack().Undo();
            Assert.Equal(before, Prop<T>(rig, path).GetValue());
            Stack().Redo();
            Assert.Equal(value, Prop<T>(rig, path).GetValue());
            checkAfterReload.Add(() => Assert.Equal(value, Prop<T>(rig, path).GetValue()));
        }
    }

    [Fact]
    public void Inspector_Switches_Each_Feature_On_And_Off_In_The_Stack_Format()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/";
        Set("simulation/space", ParticleSimulationSpace.World);
        AssertVersion();
        foreach (string feature in new[] { "collision", "initialization/meshyaw", "initialization/velocityxgrid" })
        {
            Set(feature + "/enabled", true);
            AssertVersion();
            Set(feature + "/enabled", false);
            AssertVersion();
        }

        Set("rendering/mode", ParticleRenderMode.Mesh);
        Set("rendering/model", Guid.NewGuid());
        AssertVersion();
        Set("rendering/mode", ParticleRenderMode.Billboard);
        Assert.Equal(Guid.Empty, rig.Emitter(0).FindModule<DrawModule>().ModelAssetId);
        AssertVersion();

        void Set<T>(string row, T value) => Assert.True(Prop<T>(rig, prefix + row).TrySetValue(value));
        void AssertVersion()
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            var json = JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle")));
            Assert.Equal(ParticleEffectAsset.CurrentVersion, json.Value<int>("version"));
            Assert.Equal(ParticleEffectAsset.CurrentVersion, json.Value<int>("schema_version"));
        }
    }

    [Fact]
    public void Collision_Rest_Speed_Keeps_Explicit_Zero_Separate_From_Automatic()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/collision/";
        Assert.True(Prop<ParticleSimulationSpace>(rig, "emitters/emitter0/simulation/space").TrySetValue(ParticleSimulationSpace.World));
        Assert.True(Prop<bool>(rig, prefix + "enabled").TrySetValue(true));
        Assert.False(Prop<bool>(rig, prefix + "overriderestspeed").GetValue());
        Assert.True(Prop<bool>(rig, prefix + "overriderestspeed").TrySetValue(true));
        Assert.Equal(0f, Prop<float>(rig, prefix + "restspeed").GetValue());
        AssertSaved(0f);

        var restSpeed = Prop<float>(rig, prefix + "restspeed");
        Assert.False(restSpeed.TrySetValue(float.NaN));
        Assert.Contains("finite", restSpeed.ErrorMessage);
        Assert.True(restSpeed.TrySetValue(0.05f));
        Stack().Undo();
        Assert.Equal(0f, rig.Emitter(0).FindModule<GroundModule>().RestSpeed);
        Stack().Redo();
        Assert.Equal(0.05f, rig.Emitter(0).FindModule<GroundModule>().RestSpeed);

        AssertSaved(0.05f);
        Assert.True(panel.ReloadFromDisk());
        Assert.Equal(0.05f, Prop<float>(rig, prefix + "restspeed").GetValue());
        Assert.True(Prop<bool>(rig, prefix + "overriderestspeed").TrySetValue(false));
        Assert.Null(rig.Emitter(0).FindModule<GroundModule>().RestSpeed);
        Stack().Undo();
        Assert.Equal(0.05f, rig.Emitter(0).FindModule<GroundModule>().RestSpeed);
        Stack().Redo();
        AssertSaved(null);
        Assert.True(panel.ReloadFromDisk());
        Assert.False(Prop<bool>(rig, prefix + "overriderestspeed").GetValue());

        void AssertSaved(float? speed)
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            var json = JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle")));
            Assert.Equal(ParticleEffectAsset.CurrentVersion, json.Value<int>("version"));
            Assert.Equal(speed, (float?)json.SelectToken("emitters[0].modules[?(@.type == 'ground')].rest_speed"));
        }
    }

    [Fact]
    public void Billboard_Pivot_Is_Undoable_Persists_And_Resets_When_Switching_To_Mesh()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/rendering/";
        var pivot = new Vector2(-0.25f, -0.5f);
        Assert.False(Prop<Vector2>(rig, prefix + "billboardpivot").TrySetValue(new Vector2(float.NaN, 0f)));
        Assert.True(Prop<Vector2>(rig, prefix + "billboardpivot").TrySetValue(pivot));
        Stack().Undo();
        Assert.Equal(Vector2.Zero, rig.Emitter(0).FindModule<DrawModule>().BillboardPivot);
        Stack().Redo();
        Assert.Equal(pivot, rig.Emitter(0).FindModule<DrawModule>().BillboardPivot);
        AssertSaved(pivot);
        Assert.True(panel.ReloadFromDisk());
        Assert.Equal(pivot, Prop<Vector2>(rig, prefix + "billboardpivot").GetValue());

        Assert.True(Prop<ParticleRenderMode>(rig, prefix + "mode").TrySetValue(ParticleRenderMode.Mesh));
        Assert.Equal(Vector2.Zero, rig.Emitter(0).FindModule<DrawModule>().BillboardPivot);
        Stack().Undo();
        Assert.Equal(pivot, rig.Emitter(0).FindModule<DrawModule>().BillboardPivot);
        Assert.True(Prop<Vector2>(rig, prefix + "billboardpivot").TrySetValue(Vector2.Zero));
        AssertSaved(Vector2.Zero);
        Assert.True(panel.ReloadFromDisk());
        Assert.Equal(Vector2.Zero, Prop<Vector2>(rig, prefix + "billboardpivot").GetValue());

        void AssertSaved(Vector2 saved)
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            var json = JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle")));
            JToken written = json.SelectToken("emitters[0].modules[?(@.type == 'draw')].billboard_pivot")!;
            Assert.Equal(saved, new Vector2((float)written["x"]!, (float)written["y"]!));
        }
    }

    [Fact]
    public void Mesh_Rotation_Rows_Edit_Through_The_History_And_Leaving_Mesh_Clears_Them_In_One_Entry()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/";
        string[] meshRows =
        {
            "initialization/meshrotationmin", "initialization/meshrotationmax", "initialization/meshangularvelocitymin", "initialization/meshangularvelocitymax",
            "simulation/meshangulardamping", "collision/angularretention", "rendering/meshalignment", "curves/meshangularvelocitycurve/editor",
        };
        Edit("simulation/space", ParticleSimulationSpace.World);
        Edit("collision/enabled", true);
        AssertMeshRows(false);

        Edit("rendering/mode", ParticleRenderMode.Mesh);
        AssertMeshRows(true);
        Edit("rendering/model", Guid.NewGuid());
        AssertSaved();
        Edit("initialization/meshrotationmax", new Vector3(90, 0, 45));
        // A bound that crosses the other one brings it along, axis by axis.
        Edit("initialization/meshrotationmin", new Vector3(120, -30, 10));
        Assert.Equal(new Vector3Range(new Vector3(120, -30, 10), new Vector3(120, 0, 45)), Emitter().GetOrAddModule<MeshRotationModule>().RotationDegrees);
        Edit("initialization/meshangularvelocitymin", new Vector3(-360, -180, 0));
        Edit("initialization/meshangularvelocitymax", new Vector3(360, 180, 0));
        Edit("simulation/meshangulardamping", 0.5f);
        Edit("collision/angularretention", 0.6f);
        Edit("rendering/meshalignment", ParticleMeshAlignment.Velocity);
        const string curve = prefix + "curves/meshangularvelocitycurve";
        Assert.True(panel.Selection.Select(panel.Selection.GetId(curve)));
        Layout(rig);
        Click(rig, Buttons(CustomRow(rig, curve + "/editor")).Single(button => button.Content is MGTextBlock { Text: "Fade Out" }));
        AssertSettings(true);
        AssertSaved();

        Assert.True(Prop<ParticleRenderMode>(rig, prefix + "rendering/mode").TrySetValue(ParticleRenderMode.Billboard));
        AssertSettings(false);
        AssertMeshRows(false);
        Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
        Stack().Undo();
        Assert.Equal(ParticleRenderMode.Mesh, Emitter().FindModule<DrawModule>().RenderMode);
        AssertSettings(true);
        AssertMeshRows(true);
        AssertSaved();
        Assert.True(panel.ReloadFromDisk());
        AssertSettings(true);

        ParticleEmitterDefinition Emitter() => rig.Emitter(0);

        void AssertSettings(bool set)
        {
            ParticleEmitterDefinition emitter = Emitter();
            Assert.Equal(set, !emitter.GetOrAddModule<MeshRotationModule>().RotationDegrees.IsZero);
            Assert.Equal(set ? new Vector3Range(new Vector3(-360, -180, 0), new Vector3(360, 180, 0)) : default, emitter.GetOrAddModule<MeshRotationModule>().AngularVelocity);
            Assert.Equal(set ? 0.5f : 0f, emitter.GetOrAddModule<MeshRotationModule>().AngularDamping);
            Assert.Equal(set ? 0f : 1f, emitter.GetOrAddModule<MeshRotationModule>().AngularVelocityOverLife.Evaluate(1f));
            Assert.Equal(set ? 0.6f : 1f, emitter.FindModule<GroundModule>().AngularRetention);
            Assert.Equal(set ? ParticleMeshAlignment.Velocity : ParticleMeshAlignment.Emitter, emitter.FindModule<DrawModule>().MeshAlignment);
        }

        void AssertMeshRows(bool shown)
            => Assert.All(meshRows, row => Assert.Equal(shown, panel.Inspector!.Tree.TryFind(prefix + row, out _)));

        void AssertSaved()
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            Assert.Equal(ParticleEffectAsset.CurrentVersion, JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle"))).Value<int>("version"));
        }

        void Edit<T>(string row, T value)
        {
            T before = Prop<T>(rig, prefix + row).GetValue();
            Assert.True(Prop<T>(rig, prefix + row).TrySetValue(value));
            Stack().Undo();
            Assert.Equal(before, Prop<T>(rig, prefix + row).GetValue());
            Stack().Redo();
            Assert.Equal(value, Prop<T>(rig, prefix + row).GetValue());
        }
    }

    [Fact]
    public void Stretched_Billboard_Rows_Edit_Through_The_History_And_Leaving_The_Mode_Clears_Them_In_One_Entry()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/rendering/";
        AssertRows(false);
        Edit("mode", ParticleRenderMode.StretchedBillboard);
        AssertRows(true);
        AssertSaved();
        Edit("lengthscale", 5f);
        Edit("speedscale", 0.05f);
        Edit("stretchfrontcolor", new Color(255, 240, 200, 128));
        Edit("stretchbackcolor", new Color(0, 0, 255, 0));
        Edit("billboardpivot", new Vector2(0f, 0.5f));
        Assert.True(Prop<float>(rig, prefix + "speedscale").TrySetValue(-1f));
        Assert.Equal(0f, rig.Emitter(0).FindModule<DrawModule>().SpeedScale);
        Stack().Undo();
        AssertSettings(true);
        AssertSaved();

        Assert.True(Prop<ParticleRenderMode>(rig, prefix + "mode").TrySetValue(ParticleRenderMode.Billboard));
        AssertSettings(false);
        AssertRows(false);
        AssertSaved();
        Stack().Undo();
        AssertSettings(true);
        AssertRows(true);
        AssertSaved();
        Assert.True(panel.ReloadFromDisk());
        AssertSettings(true);

        void AssertSettings(bool set)
        {
            DrawModule renderer = rig.Emitter(0).FindModule<DrawModule>();
            Assert.Equal(set ? ParticleRenderMode.StretchedBillboard : ParticleRenderMode.Billboard, renderer.RenderMode);
            Assert.Equal(set ? (5f, 0.05f) : (1f, 0f), (renderer.LengthScale, renderer.SpeedScale));
            Assert.Equal(set ? new Color(255, 240, 200, 128) : Color.White, renderer.StretchFrontColor);
            Assert.Equal(set ? new Color(0, 0, 255, 0) : Color.White, renderer.StretchBackColor);
            // Both modes have a pivot.
            Assert.Equal(new Vector2(0f, 0.5f), renderer.BillboardPivot);
        }

        void AssertRows(bool shown)
            => Assert.All(new[] { "lengthscale", "speedscale", "stretchfrontcolor", "stretchbackcolor" }, row => Assert.Equal(shown, panel.Inspector!.Tree.TryFind(prefix + row, out _)));

        void AssertSaved()
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            Assert.Equal(ParticleEffectAsset.CurrentVersion, JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle"))).Value<int>("version"));
        }

        void Edit<T>(string row, T value)
        {
            T before = Prop<T>(rig, prefix + row).GetValue();
            Assert.True(Prop<T>(rig, prefix + row).TrySetValue(value));
            Stack().Undo();
            Assert.Equal(before, Prop<T>(rig, prefix + row).GetValue());
            Stack().Redo();
            Assert.Equal(value, Prop<T>(rig, prefix + row).GetValue());
        }
    }

    [Fact]
    public void Inspector_Bounds_Collision_Values_Before_They_Reach_The_Runtime()
    {
        var rig = Open();
        using var panel = rig.Panel;
        Assert.True(Prop<ParticleSimulationSpace>(rig, "emitters/emitter0/simulation/space").TrySetValue(ParticleSimulationSpace.World));
        Assert.True(Prop<bool>(rig, "emitters/emitter0/collision/enabled").TrySetValue(true));
        const string prefix = "emitters/emitter0/collision/";
        Check("restitution", 1.5f, 1f);
        Check("restitution", -1f, 0f);
        Check("retention", 2f, 1f);
        Check("limit", -5, 0);
        Assert.Empty(rig.Asset.Validate());

        void Check<T>(string row, T input, T expected)
        {
            var property = Prop<T>(rig, prefix + row);
            Assert.True(property.TrySetValue(input));
            Assert.Equal(expected, property.GetValue());
        }
    }

    [Fact]
    public void Blend_Row_Accepts_Subtractive_And_Undo_Puts_Back_The_Old_Blend()
    {
        var rig = Open();
        using var panel = rig.Panel;
        Assert.True(Prop<ParticleBlendMode>(rig, "emitters/emitter0/rendering/blend").TrySetValue(ParticleBlendMode.Subtractive));
        Assert.Equal(ParticleBlendMode.Subtractive, rig.Emitter(0).FindModule<DrawModule>().BlendMode);
        Assert.True(EditorHistoryService.Current.TryGet(Context, out var history));
        history.Undo();
        Assert.Equal(ParticleBlendMode.Alpha, rig.Emitter(0).FindModule<DrawModule>().BlendMode);
        history.Redo();
        Assert.Equal(ParticleBlendMode.Subtractive, rig.Emitter(0).FindModule<DrawModule>().BlendMode);
    }

    [Fact]
    public void Preview_Background_Is_A_View_State_That_Leaves_The_Asset_And_The_History_Alone()
    {
        var harness = ContentBrowserViewTestHarness.Create(620, 480);
        using var panel = new ParticleAssetInspectorPanel(harness.Window, CreateRuntime(), null);
        panel.SetHistoryContextId(HistoryId);
        var section = panel.Preview.CreateInspectorSection();
        harness.Window.SetContent(section);
        var asset = new ParticleEffectAsset { Name = "Background" };
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() } });
        panel.LoadAsset(asset, Path.Combine(_projectDirectory, "background.particle"));
        var background = panel.Preview.Background;
        int changes = 0;
        background.Changed += () => changes++;
        Assert.Equal(EditorThemePalette.PreviewClearColor, panel.Preview.EnvironmentOverride.BackgroundColor);

        var combo = Assert.Single(section.TraverseVisualTree<MGComboBox<PreviewBackground>>());
        combo.SelectedItem = PreviewBackground.Light;
        Assert.Equal(PreviewBackground.Light, background.Selected);
        Assert.Equal(EditorThemePalette.PreviewLightBackground, panel.Preview.EnvironmentOverride.BackgroundColor);
        combo.SelectedItem = PreviewBackground.Medium;
        Assert.Equal(EditorThemePalette.PreviewMediumBackground, panel.Preview.EnvironmentOverride.BackgroundColor);

        Assert.Equal(2, changes);
        Assert.False(panel.IsDirty);
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));
    }

    [Theory]
    [InlineData(ParticleBlendMode.Alpha, true, false)]
    [InlineData(ParticleBlendMode.Additive, true, false)]
    [InlineData(ParticleBlendMode.Subtractive, true, true)]
    [InlineData(ParticleBlendMode.Multiply, true, true)]
    [InlineData(ParticleBlendMode.Subtractive, false, false)]
    public void Thumbnail_Takes_The_Light_Background_When_An_Enabled_Emitter_Darkens(ParticleBlendMode blend, bool enabled, bool expected)
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() } });
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() }, Enabled = enabled });
        asset.Emitters[1].FindModule<DrawModule>().BlendMode = blend;
        Assert.Equal(expected, ParticleSceneThumbnailRenderer.NeedsLightBackground(asset));
    }

    [Fact]
    public void Problems_Refreshes_Without_Rebuilding_When_A_Mesh_Blend_Becomes_Invalid()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/rendering/";
        Assert.True(Prop<ParticleRenderMode>(rig, prefix + "mode").TrySetValue(ParticleRenderMode.Mesh));
        Assert.True(Prop<Guid>(rig, prefix + "model").TrySetValue(Guid.NewGuid()));
        var problems = Assert.IsType<MGTextBlock>(CustomRow(rig, "problems/state"));
        Assert.Equal("Preview not checked", problems.Text);

        var blend = Prop<ParticleBlendMode>(rig, prefix + "blend");
        Assert.True(blend.TrySetValue(ParticleBlendMode.Multiply));
        Assert.Same(problems, CustomRow(rig, "problems/state"));
        Assert.Contains("Alpha, Additive or Subtractive", problems.Text);
        Assert.True(blend.TrySetValue(ParticleBlendMode.Additive));
        Assert.Equal("Preview not checked", problems.Text);
    }

    [Fact]
    public void A_Trail_Is_Added_Edited_Saved_And_Removed_Through_The_History()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string group = "emitters/emitter0/trail";
        Assert.True(Prop<int>(rig, "emitters/emitter0/emission/maxparticles").TrySetValue(5000));
        AssertRows(false);
        Edit("enabled", true);
        AssertRows(true);
        // 16 points for 5000 particles would be above the budget.
        Assert.Equal(13, Trail().MaxPoints);
        Assert.Equal(65000, Prop<int>(rig, group + "/totalpoints").GetValue());
        Assert.True(Prop<int>(rig, group + "/totalpoints").IsReadOnly);
        AssertVersion();
        Edit("diewithparticle", false);
        Assert.Contains("65536", Prop<int>(rig, group + "/totalpoints").ErrorMessage);
        Assert.False(panel.TrySaveLoadedAsset(out _));
        Stack().Undo();
        Assert.True(string.IsNullOrEmpty(Prop<int>(rig, group + "/totalpoints").ErrorMessage));

        Edit("lifetime", 0.25f);
        Edit("vertexdistance", 0.2f);
        Edit("maxpoints", 8);
        Edit("width", 0.4f);
        Edit("texture", Guid.Parse("6f0a3f52-1f0e-4a57-9c7d-2d0c6c1b0003"));
        Edit("texturemode", RibbonTextureMode.RepeatPerSegment);
        Assert.False(panel.Inspector!.Tree.TryFind(group + "/widthaxis", out _));
        Edit("alignment", RibbonAlignment.Axis);
        Edit("widthaxis", Vector3.UnitX);
        Assert.False(Prop<Vector3>(rig, group + "/widthaxis").TrySetValue(Vector3.Zero));
        Edit("jitter", 0.1f);
        Edit("jitterinterval", 0.05f);
        Assert.False(panel.Inspector!.Tree.TryFind(group + "/smoothinglength", out _));
        Edit("smoothing", true);
        // 8 points for 5000 particles leave no place for two pieces between them.
        Assert.Equal(2, Trail().Smoothing.MaxSubdivisions);
        Assert.Contains("65536", Prop<int>(rig, group + "/totalpoints").ErrorMessage);
        Stack().Undo();
        Assert.Null(Trail().Smoothing);
        Assert.Equal(40000, Prop<int>(rig, group + "/totalpoints").GetValue());
        Assert.True(Prop<int>(rig, "emitters/emitter0/emission/maxparticles").TrySetValue(1000));
        Edit("smoothing", true);
        Assert.Equal(8, Trail().Smoothing.MaxSubdivisions);
        Assert.Equal(64000, Prop<int>(rig, group + "/totalpoints").GetValue());
        Edit("smoothinglength", 0.02f);
        Edit("smoothingsubdivisions", 4);
        Edit("inheritcolor", false);
        Edit("drawparticle", false);
        Assert.True(Prop<float>(rig, group + "/width").TrySetValue(-1f));
        Assert.True(Trail().Width > 0f);
        Stack().Undo();
        ClickCurve("Fade Out");
        AssertSettings();
        AssertVersion();

        Edit("enabled", false);
        AssertRows(false);
        AssertVersion();
        Stack().Undo();
        AssertRows(true);
        AssertSettings();
        AssertVersion();
        Assert.True(panel.ReloadFromDisk());
        AssertSettings();

        RibbonModule Trail() => rig.Emitter(0).FindModule<RibbonModule>();

        void AssertSettings()
        {
            RibbonModule trail = Trail();
            Assert.Equal((0.25f, 0.2f, 8, 0.4f), (trail.LifetimeSeconds, trail.MinVertexDistance, trail.MaxPoints, trail.Width));
            Assert.Equal((RibbonTextureMode.RepeatPerSegment, RibbonAlignment.Axis, Vector3.UnitX), (trail.TextureMode, trail.Alignment, trail.WidthAxis));
            Assert.Equal((0.1f, 0.05f, false, true, false), (trail.Jitter, trail.JitterIntervalSeconds, trail.InheritParticleColor, trail.DieWithParticle, trail.DrawParticle));
            Assert.Equal((0.02f, 4), (trail.Smoothing.MaxSegmentLength, trail.Smoothing.MaxSubdivisions));
            Assert.Equal((1f, 0f), (trail.WidthOverTrail.Evaluate(0f), trail.WidthOverTrail.Evaluate(1f)));
            Assert.Equal(Guid.Parse("6f0a3f52-1f0e-4a57-9c7d-2d0c6c1b0003"), trail.TextureAssetId);
        }

        void AssertRows(bool shown)
            => Assert.All(new[] { "lifetime", "maxpoints", "totalpoints", "width", "widthovertrail", "colorovertrail" },
                row => Assert.Equal(shown, panel.Inspector!.Tree.TryFind(group + "/" + row, out _)));

        void ClickCurve(string preset)
        {
            Assert.True(panel.Selection.Select(panel.Selection.GetId(group + "/widthovertrail")));
            Layout(rig);
            Click(rig, Buttons(CustomRow(rig, group + "/widthovertrail/editor")).Single(button => button.Content is MGTextBlock { Text: var text } && text == preset));
        }

        void Edit<T>(string row, T value)
        {
            Assert.True(Prop<T>(rig, group + "/" + row).TrySetValue(value));
            Stack().Undo();
            Assert.NotEqual(value, Prop<T>(rig, group + "/" + row).GetValue());
            Stack().Redo();
            Assert.Equal(value, Prop<T>(rig, group + "/" + row).GetValue());
        }

        void AssertVersion()
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            Assert.Equal(ParticleEffectAsset.CurrentVersion, JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle"))).Value<int>("version"));
        }
    }

    [Fact]
    public void Forces_Are_Added_Edited_Ordered_And_Removed_Through_The_History()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string group = "emitters/emitter0/forces";
        Assert.True(panel.Selection.Select(panel.Selection.GetId(group)));
        Click(rig, CustomRow(rig, group + "/add"));
        Assert.Equal(ParticleForceType.Attraction, Assert.Single(Forces()).ForceType);
        AssertVersion();
        Stack().Undo();
        Assert.Empty(Forces());
        AssertVersion();
        Stack().Redo();

        // An attraction from a point has no axis to edit; a vortex has nothing but its axis.
        const string first = group + "/force0";
        Assert.False(panel.Inspector!.Tree.TryFind(first + "/axis", out _));
        Edit(first + "/from", ParticleForceOrigin.Axis);
        Assert.True(panel.Inspector.Tree.TryFind(first + "/axis", out _));
        Edit(first + "/type", ParticleForceType.Orbit);
        Assert.False(panel.Inspector.Tree.TryFind(first + "/from", out _));
        Edit(first + "/center", new Vector3(1, 2, 3));
        Edit(first + "/axis", new Vector3(0, 0, -2));
        Assert.False(Prop<Vector3>(rig, first + "/axis").TrySetValue(Vector3.Zero));
        Assert.Equal(new Vector3(0, 0, -2), Forces()[0].Axis);
        Edit(first + "/strengthmax", 90f);
        Edit(first + "/strengthmin", -30f);
        Assert.Equal(new FloatRange(-30f, 90f), Forces()[0].Strength);
        // A bound that crosses the other one brings it along.
        Edit(first + "/strengthmin", 120f);
        Assert.Equal(FloatRange.Constant(120f), Forces()[0].Strength);

        ClickCurve(first, "Fade Out");
        Assert.Equal(0f, Forces()[0].OverLifetime.Evaluate(1f));
        Stack().Undo();
        Assert.Equal(1f, Forces()[0].OverLifetime.Evaluate(1f));
        Stack().Redo();

        panel.Selection.Select(panel.Selection.GetId(group));
        Click(rig, CustomRow(rig, group + "/add"));
        Guid orbit = panel.Selection.GetId(first);
        Assert.True(panel.Selection.Select(orbit));
        panel.MoveForce(0, 0, 1);
        Assert.Equal(new[] { ParticleForceType.Attraction, ParticleForceType.Orbit }, Forces().Select(force => force.ForceType));
        Assert.Equal(orbit, panel.Selection.GetId(group + "/force1"));
        Assert.Equal(orbit, panel.Selection.SelectedId);
        Assert.Same(Forces()[1], panel.SelectedForce);
        Assert.True(panel.Selection.Select(panel.Selection.GetId(group + "/force1/overlifetime")));
        Assert.Same(Forces()[1], panel.SelectedForce);
        Assert.True(panel.Selection.Select(panel.Selection.GetId(group)));
        Assert.Null(panel.SelectedForce);
        panel.MoveForce(0, 1, 1);
        Stack().Undo();
        Assert.Equal(new[] { ParticleForceType.Orbit, ParticleForceType.Attraction }, Forces().Select(force => force.ForceType));
        Stack().Redo();

        panel.Selection.Select(panel.Selection.GetId(first));
        Click(rig, CustomRow(rig, first + "/remove"));
        Assert.Equal(ParticleForceType.Orbit, Assert.Single(Forces()).ForceType);
        Assert.Equal(orbit, panel.Selection.GetId(first));
        AssertVersion();
        Assert.True(panel.ReloadFromDisk());
        ForceModule saved = Assert.Single(Forces());
        Assert.Equal((ParticleForceType.Orbit, new Vector3(1, 2, 3), new Vector3(0, 0, -2)), (saved.ForceType, saved.Center, saved.Axis));
        Assert.Equal(0f, saved.OverLifetime.Evaluate(1f));

        List<ForceModule> Forces() => rig.Emitter(0).Modules.OfType<ForceModule>().ToList();

        void Edit<T>(string row, T value)
        {
            T before = Prop<T>(rig, row).GetValue();
            Assert.True(Prop<T>(rig, row).TrySetValue(value));
            Stack().Undo();
            Assert.Equal(before, Prop<T>(rig, row).GetValue());
            Stack().Redo();
            Assert.Equal(value, Prop<T>(rig, row).GetValue());
        }

        void ClickCurve(string force, string preset)
        {
            Assert.True(panel.Selection.Select(panel.Selection.GetId(force + "/overlifetime")));
            Layout(rig);
            Click(rig, Buttons(CustomRow(rig, force + "/overlifetime/editor")).Single(button => button.Content is MGTextBlock { Text: var text } && text == preset));
        }

        void AssertVersion()
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            Assert.Equal(ParticleEffectAsset.CurrentVersion, JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle"))).Value<int>("version"));
        }
    }

    [Fact]
    public void A_Directional_Force_Is_Edited_Undone_Saved_And_Read_Back()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string first = "emitters/emitter0/forces/force0";
        Assert.True(panel.Selection.Select(panel.Selection.GetId("emitters/emitter0/forces")));
        Click(rig, CustomRow(rig, "emitters/emitter0/forces/add"));
        Edit(first + "/center", new Vector3(1, 2, 3));
        Assert.False(panel.Inspector!.Tree.TryFind(first + "/space", out _));

        Edit(first + "/type", ParticleForceType.Directional);
        Assert.False(panel.Inspector.Tree.TryFind(first + "/center", out _));
        Assert.False(panel.Inspector.Tree.TryFind(first + "/from", out _));
        Assert.Equal("local", (string?)SavedForce()["space"]);
        Assert.Null(SavedForce()["center"]);
        Edit(first + "/space", ParticleSimulationSpace.World);
        Assert.Equal("world", (string?)SavedForce()["space"]);
        Stack().Undo();
        Assert.Equal("local", (string?)SavedForce()["space"]);
        Stack().Redo();
        Edit(first + "/axis", new Vector3(0, 0, -2));
        Assert.False(Prop<Vector3>(rig, first + "/axis").TrySetValue(Vector3.Zero));
        Edit(first + "/strengthmax", 6f);
        Edit(first + "/strengthmin", 4f);
        Assert.True(panel.Selection.Select(panel.Selection.GetId(first + "/overlifetime")));
        Layout(rig);
        Click(rig, Buttons(CustomRow(rig, first + "/overlifetime/editor")).Single(button => button.Content is MGTextBlock { Text: "Fade Out" }));
        Assert.Equal(0f, Force().OverLifetime.Evaluate(1f));
        Stack().Undo();
        Assert.Equal(1f, Force().OverLifetime.Evaluate(1f));
        Stack().Redo();

        SavedForce();
        Assert.True(panel.ReloadFromDisk());
        Assert.Equal((ParticleForceType.Directional, ParticleSimulationSpace.World, new Vector3(0, 0, -2), new FloatRange(4f, 6f)),
            (Force().ForceType, Force().Space, Force().Axis, Force().Strength));
        Assert.Equal(0f, Force().OverLifetime.Evaluate(1f));

        ForceModule Force() => Assert.Single(rig.Emitter(0).Modules.OfType<ForceModule>());

        void Edit<T>(string row, T value)
        {
            T before = Prop<T>(rig, row).GetValue();
            Assert.True(Prop<T>(rig, row).TrySetValue(value));
            Stack().Undo();
            Assert.Equal(before, Prop<T>(rig, row).GetValue());
            Stack().Redo();
            Assert.Equal(value, Prop<T>(rig, row).GetValue());
        }

        JToken SavedForce()
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            JObject file = JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle")));
            Assert.Equal(ParticleEffectAsset.CurrentVersion, file.Value<int>("version"));
            return file.SelectToken("emitters[0].modules[?(@.type == 'directional')]")!;
        }
    }

    [Fact]
    public void Removed_Rule_Drops_The_Ids_From_The_File_But_Keeps_Them_Across_Undo()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string group = "emitters/emitter0/subemitters";
        Assert.True(Prop<ParticleSimulationSpace>(rig, "emitters/emitter1/simulation/space").TrySetValue(ParticleSimulationSpace.World));
        Assert.True(panel.Selection.Select(panel.Selection.GetId(group)));
        Click(rig, CustomRow(rig, group + "/add"));
        Guid sourceId = rig.Emitter(0).EmitterId;
        Guid targetId = Assert.Single(rig.Emitter(0).SubEmitters).TargetEmitterId;
        AssertIds(true);

        Click(rig, CustomRow(rig, group + "/rule0/remove"));
        AssertIds(false);
        Assert.True(Prop<string>(rig, "emitters/emitter0/name").TrySetValue("Renamed"));
        Stack().Undo();
        Assert.Equal(sourceId, rig.Emitter(0).EmitterId);
        Assert.Equal(targetId, rig.Emitter(1).EmitterId);
        Stack().Undo();
        Assert.Equal(targetId, Assert.Single(rig.Emitter(0).SubEmitters).TargetEmitterId);
        AssertIds(true);
        Stack().Undo();
        Assert.Empty(rig.Emitter(0).SubEmitters);
        AssertIds(false);

        void AssertIds(bool written)
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            var json = JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle")));
            Assert.Equal(ParticleEffectAsset.CurrentVersion, json.Value<int>("version"));
            foreach (var emitter in Assert.IsType<JArray>(json["emitters"]))
            {
                Assert.Equal(written, emitter["emitter_id"] != null);
            }
        }
    }

    [Fact]
    public void SubEmitter_Target_Tracks_Identity_And_An_Invalid_Removal_Is_Undoable()
    {
        var rig = Open(emitterCount: 4);
        using var panel = rig.Panel;
        const string group = "emitters/emitter0/subemitters";
        const string rule = group + "/rule0";
        Assert.False(panel.Inspector!.Tree.TryFind(group + "/add", out _));
        for (int index = 1; index <= 2; index++)
        {
            Assert.True(Prop<ParticleSimulationSpace>(rig, $"emitters/emitter{index}/simulation/space").TrySetValue(ParticleSimulationSpace.World));
        }
        Layout(rig);
        Click(rig, CustomRow(rig, group + "/add"));
        Guid firstTarget = Assert.Single(rig.Emitter(0).SubEmitters).TargetEmitterId;
        Assert.Equal(rig.Emitter(1).EmitterId, firstTarget);
        Assert.False(panel.Inspector.Tree.TryFind("emitters/emitter1/subemitters/add", out _));
        Assert.True(panel.Inspector.Tree.TryFind("emitters/emitter1/subemitters/requirements", out _));
        Stack().Undo();
        Assert.Empty(rig.Emitter(0).SubEmitters);
        Stack().Redo();
        Assert.Equal(firstTarget, Assert.Single(rig.Emitter(0).SubEmitters).TargetEmitterId);
        Assert.True(Prop<int>(rig, rule + "/count").TrySetValue(0));
        Assert.Equal(1, Assert.Single(rig.Emitter(0).SubEmitters).Count);

        var picker = Assert.IsType<MGComboBox<ParticleAssetInspectorPanel.SubEmitterChoice>>(CustomRow(rig, rule + "/target"));
        Assert.Equal(new[] { "2. Flame1", "3. Flame2" }, picker.ItemsSource.Select(item => item.Label));
        picker.SelectedItem = picker.ItemsSource[1];
        Guid target = rig.Emitter(2).EmitterId;
        Assert.Equal(target, Assert.Single(rig.Emitter(0).SubEmitters).TargetEmitterId);
        Stack().Undo();
        Assert.Equal(firstTarget, Assert.Single(rig.Emitter(0).SubEmitters).TargetEmitterId);
        Stack().Redo();
        Assert.Equal(target, Assert.Single(rig.Emitter(0).SubEmitters).TargetEmitterId);

        Assert.True(Prop<ParticleEventKind>(rig, rule + "/event").TrySetValue(ParticleEventKind.Contact));
        Stack().Undo();
        Assert.Equal(ParticleEventKind.Birth, Prop<ParticleEventKind>(rig, rule + "/event").GetValue());
        Stack().Redo();
        Assert.True(Prop<int>(rig, rule + "/count").TrySetValue(3));
        Stack().Undo();
        Assert.Equal(1, Prop<int>(rig, rule + "/count").GetValue());
        Stack().Redo();
        Assert.True(Prop<string>(rig, "emitters/emitter2/name").TrySetValue("Debris"));
        Guid selected = panel.Selection.GetId("emitters/emitter2/subemitters");
        Assert.True(panel.Selection.Select(selected));
        panel.MoveEmitter(2, -1);
        Assert.Equal(selected, panel.Selection.GetId("emitters/emitter1/subemitters"));
        Assert.Equal(selected, panel.Selection.SelectedId);
        Assert.Equal(target, rig.Emitter(1).EmitterId);
        Assert.Equal(new ParticleSubEmitterRule(ParticleEventKind.Contact, target, 3), Assert.Single(rig.Emitter(0).SubEmitters));
        Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
        Assert.True(panel.ReloadFromDisk());
        Assert.Equal("Debris", rig.Emitter(1).Name);
        Assert.Equal(target, rig.Emitter(1).EmitterId);
        Assert.Equal(new ParticleSubEmitterRule(ParticleEventKind.Contact, target, 3), Assert.Single(rig.Emitter(0).SubEmitters));

        panel.RemoveEmitter(1);
        Assert.Contains("unknown emitter identifier", Assert.IsType<MGTextBlock>(CustomRow(rig, "problems/state")).Text);
        Assert.False(panel.TrySaveLoadedAsset(out error));
        Assert.Contains(target.ToString(), error);
        Stack().Undo();
        Assert.Equal(target, rig.Emitter(1).EmitterId);
        Assert.Empty(rig.Asset.Validate());
        Stack().Redo();
        Assert.Contains("unknown emitter identifier", Assert.IsType<MGTextBlock>(CustomRow(rig, "problems/state")).Text);
    }

    [Fact]
    public void A_Value_Edit_Is_One_History_Entry_That_Undo_And_Redo_Put_Back()
    {
        var rig = Open();
        Assert.True(Prop<float>(rig, "emitters/emitter0/emission/duration").TrySetValue(7f));

        Assert.Equal(7f, rig.Emitter(0).Duration);
        Assert.True(rig.Panel.IsDirty);
        Assert.Equal("Set Duration", Stack().UndoDescription);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(new ParticleEmitterDefinition { Modules = { new RateModule() } }.Duration, rig.Emitter(0).Duration);
        Assert.False(rig.Panel.IsDirty);
        Assert.Equal(rig.Emitter(0).Duration, Prop<float>(rig, "emitters/emitter0/emission/duration").GetValue());

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(7f, rig.Emitter(0).Duration);
        Assert.Equal(7f, Prop<float>(rig, "emitters/emitter0/emission/duration").GetValue());
        Assert.True(rig.Panel.IsDirty);
    }

    [Fact]
    public void Every_Kind_Of_Row_Writes_The_Asset_And_The_Same_Value_Adds_Nothing()
    {
        var rig = Open();

        Assert.True(Prop<float>(rig, "emitters/emitter0/emission/duration").TrySetValue(rig.Emitter(0).Duration));
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));

        Assert.True(Prop<string>(rig, "asset/name").TrySetValue("Torch"));
        Assert.True(Prop<string>(rig, "emitters/emitter0/name").TrySetValue("Core"));
        Assert.True(Prop<bool>(rig, "emitters/emitter0/emission/looping").TrySetValue(!rig.Emitter(0).Looping));
        Assert.True(Prop<int>(rig, "emitters/emitter0/emission/maxparticles").TrySetValue(-4));
        Assert.True(Prop<float>(rig, "emitters/emitter0/emission/rate").TrySetValue(33f));
        Assert.True(Prop<ParticleShapeType>(rig, "emitters/emitter0/shape/shape").TrySetValue(ParticleShapeType.Sphere));
        Assert.True(Prop<float>(rig, "emitters/emitter0/initialization/lifetimemin").TrySetValue(0.4f));
        Assert.True(Prop<Vector2>(rig, "emitters/emitter0/initialization/sizemax").TrySetValue(new Vector2(3f, 5f)));
        Assert.True(Prop<Color>(rig, "emitters/emitter0/initialization/color").TrySetValue(new Color(10, 20, 30, 255)));
        Guid texture = Guid.NewGuid();
        Assert.True(Prop<Guid>(rig, "emitters/emitter0/rendering/texture").TrySetValue(texture));
        Assert.True(Prop<int>(rig, "emitters/emitter0/rendering/flipbookcolumns").TrySetValue(4));
        Assert.True(Prop<float>(rig, "emitters/emitter0/emission/bursts/burst0/time").TrySetValue(0.25f));

        Assert.Equal("Torch", rig.Asset.Name);
        Assert.Equal("Core", rig.Emitter(0).Name);
        // The validation of the old fields stays: at least one particle.
        Assert.Equal(1, rig.Emitter(0).MaxParticles);
        Assert.Equal(33f, rig.Emitter(0).FindModule<RateModule>().Rate);
        Assert.Equal(ParticleShapeType.Sphere, rig.Emitter(0).GetOrAddModule<ShapeModule>().ShapeType);
        Assert.Equal(0.4f, rig.Emitter(0).FindModule<ParticleModule>().Lifetime.Min);
        Assert.Equal(new Vector2(3f, 5f), rig.Emitter(0).FindModule<ParticleModule>().Size.Max);
        Assert.Equal(texture, rig.Emitter(0).FindModule<DrawModule>().TextureAssetId);
        Assert.Equal(4, rig.Emitter(0).GetOrAddModule<FlipbookModule>().Columns);
        Assert.Equal(0.25f, rig.Emitter(0).GetOrAddModule<BurstsModule>().Bursts[0].Time);
        Assert.Equal("Torch", rig.Panel.LoadedAsset!.Name);

        Assert.Equal(12, UndoAll());
        Assert.Equal("Fire", rig.Asset.Name);
        Assert.Equal("Flame0", rig.Emitter(0).Name);
        Assert.Equal(Guid.Empty, rig.Emitter(0).FindModule<DrawModule>().TextureAssetId);
        Assert.Equal(0.5f, rig.Emitter(0).GetOrAddModule<BurstsModule>().Bursts[0].Time);
        Assert.False(rig.Panel.IsDirty);
    }

    [Fact]
    public void The_Shape_Velocity_Damping_And_Uniform_Size_Rows_Edit_The_Asset_Through_The_History()
    {
        var rig = Open();
        const string shape = "emitters/emitter0/shape/";
        const string initialization = "emitters/emitter0/initialization/";
        const string simulation = "emitters/emitter0/simulation/";

        // Every row starts at the default of the field, which the file does not write.
        Assert.Equal(360f, Prop<float>(rig, shape + "shapearc").GetValue());
        Assert.Equal(0.01f, (float)Prop<float>(rig, shape + "shapearc").Metadata.Minimum!);
        Assert.Equal(360d, Prop<float>(rig, shape + "shapearc").Metadata.Maximum);
        Assert.Equal(Vector3.Zero, Prop<Vector3>(rig, shape + "shaperotation").GetValue());
        Assert.False(Prop<bool>(rig, shape + "directionfromangle").GetValue());
        Assert.Equal(Vector3.Zero, Prop<Vector3>(rig, initialization + "velocityaddmin").GetValue());
        Assert.Equal(Vector3.Zero, Prop<Vector3>(rig, initialization + "velocityaddmax").GetValue());
        Assert.Equal(Vector3.Zero, Prop<Vector3>(rig, simulation + "damping").GetValue());
        Assert.False(Prop<bool>(rig, initialization + "uniformsize").GetValue());
        Assert.False(rig.Panel.IsDirty);

        Assert.True(Prop<float>(rig, shape + "shapearc").TrySetValue(140f));
        Assert.True(Prop<Vector3>(rig, shape + "shaperotation").TrySetValue(new Vector3(90f, 0f, 0f)));
        Assert.True(Prop<bool>(rig, shape + "directionfromangle").TrySetValue(true));
        Assert.True(Prop<Vector3>(rig, initialization + "velocityaddmax").TrySetValue(new Vector3(0f, 1.5f, 0f)));
        Assert.True(Prop<Vector3>(rig, initialization + "velocityaddmin").TrySetValue(new Vector3(0f, 0.5f, 0f)));
        Assert.True(Prop<Vector3>(rig, simulation + "damping").TrySetValue(new Vector3(2.5f, -3f, 2.5f)));
        Assert.True(Prop<bool>(rig, initialization + "uniformsize").TrySetValue(true));

        ParticleEmitterDefinition edited = rig.Emitter(0);
        Assert.Equal(140f, edited.GetOrAddModule<ShapeModule>().ArcDegrees);
        Assert.Equal(new Vector3(90f, 0f, 0f), edited.GetOrAddModule<ShapeModule>().RotationDegrees);
        Assert.True(edited.GetOrAddModule<ShapeModule>().DirectionFromAngle);
        Assert.Equal(new Vector3Range(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1.5f, 0f)), edited.GetOrAddModule<AddVelocityModule>().Velocity);
        // A damping stays at zero or more, as the validation of the asset wants.
        Assert.Equal(new Vector3(2.5f, 0f, 2.5f), edited.GetOrAddModule<DampingModule>().Damping);
        Assert.True(edited.FindModule<ParticleModule>().UniformSize);
        Assert.Empty(rig.Asset.Validate());
        Assert.True(rig.Panel.IsDirty);

        // The same value adds no entry; an arc outside ]0, 360] is held inside it.
        Assert.True(Prop<float>(rig, shape + "shapearc").TrySetValue(140f));
        Assert.True(Prop<float>(rig, shape + "shapearc").TrySetValue(900f));
        Assert.Equal(360f, rig.Emitter(0).GetOrAddModule<ShapeModule>().ArcDegrees);

        Assert.Equal(8, UndoAll());
        ParticleEmitterDefinition restored = rig.Emitter(0);
        Assert.Equal(360f, restored.GetOrAddModule<ShapeModule>().ArcDegrees);
        Assert.Equal(Vector3.Zero, restored.GetOrAddModule<ShapeModule>().RotationDegrees);
        Assert.False(restored.GetOrAddModule<ShapeModule>().DirectionFromAngle);
        Assert.True(restored.GetOrAddModule<AddVelocityModule>().Velocity.IsZero);
        Assert.Equal(Vector3.Zero, restored.GetOrAddModule<DampingModule>().Damping);
        Assert.False(restored.FindModule<ParticleModule>().UniformSize);
        Assert.False(rig.Panel.IsDirty);
    }

    [Fact]
    public void Curves_And_Gradients_Edit_Through_The_History_Too()
    {
        var rig = Open();
        Assert.True(rig.Panel.Selection.Select(rig.Panel.Selection.GetId("emitters/emitter0/curves/sizecurve")));
        Layout(rig);
        MGElement curveEditor = CustomRow(rig, "emitters/emitter0/curves/sizecurve/editor");
        // Add Key, Constant, Fade In, Fade Out, ...
        MGButton fadeOut = Buttons(curveEditor).ElementAt(3);
        Click(rig, fadeOut);

        Assert.Equal("Set Size Curve", Stack().UndoDescription);
        var curveAfter = new ParticleEmitterSettings(rig.Emitter(0)).SizeOverLifetime;
        Assert.Equal(FloatCurve.FadeOut().Keys.Count, curveAfter.Keys.Count);

        Assert.True(rig.Panel.Selection.Select(rig.Panel.Selection.GetId("emitters/emitter0/curves/colorlifetime")));
        Layout(rig);
        MGElement gradientEditor = CustomRow(rig, "emitters/emitter0/curves/colorlifetime/editor");
        // White, Fire, ...
        MGButton fire = Buttons(gradientEditor).ElementAt(1);
        Click(rig, fire);
        Assert.Equal("Set Color Lifetime", Stack().UndoDescription);
        Assert.Equal(ColorGradient.Fire().ColorKeys.Count, new ParticleEmitterSettings(rig.Emitter(0)).ColorOverLifetime.ColorKeys.Count);

        Assert.Equal(2, UndoAll());
        Assert.False(rig.Panel.IsDirty);
    }

    [Fact]
    public void Adding_And_Removing_Emitters_And_Bursts_With_The_Buttons_Are_Entries_To_Undo()
    {
        var rig = Open();

        Click(rig, CustomRow(rig, "emitters/add"));
        Assert.Equal(3, rig.Asset.Emitters.Count);
        Assert.Equal("Emitter 3", rig.Emitter(2).Name);
        Assert.Equal("3. Emitter 3", FindNode(rig, "emitters/emitter2").DisplayName);

        Click(rig, CustomRow(rig, "emitters/emitter0/emission/bursts/add"));
        Assert.Equal(2, rig.Emitter(0).GetOrAddModule<BurstsModule>().Bursts.Count);
        Assert.Equal("Burst 2", FindNode(rig, "emitters/emitter0/emission/bursts/burst1").DisplayName);

        Click(rig, CustomRow(rig, "emitters/emitter0/emission/bursts/burst0/remove"));
        Assert.Single(rig.Emitter(0).GetOrAddModule<BurstsModule>().Bursts);
        Assert.Equal(0f, rig.Emitter(0).GetOrAddModule<BurstsModule>().Bursts[0].Time);

        Click(rig, CustomRow(rig, "emitters/emitter0/remove"));
        Assert.Equal(new[] { "Flame1", "Emitter 3" }, rig.Asset.Emitters.Select(emitter => emitter.Name));
        Assert.False(rig.Panel.Inspector!.Tree.TryFind("emitters/emitter2", out _));

        Assert.Equal(4, UndoAll());
        Assert.Equal(new[] { "Flame0", "Flame1" }, rig.Asset.Emitters.Select(emitter => emitter.Name));
        Assert.Single(rig.Emitter(0).GetOrAddModule<BurstsModule>().Bursts);
        Assert.Single(rig.Emitter(1).GetOrAddModule<BurstsModule>().Bursts);
        Assert.True(rig.Panel.Inspector.Tree.TryFind("emitters/emitter1", out _));
        Assert.False(rig.Panel.Inspector.Tree.TryFind("emitters/emitter2", out _));
        Assert.False(rig.Panel.IsDirty);

        var stack = Stack();
        while (stack.CanRedo)
        {
            stack.Redo();
        }

        Assert.Equal(new[] { "Flame1", "Emitter 3" }, rig.Asset.Emitters.Select(emitter => emitter.Name));
    }

    [Fact]
    public void An_Asset_Without_Emitters_Says_So_And_Offers_Add_Emitter()
    {
        var rig = Open(emitterCount: 0);

        Assert.Equal("No emitters in asset.", FindNode(rig, "emitters/none").DisplayName);
        Assert.IsType<MGButton>(CustomRow(rig, "emitters/add"));
    }

    [Fact]
    public void Reloading_From_Disk_Forgets_The_History_And_Leaves_The_Document_Unmodified()
    {
        var rig = Open();
        Assert.True(rig.Panel.TrySaveLoadedAsset(out string? error, force: true), error);
        Assert.True(Prop<string>(rig, "asset/name").TrySetValue("Other"));
        Assert.True(rig.Panel.IsDirty);
        Assert.True(rig.Panel.TrySaveLoadedAsset(out error), error);
        Assert.False(rig.Panel.IsDirty);

        Assert.True(Prop<string>(rig, "asset/name").TrySetValue("Third"));
        Assert.Equal("Third", rig.Asset.Name);
        Assert.True(Stack().CanUndo);
        Stack().Undo();
        Assert.Equal("Other", rig.Asset.Name);
        Assert.Equal("Other", Prop<string>(rig, "asset/name").GetValue());
        Assert.False(rig.Panel.IsDirty);
    }

    [Fact]
    public void The_Flipbook_Row_Rows_Edit_Refuse_And_Clear_The_Row_Keys_Through_The_History()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string rendering = "emitters/emitter0/rendering/";
        Assert.True(Prop<int>(rig, rendering + "flipbookcolumns").TrySetValue(4));
        Assert.True(Prop<int>(rig, rendering + "flipbookrows").TrySetValue(3));
        Assert.True(Prop<int>(rig, rendering + "flipbookframes").TrySetValue(8));

        // Eight frames do not fit in a row of four: single row is refused and the emitter is unchanged.
        Assert.False(Prop<ParticleFlipbookAnimation>(rig, rendering + "flipbookanimation").TrySetValue(ParticleFlipbookAnimation.SingleRow));
        Assert.Equal(ParticleFlipbookAnimation.WholeSheet, rig.Emitter(0).GetOrAddModule<FlipbookModule>().Animation);

        Assert.True(Prop<int>(rig, rendering + "flipbookframes").TrySetValue(4));
        Assert.True(Prop<ParticleFlipbookAnimation>(rig, rendering + "flipbookanimation").TrySetValue(ParticleFlipbookAnimation.SingleRow));
        Assert.True(Prop<int>(rig, rendering + "flipbookrow").TrySetValue(7));
        Assert.Equal(2, rig.Emitter(0).GetOrAddModule<FlipbookModule>().Row);
        Assert.True(Prop<ParticleFlipbookRowMode>(rig, rendering + "flipbookrowmode").TrySetValue(ParticleFlipbookRowMode.Random));
        Assert.Equal((ParticleFlipbookRowMode.Random, 0), (rig.Emitter(0).GetOrAddModule<FlipbookModule>().RowMode, rig.Emitter(0).GetOrAddModule<FlipbookModule>().Row));
        Assert.True(panel.TrySaveLoadedAsset(out string? error), error);

        // Leaving single row clears the row keys, which the format refuses outside it.
        Assert.True(Prop<ParticleFlipbookAnimation>(rig, rendering + "flipbookanimation").TrySetValue(ParticleFlipbookAnimation.WholeSheet));
        FlipbookModule flipbook = rig.Emitter(0).GetOrAddModule<FlipbookModule>();
        Assert.Equal((ParticleFlipbookAnimation.WholeSheet, ParticleFlipbookRowMode.Fixed, 0), (flipbook.Animation, flipbook.RowMode, flipbook.Row));

        Stack().Undo();
        flipbook = rig.Emitter(0).GetOrAddModule<FlipbookModule>();
        Assert.Equal((ParticleFlipbookAnimation.SingleRow, ParticleFlipbookRowMode.Random), (flipbook.Animation, flipbook.RowMode));
        Assert.Equal(7, UndoAll());
        Assert.Equal(ParticleFlipbookAnimation.WholeSheet, rig.Emitter(0).GetOrAddModule<FlipbookModule>().Animation);
        Assert.Equal(1, rig.Emitter(0).GetOrAddModule<FlipbookModule>().Columns);
    }

    // ---- HDR colour keys (ADR-0397) ------------------------------------------------------------------------------

    private static IEnumerable<T> Descendants<T>(MGElement element)
        where T : MGElement
    {
        foreach (MGElement child in element.GetVisualTreeChildren(true, true))
        {
            if (child is T match)
            {
                yield return match;
            }

            foreach (T nested in Descendants<T>(child))
            {
                yield return nested;
            }
        }
    }

    [Fact]
    public void A_Colour_Key_Is_Edited_With_The_Hdr_Picker_And_Keeps_Its_Intensity()
    {
        var rig = Open(emitterCount: 1);
        using var panel = rig.Panel;
        var gradient = new ColorGradient();
        gradient.AddColorKey(0.0f, new Color(255, 0, 0, 200), 2.0f);
        gradient.AddColorKey(1.0f, Color.White, 4.0f);
        gradient.AddAlphaKey(0.0f, 1.0f);
        new ParticleEmitterSettings(rig.Emitter(0)).ColorOverLifetime = gradient;
        panel.LoadAsset(rig.Asset, Path.Combine(_projectDirectory, "fire.particle"));
        const string row = "emitters/emitter0/curves/colorlifetime/editor";

        // The picker shows the colour times the intensity.
        var pickers = Descendants<Vector3ColorEditor>(CustomRow(rig, row)).ToArray();
        Assert.Equal(2, pickers.Length);
        Assert.Equal(new Vector3(2f, 0f, 0f), pickers[0].Value);
        Assert.Equal(new Vector3(4f, 4f, 4f), pickers[1].Value);

        // An edited value is split by its largest channel; the alpha of the key stays.
        pickers[0].Value = new Vector3(3f, 1.5f, 0f);
        ColorGradientKey edited = new ParticleEmitterSettings(rig.Emitter(0)).ColorOverLifetime.ColorKeys[0];
        Assert.Equal(3f, edited.Intensity);
        Assert.Equal(new Color(255, 128, 0, 200), edited.Color);
        Assert.Equal(0f, edited.Time);

        // Moving a key and adding one keep the intensity.
        Descendants<NumericField>(CustomRow(rig, row)).First(field => field.Label == "T").Value = 0.25f;
        ColorGradientKey moved = new ParticleEmitterSettings(rig.Emitter(0)).ColorOverLifetime.ColorKeys[0];
        Assert.Equal((0.25f, 3f, edited.Color), (moved.Time, moved.Intensity, moved.Color));
        rig.Panel.Inspector!.SearchText = "Color Lifetime";
        Layout(rig);
        Click(rig, Buttons(CustomRow(rig, row)).First(button => button.Content is MGTextBlock { Text: "Add Color" }));
        Assert.Equal(3, new ParticleEmitterSettings(rig.Emitter(0)).ColorOverLifetime.ColorKeys.Count);
        Assert.Equal(4f, new ParticleEmitterSettings(rig.Emitter(0)).ColorOverLifetime.ColorKeys[2].Intensity);

        // Each edit is one entry of the history.
        Assert.Equal(3, UndoAll());
        ColorGradientKey restored = new ParticleEmitterSettings(rig.Emitter(0)).ColorOverLifetime.ColorKeys[0];
        Assert.Equal((0f, 2f, new Color(255, 0, 0, 200)), (restored.Time, restored.Intensity, restored.Color));
    }

    [Theory]
    [InlineData(2f, 1f, 0.5f, 2f, 1f, 0.5f, 0.25f)]
    [InlineData(0.5f, 0.25f, 0f, 1f, 0.5f, 0.25f, 0f)]
    [InlineData(-1f, 0f, 0f, 1f, 0f, 0f, 0f)]
    [InlineData(100f, 50f, 0f, 100f, 1f, 0.5f, 0f)]
    public void An_Hdr_Value_Splits_Into_A_Colour_And_An_Intensity_By_Its_Largest_Channel(float r, float g, float b, float intensity, float baseR, float baseG, float baseB)
    {
        ParticleAssetInspectorPanel.SplitHdr(new Vector3(r, g, b), 77, out Color color, out float k);

        Assert.Equal(intensity, k);
        Assert.Equal(new Color((int)MathF.Round(baseR * 255f), (int)MathF.Round(baseG * 255f), (int)MathF.Round(baseB * 255f), 77), color);
        Assert.InRange(Vector3.Distance(Vector3.Max(new Vector3(r, g, b), Vector3.Zero), ParticleAssetInspectorPanel.HdrValue(new ColorGradientKey(0f, color, k))), 0f, 0.01f * k);
    }

    /// <summary>
    /// A key shown by the picker and committed without change keeps its light to the 8-bit level: every key of intensity 1 comes
    /// back the same, and a key whose colour times its intensity is a whole 8-bit colour, such as (96, 64, 24) × 2, comes back as
    /// that colour with the intensity 1.
    /// </summary>
    [Fact]
    public void A_Key_Committed_Without_Change_Keeps_Its_Light()
    {
        for (int level = 0; level <= 255; level++)
        {
            var key = new ColorGradientKey(0f, new Color(level, 255 - level, level / 2, 40), 1f);
            ParticleAssetInspectorPanel.SplitHdr(ParticleAssetInspectorPanel.HdrValue(key), key.Color.A, out Color color, out float intensity);
            Assert.Equal((key.Color, 1f), (color, intensity));
        }

        ParticleAssetInspectorPanel.SplitHdr(
            ParticleAssetInspectorPanel.HdrValue(new ColorGradientKey(0f, new Color(96, 64, 24, 255), 2f)), 255, out Color doubled, out float one);
        Assert.Equal((new Color(192, 128, 48, 255), 1f), (doubled, one));

        ParticleAssetInspectorPanel.SplitHdr(
            ParticleAssetInspectorPanel.HdrValue(new ColorGradientKey(0f, new Color(255, 128, 0, 255), 3f)), 255, out Color bright, out float three);
        Assert.Equal((new Color(255, 128, 0, 255), 3f), (bright, three));
    }
}
