using System.Text.Json.Serialization;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Framework.Assets.Sprites;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Assets;

[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TypedDataAssetTests : IDisposable
{
    private const string Schema = "test.settings";
    private const string FileName = "settings.typeddata";
    private static readonly Guid AssetId = Guid.Parse("16452e12-7ec6-41b8-8ff1-196edccbc54a");
    private static readonly Guid OtherId = Guid.Parse("6df46af5-d3d8-4a14-87e4-47097cb0e0e9");
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-typed-data-");

    [Fact]
    public void Created_document_uses_the_registered_schema_and_can_be_reopened_by_guid()
    {
        var (manager, root) = Project();
        var provenance = new JObject { ["source"] = "test-table", ["key"] = 4 };
        var document = TypedDataAssetSerializer.Create(manager.TypedDataSchemas, AssetId, Schema, 1,
            new Settings { Entries = [new Value { Count = 5 }] }, provenance);
        provenance["key"] = 42;
        var written = Save(root, document);

        Assert.True(manager.IsFileSupported(FileName));
        Assert.Equal(AssetId, written);
        var reloaded = manager.LoadCopy<TypedDataAsset>(AssetId);
        Assert.Equal((AssetId, Schema, 1), (reloaded.Id, reloaded.SchemaId, reloaded.SchemaVersion));
        Assert.Equal(5, Assert.Single(reloaded.ReadData<Settings>().Entries).Count);
        Assert.Equal(4, (int)reloaded.Provenance["key"]!);
    }

    [Fact]
    public void Editing_a_known_value_preserves_unknown_fields_envelope_provenance_types_and_array_order()
    {
        var (manager, root) = Project();
        var path = Path.Combine(root, FileName);
        var input = Fixture();
        File.WriteAllText(path, FixtureJson());
        var asset = manager.LoadCopy<TypedDataAsset>(AssetId);
        var draft = asset.ReadData<Settings>();
        draft.Entries[0].Count = 8;
        asset.Provenance["source"] = "not a mutation";
        var edited = TypedDataAssetSerializer.WithData(asset, draft);

        Assert.Equal(3, asset.ReadData<Settings>().Entries[0].Count);
        Assert.True(EditorAssetWriterService.TrySerializeAsset(asset, out var unchanged));
        Assert.True(JToken.DeepEquals(input, unchanged));
        Assert.True(EditorAssetWriterService.TrySerializeAsset(edited, out var snapshot));
        Assert.Equal(AssetId, Save(root, edited));
        var expected = Fixture();
        expected["data"]!["Entries"]![0]!["Count"] = 8;
        Assert.True(JToken.DeepEquals(expected, snapshot));
        var savedJson = File.ReadAllText(path);
        Assert.Contains("0.12345678901234567890123456789123", savedJson);
        Assert.True(JToken.DeepEquals(expected, TypedDataJson.ParseObject(savedJson)));
        Assert.Equal(JTokenType.String, snapshot["data"]!["Entries"]![0]!["Future"]!["bits"]![5]!.Type);

        var reloaded = manager.LoadCopy<TypedDataAsset>(AssetId);
        Assert.Equal(new[] { 8, 7 }, reloaded.ReadData<Settings>().Entries.Select(x => x.Count));
        draft.Entries = [draft.Entries[0]];
        var error = Assert.Throws<InvalidOperationException>(() => TypedDataAssetSerializer.WithData(edited, draft));
        Assert.Contains("data.Entries", error.Message);
        Assert.True(JToken.DeepEquals(expected, TypedDataJson.ParseObject(File.ReadAllText(path))));
    }

    [Fact]
    public void Holdings_reload_only_after_collection_and_two_projects_keep_independent_registries_and_documents()
    {
        var (first, firstRoot) = Project("first");
        var (second, secondRoot) = Project("second", register: false);
        File.WriteAllText(Path.Combine(firstRoot, FileName), Fixture(3).ToString());
        File.WriteAllText(Path.Combine(secondRoot, FileName), Fixture(30).ToString());
        var missingSchema = Assert.Throws<InvalidDataException>(() => second.LoadCopy<TypedDataAsset>(AssetId));
        Assert.Contains("not registered", missingSchema.Message);
        second.TypedDataSchemas.Register<Settings>(Schema, 1);
        Assert.Equal(30, second.LoadCopy<TypedDataAsset>(AssetId).ReadData<Settings>().Entries[0].Count);

        var handle = first.Acquire<TypedDataAsset>(AssetId);
        var original = handle.Asset;
        File.WriteAllText(Path.Combine(firstRoot, FileName), Fixture(4).ToString());
        var independent = first.LoadCopy<TypedDataAsset>(AssetId);
        Assert.NotSame(original, independent);
        Assert.Equal(4, independent.ReadData<Settings>().Entries[0].Count);
        Assert.Equal(0, first.CollectUnreferenced());
        handle.Dispose();
        using (var pending = first.Acquire<TypedDataAsset>(AssetId))
        {
            Assert.Same(original, pending.Asset);
            Assert.Equal(3, pending.Asset.ReadData<Settings>().Entries[0].Count);
        }

        Assert.Equal(1, first.CollectUnreferenced());
        using var refreshed = first.Acquire<TypedDataAsset>(AssetId);
        Assert.NotSame(original, refreshed.Asset);
        Assert.Equal(4, refreshed.Asset.ReadData<Settings>().Entries[0].Count);
    }

    [Fact]
    public void Incompatible_catalog_types_and_schema_dto_types_do_not_load()
    {
        var (manager, root) = Project();
        File.WriteAllText(Path.Combine(root, FileName), Fixture().ToString());
        File.WriteAllText(Path.Combine(root, "marker.sprite"), Fixture().ToString());
        Assert.Throws<InvalidOperationException>(() => manager.LoadCopy<SpriteData>(AssetId));
        Assert.Throws<InvalidOperationException>(() => manager.Acquire<TypedDataAsset>(OtherId));
        Assert.Throws<InvalidOperationException>(() => manager.LoadCopy<TypedDataAsset>(Guid.NewGuid()));
        using var document = manager.Acquire<TypedDataAsset>(AssetId);
        Assert.Throws<InvalidOperationException>(() => document.Asset.ReadData<Value>());
        Assert.Throws<InvalidOperationException>(() => manager.Acquire<SpriteData>(AssetId));
        Assert.Throws<ArgumentException>(() => manager.Replace(OtherId, document.Asset));
        Assert.Throws<InvalidOperationException>(() => manager.TypedDataSchemas.Register<Value>(Schema, 1));
    }

    [Theory]
    [InlineData("missing id", "non-empty GUID")]
    [InlineData("empty id", "non-empty GUID")]
    [InlineData("other id", "was requested as")]
    [InlineData("duplicate id", "Duplicate JSON property 'id'")]
    [InlineData("corrupt json", "JSON")]
    [InlineData("invalid syntax", "property name")]
    [InlineData("unknown version", "is not registered")]
    [InlineData("invalid data", "$.Entries[0].Count")]
    public void Invalid_documents_fail_with_the_file_path_and_do_not_create_cached_assets(string failure, string detail)
    {
        var (manager, root) = Project();
        var path = Path.Combine(root, FileName);
        var input = Fixture();
        switch (failure)
        {
            case "missing id": input.Remove("id"); break;
            case "empty id": input["id"] = Guid.Empty.ToString(); break;
            case "other id": input["id"] = OtherId.ToString(); break;
            case "unknown version": input["version"] = 2; break;
            case "invalid data": input["data"]!["Entries"]![0]!["Count"] = "not a number"; break;
        }

        var json = failure switch
        {
            "duplicate id" => $$"""{"id":"{{OtherId}}",{{input.ToString()[1..]}}""",
            "corrupt json" => """{"data":{""",
            "invalid syntax" => input.ToString().Replace("\"schema\"", "'schema'", StringComparison.Ordinal),
            _ => input.ToString(),
        };
        File.WriteAllText(path, json);
        var exception = Assert.Throws<InvalidDataException>(() => manager.Acquire<TypedDataAsset>(AssetId));
        Assert.Contains(path, exception.Message);
        Assert.Contains(detail, exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, manager.CollectUnreferenced());
        File.WriteAllText(path, Fixture().ToString());
        using var repaired = manager.Acquire<TypedDataAsset>(AssetId);
        Assert.Equal(AssetId, repaired.Asset.Id);
    }

    [Fact]
    public void A_catalog_cannot_list_two_typed_documents_with_the_same_guid()
    {
        var path = Path.Combine(_root.FullName, "AssetInfos.json");
        File.WriteAllText(path, $$"""
            {"asset_infos":[
                {"id":"{{AssetId}}","file_name":"left.typeddata"},
                {"id":"{{AssetId}}","file_name":"right.typeddata"}
            ]}
            """);

        try
        {
            Assert.Contains(AssetId.ToString(), Assert.Throws<InvalidDataException>(() => AssetCatalog.Load(path)).Message);
            Assert.False(AssetCatalog.IsLoaded);
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }

    private (AssetContentManager Manager, string Root) Project(string name = "project", bool register = true)
    {
        var root = _root.CreateSubdirectory(name).FullName;
        var catalog = new Dictionary<Guid, AssetInfo>
        {
            [AssetId] = new(AssetId) { FileName = FileName },
            [OtherId] = new(OtherId) { FileName = "marker.sprite", AssetType = "sprite" },
        };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, root, id => catalog.GetValueOrDefault(id)!),
        };
        AssetLoaderRegistry.RegisterLoaders(manager);
        if (register)
        {
            manager.TypedDataSchemas.Register<Settings>(Schema, 1);
        }
        return (manager, root);
    }

    private static JObject Fixture(int count = 3) => TypedDataJson.ParseObject(FixtureJson(count));

    private static string FixtureJson(int count = 3) => $$$"""
        {
          "id": "{{{AssetId}}}",
          "schema": "{{{Schema}}}",
          "version": 1,
          "data": {
            "$type": "Not.A.Registered.Type, Not.An.Assembly",
            "Entries": [
              {"Count": {{{count}}}, "Future": {"bits": [true, null, 2, 1.5, "01", "2001-02-03T04:05:06Z", 0.12345678901234567890123456789123]}},
              {"Count": 7, "Future": [1.0, "last"]}
            ],
            "FutureList": [{"points": [1, 0]}, {"points": [-1, 2]}]
          },
          "provenance": {"source": "table", "raw": {"flag": 129}},
          "future_envelope": {"order": ["b", "a"]}
        }
        """;

    private static Guid Save(string root, TypedDataAsset document)
    {
        var previousRoot = EngineEnvironment.ProjectPath;
        var savedId = Guid.Empty;
        void OnSaved(object? _, EditorAssetSavedEventArgs args) => savedId = args.AssetId;
        EditorAssetWriterService.AssetSaved += OnSaved;
        try
        {
            EngineEnvironment.ProjectPath = root;
            EditorAssetWriterService.SaveAsset(FileName, document);
            return savedId;
        }
        finally
        {
            EditorAssetWriterService.AssetSaved -= OnSaved;
            EngineEnvironment.ProjectPath = previousRoot;
        }
    }

    public void Dispose() => _root.Delete(recursive: true);

    public sealed class Settings
    {
        [JsonRequired]
        public Value[] Entries { get; set; } = [];
    }

    public sealed class Value
    {
        [JsonRequired]
        public int Count { get; set; }
    }
}
