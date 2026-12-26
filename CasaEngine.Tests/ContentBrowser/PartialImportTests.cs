using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>
/// An import of several files keeps those that can be imported: a file that fails leaves nothing, is named with its reason, and
/// takes nothing another file uses.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PartialImportTests : IDisposable
{
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEnginePartialImport", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _project;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly FileOperationService _service = new();
    private readonly List<string> _errors = new();

    public PartialImportTests()
    {
        _source = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
        _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        EditorAssetCatalogService.Save();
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
    [InlineData(true)]
    [InlineData(false)]
    public void AFileThatCannotBeRead_IsRefusedAlone_AndTheOthersAreImported(bool brokenFirst)
    {
        string model = WriteModel("hero.dae");
        string broken = WriteSource("broken.fbx", "this is not an FBX file");
        string note = WriteSource("note.txt", "kept");

        Assert.True(_service.TryImportOperation(
            brokenFirst ? new[] { broken, model, note } : new[] { model, note, broken }, _project, out var operation));

        Assert.True(File.Exists(Path.Combine(_project, "hero.staticModel")));
        Assert.Equal("kept", File.ReadAllText(Path.Combine(_project, "note.txt")));
        Assert.Empty(Directory.GetFiles(_project, "broken*", SearchOption.AllDirectories)
            .Where(path => !path.Contains(".editor-trash")));
        Assert.DoesNotContain(AssetCatalog.AssetInfos, entry => entry.FileName.Contains("broken"));
        Assert.Contains(AssetCatalog.GetByFileName("hero.dae").Id.ToString(), ReadSourceRecords());
        Assert.Single((JArray)JObject.Parse(ReadSourceRecords())["sources"]!);

        string error = Assert.Single(_errors);
        Assert.Contains("'broken.fbx' is not imported: ", error);
        Assert.Contains("Imported: hero.dae, note.txt\n", error);
        Assert.Contains("Refused: broken.fbx", error);

        Dictionary<string, string> imported = Files();
        List<string> entries = Entries();
        var history = new EditorHistoryStack();
        history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Import", _service, operation, () => { }, () => { }));

        history.Undo();

        Assert.Equal(new[] { "AssetInfos.json" }, Files().Keys.Where(name => !name.StartsWith("ImportSources")));
        Assert.Empty(AssetCatalog.AssetInfos);

        history.Redo();

        Assert.Equal(imported.Keys.Order(), Files().Keys.Order());
        Assert.Equal(entries, Entries());
    }

    [Fact]
    public void WhenEveryFileIsRefused_NothingIsImported_AndThereIsNoHistoryEntry()
    {
        string first = WriteSource("first.fbx", "not an FBX file");
        string second = WriteSource("second.fbx", "not an FBX file either");

        Assert.False(_service.TryImportOperation(new[] { first, second }, _project, out var operation));

        Assert.Null(operation);
        Assert.Equal(new[] { "AssetInfos.json" }, Files().Keys);
        Assert.Empty(AssetCatalog.AssetInfos);
        string error = Assert.Single(_errors);
        Assert.Contains("'first.fbx' is not imported: ", error);
        Assert.Contains("'second.fbx' is not imported: ", error);
        Assert.Contains("Imported: none", error);
        Assert.Contains("Refused: first.fbx, second.fbx", error);
    }

    // The failing map has already written a tileset, on the image the other map uses too, when its second image is missing.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMapThatFailsHalfway_LeavesNothing_AndKeepsTheImageTheOtherMapUses(bool brokenFirst)
    {
        WriteSourceBytes("tiles.png", Convert.FromBase64String(Png));
        string good = WriteSource("good.tmx", Map(("wood", "tiles.png")));
        string bad = WriteSource("bad.tmx", Map(("wood", "tiles.png"), ("stone", "missing.png")));

        Assert.True(_service.TryImportOperation(
            brokenFirst ? new[] { bad, good } : new[] { good, bad }, _project, out var operation), string.Join("|", _errors));

        Assert.True(File.Exists(Path.Combine(_project, "tiles.png")));
        Assert.True(File.Exists(Path.Combine(_project, "tiles.texture")));
        Assert.True(File.Exists(Path.Combine(_project, "good.tileMap")));
        Assert.Empty(Directory.GetFiles(_project, "bad*", SearchOption.AllDirectories)
            .Where(path => !path.Contains(".editor-trash")));
        Assert.All(AssetCatalog.AssetInfos, entry => Assert.True(File.Exists(Path.Combine(_project, entry.FileName)), entry.FileName));
        Assert.DoesNotContain(AssetCatalog.AssetInfos, entry => entry.FileName.StartsWith("bad"));
        string error = Assert.Single(_errors);
        Assert.Contains("'bad.tmx' is not imported: ", error);
        Assert.Contains("missing.png", error);

        var history = new EditorHistoryStack();
        history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Import", _service, operation, () => { }, () => { }));
        history.Undo();

        Assert.Equal(new[] { "AssetInfos.json" }, Files().Keys);
        Assert.Empty(AssetCatalog.AssetInfos);
    }

    private Dictionary<string, string> Files()
        => Directory.GetFiles(_project, "*", SearchOption.AllDirectories)
            .Where(path => !path.Contains(".editor-trash") && !path.Contains(".casaeditor"))
            .ToDictionary(path => Path.GetRelativePath(_project, path), path => Convert.ToBase64String(File.ReadAllBytes(path)));

    private static List<string> Entries()
        => AssetCatalog.AssetInfos.Select(entry => $"{entry.Id} {entry.FileName}").Order().ToList();

    private string ReadSourceRecords()
    {
        string path = ImportSourceStore.GetPath(_project);
        return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
    }

    private string WriteSource(string name, string content)
    {
        string path = Path.Combine(_source, name);
        File.WriteAllText(path, content);
        return path;
    }

    private void WriteSourceBytes(string name, byte[] content) => File.WriteAllBytes(Path.Combine(_source, name), content);

    private static string Map(params (string Name, string Image)[] tilesets)
        => "<map version=\"1.10\" orientation=\"orthogonal\" width=\"1\" height=\"1\" tilewidth=\"16\" tileheight=\"16\" infinite=\"0\">"
           + string.Concat(tilesets.Select((tileset, i) =>
               $"<tileset firstgid=\"{i + 1}\" name=\"{tileset.Name}\" tilewidth=\"16\" tileheight=\"16\" tilecount=\"1\" columns=\"1\">"
               + $"<image source=\"{tileset.Image}\" width=\"16\" height=\"16\"/></tileset>"))
           + "<layer id=\"1\" name=\"Ground\" width=\"1\" height=\"1\"><data encoding=\"csv\">1</data></layer></map>";

    // A textured triangle in COLLADA.
    private string WriteModel(string name)
    {
        WriteSourceBytes("skin.png", Convert.FromBase64String(Png));
        return WriteSource(name, """
            <?xml version="1.0" encoding="utf-8"?>
            <COLLADA xmlns="http://www.collada.org/2005/11/COLLADASchema" version="1.4.1">
             <asset><up_axis>Y_UP</up_axis></asset>
             <library_images><image id="img" name="img"><init_from>skin.png</init_from></image></library_images>
             <library_effects><effect id="fx"><profile_COMMON>
              <newparam sid="surface"><surface type="2D"><init_from>img</init_from></surface></newparam>
              <newparam sid="sampler"><sampler2D><source>surface</source></sampler2D></newparam>
              <technique sid="common"><lambert><diffuse><texture texture="sampler" texcoord="UV"/></diffuse></lambert></technique>
             </profile_COMMON></effect></library_effects>
             <library_materials><material id="mat" name="mat"><instance_effect url="#fx"/></material></library_materials>
             <library_geometries><geometry id="geo" name="geo"><mesh>
              <source id="pos"><float_array id="pos-a" count="9">0 0 0 1 0 0 0 1 0</float_array>
               <technique_common><accessor source="#pos-a" count="3" stride="3"><param name="X" type="float"/><param name="Y" type="float"/><param name="Z" type="float"/></accessor></technique_common></source>
              <source id="uv"><float_array id="uv-a" count="6">0 0 1 0 0 1</float_array>
               <technique_common><accessor source="#uv-a" count="3" stride="2"><param name="S" type="float"/><param name="T" type="float"/></accessor></technique_common></source>
              <vertices id="vtx"><input semantic="POSITION" source="#pos"/></vertices>
              <triangles count="1" material="mat"><input semantic="VERTEX" source="#vtx" offset="0"/><input semantic="TEXCOORD" source="#uv" offset="1" set="0"/><p>0 0 1 1 2 2</p></triangles>
             </mesh></geometry></library_geometries>
             <library_visual_scenes><visual_scene id="scene"><node id="n" name="N">
              <instance_geometry url="#geo"><bind_material><technique_common><instance_material symbol="mat" target="#mat"/></technique_common></bind_material></instance_geometry>
             </node></visual_scene></library_visual_scenes>
             <scene><instance_visual_scene url="#scene"/></scene>
            </COLLADA>
            """);
    }
}
