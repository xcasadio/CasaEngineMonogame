using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using CasaEngine.Tests.Scene;
using CasaEngine.Editor.Runtime;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Physics, StaticModel and StaticModel sub-mesh components show their sections as categories of the panel inspector, not as
/// hand-made grids (ADR-0315, plan T2.2): the fixtures are groups, every value is a property, and a write is one entry of the editor
/// history. The project path, the asset catalog and the editor history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ComponentEditorSectionsTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "component-editor-sections-tests");
    private static readonly Guid MaterialA = Guid.Parse("a1000000-0000-0000-0000-0000000000a1");
    private static readonly Guid ModelAsset = Guid.Parse("a1000000-0000-0000-0000-0000000000b1");

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-component-sections-" + Guid.NewGuid().ToString("N"));

    public ComponentEditorSectionsTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(MaterialA, "paint", "Materials/paint.material");
        AssetCatalog.AddInternal(ModelAsset, "car", "Models/car.staticModel");
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        AssetCatalog.ClearInternal();
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private static (EntityDetailsPanel Panel, MGElement Content) OpenPanel()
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

    private static (EntityDetailsPanel Panel, MGElement Content, MGInspector Inspector) Select(EntityComponent component)
    {
        var (panel, content) = OpenPanel();
        var entity = new Entity { Name = "e" };
        if (component is SceneComponent scene)
        {
            entity.RootComponent = scene;
        }
        else
        {
            entity.AddComponent(component);
        }

        panel.SyncSelection(entity, component);
        Assert.True(panel.IsShowingComponentInspector);
        return (panel, content, panel.ComponentInspector);
    }

    // ADR-0533: the generic section writes the mesh id through the property, so a component in a world shows it at once.
    [Fact]
    public void SkinnedMeshAsset_ChosenInTheInspector_IsLoadedAtOnce_AndUndoTakesItAway()
    {
        var component = AssetChosenInWorldTests.Enter(AssetChosenInWorldTests.NewManager(), new SkinnedMeshComponent());
        var (panel, _) = OpenPanel();
        panel.SyncSelection(component.Owner, component);

        Assert.True(InspectorAdoptionAssert.Property<Guid>(panel.ComponentInspector, "Properties/SkinnedMeshAssetId")
            .TrySetValue(AssetChosenInWorldTests.FirstId));

        Assert.NotNull(component.SkinnedMesh);
        Undo();
        Assert.Null(component.SkinnedMesh);
    }

    // ADR-0533: a refused choice records nothing, so the next undo takes back the choice before it.
    [Fact]
    public void SkinnedMeshAsset_RefusedInTheInspector_KeepsTheMesh_AndAddsNoHistoryEntry()
    {
        var component = AssetChosenInWorldTests.Enter(AssetChosenInWorldTests.NewManager(), new SkinnedMeshComponent());
        var (panel, _) = OpenPanel();
        panel.SyncSelection(component.Owner, component);
        Assert.True(InspectorAdoptionAssert.Property<Guid>(panel.ComponentInspector, "Properties/SkinnedMeshAssetId")
            .TrySetValue(AssetChosenInWorldTests.FirstId));
        var mesh = component.SkinnedMesh;

        Assert.False(InspectorAdoptionAssert.Property<Guid>(panel.ComponentInspector, "Properties/SkinnedMeshAssetId")
            .TrySetValue(AssetChosenInWorldTests.FirstModelId));

        Assert.Same(mesh, component.SkinnedMesh);
        Undo();
        Assert.Null(component.SkinnedMesh);
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void StaticModelAsset_RefusedInTheInspector_AddsNoHistoryEntry()
    {
        var component = AssetChosenInWorldTests.Enter(AssetChosenInWorldTests.NewManager(), new StaticModelComponent());
        var (panel, _) = OpenPanel();
        panel.SyncSelection(component.Owner, component);

        Assert.False(InspectorAdoptionAssert.Property<Guid>(panel.ComponentInspector, "Model/ModelAsset")
            .TrySetValue(AssetChosenInWorldTests.FirstId));

        Assert.Equal(Guid.Empty, component.StaticModelAssetId);
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());
    }

    // The remote commands write through this operation.
    [Fact]
    public void SetProperty_OnARefusedAsset_ReturnsFalse_SaysWhy_AndAddsNoHistoryEntry()
    {
        var component = AssetChosenInWorldTests.Enter(AssetChosenInWorldTests.NewManager(), new SkinnedMeshComponent());
        var property = System.ComponentModel.TypeDescriptor.GetProperties(component)[nameof(SkinnedMeshComponent.SkinnedMeshAssetId)];

        Assert.False(EditorWorldOperations.SetProperty(Context, "Edit", component, property, AssetChosenInWorldTests.FirstModelId));

        Assert.Contains(".model", component.AssetRefusal);
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());
        Assert.True(EditorWorldOperations.SetProperty(Context, "Edit", component, property, AssetChosenInWorldTests.FirstId));
        Assert.Null(component.AssetRefusal);
    }

    // Editing a material after a choice writes the matched slot names, so undoing the choice puts the slots back as they were.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(1, false)]
    public void ChoiceThenMaterialEdit_UndoneAndRedone_GivesEveryPartItsMaterialBack(int slotIndex, bool setsAMaterial)
    {
        var component = ModelChoiceKeepsSlotsTests.TwoSlots();
        var saved = ModelChoiceKeepsSlotsTests.Saved(component);
        var shown = ModelChoiceKeepsSlotsTests.Shown(component);
        var (panel, _) = OpenPanel();
        panel.SyncSelection(component.Owner, component);
        Assert.True(InspectorAdoptionAssert.Property<Guid>(panel.ComponentInspector, "Model/ModelAsset")
            .TrySetValue(ModelChoiceKeepsSlotsTests.ShiftedId));
        Assert.True(EditorWorldOperations.SetMaterialOverride(Context, component, component.GetMaterialSlots()[slotIndex],
            setsAMaterial ? Guid.Parse("b3333333-3333-3333-3333-333333333333") : Guid.Empty));
        var edited = ModelChoiceKeepsSlotsTests.Saved(component);
        var editedShown = ModelChoiceKeepsSlotsTests.Shown(component);

        for (var round = 0; round < 2; round++)
        {
            Undo();
            Undo();

            Assert.Equal(ModelChoiceKeepsSlotsTests.TwoId, component.StaticModelAssetId);
            Assert.Equal(saved, ModelChoiceKeepsSlotsTests.Saved(component));
            Assert.Equal(shown, ModelChoiceKeepsSlotsTests.Shown(component));

            Assert.True(EditorHistoryService.Current.Redo());
            Assert.True(EditorHistoryService.Current.Redo());

            Assert.Equal(ModelChoiceKeepsSlotsTests.ShiftedId, component.StaticModelAssetId);
            Assert.Equal(edited, ModelChoiceKeepsSlotsTests.Saved(component));
            Assert.Equal(editedShown, ModelChoiceKeepsSlotsTests.Shown(component));
        }
    }

    [Fact]
    public void SkinnedMeshPicker_ListsOnlyModels()
    {
        var (_, _, inspector) = Select(new SkinnedMeshComponent());

        var filter = InspectorAdoptionAssert.BindEditor<EditorAssetValueEditor>(inspector, "Properties/SkinnedMeshAssetId").Selector.Filter;

        Assert.True(filter(new AssetInfo { FileName = "hero.model", AssetType = "model" }));
        Assert.False(filter(new AssetInfo { FileName = "car.staticModel", AssetType = "staticmodel" }));
        Assert.False(filter(AssetCatalog.Get(MaterialA)));
    }

    private static void Undo()
    {
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
    }

    private static CollisionComponent NewCollision()
    {
        var collision = new CollisionComponent();
        collision.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(1, 2, 3) }) { Tag = "body" });
        collision.Fixtures.Add(new ColliderFixture(new Sphere { Radius = 0.5f }));
        return collision;
    }

    private static StaticModelMesh NewMesh(string name)
    {
        var mesh = new StaticModelMesh { Name = name };
        return mesh;
    }

    private static StaticModelComponent NewStaticModelComponent(int meshCount)
    {
        var model = new StaticModel { Name = "Car" };
        for (int i = 0; i < meshCount; i++)
        {
            model.Meshes.Add(NewMesh($"Mesh{i}"));
        }

        return new StaticModelComponent { StaticModel = model };
    }

    [Fact]
    public void Physics_Shows_Its_Categories_And_One_Group_Per_Fixture_In_The_Panel_Inspector()
    {
        var collision = NewCollision();
        var (_, content, inspector) = Select(collision);

        InspectorAdoptionAssert.SingleInspector(content);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content, allowedTextBoxes: 1); // the entity name of the toolbar
        Assert.Equal(new[] { "Transform", "Physics", "CollisionFixtures" }, InspectorAdoptionAssert.CategoryIds(inspector).Take(3));

        foreach (string id in new[]
                 {
                     "Physics/SimulatePhysics", "Physics/PhysicsType", "Physics/Mass", "Physics/Friction", "Physics/Restitution",
                     "Physics/SleepThreshold", "Physics/ApplyGravity", "Physics/DebugColor",
                     "CollisionFixtures/Fixture0/Shape", "CollisionFixtures/Fixture0/BoxSize", "CollisionFixtures/Fixture0/LocalPosition",
                     "CollisionFixtures/Fixture0/LocalRotation", "CollisionFixtures/Fixture0/CollisionProfile", "CollisionFixtures/Fixture0/Tag",
                     "CollisionFixtures/Fixture1/Radius",
                 })
        {
            Assert.True(InspectorAdoptionAssert.HasNode(inspector, id), id);
        }

        Assert.True(inspector.Tree.TryFind("CollisionFixtures/Fixture0", out InspectorNode fixture));
        Assert.Equal(InspectorNodeKind.Group, fixture.Kind);
        Assert.True(InspectorAdoptionAssert.Property<string>(inspector, "CollisionFixtures/Fixture0/Shape").IsReadOnly);
        Assert.Equal("Box", InspectorAdoptionAssert.Property<string>(inspector, "CollisionFixtures/Fixture0/Shape").GetValue());
        Assert.Equal("body", InspectorAdoptionAssert.Property<string>(inspector, "CollisionFixtures/Fixture0/Tag").GetValue());
        Assert.False(InspectorAdoptionAssert.HasNode(inspector, "Physics/Content"));
    }

    [Fact]
    public void A_Physics_Component_Without_Fixture_Shows_No_Fixture_Category()
    {
        var (_, _, inspector) = Select(new CollisionComponent());

        Assert.False(InspectorAdoptionAssert.HasNode(inspector, "CollisionFixtures"));
        Assert.True(InspectorAdoptionAssert.HasNode(inspector, "Physics/Mass"));
    }

    [Fact]
    public void A_Physics_Value_Is_One_History_Entry_That_Undo_Puts_Back()
    {
        var collision = NewCollision();
        var (_, _, inspector) = Select(collision);
        var mass = InspectorAdoptionAssert.Property<float>(inspector, "Physics/Mass");
        float before = collision.PhysicsDefinition.Mass;

        Assert.True(mass.TrySetValue(4.5f));

        Assert.Equal(4.5f, collision.PhysicsDefinition.Mass);
        Assert.True(EditorHistoryService.Current.TryGet(Context, out var stack));
        Assert.Equal("Edit Collision Mass", stack.UndoDescription);

        // The same value adds nothing; an undo puts the previous value back.
        Assert.True(mass.TrySetValue(4.5f));
        Undo();
        Assert.Equal(before, collision.PhysicsDefinition.Mass);
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void The_Debug_Color_Shows_White_And_An_Undo_Puts_No_Color_Back()
    {
        var collision = NewCollision();
        var (_, _, inspector) = Select(collision);
        var color = InspectorAdoptionAssert.Property<Color>(inspector, "Physics/DebugColor");
        Assert.Null(collision.PhysicsDefinition.DebugColor);
        Assert.Equal(Color.White, color.GetValue());

        Assert.True(color.TrySetValue(Color.Red));
        Assert.Equal(Color.Red, collision.PhysicsDefinition.DebugColor);

        Undo();
        Assert.Null(collision.PhysicsDefinition.DebugColor);
    }

    [Fact]
    public void A_Fixture_Value_Is_One_History_Entry_That_Undo_Puts_Back()
    {
        var collision = NewCollision();
        var (_, _, inspector) = Select(collision);

        Assert.True(InspectorAdoptionAssert.Property<Vector3>(inspector, "CollisionFixtures/Fixture0/LocalPosition").TrySetValue(new Vector3(1, 2, 3)));
        Assert.Equal(new Vector3(1, 2, 3), collision.Fixtures[0].LocalPosition);

        Assert.True(InspectorAdoptionAssert.Property<Vector3>(inspector, "CollisionFixtures/Fixture0/BoxSize").TrySetValue(new Vector3(4, 5, 6)));
        Assert.Equal(new Vector3(4, 5, 6), ((Box)collision.Fixtures[0].Shape).Size);

        Assert.True(InspectorAdoptionAssert.Property<float>(inspector, "CollisionFixtures/Fixture1/Radius").TrySetValue(2f));
        Assert.Equal(2f, ((Sphere)collision.Fixtures[1].Shape).Radius);

        Assert.True(InspectorAdoptionAssert.Property<Vector3>(inspector, "CollisionFixtures/Fixture0/LocalRotation").TrySetValue(new Vector3(0, 90, 0)));
        Assert.NotEqual(Quaternion.Identity, collision.Fixtures[0].LocalRotation);
        Vector3 shown = InspectorAdoptionAssert.Property<Vector3>(inspector, "CollisionFixtures/Fixture0/LocalRotation").GetValue();
        Assert.InRange(shown.Y, 89.9f, 90.1f);

        Assert.True(InspectorAdoptionAssert.Property<string>(inspector, "CollisionFixtures/Fixture1/Tag").TrySetValue("sensor"));
        Assert.Equal("sensor", collision.Fixtures[1].Tag);

        Undo(); // tag: null again, not an empty text
        Assert.Null(collision.Fixtures[1].Tag);
        Undo(); // rotation
        Assert.Equal(Quaternion.Identity, collision.Fixtures[0].LocalRotation);
        Undo(); // radius
        Assert.Equal(0.5f, ((Sphere)collision.Fixtures[1].Shape).Radius);
        Undo(); // size
        Assert.Equal(new Vector3(1, 2, 3), ((Box)collision.Fixtures[0].Shape).Size);
        Undo(); // position
        Assert.Equal(Vector3.Zero, collision.Fixtures[0].LocalPosition);
    }

    [Fact]
    public void StaticModel_Shows_The_Model_And_Its_Material_Slots_In_The_Panel_Inspector()
    {
        StaticModelComponent component = NewStaticModelComponent(meshCount: 2);
        var (_, content, inspector) = Select(component);

        InspectorAdoptionAssert.SingleInspector(content);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content, allowedTextBoxes: 1);
        Assert.Equal(new[] { "Transform", "Model", "Materials" }, InspectorAdoptionAssert.CategoryIds(inspector).Take(3));
        Assert.True(inspector.Tree.TryFind("Materials", out InspectorNode materials));
        Assert.False(materials.IsExpandedByDefault);
        Assert.True(InspectorAdoptionAssert.HasNode(inspector, "Model/ModelAsset"));
        Assert.True(InspectorAdoptionAssert.HasNode(inspector, "Materials/Slot0/Material"));
        Assert.True(InspectorAdoptionAssert.HasNode(inspector, "Materials/Slot1/Material"));
        Assert.True(InspectorAdoptionAssert.Property<string>(inspector, "Materials/Slot0/Summary").IsReadOnly);
        Assert.StartsWith("Default: ", InspectorAdoptionAssert.Property<string>(inspector, "Materials/Slot0/Summary").GetValue());

        // Each picker is narrowed to the assets of its type (ADR-0533).
        var material = InspectorAdoptionAssert.BindEditor<EditorAssetValueEditor>(inspector, "Materials/Slot0/Material");
        Assert.NotNull(material.Selector.Filter);
        var model = InspectorAdoptionAssert.BindEditor<EditorAssetValueEditor>(inspector, "Model/ModelAsset").Selector.Filter;
        Assert.True(model(AssetCatalog.Get(ModelAsset)));
        Assert.False(model(AssetCatalog.Get(MaterialA)));
    }

    [Fact]
    public void StaticModel_Without_A_Loaded_Model_Says_So_In_The_Materials_Category()
    {
        var (_, _, inspector) = Select(new StaticModelComponent());

        Assert.True(inspector.Tree.TryFind("Materials/Message", out InspectorNode message));
        Assert.Equal(InspectorNodeKind.CustomRow, message.Kind);
        Assert.False(InspectorAdoptionAssert.HasNode(inspector, "Materials/Slot0"));
    }

    [Fact]
    public void The_Model_Asset_Is_One_History_Entry_That_Undo_Puts_Back()
    {
        var component = new StaticModelComponent();
        var (_, _, inspector) = Select(component);

        Assert.True(InspectorAdoptionAssert.Property<Guid>(inspector, "Model/ModelAsset").TrySetValue(ModelAsset));

        Assert.Equal(ModelAsset, component.StaticModelAssetId);
        Assert.True(EditorHistoryService.Current.TryGet(Context, out var stack));
        Assert.Equal("Edit Static Model Model Asset", stack.UndoDescription);

        Undo();
        Assert.Equal(Guid.Empty, component.StaticModelAssetId);
    }

    [Fact]
    public void A_Material_Override_Is_One_History_Entry_Reset_Clears_It_And_Undo_Puts_It_Back()
    {
        StaticModelComponent component = NewStaticModelComponent(meshCount: 1);
        var (_, _, inspector) = Select(component);
        StaticModelMaterialSlot slot = component.GetMaterialSlots()[0];
        Assert.Equal(Guid.Empty, component.GetMaterialOverrideAssetId(slot));
        Assert.False(InspectorAdoptionAssert.Property<Guid>(inspector, "Materials/Slot0/Material").CanResetToDefault);

        Assert.True(InspectorAdoptionAssert.Property<Guid>(inspector, "Materials/Slot0/Material").TrySetValue(MaterialA));

        Assert.Equal(MaterialA, component.GetMaterialOverrideAssetId(slot));
        // The details are rebuilt after the write: read the property of the new tree.
        var material = InspectorAdoptionAssert.Property<Guid>(inspector, "Materials/Slot0/Material");
        Assert.Equal(MaterialA, material.GetValue());
        Assert.True(material.CanResetToDefault);
        Assert.Contains("Override: paint", InspectorAdoptionAssert.Property<string>(inspector, "Materials/Slot0/Summary").GetValue());

        material.ResetToDefault();
        Assert.Equal(Guid.Empty, component.GetMaterialOverrideAssetId(slot));
        Assert.StartsWith("Default: ", InspectorAdoptionAssert.Property<string>(inspector, "Materials/Slot0/Summary").GetValue());

        Undo();
        Assert.Equal(MaterialA, component.GetMaterialOverrideAssetId(slot));
        Undo();
        Assert.Equal(Guid.Empty, component.GetMaterialOverrideAssetId(slot));
    }

    // Settings of a slot override (material_instance) that the edit drops come back with undo, and redo drops them again.
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, false, true)]
    public void A_Material_Change_Undone_And_Redone_Gives_The_Override_Settings_Back(bool inInspector, bool startsWithAMaterial, bool setsAMaterial)
    {
        StaticModelComponent component = NewStaticModelComponent(meshCount: 1);
        StaticModelMaterialSlot slot = component.GetMaterialSlots()[0];
        var materialOverride = new MaterialSlotOverride
        {
            SlotName = slot.SlotName,
            SlotIndex = slot.SlotIndex,
            MaterialAssetId = startsWithAMaterial ? MaterialA : Guid.Empty,
        };
        materialOverride.MaterialInstanceData.SetPropertyOverride("roughness", MaterialPropertyType.Float, 0.25f);
        component.MaterialOverrides.Add(materialOverride);
        var saved = ModelChoiceKeepsSlotsTests.Saved(component);
        Assert.Contains("roughness", saved);
        Guid chosen = setsAMaterial ? MaterialA : Guid.Empty;

        if (inInspector)
        {
            var (_, _, inspector) = Select(component);
            var material = InspectorAdoptionAssert.Property<Guid>(inspector, "Materials/Slot0/Material");
            if (setsAMaterial)
            {
                Assert.True(material.TrySetValue(chosen));
            }
            else
            {
                material.ResetToDefault();
            }
        }
        else
        {
            Assert.True(EditorWorldOperations.SetMaterialOverride(Context, component, slot, chosen));
        }

        Assert.Equal(chosen, component.GetMaterialOverrideAssetId(slot));
        var edited = ModelChoiceKeepsSlotsTests.Saved(component);
        Assert.NotEqual(saved, edited);

        for (var round = 0; round < 2; round++)
        {
            Undo();
            Assert.Equal(saved, ModelChoiceKeepsSlotsTests.Saved(component));

            Assert.True(EditorHistoryService.Current.Redo());
            Assert.Equal(edited, ModelChoiceKeepsSlotsTests.Saved(component));
        }
    }

    // The operation of the remote command component.material_override, with material omitted.
    [Fact]
    public void An_Override_With_Settings_Only_Is_Cleared_To_The_Model_Material_And_Undo_Puts_It_Back()
    {
        StaticModelComponent component = NewStaticModelComponent(meshCount: 1);
        StaticModelMaterialSlot slot = component.GetMaterialSlots()[0];
        var materialOverride = new MaterialSlotOverride { SlotName = slot.SlotName, SlotIndex = slot.SlotIndex };
        materialOverride.MaterialInstanceData.SetPropertyOverride("roughness", MaterialPropertyType.Float, 0.25f);
        component.MaterialOverrides.Add(materialOverride);
        var saved = ModelChoiceKeepsSlotsTests.Saved(component);

        Assert.True(EditorWorldOperations.SetMaterialOverride(Context, component, slot, Guid.Empty));
        Assert.Empty(component.MaterialOverrides);
        Assert.False(EditorWorldOperations.SetMaterialOverride(Context, component, slot, Guid.Empty));

        Undo();
        Assert.Equal(saved, ModelChoiceKeepsSlotsTests.Saved(component));
    }

    // The slot shown is judged, not the names the author's list still has from the model before.
    [Fact]
    public void Clearing_A_Slot_Without_An_Override_After_A_Model_Choice_Adds_No_History_Entry()
    {
        var component = ModelChoiceKeepsSlotsTests.TwoSlots();
        // Only Roof, number 1, settings only. The chosen model shows it on its Roof slot, not on Window, number 1 (ADR-0541).
        component.MaterialOverrides.RemoveAt(0);
        component.MaterialOverrides[0].MaterialAssetId = Guid.Empty;
        component.MaterialOverrides[0].MaterialInstanceData.SetPropertyOverride("roughness", MaterialPropertyType.Float, 0.25f);
        component.StaticModelAssetId = ModelChoiceKeepsSlotsTests.MoreId;
        var roof = component.GetMaterialSlots()[3];
        var window = component.GetMaterialSlots()[1];

        Assert.False(EditorWorldOperations.SetMaterialOverride(Context, component, window, Guid.Empty));
        Assert.True(EditorWorldOperations.SetMaterialOverride(Context, component, roof, Guid.Empty));
    }

    [Fact]
    public void An_Override_Without_A_Slot_Is_Kept_And_Told_In_A_Message_Row()
    {
        StaticModelComponent component = NewStaticModelComponent(meshCount: 1);
        component.MaterialOverrides.Add(new MaterialSlotOverride { SlotName = "Gone", SlotIndex = 42, MaterialAssetId = MaterialA });

        var (_, _, inspector) = Select(component);

        Assert.True(inspector.Tree.TryFind("Materials/Orphans", out InspectorNode orphans));
        Assert.Contains("Gone", Assert.IsType<MGTextBlock>(orphans.CustomElement).Text);
    }

    [Fact]
    public void A_Message_Row_Shows_A_Slot_Name_With_Brackets_As_It_Is()
    {
        StaticModelComponent component = NewStaticModelComponent(meshCount: 1);
        component.MaterialOverrides.Add(new MaterialSlotOverride { SlotName = "[b]Gone", SlotIndex = 42, MaterialAssetId = MaterialA });

        var (_, _, inspector) = Select(component);

        Assert.True(inspector.Tree.TryFind("Materials/Orphans", out InspectorNode orphans));
        var message = Assert.IsType<MGTextBlock>(orphans.CustomElement);
        Assert.Contains("[b]Gone", string.Concat(message.Runs.OfType<MGUI.Core.UI.Text.MGTextRunText>().Select(run => run.Text)));
    }
}
