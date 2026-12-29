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
    public void Import_WithAnotherFileThatFails_ReportsBothRefusals()
    {
        string refused = WriteGltf("hero.gltf", "hero.bin", binLength: null, citesImage: false);
        string failing = Path.Combine(_source, "level.tmx");
        File.WriteAllText(failing, "not a map");

        Assert.False(_service.TryImportOperation(new[] { refused, failing }, _project, out _));

        string error = Assert.Single(_errors);
        Assert.Contains("'hero.bin' is missing", error);
        Assert.Contains("'level.tmx' is not imported: ", error);
    }

    private static readonly byte[] WebP = Convert.FromBase64String(
        "UklGRjwAAABXRUJQVlA4IDAAAADQAQCdASoBAAEAAUAmJaACdLoB+AADsAD+8ut//NgVzXPv9//S4P0uD9Lg/9KQAAA=");
    // A KTX2 header: the identifier, then fields this test leaves at zero.
    private static readonly byte[] Ktx2 = new byte[] { 0xAB, 0x4B, 0x54, 0x58, 0x20, 0x32, 0x30, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A }.Concat(new byte[92]).ToArray();

    public static TheoryData<string, string, string> ExtensionImages => new()
    {
        { "EXT_texture_webp", "skin.webp", "WebP" },
        { "KHR_texture_basisu", "skin.ktx2", "KTX2" },
    };

    [Theory]
    [MemberData(nameof(ExtensionImages))]
    public void Import_WithAFallbackImage_IsImportedAndKeepsBothImages(string extension, string fileName, string format)
    {
        foreach (bool animated in new[] { true, false })
        {
            string gltf = WriteTexturedGltf(animated, "{\"source\":0,\"extensions\":{\"" + extension + "\":{\"source\":1}}}",
                ("skin.png", Png), (fileName, format == "WebP" ? WebP : Ktx2));
            File.WriteAllText(gltf, File.ReadAllText(gltf).Replace("\"scene\":0", "\"extensionsUsed\":[\"" + extension + "\"],\"scene\":0"));

            Assert.True(_service.TryImportOperation(new[] { gltf }, _project, out _));

            Assert.Empty(_errors);
            Assert.Contains(Directory.GetFiles(_project), path => path.EndsWith(animated ? ".model" : ".staticModel"));
        }

        // The packed .glb of the rig loads, and holds both images, each under its own type.
        Assert.NotNull(new CasaEngine.Framework.Assets.Animations.GltfRiggedModelReader(null, null).LoadAsset(Path.Combine(_project, "hero.glb")));
        string glb = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(_project, "hero.glb")));
        Assert.Contains("image/png", glb);
        Assert.Contains("image/" + format.ToLowerInvariant(), glb);
    }

    [Theory]
    [MemberData(nameof(ExtensionImages))]
    public void Import_WithOnlyAnUnsupportedImage_IsRefusedAndSaysSo(string extension, string fileName, string format)
    {
        byte[] content = format == "WebP" ? WebP : Ktx2;
        foreach (bool declared in new[] { false, true })
        foreach (string texture in new[] { "{\"extensions\":{\"" + extension + "\":{\"source\":0}}}", "{\"source\":0}" })
        {
            _errors.Clear();
            string gltf = WriteTexturedGltf(animated: true, texture, (fileName, content));
            if (declared)
            {
                File.WriteAllText(gltf, File.ReadAllText(gltf).Replace("\"scene\":0", "\"extensionsUsed\":[\"" + extension + "\"],\"scene\":0"));
            }


            Assert.False(_service.TryImportOperation(new[] { gltf }, _project, out _));

            Assert.Empty(ProjectFiles());
            Assert.Contains($"'hero.gltf' is not imported: '{fileName}' is a {format} image, which is not supported.",
                Assert.Single(_errors));
        }
    }

    // The file also holds a texture the reader does not support, which is not why it is refused here.
    [Theory]
    [InlineData("skin.dds", "MSFT_texture_dds")]
    [InlineData("skin.webp", "EXT_texture_webp")]
    [InlineData("skin.ktx2", "KHR_texture_basisu")]
    public void Import_WithAnUnknownRequiredExtension_SaysSoAndNotTheImage(string fileName, string extension)
    {
        byte[] content = fileName.EndsWith("webp", StringComparison.Ordinal) ? WebP
            : fileName.EndsWith("ktx2", StringComparison.Ordinal) ? Ktx2
            : "DDS "u8.ToArray().Concat(new byte[124]).ToArray();
        string gltf = WriteTexturedGltf(animated: true, "{\"extensions\":{\"" + extension + "\":{\"source\":0}}}",
            (fileName, content));
        File.WriteAllText(gltf, File.ReadAllText(gltf).Replace("\"scene\":0",
            "\"extensionsUsed\":[\"" + extension + "\",\"CASA_unknown\"],\"extensionsRequired\":[\"CASA_unknown\"],\"scene\":0"));

        Assert.False(_service.TryImportOperation(new[] { gltf }, _project, out _));

        Assert.Empty(ProjectFiles());
        Assert.Contains("'hero.gltf' is not imported: the glTF extension 'CASA_unknown' is not supported", Assert.Single(_errors));
    }

    // A source of a texture is refused before the reader reads the file; an image no texture cites, when the reader refuses it.
    [Theory]
    [InlineData("skin.gif", "GIF89a", "GIF")]
    [InlineData("skin.bmp", "BM", "BMP")]
    [InlineData("skin.tga", "\0\0\u0002", "TGA")]
    public void Import_WithAnImageOfAnotherFormat_SaysItIsNotSupported(string fileName, string start, string format)
    {
        byte[] content = System.Text.Encoding.ASCII.GetBytes(start).Concat(new byte[64]).ToArray();
        foreach (var images in new[] { new[] { (fileName, content) }, new[] { ("skin.png", Png), (fileName, content) } })
        {
            _errors.Clear();
            string gltf = WriteTexturedGltf(animated: true, "{\"source\":0}", images);

            Assert.False(_service.TryImportOperation(new[] { gltf }, _project, out _));

            Assert.Empty(ProjectFiles());
            Assert.Contains($"'hero.gltf' is not imported: '{fileName}' is a {format} image, which is not supported.",
                Assert.Single(_errors));
        }
    }

    // The mesh samples the PNG; the other texture, which nothing uses, has a DDS source.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Import_WithADdsSourceNoMeshUses_IsImported(bool animated)
    {
        string gltf = WriteTexturedGltf(animated, "{\"source\":0},{\"source\":1}", ("skin.png", Png),
            ("spare.dds", "DDS "u8.ToArray().Concat(new byte[124]).ToArray()));

        Assert.True(_service.TryImportOperation(new[] { gltf }, _project, out _));

        Assert.Empty(_errors);
        Assert.Contains(Directory.GetFiles(_project), path => path.EndsWith(animated ? ".model" : ".staticModel"));
    }

    [Fact]
    public void Import_WithABrokenImageNoTextureCites_IsImported()
    {
        string gltf = WriteTexturedGltf(animated: true, "{\"source\":0}", ("skin.png", Png), ("unused.png", Png[..^12]));

        Assert.True(_service.TryImportOperation(new[] { gltf }, _project, out _));

        Assert.Empty(_errors);
    }

    // The material samples the first texture; the images are written beside the .gltf.
    private string WriteTexturedGltf(bool animated, string texture, params (string Name, byte[] Content)[] images)
    {
        string path = WriteGltf("hero.gltf", uri: null, binLength: null, citesImage: true, "placeholder", animated);
        foreach (var image in images)
        {
            File.WriteAllBytes(Path.Combine(_source, image.Name), image.Content);
        }

        string cited = string.Join(",", images.Select(image => "{\"uri\":\"" + image.Name + "\"}"));
        File.WriteAllText(path, File.ReadAllText(path)
            .Replace("{\"uri\":\"placeholder\"}", cited)
            .Replace("\"textures\":[{\"source\":0}]", "\"textures\":[" + texture + "]"));
        return path;
    }

    public static TheoryData<string, bool, string> RefusedByTheReader()
    {
        var cases = new TheoryData<string, bool, string>();
        foreach (bool animated in new[] { true, false })
        {
            cases.Add("empty image no texture cites", animated, "'unused.png' is empty");
            cases.Add("invalid image of an extension", animated, "'unused.png' is not an image");
            cases.Add("required extension", animated, "the glTF extension 'CASA_unknown' is not supported");
            cases.Add("dds without fallback", animated, "'skin.dds' is a DDS image, which is not supported");
        }

        cases.Add("too many joints", true, "has 128 joints; a skinned model holds at most 127");
        return cases;
    }

    [Theory]
    [MemberData(nameof(RefusedByTheReader))]
    public void Import_OfAFileTheReaderRefuses_LeavesNothingAndShowsWhy(string refusal, bool animated, string reason)
    {
        string gltf = WriteRefusedByTheReader(refusal, animated);

        Assert.False(_service.TryImportOperation(new[] { gltf }, _project, out _));

        Assert.Empty(ProjectFiles());
        Assert.Empty(AssetCatalog.AssetInfos);
        string error = Assert.Single(_errors);
        Assert.StartsWith("'hero.gltf' is not imported: ", error);
        Assert.Contains(reason, error);
    }

    [Fact]
    public void Import_OfAGlbCutShort_LeavesNothingAndShowsWhy()
    {
        string glb = Path.Combine(_source, "hero.glb");
        File.WriteAllBytes(glb, new byte[] { 0x67, 0x6C, 0x54, 0x46, 2, 0, 0, 0, 99, 0, 0, 0 });

        Assert.False(_service.TryImportOperation(new[] { glb }, _project, out _));

        Assert.Empty(ProjectFiles());
        Assert.StartsWith("'hero.glb' is not imported: ", Assert.Single(_errors));
    }

    private string WriteRefusedByTheReader(string refusal, bool animated)
    {
        string gltf = WriteGltf("hero.gltf", uri: null, binLength: null, citesImage: false, animated: animated);
        var json = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(gltf));
        var primitive = json["meshes"]![0]!["primitives"]![0]!;
        switch (refusal)
        {
            case "empty image no texture cites":
            case "invalid image of an extension":
                File.WriteAllBytes(Path.Combine(_source, "unused.png"),
                    refusal.StartsWith("empty", StringComparison.Ordinal) ? Array.Empty<byte>() : new byte[] { 1, 2, 3, 4 });
                File.WriteAllBytes(Path.Combine(_source, "skin.png"), Png);
                json["images"] = Newtonsoft.Json.Linq.JArray.Parse("[{\"uri\":\"skin.png\"},{\"uri\":\"unused.png\"}]");
                if (refusal.StartsWith("invalid", StringComparison.Ordinal))
                {
                    json["textures"] = Newtonsoft.Json.Linq.JArray.Parse(
                        "[{\"source\":0,\"extensions\":{\"EXT_texture_webp\":{\"source\":1}}}]");
                    json["extensionsUsed"] = new Newtonsoft.Json.Linq.JArray("EXT_texture_webp");
                }

                break;
            case "required extension":
                json["extensionsUsed"] = new Newtonsoft.Json.Linq.JArray("CASA_unknown");
                json["extensionsRequired"] = new Newtonsoft.Json.Linq.JArray("CASA_unknown");
                break;
            case "dds without fallback":
                File.WriteAllBytes(Path.Combine(_source, "skin.dds"), "DDS "u8.ToArray().Concat(new byte[124]).ToArray());
                json["images"] = Newtonsoft.Json.Linq.JArray.Parse("[{\"uri\":\"skin.dds\"}]");
                json["textures"] = Newtonsoft.Json.Linq.JArray.Parse("[{\"extensions\":{\"MSFT_texture_dds\":{\"source\":0}}}]");
                json["extensionsUsed"] = new Newtonsoft.Json.Linq.JArray("MSFT_texture_dds");
                json["materials"] = Newtonsoft.Json.Linq.JArray.Parse("[{\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":0}}}]");
                primitive["material"] = 0;
                break;
            default:
                var nodes = (Newtonsoft.Json.Linq.JArray)json["nodes"]!;
                var joints = new Newtonsoft.Json.Linq.JArray();
                for (int i = 0; i < 128; i++)
                {
                    joints.Add(nodes.Count);
                    nodes.Add(new Newtonsoft.Json.Linq.JObject { ["name"] = "J" + i });
                }

                json["skins"] = new Newtonsoft.Json.Linq.JArray(new Newtonsoft.Json.Linq.JObject { ["joints"] = joints });
                nodes[0]!["skin"] = 0;
                break;
        }

        File.WriteAllText(gltf, json.ToString());
        return gltf;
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
