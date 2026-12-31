#nullable enable

using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The hierarchy shows every entity the view holds selected, not only the one the editor edits.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntitiesPanelMultiSelectionTests
{
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private readonly World _world = new() { Name = "TestWorld" };
    private readonly List<Entity> _viewSelection = [];
    private readonly EntitiesPanel _panel;
    private readonly Entity _first;
    private readonly Entity _second;
    private readonly Entity _third;
    private int _clock;

    public EntitiesPanelMultiSelectionTests()
    {
        _panel = new EntitiesPanel(_harness.Window, () => _world, target => target.UnionWith(_viewSelection));
        _first = Add("first");
        _second = Add("second");
        _third = Add("third");
        _harness.Window.SetContent(_panel.CreateContent());
        Frame();
    }

    [Fact]
    public void TheOtherSelectedEntities_AreHighlighted_AndCounted()
    {
        Select(_first, _second, _third);

        Assert.Same(ItemOf(_first), Tree.SelectedItem);
        Assert.Equal([_second, _third], Highlighted());
        Assert.Equal("3 entities - 3 selected", Summary);
    }

    [Fact]
    public void AnEntityLeavingTheSelection_LosesItsHighlight()
    {
        Select(_first, _second, _third);

        Select(_first, _third);

        Assert.Equal([_third], Highlighted());
        Assert.Equal("3 entities - 2 selected", Summary);
    }

    [Fact]
    public void ASelectionOfOne_HighlightsNothingElse()
    {
        Select(_first, _second);

        Select(_second);

        Assert.Same(ItemOf(_second), Tree.SelectedItem);
        Assert.Empty(Highlighted());
        Assert.Equal("3 entities - 1 selected", Summary);
    }

    [Fact]
    public void AViewSelectionThatDoesNotHoldTheEditedEntity_IsIgnored()
    {
        Select(_first, _second);

        _panel.SetSelectionState(null, _third, 1);
        Frame();

        Assert.Empty(Highlighted());
        Assert.Equal("3 entities - 1 selected", Summary);
    }

    [Fact]
    public void ARebuiltTree_KeepsTheHighlight()
    {
        Select(_first, _second);

        _panel.Refresh();
        _panel.SetSelectionState(null, _first, 1);
        Frame();

        Assert.Equal([_second], Highlighted());
        Assert.Equal("3 entities - 2 selected", Summary);
    }

    private void Select(params Entity[] entities)
    {
        _viewSelection.Clear();
        _viewSelection.AddRange(entities);
        _panel.SetSelectionState(null, entities[0], 1);
        Frame();
    }

    private void Frame()
    {
        _panel.Update();
        _harness.AdvanceFrame(_clock += 16);
        _harness.AdvanceFrame(_clock += 16);
    }

    private Entity Add(string name)
    {
        var entity = new Entity { Name = name };
        EditorWorldEditingService.AddEntity(_world, entity);
        return entity;
    }

    private MGTreeView Tree => (MGTreeView)Field("_treeView");

    private MGTreeViewItem ItemOf(Entity entity) => ((Dictionary<Entity, MGTreeViewItem>)Field("_entityToItem"))[entity];

    private Entity[] Highlighted() => new[] { _first, _second, _third }.Where(entity => ItemOf(entity).IsExtraSelected).ToArray();

    private string Summary => ((MGTextBlock)Field("_summaryText")).Text;

    private object Field(string name) => typeof(EntitiesPanel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_panel)!;
}
