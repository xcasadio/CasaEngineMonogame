#nullable enable

using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// With a filter typed, the hierarchy keeps changing only the rows concerned: an entity shows with the parents that lead to it,
/// at the place the world gives it, and a selected entity the filter hides builds nothing.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntitiesPanelFilterTests
{
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private readonly World _world = new() { Name = "TestWorld" };
    private readonly EntitiesPanel _panel;
    private int _clock;

    public EntitiesPanelFilterTests()
    {
        _panel = new EntitiesPanel(_harness.Window, () => _world);
    }

    private T Field<T>(string name) => (T)typeof(EntitiesPanel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_panel)!;

    private MGTreeView Tree => Field<MGTreeView>("_treeView");

    private Entity? EntityOf(MGTreeViewItem item) => Field<Dictionary<MGTreeViewItem, Entity>>("_itemToEntity").GetValueOrDefault(item);

    private string Describe() => string.Join(",", Tree.Items[0].Items.Select(Describe));

    private string Describe(MGTreeViewItem item)
        => EntityOf(item)!.Name + (item.Items.Count == 0 ? string.Empty : "(" + string.Join(",", item.Items.Select(Describe)) + ")");

    private Entity Add(string name, Entity? parent = null)
    {
        var entity = new Entity { Name = name };
        EditorWorldEditingService.AttachEntity(_world, entity, parent);
        return entity;
    }

    private void Show(string filter)
    {
        _harness.Window.SetContent(_panel.CreateContent());
        Frame();
        Field<MGTextBox>("_searchBox").SetText(filter);
        Frame();
    }

    private void Frame()
    {
        _panel.Update();
        _harness.AdvanceFrame(_clock += 16);
        _harness.AdvanceFrame(_clock += 16);
    }

    private (int Rows, int Rebuilds) CostOf(Action change)
    {
        int rows = _panel.RowBuildCount;
        int rebuilds = _panel.TreeRebuildCount;
        change();
        _panel.Update();
        _panel.Update();
        return (_panel.RowBuildCount - rows, _panel.TreeRebuildCount - rebuilds);
    }

    [Fact]
    public void AnEntityOfTheMiddle_ThatGainsAMatchingChild_AppearsAtItsPlace()
    {
        Add("enemy one");
        var middle = Add("group");
        Add("enemy two");
        Show("enemy");
        Assert.Equal("enemy one,enemy two", Describe());

        Assert.Equal((2, 0), CostOf(() => Add("enemy three", middle)));

        Assert.Equal("enemy one,group(enemy three),enemy two", Describe());
    }

    [Fact]
    public void AnEntityOfTheMiddle_RenamedToMatch_AppearsAtItsPlace()
    {
        Add("enemy one");
        var middle = Add("other");
        Add("enemy two");
        Show("enemy");

        Assert.Equal((1, 0), CostOf(() => middle.Name = "enemy between"));
        Assert.Equal("enemy one,enemy between,enemy two", Describe());

        Assert.Equal((0, 0), CostOf(() => middle.Name = "other"));
        Assert.Equal("enemy one,enemy two", Describe());
    }

    [Fact]
    public void ARename_UnderAFilter_ShowsAndHidesTheParentsThatOnlyLeadToIt()
    {
        var group = Add("group");
        var holder = Add("holder", group);
        var leaf = Add("leaf", holder);
        var matching = Add("orc chief");
        var soldier = Add("soldier", matching);
        Show("orc");
        Assert.Equal("orc chief", Describe());

        Assert.Equal((3, 0), CostOf(() => leaf.Name = "orc"));
        Assert.Equal("group(holder(orc)),orc chief", Describe());

        Assert.Equal((0, 0), CostOf(() => leaf.Name = "leaf"));
        Assert.Equal("orc chief", Describe());

        // A parent keeps its row for a child that takes a matching name in the same frame as it loses its own.
        Assert.Equal((1, 0), CostOf(() =>
        {
            matching.Name = "chief";
            soldier.Name = "orc soldier";
        }));
        Assert.Equal("chief(orc soldier)", Describe());
    }

    [Fact]
    public void AParent_ShowsAndHides_WithItsLastMatchingChild()
    {
        var first = Add("enemy one");
        var group = Add("group");
        var holder = Add("holder", group);
        Show("orc");
        Assert.Equal(string.Empty, Describe());
        Entity? child = null;

        Assert.Equal((3, 0), CostOf(() => child = Add("orc", holder)));
        Assert.Equal("group(holder(orc))", Describe());

        Assert.Equal((0, 0), CostOf(() => EditorWorldEditingService.DetachEntity(_world, child!)));
        Assert.Equal(string.Empty, Describe());

        Assert.Equal((0, 0), CostOf(() => EditorWorldEditingService.RemoveEntity(_world, first)));
    }

    [Fact]
    public void AParent_ThatStillHasAMatchingChild_OrMatchesItself_Stays()
    {
        var group = Add("group");
        var one = Add("orc one", group);
        Add("orc two", group);
        var matching = Add("orc chief");
        var soldier = Add("orc soldier", matching);
        Show("orc");

        Assert.Equal((0, 0), CostOf(() =>
        {
            EditorWorldEditingService.DetachEntity(_world, one);
            EditorWorldEditingService.DetachEntity(_world, soldier);
        }));

        Assert.Equal("group(orc two),orc chief", Describe());
    }

    [Fact]
    public void AnEnteredEntity_ThatDoesNotMatch_GetsNoRow()
    {
        Add("enemy");
        Show("enemy");

        Assert.Equal((0, 0), CostOf(() => Add("tree", Add("forest"))));

        Assert.Equal("enemy", Describe());
    }

    [Fact]
    public void SelectingAnEntityTheFilterHides_BuildsNothing_AndClearsTheSelectionOfTheTree()
    {
        var enemy = Add("enemy");
        var tree = Add("tree");
        Show("enemy");
        _panel.SetSelectedEntity(enemy);
        Assert.NotNull(Tree.SelectedItem);

        Assert.Equal((0, 0), CostOf(() => _panel.SetSelectedEntity(tree)));
        Assert.Null(Tree.SelectedItem);

        // The same when the selection is asked while a change waits.
        Assert.Equal((0, 0), CostOf(() =>
        {
            Add("bush");
            _panel.SetSelectedEntity(tree);
        }));
        Assert.Null(Tree.SelectedItem);
    }

    [Fact]
    public void TheSelectedRow_OfAnEntityThatMatches_StaysSelected_WhenOthersEnter()
    {
        var enemy = Add("enemy one");
        Show("enemy");
        _panel.SetSelectedEntity(enemy);
        var selected = Tree.SelectedItem;

        CostOf(() => Add("enemy two"));

        Assert.Same(selected, Tree.SelectedItem);
    }
}
