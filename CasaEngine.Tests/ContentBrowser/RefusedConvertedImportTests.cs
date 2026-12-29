using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>
/// A source from which no model is made leaves nothing in the project and says why: a converted one (.dae, .fbx) the reader refuses,
/// and any one the static converter makes no model of.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class RefusedConvertedImportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngineRefusedConverted", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _project;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly FileOperationService _service = new();
    private readonly List<string> _errors = new();

    public RefusedConvertedImportTests()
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

    // More joints than a skinned model holds: the conversion succeeds and the reader refuses its result.
    [Theory]
    [InlineData("hero.dae")]
    [InlineData("hero.fbx")]
    public void Import_OfAConvertedSourceTheReaderRefuses_LeavesNothingAndShowsWhy(string fileName)
    {
        string source = WriteRig(fileName, joints: 129);
        byte[] before = File.ReadAllBytes(source);

        Assert.False(_service.TryImportOperation(new[] { source }, _project, out _));

        AssertNothingImported();
        string error = Assert.Single(_errors);
        Assert.StartsWith($"'{fileName}' is not imported: ", error);
        Assert.Contains("a skinned model holds at most 127", error);
        Assert.DoesNotContain(".glb", error);
        Assert.Equal(before, File.ReadAllBytes(source));
    }

    [Fact]
    public void Import_OfAConvertedSourceTheReaderRefuses_KeepsTheFilesTheProjectAlreadyHas()
    {
        string own = Path.Combine(_project, "hero.glb");
        File.WriteAllText(own, "the author's file");
        _service.SetRoot(FileSystemScanner.ScanDirectory(_project));

        _service.TryImportOperation(new[] { WriteRig("hero.dae", joints: 129) }, _project, out _);

        Assert.Equal("the author's file", File.ReadAllText(own));
        Assert.Equal(new[] { own }, Directory.GetFiles(_project).Where(path => !path.EndsWith("AssetInfos.json", StringComparison.OrdinalIgnoreCase)));
    }

    // A sheared node, as in the .gltf below. An .fbx export of the same scene drops the shear, so only the .dae is tried.
    [Fact]
    public void Import_OfAConvertedSourceTheStaticConverterMakesNoModelOf_LeavesNothingAndShowsWhy()
    {
        string source = WriteSource("hero.dae", "1 1 0 0 0 1 0 0 0 0 1 0 0 0 0 1");

        Assert.False(_service.TryImportOperation(new[] { source }, _project, out _));

        AssertNothingImported();
        string error = Assert.Single(_errors);
        Assert.StartsWith("'hero.dae' is not imported: ", error);
        Assert.DoesNotContain(".glb", error);
    }

    [Fact]
    public void Import_OfAGltfTheStaticConverterMakesNoModelOf_LeavesNothingAndShowsWhy()
    {
        string gltf = Path.Combine(_source, "hero.gltf");
        float[] positions = { 0, 0, 0, 1, 0, 0, 0, 1, 0 };
        var bytes = new byte[positions.Length * sizeof(float)];
        Buffer.BlockCopy(positions, 0, bytes, 0, bytes.Length);
        File.WriteAllText(gltf, "{\"asset\":{\"version\":\"2.0\"},\"scene\":0,\"scenes\":[{\"nodes\":[0]}],"
            + "\"nodes\":[{\"name\":\"Skewed\",\"mesh\":0,\"matrix\":[1,0,0,0,1,1,0,0,0,0,1,0,0,0,0,1]}],"
            + "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}],"
            + "\"buffers\":[{\"uri\":\"data:application/octet-stream;base64," + Convert.ToBase64String(bytes) + "\",\"byteLength\":36}],"
            + "\"bufferViews\":[{\"buffer\":0,\"byteLength\":36}],"
            + "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\",\"min\":[0,0,0],\"max\":[1,1,0]}]}");

        Assert.False(_service.TryImportOperation(new[] { gltf }, _project, out _));

        AssertNothingImported();
        string error = Assert.Single(_errors);
        Assert.StartsWith("'hero.gltf' is not imported: ", error);
        Assert.Contains("'Skewed'", error);
    }

    [Theory]
    [InlineData("hero.dae")]
    [InlineData("hero.fbx")]
    public void Import_OfAConvertedSourceThatReads_IsStillImported(string fileName)
    {
        string source = WriteSource(fileName, "1 0 0 0 0 1 0 0 0 0 1 0 0 0 0 1");

        Assert.True(_service.TryImportOperation(new[] { source }, _project, out _), string.Join("|", _errors));

        Assert.Empty(_errors);
        Assert.True(File.Exists(Path.Combine(_project, "hero.staticModel")));
    }

    private void AssertNothingImported()
    {
        Assert.Empty(Directory.GetFiles(_project, "*", SearchOption.AllDirectories)
            .Where(path => !path.Contains(".editor-trash") && !path.EndsWith("AssetInfos.json", StringComparison.OrdinalIgnoreCase)));
        Assert.Empty(AssetCatalog.AssetInfos);
    }

    // A textured triangle in COLLADA.
    private string WriteSource(string fileName, string matrix)
    {
        const string image = "skin.png";
        File.WriteAllBytes(Path.Combine(_source, image), Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII="));
        string dae = Path.Combine(_source, Path.ChangeExtension(fileName, ".dae"));
        File.WriteAllText(dae, $"""
            <?xml version="1.0" encoding="utf-8"?>
            <COLLADA xmlns="http://www.collada.org/2005/11/COLLADASchema" version="1.4.1">
             <asset><up_axis>Y_UP</up_axis></asset>
             <library_images><image id="img" name="img"><init_from>{image}</init_from></image></library_images>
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
             <library_visual_scenes><visual_scene id="scene"><node id="n" name="N"><matrix>{matrix}</matrix>
              <instance_geometry url="#geo"><bind_material><technique_common><instance_material symbol="mat" target="#mat"/></technique_common></bind_material></instance_geometry>
             </node></visual_scene></library_visual_scenes>
             <scene><instance_visual_scene url="#scene"/></scene>
            </COLLADA>
            """);
        return AsRequested(dae, fileName);
    }

    // A strip of triangles in COLLADA, skinned so that each vertex follows its own joint.
    private string WriteRig(string fileName, int joints)
    {
        var numbers = Enumerable.Range(0, joints).ToList();
        string positions = string.Join(" ", numbers.Select(i => $"{i / 2} {i % 2} 0"));
        string triangles = string.Join(" ", Enumerable.Range(0, joints / 3).Select(i => $"{3 * i} {(3 * i) + 1} {(3 * i) + 2}"));
        string names = string.Join(" ", numbers.Select(i => $"J{i}"));
        string bindMatrices = string.Join(" ", numbers.Select(_ => "1 0 0 0 0 1 0 0 0 0 1 0 0 0 0 1"));
        string counts = string.Join(" ", numbers.Select(_ => "1"));
        string weights = string.Join(" ", numbers.Select(i => $"{i} 0"));
        string nodes = string.Concat(numbers.Select(i => $"<node id=\"J{i}\" sid=\"J{i}\" name=\"J{i}\" type=\"JOINT\"/>"));
        string dae = Path.Combine(_source, Path.ChangeExtension(fileName, ".dae"));
        File.WriteAllText(dae, $"""
            <?xml version="1.0" encoding="utf-8"?>
            <COLLADA xmlns="http://www.collada.org/2005/11/COLLADASchema" version="1.4.1">
             <asset><up_axis>Y_UP</up_axis></asset>
             <library_geometries><geometry id="geo" name="geo"><mesh>
              <source id="pos"><float_array id="pos-a" count="{joints * 3}">{positions}</float_array>
               <technique_common><accessor source="#pos-a" count="{joints}" stride="3"><param name="X" type="float"/><param name="Y" type="float"/><param name="Z" type="float"/></accessor></technique_common></source>
              <vertices id="vtx"><input semantic="POSITION" source="#pos"/></vertices>
              <triangles count="{joints / 3}"><input semantic="VERTEX" source="#vtx" offset="0"/><p>{triangles}</p></triangles>
             </mesh></geometry></library_geometries>
             <library_controllers><controller id="skin"><skin source="#geo">
              <source id="names"><Name_array id="names-a" count="{joints}">{names}</Name_array>
               <technique_common><accessor source="#names-a" count="{joints}"><param name="JOINT" type="name"/></accessor></technique_common></source>
              <source id="binds"><float_array id="binds-a" count="{joints * 16}">{bindMatrices}</float_array>
               <technique_common><accessor source="#binds-a" count="{joints}" stride="16"><param name="TRANSFORM" type="float4x4"/></accessor></technique_common></source>
              <source id="w"><float_array id="w-a" count="1">1</float_array>
               <technique_common><accessor source="#w-a" count="1"><param name="WEIGHT" type="float"/></accessor></technique_common></source>
              <joints><input semantic="JOINT" source="#names"/><input semantic="INV_BIND_MATRIX" source="#binds"/></joints>
              <vertex_weights count="{joints}"><input semantic="JOINT" source="#names" offset="0"/><input semantic="WEIGHT" source="#w" offset="1"/><vcount>{counts}</vcount><v>{weights}</v></vertex_weights>
             </skin></controller></library_controllers>
             <library_visual_scenes><visual_scene id="scene">
              <node id="root" name="root">{nodes}</node>
              <node id="n" name="N"><instance_controller url="#skin"><skeleton>#root</skeleton></instance_controller></node>
             </visual_scene></library_visual_scenes>
             <scene><instance_visual_scene url="#scene"/></scene>
            </COLLADA>
            """);
        return AsRequested(dae, fileName);
    }

    // The .fbx is the scene of the .dae, written by Assimp.
    private string AsRequested(string dae, string fileName)
    {
        if (!fileName.EndsWith(".fbx", StringComparison.Ordinal))
        {
            return dae;
        }

        string fbx = Path.Combine(_source, fileName);
        using var context = new Assimp.AssimpContext();
        Assert.True(context.ExportFile(context.ImportFile(dae), fbx, "fbx"), "Assimp could not write the FBX source.");
        File.Delete(dae);
        return fbx;
    }
}
