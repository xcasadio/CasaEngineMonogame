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

    // 1x1 PNG and the shortest JPEG the checks take: a segment before the scan holds an end marker of its own, as a thumbnail does.
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");
    private static readonly byte[] Jpeg =
        { 0xFF, 0xD8, 0xFF, 0xE1, 0x00, 0x04, 0xFF, 0xD9, 0xFF, 0xDA, 0x00, 0x02, 0x11, 0x22, 0xFF, 0xD9 };

    public static TheoryData<string, byte[], string> BrokenImages => new()
    {
        { "skin.png", Array.Empty<byte>(), "is empty" },
        { "skin.png", new byte[] { 1, 2, 3, 4 }, "is not a PNG or JPEG image" },
        { "skin.png", Png[..^12], "is truncated" },
        { "skin.jpg", Jpeg[..^2], "is truncated" },
    };

    [Theory]
    [MemberData(nameof(BrokenImages))]
    public void Import_WithABrokenImage_IsRefused_ForARigAndForAStaticModel(string name, byte[] content, string fault)
    {
        File.WriteAllBytes(Path.Combine(_source, name), content);
        foreach (bool animated in new[] { true, false })
        {
            _errors.Clear();
            string gltf = WriteGltf("hero.gltf", uri: null, binLength: null, citesImage: true, name, animated);

            Assert.False(_service.TryImportOperation(new[] { gltf }, _project, out _));

            Assert.Empty(ProjectFiles());
            Assert.Empty(AssetCatalog.AssetInfos);
            Assert.Contains($"'hero.gltf' is not imported: '{name}' {fault}.", Assert.Single(_errors));
        }
    }

    public static TheoryData<string, byte[]> UnusualImages => new()
    {
        { "skin.png", Png.Concat(new byte[] { 1, 2, 3 }).ToArray() },
        { "skin.jpg", Jpeg.Concat(new byte[] { 1, 2, 3 }).ToArray() },
        { "skin.jpg", Png },
    };

    [Theory]
    [MemberData(nameof(UnusualImages))]
    public void Import_WithAWholeButUnusualImage_IsNotRefused(string name, byte[] content)
    {
        File.WriteAllBytes(Path.Combine(_source, name), content);
        string gltf = WriteGltf("hero.gltf", uri: null, binLength: null, citesImage: true, name);

        EditorAssetImportService.ImportFile(gltf, CopyToProject(gltf));

        Assert.Null(EditorAssetImportService.LastModelImportRefusal);
    }

    [Fact]
    public void Import_WithALockedImage_IsRefused()
    {
        string image = Path.Combine(_source, "skin.png");
        File.WriteAllBytes(image, Png);
        string gltf = WriteGltf("hero.gltf", uri: null, binLength: null, citesImage: true);
        using var held = new FileStream(image, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.False(_service.TryImportOperation(new[] { gltf }, _project, out _));

        Assert.Empty(ProjectFiles());
        Assert.Contains("'skin.png' cannot be read.", Assert.Single(_errors));
    }

    [Fact]
    public void Import_CitingAnImageByAnAbsolutePath_IsRefused()
    {
        string image = Path.Combine(_source, "skin.png").Replace('\\', '/');
        File.WriteAllBytes(image, Png);
        string gltf = WriteGltf("hero.gltf", uri: null, binLength: null, citesImage: true, image);

        Assert.False(_service.TryImportOperation(new[] { gltf }, _project, out _));

        Assert.Empty(ProjectFiles());
        Assert.Contains($"'{image}' is not a path relative to the .gltf.", Assert.Single(_errors));
    }

    [Fact]
    public void Import_CitingAMissingFileTwice_NamesItOnce()
    {
        string gltf = WriteGltf("hero.gltf", uri: null, binLength: null, citesImage: true);
        File.WriteAllText(gltf, File.ReadAllText(gltf).Replace("{\"uri\":\"skin.png\"}", "{\"uri\":\"skin.png\"},{\"uri\":\"skin.png\"}"));

        _service.TryImportOperation(new[] { gltf }, _project, out _);

        Assert.Contains("'hero.gltf' is not imported: 'skin.png' is missing.", Assert.Single(_errors));
    }

    // The target folder written with forward slashes: the copy is still known as the one this import made.
    [Fact]
    public void Import_IntoAFolderWrittenWithForwardSlashes_TakesTheRefusedCopyBack()
    {
        string gltf = WriteGltf("hero.gltf", "hero.bin", binLength: null, citesImage: false);

        Assert.False(_service.TryImportOperation(new[] { gltf }, _project.Replace('\\', '/'), out _));

        Assert.Empty(ProjectFiles());
    }

    [Fact]
    public void Import_FailingOnAnotherFile_StillReportsTheRefusedGltf()
    {
        string refused = WriteGltf("hero.gltf", "hero.bin", binLength: null, citesImage: false);
        string failing = Path.Combine(_source, "level.tmx");
        File.WriteAllText(failing, "not a map");

        Assert.False(_service.TryImportOperation(new[] { refused, failing }, _project, out _));

        string error = Assert.Single(_errors);
        Assert.Contains("'hero.bin' is missing", error);
        Assert.Contains("Cannot import into", error);
    }

    private IEnumerable<string> ProjectFiles()
        => Directory.GetFiles(_project, "*", SearchOption.AllDirectories).Where(path => !path.Contains(".editor-trash")
            && !path.EndsWith("AssetInfos.json", StringComparison.OrdinalIgnoreCase));

    private string CopyToProject(string source)
    {
        string copy = Path.Combine(_project, Path.GetFileName(source));
        File.Copy(source, copy);
        return copy;
    }

    [Fact]
    public void Import_WithItsBufferBesideIt_IsNotRefused()
    {
        string gltf = WriteGltf("hero.gltf", "hero.bin", binLength: 68, citesImage: false);

        Assert.True(_service.TryImportOperation(new[] { gltf }, _project, out _));

        Assert.True(File.Exists(Path.Combine(_project, "hero.model")));
        Assert.Empty(_errors);
    }

    // A triangle with one animation of its node. No uri: the buffer is a data uri.
    private string WriteGltf(string fileName, string? uri, int? binLength, bool citesImage, string imageName = "skin.png",
        bool animated = true)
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
            ? ",\"images\":[{\"uri\":\"" + imageName + "\"}],\"textures\":[{\"source\":0}],"
              + "\"materials\":[{\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":0}}}]"
            : "";
        string json = "{\"asset\":{\"version\":\"2.0\"},\"scene\":0,\"scenes\":[{\"nodes\":[0]}],\"nodes\":[{\"name\":\"N\",\"mesh\":0}],"
            + "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}" + material + "}]}],"
            + (animated
                ? "\"animations\":[{\"name\":\"Move\",\"samplers\":[{\"input\":1,\"output\":2}],"
                  + "\"channels\":[{\"sampler\":0,\"target\":{\"node\":0,\"path\":\"translation\"}}]}],"
                : "")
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
