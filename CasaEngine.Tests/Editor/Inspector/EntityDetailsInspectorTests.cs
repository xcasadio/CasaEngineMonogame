using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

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
        Assert.Same(InspectorTree.Empty, panel.ComponentInspector.Tree);

        panel.SyncSelection(entity, light);
        Assert.True(panel.IsShowingComponentInspector);
        Assert.True(panel.ComponentInspector.IsSearchBoxVisible);
        Assert.True(panel.ComponentInspector.Tree.TryFind("Transform/Position", out _));
        Assert.True(panel.ComponentInspector.Tree.TryFind("Light/Intensity", out _));

        panel.SyncSelection(entity, null);
        Assert.False(panel.IsShowingComponentInspector);
        Assert.Same(InspectorTree.Empty, panel.ComponentInspector.Tree);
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
        panel.Update();
        Thread.Sleep(1100);
        panel.Update();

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
        panel.Update();
        Thread.Sleep(1100);
        panel.Update();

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

        assetInspector.Update();
        Thread.Sleep(1100);
        assetInspector.Update();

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
}
