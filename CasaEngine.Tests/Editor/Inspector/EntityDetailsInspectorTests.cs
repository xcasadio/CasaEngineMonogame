using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The entity details panel shows the selected component in one MGUI inspector (plan T2.3): kept across selections, its groups
/// folded per component type and saved in the project's <c>.casaeditor</c> folder, its values refreshed after an undo. The
/// project path and the editor history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntityDetailsInspectorTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "entity-details-inspector-tests");

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-entity-inspector-" + Guid.NewGuid().ToString("N"));

    public EntityDetailsInspectorTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private static EntityDetailsPanel OpenPanel()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var panel = new EntityDetailsPanel(window, includeComponentTree: false)
        {
            HistoryContext = Context,
        };
        panel.CreateContent();
        return panel;
    }

    // Without a selection, at the width the Inspector panel has in the default editor layout: the two texts must be whole.
    [Fact]
    public void Without_A_Selection_Its_Texts_Are_Not_Cut()
    {
        var harness = ContentBrowserViewTestHarness.Create(320, 350);
        var panel = new EntityDetailsPanel(harness.Window, includeComponentTree: false) { HistoryContext = Context };
        MGElement content = panel.CreateContent();
        harness.Window.SetContent(content);
        MGTextBlock label = content.TraverseVisualTree().OfType<MGTextBlock>().Single(text => text.Text == "Entity");
        MGTextBlock prompt = content.TraverseVisualTree().OfType<MGTextBlock>().Single(text => text.Text?.StartsWith("Select an entity", StringComparison.Ordinal) == true);
        // The measuring engine gives a character half the font size: this one is as wide as the editor's font draws it.
        label.FontSize = 16;
        prompt.FontSize = 16;

        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);

        Assert.True(label.ActualLayoutBounds.Width >= "Entity".Length * 8, $"The label is {label.ActualLayoutBounds}.");
        Assert.True(prompt.ActualLayoutBounds.Height >= 2 * 16, $"The prompt is on one cut line: {prompt.ActualLayoutBounds}.");
    }

    private static (Entity Entity, LightComponent Light, CameraComponent Camera) NewEntity()
    {
        var light = new LightComponent();
        var camera = new PerspectiveCameraComponent();
        var entity = new Entity { Name = "e", RootComponent = light };
        entity.AddComponent(camera);
        return (entity, light, camera);
    }

    [Fact]
    public void The_Selected_Component_Is_Shown_In_The_Panel_Inspector()
    {
        EntityDetailsPanel panel = OpenPanel();
        var (entity, light, _) = NewEntity();

        panel.SyncSelection(entity, null);
        Assert.False(panel.IsShowingComponentInspector);
        Assert.Equal(new[] { "script", "entity" }, InspectorAdoptionAssert.CategoryIds(panel.ComponentInspector));

        panel.SyncSelection(entity, light);
        Assert.True(panel.IsShowingComponentInspector);
        Assert.True(panel.ComponentInspector.IsSearchBoxVisible);
        Assert.True(panel.ComponentInspector.Tree.TryFind("Transform/Position", out _));
        Assert.True(panel.ComponentInspector.Tree.TryFind("Light/Intensity", out _));

        panel.SyncSelection(entity, null);
        Assert.False(panel.IsShowingComponentInspector);
        Assert.Equal(new[] { "script", "entity" }, InspectorAdoptionAssert.CategoryIds(panel.ComponentInspector));
    }

    [Fact]
    public void A_Folded_Group_Stays_Folded_For_Its_Component_Type_And_Is_Saved()
    {
        EntityDetailsPanel panel = OpenPanel();
        var (entity, light, camera) = NewEntity();
        MGInspector inspector = panel.ComponentInspector;

        panel.SyncSelection(entity, light);
        Assert.True(inspector.Tree.TryFind("Transform", out InspectorNode lightTransform));
        inspector.SetExpanded(lightTransform, false);

        panel.SyncSelection(entity, camera);
        Assert.True(inspector.Tree.TryFind("Transform", out InspectorNode cameraTransform));
        Assert.True(inspector.IsExpanded(cameraTransform));

        panel.SyncSelection(entity, light);
        Assert.True(inspector.Tree.TryFind("Transform", out lightTransform));
        Assert.False(inspector.IsExpanded(lightTransform));

        // Written once the settings have not changed for a moment.
        // The editor writes them (ADR-0318, D4), whether a panel is open or not.
        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(1_000);
        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(2_100);

        EditorInspectorSettings saved = EditorInspectorSettings.Load(_projectDirectory);
        Assert.True(saved.GetExpansionStore(EntityDetailsPanel.GetInspectorSettingsKey(light)).TryGetIsExpanded("Transform", out bool isExpanded));
        Assert.False(isExpanded);
        Assert.False(saved.GetExpansionStore(EntityDetailsPanel.GetInspectorSettingsKey(camera)).TryGetIsExpanded("Transform", out _));
    }

    [Fact]
    public void The_Label_Column_Width_Is_Shared_And_Read_Back_By_A_New_Panel()
    {
        EntityDetailsPanel panel = OpenPanel();
        var (entity, light, _) = NewEntity();
        panel.SyncSelection(entity, light);

        panel.ComponentInspector.LabelColumnWidth = 230;
        // The editor writes them (ADR-0318, D4), whether a panel is open or not.
        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(1_000);
        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(2_100);

        EntityDetailsPanel reopened = OpenPanel();
        reopened.SyncSelection(entity, light);
        Assert.Equal(230, reopened.ComponentInspector.LabelColumnWidth);
    }

    [Fact]
    public void An_Edit_Goes_Through_The_History_And_Undo_Shows_The_Previous_Value()
    {
        EntityDetailsPanel panel = OpenPanel();
        var (entity, light, _) = NewEntity();
        panel.SyncSelection(entity, light);
        Assert.True(panel.ComponentInspector.Tree.TryFind("Transform/Position", out InspectorNode position));
        var property = Assert.IsAssignableFrom<IInspectorProperty<Vector3>>(position.Property);

        Assert.True(property.TrySetValue(new Vector3(4, 5, 6)));
        Assert.Equal(new Vector3(4, 5, 6), light.LocalTransform.Position);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        panel.Update();
        Assert.Equal(Vector3.Zero, property.GetValue());
        Assert.True(panel.IsShowingComponentInspector);
    }

    [Fact]
    public void Two_Panels_Share_The_Settings_Of_The_Project()
    {
        EntityDetailsPanel details = OpenPanel();
        EntityDetailsPanel assetInspector = OpenPanel();
        var (entity, light, camera) = NewEntity();
        details.SyncSelection(entity, light);
        assetInspector.SyncSelection(entity, camera);

        Assert.True(details.ComponentInspector.Tree.TryFind("Transform", out InspectorNode lightTransform));
        details.ComponentInspector.SetExpanded(lightTransform, false);
        Assert.True(assetInspector.ComponentInspector.Tree.TryFind("Transform", out InspectorNode cameraTransform));
        assetInspector.ComponentInspector.SetExpanded(cameraTransform, false);

        // The editor writes them (ADR-0318, D4), whether a panel is open or not.
        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(1_000);
        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(2_100);

        EditorInspectorSettings saved = EditorInspectorSettings.Load(_projectDirectory);
        Assert.True(saved.GetExpansionStore(EntityDetailsPanel.GetInspectorSettingsKey(light)).TryGetIsExpanded("Transform", out bool lightExpanded));
        Assert.False(lightExpanded);
        Assert.True(saved.GetExpansionStore(EntityDetailsPanel.GetInspectorSettingsKey(camera)).TryGetIsExpanded("Transform", out bool cameraExpanded));
        Assert.False(cameraExpanded);
    }

    [Fact]
    public void The_Rotation_Row_Shows_No_Reset_Button()
    {
        EntityDetailsPanel panel = OpenPanel();
        var (entity, light, _) = NewEntity();
        panel.SyncSelection(entity, light);

        Assert.True(panel.ComponentInspector.Tree.TryFind("Transform/Rotation", out InspectorNode rotation));
        Assert.False(rotation.Property.CanResetToDefault);
    }

    [Fact]
    public void The_Transform_Rows_Can_Be_Reset()
    {
        EntityDetailsPanel panel = OpenPanel();
        var (entity, light, _) = NewEntity();
        light.LocalTransform.Scale = new Vector3(2);
        panel.SyncSelection(entity, light);
        Assert.True(panel.ComponentInspector.Tree.TryFind("Transform/Scale", out InspectorNode scale));

        Assert.True(scale.Property.CanResetToDefault);
        scale.Property.ResetToDefault();

        Assert.Equal(Vector3.One, light.LocalTransform.Scale);
        Assert.False(scale.Property.CanResetToDefault);
    }

    private static (EntityDetailsPanel Panel, MGElement Content) OpenPanelWithContent()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var panel = new EntityDetailsPanel(window, includeComponentTree: false)
        {
            HistoryContext = Context,
        };
        return (panel, panel.CreateContent());
    }

    private static void Undo()
    {
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void The_World_Rows_Are_Categories_Of_The_Panel_Inspector()
    {
        var (panel, content) = OpenPanelWithContent();
        var world = new World { Name = "Town" };

        panel.SetSelectedWorld(world);

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(content);
        Assert.Same(panel.ComponentInspector, inspector);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content, allowedTextBoxes: 1); // the entity name of the toolbar
        Assert.False(panel.IsShowingComponentInspector);
        Assert.Equal(new[] { "script", "modes", "environment", "fog", "depthWarp", "shadows" }, InspectorAdoptionAssert.CategoryIds(inspector));
        foreach (string id in new[]
                 {
                     "script/script", "modes/gameMode", "modes/defaultPawn", "modes/gameplayMode",
                     "environment/backgroundMode", "environment/ambientTint", "environment/exposure", "environment/ssaoBias",
                     "fog/mode", "fog/color", "fog/start", "fog/end", "fog/density", "fog/heightAttenuation", "fog/height",
                     "fog/heightFalloff", "fog/maxOpacity",
                     "depthWarp/enabled", "depthWarp/pivotHeight", "depthWarp/strength",
                     "shadows/enabled", "shadows/resolution", "shadows/shadowColor", "shadows/depthRange",
                 })
        {
            Assert.True(InspectorAdoptionAssert.HasNode(inspector, id), id);
        }

        // The component categories are gone with the selection.
        Assert.False(InspectorAdoptionAssert.HasNode(inspector, "Transform"));
    }

    [Fact]
    public void A_World_Environment_Value_Is_One_History_Entry_And_Undo_Shows_The_Previous_Value()
    {
        var (panel, _) = OpenPanelWithContent();
        var world = new World();
        panel.SetSelectedWorld(world);
        var exposure = InspectorAdoptionAssert.Property<float>(panel.ComponentInspector, "environment/exposure");
        float before = world.EnvironmentSettings.ColorPipeline.Exposure;
        Assert.False(exposure.CanResetToDefault);

        Assert.True(exposure.TrySetValue(2.5f));

        Assert.Equal(2.5f, world.EnvironmentSettings.ColorPipeline.Exposure);
        Assert.True(world.EnvironmentSettings.IsDirty);
        Assert.True(exposure.CanResetToDefault);
        Assert.True(EditorHistoryService.Current.TryGet(Context, out var stack));
        Assert.Equal("Change Exposure", stack.UndoDescription);

        // The same value adds no entry.
        Assert.True(exposure.TrySetValue(2.5f));
        Undo();
        Assert.Equal(before, world.EnvironmentSettings.ColorPipeline.Exposure);
        Assert.Equal(before, exposure.GetValue());
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void The_Fog_And_Depth_Warp_Values_Are_History_Entries_Of_The_World_Environment()
    {
        var (panel, _) = OpenPanelWithContent();
        var world = new World();
        panel.SetSelectedWorld(world);

        var fogMode = InspectorAdoptionAssert.Property<FogMode>(panel.ComponentInspector, "fog/mode");
        Assert.True(fogMode.TrySetValue(FogMode.Exponential));
        Assert.Equal(FogMode.Exponential, world.EnvironmentSettings.Fog.Mode);
        Assert.True(EditorHistoryService.Current.TryGet(Context, out var stack));
        Assert.Equal("Change Fog Mode", stack.UndoDescription);

        float strengthBefore = world.EnvironmentSettings.DepthWarp.Strength;
        var strength = InspectorAdoptionAssert.Property<float>(panel.ComponentInspector, "depthWarp/strength");
        Assert.True(strength.TrySetValue(0.05f));
        Assert.Equal(0.05f, world.EnvironmentSettings.DepthWarp.Strength);
        Assert.Equal("Change Depth Warp Strength", stack.UndoDescription);

        Undo();
        Assert.Equal(strengthBefore, world.EnvironmentSettings.DepthWarp.Strength);
        Undo();
        Assert.Equal(FogMode.Off, world.EnvironmentSettings.Fog.Mode);
        Assert.Equal(FogMode.Off, fogMode.GetValue());
    }

    [Fact]
    public void The_Shadow_Lists_Offer_Their_Values_And_Keep_A_Stored_Value_They_Do_Not_Offer()
    {
        var (panel, _) = OpenPanelWithContent();
        var world = new World();
        panel.SetSelectedWorld(world);

        var resolution = InspectorAdoptionAssert.BindEditor<IntChoiceValueEditor>(panel.ComponentInspector, "shadows/resolution");
        Assert.All(new[] { 256, 512, 1024, 2048, 4096 }, value => Assert.Contains(value, resolution.ShownChoices));
        Assert.Equal(world.EnvironmentSettings.Shadows.Resolution, resolution.Combo.SelectedItem);

        var taps = InspectorAdoptionAssert.BindEditor<IntChoiceValueEditor>(panel.ComponentInspector, "shadows/filterTaps");
        taps.Combo.SelectedItem = 64;
        Assert.Equal(64, world.EnvironmentSettings.Shadows.FilterTaps);
        Undo();
        Assert.NotEqual(64, world.EnvironmentSettings.Shadows.FilterTaps);
    }

    [Fact]
    public void The_Entity_Rows_Are_Categories_Of_The_Panel_Inspector_With_The_Policies_Enabled_Only_When_Explicit()
    {
        var (panel, content) = OpenPanelWithContent();
        var (entity, _, _) = NewEntity();

        panel.SetSelectedEntity(entity);

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(content);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content, allowedTextBoxes: 1); // the entity name of the toolbar
        Assert.Equal(new[] { "script", "entity" }, InspectorAdoptionAssert.CategoryIds(inspector));
        Assert.Equal(EntityPolicySourceMode.EngineDefault, entity.Policies.PolicySourceMode);

        string[] policyIds = ["entity/mobility", "entity/tickPolicy", "entity/renderPolicy"];
        // ADR-0572: the spatial policy is a hint of the files that the editor does not offer to set.
        Assert.False(inspector.Tree.TryFind("entity/spatialPolicy", out _));
        SpatialPolicy storedSpatialPolicy = entity.Policies.SpatialPolicy;
        foreach (string id in policyIds)
        {
            Assert.True(inspector.Tree.TryFind(id, out InspectorNode node), id);
            Assert.False(node.Property.IsEnabled, id);
        }

        var source = InspectorAdoptionAssert.Property<EntityPolicySourceMode>(inspector, "entity/policySource");
        Assert.True(source.IsEnabled);
        Assert.True(source.TrySetValue(EntityPolicySourceMode.Explicit));

        foreach (string id in policyIds)
        {
            Assert.True(inspector.Tree.TryFind(id, out InspectorNode node), id);
            Assert.True(node.Property.IsEnabled, id);
        }

        var mobility = InspectorAdoptionAssert.Property<Mobility>(inspector, "entity/mobility");
        Mobility other = mobility.GetValue() == Mobility.Movable ? Mobility.Static : Mobility.Movable;
        Assert.True(mobility.TrySetValue(other));
        Assert.Equal(other, entity.Policies.Mobility);

        var effective = InspectorAdoptionAssert.Property<string>(inspector, "entity/effectivePolicy");
        Assert.True(effective.IsReadOnly);
        Assert.StartsWith(other.ToString(), effective.GetValue());
        Assert.EndsWith("(Explicit)", effective.GetValue());
        Assert.DoesNotContain("Index", effective.GetValue());
        Assert.Equal(storedSpatialPolicy, entity.Policies.SpatialPolicy);

        Undo();
        Assert.NotEqual(other, entity.Policies.Mobility);
        Undo();
        Assert.Equal(EntityPolicySourceMode.EngineDefault, entity.Policies.PolicySourceMode);
    }

    [Fact]
    public void Visible_In_Game_Is_One_History_Entry_Tells_The_Hierarchy_And_Is_Undone()
    {
        var (panel, _) = OpenPanelWithContent();
        var (entity, _, _) = NewEntity();
        var changed = new List<Entity>();
        panel.EntityVisibilityChanged += changed.Add;
        panel.SetSelectedEntity(entity);
        var visible = InspectorAdoptionAssert.Property<bool>(panel.ComponentInspector, "entity/visibleInGame");
        Assert.True(visible.GetValue());

        Assert.True(visible.TrySetValue(false));

        Assert.False(entity.IsVisible);
        Assert.Single(changed);
        Undo();
        Assert.True(entity.IsVisible);
        Assert.Equal(2, changed.Count);
    }

    [Fact]
    public void Enabled_Is_One_History_Entry_Tells_The_Hierarchy_And_Is_Undone()
    {
        var (panel, _) = OpenPanelWithContent();
        var (entity, _, _) = NewEntity();
        var changed = new List<Entity>();
        panel.EntityVisibilityChanged += changed.Add;
        panel.SetSelectedEntity(entity);
        var enabled = InspectorAdoptionAssert.Property<bool>(panel.ComponentInspector, "entity/enabled");
        Assert.True(enabled.GetValue());

        Assert.True(enabled.TrySetValue(false));

        Assert.False(entity.IsEnabled);
        Assert.Single(changed);
        Undo();
        Assert.True(entity.IsEnabled);
        Assert.Equal(2, changed.Count);
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void The_World_And_Entity_Categories_Keep_Their_Own_Folded_State()
    {
        var (panel, _) = OpenPanelWithContent();
        var (entity, _, _) = NewEntity();
        MGInspector inspector = panel.ComponentInspector;

        panel.SetSelectedWorld(new World());
        Assert.True(inspector.Tree.TryFind("environment", out InspectorNode environment));
        inspector.SetExpanded(environment, false);

        panel.SetSelectedEntity(entity);
        Assert.True(inspector.Tree.TryFind("entity", out InspectorNode entityCategory));
        Assert.True(inspector.IsExpanded(entityCategory));

        panel.SetSelectedWorld(new World());
        Assert.True(inspector.Tree.TryFind("environment", out environment));
        Assert.False(inspector.IsExpanded(environment));
    }
}
