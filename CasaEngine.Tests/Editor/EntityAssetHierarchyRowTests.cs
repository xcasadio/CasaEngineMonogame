#nullable enable

using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The hierarchy of an entity asset changes only the rows of what changed, and nothing at all after a command that does not
/// touch the tree of the asset.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntityAssetHierarchyRowTests
{
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private readonly EntityAssetHierarchyPanel _panel;
    private int _clock;

    public EntityAssetHierarchyRowTests()
    {
        _panel = new EntityAssetHierarchyPanel(_harness.Window);
        _harness.Window.SetContent(_panel.CreateContent());
    }

    private T Field<T>(string name) => (T)typeof(EntityAssetHierarchyPanel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_panel)!;

    private MGTreeView Tree => Field<MGTreeView>("_treeView");

    private MGTreeViewItem ItemOf(Entity entity) => Field<Dictionary<Entity, MGTreeViewItem>>("_entityToItem")[entity];

    private string Summary => Field<MGTextBlock>("_summaryText").Text;

    private Entity? Selected => Tree.SelectedItem is { } item
        ? Field<Dictionary<MGTreeViewItem, Entity>>("_itemToEntity").GetValueOrDefault(item)
        : null;

    private static string NameOf(MGTreeViewItem item) => ((MGStackPanel)item.Header).Children.OfType<MGTextBlock>().Single().Text;

    private static Entity Asset(int children)
    {
        var root = new Entity { Name = "root" };
        for (int i = 0; i < children; i++)
        {
            root.AddChild(new Entity { Name = $"child {i}" });
        }

        return root;
    }

    private static EntityAssetEditorPanel Document(Entity entity)
    {
        var adapter = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        var document = new EntityAssetEditorPanel(null!, null!, adapter, null!);
        Load(document, entity);
        return document;
    }

    private static void Load(EntityAssetEditorPanel document, Entity entity)
        => typeof(EntityAssetEditorPanel).GetField("_entity", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(document, entity);

    private void Frame()
    {
        _harness.AdvanceFrame(_clock += 16);
        _harness.AdvanceFrame(_clock += 16);
    }

    private (Entity Root, EntityAssetEditorPanel Document) Show(int children)
    {
        var root = Asset(children);
        var document = Document(root);
        _panel.SetEditorPanel(document);
        Frame();
        return (root, document);
    }

    private int RowsBuiltBy(Action change)
    {
        int before = _panel.RowBuildCount;
        change();
        Frame();
        return _panel.RowBuildCount - before;
    }

    [Fact]
    public void AnAddition_ARemoval_AndARename_ChangeOneRowOfALargeAsset()
    {
        var (root, _) = Show(400);
        var rows = Tree.Items[0].Items.ToArray();
        var added = new Entity { Name = "added" };

        Assert.Equal(1, RowsBuiltBy(() => root.AddChild(added)));
        Assert.Equal(rows, Tree.Items[0].Items.Take(400));
        Assert.Equal("added", NameOf(ItemOf(added)));
        Assert.Equal("402 entities", Summary);

        Assert.Equal(0, RowsBuiltBy(() => root.RemoveChild(root.Children.First())));
        Assert.Equal(rows.Skip(1).Append(ItemOf(added)), Tree.Items[0].Items);
        Assert.Equal("401 entities", Summary);

        var renamed = root.Children.First();
        var row = ItemOf(renamed);
        Assert.Equal(0, RowsBuiltBy(() => renamed.Name = "[x] new name"));
        Assert.Same(row, ItemOf(renamed));
        Assert.Equal(MGUI.Core.UI.Text.FTTokenizer.EscapeMarkdown("[x] new name"), NameOf(row));
    }

    [Fact]
    public void AGrandChild_AndAGroup_GetAndLoseTheirRows()
    {
        var (root, _) = Show(2);
        var group = new Entity { Name = "group" };
        group.AddChild(new Entity { Name = "inner" });

        Assert.Equal(2, RowsBuiltBy(() => root.Children.First().AddChild(group)));
        Assert.Equal("5 entities", Summary);
        Assert.Same(ItemOf(group), ItemOf(group.Children.First()).ParentItem);

        Assert.Equal(0, RowsBuiltBy(() => root.Children.First().RemoveChild(group)));
        Assert.Empty(ItemOf(root.Children.First()).Items);
        Assert.Equal("3 entities", Summary);
        Assert.Equal(0, RowsBuiltBy(() => group.Name = "no longer heard"));
    }

    [Fact]
    public void TheSameDocumentSetAgain_BuildsNoRow_AndAReloadedOneIsBuiltAgain()
    {
        var (root, document) = Show(3);
        var item = ItemOf(root);

        Assert.Equal(0, RowsBuiltBy(() => _panel.SetEditorPanel(document)));
        Assert.Same(item, ItemOf(root));

        var reloaded = Asset(1);
        Load(document, reloaded);
        Assert.Equal(2, RowsBuiltBy(() => _panel.SetEditorPanel(document)));
        Assert.Equal(0, RowsBuiltBy(() => root.AddChild(new Entity { Name = "heard by no one" })));
    }

    [Fact]
    public void AnotherDocument_IsShown_AndTheFormerOneIsNoLongerHeard()
    {
        var (root, _) = Show(1);
        var other = Document(Asset(2));

        Assert.Equal(3, RowsBuiltBy(() => _panel.SetEditorPanel(other)));
        Assert.Equal(0, RowsBuiltBy(() => root.AddChild(new Entity { Name = "heard by no one" })));
    }

    [Fact]
    public void AChangeElsewhere_KeepsTheSelection_TheOpenNodes_AndTheScrollPosition()
    {
        var (root, document) = Show(200);
        var first = root.Children.First();
        first.AddChild(new Entity { Name = "inner" });
        document.SetSelectedEntity(first);
        ItemOf(first).Expand();
        Frame();
        Tree.ScrollViewer.VerticalOffset = 300;
        Frame();
        float offset = Tree.ScrollViewer.VerticalOffset;
        Assert.True(offset > 0);

        root.AddChild(new Entity { Name = "one more" });
        _panel.SetEditorPanel(document);
        Frame();

        Assert.Same(first, Selected);
        Assert.True(ItemOf(first).IsExpanded);
        Assert.Equal(offset, Tree.ScrollViewer.VerticalOffset);
    }

    [Fact]
    public void TheSelectedEntityThatLeaves_GivesTheSelectionBackToTheRoot()
    {
        var (root, document) = Show(2);
        var child = root.Children.First();
        document.SetSelectedEntity(child);
        Frame();

        root.RemoveChild(child);
        Frame();

        // The document still holds the removed entity: the tree shows the root, as before.
        Assert.Same(root, Selected);
    }
}
