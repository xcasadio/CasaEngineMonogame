using CasaEngine.EditorServices;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// The optional morph data of a <c>.staticModel</c>: targets of a mesh, weights at rest of a node, clips of the model; wrong data
/// refuses the model with its place (ADR-0410).
/// </summary>
public sealed class StaticModelMorphSerializationTests
{
    private static StaticModel CreateModel()
    {
        var mesh = new StaticModelMesh { Name = "Blob", MaterialIndex = -1 };
        mesh.SetData(
            [
                new VertexPositionNormalTexture(Vector3.Zero, Vector3.UnitY, Vector2.Zero),
                new VertexPositionNormalTexture(Vector3.UnitX, Vector3.UnitY, Vector2.UnitX),
                new VertexPositionNormalTexture(Vector3.UnitZ, Vector3.UnitY, Vector2.UnitY),
            ],
            [0u, 1u, 2u]);
        mesh.SetMorphTargets(
        [
            new StaticMorphTarget("swell", null, [new Vector3(0.1f, -2f, 1e-7f), Vector3.Zero, new Vector3(1f / 3f, 0f, 4f)], null),
            new StaticMorphTarget("tip", [1], [Vector3.UnitY], [new StaticMorphColorDelta(-255, 255, 0, -12)]),
            new StaticMorphTarget("empty", [], null, null),
        ]);
        var root = new StaticModelNode { Name = "Root" };
        root.Children.Add(new StaticModelNode { Name = "Blob", MeshIndex = 0, MorphWeights = new StaticMorphWeights([1], [0.25f]) });
        root.Children.Add(new StaticModelNode { Name = "Blob", MeshIndex = 0 });
        var model = new StaticModel { Name = "Model", RootNode = root };
        model.Meshes.Add(mesh);
        model.MorphClips.Add(new StaticMorphClip("grow", 1.5,
        [
            new StaticMorphChannel(["Root/Blob"], AnimationInterpolationMode.Linear,
                [new StaticMorphKey(0.0, default), new StaticMorphKey(1.0, new StaticMorphWeights([0, 1], [-1f, 1.5f]))]),
            new StaticMorphChannel(["Root/Blob#2"], AnimationInterpolationMode.Step, [new StaticMorphKey(0.5, new StaticMorphWeights([2], [1f]))]),
        ]));
        return model;
    }

    private static JObject Serialize(StaticModel model)
    {
        Assert.True(EditorAssetJsonSerializer.TrySerialize(model, out JObject content));
        return JObject.Parse(content.ToString());
    }

    private static StaticModel Load(JObject content)
    {
        var model = new StaticModel();
        model.Load(content);
        return model;
    }

    [Fact]
    public void MorphData_RoundTrips()
    {
        JObject content = Serialize(CreateModel());

        StaticModel model = Load(content);

        IReadOnlyList<StaticMorphTarget> targets = model.Meshes[0].MorphTargets;
        Assert.Equal(new[] { "swell", "tip", "empty" }, targets.Select(target => target.Name));
        Assert.Null(targets[0].Vertices);
        Assert.Equal(new[] { new Vector3(0.1f, -2f, 1e-7f), Vector3.Zero, new Vector3(1f / 3f, 0f, 4f) }, targets[0].Positions);
        Assert.Empty(targets[0].Colors);
        Assert.Equal(new[] { 1 }, targets[1].Vertices);
        Assert.Equal(new[] { new StaticMorphColorDelta(-255, 255, 0, -12) }, targets[1].Colors);
        Assert.Empty(targets[2].Vertices!);
        Assert.Equal(new[] { 0.25f }, model.RootNode.Children[0].MorphWeights.Values);
        Assert.Empty(model.RootNode.Children[1].MorphWeights.Targets);

        StaticMorphClip clip = Assert.Single(model.MorphClips);
        Assert.Equal(("grow", 1.5), (clip.Name, clip.DurationSeconds));
        Assert.Equal(new[] { "Root/Blob#2" }, clip.Channels[1].Nodes);
        Assert.Equal(AnimationInterpolationMode.Step, clip.Channels[1].Interpolation);
        Assert.Empty(clip.Channels[0].Keys[0].Weights.Targets);
        Assert.Equal(new[] { -1f, 1.5f }, clip.Channels[0].Keys[1].Weights.Values);
        string written = Serialize(model).ToString();
        Assert.Equal(written, Serialize(Load(JObject.Parse(written))).ToString());
        Assert.Equal(content["morph_clips"]!.ToString(), JObject.Parse(written)["morph_clips"]!.ToString());

        // One line of numbers an array.
        Assert.Equal("0 1 0", (string)content["meshes"]![0]!["morph"]!["targets"]![1]!["positions"]);
    }

    [Fact]
    public void AModelWithoutTargets_WritesNoMorphKey()
    {
        StaticModel model = CreateModel();
        model.MorphClips.Clear();
        model.Meshes[0].SetMorphTargets(null);
        model.RootNode.Children[0].MorphWeights = default;

        Assert.DoesNotContain("morph", Serialize(model).ToString(), StringComparison.Ordinal);
    }

    public static TheoryData<string, string, string> WrongValues => new()
    {
        // An incomplete target names the mesh and the target.
        { "meshes[0].morph.targets[0].positions", "\"0 1 2 3 4 5\"", "mesh 'Blob', morph.targets[0] 'swell'.positions: holds 6 numbers, but 9 are needed for 3 vertices" },
        { "meshes[0].morph.targets[0].positions", "\"0 1 2 3 4 5 6 7 NaN\"", "'NaN' is not a finite number" },
        { "meshes[0].morph.targets[0].positions", "\"0 1 2 3 4 5 6 7 x\"", "'x' is not a finite number" },
        { "meshes[0].morph.targets[0].positions", "[ 0, 1, 2 ]", "must be a string" },
        { "meshes[0].morph.targets[1].vertices", "\"3\"", "3 is not a vertex of the mesh, which has 3" },
        { "meshes[0].morph.targets[1].vertices", "\"1 1\"", "the indices must increase" },
        { "meshes[0].morph.targets[1].colors", "\"0 0 0\"", "holds 3 numbers, but 4 are needed" },
        { "meshes[0].morph.targets[1].colors", "\"0 0 0 256\"", "256 is outside -255 to 255" },
        { "meshes[0].morph.targets", "\"none\"", "must be an array of targets" },
        { "root_node.children[0].morph_weights", "{ \"3\": 1.0 }", "node 'Root/Blob', morph_weights: the target 3 does not exist" },
        { "root_node.morph_weights", "{ \"0\": 1.0 }", "the mesh of the node has 0" },
        { "morph_clips[0].name", "\"\"", "must be a name no other clip" },
        { "morph_clips[0].duration_seconds", "0.75", "must be after the key before it and within the duration" },
        { "morph_clips[0].channels[0].nodes", "[ \"Root/Other\" ]", "morph_clips[0] 'grow'.channels[0].nodes: the model has no node 'Root/Other'" },
        { "morph_clips[0].channels[1].nodes", "[ \"Root/Blob\" ]", "another channel of the clip already moves the node" },
        { "morph_clips[0].channels[0].interpolation", "\"cubic\"", "must be one of linear, step" },
        { "morph_clips[0].channels[0].keys", "[]", "must hold at least one key" },
        { "morph_clips[0].channels[0].keys[1].t", "0.0", "must be after the key before it" },
        { "morph_clips[0].channels[0].keys[1].w", "{ \"7\": 1.0 }", "the target 7 does not exist" },
        { "morph_clips[0].channels[0].keys[1].w", "{ \"-1\": 1.0 }", "'-1' is not the index of a target" },
        { "morph_clips[0].channels[0].keys[1].w", "{ \"0\": \"1\" }", "must be a finite number" },
    };

    [Theory]
    [MemberData(nameof(WrongValues))]
    public void WrongData_RefusesTheModel_WithItsPlace(string path, string value, string message)
    {
        JObject content = Serialize(CreateModel());
        int dot = path.LastIndexOf('.');
        ((JObject)content.SelectToken(path[..dot])!)[path[(dot + 1)..]] = JToken.Parse(value);

        FormatException error = Assert.Throws<FormatException>(() => Load(content));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }
}
