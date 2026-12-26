using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>A model import remembers its source and products, and the original path stays on this computer (ADR-0513).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ImportSourceStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngineImportSources", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _project;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly FileOperationService _service = new();
    private readonly List<string> _warnings = new();
    private readonly List<string> _errors = new();

    public ImportSourceStoreTests()
    {
        _source = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
        _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        _service.SetRoot(FileSystemScanner.ScanDirectory(_project));
        _service.WarningOccurred += _warnings.Add;
        _service.ErrorOccurred += _errors.Add;
    }

    public void Dispose()
    {
        _service.Dispose();
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_root, true);
    }

    private string SharedPath => ImportSourceStore.GetPath(_project);
    private string LocalPath => ImportSourceStore.GetLocalPath(_project);
    private string IgnorePath => Path.Combine(_project, ".casaeditor", ".gitignore");

    [Fact]
    public void Import_OfAStaticModel_RecordsItsProductsAndItsSource()
    {
        string original = WriteGltf("hero.gltf", animated: false);

        Import(original);

        var model = Entry("hero.staticModel");
        var record = Assert.Single(ImportSourceStore.FindRecords(_project, model.Id));
        Assert.Equal(Entry("hero.gltf").Id, record.SourceId);
        Assert.Equal("LitDiffuse", record.MaterialTemplate);
        var material = Assert.Single(record.Products, product => product.Role == ImportedProductRole.Material);
        Assert.Equal("Paint", material.SourceName);
        Assert.Equal(ImportSourceStore.ComputeHash(Full(AssetCatalog.Get(material.AssetId)!.FileName)), material.Hash);
        var part = Assert.Single(record.Products, product => product.Role == ImportedProductRole.Part);
        Assert.Equal(material.AssetId, part.AssetId);
        Assert.Contains(record.Products, product => product.Role == ImportedProductRole.Image);
        Assert.Contains(record.Products, product => product.Role == ImportedProductRole.Texture);
        Assert.Equal(ImportSourceStore.ComputeHash(Full("hero.staticModel")),
            record.Products.Single(product => product.AssetId == model.Id).Hash);
        Assert.Equal(original, ImportSourceStore.FindOriginalPath(_project, record.SourceId));
        Assert.Empty(_warnings);
    }

    [Fact]
    public void Import_ASecondTime_RecordsTheSharedImageAsNotCreated()
    {
        string original = WriteGltf("hero.gltf", animated: false);
        Import(original);
        var firstSource = Assert.Single(Sources());
        var first = Products(firstSource);

        Import(original);

        var second = Products(Assert.Single(Sources(), source => (string)source["id"]! != (string)firstSource["id"]!));
        // The image and its texture are in both records.
        Assert.Equal(2, second.Count(product => (string)product["role"]! != ImportedProductRole.Part
            && first.Any(known => (string)known["id"]! == (string)product["id"]!)));
        Assert.All(first, product => Assert.Equal((string)product["role"]! != ImportedProductRole.Part, (bool)product["created"]!));
        Assert.All(second.Where(product => (string)product["role"]! is ImportedProductRole.Image or ImportedProductRole.Texture),
            product => Assert.False((bool)product["created"]!));
        Assert.True((bool)second.Single(product => (string)product["role"]! == ImportedProductRole.StaticModel)["created"]!);
    }

    [Fact]
    public void ImportFile_CalledByCode_SaysWhatItCreated()
    {
        string original = WriteGltf("hero.gltf", animated: false);
        File.Copy(original, Full("hero.gltf"));

        EditorAssetImportService.ImportFile(original, Full("hero.gltf"));

        Assert.All(EditorAssetImportService.LastImportProducts,
            product => Assert.Equal(product.Role != ImportedProductRole.Part, product.Created));
    }

    private JArray Sources() => (JArray)JObject.Parse(File.ReadAllText(SharedPath))["sources"]!;

    private static List<JToken> Products(JToken source) => ((JArray)source["products"]!).ToList();

    [Fact]
    public void Import_OfARig_RecordsSkeletonClipsAndModel()
    {
        Import(WriteGltf("hero.gltf", animated: true));

        var record = Assert.Single(ImportSourceStore.FindRecords(_project, Entry("hero.model").Id));
        Assert.Contains(record.Products, product => product.Role == ImportedProductRole.Skeleton);
        Assert.Contains(record.Products, product => product.Role == ImportedProductRole.Clip);
    }

    [Theory]
    [InlineData("a.material", true)]
    [InlineData("a.texture", true)]
    [InlineData("a.staticModel", true)]
    [InlineData("a.model", true)]
    [InlineData("a.skeleton", true)]
    [InlineData("a.skeletonAnim", true)]
    [InlineData("a.png", false)]
    [InlineData("a.glb", false)]
    [InlineData("a.gltf", false)]
    public void ComputeHash_IgnoresTheLineEndingsOfEngineTextFilesOnly(string fileName, bool same)
    {
        File.WriteAllText(Full(fileName), "{\n  \"a\": 1\n}\n");
        string lf = ImportSourceStore.ComputeHash(Full(fileName));
        File.WriteAllText(Full(fileName), "{\r\n  \"a\": 1\r\n}\r\n");

        Assert.Equal(same, lf == ImportSourceStore.ComputeHash(Full(fileName)));
    }

    [Fact]
    public void Import_WritesNoPathInTheSharedFile_AndKeepsTheKeysOfTheCatalog()
    {
        string original = WriteGltf("hero.gltf", animated: false);

        Import(original);

        string shared = File.ReadAllText(SharedPath);
        Assert.DoesNotContain("source", shared.Replace("\"sources\"", ""));
        Assert.DoesNotContain(Path.GetFileName(_root), shared);
        var catalog = JObject.Parse(File.ReadAllText(Full("AssetInfos.json")));
        Assert.All((JArray)catalog["asset_infos"]!, entry => Assert.Equal(
            new[] { "asset_type", "file_name", "id", "name" },
            ((JObject)entry).Properties().Select(property => property.Name).Order()));
        Assert.DoesNotContain(AssetCatalog.AssetInfos, info => info.FileName.Contains("import", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("import-sources.editor.json*" + Environment.NewLine, File.ReadAllText(IgnorePath));
    }

    [Fact]
    public void Rename_OfTheModel_KeepsTheLink()
    {
        string original = WriteGltf("hero.gltf", animated: false);
        Import(original);
        Guid modelId = Entry("hero.staticModel").Id;

        Assert.True(_service.TryRenameOperation(Full("hero.staticModel"), "knight", out _));

        var record = Assert.Single(ImportSourceStore.FindRecords(_project, modelId));
        Assert.Equal(original, ImportSourceStore.FindOriginalPath(_project, record.SourceId));
    }

    [Fact]
    public void Import_UndoneThenRedone_KeepsTheLink()
    {
        string original = WriteGltf("hero.gltf", animated: false);
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out var operation));
        Guid modelId = Entry("hero.staticModel").Id;

        Assert.True(operation.Undo(_service));
        Assert.True(operation.Redo(_service));

        Assert.Equal(modelId, Entry("hero.staticModel").Id);
        var record = Assert.Single(ImportSourceStore.FindRecords(_project, modelId));
        Assert.Equal(Entry("hero.gltf").Id, record.SourceId);
        Assert.Equal(original, ImportSourceStore.FindOriginalPath(_project, record.SourceId));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"version\":2,\"sources\":[],\"paths\":{}}")]
    [InlineData("{\"sources\":[]}")]
    // The same source twice with two contents.
    [InlineData("{\"version\":1,\"sources\":[" + SourceEntry + "," + OtherSourceEntry + "],\"paths\":{\"a\":5}}")]
    // Elements that are no object.
    [InlineData("{\"version\":1,\"sources\":[1],\"paths\":[1]}")]
    [InlineData("{\"version\":1,\"sources\":[{\"id\":\"11111111-1111-1111-1111-111111111111\",\"material_template\":\"LitDiffuse\",\"products\":[\"x\"]}],\"paths\":{\"a\":[1]}}")]
    // Values of the wrong type, and a key twice in one object.
    [InlineData("{\"version\":1,\"sources\":[{\"id\":\"11111111-1111-1111-1111-111111111111\",\"material_template\":5,\"products\":[]}],\"paths\":{\"a\":{}}}")]
    [InlineData("{\"version\":1,\"sources\":[],\"sources\":[],\"paths\":{},\"paths\":{}}")]
    // A next_slot_index that is no positive whole number.
    [InlineData("{\"version\":1,\"sources\":[{\"id\":\"11111111-1111-1111-1111-111111111111\",\"material_template\":\"LitDiffuse\",\"next_slot_index\":\"3\",\"products\":[]}],\"paths\":{\"a\":5}}")]
    [InlineData("{\"version\":1,\"sources\":[{\"id\":\"11111111-1111-1111-1111-111111111111\",\"material_template\":\"LitDiffuse\",\"next_slot_index\":-1,\"products\":[]}],\"paths\":{\"a\":5}}")]
    [InlineData("{\"version\":1,\"sources\":[{\"id\":\"11111111-1111-1111-1111-111111111111\",\"material_template\":\"LitDiffuse\",\"next_slot_index\":99999999999999999999,\"products\":[]}],\"paths\":{\"a\":5}}")]
    public void Import_NextToAnUnreadableOrNewerFile_NeverRewritesIt(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LocalPath)!);
        File.WriteAllText(SharedPath, content);
        File.WriteAllText(LocalPath, content);

        Import(WriteGltf("hero.gltf", animated: false));

        Assert.Equal(content, File.ReadAllText(SharedPath));
        Assert.Equal(content, File.ReadAllText(LocalPath));
        Assert.True(File.Exists(Full("hero.staticModel")));
        string warning = Assert.Single(_warnings);
        Assert.Contains(ImportSourceStore.FileName, warning);
        Assert.Contains(ImportSourceStore.LocalFileName, warning);
    }

    [Fact]
    public void Import_NextToASourceListedTwiceTheSameWay_KeepsOneOfThem()
    {
        File.WriteAllText(SharedPath, "{\"version\":1,\"sources\":[" + SourceEntry + "," + SourceEntry + "]}");

        Import(WriteGltf("hero.gltf", animated: false));

        Assert.Empty(_warnings);
        Assert.Single(ImportSourceStore.FindRecords(_project, Guid.Parse("11111111-1111-1111-1111-111111111111")));
        Assert.Equal(2, ((JArray)JObject.Parse(File.ReadAllText(SharedPath))["sources"]!).Count);
    }

    [Fact]
    public void FindOriginalPath_WithAValueThatIsNoText_KnowsNoPath()
    {
        var id = Guid.NewGuid();
        Directory.CreateDirectory(Path.GetDirectoryName(LocalPath)!);
        File.WriteAllText(LocalPath, "{\"version\":1,\"paths\":{\"" + id + "\":[\"a\"]}}");

        Assert.Null(ImportSourceStore.FindOriginalPath(_project, id));
    }

    [Theory]
    [InlineData("*.tmp\r\n", "*.tmp\r\nimport-sources.editor.json*\r\n")]
    [InlineData("*.tmp\nkeep", "*.tmp\nkeep\nimport-sources.editor.json*\n")]
    [InlineData("import-sources.editor.json*\n# mine\n", "import-sources.editor.json*\n# mine\n")]
    // A line without the star leaves the temporary file to git.
    [InlineData("import-sources.editor.json\n", "import-sources.editor.json\nimport-sources.editor.json*\n")]
    // A later rule can take the file back.
    [InlineData("import-sources.editor.json*\n!*.json\n", "import-sources.editor.json*\n!*.json\nimport-sources.editor.json*\n")]
    public void Import_KeepsTheLinesOfAnExistingGitIgnore(string before, string after)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(IgnorePath)!);
        File.WriteAllText(IgnorePath, before);

        Import(WriteGltf("hero.gltf", animated: false));
        Import(WriteGltf("kid.gltf", animated: false));

        Assert.Equal(after, File.ReadAllText(IgnorePath));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Import_WithAGitIgnoreThatIsNotUtf8_LeavesItAndDoesNotRememberThePath(bool byteOrderMark)
    {
        var encoding = new System.Text.UnicodeEncoding(bigEndian: false, byteOrderMark);
        byte[] content = encoding.GetPreamble().Concat(encoding.GetBytes("*.tmp\r\n")).ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(IgnorePath)!);
        File.WriteAllBytes(IgnorePath, content);

        Import(WriteGltf("hero.gltf", animated: false));

        Assert.Equal(content, File.ReadAllBytes(IgnorePath));
        Assert.False(File.Exists(LocalPath));
        Assert.True(File.Exists(SharedPath));
        Assert.Contains("path of the imported file is not remembered", Assert.Single(_warnings));
    }

    [Fact]
    public void Import_WhenTheGitIgnoreCannotBeWritten_DoesNotRememberThePath()
    {
        Directory.CreateDirectory(IgnorePath);

        Import(WriteGltf("hero.gltf", animated: false));

        Assert.False(File.Exists(LocalPath));
        Assert.True(File.Exists(SharedPath));
        Assert.True(File.Exists(Full("hero.staticModel")));
        Assert.Contains("path of the imported file is not remembered", Assert.Single(_warnings));
    }

    [Fact]
    public void ImportFile_CalledByCode_WritesNeitherFile()
    {
        string original = WriteGltf("hero.gltf", animated: false);
        File.Copy(original, Full("hero.gltf"));

        EditorAssetImportService.ImportFile(original, Full("hero.gltf"));

        Assert.False(File.Exists(SharedPath));
        Assert.False(File.Exists(LocalPath));
    }

    private const string SourceEntry = "{\"id\":\"11111111-1111-1111-1111-111111111111\",\"material_template\":\"LitDiffuse\",\"products\":[]}";
    private const string OtherSourceEntry = "{\"id\":\"11111111-1111-1111-1111-111111111111\",\"material_template\":\"LitPbr\",\"products\":[]}";

    private void Import(string original)
    {
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _));
        Assert.Empty(_errors);
    }

    private string Full(string relativePath) => Path.Combine(_project, relativePath);

    private static AssetInfo Entry(string fileName) => AssetCatalog.GetByFileName(fileName)!;

    // A textured triangle; animated, its node moves and the import makes a rig of it.
    private string WriteGltf(string fileName, bool animated)
    {
        File.WriteAllBytes(Path.Combine(_source, "skin.png"), Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII="));
        float[] values = { 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 1, 0, 0 };
        var bytes = new byte[values.Length * sizeof(float)];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        string uri = "data:application/octet-stream;base64," + Convert.ToBase64String(bytes);
        string json = "{\"asset\":{\"version\":\"2.0\"},\"scene\":0,\"scenes\":[{\"nodes\":[0]}],\"nodes\":[{\"name\":\"N\",\"mesh\":0}],"
            + "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0},\"material\":0}]}],"
            + "\"images\":[{\"uri\":\"skin.png\"}],\"textures\":[{\"source\":0}],"
            + "\"materials\":[{\"name\":\"Paint\",\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":0}}}],"
            + "\"buffers\":[{\"uri\":\"" + uri + "\",\"byteLength\":68}],"
            + "\"bufferViews\":[{\"buffer\":0,\"byteOffset\":0,\"byteLength\":36},{\"buffer\":0,\"byteOffset\":36,\"byteLength\":8},"
            + "{\"buffer\":0,\"byteOffset\":44,\"byteLength\":24}],"
            + "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\",\"min\":[0,0,0],\"max\":[1,1,0]},"
            + "{\"bufferView\":1,\"componentType\":5126,\"count\":2,\"type\":\"SCALAR\",\"min\":[0],\"max\":[1]},"
            + "{\"bufferView\":2,\"componentType\":5126,\"count\":2,\"type\":\"VEC3\"}]"
            + (animated
                ? ",\"animations\":[{\"name\":\"Walk\",\"channels\":[{\"sampler\":0,\"target\":{\"node\":0,\"path\":\"translation\"}}],"
                  + "\"samplers\":[{\"input\":1,\"output\":2}]}]"
                : "")
            + "}";
        string path = Path.Combine(_source, fileName);
        File.WriteAllText(path, json);
        return path;
    }
}
