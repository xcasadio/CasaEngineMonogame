using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The draw order of a particle system in the Inspector (ADR-0590): shown, undone, redone, saved and read back.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParticleSystemDrawOrderInspectorTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "particle-system-draw-order-tests");

    public ParticleSystemDrawOrderInspectorTests() => EditorHistoryService.Current.Remove(Context);

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    [Fact]
    public void TheDrawOrder_IsARow_UndoneRedoneSavedAndReadBack()
    {
        var smoke = new ParticleSystemComponent();
        var entity = new Entity { Name = "Smoke", RootComponent = smoke };
        Assert.Null(Saved(entity)["root_component"]!["draw_order"]);

        var tree = ComponentEditorRegistry.Create(null, smoke, null, Context).BuildTree();
        Assert.True(tree.TryFind("Properties/DrawOrder", out var node));
        var row = Assert.IsAssignableFrom<IInspectorProperty<int>>(node.Property);
        Assert.Equal(0, row.GetValue());
        Assert.True(row.TrySetValue(2));
        Assert.Equal(2, smoke.DrawOrder);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(0, smoke.DrawOrder);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(2, smoke.DrawOrder);

        JObject saved = Saved(entity);
        Assert.Equal(2, (int)saved["root_component"]!["draw_order"]!);
        var loaded = new Entity();
        loaded.Load(saved);
        Assert.Equal(2, Assert.IsType<ParticleSystemComponent>(loaded.RootComponent).DrawOrder);
    }

    private static JObject Saved(Entity entity)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        return node;
    }
}
