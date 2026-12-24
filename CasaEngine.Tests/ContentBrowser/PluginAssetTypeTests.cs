using System;
using System.IO;
using CasaEngine.Editor.ContentBrowser;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Tests.UI;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>The asset types of the plugins in the content browser. The registries are global state, hence the collection.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PluginAssetTypeTests : IDisposable
{
    private readonly EditorPluginContext _plugin = new(EditorExtensionRegistries.Current, "sample", "Sample", "", "", null, null, null);
    private readonly string _folder = Directory.CreateTempSubdirectory("casa-plugin-assets-").FullName;

    public void Dispose()
    {
        _plugin.Registrations.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void AnExtensionOfAPlugin_HasItsTypeAndItsName_UntilThePluginStops()
    {
        var item = new ContentItem("D:/Project/data/easy.Spinner", false);
        Assert.Equal(ContentItemType.Unknown, item.Type);
        Assert.Equal("SPINNER", ContentItemDisplay.GetTypeLabel(item));

        Register();
        item.RefreshType();
        Assert.Equal(ContentItemType.PluginAsset, item.Type);
        Assert.Equal("Spinner rules", ContentItemDisplay.GetTypeLabel(item));

        _plugin.Registrations.Dispose();
        item.RefreshType();
        Assert.Equal(ContentItemType.Unknown, item.Type);
        Assert.Equal("SPINNER", ContentItemDisplay.GetTypeLabel(item));
    }

    [Fact]
    public void AddingAndRemovingAType_IsAnnounced()
    {
        var changes = 0;
        void Count() => changes++;
        EditorExtensionRegistries.Current.AssetTypes.Changed += Count;
        try
        {
            Register();
            _plugin.Registrations.Dispose();
        }
        finally
        {
            EditorExtensionRegistries.Current.AssetTypes.Changed -= Count;
        }

        Assert.Equal(2, changes);
    }

    [Fact]
    public void TheSearchAndTheExclusions_ApplyToTheAssetsOfAPlugin()
    {
        Register();
        var folder = new ContentItem("D:/Project/data", true);
        folder.Children.Add(new ContentItem("D:/Project/data/easy.spinner", false, folder));
        folder.Children.Add(new ContentItem("D:/Project/data/other.png", false, folder));

        Assert.Equal("easy.spinner", Assert.Single(ContentBrowserItemQuery.GetVisibleItems(folder, "spin", _ => true)).Name);
        Assert.Equal("other.png", Assert.Single(ContentBrowserItemQuery.GetVisibleItems(folder, "", item => item.Extension != ".spinner")).Name);
    }

    [Fact]
    public void Create_ReturnsTheFile_AndTheLabelHasADefault()
    {
        var entry = Register(folder =>
        {
            var path = Path.Combine(folder, "new.spinner");
            File.WriteAllText(path, "{}");
            return path;
        });

        Assert.Equal("New Spinner rules", PluginAssetCreation.GetLabel(entry.Contribution));
        Assert.True(PluginAssetCreation.TryCreate(entry, _folder, out var created, out var error), error);
        Assert.Equal(Path.Combine(_folder, "new.spinner"), created);
    }

    [Fact]
    public void Create_ThatGivesUp_IsNotAnError()
    {
        Assert.True(PluginAssetCreation.TryCreate(Register(_ => null), _folder, out var created, out _));
        Assert.Null(created);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Create_ThatFails_NamesThePlugin(bool throws)
    {
        var entry = Register(_ => throws ? throw new IOException("disk full") : "missing.spinner");

        Assert.False(PluginAssetCreation.TryCreate(entry, _folder, out var created, out var error));
        Assert.Null(created);
        Assert.Contains("'sample'", error);
    }

    private PluginAssetTypeEntry Register(Func<string, string> create = null)
    {
        ((IEditorPluginContext)_plugin).AssetTypes.Register(
            new AssetTypeContribution { Extension = ".spinner", DisplayName = "Spinner rules", CreateAsset = create });
        return EditorExtensionRegistries.Current.AssetTypes.Find(".spinner");
    }
}
