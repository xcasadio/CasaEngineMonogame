#nullable enable

using CasaEngine.EditorServices.Materials;
using System.Collections;
using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Workspaces;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Materials.Serialization;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// What the open documents of the editor do when a reimport, its undo or its redo changes the files they show: an open
/// material is read again, so that saving it cannot put the old one back. The project path, the asset catalog and the editor
/// history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ModelReimportPanelTests : IDisposable
{
    private const string PanelId = EditorPanelIds.MaterialAssetDocumentPrefix + "reimport-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Material, PanelId);

    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic;

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-reimport-panel-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _materialId = Guid.NewGuid();
    private readonly UninitializedGameEditor _editor = new();

    private readonly AssetContentManager _assets = new();

    public ModelReimportPanelTests()
    {
        _assets.RegisterAssetLoader(typeof(MaterialAsset), new MaterialAssetLoader());
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        AssetCatalog.AddInternal(new AssetInfo(_materialId) { Name = "Brick", FileName = "Brick.material" });
    }

    public void Dispose()
    {
        AssetCatalog.RemoveInternal(_materialId, out _);
        _editor.Dispose();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private MaterialAssetInspectorPanel OpenMaterial()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var panel = new MaterialAssetInspectorPanel(window);
        panel.SetHistoryContextId(PanelId);
        panel.CreateContent();

        WriteMaterial(0.25f);
        var material = new MaterialAsset("lit-diffuse") { Name = "Brick" };
        material.SetPropertyValue("alpha_cutoff", MaterialValue.FromFloat(0.25f));
        panel.LoadAsset(material, Path.Combine(_projectDirectory, "Brick.material"));

        // What the constructor of the editor makes: its empty lists of documents, and the assets of the runtime.
        foreach (var field in typeof(CasaEngine.Editor.GameEditor).GetFields(Members))
        {
            if (typeof(IDictionary).IsAssignableFrom(field.FieldType) && field.GetValue(_editor.Instance) == null)
            {
                field.SetValue(_editor.Instance, Activator.CreateInstance(field.FieldType));
            }
        }

        typeof(CasaEngineGame).GetField("<AssetContentManager>k__BackingField", Members)!
            .SetValue(_editor.Get("_editorRuntime"), _assets);
        var index = typeof(CasaEngineGame).GetField("_materialDependencyIndex", Members)!;
        index.SetValue(_editor.Get("_editorRuntime"), Activator.CreateInstance(index.FieldType, nonPublic: true));
        ((Dictionary<string, MaterialAssetInspectorPanel>)_editor.Get("_materialInspectorPanels")!).Add(PanelId, panel);
        _editor.Set("_editorDirtyState", EditorDirtyStateService.Current);
        return panel;
    }

    // The file as a reimport leaves it.
    private void WriteMaterial(float alphaCutoff)
    {
        var material = new MaterialAsset("lit-diffuse") { Name = "Brick" };
        material.SetPropertyValue("alpha_cutoff", MaterialValue.FromFloat(alphaCutoff));
        var document = new JObject();
        MaterialAssetJsonWriter.Save(material, document);
        File.WriteAllText(Path.Combine(_projectDirectory, "Brick.material"), document.ToString());
    }

    private static float AlphaCutoff(MaterialAssetInspectorPanel panel)
    {
        Assert.True(panel.LoadedMaterialAsset!.TryGetPropertyValue("alpha_cutoff", out var stored));
        Assert.True(stored.TryGetFloat(out float value));
        return value;
    }

    [Fact]
    public void An_Open_Material_Is_Read_Again_And_Its_History_Emptied()
    {
        var panel = OpenMaterial();
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(panel.Inspector.VisibleNodes.Count > 0);
        WriteMaterial(0.75f);


        _editor.Instance.ReloadModelAssets([_materialId]);

        Assert.Equal(0.75f, AlphaCutoff(panel));
        Assert.False(panel.IsDirty);
        Assert.False(EditorHistoryService.Current.CanUndo);
        Assert.True(panel.TrySaveLoadedAsset(out var error), error);
        Assert.Contains("0.75", File.ReadAllText(Path.Combine(_projectDirectory, "Brick.material")));
    }

    [Fact]
    public void Text_Being_Typed_Makes_The_Material_A_Modified_Document_For_A_Reimport()
    {
        var panel = OpenMaterial();
        foreach (var node in panel.Inspector.VisibleNodes)
        {
            if (node.Kind == InspectorNodeKind.Property && node.Name == "detail_tiling")
            {
                Assert.True(panel.Inspector.TryGetRow(node, out var row));
                var numberEditor = Assert.IsType<InspectorNumberEditor<float>>(row.Editor);
                numberEditor.Field.TextBox.Focus();
                numberEditor.Field.TextBox.SetText("7");
            }
        }

        var modified = ((IEnumerable<(string Title, string FullPath)>)_editor.Call("ModifiedModelDocuments")!).ToArray();

        Assert.Equal(Path.Combine(_projectDirectory, "Brick.material"), Assert.Single(modified).FullPath);
    }
}
