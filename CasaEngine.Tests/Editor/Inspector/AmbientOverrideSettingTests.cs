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
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>The ambient of a model: the row, the history, the file and the copies (ADR-0608).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AmbientOverrideSettingTests : IDisposable
{
    private const string Key = "ambient_override";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "ambient-override-setting-tests");

    public AmbientOverrideSettingTests() => EditorHistoryService.Current.Remove(Context);

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

    private static PrimitiveComponent Create(string kind) => kind switch
    {
        "static" => new StaticModelComponent(),
        "skinned" => new SkinnedMeshComponent(),
        _ => new StaticModelSubMeshComponent(),
    };

    private static JObject Save(SceneComponent component)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { RootComponent = component }, node);
        return JObject.Parse(node.ToString());
    }

    private static PrimitiveComponent Load(JObject node)
    {
        var entity = new Entity();
        entity.Load(node);
        return (PrimitiveComponent)entity.RootComponent;
    }

    [Theory]
    [InlineData("static")]
    [InlineData("skinned")]
    public void The_Row_Sets_Clears_And_Undoes_The_Ambient(string kind)
    {
        var model = Create(kind);
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        InspectorTree tree = ComponentEditorRegistry.Create(window, model, historyContext: Context).BuildTree();
        Assert.True(tree.TryFind("Properties/Rendering/AmbientOverride", out InspectorNode node));
        var property = Assert.IsAssignableFrom<IInspectorProperty<Color?>>(node.Property);
        var editor = Assert.IsType<EditorOptionalColorValueEditor>(EditorInspectorOptions.CreateEditorRegistry().Resolve(property)(window));
        editor.Bind(property);
        editor.Refresh(force: true);
        Assert.False(editor.CheckBox.IsChecked);
        Assert.Equal(Visibility.Collapsed, editor.Field.Visibility);

        editor.CheckBox.IsChecked = true;
        Assert.Equal(Color.Black, model.AmbientOverride);
        Assert.True(property.TrySetValue(new Color(10, 200, 30)));
        editor.Refresh(force: true);
        Assert.Equal(Visibility.Visible, editor.Field.Visibility);
        Assert.Equal(new Color(10, 200, 30), editor.Field.Model.Value!.Value.ToXnaColor());

        editor.CheckBox.IsChecked = false;
        Assert.Null(model.AmbientOverride);
        Stack.Undo();
        Assert.Equal(new Color(10, 200, 30), model.AmbientOverride);
        Stack.Undo();
        Stack.Undo();
        Assert.Null(model.AmbientOverride);
        Stack.Redo();
        Assert.Equal(Color.Black, model.AmbientOverride);
    }

    /// <summary>The inspector reuses its editors from one object to the next.</summary>
    [Fact]
    public void An_Editor_Given_To_Another_Model_Forgets_The_Colour_Of_The_First()
    {
        var red = new StaticModelComponent { AmbientOverride = Color.Red };
        var plain = new StaticModelComponent();
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        var editor = new EditorOptionalColorValueEditor(window);
        foreach (var model in new[] { red, plain })
        {
            editor.Unbind();
            Assert.True(ComponentEditorRegistry.Create(window, model, historyContext: Context).BuildTree()
                .TryFind("Properties/Rendering/AmbientOverride", out InspectorNode node));
            editor.Bind(node.Property);
            editor.Refresh(force: true);
            Assert.Equal(model == red, editor.CheckBox.IsChecked);
        }

        editor.CheckBox.IsChecked = true;
        Assert.Equal(Color.Black, plain.AmbientOverride);
        Assert.Equal(Color.Red, red.AmbientOverride);

        editor.SetReadOnly(true);
        Assert.True(editor.CheckBox.IsReadonly);
        Assert.True(editor.Field.IsReadOnly);
    }

    /// <summary>The component of a game shows both rows too, so both are written.</summary>
    [Fact]
    public void A_Component_Of_A_Game_Writes_Its_Layers_And_Its_Ambient()
    {
        Assert.DoesNotContain(Key, Save(new GameComponent()).ToString());

        var node = Save(new GameComponent { LightingLayers = LightingLayers.Layer3, AmbientOverride = Color.Blue })["root_component"]!;
        var loaded = new GameComponent();
        loaded.Load((JObject)node);

        Assert.Equal(LightingLayers.Layer3, loaded.LightingLayers);
        Assert.Equal(Color.Blue, loaded.AmbientOverride);
    }

    private sealed class GameComponent : PrimitiveComponent
    {
        public GameComponent()
        {
        }

        private GameComponent(GameComponent other)
            : base(other)
        {
        }

        public override EntityComponent Clone() => new GameComponent(this);
    }

    [Theory]
    [InlineData("static")]
    [InlineData("skinned")]
    [InlineData("part")]
    public void No_Ambient_Is_Not_Written_And_A_Colour_Survives_A_Second_Save(string kind)
    {
        var model = Create(kind);
        Assert.DoesNotContain(Key, Save(model).ToString());

        model.AmbientOverride = new Color(0, 64, 255);
        var saved = Save(model);
        var loaded = Load(saved);

        Assert.Equal(new Color(0, 64, 255), loaded.AmbientOverride);
        Assert.Equal(saved["root_component"]!.ToString(), Save(loaded)["root_component"]!.ToString());
        Assert.Equal(new Color(0, 64, 255), ((PrimitiveComponent)model.Clone()).AmbientOverride);
    }

    [Theory]
    [InlineData("\"red\"")]
    [InlineData("12")]
    [InlineData("[1, 2]")]
    [InlineData("{}")]
    [InlineData("{ \"r\": 300, \"g\": 0, \"b\": 0, \"a\": 255 }")]
    [InlineData("null")]
    public void A_Value_That_Cannot_Be_Read_Keeps_The_Ambient_Of_The_World(string json)
    {
        var node = Save(new StaticModelComponent());
        node["root_component"]![Key] = JToken.Parse(json);

        Assert.Null(Load(node).AmbientOverride);
    }
}
