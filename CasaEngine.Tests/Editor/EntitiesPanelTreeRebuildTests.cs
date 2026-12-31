#nullable enable

using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The hierarchy panel builds its tree once per frame at most, whatever the number of entities that entered or left the world
/// since the last one, and keeps what the tree showed: selection, open folders, scroll position.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntitiesPanelTreeRebuildTests
{
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private readonly World _world = new() { Name = "TestWorld" };
    private readonly EntitiesPanel _panel;
    private World _current;
    private int _clock;

    public EntitiesPanelTreeRebuildTests()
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

    private int RebuildsOf(Action change)
    {
        int before = _panel.TreeRebuildCount;
        change();
        _panel.Update();
        _panel.Update();
        return _panel.TreeRebuildCount - before;
    }

    [Fact]
    public void ManyRemovalsAndAdditions_InOneFrame_RebuildOnce()
    {
        var old = Enumerable.Range(0, 160).Select(i => Add($"old {i}")).ToList();
        Show();

        int rebuilds = RebuildsOf(() =>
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

        Assert.Equal(1, rebuilds);
        Assert.Equal(160, Tree.Items[0].Items.Count);
    }

    [Fact]
    public void NothingChanged_RebuildsNothing()
    {
        Add("a");
        Show();

        Assert.Equal(0, RebuildsOf(() => { }));
    }

    [Fact]
    public void RemovingTheSelectedEntityAmongOthers_ClearsTheSelection_AndRebuildsOnce()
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

        int rebuilds = RebuildsOf(() =>
        {
            EditorWorldEditingService.RemoveEntity(_world, first);
            EditorWorldEditingService.RemoveEntity(_world, second);
        });

        Assert.Equal(1, rebuilds);
        Assert.Equal(new Entity?[] { null }, reported);
        Assert.Null(Tree.SelectedItem);
    }

    [Fact]
    public void SelectingAnEntityJustAdded_RevealsIt_WithOneRebuild()
    {
        var parent = Add("parent");
        Show();
        var child = new Entity { Name = "child" };

        int rebuilds = RebuildsOf(() =>
        {
            var root = new Entity { Name = "root" };
            root.AddChild(child);
            EditorWorldEditingService.AddEntity(_world, root);
            _panel.SetSelectedEntity(child);
            Add("after");
        });

        Assert.Equal(1, rebuilds);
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
        var restored = Add("restored");
        _panel.SetSelectedEntity(restored);
        Frame();

        Assert.Same(restored, Selected);
    }

    [Fact]
    public void AnOpenFolder_StaysOpen()
    {
        var root = new Entity { Name = "root" };
        root.AddChild(new Entity { Name = "child" });
        EditorWorldEditingService.AddEntity(_world, root);
        Show();
        ItemOf(root).Expand();

        Assert.Equal(1, RebuildsOf(() => Add("other")));

        Assert.True(ItemOf(root).IsExpanded);
    }

    [Fact]
    public void TheScrollPosition_IsKept_WhenNothingIsSelected()
    {
        for (int i = 0; i < 200; i++)
        {
            Add($"entity {i}");
        }

        Show();
        Tree.ScrollViewer.VerticalOffset = 300;
        Frame();
        float offset = Tree.ScrollViewer.VerticalOffset;
        Assert.True(offset > 0);

        Add("one more");
        Frame();

        Assert.Equal(offset, Tree.ScrollViewer.VerticalOffset);
    }

    [Fact]
    public void ARename_IsShownAfterOneRebuild()
    {
        var entity = Add("before");
        Show();

        Assert.Equal(1, RebuildsOf(() =>
        {
            entity.Name = "after";
            entity.Name = "after again";
        }));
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
        Assert.Equal(0, RebuildsOf(() => Add("heard by no one")));
    }

    [Fact]
    public void APanelThatIsNotShown_RebuildsOnce()
    {
        _panel.CreateContent();

        Assert.Equal(1, RebuildsOf(() =>
        {
            Add("a");
            Add("b");
        }));
        Assert.Equal(2, Tree.Items[0].Items.Count);
    }
}
