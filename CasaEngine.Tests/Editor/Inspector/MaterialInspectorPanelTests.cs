using System.Reflection;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Materials.Serialization;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The material inspector shows the properties of the loaded material in one MGUI inspector (plan T2.4): one category per
/// section, the editor its definition asks for, and the override state of each value (reset button and bold label while the
/// material sets the value itself). Edits and resets go through the material's history. The project path and the editor
/// history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class MaterialInspectorPanelTests : IDisposable
{
    private const string HistoryId = "material-inspector-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Material, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-material-inspector-" + Guid.NewGuid().ToString("N"));

    public MaterialInspectorPanelTests()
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

    private (MaterialAssetInspectorPanel Panel, MaterialAsset Material, MGWindow Window) OpenMaterial()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var panel = new MaterialAssetInspectorPanel(window);
        panel.SetHistoryContextId(HistoryId);
        panel.CreateContent();

        var material = new MaterialAsset("lit-diffuse") { Name = "Brick" };
        material.SetPropertyValue("alpha_cutoff", MaterialValue.FromFloat(0.25f));
        panel.LoadAsset(material, Path.Combine(_projectDirectory, "Brick.material"));
        return (panel, material, window);
    }

    private static MaterialInspectorProperty<T> FindProperty<T>(MaterialAssetInspectorPanel panel, string key)
    {
        foreach (var node in panel.Inspector.VisibleNodes)
        {
            if (node.Kind == InspectorNodeKind.Property && node.Name == key)
            {
                return Assert.IsType<MaterialInspectorProperty<T>>(node.Property);
            }
        }

        Assert.Fail($"No row for '{key}'.");
        return null;
    }

    // The inspector shows a tooltip as plain text, without markup: an escaped name would show its backslash.
    [Fact]
    public void The_Tooltip_Of_An_Inherited_Value_Names_The_Parent_As_It_Is()
    {
        var (panel, material, _) = OpenMaterial();
        var parent = new MaterialAsset("lit-diffuse") { Name = "Mur [v2]" };
        parent.SetPropertyValue("detail_tiling", MaterialValue.FromFloat(2f));
        material.ParentMaterialAssetId = Guid.NewGuid();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var parents = (IDictionary<Guid, MaterialAsset>)typeof(MaterialAssetInspectorPanel).GetField("_resolvedParentMaterials", flags)!.GetValue(panel)!;
        parents[material.ParentMaterialAssetId] = parent;

        var definition = FindProperty<float>(panel, "detail_tiling").Definition;
        var toolTip = (string)typeof(MaterialAssetInspectorPanel).GetMethod("BuildPropertyToolTip", flags)!.Invoke(panel, [definition])!;

        Assert.Contains("Inherited from Mur [v2] unless overridden.", toolTip);
    }

    [Fact]
    public void Each_Property_Gets_The_Editor_Its_Definition_Asks_For()
    {
        var (panel, _, window) = OpenMaterial();

        Assert.True(panel.Inspector.IsSearchBoxVisible);
        Assert.Contains(panel.Inspector.VisibleNodes, node => node.Kind == InspectorNodeKind.Category);

        var registry = panel.Inspector.EditorRegistry;
        Assert.Equal("EditorSliderValueEditor`1", registry.Resolve(FindProperty<float>(panel, "alpha_cutoff"))(window).GetType().Name);
        Assert.Equal("MaterialTextureValueEditor", registry.Resolve(FindProperty<Guid>(panel, "base_color_texture"))(window).GetType().Name);

        var detailTiling = FindProperty<float>(panel, "detail_tiling");
        Assert.Null(detailTiling.EditorKey);
        Assert.Equal(0.0, detailTiling.Metadata.Minimum);
        Assert.IsType<Color>(FindProperty<Color>(panel, "diffuse_color").GetValue());
        Assert.False(FindProperty<bool>(panel, "use_scene_reflection_cube").GetValue());
    }

    [Fact]
    public void An_Overridden_Value_Can_Be_Reset_And_The_Reset_Can_Be_Undone()
    {
        var (panel, material, _) = OpenMaterial();
        var alphaCutoff = FindProperty<float>(panel, "alpha_cutoff");
        var detailTiling = FindProperty<float>(panel, "detail_tiling");

        Assert.Equal(0.25f, alphaCutoff.GetValue());
        Assert.True(alphaCutoff.IsOverridden);
        Assert.True(alphaCutoff.CanResetToDefault);
        Assert.False(detailTiling.IsOverridden);
        Assert.False(detailTiling.CanResetToDefault);

        alphaCutoff.ResetToDefault();
        Assert.False(material.HasLocalPropertyValue("alpha_cutoff"));
        Assert.False(alphaCutoff.IsOverridden);
        Assert.True(panel.IsDirty);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(material.HasLocalPropertyValue("alpha_cutoff"));
        Assert.Equal(0.25f, alphaCutoff.GetValue());
        Assert.False(panel.IsDirty);
    }

    [Fact]
    public void Setting_A_Value_Overrides_It_Through_The_History()
    {
        var (panel, material, _) = OpenMaterial();
        var detailTiling = FindProperty<float>(panel, "detail_tiling");

        Assert.True(detailTiling.TrySetValue(12f));
        Assert.True(material.TryGetPropertyValue("detail_tiling", out var stored));
        Assert.True(stored.TryGetFloat(out float tiling));
        Assert.Equal(12f, tiling);
        Assert.True(detailTiling.IsOverridden);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.False(material.HasLocalPropertyValue("detail_tiling"));
        Assert.False(detailTiling.IsOverridden);
    }

    /// <summary>Puts the keyboard in the number field of <paramref name="key"/> and types <paramref name="text"/> without Enter.</summary>
    private static void TypeWithoutEnter(MaterialAssetInspectorPanel panel, string key, string text)
    {
        foreach (var node in panel.Inspector.VisibleNodes)
        {
            if (node.Kind == InspectorNodeKind.Property && node.Name == key)
            {
                Assert.True(panel.Inspector.TryGetRow(node, out var row));
                var editor = Assert.IsType<InspectorNumberEditor<float>>(row.Editor);
                editor.Field.TextBox.Focus();
                editor.Field.TextBox.SetText(text);
                Assert.True(editor.IsEditing);
                return;
            }
        }

        Assert.Fail($"No row for '{key}'.");
    }

    [Fact]
    public void A_Reload_From_Disk_Keeps_The_Text_Being_Typed_As_An_Unsaved_Change()
    {
        var (panel, material, _) = OpenMaterial();
        var document = new JObject();
        MaterialAssetJsonWriter.Save(material, document);
        File.WriteAllText(Path.Combine(_projectDirectory, "Brick.material"), document.ToString());
        TypeWithoutEnter(panel, "detail_tiling", "7");

        Assert.False(panel.ReloadFromDisk());

        Assert.Same(material, panel.LoadedMaterialAsset);
        Assert.True(panel.IsDirty);
        Assert.Equal(7f, FindProperty<float>(panel, "detail_tiling").GetValue());
    }

    [Fact]
    public void Loading_Another_Material_Commits_The_Text_Being_Typed_To_The_First_One()
    {
        var (panel, first, _) = OpenMaterial();
        TypeWithoutEnter(panel, "detail_tiling", "7");

        var second = new MaterialAsset("lit-diffuse") { Name = "Stone" };
        panel.LoadAsset(second, Path.Combine(_projectDirectory, "Stone.material"));

        Assert.True(first.TryGetPropertyValue("detail_tiling", out var stored));
        Assert.True(stored.TryGetFloat(out float tiling));
        Assert.Equal(7f, tiling);
        Assert.False(second.HasLocalPropertyValue("detail_tiling"));
        Assert.False(panel.IsDirty);
    }

    [Fact]
    public void A_Vector2_Property_Gets_The_Two_Axis_Editor_And_Is_Set_Reset_And_Undone_Through_The_History()
    {
        var (panel, material, window) = OpenMaterial();
        var scroll = FindProperty<Vector2>(panel, "uv_scroll_velocity");

        Assert.Null(scroll.EditorKey);
        Assert.Equal("InspectorVectorEditor`1", panel.Inspector.EditorRegistry.Resolve(scroll)(window).GetType().Name);
        Assert.Equal(Vector2.Zero, scroll.GetValue());
        Assert.False(scroll.IsOverridden);

        Assert.True(scroll.TrySetValue(new Vector2(0.25f, -0.5f)));
        Assert.True(material.TryGetPropertyValue("uv_scroll_velocity", out var stored));
        Assert.True(stored.TryGetVector2(out Vector2 velocity));
        Assert.Equal(new Vector2(0.25f, -0.5f), velocity);
        Assert.True(scroll.IsOverridden);

        scroll.ResetToDefault();
        Assert.False(material.HasLocalPropertyValue("uv_scroll_velocity"));
        Assert.Equal(Vector2.Zero, scroll.GetValue());

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(new Vector2(0.25f, -0.5f), scroll.GetValue());
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.False(material.HasLocalPropertyValue("uv_scroll_velocity"));
    }

    [Fact]
    public void A_Float_Command_Reads_A_Decimal_Comma()
    {
        var (panel, material, _) = OpenMaterial();

        Assert.True(panel.TryApplyPropertyValue("detail_tiling", "0,5", (_, _) => null, out string error), error);

        Assert.True(material.TryGetPropertyValue("detail_tiling", out var stored));
        Assert.True(stored.TryGetFloat(out float value));
        Assert.Equal(0.5f, value);
    }

    [Fact]
    public void A_Vector2_Property_Is_Parsed_From_Its_Text_Form()
    {
        var (panel, material, _) = OpenMaterial();

        Assert.True(panel.TryApplyPropertyValue("uv_wrap_rect_max", "0.5, 1", (_, _) => null, out string error), error);
        Assert.True(material.TryGetPropertyValue("uv_wrap_rect_max", out var stored));
        Assert.True(stored.TryGetVector2(out Vector2 corner));
        Assert.Equal(new Vector2(0.5f, 1.0f), corner);
        Assert.Equal(new Vector2(0.5f, 1.0f), FindProperty<Vector2>(panel, "uv_wrap_rect_max").GetValue());

        Assert.False(panel.TryApplyPropertyValue("uv_wrap_rect_max", "0.5", (_, _) => null, out _));
    }

    [Fact]
    public void The_Render_States_Are_Set_As_One_History_Entry_Undone_Redone_And_Saved()
    {
        var (panel, material, _) = OpenMaterial();
        Assert.Equal(new MaterialAssetInspectorPanel.RenderStateSnapshot("Opaque", "Default", "CullCounterClockwise", "AnisotropicClamp", 0f, 0f), panel.GetRenderStates());

        var states = new MaterialAssetInspectorPanel.RenderStateSnapshot("Opaque", "Default", "cullnone", "PointWrap", -2e-5f, -1f);
        Assert.True(panel.TryApplyRenderStates(states, out string error), error);
        Assert.Equal("CullNone", material.RasterizerStateName);
        Assert.Equal("PointWrap", material.SamplerStateName);
        Assert.Equal(-2e-5f, material.DepthBias);
        Assert.Equal(-1f, material.SlopeScaleDepthBias);
        Assert.True(panel.IsDirty);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal("CullCounterClockwise", material.RasterizerStateName);
        Assert.Equal("AnisotropicClamp", material.SamplerStateName);
        Assert.Equal(0f, material.DepthBias);
        Assert.Equal(0f, material.SlopeScaleDepthBias);
        Assert.False(panel.IsDirty);

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(-2e-5f, material.DepthBias);
        Assert.True(panel.TrySaveLoadedAsset(out string saveError), saveError);
        JObject saved = JObject.Parse(File.ReadAllText(Path.Combine(_projectDirectory, "Brick.material")));
        Assert.Equal("CullNone", saved["rasterizer_state"]!.Value<string>());
        Assert.Equal(-2e-5f, saved["depth_bias"]!.Value<float>());
        Assert.Equal(-1f, saved["slope_scale_depth_bias"]!.Value<float>());
    }

    [Fact]
    public void Refused_Render_States_Change_Nothing()
    {
        var (panel, material, _) = OpenMaterial();

        Assert.False(panel.TryApplyRenderStates(new MaterialAssetInspectorPanel.RenderStateSnapshot("Opaque", "Default", "Wireframe", "PointWrap", -1e-4f, 0f), out string error));
        Assert.Contains("Wireframe", error);
        Assert.False(panel.TryApplyRenderStates(new MaterialAssetInspectorPanel.RenderStateSnapshot("Opaque", "Default", "CullNone", "PointWrap", float.NaN, 0f), out _));

        Assert.Equal("CullCounterClockwise", material.RasterizerStateName);
        Assert.Equal("AnisotropicClamp", material.SamplerStateName);
        Assert.Equal(0f, material.DepthBias);
        Assert.False(panel.IsDirty);
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.CanUndo);
    }
}
