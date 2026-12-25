using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.StaticModels;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.Effects;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of a <c>.staticModel</c> document shows one group per mesh, and per sub-mesh, with the material as an asset property
/// in one <see cref="MGInspector"/> (ADR-0315, plan T1.3); a material edit or a reset is an entry of the editor history. The project path
/// and the editor history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class StaticModelAssetDocumentPanelTests : IDisposable
{
    private const string HistoryId = "static-model-panel-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.StaticModel, HistoryId);
    private static readonly Guid FirstMaterial = Guid.Parse("afcdcca9-8833-4f9c-9b13-3972177ba7b1");
    private static readonly Guid SecondMaterial = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-static-model-panel-" + Guid.NewGuid().ToString("N"));

    public StaticModelAssetDocumentPanelTests()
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

    private AssetContentManager Assets()
        => new() { RuntimeContext = new EngineRuntimeContext(null, _projectDirectory, _ => null) };

    [Fact]
    public void A_Reload_Keeps_A_Document_Modified_Through_The_History()
    {
        var (panel, _, _) = OpenModel();
        Assert.True(InspectorAdoptionAssert.Property<Guid>(panel.Inspector, "meshes/mesh0/material").TrySetValue(SecondMaterial));
        Assert.False(panel.IsDirty);

        panel.ApplyModelReload(new[] { FirstMaterial, SecondMaterial }, Assets());

        Assert.Equal(SecondMaterial, panel.Document.GetMaterialAssetId(0));
        Assert.True(panel.IsModified);
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(FirstMaterial, panel.Document.GetMaterialAssetId(0));
    }

    [Fact]
    public void A_Reload_Of_Unrelated_Files_Leaves_The_Document_And_Its_History()
    {
        var (panel, _, _) = OpenModel();
        Assert.True(InspectorAdoptionAssert.Property<Guid>(panel.Inspector, "meshes/mesh0/material").TrySetValue(SecondMaterial));
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        StaticModelAssetDocument document = panel.Document;

        panel.ApplyModelReload(new[] { Guid.NewGuid() }, Assets());

        Assert.Same(document, panel.Document);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(SecondMaterial, panel.Document.GetMaterialAssetId(0));
    }

    [Fact]
    public void A_Reload_Of_A_Material_Of_An_Unmodified_Document_Reads_It_Again()
    {
        var (panel, _, _) = OpenModel();
        StaticModelAssetDocument document = panel.Document;

        panel.ApplyModelReload(new[] { FirstMaterial }, Assets());

        Assert.NotSame(document, panel.Document);
    }

    [Fact]
    public void A_Document_That_Cannot_Be_Read_Again_Resolves_Its_Materials()
    {
        var (panel, _, _) = OpenModel();
        var before = new LitDiffuseMaterial();
        panel.Document.Model.Meshes[0].Material = before;
        File.WriteAllText(Path.Combine(_projectDirectory, "car.staticModel"), "not a model");

        panel.ApplyModelReload(new[] { FirstMaterial }, Assets());

        Assert.NotSame(before, panel.Document.Model.Meshes[0].Material);
    }

    [Fact]
    public void A_Model_Depends_On_Its_Parent_Material_Its_Textures_And_Their_Images()
    {
        Guid materialId = Guid.NewGuid();
        Guid parentId = Guid.NewGuid();
        Guid textureId = Guid.NewGuid();
        Guid imageId = Guid.NewGuid();
        var infos = new Dictionary<Guid, AssetInfo>();
        void Write(Guid id, string file, JObject content)
        {
            content["id"] = id.ToString();
            content["name"] = file;
            File.WriteAllText(Path.Combine(_projectDirectory, file), content.ToString());
            infos[id] = new AssetInfo(id) { Name = file, FileName = file };
        }

        Write(materialId, "child.material", new JObject
        {
            ["definition_id"] = "unlit-texture",
            ["parent_material_asset_id"] = parentId.ToString(),
            ["properties"] = new JObject(),
        });
        Write(parentId, "parent.material", new JObject
        {
            ["definition_id"] = "unlit-texture",
            ["properties"] = new JObject { ["base_color_texture"] = textureId.ToString() },
        });
        Write(textureId, "paint.texture", new JObject { ["texture_asset_id"] = imageId.ToString() });
        var assets = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _projectDirectory, id => infos.GetValueOrDefault(id)),
        };
        AssetLoaderRegistry.RegisterLoaders(assets);
        var model = new StaticModel();
        model.Meshes.Add(new StaticModelMesh { MaterialAssetId = materialId });

        foreach (Guid changed in new[] { materialId, parentId, textureId, imageId })
        {
            Assert.True(StaticModelDependencies.Touches(model, Guid.NewGuid(), new[] { changed }, assets));
        }

        Assert.False(StaticModelDependencies.Touches(model, Guid.NewGuid(), new[] { Guid.NewGuid() }, assets));
    }

    private (StaticModelAssetDocumentPanel Panel, MGElement Content, MGWindow Window) OpenModel(StaticModel shown = null)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var first = new StaticModelMesh { Name = "Body", SlotName = "Paint", MaterialAssetId = FirstMaterial };
        first.SetData(
            [
                new VertexPositionNormalTexture(Vector3.Zero, Vector3.UnitY, Vector2.Zero),
                new VertexPositionNormalTexture(Vector3.UnitX, Vector3.UnitY, Vector2.UnitX),
                new VertexPositionNormalTexture(Vector3.UnitZ, Vector3.UnitY, Vector2.UnitY),
            ],
            [0u, 1u, 2u]);
        first.SubMeshes.Add(new SubMesh { SlotName = "Paint", MaterialSlotIndex = 0, IndexStart = 0, PrimitiveCount = 1, VertexOffset = 0 });
        var model = new StaticModel
        {
            Name = "Car",
            RootNode = new StaticModelNode { Name = "Root", MeshIndex = 0, Rotation = Quaternion.Identity, Scale = Vector3.One },
        };
        model.Meshes.Add(first);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(shown ?? model, out JObject root));
        string path = Path.Combine(_projectDirectory, "car.staticModel");
        File.WriteAllText(path, root.ToString());
        Assert.True(StaticModelAssetDocumentPanel.TryLoadAsset(path, out StaticModelAssetDocument document, out string error), error);

        var panel = new StaticModelAssetDocumentPanel(window, null, null);
        panel.SetHistoryContextId(HistoryId);
        MGElement content = panel.CreateInspectorContent();
        panel.LoadAsset(document, path);
        return (panel, content, window);
    }

    [Fact]
    public void The_Inspector_Shows_A_Group_Per_Mesh_And_Sub_Mesh_In_An_Inspector_Control()
    {
        var (panel, content, window) = OpenModel();

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(content);
        Assert.Same(panel.Inspector, inspector);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content);
        Assert.True(inspector.IsSearchBoxVisible);
        Assert.Equal(new[] { "meshes" }, InspectorAdoptionAssert.CategoryIds(inspector));

        Assert.True(inspector.Tree.TryFind("meshes/mesh0", out InspectorNode mesh));
        Assert.Equal(InspectorNodeKind.Group, mesh.Kind);
        Assert.Equal(3, InspectorAdoptionAssert.Property<int>(inspector, "meshes/mesh0/vertices").GetValue());
        Assert.Equal(3, InspectorAdoptionAssert.Property<int>(inspector, "meshes/mesh0/indices").GetValue());
        Assert.True(InspectorAdoptionAssert.Property<int>(inspector, "meshes/mesh0/vertices").IsReadOnly);
        Assert.Equal(1, InspectorAdoptionAssert.Property<int>(inspector, "meshes/mesh0/submesh0/primitives").GetValue());

        var material = InspectorAdoptionAssert.Property<Guid>(inspector, "meshes/mesh0/material");
        Assert.Equal(FirstMaterial, material.GetValue());
        Assert.False(material.IsReadOnly);
        Assert.Equal(Guid.Empty, InspectorAdoptionAssert.Property<Guid>(inspector, "meshes/mesh0/submesh0/material").GetValue());

        // The editor is an asset selector narrowed to the materials.
        var editor = Assert.IsType<EditorAssetValueEditor>(inspector.EditorRegistry.Resolve((IInspectorProperty)material)(window));
        Assert.NotNull(editor.Selector.Filter);
    }

    [Fact]
    public void The_Morph_Clips_Are_Listed_Read_Only()
    {
        var (panel, _, _) = OpenModel(MorphModels.Create());
        MGInspector inspector = panel.Inspector;

        Assert.Equal(new[] { "meshes", "morph_clips" }, InspectorAdoptionAssert.CategoryIds(inspector));
        Assert.Equal(3, InspectorAdoptionAssert.Property<int>(inspector, "meshes/mesh0/shapes").GetValue());
        Assert.True(inspector.Tree.TryFind("morph_clips/clip1", out InspectorNode jump));
        Assert.Equal(MorphModels.Jump, jump.DisplayName);
        var duration = InspectorAdoptionAssert.Property<double>(inspector, "morph_clips/clip0/duration");
        Assert.Equal(3.0, duration.GetValue());
        Assert.True(duration.IsReadOnly);
        Assert.Equal(3, InspectorAdoptionAssert.Property<int>(inspector, "morph_clips/clip0/shapes").GetValue());
        Assert.Equal(4, InspectorAdoptionAssert.Property<int>(inspector, "morph_clips/clip0/keys").GetValue());
        Assert.Equal("Root", InspectorAdoptionAssert.Property<string>(inspector, "morph_clips/clip0/nodes").GetValue());
    }

    [Fact]
    public void A_Material_Edit_Is_One_History_Entry_That_Undo_And_Redo_Put_Back()
    {
        var (panel, _, _) = OpenModel();
        var material = InspectorAdoptionAssert.Property<Guid>(panel.Inspector, "meshes/mesh0/material");
        Assert.False(panel.IsModified);

        Assert.True(material.TrySetValue(SecondMaterial));
        Assert.Equal(SecondMaterial, panel.Document.GetMaterialAssetId(0));
        Assert.True(panel.IsModified);
        Assert.False(panel.IsDirty);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(FirstMaterial, panel.Document.GetMaterialAssetId(0));
        Assert.False(panel.IsModified);
        Assert.Equal(FirstMaterial, InspectorAdoptionAssert.Property<Guid>(panel.Inspector, "meshes/mesh0/material").GetValue());

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(SecondMaterial, panel.Document.GetMaterialAssetId(0));
        Assert.True(panel.IsModified);
    }

    [Fact]
    public void Resetting_The_Material_Sets_None_As_One_Undoable_Entry()
    {
        var (panel, _, _) = OpenModel();
        var material = InspectorAdoptionAssert.Property<Guid>(panel.Inspector, "meshes/mesh0/material");
        Assert.True(material.CanResetToDefault);

        material.ResetToDefault();

        Assert.Equal(Guid.Empty, panel.Document.GetMaterialAssetId(0));
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(FirstMaterial, panel.Document.GetMaterialAssetId(0));
    }

    [Fact]
    public void The_Same_Material_Adds_No_Entry()
    {
        var (panel, _, _) = OpenModel();

        Assert.True(InspectorAdoptionAssert.Property<Guid>(panel.Inspector, "meshes/mesh0/material").TrySetValue(FirstMaterial));

        Assert.False(panel.IsModified);
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());
    }
}
