using CasaEngine.Core.Serialization;
using CasaEngine.Editor;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>Editing and creating the materials of a type declared by a <c>.matdef</c> file.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ProjectMaterialInspectorTests : IDisposable
{
    private const string HistoryId = "project-material-inspector-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Material, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _folder = Directory.CreateTempSubdirectory("casa-matdef-inspector").FullName;
    private readonly Guid _definitionId = Guid.NewGuid();

    public ProjectMaterialInspectorTests()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _folder;
        EditorHistoryService.Current.Remove(Context);
        File.WriteAllText(Path.Combine(_folder, "shield.matdef"), """
            {
              "version": 1,
              "name": "Energy shield",
              "shader_asset_id": "6f3a1c52-0d7e-4e1a-9a10-2b6a5c1d9e02",
              "surface": "Additive",
              "two_sided": true,
              "parameters": [
                { "key": "uv_speed", "name": "Speed", "type": "Float", "shader_parameter": "P_speed", "default": 1 },
                { "key": "color", "name": "Shield color", "type": "Color", "shader_parameter": "P_color" },
                { "key": "normal_power", "name": "Edge width", "type": "Float", "shader_parameter": "P_power", "default": 3, "min": 0.5, "max": 8 }
              ]
            }
            """);
        AssetCatalog.AddInternal(_definitionId, "shield.matdef", "shield.matdef");
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_folder, true);
    }

    [Fact]
    public void TheRows_AreThoseOfTheFile_InItsOrder_WithItsNamesAndBounds_AndAnEditCanBeUndone()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        using var panel = new MaterialAssetInspectorPanel(window);
        panel.SetHistoryContextId(HistoryId);
        panel.CreateContent();
        var material = new MaterialAsset(_definitionId.ToString()) { Name = "Blue" };
        panel.LoadAsset(material, Path.Combine(_folder, "Blue.material"));

        var rows = panel.Inspector.VisibleNodes.Where(node => node.Kind == InspectorNodeKind.Property).ToList();

        Assert.Equal(new[] { "uv_speed", "color", "normal_power" }, rows.Select(row => row.Name));
        Assert.Equal(new[] { "Speed", "Shield color", "Edge width" }, rows.Select(row => row.DisplayName));
        Assert.Equal(0.5f, Convert.ToSingle(rows[2].Property.Metadata.Minimum));
        Assert.Equal(8f, Convert.ToSingle(rows[2].Property.Metadata.Maximum));

        Assert.True(panel.TryApplyPropertyValue("normal_power", "5", (_, _) => null, out var error), error);
        Assert.True(panel.IsDirty);
        var saved = new JObject();
        MaterialAssetJsonWriter.Save(material, saved);
        Assert.Equal(5f, (float)saved["properties"]!["normal_power"]!);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());

        Assert.False(material.HasLocalPropertyValue("normal_power"));
        Assert.False(panel.IsDirty);
    }

    [Fact]
    public void BoundsNarrowedWhileTheMaterialIsModified_BringItsValueToTheBound()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        using var panel = new MaterialAssetInspectorPanel(window);
        panel.SetHistoryContextId(HistoryId);
        panel.CreateContent();
        var material = new MaterialAsset(_definitionId.ToString()) { Name = "Blue" };
        material.SetPropertyValue("normal_power", MaterialValue.FromFloat(7f));
        panel.LoadAsset(material, Path.Combine(_folder, "Blue.material"));
        Assert.True(panel.TryApplyPropertyValue("uv_speed", "2", (_, _) => null, out var error), error);
        string definitionPath = Path.Combine(_folder, "shield.matdef");
        File.WriteAllText(definitionPath, File.ReadAllText(definitionPath).Replace("\"max\": 8", "\"max\": 5"));
        Assert.True(MaterialDefinitionRegistry.ReloadProjectDefinition(_definitionId, out error), error);

        Assert.True(panel.ApplyDefinitionChange());

        Assert.True(material.HasLocalPropertyValue("normal_power"));
        Assert.Equal(MaterialValue.FromFloat(5f), material.GetPropertyValueOrDefault("normal_power"));
        Assert.Equal(MaterialValue.FromFloat(2f), material.GetPropertyValueOrDefault("uv_speed"));
    }

    [Fact]
    public void Creating_AMaterialFromADefinition_NeverOverwrites_AndTurnsTheShadowOffForAnAdditiveSurface()
    {
        string definitionPath = Path.Combine(_folder, "shield.matdef");

        Assert.True(GameEditor.TryCreateMaterialFromDefinition(definitionPath, out var first, out _, out var error), error);
        byte[] firstBytes = File.ReadAllBytes(first);
        Assert.True(GameEditor.TryCreateMaterialFromDefinition(definitionPath, out var second, out _, out error), error);

        Assert.NotEqual(first, second);
        Assert.Equal(firstBytes, File.ReadAllBytes(first));
        var document = JsonHelper.ParseObject(File.ReadAllText(first));
        Assert.Equal(_definitionId.ToString(), (string)document["definition_id"]);
        Assert.False((bool)document["cast_shadows"]!);
        Assert.Equal(ContentItemType.MaterialDefinition, new ContentItem(definitionPath, isDirectory: false).Type);
    }

    [Fact]
    public void Creating_FromAFileThatIsNotInTheCatalog_IsRefused()
    {
        string path = Path.Combine(_folder, "other.matdef");
        File.WriteAllText(path, "{}");

        Assert.False(GameEditor.TryCreateMaterialFromDefinition(path, out _, out _, out var error));

        Assert.Contains("not in the asset catalog", error);
        Assert.Empty(Directory.GetFiles(_folder, "*.material"));
    }
}
