using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Particles;
using CasaEngine.Tests.Serialization;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The actions of the editor on the module stack of an emitter (ADR-0656): add, duplicate, remove, switch off and move. Each is
/// one entry of the history, keeps the relative order of the modules it does not name, and a file that is only opened is left as
/// it is. The project path and the editor history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParticleStackEditingTests : IDisposable
{
    private const string HistoryId = "particle-stack-editing-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Particle, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-particle-stack-" + Guid.NewGuid().ToString("N"));

    public ParticleStackEditingTests()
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
        Directory.Delete(_projectDirectory, recursive: true);
    }

    private sealed record Rig(ContentBrowserViewTestHarness Harness, ParticleAssetInspectorPanel Panel, MGElement Content)
    {
        public ParticleEmitterDefinition Emitter => Panel.LoadedAsset!.Emitters[0];

        public string[] Keys => Emitter.Modules.Select(module => module.Type.Key + (module.Enabled ? "" : " off")).ToArray();

        public int IndexOf(EmitterModuleType type) => Emitter.Modules.FindIndex(module => module.Type == type);
    }

    [Fact]
    public void A_Command_Sets_Each_Kind_Of_Value_As_One_Entry()
    {
        var rig = Open(new RateModule(), new BurstsModule(), new GravityModule(), new SizeOverLifeModule());
        using var panel = rig.Panel;

        Set(rig, "emitter0.max_particles", "500");
        Set(rig, Address(rig, EmitterModuleType.Rate, "rate"), "25");
        Set(rig, Address(rig, EmitterModuleType.Particle, "lifetime"), "{\"min\":1,\"max\":2}");
        Set(rig, Address(rig, EmitterModuleType.Gravity, "acceleration"), "{\"x\":0,\"y\":-3,\"z\":0}");
        Set(rig, Address(rig, EmitterModuleType.Bursts, "bursts"), "[{\"time\":0.5,\"count_min\":2,\"count_max\":3}]");
        Set(rig, Address(rig, EmitterModuleType.SizeOverLife, "curve"), "FadeOut");
        Set(rig, Address(rig, EmitterModuleType.Gravity, "enabled"), "false");

        Assert.Equal(500, rig.Emitter.MaxParticles);
        Assert.Equal(25f, rig.Emitter.FindModule<RateModule>().Rate);
        Assert.Equal(new FloatRange(1f, 2f), rig.Emitter.FindModule<ParticleModule>().Lifetime);
        Assert.Equal(new Vector3(0f, -3f, 0f), rig.Emitter.FindModule<GravityModule>().Acceleration);
        Assert.Equal(3, Assert.Single(rig.Emitter.FindModule<BurstsModule>().Bursts).CountMax);
        Assert.Equal(2, rig.Emitter.FindModule<SizeOverLifeModule>().Curve.Keys.Count);
        Assert.False(rig.Emitter.FindModule<GravityModule>().Enabled);

        Stack().Undo();
        Assert.True(rig.Emitter.FindModule<GravityModule>().Enabled);
    }

    /// <summary>Every setting of every module type has an address that takes the value the file writes for it.</summary>
    [Fact]
    public void A_Command_Takes_Every_Setting_As_The_File_Writes_It()
    {
        foreach (EmitterModuleType type in EmitterModuleType.All)
        {
            EditorHistoryService.Current.Remove(Context);
            var emitter = new ParticleEmitterDefinition { Name = "Flame", SimulationSpace = ParticleSimulationSpace.World };
            if (!type.IsFixed)
            {
                emitter.Modules.Add(type.Create());
            }

            var rig = Open(new ParticleEffectAsset { Name = "Fire", Emitters = { emitter } });
            using var panel = rig.Panel;
            JObject written = EmitterModuleStackEditing.Write(rig.Emitter.Modules[rig.IndexOf(type)]);
            foreach (EmitterModuleSetting setting in type.Settings)
            {
                // Read in Single Row only.
                if (written[setting.Key] is not { } value || setting.Key == "row_mode")
                {
                    continue;
                }

                string text = value.Type == JTokenType.String ? value.Value<string>() : value.ToString(Newtonsoft.Json.Formatting.None);
                Assert.True(panel.TryApplyPropertyValue(Address(rig, type, setting.Key), text, out string error), $"{type.Key}.{setting.Key}: {error}");
            }

            Assert.False(panel.IsDirty, type.Key);
        }
    }

    [Theory]
    [InlineData("emitter0.max_particles", "0")]
    [InlineData("emitter0.max_particles", "2147483647")]
    [InlineData("emitter0.duration", "NaN")]
    [InlineData("emitter0.looping", "maybe")]
    [InlineData("emitter0.rate", "1")]
    [InlineData("emitter1.name", "x")]
    [InlineData("rate", "1")]
    [InlineData("asset.rate", "1")]
    [InlineData("emitter0.modules[12].rate", "1")]
    [InlineData("emitter0.modules[3].rate", "100001")]
    [InlineData("emitter0.modules[3].rate", "-1")]
    [InlineData("emitter0.modules[3].rate", "many")]
    [InlineData("emitter0.modules[3].speed", "1")]
    [InlineData("emitter0.modules[0].enabled", "false")]
    [InlineData("emitter0.modules[0].lifetime", "{\"min\":2,\"max\":1}")]
    [InlineData("emitter0.modules[0].lifetime", "{\"min\":1,\"max\":2,\"mid\":1}")]
    [InlineData("emitter0.modules[2].blend_mode", "7")]
    [InlineData("emitter0.modules[2].texture_asset_id", "9f2b6a1e-0000-4000-8000-000000000001")]
    [InlineData("emitter0.modules[2].billboard_pivot", "{\"x\":1}")]
    public void A_Command_That_Cannot_Apply_Names_The_Address_And_Changes_Nothing(string address, string value)
    {
        // particle, move, draw, then the rate module at 3.
        var rig = Open(new RateModule());
        using var panel = rig.Panel;
        string before = ParticleAssetEditing.Capture(panel.LoadedAsset);

        Assert.False(panel.TryApplyPropertyValue(address, value, out string error));

        Assert.Contains(address, error);
        Assert.Equal(before, ParticleAssetEditing.Capture(panel.LoadedAsset));
        Assert.False(panel.IsDirty);
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));
    }

    [Theory]
    [InlineData("max_particles")]
    [InlineData("duration")]
    [InlineData("simulation_space")]
    public void An_Emitter_Setting_Without_Its_Emitter_Is_Refused_With_The_Right_Address(string address)
    {
        var rig = Open();
        using var panel = rig.Panel;

        Assert.False(panel.TryApplyPropertyValue(address, "1", out string error));

        Assert.Contains($"'emitter0.{address}'", error);
    }

    [Fact]
    public void Module_Commands_Are_One_Entry_Each_And_Warn_Or_Refuse()
    {
        var rig = Open(new RateModule(), new GravityModule());
        using var panel = rig.Panel;

        AssertOneEntry(rig, () => Assert.True(panel.TryAddModuleByKey(0, "vortex", out int added, out string error) && added == 5, error));
        AssertOneEntry(rig, () => Assert.True(panel.TryMoveModuleBy(0, 5, -1, out int moved, out string error) && moved == 4, error));
        AssertOneEntry(rig, () => Assert.True(panel.TryRemoveModuleAt(0, 5, out _, out string error), error));

        Assert.False(panel.TryAddModuleByKey(0, "move", out _, out string refused));
        Assert.Contains("already in the emitter", refused);
        Assert.False(panel.TryAddModuleByKey(0, "fog", out _, out refused));
        Assert.Contains("gravity", refused);
        Assert.False(panel.TryRemoveModuleAt(0, 0, out _, out refused));
        Assert.Contains("part of every emitter", refused);
        Assert.False(panel.TryMoveModuleBy(0, 4, -1, out _, out refused));
        Assert.Contains("group", refused);
        Assert.False(panel.TryRemoveModuleAt(0, 12, out _, out refused));
        Assert.Contains("emitter0.modules[12]", refused);
    }

    private static string Address(Rig rig, EmitterModuleType type, string key) => $"emitter0.modules[{rig.IndexOf(type)}].{key}";

    private static void Set(Rig rig, string address, string value)
    {
        Assert.True(rig.Panel.TryApplyPropertyValue(address, value, out string error), $"{address}: {error}");
    }

    private Rig Open(params EmitterModule[] modules)
    {
        var emitter = new ParticleEmitterDefinition { Name = "Flame" };
        emitter.Modules.AddRange(modules);
        return Open(new ParticleEffectAsset { Name = "Fire", Emitters = { emitter } });
    }

    private Rig Open(ParticleEffectAsset asset)
    {
        Rig rig = CreatePanel();
        rig.Panel.LoadAsset(asset, Path.Combine(_projectDirectory, "fire.particle"));
        return rig;
    }

    private static Rig CreatePanel()
    {
        var harness = ContentBrowserViewTestHarness.Create(900, 3000, surfaceHeight: 3000);
        var panel = new ParticleAssetInspectorPanel(harness.Window);
        panel.SetHistoryContextId(HistoryId);
        MGElement content = panel.CreateContent();
        harness.Window.SetContent(content);
        return new Rig(harness, panel, content);
    }

    private static EditorHistoryStack Stack()
    {
        Assert.True(EditorHistoryService.Current.TryGet(Context, out var stack));
        return stack;
    }

    // The action is one entry of the history: undo puts the stack, its values, the identity of its modules and the unmodified
    // state back, redo makes it again. The selection is not part of the history: it stays while what it names is there, and
    // goes up to the emitter otherwise.
    private static void AssertOneEntry(Rig rig, Action action)
    {
        string[] before = rig.Keys;
        string values = ParticleAssetEditing.Capture(rig.Panel.LoadedAsset!);
        Guid[] ids = ModuleIds();
        bool dirty = rig.Panel.IsDirty;
        action();
        string[] after = rig.Keys;
        string valuesAfter = ParticleAssetEditing.Capture(rig.Panel.LoadedAsset!);
        Guid[] idsAfter = ModuleIds();
        Guid selected = rig.Panel.Selection.SelectedId;
        Assert.NotEqual(before, after);
        Assert.True(rig.Panel.IsDirty);
        Stack().Undo();
        Assert.Equal(before, rig.Keys);
        Assert.Equal(values, ParticleAssetEditing.Capture(rig.Panel.LoadedAsset!));
        Assert.Equal(ids, ModuleIds());
        Assert.Equal(dirty, rig.Panel.IsDirty);
        Guid selectedAfterUndo = Selected(ids, selected);
        Assert.Equal(selectedAfterUndo, rig.Panel.Selection.SelectedId);
        Stack().Redo();
        Assert.Equal(after, rig.Keys);
        Assert.Equal(valuesAfter, ParticleAssetEditing.Capture(rig.Panel.LoadedAsset!));
        Assert.Equal(idsAfter, ModuleIds());
        Assert.Equal(Selected(idsAfter, selectedAfterUndo), rig.Panel.Selection.SelectedId);

        Guid[] ModuleIds() => Enumerable.Range(0, rig.Emitter.Modules.Count).Select(index => rig.Panel.GetModuleId(0, index)).ToArray();

        Guid Selected(Guid[] present, Guid previous) => present.Contains(previous) ? previous : rig.Panel.GetEmitterId(0);
    }

    [Fact]
    public void Each_Action_On_The_Stack_Is_One_Undoable_Entry()
    {
        var rig = Open(new RateModule { Rate = 17f }, new GravityModule { Acceleration = new Vector3(1f, 2f, 3f) });
        using var panel = rig.Panel;

        AssertOneEntry(rig, () =>
        {
            Assert.True(panel.AddModule(0, EmitterModuleType.Vortex));
            Assert.Equal(panel.GetModuleId(0, rig.IndexOf(EmitterModuleType.Vortex)), panel.Selection.SelectedId);
        });
        Set(rig, Address(rig, EmitterModuleType.Vortex, "strength"), "{\"min\":2,\"max\":5}");
        AssertOneEntry(rig, () => panel.DuplicateModule(0, rig.IndexOf(EmitterModuleType.Vortex)));
        AssertOneEntry(rig, () => panel.SetModuleEnabled(0, rig.IndexOf(EmitterModuleType.Vortex), false));
        AssertOneEntry(rig, () => panel.MoveModule(0, rig.IndexOf(EmitterModuleType.Vortex), 1));
        AssertOneEntry(rig, () => panel.RemoveModule(0, rig.IndexOf(EmitterModuleType.Vortex)));
        Assert.Equal(new[] { "particle", "move", "draw", "rate", "gravity", "vortex off" }, rig.Keys);
    }

    [Fact]
    public void The_Fixed_Modules_Are_Neither_Removed_Switched_Off_Moved_Nor_Duplicated()
    {
        var rig = Open(new RateModule());
        using var panel = rig.Panel;

        foreach (EmitterModuleType type in new[] { EmitterModuleType.Particle, EmitterModuleType.Move, EmitterModuleType.Draw })
        {
            int index = rig.IndexOf(type);
            panel.RemoveModule(0, index);
            panel.SetModuleEnabled(0, index, false);
            panel.MoveModule(0, index, 1);
            panel.DuplicateModule(0, index);
            Assert.False(panel.AddModule(0, type));
        }

        Assert.Equal(new[] { "particle", "move", "draw", "rate" }, rig.Keys);
        Assert.False(panel.IsDirty);
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));
    }

    [Fact]
    public void A_Module_The_Emitter_Cannot_Take_Is_Listed_With_The_Reason()
    {
        var rig = Open();
        using var panel = rig.Panel;

        Assert.Equal("needs World space", Reason(EmitterModuleType.Ground, "Update"));
        Assert.False(panel.AddModule(0, EmitterModuleType.Ground));
        rig.Emitter.SimulationSpace = ParticleSimulationSpace.World;
        Assert.Null(Reason(EmitterModuleType.Ground, "Update"));
        Assert.True(panel.AddModule(0, EmitterModuleType.Ground));
        Assert.Equal("already in the emitter", Reason(EmitterModuleType.Ground, "Update"));
        Assert.False(panel.AddModule(0, EmitterModuleType.Ground));
        Assert.Null(Reason(EmitterModuleType.Gravity, "Update"));

        Assert.Equal(new[] { "gravity", "attraction", "vortex", "directional", "drag", "speed_over_life", "ground", "orbit", "radial", "damping",
                "size_over_life", "alpha_over_life", "color_over_life" },
            panel.GetAddableModules(0, "Update").Select(entry => entry.Type.Key));

        panel.CreateWorkspaceContent();
        var section = Assert.Single(panel.SystemOverview.Nodes[0].Rows, row => row.Label == "Update");
        section.Add!(new Point(10, 10));
        Assert.NotNull(rig.Harness.Window.Desktop.ActiveContextMenu);

        string? Reason(EmitterModuleType type, string name) => panel.GetAddableModules(0, name).Single(entry => entry.Type == type).Reason;
    }

    [Fact]
    public void No_Action_Changes_The_Relative_Order_Of_The_Forces()
    {
        var rig = Open(new AttractionModule(), new OrbitModule(), new VortexModule(), new RadialModule(), new SizeOverLifeModule());
        using var panel = rig.Panel;
        var original = Forces();

        Assert.True(panel.AddModule(0, EmitterModuleType.Rate));
        Assert.True(panel.AddModule(0, EmitterModuleType.Drag));
        panel.DuplicateModule(0, rig.IndexOf(EmitterModuleType.SizeOverLife));
        panel.SetModuleEnabled(0, rig.IndexOf(EmitterModuleType.Vortex), false);
        panel.RemoveModule(0, rig.IndexOf(EmitterModuleType.Drag));
        Assert.Equal(original, Forces());

        // Vortex passes the attraction, the other force of its group; the orbit stays after the attraction.
        panel.MoveModule(0, rig.IndexOf(EmitterModuleType.Vortex), -1);
        Assert.Equal(new[] { "vortex", "attraction", "orbit", "radial" }, Forces());
        panel.MoveModule(0, rig.IndexOf(EmitterModuleType.Radial), -1);
        Assert.Equal(new[] { "vortex", "attraction", "radial", "orbit" }, Forces());

        Stack().Undo();
        Stack().Undo();
        Assert.Equal(original, Forces());

        string[] Forces() => rig.Emitter.Modules.OfType<ForceModule>().Select(module => module.Type.Key).ToArray();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Losing_The_Ground_A_Contact_Rule_Needs_Is_Said_Without_Stopping_The_Change(bool remove)
    {
        var child = new ParticleEmitterDefinition { Name = "Child", EmitterId = Guid.NewGuid(), SimulationSpace = ParticleSimulationSpace.World };
        var source = new ParticleEmitterDefinition { Name = "Source", SimulationSpace = ParticleSimulationSpace.World };
        source.Modules.Add(new GroundModule());
        source.SubEmitters.Add(new ParticleSubEmitterRule(ParticleEventKind.Contact, child.EmitterId, 1));
        var rig = Open(new ParticleEffectAsset { Name = "Fire", Emitters = { source, child } });
        using var panel = rig.Panel;

        if (remove)
        {
            panel.RemoveModule(0, rig.IndexOf(EmitterModuleType.Ground));
            Assert.DoesNotContain("ground", rig.Keys);
        }
        else
        {
            panel.SetModuleEnabled(0, rig.IndexOf(EmitterModuleType.Ground), false);
            Assert.Contains("ground off", rig.Keys);
        }

        Assert.Single(Warnings());
        Stack().Undo();
        Assert.Empty(Warnings());

        if (!remove)
        {
            // A command gets the warning in its answer too.
            string address = Address(rig, EmitterModuleType.Ground, "enabled");
            Assert.True(panel.TryApplyPropertyValue(address, "false", out string? warning, out string error), error);
            Assert.Contains("Contact sub-emitter rule", warning);
            Assert.True(panel.TryApplyPropertyValue(address, "true", out warning, out error), error);
            Assert.Null(warning);
        }

        string[] Warnings()
        {
            for (int frame = 0; frame < 3; frame++)
            {
                rig.Harness.AdvanceFrame(frame * 16);
            }

            return Descendants(rig.Content).OfType<MGTextBlock>().Select(block => block.Text)
                .Where(text => text != null && text.Contains("Contact sub-emitter rule", StringComparison.Ordinal)).Distinct().ToArray();
        }
    }

    private static IEnumerable<MGElement> Descendants(MGElement element)
    {
        foreach (MGElement child in element.GetVisualTreeChildren(true, true))
        {
            yield return child;
            foreach (MGElement nested in Descendants(child))
            {
                yield return nested;
            }
        }
    }

    [Fact]
    public void The_Timeline_Has_One_Track_Per_Bursts_Module()
    {
        var first = new BurstsModule();
        first.Bursts.Add(new ParticleBurst { Time = 0.5f });
        var second = new BurstsModule();
        second.Bursts.Add(new ParticleBurst { Time = 1f });
        var emitter = new ParticleEmitterDefinition { Name = "Two" };
        emitter.Modules.AddRange([first, second]);
        var rig = Open(new ParticleEffectAsset { Name = "Fire", Emitters = { emitter, new ParticleEmitterDefinition { Name = "None" } } });
        using var panel = rig.Panel;
        var timeline = new ParticleTimelinePanel(rig.Harness.Window);
        timeline.SetDocument(panel);

        Assert.Equal(new[] { "1. Two", "    Bursts", "    Bursts 2", "2. None", "    Bursts" }, timeline.Timeline.Model!.Tracks.Select(track => track.Label));
        Assert.Equal(1f, timeline.Timeline.FindItem(panel.GetBurstId(0, 4, 0))!.StartTime);

        timeline.Timeline.CommitDraggedItemTime(panel.GetBurstId(0, 4, 0), 2f);
        Assert.Equal((0.5f, 2f), (Bursts(0, 3).Bursts[0].Time, Bursts(0, 4).Bursts[0].Time));

        // The first burst of an emitter without a bursts module adds the module with it, in one entry.
        Assert.Null(panel.EditTimelineBurst(1, -1, null, 0.25f));
        Assert.Equal(0.25f, Bursts(1, 3).Bursts[0].Time);
        Assert.Equal(panel.GetBurstId(1, 3, 0), panel.Selection.SelectedId);
        Stack().Undo();
        Assert.Equal(3, panel.LoadedAsset!.Emitters[1].Modules.Count);
        timeline.SetDocument(null);

        BurstsModule Bursts(int emitterIndex, int module) => (BurstsModule)panel.LoadedAsset!.Emitters[emitterIndex].Modules[module];
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void A_File_Opened_And_Saved_By_The_Panel_Plays_As_Before_And_Only_Opened_Keeps_Its_Bytes(int version)
    {
        var reference = new ParticleStackReference();
        int compared = 0;
        foreach (var profile in ParticleStackReferenceDocuments.Profiles)
        {
            foreach (var document in ParticleStackReferenceDocuments.Create(profile, version).Where(entry => entry.Variant == "full"))
            {
                string path = Path.Combine(_projectDirectory, $"{profile.Name}-{version}.particle");
                File.WriteAllText(path, document.Json);
                byte[] bytes = File.ReadAllBytes(path);
                Rig rig = CreatePanel();
                using var panel = rig.Panel;
                Assert.True(ParticleAssetInspectorPanel.TryLoadAsset(path, out ParticleEffectAsset asset), profile.Name);
                panel.LoadAsset(asset, path);

                // Looking at every emitter and module writes nothing.
                for (int emitter = 0; emitter < asset.Emitters.Count; emitter++)
                {
                    Assert.True(panel.Selection.Select(panel.GetEmitterId(emitter)));
                    for (int module = 0; module < asset.Emitters[emitter].Modules.Count; module++)
                    {
                        Assert.True(panel.Selection.Select(panel.GetModuleId(emitter, module)));
                    }
                }

                panel.CreateWorkspaceContent();
                Assert.False(panel.IsDirty);
                Assert.Equal(bytes, File.ReadAllBytes(path));

                Assert.True(panel.TrySaveLoadedAsset(out string? error, force: true), profile.Name + ": " + error);
                string saved = File.ReadAllText(path);
                Assert.Equal(ParticleEffectAsset.ModuleStackVersion, JObject.Parse(saved).Value<int>("version"));
                Assert.Equal(reference.Play(document.Json), reference.Play(saved));
                compared++;
            }
        }

        Assert.True(compared > 0, $"only {compared} documents of version {version}");
    }
}
