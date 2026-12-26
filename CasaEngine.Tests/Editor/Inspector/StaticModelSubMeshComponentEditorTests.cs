using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices;
using CasaEngine.Engine;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Scene;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of a generated sub-mesh sets the material its Static Model keeps for each of its parts (ADR-0538): one history
/// entry a choice, the same value as the Materials category of the model, saved with the entity.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class StaticModelSubMeshComponentEditorTests : IDisposable
{
    private const string Rubber = "Materials/Slot0/Material";
    private const string Metal = "Materials/Slot1/Material";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "sub-mesh-material-tests");
    private static readonly Guid Paint = Guid.Parse("a2000000-0000-0000-0000-0000000000a1");

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-sub-mesh-" + Guid.NewGuid().ToString("N"));

    public StaticModelSubMeshComponentEditorTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(Paint, "paint", "Materials/paint.material");
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        AssetCatalog.ClearInternal();
        Directory.Delete(_projectDirectory, recursive: true);
    }

    [Fact]
    public void EachPartOfTheMesh_HasItsMaterialRow_AndNoImportData()
    {
        var (model, sub) = NewModel();
        var inspector = Select(sub);

        Assert.Equal(new[] { "Mesh", "Materials" }, InspectorAdoptionAssert.CategoryIds(inspector));
        Assert.True(inspector.Tree.TryFind("Materials", out InspectorNode materials));
        Assert.True(materials.IsExpandedByDefault);
        Assert.Equal("Wheel", InspectorAdoptionAssert.Property<string>(inspector, "Mesh/Mesh").GetValue());
        Assert.NotNull(InspectorAdoptionAssert.BindEditor<EditorAssetValueEditor>(inspector, Rubber).Selector.Filter);
        Assert.True(InspectorAdoptionAssert.HasNode(inspector, Metal));
        foreach (string id in new[] { "Mesh/Material", "Mesh/Texture", "Mesh/MaterialIndex", "Mesh/SubMaterialCount" })
        {
            Assert.False(InspectorAdoptionAssert.HasNode(inspector, id), id);
        }

        Assert.Equal(2, model.GetMaterialSlots().Count);
    }

    [Fact]
    public void AChoice_IsOneEntry_TheModelShowsIt_ResetTakesTheModelsBack_AndUndoRestores()
    {
        var (model, sub) = NewModel();
        var (_, otherSub) = NewModel(model.StaticModel);
        var inspector = Select(sub);
        var metal = model.GetMaterialSlots()[1];

        Assert.True(InspectorAdoptionAssert.Property<Guid>(inspector, Metal).TrySetValue(Paint));

        Assert.Equal(Paint, model.GetMaterialOverrideAssetId(metal));
        Assert.Equal(Guid.Empty, model.GetMaterialOverrideAssetId(model.GetMaterialSlots()[0]));
        Assert.Equal(Guid.Empty, ((StaticModelComponent)otherSub.Parent).GetMaterialOverrideAssetId(metal));
        Assert.True(EditorHistoryService.Current.TryGet(Context, out var stack));
        Assert.Equal("Edit Sub Mesh Metal", stack.UndoDescription);
        var parentInspector = Select(model);
        Assert.Equal(Paint, InspectorAdoptionAssert.Property<Guid>(parentInspector, Metal).GetValue());

        var property = InspectorAdoptionAssert.Property<Guid>(Select(sub), Metal);
        Assert.True(property.CanResetToDefault);
        property.ResetToDefault();
        Assert.Equal(Guid.Empty, model.GetMaterialOverrideAssetId(metal));

        stack.Undo();
        Assert.Equal(Paint, model.GetMaterialOverrideAssetId(metal));
        stack.Undo();
        Assert.Equal(Guid.Empty, model.GetMaterialOverrideAssetId(metal));
    }

    [Fact]
    public void WhileTheGameRuns_TheChoiceIsRefused()
    {
        var (model, sub) = NewModel();
        var inspector = Select(sub);
        EditorHistoryService.Current.IsSuspended = true;

        Assert.False(InspectorAdoptionAssert.Property<Guid>(inspector, Metal).TrySetValue(Paint));

        Assert.Equal(Guid.Empty, model.GetMaterialOverrideAssetId(model.GetMaterialSlots()[1]));
    }

    [Fact]
    public void TheChoice_IsSavedWithTheModel_AndReadBack()
    {
        var (model, sub) = NewModel();
        Assert.True(InspectorAdoptionAssert.Property<Guid>(Select(sub), Metal).TrySetValue(Paint));
        var node = new JObject();

        EditorEntityJsonSerializer.SaveEntity(model.Owner, node);
        var loaded = new Entity();
        loaded.Load(JObject.Parse(node.ToString()));

        var read = (StaticModelComponent)loaded.RootComponent!;
        MaterialSlotOverride kept = Assert.Single(read.MaterialOverrides);
        Assert.Equal(("Metal", Paint), (kept.SlotName, kept.MaterialAssetId));
    }

    [Fact]
    public void ASubMeshOutsideAModel_SaysItsMaterialCannotBeChosen()
    {
        var mesh = new StaticModelMesh { Name = string.Empty };

        var inspector = Select(new StaticModelSubMeshComponent { ModelMesh = mesh });

        Assert.Equal("<unnamed>", InspectorAdoptionAssert.Property<string>(inspector, "Mesh/Mesh").GetValue());
        Assert.True(inspector.Tree.TryFind("Materials/Message", out InspectorNode message));
        Assert.Equal(InspectorNodeKind.CustomRow, message.Kind);
        Assert.True(Select(new StaticModelSubMeshComponent()).Tree.TryFind("Mesh/Message", out _));
    }

    // A model with one mesh of two parts, in a world so that its sub-mesh is generated.
    private static (StaticModelComponent Model, StaticModelSubMeshComponent Sub) NewModel(StaticModel? asset = null)
    {
        if (asset == null)
        {
            asset = new StaticModel { Name = "Car" };
            var mesh = new StaticModelMesh { Name = "Wheel" };
            mesh.SubMeshes.Add(new SubMesh { SlotName = "Rubber", MaterialSlotIndex = 0 });
            mesh.SubMeshes.Add(new SubMesh { SlotName = "Metal", MaterialSlotIndex = 1 });
            asset.Meshes.Add(mesh);
            asset.RootNode = new StaticModelNode { Name = "root", MeshIndex = 0 };
        }

        var component = AssetChosenInWorldTests.Enter(AssetChosenInWorldTests.NewManager(), new StaticModelComponent { StaticModel = asset });
        return (component, Assert.IsType<StaticModelSubMeshComponent>(Assert.Single(component.Children)));
    }

    private static MGInspector Select(EntityComponent component)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        var panel = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = Context };
        panel.CreateContent();
        panel.SyncSelection(component.Owner ?? new Entity { Name = "e", RootComponent = (SceneComponent)component }, component);
        Assert.True(panel.IsShowingComponentInspector);
        return panel.ComponentInspector;
    }
}
