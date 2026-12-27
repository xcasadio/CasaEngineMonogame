using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>An import never rewrites a <c>.texture</c> that is there (ADR-0532).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ImportKeepsTexturesTests : IDisposable
{
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngineKeptTextures", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _project;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly FileOperationService _service = new();
    private readonly List<string> _errors = new();

    public ImportKeepsTexturesTests()
    {
        _source = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
        _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        File.WriteAllBytes(Path.Combine(_source, "wood.png"), Convert.FromBase64String(Png));
        _service.SetRoot(FileSystemScanner.ScanDirectory(_project));
        _service.ErrorOccurred += _errors.Add;
    }

    public void Dispose()
    {
        _service.Dispose();
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        foreach (string file in Directory.GetFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, true);
    }

    public enum Existing
    {
        // The image is gone from the disk, its entry and that of the .texture are in the catalogue.
        ImageMissing,
        // The image is there with its entry, the .texture that samples it has none.
        TextureNotCataloged,
        // Neither file has an entry.
        NothingCataloged,
    }

    public static IEnumerable<object[]> Cases()
        => from existing in Enum.GetValues<Existing>()
           from isModel in new[] { false, true }
           from isRefused in new[] { false, true }
           select new object[] { existing, isModel, isRefused };

    [Theory]
    [MemberData(nameof(Cases))]
    public void TheTextureOfTheAuthor_StaysByteForByte(Existing existing, bool isModel, bool isRefused)
    {
        var (textureId, texture) = Arrange(existing);
        string source = isModel ? WriteModel() : WriteMap(isRefused);
        using FileStream? held = isModel && isRefused ? HoldTheModel() : null;
        var before = Entries();

        bool imported = _service.TryImportOperation(new[] { source }, _project, out var operation);

        Assert.Equal(!isRefused, imported);
        Assert.Equal(texture, File.ReadAllBytes(Full("wood.texture")));
        if (isRefused)
        {
            Assert.Equal(before, Entries());
            return;
        }

        var after = Entries();
        if (existing != Existing.NothingCataloged)
        {
            Assert.Equal(textureId, AssetCatalog.GetByFileName("wood.texture")!.Id);
        }

        var history = new EditorHistoryStack();
        history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Import", _service, operation, () => { }, () => { }));
        history.Undo();

        Assert.Equal(before, Entries());
        Assert.Equal(texture, File.ReadAllBytes(Full("wood.texture")));

        history.Redo();

        Assert.Equal(after, Entries());
        Assert.Equal(texture, File.ReadAllBytes(Full("wood.texture")));
    }

    [Theory]
    [InlineData("not json", false)]
    [InlineData(null, true)]
    public void ATextureThatCannotBeUsed_IsLeft_AndAnotherNameIsTaken(string? content, bool isIdTaken)
    {
        var image = Add("wood.png");
        File.WriteAllBytes(Full("wood.png"), Convert.FromBase64String(Png));
        var other = isIdTaken ? Add("other.txt") : null;
        content ??= Texture(other!.Id, image.Id);
        File.WriteAllText(Full("wood.texture"), content);

        Assert.True(_service.TryImportOperation(new[] { WriteMap(false) }, _project, out _), string.Join("|", _errors));

        Assert.Equal(content, File.ReadAllText(Full("wood.texture")));
        Assert.Null(AssetCatalog.GetByFileName("wood.texture"));
        Assert.Equal(image.Id.ToString(), (string)JObject.Parse(File.ReadAllText(Full("wood_2.texture")))["texture_asset_id"]!);
    }

    [Fact]
    public void AReadOnlyTexture_IsUsedAsItIs()
    {
        var (textureId, texture) = Arrange(Existing.TextureNotCataloged);
        File.SetAttributes(Full("wood.texture"), FileAttributes.ReadOnly);

        Assert.True(_service.TryImportOperation(new[] { WriteMap(false) }, _project, out _), string.Join("|", _errors));

        Assert.Equal(texture, File.ReadAllBytes(Full("wood.texture")));
        Assert.Equal(textureId, AssetCatalog.GetByFileName("wood.texture")!.Id);
        Assert.False(File.Exists(Full("wood_2.texture")));
    }

    [Fact]
    public void ALockedTexture_RefusesTheFileAndNamesIt()
    {
        var (_, texture) = Arrange(Existing.TextureNotCataloged);
        using (new FileStream(Full("wood.texture"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.False(_service.TryImportOperation(new[] { WriteMap(false) }, _project, out _));
        }

        Assert.Contains("wood.texture", Assert.Single(_errors));
        Assert.Equal(texture, File.ReadAllBytes(Full("wood.texture")));
    }

    [Fact]
    public void ALockedTextureOfAnotherImage_DoesNotStopTheImport()
    {
        var image = Add("stone.png");
        File.WriteAllBytes(Full("stone.png"), Convert.FromBase64String(Png).Append((byte)0).ToArray());
        File.WriteAllText(Full("stone.texture"), Texture(Add("stone.texture").Id, image.Id));
        using var held = new FileStream(Full("stone.texture"), FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.True(_service.TryImportOperation(new[] { WriteMap(false) }, _project, out _), string.Join("|", _errors));

        Assert.True(File.Exists(Full("wood.texture")));
    }

    [Fact]
    public void ANeighbourTextureWhoseImageIdIsNotAText_DoesNotStopTheImport()
    {
        var other = Add("stone.texture");
        File.WriteAllText(Full("stone.texture"), $"{{ \"id\": \"{other.Id}\", \"texture_asset_id\": {{ \"by\": \"hand\" }} }}");

        Assert.True(_service.TryImportOperation(new[] { WriteMap(false) }, _project, out _), string.Join("|", _errors));

        Assert.True(File.Exists(Full("wood.texture")));
    }

    [Fact]
    public void OfTwoTexturesOfAnImage_NeitherIsRewritten()
    {
        var (_, own) = Arrange(Existing.TextureNotCataloged);
        var second = Add("wood_bis.texture");
        File.WriteAllText(Full("wood_bis.texture"), Texture(second.Id, AssetCatalog.GetByFileName("wood.png")!.Id));
        byte[] other = File.ReadAllBytes(Full("wood_bis.texture"));

        Assert.True(_service.TryImportOperation(new[] { WriteMap(false) }, _project, out _), string.Join("|", _errors));

        Assert.Equal(own, File.ReadAllBytes(Full("wood.texture")));
        Assert.Equal(other, File.ReadAllBytes(Full("wood_bis.texture")));
        Assert.False(File.Exists(Full("wood_2.texture")));
    }

    // The .texture of the author: a sampler and a layout of their own.
    private (Guid Id, byte[] Content) Arrange(Existing existing)
    {
        Guid imageId = existing == Existing.NothingCataloged ? Guid.NewGuid() : Add("wood.png").Id;
        if (existing != Existing.ImageMissing)
        {
            File.WriteAllBytes(Full("wood.png"), Convert.FromBase64String(Png));
        }

        Guid textureId = existing == Existing.ImageMissing ? Add("wood.texture").Id : Guid.NewGuid();
        File.WriteAllText(Full("wood.texture"), Texture(textureId, imageId));
        EditorAssetCatalogService.Save();
        return (textureId, File.ReadAllBytes(Full("wood.texture")));
    }

    private static string Texture(Guid id, Guid imageId)
        => $"{{ \"id\": \"{id}\", \"name\": \"mine\",\n  \"texture_asset_id\": \"{imageId}\",\n  \"sampler_state\": {{ \"mine\": true }} }}\n";

    private static AssetInfo Add(string fileName)
    {
        var entry = new AssetInfo(Guid.NewGuid()) { Name = fileName, FileName = fileName, AssetType = AssetInfo.InferAssetType(fileName) };
        EditorAssetCatalogService.Add(entry);
        return entry;
    }

    private static List<string> Entries()
        => AssetCatalog.AssetInfos.Select(entry => $"{entry.Id} {entry.FileName}").Order().ToList();

    private string Full(string name) => Path.Combine(_project, name);

    // The model import reads this file once its images are written, and fails there.
    private FileStream HoldTheModel()
    {
        File.WriteAllText(Full("hero.staticModel"), "held");
        return new FileStream(Full("hero.staticModel"), FileMode.Open, FileAccess.Read, FileShare.None);
    }

    // The refused map has a second image that is missing: the first one is imported when it fails.
    private string WriteMap(bool isRefused)
    {
        string[] images = isRefused ? ["wood.png", "missing.png"] : ["wood.png"];
        return WriteSource("level.tmx",
            "<map version=\"1.10\" orientation=\"orthogonal\" width=\"1\" height=\"1\" tilewidth=\"16\" tileheight=\"16\" infinite=\"0\">"
            + string.Concat(images.Select((image, i) =>
                $"<tileset firstgid=\"{i + 1}\" name=\"set{i}\" tilewidth=\"16\" tileheight=\"16\" tilecount=\"1\" columns=\"1\">"
                + $"<image source=\"{image}\" width=\"16\" height=\"16\"/></tileset>"))
            + "<layer id=\"1\" name=\"Ground\" width=\"1\" height=\"1\"><data encoding=\"csv\">1</data></layer></map>");
    }

    private string WriteSource(string name, string content)
    {
        string path = Path.Combine(_source, name);
        File.WriteAllText(path, content);
        return path;
    }

    // A textured triangle in glTF, whose image is a file beside it.
    private string WriteModel()
    {
        var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            foreach (float value in new[] { 0f, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1 })
            {
                writer.Write(value);
            }
        }

        var root = JObject.Parse("""
            {
              "asset": { "version": "2.0" },
              "scene": 0,
              "scenes": [ { "nodes": [ 0 ] } ],
              "nodes": [ { "name": "N", "mesh": 0 } ],
              "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0, "TEXCOORD_0": 1 }, "material": 0 } ] } ],
              "materials": [ { "name": "mat", "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } } } ],
              "textures": [ { "source": 0 } ],
              "images": [ { "uri": "wood.png" } ],
              "accessors": [
                { "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3", "min": [ 0, 0, 0 ], "max": [ 1, 1, 0 ] },
                { "bufferView": 1, "componentType": 5126, "count": 3, "type": "VEC2" }
              ],
              "bufferViews": [ { "buffer": 0, "byteOffset": 0, "byteLength": 36 }, { "buffer": 0, "byteOffset": 36, "byteLength": 24 } ]
            }
            """);
        root["buffers"] = new JArray(new JObject
        {
            ["byteLength"] = buffer.Length,
            ["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(buffer.ToArray()),
        });
        return WriteSource("hero.gltf", root.ToString());
    }
}
