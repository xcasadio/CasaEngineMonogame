using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>A .gltf whose buffer or image is missing or truncated leaves nothing in the project, and says which file it is.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class RefusedModelImportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngineRefusedImport", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _project;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly FileOperationService _service = new();
    private readonly List<string> _errors = new();

    public RefusedModelImportTests()
    {
        _source = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
        _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        _service.SetRoot(FileSystemScanner.ScanDirectory(_project));
        _service.ErrorOccurred += _errors.Add;
    }

    public void Dispose()
    {
        _service.Dispose();
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_root, true);
    }

    [Theory]
    [InlineData(null, false, "'hero.bin' is missing")]
    [InlineData(50, false, "'hero.bin' is truncated (50 bytes instead of 68)")]
    [InlineData(68, true, "'skin.png' is missing")]
    public void Import_WithABrokenCitedFile_LeavesNothingAndNamesTheFiles(int? binLength, bool citesImage, string expected)
    {
        string gltf = WriteGltf("hero.gltf", "hero.bin", binLength, citesImage);

        Assert.False(_service.TryImportOperation(new[] { gltf }, _project, out _));

        Assert.Empty(Directory.GetFiles(_project, "hero*", SearchOption.AllDirectories)
            .Where(path => !path.Contains(".editor-trash")));
        Assert.Empty(AssetCatalog.AssetInfos);
        Assert.Contains($"'hero.gltf' is not imported: {expected}.", Assert.Single(_errors));
        Assert.True(File.Exists(gltf));
    }

    [Fact]
    public void Import_Refused_KeepsTheFilesTheProjectAlreadyHas_AndImportsTheOthers()
    {
        string own = Path.Combine(_project, "hero.gltf");
        File.WriteAllText(own, "the author's file");
        EditorAssetImportService.EnsureFileAssetRegistered(own);
        _service.SetRoot(FileSystemScanner.ScanDirectory(_project));
        string refused = WriteGltf("hero.gltf", "hero.bin", binLength: null, citesImage: false);
        string valid = WriteGltf("kid.gltf", uri: null, binLength: null, citesImage: false);

        Assert.True(_service.TryImportOperation(new[] { refused, valid }, _project, out _));

        Assert.Equal("the author's file", File.ReadAllText(own));
        Assert.False(File.Exists(Path.Combine(_project, "hero (1).gltf")));
        Assert.True(File.Exists(Path.Combine(_project, "kid.model")));
        Assert.Contains(AssetCatalog.AssetInfos, info => info.FileName == "hero.gltf");
        Assert.DoesNotContain(AssetCatalog.AssetInfos, info => info.FileName.Contains("(1)"));
        Assert.Single(_errors);
    }

    // The buffer of the .gltf is written beside it: whether the imported model then loads from the project is another matter.
    [Fact]
    public void Import_WithItsBufferBesideIt_IsNotRefused()
    {
        string gltf = WriteGltf("hero.gltf", "hero.bin", binLength: 68, citesImage: false);

        Assert.True(_service.TryImportOperation(new[] { gltf }, _project, out _));

        Assert.True(File.Exists(Path.Combine(_project, "hero.model")));
        Assert.Empty(_errors);
    }

    // A triangle with one animation of its node. No uri: the buffer is a data uri.
    private string WriteGltf(string fileName, string? uri, int? binLength, bool citesImage)
    {
        float[] values = { 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 1, 0, 0 };
        var bytes = new byte[values.Length * sizeof(float)];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        if (uri != null && binLength is { } length)
        {
            File.WriteAllBytes(Path.Combine(_source, uri), bytes[..length]);
        }

        uri ??= "data:application/octet-stream;base64," + Convert.ToBase64String(bytes);
        string material = citesImage ? ",\"material\":0" : "";
        string images = citesImage
            ? ",\"images\":[{\"uri\":\"skin.png\"}],\"textures\":[{\"source\":0}],"
              + "\"materials\":[{\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":0}}}]"
            : "";
        string json = "{\"asset\":{\"version\":\"2.0\"},\"scene\":0,\"scenes\":[{\"nodes\":[0]}],\"nodes\":[{\"name\":\"N\",\"mesh\":0}],"
            + "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}" + material + "}]}],"
            + "\"animations\":[{\"name\":\"Move\",\"samplers\":[{\"input\":1,\"output\":2}],"
            + "\"channels\":[{\"sampler\":0,\"target\":{\"node\":0,\"path\":\"translation\"}}]}],"
            + "\"buffers\":[{\"uri\":\"" + uri + "\",\"byteLength\":68}],"
            + "\"bufferViews\":[{\"buffer\":0,\"byteOffset\":0,\"byteLength\":36},{\"buffer\":0,\"byteOffset\":36,\"byteLength\":8},"
            + "{\"buffer\":0,\"byteOffset\":44,\"byteLength\":24}],"
            + "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\",\"min\":[0,0,0],\"max\":[1,1,0]},"
            + "{\"bufferView\":1,\"componentType\":5126,\"count\":2,\"type\":\"SCALAR\",\"min\":[0],\"max\":[1]},"
            + "{\"bufferView\":2,\"componentType\":5126,\"count\":2,\"type\":\"VEC3\"}]" + images + "}";
        string path = Path.Combine(_source, fileName);
        File.WriteAllText(path, json);
        return path;
    }
}
