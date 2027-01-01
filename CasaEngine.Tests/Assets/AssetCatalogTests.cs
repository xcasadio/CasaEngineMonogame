using System.Text;
using CasaEngine.Framework.Assets;
using CasaEngine.Tests.Serialization;
using Xunit;

namespace CasaEngine.Tests.Assets;

[Collection(ProjectEnvironmentCollection.Name)]
public class AssetCatalogTests : IDisposable
{
    private readonly WarningCapture _warnings = WarningCapture.Start();

    public void Dispose() => _warnings.Dispose();

    private static readonly Guid FirstHomonym = Guid.Parse("10000000-0000-0000-0000-000000000000");
    private static readonly Guid SecondHomonym = Guid.Parse("20000000-0000-0000-0000-000000000000");

    private static void AddHomonyms()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(FirstHomonym, "Rock", "A\\rock.texture");
        AssetCatalog.AddInternal(SecondHomonym, "Rock", "B\\rock.texture");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RemoveInternal_OfAHomonym_KeepsTheOtherFoundByItsName(bool removeTheSecond)
    {
        try
        {
            AddHomonyms();

            Assert.True(AssetCatalog.RemoveInternal(removeTheSecond ? SecondHomonym : FirstHomonym, out _));

            Assert.Same(AssetCatalog.Get(removeTheSecond ? FirstHomonym : SecondHomonym), AssetCatalog.Get("Rock"));
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemoveInternal_OfAHomonym_GivesTheNameToTheAssetAReloadWouldGiveItTo(bool reversedIds)
    {
        try
        {
            AssetCatalog.ClearInternal();
            Guid[] ids = [FirstHomonym, SecondHomonym, Guid.Parse("30000000-0000-0000-0000-000000000000")];
            if (reversedIds)
            {
                Array.Reverse(ids);
            }

            for (int i = 0; i < ids.Length; i++)
            {
                AssetCatalog.AddInternal(ids[i], "Rock", $"{i}\\rock.texture");
            }

            AssetCatalog.RemoveInternal(ids[2], out _);
            Guid holder = AssetCatalog.Get("Rock").Id;

            // A save writes the entries in the order the catalog lists them, and a load gives a name to the last one read.
            var saved = AssetCatalog.AssetInfos.Select(info => (info.Id, info.Name, info.FileName)).ToArray();
            AssetCatalog.ClearInternal();
            foreach (var (id, name, fileName) in saved)
            {
                AssetCatalog.AddInternal(id, name, fileName);
            }

            Assert.Equal(AssetCatalog.Get("Rock").Id, holder);
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RenameInternal_OfAHomonym_KeepsTheOtherFoundByTheOldName(bool renameTheSecond)
    {
        Guid renamed = renameTheSecond ? SecondHomonym : FirstHomonym;
        Guid kept = renameTheSecond ? FirstHomonym : SecondHomonym;
        try
        {
            AddHomonyms();
            Assert.True(AssetCatalog.RenameInternal(renamed, "Stone", out _, out _));

            Assert.Same(AssetCatalog.Get(kept), AssetCatalog.Get("Rock"));
            Assert.Same(AssetCatalog.Get(renamed), AssetCatalog.Get("Stone"));

            AddHomonyms();
            AssetCatalog.RenameInternal(AssetCatalog.Get(renamed), "Stone");

            Assert.Same(AssetCatalog.Get(kept), AssetCatalog.Get("Rock"));
            Assert.Same(AssetCatalog.Get(renamed), AssetCatalog.Get("Stone"));
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }

    [Fact]
    public void Load_WithFullEntries_PopulatesCatalogAndIndexes()
    {
        string catalogFilePath = WriteCatalogFile("""
            {
              "asset_infos": [
                {
                  "id": "5b65a744-7adb-4d93-bca0-6afe15a6d6ec",
                  "name": "Main Menu",
                  "file_name": "Screens\\main-menu.uiscreen",
                  "asset_type": "uiscreen"
                },
                {
                  "id": "ca9a6b74-76f2-4710-8724-33bad1ca77c2",
                  "name": "DefaultWorld",
                  "file_name": "DefaultWorld.world",
                  "asset_type": "world"
                }
              ]
            }
            """);

        try
        {
            AssetCatalog.Load(catalogFilePath);

            Assert.True(AssetCatalog.IsLoaded);
            Assert.Equal(2, AssetCatalog.AssetInfos.Count());

            var screenAsset = AssetCatalog.Get(Guid.Parse("5b65a744-7adb-4d93-bca0-6afe15a6d6ec"));
            Assert.NotNull(screenAsset);
            Assert.Equal("Main Menu", screenAsset.Name);
            Assert.Equal("Screens\\main-menu.uiscreen", screenAsset.FileName);
            Assert.Equal("uiscreen", screenAsset.AssetType);

            Assert.Same(screenAsset, AssetCatalog.Get("Main Menu"));
            Assert.Same(screenAsset, AssetCatalog.GetByFileName("Screens\\main-menu.uiscreen"));

            var worldAsset = AssetCatalog.Get(Guid.Parse("ca9a6b74-76f2-4710-8724-33bad1ca77c2"));
            Assert.NotNull(worldAsset);
            Assert.Equal("world", worldAsset.AssetType);
        }
        finally
        {
            CleanUp(catalogFilePath);
        }
    }

    [Fact]
    public void Load_WithMissingNameAndAssetType_DerivesThemFromFileName()
    {
        string catalogFilePath = WriteCatalogFile("""
            {
              "asset_infos": [
                {
                  "id": "11111111-2222-3333-4444-555555555555",
                  "file_name": "Entities\\Box.entity"
                }
              ]
            }
            """);

        try
        {
            AssetCatalog.Load(catalogFilePath);

            var assetInfo = AssetCatalog.Get(Guid.Parse("11111111-2222-3333-4444-555555555555"));
            Assert.NotNull(assetInfo);
            Assert.Equal("Box", assetInfo.Name);
            Assert.Equal("entity", assetInfo.AssetType);
        }
        finally
        {
            CleanUp(catalogFilePath);
        }
    }

    [Fact]
    public void Load_WithoutAssetInfosNode_LeavesCatalogEmptyButLoaded()
    {
        string catalogFilePath = WriteCatalogFile("{}");

        try
        {
            AssetCatalog.Load(catalogFilePath);

            Assert.True(AssetCatalog.IsLoaded);
            Assert.Empty(AssetCatalog.AssetInfos);
        }
        finally
        {
            CleanUp(catalogFilePath);
        }
    }

    [Fact]
    public void Load_WithUnknownProperties_IgnoresThem()
    {
        string catalogFilePath = WriteCatalogFile("""
            {
              "version": 2,
              "metadata": { "generator": "test" },
              "asset_infos": [
                {
                  "id": "11111111-2222-3333-4444-555555555555",
                  "name": "Box",
                  "file_name": "Entities\\Box.entity",
                  "asset_type": "entity",
                  "tags": ["a", "b"],
                  "import_settings": { "scale": 1.0 }
                }
              ]
            }
            """);

        try
        {
            AssetCatalog.Load(catalogFilePath);

            var assetInfo = AssetCatalog.Get(Guid.Parse("11111111-2222-3333-4444-555555555555"));
            Assert.NotNull(assetInfo);
            Assert.Equal("Box", assetInfo.Name);
            Assert.Equal("Entities\\Box.entity", assetInfo.FileName);
        }
        finally
        {
            CleanUp(catalogFilePath);
        }
    }

    [Fact]
    public void Load_WithUtf8ByteOrderMark_ParsesSuccessfully()
    {
        string catalogFilePath = WriteCatalogFile("""
            {
              "asset_infos": [
                {
                  "id": "11111111-2222-3333-4444-555555555555",
                  "name": "Box",
                  "file_name": "Entities\\Box.entity",
                  "asset_type": "entity"
                }
              ]
            }
            """,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        try
        {
            AssetCatalog.Load(catalogFilePath);

            Assert.NotNull(AssetCatalog.Get(Guid.Parse("11111111-2222-3333-4444-555555555555")));
        }
        finally
        {
            CleanUp(catalogFilePath);
        }
    }

    [Fact]
    public void Load_WithEntryWithoutId_Throws()
    {
        string catalogFilePath = WriteCatalogFile("""
            {
              "asset_infos": [
                {
                  "name": "Box",
                  "file_name": "Entities\\Box.entity"
                }
              ]
            }
            """);

        try
        {
            Assert.Throws<InvalidDataException>(() => AssetCatalog.Load(catalogFilePath));
        }
        finally
        {
            CleanUp(catalogFilePath);
        }
    }

    [Fact]
    public void Load_TextThatIsNotUtf8_NamesTheFile()
    {
        string path = WriteCatalogFile("{}");
        try
        {
            // Latin-1: the single byte E9 is not UTF-8.
            File.WriteAllBytes(path, System.Text.Encoding.Latin1.GetBytes(
                "{ \"asset_infos\": [ { \"id\": \"11111111-2222-3333-4444-555555555555\", \"name\": \"h\u00e9\", \"file_name\": \"h.entity\" } ] }"));

            var exception = Assert.Throws<InvalidDataException>(() => AssetCatalog.Load(path));

            Assert.Contains(path, exception.Message);
        }
        finally
        {
            CleanUp(path);
        }
    }

    private const string DuplicatedId = "11111111-2222-3333-4444-555555555555";

    [Fact]
    public void Load_TwoEqualEntries_KeepOne_AndWarn()
    {
        string entry = $$"""{ "id": "{{DuplicatedId}}", "name": "rock", "file_name": "rock.texture" }""";
        string path = WriteCatalogFile($$"""{ "asset_infos": [ {{entry}}, {{entry}} ] }""");
        try
        {
            AssetCatalog.Load(path);

            Assert.Single(AssetCatalog.AssetInfos);
            Assert.Single(_warnings.Containing(path));
        }
        finally
        {
            CleanUp(path);
        }
    }

    [Fact]
    public void Load_AnIdSharedByTwoAssets_IsRefusedWithTheFileAndBothNames()
    {
        string path = WriteCatalogFile($$"""
            { "asset_infos": [
                { "id": "{{DuplicatedId}}", "name": "rock", "file_name": "rock.texture" },
                { "id": "{{DuplicatedId}}", "name": "tree", "file_name": "tree.texture" } ] }
            """);
        try
        {
            var exception = Assert.Throws<InvalidDataException>(() => AssetCatalog.Load(path));

            Assert.Contains(path, exception.Message);
            Assert.Contains("rock", exception.Message);
            Assert.Contains("tree", exception.Message);
        }
        finally
        {
            CleanUp(path);
        }
    }

    [Theory]
    [InlineData("""{ "asset_infos": {} }""")]
    [InlineData("""{ "asset_infos": "none" }""")]
    public void Load_AssetInfosThatIsNotAList_IsRefusedWithTheFile(string content)
    {
        string path = WriteCatalogFile(content);
        try
        {
            var exception = Assert.Throws<InvalidDataException>(() => AssetCatalog.Load(path));

            Assert.Contains(path, exception.Message);
            Assert.Contains("asset_infos", exception.Message);
        }
        finally
        {
            CleanUp(path);
        }
    }

    [Theory]
    [InlineData("\"not-a-guid\"", "\"third\"", "not-a-guid")]
    [InlineData("\"30000000-0000-0000-0000-000000000000\"", "12", "12")]
    public void Load_AnUnreadableEntry_NamesItAndKeepsThePreviousCatalog(string id, string name, string value)
    {
        string path = WriteCatalogFile($$"""
            { "asset_infos": [
                { "id": "11111111-0000-0000-0000-000000000000", "name": "first", "file_name": "first.texture" },
                { "id": "22222222-0000-0000-0000-000000000000", "name": "second", "file_name": "second.texture" },
                { "id": {{id}}, "name": {{name}}, "file_name": "third.texture" } ] }
            """);
        try
        {
            AssetCatalog.ClearInternal();
            AssetCatalog.AddInternal(FirstHomonym, "previous", "previous.texture");

            var exception = Assert.Throws<InvalidDataException>(() => AssetCatalog.Load(path));

            Assert.Contains(path, exception.Message);
            Assert.Contains("entry 3", exception.Message);
            Assert.Contains(value, exception.Message);
            Assert.Equal("previous", Assert.Single(AssetCatalog.AssetInfos).Name);
        }
        finally
        {
            CleanUp(path);
        }
    }

    [Fact]
    public void Load_AFileThatIsNotJson_IsRefusedWithTheFile()
    {
        string path = WriteCatalogFile("""{ "asset_infos": [ { """);
        try
        {
            var exception = Assert.Throws<InvalidDataException>(() => AssetCatalog.Load(path));

            Assert.Contains(path, exception.Message);
        }
        finally
        {
            CleanUp(path);
        }
    }

    [Fact]
    public void Remove_OneOfTwoEntriesOfAFile_LeavesTheOtherFindableByItsFileName()
    {
        AssetCatalog.ClearInternal();
        try
        {
            AssetCatalog.AddInternal(FirstHomonym, "first", "shared.texture");
            AssetCatalog.AddInternal(SecondHomonym, "second", "shared.texture");

            AssetCatalog.RemoveInternal(SecondHomonym, out _);
            Assert.Equal(FirstHomonym, AssetCatalog.GetByFileName("shared.texture")?.Id);

            AssetCatalog.AddInternal(SecondHomonym, "second", "shared.texture");
            AssetCatalog.RemoveInternal(FirstHomonym, out _);
            Assert.Equal(SecondHomonym, AssetCatalog.GetByFileName("shared.texture")?.Id);
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }

    private static string WriteCatalogFile(string content, Encoding? encoding = null)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string filePath = Path.Combine(directory, "AssetInfos.json");

        if (encoding == null)
        {
            File.WriteAllText(filePath, content);
        }
        else
        {
            File.WriteAllText(filePath, content, encoding);
        }

        return filePath;
    }

    private static void CleanUp(string catalogFilePath)
    {
        AssetCatalog.ClearInternal();

        string? directory = Path.GetDirectoryName(catalogFilePath);
        if (directory != null && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
