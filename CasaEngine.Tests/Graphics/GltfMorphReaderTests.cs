using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Graphics;

/// <summary>The morph targets and the weight animations the glTF reader reads when the import asks for them (ADR-0410).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GltfMorphReaderTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-gltf-morph-" + Guid.NewGuid().ToString("N"));

    public GltfMorphReaderTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private RiggedModel Read(MorphGltfBuilder gltf, bool readTargets = true)
    {
        RiggedModel model = new GltfRiggedModelReader(null, null) { ReadMorphTargets = readTargets }.LoadAsset(gltf.Write(_directory, "model"));
        Assert.NotNull(model);
        return model;
    }

    private (RiggedModel Model, List<string> Warnings) ReadWithWarnings(MorphGltfBuilder gltf)
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            return (Read(gltf), logger.Warnings);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }
    }

    // A triangle; the caller gives the targets, and what follows the mesh.
    private static MorphGltfBuilder Triangle(Func<MorphGltfBuilder, string> targets, string attributes = "", string mesh = "", string rest = "")
    {
        var gltf = new MorphGltfBuilder();
        int positions = gltf.Floats("VEC3", 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f);
        gltf.Body = $$"""
            "nodes": [ { "name": "Shape", "mesh": 0 } ],
            "meshes": [ { "name": "Shape"{{mesh}}, "primitives": [ { "attributes": { "POSITION": {{positions}}{{attributes}} }, "targets": [ {{targets(gltf)}} ] } ] } ]{{rest}}
            """;
        return gltf;
    }

    [Fact]
    public void AHundredShapes_AreAHundredTargets_AndEachKeyKeepsOneWeight()
    {
        RiggedModel model = Read(MorphGltfBuilder.ShapeSequence(100));

        IReadOnlyList<StaticMorphTarget> targets = Assert.Single(model.Meshes).MorphTargets;
        Assert.Equal(100, targets.Count);
        Assert.Equal("target99", targets[99].Name);
        Assert.Null(targets[99].Vertices);
        Assert.Empty(targets[99].Colors);
        Assert.All(targets[99].Positions, delta => Assert.Equal(new Vector3(0f, 0f, 100f), delta));

        RiggedMorphWeightClip clip = Assert.Single(model.MorphWeightClips);
        Assert.Equal("shapes", clip.Name);
        Assert.Equal(9.9, clip.DurationSeconds, 4);
        RiggedMorphWeightChannel channel = Assert.Single(clip.Channels);
        Assert.Equal("Square", channel.Node.SourceName);
        Assert.Equal(AnimationInterpolationMode.Linear, channel.Interpolation);
        Assert.Equal(100, channel.Keys.Length);
        for (int key = 0; key < 100; key++)
        {
            Assert.Equal(key * 0.1f, (float)channel.Keys[key].Time);
            Assert.Equal(new[] { key }, channel.Keys[key].Weights.Targets);
            Assert.Equal(new[] { 1f }, channel.Keys[key].Weights.Values);
        }

        // Weights are not an animation of the nodes: the model is not a rig.
        Assert.Empty(model.OriginalAnimations);
        Assert.Empty(model.AnimationClips);
    }

    [Fact]
    public void WithoutTheOption_TheFileIsReadAsBefore()
    {
        RiggedModel model = Read(MorphGltfBuilder.ShapeSequence(3), readTargets: false);

        Assert.Empty(Assert.Single(model.Meshes).MorphTargets);
        Assert.Empty(model.MorphWeightClips);
        Assert.Single(model.OriginalAnimations);
    }

    [Fact]
    public void ASparseTarget_KeepsItsTouchedVertices_AndAnEmptyOneKeepsNone()
    {
        RiggedModel model = Read(Triangle(gltf => $$"""{ "POSITION": {{gltf.SparseVectors(3, (2, 0f, 5f, -1f))}} }, { "POSITION": {{gltf.Floats("VEC3", new float[9])}} }"""));

        IReadOnlyList<StaticMorphTarget> targets = model.Meshes[0].MorphTargets;
        Assert.Equal(new[] { 2 }, targets[0].Vertices);
        Assert.Equal(new[] { new Vector3(0f, 5f, -1f) }, targets[0].Positions);
        Assert.Empty(targets[1].Vertices!);
        Assert.Empty(targets[1].Positions);
    }

    [Theory]
    [InlineData("VEC3")]
    [InlineData("VEC4")]
    public void AColourTarget_GivesTheDifferenceOfTheTwoDisplayColours(string type)
    {
        // From linear 0.2140411 (display 128) to 1 (255) in red, down to 0 in green; the alpha moves with a VEC4 only.
        float[] row = type == "VEC4" ? [0.7859589f, -0.2140411f, 0f, -0.5f] : [0.7859589f, -0.2140411f, 0f];
        var gltf = new MorphGltfBuilder();
        int positions = gltf.Floats("VEC3", 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f);
        int colors = gltf.Floats("VEC4", Enumerable.Repeat(new[] { 0.2140411f, 0.2140411f, 0.2140411f, 1f }, 3).SelectMany(value => value).ToArray());
        int deltas = gltf.Floats(type, Enumerable.Repeat(row, 3).SelectMany(value => value).ToArray());
        gltf.Body = $$"""
            "nodes": [ { "name": "Shape", "mesh": 0 } ],
            "meshes": [ { "name": "Shape", "primitives": [ { "attributes": { "POSITION": {{positions}}, "COLOR_0": {{colors}} }, "targets": [ { "COLOR_0": {{deltas}} } ] } ] } ]
            """;

        StaticMorphTarget target = Assert.Single(Read(gltf).Meshes[0].MorphTargets);

        Color before = VertexColorBytes.Round(Read(gltf).Meshes[0].Vertices[0].Color);
        Assert.Empty(target.Positions);
        Assert.Equal(new StaticMorphColorDelta((short)(255 - before.R), (short)-before.G, 0, (short)(type == "VEC4" ? -127 : 0)), target.Colors[1]);
    }

    [Fact]
    public void SeveralPrimitives_HaveTheirTargets_AndTwoNodesOfOneMeshShareThemWithTheirOwnWeights()
    {
        var gltf = new MorphGltfBuilder { Scene = "[ 0, 1 ]" };
        int positions = gltf.Floats("VEC3", 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f);
        int first = gltf.Floats("VEC3", 1f, 0f, 0f, 1f, 0f, 0f, 1f, 0f, 0f);
        int second = gltf.Floats("VEC3", 0f, 2f, 0f, 0f, 2f, 0f, 0f, 2f, 0f);
        int times = gltf.Floats("SCALAR", 0f, 1f);
        int up = gltf.Floats("SCALAR", 0f, 1f);
        int waves = gltf.Floats("SCALAR", -1f, 1.5f);
        gltf.Body = $$"""
            "nodes": [ { "name": "Left", "mesh": 0, "weights": [ 0.25 ] }, { "name": "Right", "mesh": 0 } ],
            "meshes": [ { "name": "Pair", "weights": [ 0.5 ], "extras": { "targetNames": [ "swell" ] }, "primitives": [
              { "attributes": { "POSITION": {{positions}} }, "targets": [ { "POSITION": {{first}} } ] },
              { "attributes": { "POSITION": {{positions}} }, "targets": [ { "POSITION": {{second}} } ] } ] } ],
            "animations": [ { "name": "wave", "extras": { "duration_seconds": 1.5 },
              "channels": [ { "sampler": 0, "target": { "node": 0, "path": "weights" } }, { "sampler": 1, "target": { "node": 1, "path": "weights" } } ],
              "samplers": [ { "input": {{times}}, "output": {{up}} }, { "input": {{times}}, "output": {{waves}}, "interpolation": "STEP" } ] } ]
            """;

        RiggedModel model = Read(gltf);

        Assert.Equal(4, model.Meshes.Length);
        Assert.All(model.Meshes, mesh => Assert.Equal("swell", Assert.Single(mesh.MorphTargets).Name));
        Assert.Equal(new Vector3(1f, 0f, 0f), model.Meshes[0].MorphTargets[0].Positions[0]);
        Assert.Equal(new Vector3(0f, 2f, 0f), model.Meshes[1].MorphTargets[0].Positions[0]);
        Assert.Same(model.Meshes[0].MorphTargets, model.Meshes[2].MorphTargets);
        Assert.Equal(new[] { 0.25f }, model.Meshes[0].NodeRefContainingAnimatedTransform.MorphWeights);
        Assert.Equal(new[] { 0.5f }, model.Meshes[2].NodeRefContainingAnimatedTransform.MorphWeights);

        RiggedMorphWeightClip clip = Assert.Single(model.MorphWeightClips);
        Assert.Equal(1.5, clip.DurationSeconds);
        Assert.Equal(new[] { AnimationInterpolationMode.Linear, AnimationInterpolationMode.Step }, clip.Channels.Select(channel => channel.Interpolation));
        Assert.Empty(clip.Channels[0].Keys[0].Weights.Targets);
        Assert.Equal(new[] { -1f }, clip.Channels[1].Keys[0].Weights.Values);
        Assert.Equal(new[] { 1.5f }, clip.Channels[1].Keys[1].Weights.Values);
    }

    [Fact]
    public void ACubicSpline_KeepsItsValues_PlayedLinearly()
    {
        var gltf = Triangle(gltf => $$"""{ "POSITION": {{gltf.Floats("VEC3", 1f, 0f, 0f, 1f, 0f, 0f, 1f, 0f, 0f)}} }""");
        int times = gltf.Floats("SCALAR", 0f, 1f);
        int values = gltf.Floats("SCALAR", 9f, 0.25f, 9f, 9f, 0.75f, 9f);
        gltf.Body += $$""", "animations": [ { "name": "soft", "channels": [ { "sampler": 0, "target": { "node": 0, "path": "weights" } } ], "samplers": [ { "input": {{times}}, "output": {{values}}, "interpolation": "CUBICSPLINE" } ] } ]""";

        (RiggedModel model, List<string> warnings) = ReadWithWarnings(gltf);

        RiggedMorphWeightChannel channel = Assert.Single(model.MorphWeightClips[0].Channels);
        Assert.Equal(AnimationInterpolationMode.Linear, channel.Interpolation);
        Assert.Equal(new[] { 0.25f, 0.75f }, channel.Keys.Select(key => key.Weights.Values[0]));
        Assert.Single(warnings, warning => warning.Contains("CUBICSPLINE", StringComparison.Ordinal));
    }

    [Fact]
    public void AnAttributeThatIsNotPlayed_GivesOneWarning_AndNormalsNone()
    {
        (RiggedModel model, List<string> warnings) = ReadWithWarnings(Triangle(gltf =>
        {
            int move = gltf.Floats("VEC3", 1f, 0f, 0f, 1f, 0f, 0f, 1f, 0f, 0f);
            int uv = gltf.Floats("VEC2", 1f, 0f, 1f, 0f, 1f, 0f);
            return $$"""{ "POSITION": {{move}}, "TEXCOORD_0": {{uv}}, "NORMAL": {{move}} }, { "POSITION": {{move}}, "TEXCOORD_0": {{uv}} }""";
        }));

        Assert.Equal(2, model.Meshes[0].MorphTargets.Count);
        Assert.Equal(3, model.Meshes[0].MorphTargets[1].Positions.Length);
        string warning = Assert.Single(warnings, text => text.Contains("TEXCOORD_0", StringComparison.Ordinal));
        Assert.Contains("model.gltf", warning, StringComparison.Ordinal);
        Assert.DoesNotContain(warnings, text => text.Contains("NORMAL", StringComparison.Ordinal));
    }

    [Fact]
    public void AFileThatAlsoMovesItsNodes_IsReadAsBefore_WithAWarning()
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

        (RiggedModel model, List<string> warnings) = ReadWithWarnings(gltf);

        Assert.Empty(model.Meshes[0].MorphTargets);
        Assert.Empty(model.MorphWeightClips);
        Assert.Equal(new[] { "move", "shapes" }, model.OriginalAnimations.Select(animation => animation.AnimationName));
        Assert.Single(warnings, warning => warning.Contains("morph targets are not read", StringComparison.Ordinal));
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }
}
