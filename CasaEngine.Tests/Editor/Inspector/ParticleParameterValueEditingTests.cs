using System;
using System.IO;
using System.Linq;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>ADR-0657: the values an entity and a particles element of a visual effect give the parameters of a particle effect.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParticleParameterValueEditingTests : IDisposable
{
    private const string HistoryId = "particle-parameter-value-editing-tests";
    private static readonly EditorHistoryContext EntityContext = new(EditorHistoryContextKind.World, HistoryId);
    private static readonly EditorHistoryContext EffectContext = new(EditorHistoryContextKind.VisualEffect, HistoryId);
    private static readonly Guid ParticleId = Guid.Parse("b2000000-0000-0000-0000-0000000000a1");

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-particle-values-" + Guid.NewGuid().ToString("N"));

    public ParticleParameterValueEditingTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(EntityContext);
        EditorHistoryService.Current.Remove(EffectContext);
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(ParticleId, "sparks", "sparks.particle");
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(Effect(), node);
        File.WriteAllText(Path.Combine(_projectDirectory, "sparks.particle"), node.ToString());
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.Remove(EntityContext);
        EditorHistoryService.Current.Remove(EffectContext);
        EditorDirtyStateService.Current.Remove(EffectContext);
        EditorHistoryService.Current.Deactivate();
        AssetCatalog.ClearInternal();
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private static ParticleEffectAsset Effect()
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Sparks" };
        var effect = new ParticleEffectAsset { Name = "sparks" };
        effect.Emitters.Add(emitter);
        effect.Parameters.Add(new ParticleParameter { Name = "density", DefaultNumber = 1f, Minimum = 0f, Maximum = 4f });
        effect.Parameters.Add(new ParticleParameter { Name = "push", Type = ParticleParameterType.Vector, DefaultVector = Vector3.Up });
        effect.Parameters.Add(new ParticleParameter { Name = "tint", Type = ParticleParameterType.Color, DefaultColor = Color.White });
        return effect;
    }

    private static T Value<T>(MGInspector inspector, string path) => InspectorAdoptionAssert.Property<T>(inspector, path).GetValue();

    private static void Set<T>(MGInspector inspector, string path, T value)
        => Assert.True(InspectorAdoptionAssert.Property<T>(inspector, path).TrySetValue(value), path);

    private static (ParticleSystemComponent Component, MGInspector Inspector) SelectComponent()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 900);
        desktop.Windows.Add(window);
        var panel = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = EntityContext };
        _ = panel.CreateContent();

        var component = new ParticleSystemComponent();
        var entity = new Entity { Name = "torch", RootComponent = component };
        component.SetParticleEffectAsset(Effect(), 1u);
        panel.SyncSelection(entity, component);
        EditorHistoryService.Current.SetActiveContext(EntityContext);
        return (component, panel.ComponentInspector);
    }

    [Fact]
    public void AnEntityValue_IsKept_PlayedUndone_AndResetToTheDefaultOfTheEffect()
    {
        var (component, inspector) = SelectComponent();
        Assert.Equal(1f, Value<float>(inspector, "parameters/density"));

        Set(inspector, "parameters/density", 9f);
        Set(inspector, "parameters/push", new Vector3(1f, 2f, 3f));

        Assert.Equal(4f, component.ParameterOverrides["density"].Number);
        Assert.True(component.TryGetParameter("density", out float density));
        Assert.Equal(4f, density);
        Assert.True(component.TryGetParameter("push", out Vector3 push));
        Assert.Equal(new Vector3(1f, 2f, 3f), push);

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.False(component.ParameterOverrides.ContainsKey("push"));
        Assert.True(component.TryGetParameter("push", out push));
        Assert.Equal(Vector3.Up, push);

        InspectorAdoptionAssert.Property<float>(inspector, "parameters/density").ResetToDefault();
        Assert.Empty(component.ParameterOverrides);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(4f, component.ParameterOverrides["density"].Number);
        Assert.True(component.TryGetParameter("density", out density));
        Assert.Equal(4f, density);
    }

    [Fact]
    public void AnEntityValue_IsSavedWithTheEntity()
    {
        var (component, inspector) = SelectComponent();
        Set(inspector, "parameters/tint", Color.Red);

        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(component.Owner, node);
        var read = new ParticleSystemComponent();
        read.Load(Assert.IsType<JObject>(node["root_component"]));

        Assert.Equal(Color.Red, read.ParameterOverrides["tint"].Color);
    }

    private VisualEffectAssetInspectorPanel OpenEffect()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 900);
        desktop.Windows.Add(window);
        var effect = new VisualEffectAsset { Name = "burst", DurationSeconds = 1.0 };
        effect.Parameters.Add(new VisualEffectParameter("power", 2f));
        effect.Elements.Add(new VisualEffectParticlesElement
        {
            Name = "sparks",
            ParticleAssetId = ParticleId,
            Anchor = new EffectAnchorData { Position = Vector3.Zero },
        });
        var panel = new VisualEffectAssetInspectorPanel(window, null, null);
        panel.SetHistoryContextId(HistoryId);
        _ = panel.CreateInspectorContent();
        panel.LoadAsset(effect, Path.Combine(_projectDirectory, "burst.vfx"));
        EditorHistoryService.Current.SetActiveContext(EffectContext);
        return panel;
    }

    private const string Rows = "elements/element0/resources/parameters/";

    private static VisualEffectParticlesElement Particles(VisualEffectAssetInspectorPanel panel)
        => Assert.IsType<VisualEffectParticlesElement>(panel.Asset!.Elements[0]);

    private static void SetRow<T>(VisualEffectAssetInspectorPanel panel, string name, T value)
    {
        Set(panel.Inspector!, Rows + name, value);
        panel.FlushPendingRefresh();
    }

    [Fact]
    public void AParticlesElement_GivesConstantsAndEffectParameters_UndoesAndSavesThem()
    {
        using VisualEffectAssetInspectorPanel panel = OpenEffect();

        SetRow(panel, "given_density", VisualEffectAssetInspectorPanel.ParticleGivenSource.EffectParameter);
        Assert.Equal("power", Particles(panel).Parameters["density"].Parameter);
        SetRow(panel, "given_push", VisualEffectAssetInspectorPanel.ParticleGivenSource.EffectParameter);
        SetRow(panel, "from_push_Y", "power");
        Assert.Equal(new[] { "", "power", "" }, Particles(panel).Parameters["push"].Parameters);
        SetRow(panel, "given_tint", VisualEffectAssetInspectorPanel.ParticleGivenSource.Constant);
        SetRow(panel, "value_tint", Color.Red);

        Assert.False(InspectorAdoptionAssert.Property<string>(panel.Inspector!, Rows + "from_push_X").TrySetValue("missing"));

        Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        var read = new VisualEffectAsset();
        read.Load(JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "burst.vfx"))));
        var element = Assert.IsType<VisualEffectParticlesElement>(read.Elements[0]);
        Assert.Equal("power", element.Parameters["density"].Parameter);
        Assert.Equal(new[] { "", "power", "" }, element.Parameters["push"].Parameters);
        Assert.Equal(new[] { 1f, 0f, 0f, 1f }, element.Parameters["tint"].Value);

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(new[] { 1f, 1f, 1f, 1f }, Particles(panel).Parameters["tint"].Value);

        SetRow(panel, "given_density", VisualEffectAssetInspectorPanel.ParticleGivenSource.Default);
        Assert.False(Particles(panel).Parameters.ContainsKey("density"));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal("power", Particles(panel).Parameters["density"].Parameter);
    }

    [Fact]
    public void AParticlesElement_ShowsANameTheParticleEffectDoesNotDeclare_AndRemovesIt()
    {
        using VisualEffectAssetInspectorPanel panel = OpenEffect();
        Particles(panel).Parameters["gone"] = new VisualEffectParticleParameter { Value = new[] { 1f } };
        panel.LoadAsset(panel.Asset!, Path.Combine(_projectDirectory, "burst.vfx"));

        SetRow(panel, "unknown_gone", false);

        Assert.Empty(Particles(panel).Parameters);
    }
}
