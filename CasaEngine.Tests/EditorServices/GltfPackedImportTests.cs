using CasaEngine.EditorServices;
using CasaEngine.Engine;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>A <c>.gltf</c> that cites other files gives a rigged model whose geometry is one self-contained <c>.glb</c> (ADR-0517).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GltfPackedImportTests : IDisposable
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");

    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEnginePackedImport", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _project;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;

    public GltfPackedImportTests()
    {
        _source = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
        _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
    }

    public void Dispose()
    {
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_root, true);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ImportFile_RigWithCitedFiles_LoadsFromTheProjectAloneWithItsSkeletonClipAndTexture(bool externalBuffer, bool externalImage)
    {
        string gltf = WriteRig(externalBuffer, externalImage);
        var sourceFiles = Directory.GetFiles(_source).ToDictionary(path => path, File.ReadAllBytes);

        Import(gltf);

        foreach (var file in sourceFiles)
        {
            Assert.Equal(file.Value, File.ReadAllBytes(file.Key));
        }

        Directory.Delete(_source, true);
        string geometry = GeometryPath("hero.model");
        Assert.Equal("hero.glb", Path.GetFileName(geometry));
        AssertRigLoads(geometry);
    }

    [Fact]
    public void ImportFile_RigWithCitedFiles_NeverWritesOverAnotherGlbOfTheSameName()
    {
        string own = Path.Combine(_project, "hero.glb");
        File.WriteAllText(own, "the author's file");

        Import(WriteRig(externalBuffer: true, externalImage: true));

        Assert.Equal("the author's file", File.ReadAllText(own));
        string geometry = GeometryPath("hero.model");
        Assert.Equal("hero_2.glb", Path.GetFileName(geometry));
        AssertRigLoads(geometry);
    }

    [Fact]
    public void ImportFile_RigWithEverythingInTheGltf_KeepsTheGltfAsItsGeometry()
    {
        Import(WriteRig(externalBuffer: false, externalImage: false));

        Assert.False(File.Exists(Path.Combine(_project, "hero.glb")));
        string geometry = GeometryPath("hero.model");
        Assert.Equal("hero.gltf", Path.GetFileName(geometry));
        AssertRigLoads(geometry);
    }

    // A static model holds its geometry and copies its images: it has no use for the .gltf, so none is packed.
    [Fact]
    public void ImportFile_StaticModelWithCitedFiles_HasItsGeometryAndImageInTheProject()
    {
        Import(WriteRig(externalBuffer: true, externalImage: true, rigged: false));
        Directory.Delete(_source, true);

        Assert.False(File.Exists(Path.Combine(_project, "hero.glb")));
        var model = new StaticModel();
        model.Load(JObject.Parse(File.ReadAllText(Path.Combine(_project, "hero" + Constants.FileNameExtensions.StaticModel))));
        Assert.Equal(3, Assert.Single(model.Meshes).GetVertices().Count);
        Assert.Contains(Directory.GetFiles(_project), path => File.ReadAllBytes(path).AsSpan().SequenceEqual(Png));
    }

    private void Import(string source)
    {
        string copy = Path.Combine(_project, Path.GetFileName(source));
        File.Copy(source, copy);
        Assert.True(EditorAssetImportService.ImportFile(source, copy));
    }

    private string GeometryPath(string modelName)
    {
        var document = JObject.Parse(File.ReadAllText(Path.Combine(_project, modelName)));
        var id = Guid.Parse((string)document.SelectToken("$..geometry_asset_id")!);
        return Path.Combine(_project, AssetCatalog.AssetInfos.Single(info => info.Id == id).FileName);
    }

    private static void AssertRigLoads(string geometry)
    {
        var model = new GltfRiggedModelReader(null, null).LoadAsset(geometry);
        Assert.NotNull(model);
        Assert.True(model.NumberOfBonesInUse > 1);
        // The duration comes from the extras of the animation.
        Assert.Equal(2f, Assert.Single(model.AnimationClips).DurationSeconds);
        var image = Assert.Single(model.Meshes).ImportedMaterial.BaseColorTexture.Image;
        Assert.Equal(Png, image.CopyContent());
    }

    // A triangle bound to one joint that moves, with a base colour image.
    private string WriteRig(bool externalBuffer, bool externalImage, bool rigged = true)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            foreach (float value in new float[] { 0, 0, 0, 1, 0, 0, 0, 1, 0, /* times */ 0, 1, /* translations */ 0, 0, 0, 1, 0, 0 })
            {
                writer.Write(value);
            }

            for (int vertex = 0; vertex < 3; vertex++)
            {
                writer.Write(1f);
                writer.Write(0f);
                writer.Write(0f);
                writer.Write(0f);
            }

            writer.Write(new byte[12]);
        }

        byte[] bytes = stream.ToArray();
        string bufferUri = "data:application/octet-stream;base64," + Convert.ToBase64String(bytes);
        if (externalBuffer)
        {
            bufferUri = "hero%20data.bin";
            File.WriteAllBytes(Path.Combine(_source, "hero data.bin"), bytes);
        }

        string imageUri = "data:image/png;base64," + Convert.ToBase64String(Png);
        if (externalImage)
        {
            imageUri = "skin.png";
            File.WriteAllBytes(Path.Combine(_source, imageUri), Png);
        }

        var json = JObject.Parse("""
            {"asset":{"version":"2.0"},"scene":0,"scenes":[{"nodes":[0,1]}],
             "nodes":[{"name":"Body","mesh":0,"skin":0},{"name":"Joint"}],"skins":[{"joints":[1]}],
             "meshes":[{"primitives":[{"attributes":{"POSITION":0,"WEIGHTS_0":3,"JOINTS_0":4},"material":0}]}],
             "animations":[{"name":"Move","extras":{"duration_seconds":2},"samplers":[{"input":1,"output":2}],
               "channels":[{"sampler":0,"target":{"node":1,"path":"translation"}}]}],
             "materials":[{"pbrMetallicRoughness":{"baseColorTexture":{"index":0}}}],"textures":[{"source":0}],
             "bufferViews":[{"buffer":0,"byteOffset":0,"byteLength":36},{"buffer":0,"byteOffset":36,"byteLength":8},
               {"buffer":0,"byteOffset":44,"byteLength":24},{"buffer":0,"byteOffset":68,"byteLength":48},
               {"buffer":0,"byteOffset":116,"byteLength":12}],
             "accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3","min":[0,0,0],"max":[1,1,0]},
               {"bufferView":1,"componentType":5126,"count":2,"type":"SCALAR","min":[0],"max":[1]},
               {"bufferView":2,"componentType":5126,"count":2,"type":"VEC3"},
               {"bufferView":3,"componentType":5126,"count":3,"type":"VEC4"},
               {"bufferView":4,"componentType":5121,"count":3,"type":"VEC4"}]}
            """);
        json["buffers"] = new JArray(new JObject { ["uri"] = bufferUri, ["byteLength"] = bytes.Length });
        json["images"] = new JArray(new JObject { ["uri"] = imageUri });
        if (!rigged)
        {
            json.Remove("animations");
            json.Remove("skins");
            ((JObject)json["nodes"]![0]!).Remove("skin");
            ((JArray)json["nodes"]!).RemoveAt(1);
            json["scenes"]![0]!["nodes"] = new JArray(0);
        }

        string path = Path.Combine(_source, "hero.gltf");
        File.WriteAllText(path, json.ToString());
        return path;
    }
}
