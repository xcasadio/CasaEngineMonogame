using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser;
using CasaEngine.Editor.ContentBrowser.Controls;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.ContentBrowser.Views;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>
/// The constructor of the panel needs a graphics device: these tests run its wiring methods on a panel that has only
/// the fields they use.
/// </summary>
public sealed partial class ContentBrowserPanelWiringTests : IDisposable
{
    private readonly string _rootPath = Directory.CreateTempSubdirectory("casa-panel-wiring-").FullName;

    public void Dispose() => Directory.Delete(_rootPath, recursive: true);

    [Fact]
    public void AnEvictedThumbnail_IsDroppedByTheItemOfThePanel()
    {
        var texture = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
        GC.SuppressFinalize(texture);
        var first = CreateImageItem("first.png");
        var second = CreateImageItem("second.png");
        first.Thumbnail = texture;
        var root = new ContentItem(_rootPath, true);
        root.Children.Add(first);
        var panel = NewPanel();
        SetField(panel, "_rootItem", root);
        SetField(panel, "_tooltipPreviewBindings", NewValueOf("_tooltipPreviewBindings"));
        using var cache = new ThumbnailCache(null, 64, maxEntries: 1);
        Invoke(panel, "ConfigureThumbnailCacheInteractions", cache);

        _ = cache.GetOrRequest(first, null);
        _ = cache.GetOrRequest(second, null);

        Assert.Null(first.Thumbnail);
    }

    [Fact]
    public void ARightClickOnARowOfTheDetailsView_OpensTheMenuOfThatRow()
    {
        ContentBrowserViewTestHarness harness = ContentBrowserViewTestHarness.Create();
        var detailView = new DetailView(harness.Window, static _ => null);
        harness.Window.SetContent(detailView.RootElement);
        var items = new List<ContentItem> { CreateImageItem("first.png"), CreateImageItem("second.png") };
        detailView.SetItems(items);
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);
        var panel = NewPanel();
        SetField(panel, "_detailView", detailView);
        SetField(panel, "_activeContentView", detailView);
        SetField(panel, "_contextMenu", new ContentContextMenu(harness.Window));
        SetField(panel, "_contextMenuExtensions", NewValueOf("_contextMenuExtensions"));
        SetField(panel, "_clipboardPaths", new List<string>());
        SetField(panel, "_contentViewHost", new MGContentPresenter(harness.Window));
        Invoke(panel, "ConfigureContentViewInteractions", detailView.RootElement);
        Point secondRow = detailView.ListView.RowItems[1].GetRowContents().Values
            .First(cell => !cell.ActualLayoutBounds.IsEmpty).ActualLayoutBounds.Center;

        harness.AdvanceFrame(32, secondRow);
        harness.AdvanceFrame(48, secondRow, MouseButton.Right);
        harness.AdvanceFrame(64, secondRow);

        Assert.Equal(items[1].FullPath, Assert.Single(detailView.SelectedItems).FullPath);
        Assert.NotNull(harness.Desktop.ActiveContextMenu);
    }

    [Theory]
    [InlineData("Open")]
    [InlineData("New Folder")]
    [InlineData("Rename")]
    [InlineData("Copy")]
    [InlineData("Cut")]
    [InlineData("Paste")]
    [InlineData("Delete")]
    public void ACommandOfTheTreeMenu_ActsOnTheRightClickedFolder(string command)
    {
        string opened = Directory.CreateDirectory(Path.Combine(_rootPath, "A")).FullName;
        string clicked = Directory.CreateDirectory(Path.Combine(_rootPath, "B")).FullName;
        string copied = Path.Combine(_rootPath, "copied.txt");
        File.WriteAllText(copied, "copied");
        ContentBrowserViewTestHarness harness = ContentBrowserViewTestHarness.Create(900, 400, 480, 960);
        var messageBoxes = new EditorMessageBoxes(harness.Desktop);
        var asked = new List<EditorMessageBoxQueue.Request>();
        typeof(EditorMessageBoxes).GetField("_queue", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(messageBoxes, new EditorMessageBoxQueue((request, _) => asked.Add(request)));
        var panel = NewPanelWithContent(harness, messageBoxes);
        try
        {
            // Copy and Cut: the clicked folder is one of two folders selected in the grid.
            bool copies = command is "Copy" or "Cut";
            if (copies)
            {
                opened = _rootPath;
            }

            Assert.True(panel.TryNavigateToFolderPath(opened));
            if (copies)
            {
                var root = (ContentItem)Field("_currentFolder").GetValue(panel)!;
                var view = (IContentView)Field("_activeContentView").GetValue(panel)!;
                view.RestoreSelection(root.Children.Where(child => child.IsDirectory).ToList());
                Assert.Equal(2, view.SelectedItems.Count);
            }

            var clipboard = (List<string>)Field("_clipboardPaths").GetValue(panel)!;
            if (command == "Paste")
            {
                clipboard.Add(copied);
            }

            var tree = (MGTreeView)Field("_treeView").GetValue(panel)!;
            var folders = (Dictionary<MGTreeViewItem, ContentItem>)Field("_itemToFolder").GetValue(panel)!;
            tree.Items.Single().IsExpanded = true;
            harness.AdvanceFrame(0);
            harness.AdvanceFrame(16);
            var clickedRow = folders.Single(pair => pair.Value.FullPath == clicked).Key;
            Point onClickedRow = clickedRow.HeaderContent.ActualLayoutBounds.Center;
            harness.AdvanceFrame(32, onClickedRow);
            harness.AdvanceFrame(48, onClickedRow, MouseButton.Right);
            harness.AdvanceFrame(64, onClickedRow);

            var button = harness.Desktop.ActiveContextMenu.Items.OfType<MGContextMenuButton>()
                .Single(candidate => candidate.TraverseVisualTree().OfType<MGTextBlock>().Any(text => text.Text == command));
            button.Action(button);

            var current = (ContentItem)Field("_currentFolder").GetValue(panel)!;
            Assert.Equal(command == "Open" ? clicked : opened, current.FullPath);
            switch (command)
            {
                case "New Folder":
                    Assert.True(Directory.Exists(Path.Combine(clicked, "New Folder")));
                    Assert.False(Directory.Exists(Path.Combine(opened, "New Folder")));
                    break;
                case "Rename":
                    Assert.Equal(clicked, RenamedPath(panel));
                    break;
                case "Copy":
                case "Cut":
                    Assert.Equal(clicked, Assert.Single(clipboard));
                    break;
                case "Paste":
                    Assert.True(File.Exists(Path.Combine(clicked, "copied.txt")));
                    Assert.False(File.Exists(Path.Combine(opened, "copied.txt")));
                    break;
                case "Delete":
                    Assert.Equal("Delete 'B'?", Assert.Single(asked).Message);
                    break;
            }
        }
        finally
        {
            Unsubscribe(panel);
        }
    }

    // The constructor needs a graphics device: the panel gets the fields its content and its tree menu use.
    private ContentBrowserPanel NewPanelWithContent(ContentBrowserViewTestHarness harness, EditorMessageBoxes messageBoxes)
    {
        var panel = NewPanel();
        foreach (var field in typeof(ContentBrowserPanel).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
        {
            Type type = field.FieldType;
            if (type.IsGenericType && type.GetConstructor(Type.EmptyTypes) != null)
            {
                field.SetValue(panel, Activator.CreateInstance(type));
            }
        }

        SetField(panel, "<Config>k__BackingField", new ContentBrowserConfig { RootDirectory = _rootPath });
        SetField(panel, "<Events>k__BackingField", new ContentBrowserEvents());
        SetField(panel, "_window", harness.Window);
        SetField(panel, "_messageBoxes", messageBoxes);
        SetField(panel, "_fileOperationService", new FileOperationService());
        SetField(panel, "_thumbnailCache", new ThumbnailCache(null, 64, maxEntries: 16));
        SetField(panel, "_contextMenu", new ContentContextMenu(harness.Window));
        SetField(panel, "_inlineRenameOverlay", new InlineRenameOverlay(harness.Window));
        SetField(panel, "_searchFilter", string.Empty);
        SetField(panel, "_visibleItems", Array.Empty<ContentItem>());
        harness.Window.SetContent(panel.CreateContent());
        return panel;
    }

    // The content of the panel listens to static events: the test panel must not outlive its test there.
    private static void Unsubscribe(ContentBrowserPanel panel)
    {
        Remove(typeof(EditorAssetCatalogService), panel, nameof(EditorAssetCatalogService.AssetAdded), "OnAssetAdded");
        Remove(typeof(EditorAssetCatalogService), panel, nameof(EditorAssetCatalogService.AssetRemoved), "OnAssetRemoved");
        Remove(typeof(EditorAssetCatalogService), panel, nameof(EditorAssetCatalogService.AssetRenamed), "OnAssetRenamed");
        Remove(typeof(EditorAssetCatalogService), panel, nameof(EditorAssetCatalogService.AssetCleared), "OnAssetCleared");
        Remove(typeof(EditorProjectAuthoringService), panel, nameof(EditorProjectAuthoringService.ProjectLoaded), "OnProjectLoaded");
    }

    private static void Remove(Type source, ContentBrowserPanel panel, string eventName, string handlerName)
    {
        var raised = source.GetEvent(eventName)!;
        var method = typeof(ContentBrowserPanel).GetMethod(handlerName, BindingFlags.Instance | BindingFlags.NonPublic)!;
        raised.RemoveEventHandler(null, Delegate.CreateDelegate(raised.EventHandlerType!, panel, method));
    }

    private static string RenamedPath(ContentBrowserPanel panel)
    {
        var overlay = (InlineRenameOverlay)Field("_inlineRenameOverlay").GetValue(panel)!;
        Assert.True(overlay.IsOpen);
        return ((ContentItem)typeof(InlineRenameOverlay).GetField("_item", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(overlay)!).FullPath;
    }

    private ContentItem CreateImageItem(string name)
    {
        string path = Path.Combine(_rootPath, name);
        File.WriteAllBytes(path, new byte[] { 0 });
        return new ContentItem(path, false);
    }

    private static ContentBrowserPanel NewPanel()
        => (ContentBrowserPanel)RuntimeHelpers.GetUninitializedObject(typeof(ContentBrowserPanel));

    private static FieldInfo Field(string name)
        => typeof(ContentBrowserPanel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static object NewValueOf(string name) => Activator.CreateInstance(Field(name).FieldType)!;

    private static void SetField(ContentBrowserPanel panel, string name, object value) => Field(name).SetValue(panel, value);

    private static void Invoke(ContentBrowserPanel panel, string name, object argument)
        => typeof(ContentBrowserPanel).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(panel, new[] { argument });
}
