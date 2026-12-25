using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser.Controls;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.ContentBrowser.Views;
using CasaEngine.Editor.Controls;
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
public sealed class ContentBrowserPanelWiringTests : IDisposable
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
        SetField(panel, "_tooltipPreviewImages", new Dictionary<string, List<MGImage>>());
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
