using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.ContentBrowser.Views;
using CasaEngine.Editor.Controls;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>
/// The tooltip of an item shows a preview only for a real thumbnail, never the icon of the type. The panel needs a
/// graphics device to be built: these tests run its wiring on a panel that has only the fields they use.
/// </summary>
public sealed class ContentBrowserToolTipPreviewTests : IDisposable
{
    private readonly string _rootPath = Directory.CreateTempSubdirectory("casa-tooltip-preview-").FullName;
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create();
    private readonly ThumbnailCache _cache = new(null, 64);
    private readonly ContentBrowserConfig _config = new();
    private readonly ContentBrowserPanel _panel;
    private readonly ContentItem _root;

    public ContentBrowserToolTipPreviewTests()
    {
        foreach (ContentItemType type in Enum.GetValues<ContentItemType>())
        {
            _config.CustomIcons[type] = NewTexture();
        }

        _root = new ContentItem(_rootPath, true);
        _panel = (ContentBrowserPanel)RuntimeHelpers.GetUninitializedObject(typeof(ContentBrowserPanel));
        SetField("_window", _harness.Window);
        SetField("<Config>k__BackingField", _config);
        SetField("_thumbnailCache", _cache);
        SetField("_rootItem", _root);
        SetField("_gridView", new GridView(_harness.Window, 64, static _ => null));
        SetField("_itemToolTipBindings", NewValueOf("_itemToolTipBindings"));
        SetField("_tooltipDimensionTexts", NewValueOf("_tooltipDimensionTexts"));
        string previews = typeof(ContentBrowserPanel).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.Name.StartsWith("_tooltipPreview", StringComparison.Ordinal)).Name;
        SetField(previews, NewValueOf(previews));
        Invoke("ConfigureThumbnailCacheInteractions", _cache);
    }

    public void Dispose()
    {
        _cache.Dispose();
        Directory.Delete(_rootPath, recursive: true);
    }

    [Theory]
    [InlineData("sound.wav")]
    [InlineData("broken.png")]
    public void AnItemWithoutAThumbnail_KeepsTheTextAndShowsNoImage(string name)
    {
        MGToolTip toolTip = Hover(AddItem(name));

        AssertNoImage(toolTip);
        Assert.Equal(name, ((MGTextBlock)Panel(toolTip).Children[1]).Text);
        Assert.InRange(toolTip.WindowHeight, 1, 199);
    }

    [Theory]
    [InlineData("hero.sprite")]
    [InlineData("hero.png")]
    public void TheToolTip_IsAsTallAsItsContent_WithAndWithoutThePreview(string name)
    {
        ContentItem item = AddItem(name);
        MGToolTip toolTip = Hover(item);
        int textOnly = toolTip.WindowHeight;
        Assert.InRange(textOnly, 1, 189);

        Invoke("OnThumbnailReady", item.FullPath, NewTexture(), new Point(32, 16));

        Assert.InRange(toolTip.WindowHeight, textOnly + 200, textOnly + 220);
        Invoke("OnThumbnailEvicted", item.FullPath);
        Assert.Equal(textOnly, toolTip.WindowHeight);
    }

    // The date of the last line does not wrap: a font wider than the usual width of the tooltip widens it.
    [Fact]
    public void TheToolTip_IsAsWideAsTheModifiedLine()
    {
        MGToolTip toolTip = Hover(AddItem("sound.wav"));
        var modified = (MGTextBlock)Panel(toolTip).Children[6];
        modified.FontSize = 24;
        // A file of the test has no date: the line as a real file gives it.
        modified.Text = "Modified: 2027-01-01 05:22";

        var binding = Field("_itemToolTipBindings").GetValue(_panel)!;
        var host = (MGElement)toolTip.Host;
        var arguments = new object?[] { host, null };
        binding.GetType().GetMethod("TryGetValue")!.Invoke(binding, arguments);
        Invoke("FitToolTipHeight", arguments[1]!);

        // The harness font advances half its size for each character, and the panel has 10 pixels of padding on each side.
        int line = modified.Text.Length * 12 + 20;
        Assert.StartsWith("Modified: ", modified.Text);
        Assert.InRange(toolTip.WindowWidth, line, 480);
    }

    [Fact]
    public void AFolder_ShowsNoImage()
    {
        var folder = new ContentItem(Path.Combine(_rootPath, "Folder"), true);
        _root.Children.Add(folder);

        AssertNoImage(Hover(folder));
    }

    [Fact]
    public void AThumbnailThatArrivesWhileHovering_IsShown()
    {
        ContentItem item = AddItem("hero.png");
        MGToolTip toolTip = Hover(item);
        AssertNoImage(toolTip);

        Invoke("OnThumbnailReady", item.FullPath, NewTexture(), new Point(32, 16));

        AssertImage(toolTip);
    }

    [Fact]
    public void AnEvictedThumbnail_LeavesNoImageNorEmptyFrame()
    {
        ContentItem item = AddItem("hero.png");
        MGToolTip toolTip = Hover(item);
        Invoke("OnThumbnailReady", item.FullPath, NewTexture(), new Point(32, 16));

        Invoke("OnThumbnailEvicted", item.FullPath);

        AssertNoImage(toolTip);
    }

    [Fact]
    public void AnInvalidatedThumbnail_LeavesNoImage()
    {
        ContentItem item = AddItem("hero.png");
        MGToolTip toolTip = Hover(item);
        Invoke("OnThumbnailReady", item.FullPath, NewTexture(), new Point(32, 16));

        _cache.Invalidate(item.FullPath);

        AssertNoImage(toolTip);
    }

    [Fact]
    public void AClearedCache_LeavesNoImage()
    {
        ContentItem item = AddItem("hero.png");
        MGToolTip toolTip = Hover(item);
        Invoke("OnThumbnailReady", item.FullPath, NewTexture(), new Point(32, 16));

        _cache.InvalidateAll();

        AssertNoImage(toolTip);
    }

    [Fact]
    public void AClearedCache_WalksTheTreeOnce()
    {
        ContentItem[] items = { AddItem("a.png"), AddItem("b.png"), AddItem("c.png") };
        foreach (ContentItem item in items)
        {
            item.Thumbnail = NewTexture();
            _cache.GetOrRequest(item, null);
        }

        _cache.InvalidateAll();

        Assert.Equal(1, (int)Field("_thumbnailTreeWalks").GetValue(_panel)!);
        Assert.All(items, item => Assert.Null(item.Thumbnail));
    }

    [Fact]
    public void AClearedCache_LeavesNoReleasedTextureOnACard()
    {
        ContentItem item = AddItem("hero.png");
        Texture2D released = NewTexture();
        item.Thumbnail = released;
        var grid = new GridView(_harness.Window, 64, shown => shown.Thumbnail);
        SetField("_gridView", grid);
        _harness.Window.SetContent(grid.RootElement);
        grid.SetItems(new[] { item });
        _harness.AdvanceFrame(0);
        _harness.AdvanceFrame(16);
        _cache.GetOrRequest(item, null);
        MGImage image = CardImages(grid).Single();
        object before = image.Source;

        _cache.InvalidateAll();

        Assert.NotNull(before);
        Assert.NotSame(before, image.Source);
    }

    private static IEnumerable<MGImage> CardImages(GridView grid)
    {
        object cards = typeof(GridView).GetField("_cardsByElement", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(grid)!;
        foreach (object card in ((System.Collections.IDictionary)cards).Values)
        {
            yield return (MGImage)card.GetType().GetProperty("PreviewImage")!.GetValue(card)!;
        }
    }

    private MGToolTip Hover(ContentItem item)
    {
        var host = new MGBorder(_harness.Window);
        Invoke("ConfigureItemToolTip", item, host);
        return host.ToolTip;
    }

    private ContentItem AddItem(string name)
    {
        string path = Path.Combine(_rootPath, name);
        File.WriteAllBytes(path, new byte[] { 0 });
        var item = new ContentItem(path, false);
        _root.Children.Add(item);
        return item;
    }

    private static MGStackPanel Panel(MGToolTip toolTip) => (MGStackPanel)toolTip.Content;

    private static void AssertNoImage(MGToolTip toolTip)
    {
        var presenter = (MGContentPresenter)Panel(toolTip).Children[0];
        Assert.Equal(Visibility.Collapsed, presenter.Visibility);
        Assert.Null((presenter.Content as MGImage)?.Source);
    }

    private static void AssertImage(MGToolTip toolTip)
    {
        var presenter = (MGContentPresenter)Panel(toolTip).Children[0];
        Assert.Equal(Visibility.Visible, presenter.Visibility);
        Assert.NotNull(((MGImage)presenter.Content).Source);
    }

    // No graphics device: the texture only has to be a reference the panel can hold.
    private static Texture2D NewTexture()
    {
        var texture = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
        GC.SuppressFinalize(texture);
        return texture;
    }

    private static FieldInfo Field(string name)
        => typeof(ContentBrowserPanel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static object NewValueOf(string name) => Activator.CreateInstance(Field(name).FieldType)!;

    private void SetField(string name, object value) => Field(name).SetValue(_panel, value);

    private void Invoke(string name, params object[] arguments)
        => typeof(ContentBrowserPanel).GetMethod(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(_panel, arguments);
}
