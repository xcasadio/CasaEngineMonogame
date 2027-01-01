using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.ContentBrowser.Views;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;
using Xunit;
using MouseButton = MGUI.Shared.Input.Mouse.MouseButton;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>A drop goes to the folder under the pointer, not to a folder that contains it on screen.</summary>
public sealed partial class ContentBrowserPanelWiringTests
{
    [Theory]
    [InlineData("A")]
    [InlineData("A/C")]
    public void AFileDroppedOnAFolderOfTheTree_MovesThere(string folder)
    {
        using var drop = new TreeDrop(this);

        drop.Drag(drop.Card("one.txt"), drop.Row(folder));

        Assert.True(drop.Exists(folder + "/one.txt"));
        Assert.False(drop.Exists("one.txt"));
    }

    [Fact]
    public void SeveralFilesDroppedOnAFolderOfTheTree_MoveThereTogether()
    {
        using var drop = new TreeDrop(this);
        drop.Select("one.txt", "two.txt");

        drop.Drag(drop.Card("one.txt"), drop.Row("B"));

        Assert.True(drop.Exists("B/one.txt"));
        Assert.True(drop.Exists("B/two.txt"));
        Assert.False(drop.Exists("one.txt"));
        Assert.False(drop.Exists("two.txt"));
    }

    [Fact]
    public void AFolderDroppedOnAFolderOfTheTree_MovesThere()
    {
        using var drop = new TreeDrop(this);

        drop.Drag(drop.Card("A"), drop.Row("B"));

        Assert.True(drop.Exists("B/A/C"));
        Assert.False(drop.Exists("A"));
    }

    [Fact]
    public void AFileDroppedOnTheRootOfTheTree_MovesToTheRoot()
    {
        using var drop = new TreeDrop(this);
        drop.Open("B");

        drop.Drag(drop.Card("three.txt"), drop.Row(""));

        Assert.True(drop.Exists("three.txt"));
        Assert.False(drop.Exists("B/three.txt"));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("A/C")]
    public void AFolderDroppedOnItselfOrOnItsChild_DoesNotMove(string target)
    {
        using var drop = new TreeDrop(this);

        drop.Drag(drop.Card("A"), drop.Row(target));

        Assert.True(drop.Exists("A/C"));
        Assert.False(drop.Exists("A/A"));
        Assert.False(drop.Exists("A/C/A"));
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void Undo_PutsTheFileDroppedOnTheTreeBack()
    {
        using var drop = new TreeDrop(this);
        drop.Drag(drop.Card("one.txt"), drop.Row("A"));

        Assert.True(EditorHistoryService.Current.Undo());

        Assert.True(drop.Exists("one.txt"));
        Assert.False(drop.Exists("A/one.txt"));
    }

    [Fact]
    public void AFileDroppedOnAFolderCardOfTheGrid_MovesThere()
    {
        using var drop = new TreeDrop(this);

        drop.Drag(drop.Card("one.txt"), drop.Card("B"));

        Assert.True(drop.Exists("B/one.txt"));
        Assert.False(drop.Exists("one.txt"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("B")]
    [InlineData("A/C")]
    public void FilesFromWindowsOverAFolderOfTheTree_GoToThatFolder(string folder)
    {
        using var drop = new TreeDrop(this);

        drop.Hover(drop.Row(folder));

        Assert.Equal(drop.FullPath(folder), drop.ExternalTargetFolder());
    }

    // A panel on a small project: one.txt, two.txt, A/C and B/three.txt.
    private sealed class TreeDrop : IDisposable
    {
        private readonly ContentBrowserPanelWiringTests _tests;
        private readonly ContentBrowserViewTestHarness _harness;
        private readonly ContentBrowserPanel _panel;
        private int _time;

        public TreeDrop(ContentBrowserPanelWiringTests tests)
        {
            _tests = tests;
            Directory.CreateDirectory(FullPath("A/C"));
            Directory.CreateDirectory(FullPath("B"));
            File.WriteAllText(FullPath("one.txt"), "1");
            File.WriteAllText(FullPath("two.txt"), "2");
            File.WriteAllText(FullPath("B/three.txt"), "3");
            EditorHistoryService.Current.Remove(EditorHistoryContext.ContentBrowser);
            _harness = ContentBrowserViewTestHarness.Create(windowWidth: 900, windowHeight: 500, surfaceHeight: 600, surfaceWidth: 1000);
            _panel = tests.NewPanelWithContent(_harness, new EditorMessageBoxes(_harness.Desktop));
            Assert.True(_panel.TryNavigateToFolderPath(tests._rootPath));
            EditorHistoryService.Current.SetActiveContext(EditorHistoryContext.ContentBrowser);
            var tree = (MGTreeView)Field("_treeView").GetValue(_panel)!;
            tree.Items.Single().IsExpanded = true;
            tree.Items.Single().Items[0].IsExpanded = true;
            Frame();
            Frame();
        }

        public void Dispose()
        {
            Unsubscribe(_panel);
            EditorHistoryService.Current.Remove(EditorHistoryContext.ContentBrowser);
            EditorHistoryService.Current.Deactivate();
        }

        public string FullPath(string relative)
            => relative.Length == 0 ? _tests._rootPath : Path.Combine(new[] { _tests._rootPath }.Concat(relative.Split('/')).ToArray());

        public bool Exists(string relative) => File.Exists(FullPath(relative)) || Directory.Exists(FullPath(relative));

        public void Open(string relative)
        {
            Assert.True(_panel.TryNavigateToFolderPath(FullPath(relative)));
            Frame();
            Frame();
        }

        public void Select(params string[] names)
        {
            var view = (IContentView)Field("_activeContentView").GetValue(_panel)!;
            var folder = (ContentItem)Field("_currentFolder").GetValue(_panel)!;
            view.RestoreSelection(folder.Children.Where(child => names.Contains(child.Name)).ToList());
            Assert.Equal(names.Length, view.SelectedItems.Count);
        }

        public Point Card(string name)
        {
            var grid = (GridView)Field("_gridView").GetValue(_panel)!;
            var items = (IReadOnlyList<ContentItem>)Field("_visibleItems").GetValue(_panel)!;
            var cards = (VirtualizingWrapPanel)typeof(GridView)
                .GetField("_itemsPanel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .GetValue(grid)!;
            int index = items.Select(item => item.Name).ToList().IndexOf(name);
            Assert.True(cards.TryGetRealizedElement(index, out MGElement? card));
            return card!.ActualLayoutBounds.Center;
        }

        public Point Row(string relative)
        {
            var folders = (Dictionary<MGTreeViewItem, ContentItem>)Field("_itemToFolder").GetValue(_panel)!;
            var row = folders.Single(pair => pair.Value.FullPath == FullPath(relative)).Key;
            return row.HeaderContent.ActualLayoutBounds.Center;
        }

        public void Drag(Point from, Point to)
        {
            Frame(from);
            Frame(from, MouseButton.Left);
            Frame(from + new Point(0, 20), MouseButton.Left);
            Assert.True(_harness.Desktop.DragDropManager.IsDragging);
            Frame(to + new Point(-2, 0), MouseButton.Left);
            Frame(to, MouseButton.Left);
            Frame(to);
            Frame(to);
        }

        public void Hover(Point position)
        {
            Frame(position + new Point(-2, 0));
            Frame(position);
            Frame(position);
        }

        public string ExternalTargetFolder()
            => ((ContentItem)typeof(ContentBrowserPanel)
                .GetMethod("ResolveExternalDropTargetFolder", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(_panel, null)!).FullPath;

        private void Frame(Point? position = null, MouseButton? button = null)
        {
            _time += 16;
            _harness.AdvanceFrame(_time, position ?? new Point(1, 1), button);
        }
    }
}
