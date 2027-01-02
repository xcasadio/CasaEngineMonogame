using CasaEngine.EditorServices.Particles;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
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

    private Rig Open(int emitterCount = 2, bool duplicateNames = false, string historyId = HistoryId, EmitterModuleType[]? modules = null, int width = 900)
    {
        var harness = ContentBrowserViewTestHarness.Create(width, 3000, surfaceHeight: 3000, surfaceWidth: Math.Max(640, width));
        var asset = new ParticleEffectAsset { Name = "Fire" };
        for (int index = 0; index < emitterCount; index++)
        {
            var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = duplicateNames ? "Flame" : $"Flame{index}" };
            emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.5f, CountMin = 2, CountMax = 4 });
            foreach (EmitterModuleType type in modules ?? [])
            {
                emitter.Modules.Add(type.Create());
            }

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

        hierarchy.Tree.SelectItem(hierarchy.Tree.Items[0]);
        Assert.True(first.Panel.Inspector!.Tree.TryFind("emitters/emitter0/name", out _));
        hierarchy.Tree.SelectItem(hierarchy.Tree.Items[1]);
        Assert.True(first.Panel.Inspector.Tree.TryFind("emitters/emitter1/name", out _));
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
        // The rig emitter holds particle, move, draw, rate, bursts: its bursts module is the fifth.
        panel.AddBurst(1, 4);
        Guid burst = panel.GetBurstId(1, 4, 1);
        var emitter = panel.Selection.GetId("emitters/emitter1");
        Assert.NotEqual(Guid.Empty, burst);
        Assert.True(panel.Selection.Select(burst));

        panel.RemoveEmitter(0);
        Assert.Equal(emitter, panel.Selection.GetId("emitters/emitter0"));
        Assert.Equal(burst, panel.GetBurstId(0, 4, 1));
        panel.RemoveBurst(0, 4, 0);
        Assert.Equal(burst, panel.GetBurstId(0, 4, 0));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(burst, panel.GetBurstId(0, 4, 1));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(burst, panel.GetBurstId(1, 4, 1));
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(burst, panel.GetBurstId(0, 4, 1));
        Assert.Equal(burst, panel.Selection.SelectedId);
    }

    [Fact]
    public void A_Command_Reads_A_Decimal_Comma_And_An_Integer_Refuses_It()
    {
        var rig = Open();
        using var panel = rig.Panel;

        Assert.True(panel.TryApplyPropertyValue("emitter0.duration", "1,5", out var error), error);
        Assert.Equal(1.5f, panel.LoadedAsset.Emitters[0].Duration);
        int max = panel.LoadedAsset.Emitters[0].MaxParticles;
        Assert.False(panel.TryApplyPropertyValue("emitter0.max_particles", "1,5", out _));
        Assert.Equal(max, panel.LoadedAsset.Emitters[0].MaxParticles);
    }

    [Fact]
    public void A_Command_Sets_The_Simulation_Space_As_One_Undoable_Entry()
    {
        var rig = Open();
        using var panel = rig.Panel;

        Assert.True(panel.TryApplyPropertyValue("emitter0.simulation_space", "World", out var error), error);
        Assert.Equal(ParticleSimulationSpace.World, panel.LoadedAsset.Emitters[0].SimulationSpace);
        Assert.False(panel.TryApplyPropertyValue("emitter0.simulationspace", "1", out _));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(ParticleSimulationSpace.Local, panel.LoadedAsset.Emitters[0].SimulationSpace);
    }

    [Fact]
    public void Replacing_A_Gradient_By_Preset_Does_Not_Retarget_A_Selected_Key()
    {
        var rig = Open(modules: [EmitterModuleType.ColorOverLife]);
        using var panel = rig.Panel;
        string gradient = Resolve(rig, "emitters/emitter0/color_over_life/gradient")!;
        string firstColor = gradient + "/color0";
        Guid previousKey = panel.Selection.GetId(firstColor);
        Assert.NotEqual(Guid.Empty, previousKey);
        Assert.True(panel.Selection.Select(previousKey));

        Assert.True(panel.TryApplyPropertyValue(ModuleAddress(rig, EmitterModuleType.ColorOverLife, "gradient"), "fire", out var error), error);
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
        var rig = Open(modules: [EmitterModuleType.ColorOverLife]);
        using var panel = rig.Panel;

        Assert.Equal(["White", "Spark", "Ember", "Reset"], PresetLabels(rig, "particle/start_color"));
        Assert.Equal(["White", "Fire", "Smoke", "Magic", "Spark", "Ember", "Reset"], PresetLabels(rig, "color_over_life/gradient"));
    }

    private static string[] PresetLabels(Rig rig, string setting)
    {
        Assert.True(rig.Panel.Selection.Select(IdOf(rig, "emitters/emitter0/" + setting)));
        Layout(rig);
        return Buttons(CustomRow(rig, $"emitters/emitter0/{setting}/editor"))
            .Select(button => button.Content is MGTextBlock text ? text.Text : null)
            .Where(label => label is "White" or "Fire" or "Smoke" or "Magic" or "Spark" or "Ember" or "Reset")
            .ToArray()!;
    }

    [Theory]
    [InlineData("fire")]
    [InlineData("smoke")]
    [InlineData("magic")]
    [InlineData("magicblue")]
    [InlineData("Fire")]
    [InlineData("Magic Blue")]
    public void SetProperty_Refuses_A_Start_Gradient_That_Is_Transparent_At_Birth(string value)
    {
        var rig = Open();
        using var panel = rig.Panel;
        ColorGradient before = rig.Emitter(0).FindModule<ParticleModule>().StartColor;

        Assert.False(panel.TryApplyPropertyValue(ModuleAddress(rig, EmitterModuleType.Particle, "start_color"), value, out string error));

        Assert.Contains("color_over_life", error);
        Assert.Contains(value, error);
        Assert.Same(before, rig.Emitter(0).FindModule<ParticleModule>().StartColor);
        Assert.False(panel.IsDirty);
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));
    }

    [Theory]
    [InlineData("particle", "start_color", "spark")]
    [InlineData("particle", "start_color", "ember")]
    [InlineData("particle", "start_color", "white")]
    [InlineData("particle", "color", "255,0,0")]
    [InlineData("color_over_life", "gradient", "fire")]
    public void SetProperty_Keeps_The_Other_Gradient_Values(string type, string key, string value)
    {
        var rig = Open(modules: [EmitterModuleType.ColorOverLife]);
        using var panel = rig.Panel;
        EmitterModuleType module = EmitterModuleType.All.Single(candidate => candidate.Key == type);

        Assert.True(panel.TryApplyPropertyValue(ModuleAddress(rig, module, key), value, out string error), error);
    }

    private static string ModuleAddress(Rig rig, EmitterModuleType type, string key)
        => $"emitter0.modules[{rig.Emitter(0).Modules.FindIndex(module => module.Type == type)}].{key}";

    /// <summary>
    /// The Inspector shows the effect, one emitter or one module. This selects the view of an address and gives the id of its row:
    /// <c>emitters/emitterN/moduleKey/setting</c> names the first module of that type, <c>emitters/emitterN/row</c> a row of the
    /// emitter, anything else a row of the effect. Null when the emitter has no such module.
    /// </summary>
    private static string? Resolve(Rig rig, string address)
    {
        string[] segments = address.Split('/');
        string view = "";
        if (segments.Length > 1 && segments[0] == "emitters" && segments[1].StartsWith("emitter", StringComparison.Ordinal))
        {
            view = segments[0] + "/" + segments[1];
            int emitter = int.Parse(segments[1]["emitter".Length..]);
            EmitterModuleType? type = segments.Length > 2 ? EmitterModuleType.All.FirstOrDefault(entry => entry.Key == segments[2]) : null;
            if (type != null)
            {
                int module = rig.Emitter(emitter).Modules.FindIndex(entry => entry.Type == type);
                if (module < 0)
                {
                    return null;
                }

                segments[2] = "module" + module;
                view += "/" + segments[2];
            }
        }

        string selected = rig.Panel.Selection.SelectedPath ?? "";
        bool shown = view.Length == 0
            ? !selected.StartsWith("emitters/", StringComparison.Ordinal)
            : selected == view || (selected.StartsWith(view + "/", StringComparison.Ordinal)
                && (view.Contains("/module", StringComparison.Ordinal) || !selected.Contains("/module", StringComparison.Ordinal)));
        if (!shown)
        {
            Assert.True(rig.Panel.Selection.Select(view.Length == 0 ? Guid.Empty : rig.Panel.Selection.GetId(view)), view);
        }

        return string.Join('/', segments);
    }

    private static Guid IdOf(Rig rig, string address) => rig.Panel.Selection.GetId(Resolve(rig, address)!);

    private static bool Has(Rig rig, string address)
        => Resolve(rig, address) is { } id && rig.Panel.Inspector!.Tree.TryFind(id, out _);

    private static IInspectorProperty<T> Prop<T>(Rig rig, string address)
        => InspectorAdoptionAssert.Property<T>(rig.Panel.Inspector!, Resolve(rig, address)!);

    private static InspectorNode FindNode(Rig rig, string address)
    {
        string? id = Resolve(rig, address);
        Assert.NotNull(id);
        Assert.True(rig.Panel.Inspector!.Tree.TryFind(id, out InspectorNode node), $"No node '{id}' for '{address}'.");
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
    public void The_Inspector_Shows_The_Selected_Effect_Emitter_Or_Module_In_One_Inspector_Control()
    {
        var rig = Open();
        using var panel = rig.Panel;

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(rig.Content);
        Assert.Same(panel.Inspector, inspector);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(rig.Content);
        Assert.True(inspector.IsSearchBoxVisible);

        // Nothing selected: the effect, its seed and its problems.
        Assert.Equal(new[] { "asset", "parameters", "emitters", "problems" }, InspectorAdoptionAssert.CategoryIds(inspector));
        Assert.Equal("Fire", Prop<string>(rig, "asset/name").GetValue());
        Assert.IsType<MGButton>(CustomRow(rig, "emitters/add"));
        Assert.False(inspector.Tree.TryFind("emitters/emitter0", out _));

        // An emitter: its own settings and sub-emitters, no module.
        Assert.Equal("2. Flame1", FindNode(rig, "emitters/emitter1").DisplayName);
        Assert.Equal(new[] { "emitters" }, InspectorAdoptionAssert.CategoryIds(inspector));
        Assert.IsType<MGButton>(CustomRow(rig, "emitters/emitter1/remove"));
        Assert.Equal("Flame1", Prop<string>(rig, "emitters/emitter1/name").GetValue());
        Assert.True(Prop<bool>(rig, "emitters/emitter1/enabled").GetValue());
        Assert.Equal(100000d, Prop<int>(rig, "emitters/emitter1/maxparticles").Metadata.Maximum);
        Assert.Equal(0.01f, (float)Prop<float>(rig, "emitters/emitter1/duration").Metadata.Minimum!);
        Assert.False(inspector.Tree.TryFind("emitters/emitter1/module3", out _));

        // A module: only its rows.
        Assert.Equal(Guid.Empty, Prop<Guid>(rig, "emitters/emitter1/draw/texture_asset_id").GetValue());
        Assert.False(inspector.Tree.TryFind("emitters/emitter1/name", out _));
        Assert.IsType<Vector2>(Prop<Vector2>(rig, "emitters/emitter1/particle/size_min").GetValue());
        Assert.IsType<Color>(Prop<Color>(rig, "emitters/emitter1/particle/color").GetValue());
        Assert.NotNull(CustomRow(rig, "emitters/emitter1/particle/start_color/editor"));
        Assert.Equal(0.5f, Prop<float>(rig, "emitters/emitter1/bursts/bursts/burst0/time").GetValue());
        Assert.Equal(4, Prop<int>(rig, "emitters/emitter1/bursts/bursts/burst0/max").GetValue());
        Assert.IsType<MGButton>(CustomRow(rig, "emitters/emitter1/bursts/bursts/add"));
        Assert.False(panel.IsDirty);
    }

    [Fact]
    public void Every_Setting_Of_Every_Module_Has_A_Row()
    {
        var rig = Open(emitterCount: 1);
        using var panel = rig.Panel;
        ParticleEmitterDefinition emitter = rig.Emitter(0);
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        foreach (EmitterModuleType type in EmitterModuleType.All)
        {
            if (!emitter.Modules.Any(module => module.Type == type))
            {
                emitter.Modules.Add(type.Create());
            }
        }

        panel.LoadAsset(rig.Asset, Path.Combine(_projectDirectory, "fire.particle"));
        var missing = new List<string>();
        foreach (EmitterModule module in rig.Emitter(0).Modules)
        {
            foreach (EmitterModuleSetting setting in module.Type.Settings)
            {
                // Rows that only a mode reads are covered by the tests of their mode.
                if (setting.Key is "mesh_alignment" or "length_scale" or "speed_scale" or "stretch_front_color" or "stretch_back_color"
                    or "angular_retention" or "width_axis" or "axis" or "rest_speed")
                {
                    continue;
                }

                string row = $"emitters/emitter0/{module.Type.Key}/{setting.Key}";
                bool ranged = setting.ValueType == typeof(FloatRange) || setting.ValueType == typeof(Vector2Range)
                    || setting.ValueType == typeof(Vector3Range);
                if (!Has(rig, ranged ? row + "_min" : row) || (ranged && !Has(rig, row + "_max")))
                {
                    missing.Add(row);
                }
            }
        }

        Assert.Empty(missing);
        Assert.False(panel.IsDirty);
    }

    [Fact]
    public void System_Overview_Shows_The_Stack_And_Shares_The_Selection_With_The_Inspector()
    {
        var rig = Open(duplicateNames: true, modules: [EmitterModuleType.Vortex]);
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
        Assert.Equal(new[]
            {
                "Emission", "Rate", "Bursts", "Birth", "Particle", "Update", "Forces", "Vortex", "Move", "Move", "Drawing", "Draw",
            },
            second.Rows.Select(row => row.Label));
        var items = second.Rows.Where(row => row.Kind == SystemOverviewCanvas.RowKind.Item).ToArray();
        Assert.Equal(new[] { "10 /s", "1 burst", "always there", "1 m/s²", "always there", "Billboard, Alpha" }, items.Select(row => row.Summary));
        Assert.Equal(new bool?[] { true, true, null, true, null, null }, items.Select(row => row.Checked));
        Assert.Equal(new[] { false, false, true, false, true, true }, items.Select(row => row.IsFixed));

        rig.Harness.Window.SetContent(graphContent);
        rig.Harness.AdvanceFrame(16);
        rig.Harness.AdvanceFrame(32);
        var vortex = items[3];
        ClickGraph(vortex.Id, 48);
        Assert.Equal(vortex.Id, panel.Selection.SelectedId);
        Assert.NotNull(panel.SelectedForce);
        Assert.True(panel.Inspector.Tree.TryFind("emitters/emitter1/module5/center", out _));
        Assert.Same(hierarchy.Tree.Items[1], hierarchy.Tree.SelectedItem);
        Assert.Equal(second.Id, timeline.Timeline.ViewState.SelectedTrackId);

        hierarchy.Tree.SelectItem(hierarchy.Tree.Items[0]);
        Assert.True(panel.Selection.IsSelectedOrAncestor(graph.Nodes[0].Id));
        Assert.True(panel.Inspector.Tree.TryFind("emitters/emitter0/name", out _));
        timeline.Timeline.SetSelectedItemId(panel.GetBurstId(1, 4, 0), notify: true);
        Assert.True(panel.Selection.IsSelectedOrAncestor(items[1].Id));
        Assert.True(panel.Inspector.Tree.TryFind("emitters/emitter1/module4/bursts/burst0", out _));
        ClickGraph(panel.Selection.GetId("asset"), 144);
        Assert.Null(timeline.Timeline.ViewState.SelectedTrackId);
        Assert.Null(hierarchy.Tree.SelectedItem);
        Assert.True(panel.Inspector.Tree.TryFind("problems/state", out _));
        Assert.False(panel.IsDirty);

        // The checkbox switches the module off and on, each an entry of the history.
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());
        ClickCheckbox(vortex.Id, 176);
        Assert.False(rig.Emitter(1).FindModule<VortexModule>().Enabled);
        var off = Assert.Single(graph.Nodes[1].Rows, row => row.Id == vortex.Id);
        Assert.Equal((false, "off"), (off.Checked!.Value, off.Summary));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(rig.Emitter(1).FindModule<VortexModule>().Enabled);
        Assert.False(panel.IsDirty);
        Assert.Equal(second.Id, graph.Nodes[1].Id);
        timeline.SetDocument(null);
        hierarchy.SetSelection(null);

        Point FindGraph(Func<Point, bool> matches)
        {
            var bounds = graph.ActualLayoutBounds;
            for (int y = bounds.Top + 1; y < bounds.Bottom; y += 2)
            {
                for (int x = bounds.Left + 1; x < bounds.Right; x += 2)
                {
                    var point = new Point(x, y);
                    if (matches(point))
                    {
                        return point;
                    }
                }
            }

            Assert.Fail("No such point in the graph.");
            return default;
        }

        void ClickAt(Point point, int time)
            => rig.Harness.Click(time, graph.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, point));

        // The right half of a row has no control.
        void ClickGraph(Guid id, int time)
            => ClickAt(FindGraph(point => graph.HitTest(point) == id && point.X > graph.ActualLayoutBounds.Center.X), time);

        void ClickCheckbox(Guid id, int time)
        {
            // The checkbox is at the left of its row: the first points of the row, from the left, are around it.
            Point left = FindGraph(point => graph.HitTest(point) == id);
            ClickAt(FindGraph(point => graph.HitTest(point) == id && point.X >= left.X + 12 * RowScale() && point.X <= left.X + 18 * RowScale()
                && point.Y >= left.Y + 9 * RowScale()), time);
        }

        float RowScale()
        {
            Point first = FindGraph(point => graph.HitTest(point) == second.Id);
            int width = 0;
            while (graph.HitTest(new Point(first.X + width, first.Y)) == second.Id)
            {
                width++;
            }

            return width / 328f;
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
        Assert.True(Prop<float>(first, "emitters/emitter1/startdelay").TrySetValue(0.25f));
        EditorHistoryService.Current.Clear(Context);
        EditorHistoryService.Current.SetActiveContext(Context);

        var panel = new ParticleTimelinePanel(first.Harness.Window);
        panel.SetDocument(firstPanel);
        var timeline = panel.Timeline;
        Guid emitterId = firstPanel.Selection.Entries[1].Id;
        Guid burstId = firstPanel.GetBurstId(1, 4, 0);
        var cycle = timeline.FindItem(emitterId)!;
        Assert.Equal(TimelineTimeUnit.Seconds, timeline.Model!.TimeUnit);
        Assert.Equal(0.25f, cycle.StartTime);
        Assert.Equal("Cycle (repeats)", cycle.DisplayName);
        Assert.Equal(0.75f, timeline.FindItem(burstId)!.StartTime);
        Assert.Equal(4, timeline.Model.Items.Count);

        timeline.SetSelectedItemId(burstId, notify: true);
        Assert.Equal(emitterId, firstPanel.Selection.SelectedEntryId);
        Assert.True(firstPanel.Inspector.IsExpanded(FindNode(first, "emitters/emitter1/bursts/bursts/burst0")));
        timeline.CommitDraggedItemTime(burstId, 0.125f);
        timeline.CommitDraggedItemResize(emitterId, 0.25f, 0.25f);
        Assert.False(EditorHistoryService.Current.Undo());

        timeline.CommitDraggedItemTime(burstId, cycle.StartTime + cycle.Duration);
        Assert.Equal(cycle.Duration, first.Emitter(1).GetOrAddModule<BurstsModule>().Bursts[0].Time);
        Assert.True(Prop<int>(first, "emitters/emitter1/bursts/bursts/burst0/max").TrySetValue(9));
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

        Assert.True(panel.Selection.Select(panel.GetEmitterId(0)));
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
            // Enough keys for the curve to need the scroll bar.
            var curve = new FloatCurve();
            for (int key = 0; key < 20; key++)
            {
                curve.AddKey(key / 19f, 1f);
            }

            emitter.GetOrAddModule<SizeOverLifeModule>().Curve = curve;
            asset.Emitters.Add(emitter);
        }

        panel.LoadAsset(asset, Path.Combine(_projectDirectory, "scroll.particle"));
        var rig = new Rig { Harness = harness, Panel = panel, Content = content };
        var inspector = panel.Inspector!;
        Assert.True(panel.Selection.Select(IdOf(rig, "emitters/emitter0/size_over_life/curve")));
        preview.PausePreview();
        Assert.Contains("Preview Playback: Paused", panel.GetAutomationStateSnapshot());
        harness.AdvanceFrame(16, Point.Zero);
        harness.AdvanceFrame(32, Point.Zero);

        var curveEditor = CustomRow(rig, "emitters/emitter0/size_over_life/curve/editor");
        var valueField = curveEditor.GetVisualTreeChildren(true, true).OfType<MGWrapPanel>()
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
        const string id = "emitters/emitter1/startdelay";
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

    private static readonly EmitterModuleType[] MeshModules =
        [EmitterModuleType.AddVelocity, EmitterModuleType.MeshRotation, EmitterModuleType.Gravity, EmitterModuleType.Ground];

    [Fact]
    public void Mesh_Gravity_And_Collision_Settings_Round_Trip_Through_Each_History_Entry()
    {
        var rig = Open(emitterCount: 1, modules: MeshModules);
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/";
        var checkAfterReload = new List<Action>();

        Edit("space", ParticleSimulationSpace.World);
        Edit("gravity/acceleration", new Vector3(1, -8, 2));
        Edit("draw/render_mode", ParticleRenderMode.Mesh);
        Assert.False(panel.TrySaveLoadedAsset(out string? error));
        Assert.Contains("requires a static model", error);
        Edit("draw/model_asset_id", Guid.NewGuid());
        Edit("ground/ground_height", -0.5f);
        Edit("ground/restitution", 0.5f);
        Edit("ground/tangential_retention", 0.8f);
        Edit("ground/contact_limit", 3);

        foreach (string grid in new[] { "mesh_rotation/yaw_degrees", "add_velocity/x_grid", "add_velocity/y_grid",
            "add_velocity/z_grid", "ground/jitter_x", "ground/jitter_y", "ground/jitter_z" })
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
        var rig = Open(emitterCount: 1, modules: MeshModules);
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/";
        Set("space", ParticleSimulationSpace.World);
        AssertVersion();
        foreach (string feature in new[] { "ground", "mesh_rotation/yaw_degrees", "add_velocity/x_grid" })
        {
            Set(feature + "/enabled", false);
            AssertVersion();
            Set(feature + "/enabled", true);
            AssertVersion();
        }

        Set("draw/render_mode", ParticleRenderMode.Mesh);
        Set("draw/model_asset_id", Guid.NewGuid());
        AssertVersion();
        Set("draw/render_mode", ParticleRenderMode.Billboard);
        Assert.Equal(Guid.Empty, rig.Emitter(0).FindModule<DrawModule>().ModelAssetId);
        AssertVersion();

        void Set<T>(string row, T value) => Assert.True(Prop<T>(rig, prefix + row).TrySetValue(value));
        void AssertVersion()
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            var json = JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle")));
            Assert.Equal(ParticleEffectAsset.ModuleStackVersion, json.Value<int>("version"));
            Assert.Equal(ParticleEffectAsset.ModuleStackVersion, json.Value<int>("schema_version"));
        }
    }

    [Fact]
    public void Collision_Rest_Speed_Keeps_Explicit_Zero_Separate_From_Automatic()
    {
        var rig = Open(emitterCount: 1, modules: [EmitterModuleType.Ground]);
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/ground/";
        Assert.True(Prop<ParticleSimulationSpace>(rig, "emitters/emitter0/space").TrySetValue(ParticleSimulationSpace.World));
        Assert.False(Prop<bool>(rig, prefix + "override_rest_speed").GetValue());
        Assert.True(Prop<bool>(rig, prefix + "override_rest_speed").TrySetValue(true));
        Assert.Equal(0f, Prop<float>(rig, prefix + "rest_speed").GetValue());
        AssertSaved(0f);

        var restSpeed = Prop<float>(rig, prefix + "rest_speed");
        Assert.False(restSpeed.TrySetValue(float.NaN));
        Assert.Contains("finite", restSpeed.ErrorMessage);
        Assert.True(restSpeed.TrySetValue(0.05f));
        Stack().Undo();
        Assert.Equal(0f, rig.Emitter(0).FindModule<GroundModule>().RestSpeed);
        Stack().Redo();
        Assert.Equal(0.05f, rig.Emitter(0).FindModule<GroundModule>().RestSpeed);

        AssertSaved(0.05f);
        Assert.True(panel.ReloadFromDisk());
        Assert.Equal(0.05f, Prop<float>(rig, prefix + "rest_speed").GetValue());
        Assert.True(Prop<bool>(rig, prefix + "override_rest_speed").TrySetValue(false));
        Assert.Null(rig.Emitter(0).FindModule<GroundModule>().RestSpeed);
        Stack().Undo();
        Assert.Equal(0.05f, rig.Emitter(0).FindModule<GroundModule>().RestSpeed);
        Stack().Redo();
        AssertSaved(null);
        Assert.True(panel.ReloadFromDisk());
        Assert.False(Prop<bool>(rig, prefix + "override_rest_speed").GetValue());

        void AssertSaved(float? speed)
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            var json = JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle")));
            Assert.Equal(ParticleEffectAsset.ModuleStackVersion, json.Value<int>("version"));
            Assert.Equal(speed, (float?)json.SelectToken("emitters[0].modules[?(@.type == 'ground')].rest_speed"));
        }
    }

    [Fact]
    public void Billboard_Pivot_Is_Undoable_Persists_And_Resets_When_Switching_To_Mesh()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/draw/";
        var pivot = new Vector2(-0.25f, -0.5f);
        Assert.False(Prop<Vector2>(rig, prefix + "billboard_pivot").TrySetValue(new Vector2(float.NaN, 0f)));
        Assert.True(Prop<Vector2>(rig, prefix + "billboard_pivot").TrySetValue(pivot));
        Stack().Undo();
        Assert.Equal(Vector2.Zero, rig.Emitter(0).FindModule<DrawModule>().BillboardPivot);
        Stack().Redo();
        Assert.Equal(pivot, rig.Emitter(0).FindModule<DrawModule>().BillboardPivot);
        AssertSaved(pivot);
        Assert.True(panel.ReloadFromDisk());
        Assert.Equal(pivot, Prop<Vector2>(rig, prefix + "billboard_pivot").GetValue());

        Assert.True(Prop<ParticleRenderMode>(rig, prefix + "render_mode").TrySetValue(ParticleRenderMode.Mesh));
        Assert.Equal(Vector2.Zero, rig.Emitter(0).FindModule<DrawModule>().BillboardPivot);
        Stack().Undo();
        Assert.Equal(pivot, rig.Emitter(0).FindModule<DrawModule>().BillboardPivot);
        Assert.True(Prop<Vector2>(rig, prefix + "billboard_pivot").TrySetValue(Vector2.Zero));
        AssertSaved(Vector2.Zero);
        Assert.True(panel.ReloadFromDisk());
        Assert.Equal(Vector2.Zero, Prop<Vector2>(rig, prefix + "billboard_pivot").GetValue());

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
        var rig = Open(emitterCount: 1, modules: MeshModules);
        using var panel = rig.Panel;
        const string prefix = "emitters/emitter0/";
        string[] meshRows =
        {
            "draw/mesh_alignment", "ground/angular_retention",
        };
        Edit("space", ParticleSimulationSpace.World);
        AssertMeshRows(false);

        Edit("draw/render_mode", ParticleRenderMode.Mesh);
        AssertMeshRows(true);
        Edit("draw/model_asset_id", Guid.NewGuid());
        AssertSaved();
        Edit("mesh_rotation/rotation_degrees_max", new Vector3(90, 0, 45));
        // A bound that crosses the other one brings it along, axis by axis.
        Edit("mesh_rotation/rotation_degrees_min", new Vector3(120, -30, 10));
        Assert.Equal(new Vector3Range(new Vector3(120, -30, 10), new Vector3(120, 0, 45)), Emitter().GetOrAddModule<MeshRotationModule>().RotationDegrees);
        Edit("mesh_rotation/angular_velocity_min", new Vector3(-360, -180, 0));
        Edit("mesh_rotation/angular_velocity_max", new Vector3(360, 180, 0));
        Edit("mesh_rotation/angular_damping", 0.5f);
        Edit("ground/angular_retention", 0.6f);
        Edit("draw/mesh_alignment", ParticleMeshAlignment.Velocity);
        const string curve = prefix + "mesh_rotation/angular_velocity_over_lifetime";
        Assert.True(panel.Selection.Select(IdOf(rig, curve)));
        Layout(rig);
        Click(rig, Buttons(CustomRow(rig, curve + "/editor")).Single(button => button.Content is MGTextBlock { Text: "Fade Out" }));
        AssertSettings(true);
        AssertSaved();

        Assert.True(Prop<ParticleRenderMode>(rig, prefix + "draw/render_mode").TrySetValue(ParticleRenderMode.Billboard));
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
            => Assert.All(meshRows, row => Assert.Equal(shown, Has(rig, prefix + row)));

        void AssertSaved()
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            Assert.Equal(ParticleEffectAsset.ModuleStackVersion, JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle"))).Value<int>("version"));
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
        const string prefix = "emitters/emitter0/draw/";
        AssertRows(false);
        Edit("render_mode", ParticleRenderMode.StretchedBillboard);
        AssertRows(true);
        AssertSaved();
        Edit("length_scale", 5f);
        Edit("speed_scale", 0.05f);
        Edit("stretch_front_color", new Color(255, 240, 200, 128));
        Edit("stretch_back_color", new Color(0, 0, 255, 0));
        Edit("billboard_pivot", new Vector2(0f, 0.5f));
        Assert.True(Prop<float>(rig, prefix + "speed_scale").TrySetValue(-1f));
        Assert.Equal(0f, rig.Emitter(0).FindModule<DrawModule>().SpeedScale);
        Stack().Undo();
        AssertSettings(true);
        AssertSaved();

        Assert.True(Prop<ParticleRenderMode>(rig, prefix + "render_mode").TrySetValue(ParticleRenderMode.Billboard));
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
            => Assert.All(new[] { "length_scale", "speed_scale", "stretch_front_color", "stretch_back_color" }, row => Assert.Equal(shown, Has(rig, prefix + row)));

        void AssertSaved()
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            Assert.Equal(ParticleEffectAsset.ModuleStackVersion, JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle"))).Value<int>("version"));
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
        var rig = Open(emitterCount: 1, modules: [EmitterModuleType.Ground]);
        using var panel = rig.Panel;
        Assert.True(Prop<ParticleSimulationSpace>(rig, "emitters/emitter0/space").TrySetValue(ParticleSimulationSpace.World));
        const string prefix = "emitters/emitter0/ground/";
        Check("restitution", 1.5f, 1f);
        Check("restitution", -1f, 0f);
        Check("tangential_retention", 2f, 1f);
        Check("contact_limit", -5, 0);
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
        Assert.True(Prop<ParticleBlendMode>(rig, "emitters/emitter0/draw/blend_mode").TrySetValue(ParticleBlendMode.Subtractive));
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
        const string prefix = "emitters/emitter0/draw/";
        Assert.True(Prop<ParticleRenderMode>(rig, prefix + "render_mode").TrySetValue(ParticleRenderMode.Mesh));
        Assert.True(Prop<Guid>(rig, prefix + "model_asset_id").TrySetValue(Guid.NewGuid()));
        var problems = Assert.IsType<MGTextBlock>(CustomRow(rig, "problems/state"));
        Assert.Equal("Preview not checked", problems.Text);

        Assert.True(panel.TryApplyPropertyValue(ModuleAddress(rig, EmitterModuleType.Draw, "blend_mode"), "Multiply", out string error), error);
        Assert.Same(problems, CustomRow(rig, "problems/state"));
        Assert.Contains("Alpha, Additive or Subtractive", problems.Text);
        Assert.True(panel.TryApplyPropertyValue(ModuleAddress(rig, EmitterModuleType.Draw, "blend_mode"), "Additive", out error), error);
        Assert.Equal("Preview not checked", problems.Text);
    }

    [Fact]
    public void A_Trail_Is_Added_Edited_Saved_And_Removed_Through_The_History()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string group = "emitters/emitter0/ribbon";
        Assert.True(Prop<int>(rig, "emitters/emitter0/maxparticles").TrySetValue(5000));
        AssertRows(false);
        Assert.True(panel.AddModule(0, EmitterModuleType.Ribbon));
        Stack().Undo();
        AssertRows(false);
        Stack().Redo();
        AssertRows(true);
        // 16 points for 5000 particles would be above the budget.
        Assert.Equal(13, Trail().MaxPoints);
        Assert.Equal(65000, Prop<int>(rig, group + "/total_points").GetValue());
        Assert.True(Prop<int>(rig, group + "/total_points").IsReadOnly);
        AssertVersion();
        Edit("die_with_particle", false);
        Assert.Contains("65536", Prop<int>(rig, group + "/total_points").ErrorMessage);
        Assert.False(panel.TrySaveLoadedAsset(out _));
        Stack().Undo();
        Assert.True(string.IsNullOrEmpty(Prop<int>(rig, group + "/total_points").ErrorMessage));

        Edit("lifetime_seconds", 0.25f);
        Edit("min_vertex_distance", 0.2f);
        Edit("max_points", 8);
        Edit("width", 0.4f);
        Edit("texture_asset_id", Guid.Parse("6f0a3f52-1f0e-4a57-9c7d-2d0c6c1b0003"));
        Edit("texture_mode", RibbonTextureMode.RepeatPerSegment);
        Assert.False(Has(rig, group + "/width_axis"));
        Edit("alignment", RibbonAlignment.Axis);
        Edit("width_axis", Vector3.UnitX);
        Assert.False(Prop<Vector3>(rig, group + "/width_axis").TrySetValue(Vector3.Zero));
        Edit("jitter", 0.1f);
        Edit("jitter_interval_seconds", 0.05f);
        Assert.False(Has(rig, group + "/smoothing_length"));
        Edit("smoothing", true);
        // 8 points for 5000 particles leave no place for two pieces between them.
        Assert.Equal(2, Trail().Smoothing.MaxSubdivisions);
        Assert.Contains("65536", Prop<int>(rig, group + "/total_points").ErrorMessage);
        Stack().Undo();
        Assert.Null(Trail().Smoothing);
        Assert.Equal(40000, Prop<int>(rig, group + "/total_points").GetValue());
        Assert.True(Prop<int>(rig, "emitters/emitter0/maxparticles").TrySetValue(1000));
        Edit("smoothing", true);
        Assert.Equal(8, Trail().Smoothing.MaxSubdivisions);
        Assert.Equal(64000, Prop<int>(rig, group + "/total_points").GetValue());
        Edit("smoothing_length", 0.02f);
        Edit("smoothing_subdivisions", 4);
        Edit("inherit_particle_color", false);
        Edit("draw_particle", false);
        Assert.True(Prop<float>(rig, group + "/width").TrySetValue(-1f));
        Assert.True(Trail().Width > 0f);
        Stack().Undo();
        ClickCurve("Fade Out");
        AssertSettings();
        AssertVersion();

        panel.RemoveModule(0, rig.Emitter(0).Modules.FindIndex(module => module is RibbonModule));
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
            => Assert.All(new[] { "lifetime_seconds", "max_points", "total_points", "width", "width_over_trail", "color_over_trail" },
                row => Assert.Equal(shown, Has(rig, group + "/" + row)));

        void ClickCurve(string preset)
        {
            Assert.True(panel.Selection.Select(IdOf(rig, group + "/width_over_trail")));
            Layout(rig);
            Click(rig, Buttons(CustomRow(rig, group + "/width_over_trail/editor")).Single(button => button.Content is MGTextBlock { Text: var text } && text == preset));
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
            Assert.Equal(ParticleEffectAsset.ModuleStackVersion, JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle"))).Value<int>("version"));
        }
    }

    [Fact]
    public void Forces_Are_Added_Edited_Ordered_And_Removed_Through_The_History()
    {
        var rig = Open();
        using var panel = rig.Panel;
        Assert.True(panel.AddModule(0, EmitterModuleType.Attraction));
        Assert.Equal(ParticleForceType.Attraction, Assert.Single(Forces()).ForceType);
        AssertVersion();
        Stack().Undo();
        Assert.Empty(Forces());
        AssertVersion();
        Stack().Redo();

        // An attraction from a point has no axis to edit; a vortex has nothing but its axis.
        const string attraction = "emitters/emitter0/attraction";
        Assert.False(Has(rig, attraction + "/axis"));
        Edit(attraction + "/from", ParticleForceOrigin.Axis);
        Assert.True(Has(rig, attraction + "/axis"));

        Assert.True(panel.AddModule(0, EmitterModuleType.Orbit));
        const string orbit = "emitters/emitter0/orbit";
        Assert.False(Has(rig, orbit + "/from"));
        Edit(orbit + "/center", new Vector3(1, 2, 3));
        Edit(orbit + "/axis", new Vector3(0, 0, -2));
        Assert.False(Prop<Vector3>(rig, orbit + "/axis").TrySetValue(Vector3.Zero));
        Assert.Equal(new Vector3(0, 0, -2), rig.Emitter(0).FindModule<OrbitModule>().Axis);
        Edit(orbit + "/strength_max", 90f);
        Edit(orbit + "/strength_min", -30f);
        Assert.Equal(new FloatRange(-30f, 90f), rig.Emitter(0).FindModule<OrbitModule>().Strength);
        // A bound that crosses the other one brings it along.
        Edit(orbit + "/strength_min", 120f);
        Assert.Equal(FloatRange.Constant(120f), rig.Emitter(0).FindModule<OrbitModule>().Strength);

        ClickCurve(orbit, "Fade Out");
        Assert.Equal(0f, rig.Emitter(0).FindModule<OrbitModule>().OverLifetime.Evaluate(1f));
        Stack().Undo();
        Assert.Equal(1f, rig.Emitter(0).FindModule<OrbitModule>().OverLifetime.Evaluate(1f));
        Stack().Redo();

        // An orbit is not in the group of the forces: it cannot pass the attraction. Two attractions can be exchanged.
        int orbitIndex = IndexOf<OrbitModule>();
        panel.MoveModule(0, orbitIndex, -1);
        Assert.Equal(new[] { ParticleForceType.Attraction, ParticleForceType.Orbit }, Forces().Select(force => force.ForceType));
        int first = IndexOf<AttractionModule>();
        panel.DuplicateModule(0, first);
        Assert.Equal(new[] { ParticleForceType.Attraction, ParticleForceType.Attraction, ParticleForceType.Orbit }, Forces().Select(force => force.ForceType));
        Assert.Equal(ParticleForceOrigin.Axis, Forces()[1].From);
        Assert.NotSame(Forces()[0].OverLifetime, Forces()[1].OverLifetime);
        Forces()[1].From = ParticleForceOrigin.Point;

        Guid copy = panel.GetModuleId(0, first + 1);
        Assert.Equal(copy, panel.Selection.SelectedId);
        panel.MoveModule(0, first + 1, -1);
        Assert.Equal(copy, panel.GetModuleId(0, first));
        Assert.Equal(copy, panel.Selection.SelectedId);
        Assert.Same(Forces()[0], panel.SelectedForce);
        Assert.Equal(ParticleForceOrigin.Point, Forces()[0].From);
        Assert.True(panel.Selection.Select(panel.Selection.GetId($"emitters/emitter0/module{first}/over_lifetime")));
        Assert.Same(Forces()[0], panel.SelectedForce);
        Assert.True(panel.Selection.Select(panel.GetEmitterId(0)));
        Assert.Null(panel.SelectedForce);

        Stack().Undo();
        Assert.Equal(ParticleForceOrigin.Axis, Forces()[0].From);
        Stack().Redo();

        Assert.True(panel.Selection.Select(panel.GetModuleId(0, first)));
        Click(rig, Buttons(CustomRow(rig, $"emitters/emitter0/attraction/actions")).Single(button => button.Content is MGTextBlock { Text: "Remove" }));
        Assert.Equal(new[] { ParticleForceType.Attraction, ParticleForceType.Orbit }, Forces().Select(force => force.ForceType));
        AssertVersion();
        Assert.True(panel.ReloadFromDisk());
        OrbitModule saved = rig.Emitter(0).FindModule<OrbitModule>();
        Assert.Equal((new Vector3(1, 2, 3), new Vector3(0, 0, -2)), (saved.Center, saved.Axis));
        Assert.Equal(0f, saved.OverLifetime.Evaluate(1f));

        List<ForceModule> Forces() => rig.Emitter(0).Modules.OfType<ForceModule>().ToList();

        int IndexOf<TModule>() => rig.Emitter(0).Modules.FindIndex(module => module is TModule);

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
            Assert.True(panel.Selection.Select(IdOf(rig, force + "/over_lifetime")));
            Layout(rig);
            Click(rig, Buttons(CustomRow(rig, force + "/over_lifetime/editor")).Single(button => button.Content is MGTextBlock { Text: var text } && text == preset));
        }

        void AssertVersion()
        {
            Assert.True(panel.TrySaveLoadedAsset(out string? error), error);
            Assert.Equal(ParticleEffectAsset.ModuleStackVersion, JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle"))).Value<int>("version"));
        }
    }

    [Fact]
    public void A_Directional_Force_Is_Edited_Undone_Saved_And_Read_Back()
    {
        var rig = Open(modules: [EmitterModuleType.Directional]);
        using var panel = rig.Panel;
        const string first = "emitters/emitter0/directional";
        Assert.False(Has(rig, first + "/center"));
        Assert.False(Has(rig, first + "/from"));
        Assert.Equal("local", (string?)SavedForce()["space"]);
        Assert.Null(SavedForce()["center"]);
        Edit(first + "/space", ParticleSimulationSpace.World);
        Assert.Equal("world", (string?)SavedForce()["space"]);
        Stack().Undo();
        Assert.Equal("local", (string?)SavedForce()["space"]);
        Stack().Redo();
        Edit(first + "/axis", new Vector3(0, 0, -2));
        Assert.False(Prop<Vector3>(rig, first + "/axis").TrySetValue(Vector3.Zero));
        Edit(first + "/strength_max", 6f);
        Edit(first + "/strength_min", 4f);
        Assert.True(panel.Selection.Select(IdOf(rig, first + "/over_lifetime")));
        Layout(rig);
        Click(rig, Buttons(CustomRow(rig, first + "/over_lifetime/editor")).Single(button => button.Content is MGTextBlock { Text: "Fade Out" }));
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
            Assert.True(panel.TrySaveLoadedAsset(out string? error, force: true), error);
            JObject file = JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "fire.particle")));
            Assert.Equal(ParticleEffectAsset.ModuleStackVersion, file.Value<int>("version"));
            return file.SelectToken("emitters[0].modules[?(@.type == 'directional')]")!;
        }
    }

    [Fact]
    public void Removed_Rule_Drops_The_Ids_From_The_File_But_Keeps_Them_Across_Undo()
    {
        var rig = Open();
        using var panel = rig.Panel;
        const string group = "emitters/emitter0/subemitters";
        Assert.True(Prop<ParticleSimulationSpace>(rig, "emitters/emitter1/space").TrySetValue(ParticleSimulationSpace.World));
        Assert.True(panel.Selection.Select(IdOf(rig, group)));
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
            Assert.Equal(ParticleEffectAsset.ModuleStackVersion, json.Value<int>("version"));
            foreach (var emitter in Assert.IsType<JArray>(json["emitters"]))
            {
                Assert.Equal(written, emitter["emitter_id"] != null);
            }
        }
    }

    [Fact]
    public void SubEmitter_Target_Tracks_Identity_And_Removing_The_Target_Is_Undoable()
    {
        var rig = Open(emitterCount: 4);
        using var panel = rig.Panel;
        const string group = "emitters/emitter0/subemitters";
        const string rule = group + "/rule0";
        Assert.False(Has(rig, group + "/add"));
        for (int index = 1; index <= 2; index++)
        {
            Assert.True(Prop<ParticleSimulationSpace>(rig, $"emitters/emitter{index}/space").TrySetValue(ParticleSimulationSpace.World));
        }
        Assert.True(panel.Selection.Select(panel.GetEmitterId(0)));
        Layout(rig);
        Click(rig, CustomRow(rig, group + "/add"));
        Guid firstTarget = Assert.Single(rig.Emitter(0).SubEmitters).TargetEmitterId;
        Assert.Equal(rig.Emitter(1).EmitterId, firstTarget);
        Assert.False(Has(rig, "emitters/emitter1/subemitters/add"));
        Assert.True(Has(rig, "emitters/emitter1/subemitters/requirements"));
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
        Assert.Empty(rig.Emitter(0).SubEmitters);
        Assert.Empty(rig.Asset.Validate());
        Assert.True(panel.TrySaveLoadedAsset(out error), error);
        Stack().Undo();
        Assert.Equal(target, rig.Emitter(1).EmitterId);
        Assert.Equal(new ParticleSubEmitterRule(ParticleEventKind.Contact, target, 3), Assert.Single(rig.Emitter(0).SubEmitters));
        Assert.Empty(rig.Asset.Validate());
        Stack().Redo();
        Assert.Single(rig.Asset.Emitters, emitter => emitter.EmitterId == rig.Emitter(0).EmitterId);
        Assert.Empty(rig.Emitter(0).SubEmitters);
    }

    [Fact]
    public void Removing_An_Emitter_Removes_The_Sub_Emitter_Rules_That_Target_It()
    {
        var rig = Open(emitterCount: 2);
        ParticleEmitterDefinition target = rig.Emitter(1);
        target.SimulationSpace = ParticleSimulationSpace.World;
        target.EmitterId = Guid.NewGuid();
        rig.Emitter(0).EmitterId = Guid.NewGuid();
        rig.Emitter(0).SubEmitters.Add(new ParticleSubEmitterRule(ParticleEventKind.Birth, target.EmitterId, 1));

        rig.Panel.RemoveEmitter(1);

        Assert.Empty(rig.Emitter(0).SubEmitters);
        Assert.Contains("1 sub-emitter rule(s)", rig.Panel.StatusMessage);
        AssertEditsAndSaves(rig);
        UndoAll();
        Assert.Equal(2, rig.Asset.Emitters.Count);
        Assert.Single(rig.Emitter(0).SubEmitters);
    }

    [Fact]
    public void A_Change_The_Suspended_History_Refuses_Is_Not_Applied()
    {
        var rig = Open();
        int before = rig.Emitter(0).MaxParticles;
        EditorHistoryService.Current.IsSuspended = true;
        try
        {
            rig.Panel.TryApplyPropertyValue("emitter0.max_particles", (before + 7).ToString(), out _);
            rig.Panel.RemoveEmitter(1);
        }
        finally
        {
            EditorHistoryService.Current.IsSuspended = false;
        }

        Assert.Equal(before, rig.Emitter(0).MaxParticles);
        Assert.Equal(2, rig.Asset.Emitters.Count);
        Assert.False(rig.Panel.IsDirty);
        Assert.False(EditorHistoryService.Current.TryGet(Context, out var stack) && stack.CanUndo);
    }

    private static int ModuleIndex(Rig rig, EmitterModuleType type) => rig.Emitter(0).Modules.FindIndex(module => module.Type == type);

    private static ParticleParameterBinding Binding(Rig rig, EmitterModuleType type, string key)
        => rig.Emitter(0).Modules[ModuleIndex(rig, type)].Bindings[key];

    private static void Bind(Rig rig, EmitterModuleType type, string key, string parameter, ParticleBindingMode mode = ParticleBindingMode.Multiply)
        => Assert.Null(rig.Panel.SetBinding(0, ModuleIndex(rig, type), key, parameter, mode));

    [Fact]
    public void A_Parameter_Is_Added_Bound_Renamed_And_Removed_Each_As_One_History_Entry()
    {
        var rig = Open();
        using var panel = rig.Panel;

        Assert.Null(panel.AddParameter(out string name));
        Assert.Equal("param1", name);
        Bind(rig, EmitterModuleType.Rate, "rate", "param1");
        Bind(rig, EmitterModuleType.Particle, "size", "param1");
        Assert.Null(panel.RenameParameter("param1", "density"));

        Assert.Equal("density", Assert.Single(rig.Asset.Parameters).Name);
        Assert.Equal("density", Binding(rig, EmitterModuleType.Rate, "rate").Parameter);
        Assert.Equal("density", Binding(rig, EmitterModuleType.Particle, "size").Parameter);
        Stack().Undo();
        Assert.Equal("param1", Assert.Single(rig.Asset.Parameters).Name);
        Assert.Equal("param1", Binding(rig, EmitterModuleType.Rate, "rate").Parameter);
        Assert.Equal("param1", Binding(rig, EmitterModuleType.Particle, "size").Parameter);
        Stack().Redo();

        Assert.Contains("Rate / Rate", panel.RemoveParameter("density"));
        Assert.Contains("Particle / Size", panel.StatusMessage);
        Assert.Single(rig.Asset.Parameters);

        Assert.Null(panel.SetBinding(0, ModuleIndex(rig, EmitterModuleType.Rate), "rate", null, ParticleBindingMode.Multiply));
        Assert.Null(panel.SetBinding(0, ModuleIndex(rig, EmitterModuleType.Particle), "size", null, ParticleBindingMode.Multiply));
        Assert.Null(panel.RemoveParameter("density"));
        Assert.Empty(rig.Asset.Parameters);
        AssertEditsAndSaves(rig);
        UndoAll();
        Assert.Empty(rig.Asset.Parameters);
        Assert.Empty(rig.Emitter(0).Modules[ModuleIndex(rig, EmitterModuleType.Rate)].Bindings);
    }

    [Fact]
    public void A_Change_The_Effect_Could_Not_Hold_Is_Refused_And_Leaves_It_Alone()
    {
        var rig = Open();
        using var panel = rig.Panel;
        Assert.Null(panel.AddParameter(out _, requested: "power"));
        Assert.Null(panel.AddParameter(out _, requested: "other"));
        Bind(rig, EmitterModuleType.Rate, "rate", "power", ParticleBindingMode.Replace);
        int entries = UndoCount();

        Assert.NotNull(panel.RenameParameter("power", "two words"));
        Assert.NotNull(panel.RenameParameter("power", "other"));
        Assert.Contains("already has", panel.StatusMessage);
        Assert.Contains("Rate / Rate", panel.SetParameterType("power", ParticleParameterType.Color));
        Assert.NotNull(panel.SetBinding(0, ModuleIndex(rig, EmitterModuleType.Particle), "size", "power", ParticleBindingMode.Replace));
        Assert.NotNull(panel.SetBinding(0, ModuleIndex(rig, EmitterModuleType.Particle), "size", "nobody", ParticleBindingMode.Multiply));

        Assert.Equal("power", rig.Asset.Parameters[0].Name);
        Assert.Equal(ParticleParameterType.Number, rig.Asset.Parameters[0].Type);
        Assert.Equal(entries, UndoCount());
    }

    [Fact]
    public void Removing_A_Bound_Module_Warns_Of_The_Link_That_Goes()
    {
        var rig = Open(modules: [EmitterModuleType.Gravity]);
        using var panel = rig.Panel;
        Assert.Null(panel.AddParameter(out _, requested: "weight"));
        Bind(rig, EmitterModuleType.Gravity, "acceleration", "weight");

        Assert.True(panel.TryRemoveModuleAt(0, ModuleIndex(rig, EmitterModuleType.Gravity), out string warning, out string error), error);

        Assert.Contains("'weight'", warning);
        Assert.Contains("read by no setting", warning);
        Assert.Contains("'weight'", panel.StatusMessage);
        Assert.Empty(rig.Emitter(0).Modules.Where(module => module.Type == EmitterModuleType.Gravity));
        Stack().Undo();
        Assert.Equal("weight", Binding(rig, EmitterModuleType.Gravity, "acceleration").Parameter);
    }

    [Fact]
    public void A_Preview_Value_Is_Neither_Saved_Nor_Undone()
    {
        var rig = Open();
        using var panel = rig.Panel;
        Assert.Null(panel.AddParameter(out _, requested: "density"));
        AssertEditsAndSaves(rig);
        int entries = UndoCount();
        Assert.True(panel.Selection.Select(panel.Selection.GetId("asset")));

        Assert.True(Prop<float>(rig, "parameters/parameter0/trial").TrySetValue(3f));

        Assert.Equal(ParticleParameterValue.From(3f), panel.TrialValues["density"]);
        Assert.False(panel.IsDirty);
        Assert.Equal(entries, UndoCount());
        Assert.Equal(1f, rig.Asset.Parameters[0].DefaultNumber);
        Assert.True(Prop<float>(rig, "parameters/parameter0/trial").TrySetValue(1f));
        Assert.Empty(panel.TrialValues);
    }

    [Fact]
    public void The_Version_Shown_Is_The_One_A_Save_Writes()
    {
        var rig = Open();
        using var panel = rig.Panel;
        Assert.EndsWith("Version: 11", panel.SourceText);
        Assert.Null(panel.AddParameter(out _, requested: "density"));
        Assert.EndsWith("Version: 12", panel.SourceText);
        Stack().Undo();
        Assert.EndsWith("Version: 11", panel.SourceText);
    }

    [Fact]
    public void A_Preview_Value_Follows_Undo_Of_A_Rename_Or_Of_A_Type_Change()
    {
        var rig = Open();
        using var panel = rig.Panel;
        Assert.Null(panel.AddParameter(out _, requested: "density"));
        Assert.True(panel.Selection.Select(panel.Selection.GetId("asset")));
        Assert.True(Prop<float>(rig, "parameters/parameter0/trial").TrySetValue(3f));

        Assert.Null(panel.RenameParameter("density", "flow"));
        Assert.Equal(3f, Prop<float>(rig, "parameters/parameter0/trial").GetValue());
        Stack().Undo();
        Assert.Equal(3f, Prop<float>(rig, "parameters/parameter0/trial").GetValue());

        Assert.Null(panel.SetParameterType("density", ParticleParameterType.Vector));
        Assert.Equal(Vector3.One * 0f, Prop<Vector3>(rig, "parameters/parameter0/trial").GetValue() - rig.Asset.Parameters[0].DefaultVector);
        Stack().Undo();
        Assert.Equal(3f, Prop<float>(rig, "parameters/parameter0/trial").GetValue());

        Bind(rig, EmitterModuleType.Rate, "rate", "density");
        Assert.NotNull(panel.SetParameterType("density", ParticleParameterType.Color));
        Assert.Equal(3f, Prop<float>(rig, "parameters/parameter0/trial").GetValue());

        // A new parameter that takes a name left behind starts without a trial value.
        Assert.Null(panel.AddParameter(out _, requested: "flow"));
        Assert.Equal(rig.Asset.Parameters[1].DefaultNumber, Prop<float>(rig, "parameters/parameter1/trial").GetValue());
    }

    [Fact]
    public void A_Refused_Choice_Of_Parameter_Leaves_The_List_On_The_Real_Link()
    {
        var rig = Open();
        using var panel = rig.Panel;
        Assert.Null(panel.AddParameter(out _, requested: "a"));
        Assert.Null(panel.AddParameter(out _, requested: "b"));
        Bind(rig, EmitterModuleType.Rate, "rate", "a");
        var combo = Assert.IsType<MGComboBox<string>>(CustomRow(rig, "emitters/emitter0/rate/rate_parameter"));

        EditorHistoryService.Current.IsSuspended = true;
        try
        {
            combo.SelectedItem = "b";
        }
        finally
        {
            EditorHistoryService.Current.IsSuspended = false;
        }

        Assert.Equal("a", Binding(rig, EmitterModuleType.Rate, "rate").Parameter);
        Assert.Equal("a", combo.SelectedItem);
    }

    [Fact]
    public void The_Rows_Of_A_Parameter_And_Of_A_Bound_Setting_Are_Shown()
    {
        var rig = Open();
        using var panel = rig.Panel;
        Assert.False(Has(rig, "emitters/emitter0/rate/rate_parameter"));
        Assert.Null(panel.AddParameter(out _, requested: "density"));

        Assert.True(Has(rig, "parameters/add"));
        Assert.True(Prop<string>(rig, "parameters/parameter0/name").TrySetValue("amount"));
        Assert.Equal("amount", rig.Asset.Parameters[0].Name);
        Assert.True(Prop<bool>(rig, "parameters/parameter0/has_max").TrySetValue(true));
        Assert.True(Prop<float>(rig, "parameters/parameter0/max").TrySetValue(4f));
        Assert.Equal(4f, rig.Asset.Parameters[0].Maximum);
        Assert.False(Prop<string>(rig, "parameters/parameter0/name").TrySetValue("two words"));

        Assert.True(Has(rig, "emitters/emitter0/rate/rate_parameter"));
        Assert.False(Has(rig, "emitters/emitter0/rate/rate_mode"));
        Bind(rig, EmitterModuleType.Rate, "rate", "amount");
        Assert.True(Prop<ParticleBindingMode>(rig, "emitters/emitter0/rate/rate_mode").TrySetValue(ParticleBindingMode.Replace));
        Assert.Equal(ParticleBindingMode.Replace, Binding(rig, EmitterModuleType.Rate, "rate").Mode);
    }

    [Fact]
    public void The_Addresses_Of_Parameters_And_Bindings_Are_Set_And_Survive_A_Save()
    {
        var rig = Open();
        using var panel = rig.Panel;
        Assert.True(panel.TryAddParameterByName("push", "vector", out string error), error);
        Assert.True(panel.TryAddParameterByName("density", "number", out error), error);
        string rate = ModuleAddress(rig, EmitterModuleType.Rate, "bindings.rate");

        foreach ((string address, string value) in new[]
        {
            ("parameters[0].default", """{"x":1,"y":2,"z":3}"""), ("parameters[1].default", "2"), ("parameters[1].min", "0"),
            ("parameters[1].max", "4"), ("parameters[1].name", "flow"), (rate, """{"parameter":"flow","mode":"replace"}"""),
        })
        {
            Assert.True(panel.TryApplyPropertyValue(address, value, out error), $"{address}: {error}");
        }

        foreach ((string address, string value) in new[]
        {
            ("parameters[1].min", "9"), ("parameters[0].min", "1"), ("parameters[1].default", "\"much\""), ("parameters[2].name", "x"),
            ("parameters[1].type", "2"), (rate, """{"mode":"multiply"}"""), (rate, """{"parameter":"flow","mode":"add"}"""),
        })
        {
            Assert.False(panel.TryApplyPropertyValue(address, value, out _), address);
        }

        Assert.False(panel.TryAddParameterByName("flow", "number", out _));
        Assert.False(panel.TryAddParameterByName("y", "texture", out _));
        Assert.False(panel.TryRemoveParameterByName("flow", out error));
        AssertEditsAndSaves(rig);
        Assert.True(panel.ReloadFromDisk());
        Assert.Equal(new Vector3(1f, 2f, 3f), rig.Asset.Parameters[0].DefaultVector);
        Assert.Equal((2f, 0f, 4f), (rig.Asset.Parameters[1].DefaultNumber, rig.Asset.Parameters[1].Minimum, rig.Asset.Parameters[1].Maximum));
        Assert.Equal(new ParticleParameterBinding("flow", ParticleBindingMode.Replace), Binding(rig, EmitterModuleType.Rate, "rate"));
        Assert.True(panel.TryApplyPropertyValue(ModuleAddress(rig, EmitterModuleType.Rate, "bindings.rate"), "null", out error), error);
        Assert.True(panel.TryRemoveParameterByName("flow", out error), error);
    }

    private static int UndoCount()
    {
        if (!EditorHistoryService.Current.TryGet(Context, out var stack))
        {
            return 0;
        }

        int count = 0;
        while (stack.CanUndo)
        {
            stack.Undo();
            count++;
        }

        for (int index = 0; index < count; index++)
        {
            stack.Redo();
        }

        return count;
    }

    [Fact]
    public void A_Value_Edit_Is_One_History_Entry_That_Undo_And_Redo_Put_Back()
    {
        var rig = Open();
        Assert.True(Prop<float>(rig, "emitters/emitter0/duration").TrySetValue(7f));

        Assert.Equal(7f, rig.Emitter(0).Duration);
        Assert.True(rig.Panel.IsDirty);
        Assert.Equal("Set Duration", Stack().UndoDescription);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(new ParticleEmitterDefinition { Modules = { new RateModule() } }.Duration, rig.Emitter(0).Duration);
        Assert.False(rig.Panel.IsDirty);
        Assert.Equal(rig.Emitter(0).Duration, Prop<float>(rig, "emitters/emitter0/duration").GetValue());

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(7f, rig.Emitter(0).Duration);
        Assert.Equal(7f, Prop<float>(rig, "emitters/emitter0/duration").GetValue());
        Assert.True(rig.Panel.IsDirty);
    }

    [Fact]
    public void Every_Kind_Of_Row_Writes_The_Asset_And_The_Same_Value_Adds_Nothing()
    {
        var rig = Open(modules: [EmitterModuleType.Shape, EmitterModuleType.Flipbook]);

        Assert.True(Prop<float>(rig, "emitters/emitter0/duration").TrySetValue(rig.Emitter(0).Duration));
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));

        Assert.True(Prop<string>(rig, "asset/name").TrySetValue("Torch"));
        Assert.True(Prop<string>(rig, "emitters/emitter0/name").TrySetValue("Core"));
        Assert.True(Prop<bool>(rig, "emitters/emitter0/looping").TrySetValue(!rig.Emitter(0).Looping));
        Assert.True(Prop<int>(rig, "emitters/emitter0/maxparticles").TrySetValue(-4));
        Assert.True(Prop<float>(rig, "emitters/emitter0/rate/rate").TrySetValue(33f));
        Assert.True(Prop<ParticleShapeType>(rig, "emitters/emitter0/shape/shape_type").TrySetValue(ParticleShapeType.Sphere));
        Assert.True(Prop<float>(rig, "emitters/emitter0/particle/lifetime_min").TrySetValue(0.4f));
        Assert.True(Prop<Vector2>(rig, "emitters/emitter0/particle/size_max").TrySetValue(new Vector2(3f, 5f)));
        Assert.True(Prop<Color>(rig, "emitters/emitter0/particle/color").TrySetValue(new Color(10, 20, 30, 255)));
        Guid texture = Guid.NewGuid();
        Assert.True(Prop<Guid>(rig, "emitters/emitter0/draw/texture_asset_id").TrySetValue(texture));
        Assert.True(Prop<int>(rig, "emitters/emitter0/flipbook/columns").TrySetValue(4));
        Assert.True(Prop<float>(rig, "emitters/emitter0/bursts/bursts/burst0/time").TrySetValue(0.25f));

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
        var rig = Open(modules: [EmitterModuleType.Shape, EmitterModuleType.AddVelocity, EmitterModuleType.Damping]);
        const string shape = "emitters/emitter0/shape/";
        const string particle = "emitters/emitter0/particle/";
        const string velocity = "emitters/emitter0/add_velocity/";
        const string damping = "emitters/emitter0/damping/";

        // Every row starts at the default of the field, which the file does not write.
        Assert.Equal(360f, Prop<float>(rig, shape + "arc_degrees").GetValue());
        Assert.Equal(0.01f, (float)Prop<float>(rig, shape + "arc_degrees").Metadata.Minimum!);
        Assert.Equal(360d, Prop<float>(rig, shape + "arc_degrees").Metadata.Maximum);
        Assert.Equal(Vector3.Zero, Prop<Vector3>(rig, shape + "rotation_degrees").GetValue());
        Assert.False(Prop<bool>(rig, shape + "direction_from_angle").GetValue());
        Assert.Equal(Vector3.Zero, Prop<Vector3>(rig, velocity + "velocity_min").GetValue());
        Assert.Equal(Vector3.Zero, Prop<Vector3>(rig, velocity + "velocity_max").GetValue());
        Assert.Equal(Vector3.Zero, Prop<Vector3>(rig, damping + "damping").GetValue());
        Assert.False(Prop<bool>(rig, particle + "uniform_size").GetValue());
        Assert.False(rig.Panel.IsDirty);

        Assert.True(Prop<float>(rig, shape + "arc_degrees").TrySetValue(140f));
        Assert.True(Prop<Vector3>(rig, shape + "rotation_degrees").TrySetValue(new Vector3(90f, 0f, 0f)));
        Assert.True(Prop<bool>(rig, shape + "direction_from_angle").TrySetValue(true));
        Assert.True(Prop<Vector3>(rig, velocity + "velocity_max").TrySetValue(new Vector3(0f, 1.5f, 0f)));
        Assert.True(Prop<Vector3>(rig, velocity + "velocity_min").TrySetValue(new Vector3(0f, 0.5f, 0f)));
        Assert.True(Prop<Vector3>(rig, damping + "damping").TrySetValue(new Vector3(2.5f, -3f, 2.5f)));
        Assert.True(Prop<bool>(rig, particle + "uniform_size").TrySetValue(true));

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
        Assert.True(Prop<float>(rig, shape + "arc_degrees").TrySetValue(140f));
        Assert.True(Prop<float>(rig, shape + "arc_degrees").TrySetValue(900f));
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

    [Theory]
    [InlineData(320)]
    [InlineData(250)]
    public void Curve_And_Gradient_Editors_Wrap_So_That_Nothing_Is_Cut(int width)
    {
        var rig = Open(emitterCount: 1, modules: [EmitterModuleType.SizeOverLife, EmitterModuleType.ColorOverLife], width: width);
        foreach (string setting in new[] { "size_over_life/curve", "color_over_life/gradient" })
        {
            Assert.True(rig.Panel.Selection.Select(IdOf(rig, $"emitters/emitter0/{setting}")));
            Layout(rig);
            MGElement editor = CustomRow(rig, $"emitters/emitter0/{setting}/editor");

            MGElement[] controls = editor.TraverseVisualTree<MGElement>().Where(element => element is MGButton or NumericField).ToArray();

            Assert.NotEmpty(controls);
            Assert.All(controls, control => Assert.True(
                control.LayoutBounds.Width > 0 && control.ActualLayoutBounds.Width == control.LayoutBounds.Width && control.LayoutBounds.Right <= width,
                $"{setting}: {(control is MGButton { Content: MGTextBlock text } ? text.Text : control.GetType().Name)} is cut: {control.LayoutBounds}, shown {control.ActualLayoutBounds}"));
        }
    }

    [Fact]
    public void Curves_And_Gradients_Edit_Through_The_History_Too()
    {
        var rig = Open(modules: [EmitterModuleType.SizeOverLife, EmitterModuleType.ColorOverLife]);
        Assert.True(rig.Panel.Selection.Select(IdOf(rig, "emitters/emitter0/size_over_life/curve")));
        Layout(rig);
        MGElement curveEditor = CustomRow(rig, "emitters/emitter0/size_over_life/curve/editor");
        // Add Key, Constant, Fade In, Fade Out, ...
        MGButton fadeOut = Buttons(curveEditor).ElementAt(3);
        Click(rig, fadeOut);

        Assert.Equal("Set Curve", Stack().UndoDescription);
        var curveAfter = new ParticleEmitterSettings(rig.Emitter(0)).SizeOverLifetime;
        Assert.Equal(FloatCurve.FadeOut().Keys.Count, curveAfter.Keys.Count);

        Assert.True(rig.Panel.Selection.Select(IdOf(rig, "emitters/emitter0/color_over_life/gradient")));
        Layout(rig);
        MGElement gradientEditor = CustomRow(rig, "emitters/emitter0/color_over_life/gradient/editor");
        // White, Fire, ...
        MGButton fire = Buttons(gradientEditor).ElementAt(1);
        Click(rig, fire);
        Assert.Equal("Set Gradient", Stack().UndoDescription);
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

        Click(rig, CustomRow(rig, "emitters/emitter0/bursts/bursts/add"));
        Assert.Equal(2, rig.Emitter(0).GetOrAddModule<BurstsModule>().Bursts.Count);
        Assert.Equal("Burst 2", FindNode(rig, "emitters/emitter0/bursts/bursts/burst1").DisplayName);

        Click(rig, CustomRow(rig, "emitters/emitter0/bursts/bursts/burst0/remove"));
        Assert.Single(rig.Emitter(0).GetOrAddModule<BurstsModule>().Bursts);
        Assert.Equal(0f, rig.Emitter(0).GetOrAddModule<BurstsModule>().Bursts[0].Time);

        Click(rig, CustomRow(rig, "emitters/emitter0/remove"));
        Assert.Equal(new[] { "Flame1", "Emitter 3" }, rig.Asset.Emitters.Select(emitter => emitter.Name));
        Assert.False(Has(rig, "emitters/emitter2/name") && rig.Asset.Emitters.Count > 2);

        Assert.Equal(4, UndoAll());
        Assert.Equal(new[] { "Flame0", "Flame1" }, rig.Asset.Emitters.Select(emitter => emitter.Name));
        Assert.Single(rig.Emitter(0).GetOrAddModule<BurstsModule>().Bursts);
        Assert.Single(rig.Emitter(1).GetOrAddModule<BurstsModule>().Bursts);
        Assert.Equal(Guid.Empty, rig.Panel.Selection.GetId("emitters/emitter2"));
        Assert.False(rig.Panel.IsDirty);

        var stack = Stack();
        while (stack.CanRedo)
        {
            stack.Redo();
        }

        Assert.Equal(new[] { "Flame1", "Emitter 3" }, rig.Asset.Emitters.Select(emitter => emitter.Name));
    }

    [Fact]
    public void The_Last_Key_Of_A_Curve_Cannot_Be_Removed()
    {
        var rig = Open(emitterCount: 1, modules: [EmitterModuleType.SizeOverLife]);
        const string curve = "emitters/emitter0/size_over_life/curve/editor";

        Click(rig, Buttons(CustomRow(rig, curve)).Single(button => button.Content is MGTextBlock { Text: "Fade Out" }));
        Click(rig, RemoveButtons().First());
        MGButton last = Assert.Single(RemoveButtons());
        Assert.False(last.IsEnabled);
        Click(rig, last);

        Assert.Single(Curve().Keys);
        AssertEditsAndSaves(rig);

        IEnumerable<MGButton> RemoveButtons() => Buttons(CustomRow(rig, curve)).Where(button => button.Content is MGTextBlock { Text: "Remove" });
        FloatCurve Curve() => rig.Emitter(0).FindModule<SizeOverLifeModule>().Curve;
    }

    [Fact]
    public void A_Change_The_History_Cannot_Record_Is_Taken_Back()
    {
        var rig = Open(emitterCount: 1, modules: [EmitterModuleType.SizeOverLife]);
        int keys = rig.Emitter(0).FindModule<SizeOverLifeModule>().Curve.Keys.Count;

        rig.Panel.ApplyChange(() => rig.Emitter(0).FindModule<SizeOverLifeModule>().Curve = new FloatCurve(), "Curve");

        Assert.Equal(keys, rig.Emitter(0).FindModule<SizeOverLifeModule>().Curve.Keys.Count);
        Assert.False(rig.Panel.IsDirty);
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));
        AssertEditsAndSaves(rig);
    }

    [Fact]
    public void Every_Other_List_Can_Be_Emptied_And_The_Effect_Still_Saved()
    {
        var rig = Open(emitterCount: 1, modules: [EmitterModuleType.ColorOverLife]);
        const string gradient = "emitters/emitter0/color_over_life/gradient/editor";

        while (Buttons(CustomRow(rig, gradient)).FirstOrDefault(button => button.Content is MGTextBlock { Text: "Remove" }) is { } remove)
        {
            Assert.True(remove.IsEnabled);
            Click(rig, remove);
        }

        ColorGradient emptied = rig.Emitter(0).FindModule<ColorOverLifeModule>().Gradient;
        Assert.Equal((0, 0), (emptied.ColorKeys.Count, emptied.AlphaKeys.Count));
        rig.Panel.RemoveBurst(0, rig.Emitter(0).Modules.FindIndex(module => module is BurstsModule), 0);
        Assert.Empty(rig.Emitter(0).FindModule<BurstsModule>().Bursts);
        AssertEditsAndSaves(rig);

        rig.Panel.RemoveEmitter(0);
        Assert.Empty(rig.Asset.Emitters);
        Assert.True(rig.Panel.TrySaveLoadedAsset(out string error), error);
    }

    // A change of the emitter is still accepted, and the file is written and read again.
    private static void AssertEditsAndSaves(Rig rig)
    {
        Assert.True(rig.Panel.TryApplyPropertyValue("emitter0.max_particles", "77", out string error), error);
        Assert.Equal(77, rig.Emitter(0).MaxParticles);
        Assert.True(rig.Panel.TrySaveLoadedAsset(out error), error);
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
        var rig = Open(modules: [EmitterModuleType.Flipbook]);
        using var panel = rig.Panel;
        const string rendering = "emitters/emitter0/flipbook/";
        Assert.True(Prop<int>(rig, rendering + "columns").TrySetValue(4));
        Assert.True(Prop<int>(rig, rendering + "rows").TrySetValue(3));
        Assert.True(Prop<int>(rig, rendering + "frame_count").TrySetValue(8));

        // Eight frames do not fit in a row of four: single row is refused and the emitter is unchanged.
        Assert.False(Prop<ParticleFlipbookAnimation>(rig, rendering + "animation").TrySetValue(ParticleFlipbookAnimation.SingleRow));
        Assert.Equal(ParticleFlipbookAnimation.WholeSheet, rig.Emitter(0).GetOrAddModule<FlipbookModule>().Animation);

        Assert.True(Prop<int>(rig, rendering + "frame_count").TrySetValue(4));
        Assert.True(Prop<ParticleFlipbookAnimation>(rig, rendering + "animation").TrySetValue(ParticleFlipbookAnimation.SingleRow));
        Assert.True(Prop<int>(rig, rendering + "row").TrySetValue(7));
        Assert.Equal(2, rig.Emitter(0).GetOrAddModule<FlipbookModule>().Row);
        Assert.True(Prop<ParticleFlipbookRowMode>(rig, rendering + "row_mode").TrySetValue(ParticleFlipbookRowMode.Random));
        Assert.Equal((ParticleFlipbookRowMode.Random, 0), (rig.Emitter(0).GetOrAddModule<FlipbookModule>().RowMode, rig.Emitter(0).GetOrAddModule<FlipbookModule>().Row));
        Assert.True(panel.TrySaveLoadedAsset(out string? error), error);

        // Leaving single row clears the row keys, which the format refuses outside it.
        Assert.True(Prop<ParticleFlipbookAnimation>(rig, rendering + "animation").TrySetValue(ParticleFlipbookAnimation.WholeSheet));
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
        const string row = "emitters/emitter0/color_over_life/gradient/editor";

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
        rig.Panel.Inspector!.SearchText = "Gradient";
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
