using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.Controls;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

public sealed class ContentBrowserThumbnailEvictionTests
{
    [Fact]
    public void EvictedThumbnail_IsNoLongerHeldByItsItem()
    {
        // No graphics device: the texture only has to be a reference the item can drop.
        var texture = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
        GC.SuppressFinalize(texture);
        var root = new ContentItem(@"D:\Project", true);
        var item = new ContentItem(@"D:\Project\hero.png", false) { Thumbnail = texture };
        root.Children.Add(item);
        var panel = (ContentBrowserPanel)RuntimeHelpers.GetUninitializedObject(typeof(ContentBrowserPanel));
        SetField(panel, "_rootItem", root);
        SetField(panel, "_tooltipPreviewBindings", Activator.CreateInstance(typeof(ContentBrowserPanel)
            .GetField("_tooltipPreviewBindings", BindingFlags.Instance | BindingFlags.NonPublic)!.FieldType)!);

        typeof(ContentBrowserPanel).GetMethod("OnThumbnailEvicted", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(panel, new object[] { item.FullPath });

        Assert.Null(item.Thumbnail);
    }

    private static void SetField(ContentBrowserPanel panel, string name, object value)
        => typeof(ContentBrowserPanel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(panel, value);
}
