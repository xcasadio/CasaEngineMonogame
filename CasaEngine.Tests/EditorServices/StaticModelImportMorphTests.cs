using CasaEngine.EditorServices;
using CasaEngine.Engine;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.Graphics;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// The import of a glTF with morph targets (ADR-0410): a static model with its targets and clips when only weights are animated,
/// the assets of a rig, as before, when nodes are.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class StaticModelImportMorphTests : IDisposable
{
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-import-morph-" + Guid.NewGuid().ToString("N"));

    public StaticModelImportMorphTests()
    {
        Directory.CreateDirectory(_directory);
        EngineEnvironment.ProjectPath = _directory;
        EditorAssetCatalogService.Clear();
    }

    public void Dispose()
    {
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    private string[] Import(MorphGltfBuilder gltf)
    {
        string path = gltf.Write(_directory, "shape");
        Assert.True(EditorAssetImportService.ImportFile(path, path));
        return Directory.GetFiles(_directory).Select(Path.GetExtension).Distinct().Order(StringComparer.Ordinal).ToArray()!;
    }

    private StaticModel LoadModel()
    {
        var model = new StaticModel();
        model.Load(JObject.Parse(File.ReadAllText(Path.Combine(_directory, "shape" + Constants.FileNameExtensions.StaticModel))));
        return model;
    }

    [Fact]
    public void AFileThatOnlyAnimatesWeights_IsAStaticModel_WithItsShapesAndItsClip()
    {
        string[] extensions = Import(MorphGltfBuilder.ShapeSequence(100));

        Assert.Contains(Constants.FileNameExtensions.StaticModel, extensions);
        Assert.DoesNotContain(Constants.FileNameExtensions.SkeletonAnimation, extensions);
        Assert.DoesNotContain(Constants.FileNameExtensions.Skeleton, extensions);
        StaticModel model = LoadModel();
        Assert.Equal(100, Assert.Single(model.Meshes).MorphTargets.Count);
        StaticMorphClip clip = Assert.Single(model.MorphClips);
        Assert.Equal("shapes", clip.Name);
        StaticMorphChannel channel = Assert.Single(clip.Channels);
        Assert.Equal(new[] { "Square" }, channel.Nodes);
        Assert.All(channel.Keys, key => Assert.Single(key.Weights.Targets));
    }

    [Fact]
    public void EveryPrimitiveOfANode_FollowsItsChannel_AndClipsHaveNamesOfTheirOwn()
    {
        var gltf = new MorphGltfBuilder { Scene = "[ 0, 1 ]" };
        int positions = gltf.Floats("VEC3", 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f);
        int move = gltf.Floats("VEC3", 1f, 0f, 0f, 1f, 0f, 0f, 1f, 0f, 0f);
        int times = gltf.Floats("SCALAR", 0f, 1f);
        int weights = gltf.Floats("SCALAR", -1f, 1.5f);
        string primitive = $$"""{ "attributes": { "POSITION": {{positions}} }, "targets": [ { "POSITION": {{move}} } ] }""";
        string Animation(string name, int node) => $$"""{ {{name}}"channels": [ { "sampler": 0, "target": { "node": {{node}}, "path": "weights" } } ], "samplers": [ { "input": {{times}}, "output": {{weights}}, "interpolation": "STEP" } ] }""";
        gltf.Body = $$"""
            "nodes": [ { "name": "Pair", "mesh": 0, "weights": [ 0.25 ] }, { "name": "Twin", "mesh": 0 } ],
            "meshes": [ { "name": "Pair", "primitives": [ {{primitive}}, {{primitive}} ] } ],
            "animations": [ {{Animation("\"name\": \"wave\", ", 0)}}, {{Animation("\"name\": \"wave\", ", 1)}}, {{Animation(string.Empty, 0)}} ]
            """;

        Import(gltf);

        StaticModel model = LoadModel();
        Assert.Equal(2, model.Meshes.Count);
        Assert.Equal(new[] { "wave", "wave 2", "clip3" }, model.MorphClips.Select(clip => clip.Name));
        var nodes = StaticModelNodePaths.Build(model.RootNode).ToDictionary(entry => entry.Path, entry => entry.Node);
        for (int clip = 0; clip < 2; clip++)
        {
            StaticMorphChannel channel = Assert.Single(model.MorphClips[clip].Channels);
            Assert.Equal(AnimationInterpolationMode.Step, channel.Interpolation);
            Assert.Equal(new[] { 0, 1 }, channel.Nodes.Select(path => nodes[path].MeshIndex));
            Assert.StartsWith(clip == 0 ? "Root/Pair" : "Root/Twin", channel.Nodes[0], StringComparison.Ordinal);
            Assert.All(channel.Nodes, path => Assert.Equal(clip == 0 ? new[] { 0.25f } : [], nodes[path].MorphWeights.Values));
        }
    }

    [Fact]
    public void AFileThatMovesItsNodes_IsImportedAsARig_WithEveryAnimationAsBefore()
    {
        MorphGltfBuilder gltf = MorphGltfBuilder.ShapeSequence(2);
        int times = gltf.Floats("SCALAR", 0f, 1f);
        int move = gltf.Floats("VEC3", 0f, 0f, 0f, 0f, 1f, 0f);
        gltf.Body = gltf.Body.Replace(
            "\"animations\": [ ",
            $$"""
            "animations": [ { "name": "move", "channels": [ { "sampler": 0, "target": { "node": 0, "path": "translation" } } ], "samplers": [ { "input": {{times}}, "output": {{move}} } ] }, 
            """,
            StringComparison.Ordinal);

        string[] extensions = Import(gltf);

        Assert.DoesNotContain(Constants.FileNameExtensions.StaticModel, extensions);
        Assert.Equal(2, Directory.GetFiles(_directory, "*" + Constants.FileNameExtensions.SkeletonAnimation).Length);
    }

    [Fact]
    public void AColouredTarget_GivesBackItsColourAtFullWeight()
    {
        var gltf = new MorphGltfBuilder();
        int positions = gltf.Floats("VEC3", 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f);
        int colors = gltf.Floats("VEC4", 0.1f, 0.2f, 0.3f, 1f, 0.5f, 0.5f, 0.5f, 1f, 1f, 1f, 1f, 1f);
        int deltas = gltf.Floats("VEC4", 0.3f, -0.1f, 0f, 0f, 0f, 0f, 0f, 0f, -1f, -0.75f, -0.5f, -0.5f);
        gltf.Body = $$"""
            "nodes": [ { "name": "Shape", "mesh": 0 } ],
            "meshes": [ { "name": "Shape", "primitives": [ { "attributes": { "POSITION": {{positions}}, "COLOR_0": {{colors}} }, "targets": [ { "COLOR_0": {{deltas}} } ] } ] } ]
            """;

        Import(gltf);

        StaticModelMesh mesh = Assert.Single(LoadModel().Meshes);
        StaticMorphTarget target = Assert.Single(mesh.MorphTargets);
        Assert.Equal(new[] { 0, 2 }, target.Vertices);
        Color black = mesh.GetColors()[2];
        Assert.Equal((0, 128), (black.R + target.Colors[1].R, black.A + target.Colors[1].A));
        Color expected = VertexColorBytes.Round(Framework.Rendering.ColorSpace.Encode(new Vector4(0.4f, 0.1f, 0.3f, 1f)));
        Color start = mesh.GetColors()[0];
        Assert.Equal((expected.R, expected.G, expected.B), ((byte)(start.R + target.Colors[0].R), (byte)(start.G + target.Colors[0].G), (byte)(start.B + target.Colors[0].B)));
    }
}
