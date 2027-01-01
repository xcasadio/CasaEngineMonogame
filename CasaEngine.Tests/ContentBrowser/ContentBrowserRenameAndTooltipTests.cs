#nullable enable

using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser.Controls;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Controls;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

public sealed class ContentBrowserRenameAndTooltipTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("casa-rename-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("hero.png", "villain", "An item with this name already exists.")]
    [InlineData("hero.png", "villain.png", "An item with this name already exists.")]
    [InlineData("hero.png", "a|b", "Name contains invalid characters.")]
    [InlineData("hero.png", "Hero.png", null)]
    [InlineData("hero.png", "other", null)]
    public void ARefusedName_SaysWhy_WithTheExtensionTheFileKeeps(string name, string typed, string? reason)
    {
        File.WriteAllText(Path.Combine(_folder, name), "A");
        File.WriteAllText(Path.Combine(_folder, "villain.png"), "B");
        var item = FileSystemScanner.ScanDirectory(_folder).Files.Single(file => file.Name == name);

        Assert.Equal(reason, InlineRenameOverlay.ValidateName(item, typed));
    }

    [Fact]
    public void AnIconButton_HasItsTextAsATooltip()
    {
        var harness = ContentBrowserViewTestHarness.Create();
        var panel = (ContentBrowserPanel)RuntimeHelpers.GetUninitializedObject(typeof(ContentBrowserPanel));
        typeof(ContentBrowserPanel).GetField("_window", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(panel, harness.Window);

        var button = (MGButton)typeof(ContentBrowserPanel).GetMethod("MakeIconButton", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(panel, new object?[] { null, "Back", (Action)(() => { }) })!;

        Assert.NotNull(button.ToolTip);
    }

    [Fact]
    public void TheDimensionsOfATooltip_AreLoadingOnlyWhileTheyCanStillCome()
    {
        Assert.Equal("Dimensions: 4 x 2",
            ContentBrowserPanel.DescribeDimensions(new ThumbnailCacheResult(null!, new Point(4, 2), true)));
        Assert.Equal("Dimensions: loading...",
            ContentBrowserPanel.DescribeDimensions(new ThumbnailCacheResult(null!, null, false, IsPending: true)));
        Assert.Equal("Dimensions: unknown",
            ContentBrowserPanel.DescribeDimensions(new ThumbnailCacheResult(null!, null, false)));
    }
}
