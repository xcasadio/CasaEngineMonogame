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
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The hierarchy panel changes, once per frame, only the rows of the entities that entered or left the world since the last one,
/// and keeps what the tree showed: order of the world, selection, open folders, scroll position.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntitiesPanelRowUpdateTests
{
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private readonly World _world = new() { Name = "TestWorld" };
    private readonly EntitiesPanel _panel;
    private World _current;
    private int _clock;

    public EntitiesPanelRowUpdateTests()
    {
        _current = _world;
        _panel = new EntitiesPanel(_harness.Window, () => _current);
    }

    private MGTreeView Tree => (MGTreeView)typeof(EntitiesPanel).GetField("_treeView", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_panel)!;

    private Entity? Selected => Tree.SelectedItem is { } item ? EntityOf(item) : null;

    private Entity? EntityOf(MGTreeViewItem item)
    {
        var map = (Dictionary<MGTreeViewItem, Entity>)typeof(EntitiesPanel)
            .GetField("_itemToEntity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_panel)!;
        return map.GetValueOrDefault(item);
    }

    private MGTreeViewItem ItemOf(Entity entity)
    {
        var map = (Dictionary<Entity, MGTreeViewItem>)typeof(EntitiesPanel)
            .GetField("_entityToItem", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_panel)!;
        return map[entity];
    }

    private Entity Add(string name, World? world = null)
    {
        var entity = new Entity { Name = name };
        EditorWorldEditingService.AddEntity(world ?? _world, entity);
        return entity;
    }

    private Entity Root(string name, params string[] children)
    {
        var entity = new Entity { Name = name };
        foreach (var child in children)
        {
            entity.AddChild(new Entity { Name = child });
        }

        EditorWorldEditingService.AddEntity(_world, entity);
        return entity;
    }

    private IReadOnlyList<MGTreeViewItem> Rows => Tree.Items[0].Items;

    private string[] Names(IReadOnlyList<MGTreeViewItem>? rows = null) => (rows ?? Rows).Select(row => EntityOf(row)!.Name).ToArray();

    private string Summary => ((MGTextBlock)typeof(EntitiesPanel)
        .GetField("_summaryText", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_panel)!).Text;

    private void Show()
    {
        _harness.Window.SetContent(_panel.CreateContent());
        Frame();
    }

    private void Frame()
    {
        _panel.Update();
        _harness.AdvanceFrame(_clock += 16);
        _harness.AdvanceFrame(_clock += 16);
    }

    [Fact]
    public void AnEntityEnteringLast_IsPlacedWithoutReadingTheSiblingsBeforeIt()
    {
        for (var i = 0; i < 50; i++)
        {
            Add("e" + i);
        }

        Show();
        int read = _panel.SiblingReadCount;

        Add("a");
        Add("b");
        Add("c");
        Frame();

        // Each one reads only the siblings that entered after it: two, one and none, plus itself.
        Assert.Equal(6, _panel.SiblingReadCount - read);
        Assert.Equal(["e49", "a", "b", "c"], Names().TakeLast(4));
    }

    /// <summary>The rows built, and the trees built again, by a change and the next frames.</summary>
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
    public void AnAddition_ToALargeWorld_BuildsOneRow_AndKeepsTheOthers()
    {
        for (int i = 0; i < 1000; i++)
        {
            Add($"entity {i}");
        }

        Show();
        var before = Rows.ToArray();

        Assert.Equal((1, 0), CostOf(() => Add("new")));

        Assert.Equal(1001, Rows.Count);
        Assert.Equal(before, Rows.Take(1000));
        Assert.Equal("new", EntityOf(Rows[^1])!.Name);
    }

    [Fact]
    public void AnEntityPutBackAtItsPlace_GetsItsRowThere()
    {
        Add("a");
        var b = Add("b");
        Add("c");
        Show();
        var placement = new EntityWorldPlacement(b, null);
        placement.Leave(_world);
        Frame();

        Assert.Equal((1, 0), CostOf(() => placement.Enter(_world)));

        Assert.Equal(["a", "b", "c"], Names());
    }

    [Fact]
    public void ARemoval_BuildsNoRow_AndKeepsTheOthers()
    {
        var entities = Enumerable.Range(0, 10).Select(i => Add($"entity {i}")).ToList();
        Show();
        var others = Rows.Where(row => EntityOf(row) != entities[0]).ToArray();

        Assert.Equal((0, 0), CostOf(() => EditorWorldEditingService.RemoveEntity(_world, entities[0])));

        Assert.Equal(others, Rows);
    }

    [Fact]
    public void ManyRemovalsAndAdditions_InOneFrame_ChangeOnlyTheirRows()
    {
        var old = Enumerable.Range(0, 160).Select(i => Add($"old {i}")).ToList();
        Show();

        var cost = CostOf(() =>
        {
            foreach (var entity in old)
            {
                EditorWorldEditingService.RemoveEntity(_world, entity);
            }

            for (int i = 0; i < 160; i++)
            {
                Add($"new {i}");
            }
        });

        Assert.Equal((160, 0), cost);
        Assert.Equal(Enumerable.Range(0, 160).Select(i => $"new {i}"), Names());
    }

    [Fact]
    public void NothingChanged_BuildsNothing()
    {
        Add("a");
        Show();

        Assert.Equal((0, 0), CostOf(() => { }));
    }

    [Fact]
    public void AGroup_GivesARowToEachOfItsEntities_AndTakesThemBack()
    {
        Add("first");
        Show();
        Entity? root = null;

        Assert.Equal((3, 0), CostOf(() => root = Root("root", "one", "two")));
        Assert.Equal(new[] { "one", "two" }, Names(ItemOf(root!).Items));

        Assert.Equal((0, 0), CostOf(() => EditorWorldEditingService.RemoveEntity(_world, root!)));
        Assert.Equal(new[] { "first" }, Names());
    }

    [Fact]
    public void AnEntityThatEntersAndLeavesInTheSameFrame_GetsNoRow()
    {
        Add("first");
        Show();

        var cost = CostOf(() => EditorWorldEditingService.RemoveEntity(_world, Root("effect", "element")));

        Assert.Equal((0, 0), cost);
        Assert.Equal(new[] { "first" }, Names());
    }

    [Fact]
    public void AnEntityThatLeavesAndComesBack_GetsANewRowAtTheEnd_AsInTheWorld()
    {
        var first = Add("first");
        Add("second");
        Show();

        var cost = CostOf(() =>
        {
            EditorWorldEditingService.RemoveEntity(_world, first);
            EditorWorldEditingService.AddEntity(_world, first);
        });

        Assert.Equal((1, 0), cost);
        Assert.Equal(new[] { "second", "first" }, Names());
    }

    [Fact]
    public void AnEntityAddedTwiceAroundAnother_KeepsTheOrderOfTheWorld()
    {
        Show();
        var a = new Entity { Name = "a" };

        Frame();
        EditorWorldEditingService.AddEntity(_world, a);
        Add("b");
        EditorWorldEditingService.RemoveEntity(_world, a);
        EditorWorldEditingService.AddEntity(_world, a);
        Frame();

        Assert.Equal(new[] { "b", "a" }, Names());
    }

    [Fact]
    public void AnUndoneRemoval_PutsTheRowBackAtTheEndOfItsParent()
    {
        var root = Root("root", "one", "two");
        Show();
        ItemOf(root).Expand();
        var one = root.Children.First();

        CostOf(() => EditorWorldEditingService.DetachEntity(_world, one));
        CostOf(() => EditorWorldEditingService.AttachEntity(_world, one, root));

        Assert.Equal(new[] { "two", "one" }, Names(ItemOf(root).Items));
        Assert.True(ItemOf(root).IsExpanded);
    }

    [Fact]
    public void AChangeOfParent_MovesTheRow()
    {
        var from = Root("from", "child");
        var to = Root("to");
        Show();
        var child = from.Children.First();

        var cost = CostOf(() =>
        {
            EditorWorldEditingService.DetachEntity(_world, child);
            EditorWorldEditingService.AttachEntity(_world, child, to);
        });

        Assert.Equal((1, 0), cost);
        Assert.Empty(ItemOf(from).Items);
        Assert.Same(ItemOf(to), ItemOf(child).ParentItem);
    }

    [Fact]
    public void RemovingTheSelectedEntityAmongOthers_ClearsTheSelection_AndBuildsNothing()
    {
        var first = Add("first");
        var second = Add("second");
        Show();
        _panel.SetSelectedEntity(first);
        var reported = new List<Entity?>();
        _panel.SelectedEntityChanged += entity =>
        {
            reported.Add(entity);
            // What the editor does when the panel reports a selection.
            _panel.SetSelectionState(null, entity, entity != null ? 1 : 0);
        };

        var cost = CostOf(() =>
        {
            EditorWorldEditingService.RemoveEntity(_world, first);
            EditorWorldEditingService.RemoveEntity(_world, second);
        });

        Assert.Equal((0, 0), cost);
        Assert.Equal(new Entity?[] { null }, reported);
        Assert.Null(Tree.SelectedItem);
    }

    [Fact]
    public void SelectingAnEntityJustAdded_RevealsIt()
    {
        var parent = Add("parent");
        Show();
        var child = new Entity { Name = "child" };

        var cost = CostOf(() =>
        {
            var root = new Entity { Name = "root" };
            root.AddChild(child);
            EditorWorldEditingService.AddEntity(_world, root);
            _panel.SetSelectedEntity(child);
            Add("after");
        });

        Assert.Equal((3, 0), cost);
        Assert.Same(child, Selected);
        Assert.True(ItemOf(child).ParentItem.IsExpanded);
        Assert.False(ItemOf(parent).IsExpanded);
    }

    [Fact]
    public void RemovingAndAddingBackTheSelectedEntity_KeepsItSelected()
    {
        var entity = Add("undone");
        Show();
        _panel.SetSelectedEntity(entity);

        EditorWorldEditingService.RemoveEntity(_world, entity);
        EditorWorldEditingService.AddEntity(_world, entity);
        // What the undo of a command does after it.
        _panel.SetSelectedEntity(entity);
        Frame();

        Assert.Same(entity, Selected);
    }

    [Fact]
    public void AChangeElsewhere_KeepsTheSelection_TheOpenFolder_AndTheScrollPosition()
    {
        var root = Root("root", "child");
        for (int i = 0; i < 200; i++)
        {
            Add($"entity {i}");
        }

        Show();
        _panel.SetSelectedEntity(root);
        ItemOf(root).Expand();
        Tree.ScrollViewer.VerticalOffset = 300;
        Frame();
        float offset = Tree.ScrollViewer.VerticalOffset;
        Assert.True(offset > 0);
        var selected = Tree.SelectedItem;

        Add("one more");
        Frame();

        Assert.Same(selected, Tree.SelectedItem);
        Assert.True(ItemOf(root).IsExpanded);
        Assert.Equal(offset, Tree.ScrollViewer.VerticalOffset);
    }

    [Fact]
    public void AddingEntities_AndSelectingTheSameRowAgain_KeepsTheView_AndARowAboveComesIntoView()
    {
        var entities = Enumerable.Range(0, 200).Select(i => Add($"entity {i}")).ToList();
        Show();
        _panel.SetSelectedEntity(entities[60]);
        Frame();
        float offset = Tree.ScrollViewer.VerticalOffset;

        for (int i = 0; i < 4; i++)
        {
            Add($"new {i}");
            _panel.SetSelectedEntity(entities[60]);
            Frame();
        }

        Assert.Equal(offset, Tree.ScrollViewer.VerticalOffset);

        EditorWorldEditingService.RemoveEntity(_world, entities[150]);
        _panel.SetSelectedEntity(entities[5]);
        Frame();

        var row = ItemOf(entities[5]);
        float top = row.LayoutBounds.Top - Tree.ScrollViewer.Content!.LayoutBounds.Top;
        Assert.InRange(top, Tree.ScrollViewer.VerticalOffset, Tree.ScrollViewer.VerticalOffset + Tree.ScrollViewer.ContentViewport.Height - row.LayoutBounds.Height);
    }

    [Fact]
    public void TheSummary_CountsTheEntities()
    {
        Add("a");
        Show();

        CostOf(() => Root("root", "child"));
        Assert.Equal("3 entities", Summary);

        CostOf(() => EditorWorldEditingService.RemoveEntity(_world, _world.Entities[1]));
        Assert.Equal("1 entity", Summary);
    }

    [Fact]
    public void AClearedWorld_IsBuiltAgain()
    {
        Add("a");
        Show();

        var cost = CostOf(() =>
        {
            _world.ClearEntities();
            Add("b");
        });

        Assert.Equal((1, 1), cost);
        Assert.Equal(new[] { "b" }, Names());
    }

    [Fact]
    public void AHiddenEntity_IsDimmedAgain_AtTheNextChangeOfTheTree()
    {
        var entity = Add("a");
        Show();
        entity.IsVisible = false;

        CostOf(() => Add("b"));

        var header = (MGStackPanel)ItemOf(entity).Header;
        Assert.Equal(0.5f, header.Children.OfType<MGTextBlock>().Single().Opacity);
    }

    private MGTextBlock NameBlockOf(Entity entity)
        => ((MGStackPanel)ItemOf(entity).Header).Children.OfType<MGTextBlock>().Single();

    [Fact]
    public void ARename_ChangesTheTextOfTheRow_AndBuildsNothing()
    {
        var entity = Add("before");
        Add("other");
        Show();
        _panel.SetSelectedEntity(entity);
        var row = ItemOf(entity);

        Assert.Equal((0, 0), CostOf(() => entity.Name = "after"));
        Assert.Equal("after", NameBlockOf(entity).Text);

        Assert.Equal((0, 0), CostOf(() =>
        {
            entity.Name = "twice";
            entity.Name = "after [again]";
        }));
        Assert.Equal(FTTokenizer.EscapeMarkdown("after [again]"), NameBlockOf(entity).Text);
        Assert.Same(row, ItemOf(entity));
        Assert.Same(row, Tree.SelectedItem);
    }

    [Fact]
    public void HidingAndShowingAnEntity_DimsItsRowAndThoseOfItsChildren_AndBuildsNothing()
    {
        var root = Root("root", "child");
        var other = Add("other");
        Show();
        var child = root.Children.First();

        Assert.Equal((0, 0), CostOf(() =>
        {
            root.IsVisible = false;
            _panel.RefreshRowOpacities();
        }));
        Assert.Equal(new[] { 0.5f, 0.5f, 1f }, new[] { root, child, other }.Select(x => NameBlockOf(x).Opacity));

        Assert.Equal((0, 0), CostOf(() =>
        {
            root.IsVisible = true;
            _panel.RefreshRowOpacities();
        }));
        Assert.Equal(new[] { 1f, 1f, 1f }, new[] { root, child, other }.Select(x => NameBlockOf(x).Opacity));
    }

    [Fact]
    public void AnotherWorld_IsShown_AndTheFormerOneIsNoLongerHeard()
    {
        Add("a");
        Show();
        var other = new World { Name = "PlayCopy" };
        Add("b", other);

        _current = other;
        Frame();

        Assert.Equal("b", EntityOf(Tree.Items[0].Items[0])!.Name);
        Assert.Equal((0, 0), CostOf(() => Add("heard by no one")));
    }

    [Fact]
    public void APanelThatIsNotShown_FollowsTheWorld()
    {
        _panel.CreateContent();

        Assert.Equal((2, 0), CostOf(() =>
        {
            Add("a");
            Add("b");
        }));
        Assert.Equal(2, Tree.Items[0].Items.Count);
    }

    [Fact]
    public void APanelWithoutContent_KeepsNoNote()
    {
        _panel.Update();

        Add("a");
        _panel.Update();

        Assert.Equal((0, 0), (_panel.RowBuildCount, _panel.TreeRebuildCount));
    }
}
