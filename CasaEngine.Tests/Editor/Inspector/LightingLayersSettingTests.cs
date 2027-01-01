using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>The lighting layers of a light and of a model: the row, the history, the file and the copies (ADR-0608).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class LightingLayersSettingTests : IDisposable
{
    private const string LightRow = "Light/LightingLayers";
    private const string ModelRow = "Properties/Rendering/LightingLayers";

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "lighting-layers-setting-tests");

    public LightingLayersSettingTests() => EditorHistoryService.Current.Remove(Context);

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

    private static SceneComponent Create(string kind) => kind switch
    {
        "light" => new LightComponent(),
        "static" => new StaticModelComponent(),
        "skinned" => new SkinnedMeshComponent(),
        _ => new StaticModelSubMeshComponent(),
    };

    private static LightingLayers LayersOf(EntityComponent component) =>
        component is LightComponent light ? light.LightingLayers : ((PrimitiveComponent)component).LightingLayers;

    private static void SetLayers(EntityComponent component, LightingLayers layers)
    {
        if (component is LightComponent light)
        {
            light.LightingLayers = layers;
        }
        else
        {
            ((PrimitiveComponent)component).LightingLayers = layers;
        }
    }

    private static JObject Save(SceneComponent component)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { RootComponent = component }, node);
        return JObject.Parse(node.ToString());
    }

    private static SceneComponent Load(JObject node)
    {
        var entity = new Entity();
        entity.Load(node);
        return entity.RootComponent;
    }

    private static MGWindow NewWindow()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        return window;
    }

    [Theory]
    [InlineData("light", LightRow)]
    [InlineData("static", ModelRow)]
    [InlineData("skinned", ModelRow)]
    public void A_Box_Of_The_Inspector_Is_Undone_Redone_Saved_And_Read_Back(string kind, string row)
    {
        var component = Create(kind);
        var window = NewWindow();
        InspectorTree tree = ComponentEditorRegistry.Create(window, component, historyContext: Context).BuildTree();
        Assert.True(tree.TryFind(row, out InspectorNode node), row);
        var property = Assert.IsAssignableFrom<IInspectorProperty<LightingLayers>>(node.Property);
        var editor = Assert.IsType<LightingLayersValueEditor>(EditorInspectorOptions.CreateEditorRegistry().Resolve(property)(window));
        editor.Bind(property);
        editor.Refresh(force: true);

        editor.Boxes[2].IsChecked = true;
        editor.Refresh(force: true);
        editor.Boxes[0].IsChecked = false;
        Assert.Equal(LightingLayers.Layer3, LayersOf(component));

        Stack.Undo();
        Assert.Equal(LightingLayers.Layer1 | LightingLayers.Layer3, LayersOf(component));
        Stack.Undo();
        Assert.Equal(LightingLayers.Default, LayersOf(component));
        Stack.Redo();
        Stack.Redo();

        var saved = Save(component);
        Assert.Equal("Layer3", saved["root_component"]![LightingLayersText.Key]!.Value<string>());
        Assert.Equal(LightingLayers.Layer3, LayersOf(Load(saved)));
    }

    [Theory]
    [InlineData("light")]
    [InlineData("static")]
    [InlineData("skinned")]
    [InlineData("part")]
    public void The_Default_Layer_Is_Not_Written_And_Another_One_Survives_A_Second_Save(string kind)
    {
        var component = Create(kind);
        Assert.DoesNotContain(LightingLayersText.Key, Save(component).ToString());

        SetLayers(component, LightingLayers.Layer2 | LightingLayers.Layer16);
        var saved = Save(component);
        var loaded = Load(saved);

        Assert.Equal(LightingLayers.Layer2 | LightingLayers.Layer16, LayersOf(loaded));
        Assert.Equal("Layer2, Layer16", saved["root_component"]![LightingLayersText.Key]!.Value<string>());
        Assert.Equal(saved["root_component"]!.ToString(), Save(loaded)["root_component"]!.ToString());
        Assert.Equal(LightingLayers.Layer2 | LightingLayers.Layer16, LayersOf(component.Clone()));
    }

    [Theory]
    [InlineData(LightingLayers.None, "None")]
    [InlineData(LightingLayers.All, "All")]
    [InlineData(LightingLayers.Layer1, "Layer1")]
    [InlineData(LightingLayers.Layer1 | LightingLayers.Layer4 | LightingLayers.Layer10, "Layer1, Layer4, Layer10")]
    public void The_Text_Of_A_Mask_Is_Read_Back(LightingLayers layers, string text)
    {
        Assert.Equal(text, LightingLayersText.Format(layers));
        Assert.Equal(layers, LightingLayersText.Read(new JObject { [LightingLayersText.Key] = text }, "test"));
    }

    [Theory]
    [InlineData("\"Layer99\"")]
    [InlineData("true")]
    [InlineData("[1]")]
    [InlineData("null")]
    public void A_Value_That_Cannot_Be_Read_Gives_The_Default_Layer(string json)
    {
        var node = Save(new StaticModelComponent());
        node["root_component"]![LightingLayersText.Key] = JToken.Parse(json);

        Assert.Equal(LightingLayers.Default, LayersOf(Load(node)));
    }

    [Theory]
    [InlineData(LightingLayers.Default, "Default")]
    [InlineData(LightingLayers.None, "None")]
    [InlineData(LightingLayers.All, "All")]
    [InlineData(LightingLayers.Layer2 | LightingLayers.Layer5, "2, 5")]
    public void The_Button_Says_Which_Layers_Are_Set(LightingLayers layers, string text) =>
        Assert.Equal(text, LightingLayersValueEditor.Summarize(layers));

    /// <summary>The value column is about 107 pixels wide in the default layout of the editor.</summary>
    [Theory]
    [InlineData(107, 2)]
    [InlineData(260, 5)]
    public void Every_Box_Is_Inside_The_Value_Column(int width, int columns)
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        var editor = new LightingLayersValueEditor(window) { IsOpen = true };
        editor.Element.PreferredWidth = width;
        editor.Element.HorizontalAlignment = HorizontalAlignment.Left;
        window.SetContent(editor.Element);
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 16);

        Assert.Equal(width, editor.Element.LayoutBounds.Width);
        Assert.All(editor.Boxes, box =>
        {
            Assert.True(box.LayoutBounds.Width > 40, box.LayoutBounds.ToString());
            Assert.True(editor.Element.LayoutBounds.Contains(box.LayoutBounds), $"{box.LayoutBounds} in {editor.Element.LayoutBounds}");
        });
        Assert.Equal(columns, editor.Boxes.Select(box => box.LayoutBounds.Left).Distinct().Count());
    }

    [Fact]
    public void The_Button_Opens_And_Closes_The_Sixteen_Boxes()
    {
        var editor = new LightingLayersValueEditor(NewWindow());

        Assert.False(editor.IsOpen);
        editor.IsOpen = true;
        Assert.True(editor.IsOpen);
        Assert.Equal(16, editor.Boxes.Length);
    }
}
