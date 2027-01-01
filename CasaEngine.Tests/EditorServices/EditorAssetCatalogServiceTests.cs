using System.Globalization;
using System.Text;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Tests;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

[Collection(ProjectEnvironmentCollection.Name)]
public class EditorAssetCatalogServiceTests
{
    [Fact]
    public void Save_WithEmptyCatalog_WritesEmptyAssetInfosArray()
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();

            EditorAssetCatalogService.Save();

            string catalogFilePath = Path.Combine(tempDirectory, "AssetInfos.json");
            Assert.True(File.Exists(catalogFilePath));

            var document = JObject.Parse(File.ReadAllText(catalogFilePath));
            var assetInfos = Assert.IsType<JArray>(document["asset_infos"]);
            Assert.Empty(assetInfos);
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Save_WithAssets_PersistsEntriesThatCanBeReloaded()
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();

            Guid screenAssetId = Guid.Parse("11111111-2222-3333-4444-555555555555");
            Guid worldAssetId = Guid.Parse("66666666-7777-8888-9999-aaaaaaaaaaaa");

            EditorAssetCatalogService.Add(new AssetInfo(screenAssetId)
            {
                FileName = "UI/MainScreen.uiscreen",
            });

            EditorAssetCatalogService.Add(new AssetInfo(worldAssetId)
            {
                Name = "DefaultWorld",
                FileName = "DefaultWorld.world",
            });

            EditorAssetCatalogService.Save();

            string catalogFilePath = Path.Combine(tempDirectory, "AssetInfos.json");
            EditorAssetCatalogService.Clear();
            AssetCatalog.Load(catalogFilePath);

            var screenAsset = Assert.IsType<AssetInfo>(AssetCatalog.Get(screenAssetId));
            Assert.Equal("MainScreen", screenAsset.Name);
            Assert.Equal("UI/MainScreen.uiscreen", screenAsset.FileName);
            Assert.Equal("uiscreen", screenAsset.AssetType);

            var worldAsset = Assert.IsType<AssetInfo>(AssetCatalog.Get(worldAssetId));
            Assert.Equal("DefaultWorld", worldAsset.Name);
            Assert.Equal("DefaultWorld.world", worldAsset.FileName);
            Assert.Equal("world", worldAsset.AssetType);
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Serialize_WritesTheEntriesByName_WhateverTheOrderOfAdditionAndTheCulture()
    {
        AssetInfo[] entries = new[] { "zebra", "Box", "_hidden", "apple", "item_10", "item_2", "Iris", "idle", "aa", "ab" }
            .Select(name => Entry(name, name + ".png")).ToArray();
        string[] expected = ["aa", "ab", "apple", "Box", "idle", "Iris", "item_10", "item_2", "zebra", "_hidden"];
        CultureInfo previousCulture = CultureInfo.CurrentCulture;

        try
        {
            EditorAssetCatalogService.Clear();
            string[] added = SerializedNames(entries);

            // Danish sorts "aa" after "z" and Turkish gives "i" another capital: neither may move an entry.
            EditorAssetCatalogService.Clear();
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("da-DK");
            string[] reversed = SerializedNames(entries.Reverse().ToArray());
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            string[] turkish = SerializedNames([]);

            Assert.Equal(expected, added);
            Assert.Equal(expected, reversed);
            Assert.Equal(expected, turkish);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            EditorAssetCatalogService.Clear();
        }
    }

    // A look-up by name gives the homonym listed last, and a cutscene dialogue the first of its type: the sort must keep
    // homonyms, case variants included, in the order the catalog had them.
    [Fact]
    public void Save_KeepsHomonymsInTheirOrder_SoThatALookUpByNameStillFindsTheSameAsset()
    {
        string tempDirectory = CreateTempDirectory();
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            EditorAssetCatalogService.Clear();
            EditorAssetCatalogService.Add(Entry("Zulu", "zulu.world"));
            EditorAssetCatalogService.Add(Entry("Box", "Z/Box.staticModel"));
            EditorAssetCatalogService.Add(Entry("box", "M/box.texture"));
            EditorAssetCatalogService.Add(Entry("Box", "A/Box.entity"));
            Guid foundBefore = AssetCatalog.Get("Box").Id;
            string catalogFilePath = Path.Combine(tempDirectory, "AssetInfos.json");

            EditorAssetCatalogService.Save();
            string saved = File.ReadAllText(catalogFilePath);
            AssetCatalog.Load(catalogFilePath);
            Guid foundAfter = AssetCatalog.Get("Box").Id;
            EditorAssetCatalogService.Save();

            string[] fileNames = JObject.Parse(saved)["asset_infos"]!.Select(entry => (string)entry["file_name"]!).ToArray();
            Assert.Equal(["Z/Box.staticModel", "M/box.texture", "A/Box.entity", "zulu.world"], fileNames);
            Assert.Equal(foundBefore, foundAfter);
            Assert.Equal(saved, File.ReadAllText(catalogFilePath));
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    private static AssetInfo Entry(string name, string fileName) => new(Guid.NewGuid()) { Name = name, FileName = fileName };

    // The first names go into the catalog, then the serialized text is read back.
    private static string[] SerializedNames(AssetInfo[] added)
    {
        foreach (AssetInfo entry in added)
        {
            EditorAssetCatalogService.Add(entry);
        }

        byte[] bytes = EditorAssetCatalogService.Serialize([], new HashSet<Guid>());
        JObject document = JObject.Parse(Encoding.UTF8.GetString(bytes));
        return document["asset_infos"]!.Select(entry => (string)entry["name"]!).ToArray();
    }

    private static string CreateTempDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}