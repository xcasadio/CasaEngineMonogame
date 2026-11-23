using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

[Collection(ProjectEnvironmentCollection.Name)]
public class GltfRiggedModelReaderTests
{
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

    // 1x1 transparent PNG, used only so material.FindChannel("BaseColor")?.Texture?.Sampler
    // resolves to a real texture/sampler pair; pixel content is irrelevant to these tests.
    private const string TinyPngDataUri =
        "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";

    [Fact]
    public void IsFileSupported_AcceptsGltfAndGlbOnly()
    {
        var reader = new GltfRiggedModelReader();

        Assert.True(reader.IsFileSupported("rig.gltf"));
        Assert.True(reader.IsFileSupported("rig.GLB"));
        Assert.False(reader.IsFileSupported("rig.fbx"));
    }

    [Fact]
    public void LoadAsset_BuildsRiggedModelAndRuntimeSkeletonFromUnskinnedGltf()
    {
        string modelPath = CreateMinimalGltfProbe();

        try
        {
            var reader = new GltfRiggedModelReader();
            var model = reader.LoadAsset(modelPath);

            Assert.NotNull(model);

            // Single top-level node ("MeshNode") becomes the model root directly; dummy bone only.
            Assert.Single(model.FlatListToAllNodes);
            Assert.Single(model.FlatListToBoneNodes);

            // The runtime skeleton is built from the flat node list by InitializeRuntimeAnimation().
            Assert.NotNull(model.SkeletonDefinition);
            Assert.Equal(model.FlatListToAllNodes.Count, model.SkeletonDefinition.Count);
            Assert.Empty(model.AnimationClips);

            // One primitive => one mesh; unskinned vertices bind fully to bone 0.
            var mesh = Assert.Single(model.Meshes);
            Assert.Equal(3, mesh.Vertices.Length);
            Assert.Equal(1f, mesh.Vertices[0].BlendWeights.X);

            // Triangle winding reversed (A,C,B) to match the legacy importer.
            Assert.Equal(new int[] { 0, 2, 1 }, mesh.Indices);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_GeneratesSmoothOutwardNormals_WhenNormalAttributeIsMissing()
    {
        // PSX-style exports often omit NORMAL entirely (matches the Aya-section18.glb case).
        string modelPath = CreateCubeGltfProbe(includeNormals: false);

        try
        {
            var reader = new GltfRiggedModelReader();
            var model = reader.LoadAsset(modelPath);

            var mesh = Assert.Single(model.Meshes);
            Assert.Equal(8, mesh.Vertices.Length);

            var centroid = Vector3.Zero; // the cube is centered on the origin.
            foreach (var vertex in mesh.Vertices)
            {
                float length = vertex.Normal.Length();
                Assert.InRange(length, 0.99f, 1.01f);

                float outwardDot = Vector3.Dot(vertex.Normal, vertex.Position - centroid);
                Assert.True(outwardDot > 0f, $"normal {vertex.Normal} should point away from the cube centroid at {vertex.Position}");
            }
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_PreservesExistingNormals_WhenNormalAttributeIsPresent()
    {
        // The authored normal (0,0,-1) deliberately disagrees with the geometric (0,0,1) normal
        // of this triangle, so a passing test proves the reader did not regenerate it.
        string modelPath = CreateTriangleWithExplicitNormalGltfProbe();

        try
        {
            var reader = new GltfRiggedModelReader();
            var model = reader.LoadAsset(modelPath);

            var mesh = Assert.Single(model.Meshes);
            Assert.All(mesh.Vertices, vertex => Assert.Equal(new Vector3(0f, 0f, -1f), vertex.Normal));
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_MapsMaterialFlags_DoubleSidedAlphaCutoffAndNearestFiltering()
    {
        string modelPath = CreateMaterialFlagsGltfProbe();

        try
        {
            var reader = new GltfRiggedModelReader();
            var model = reader.LoadAsset(modelPath);

            Assert.Equal(3, model.Meshes.Length);

            // Material 0: doubleSided + MASK cutoff 0.5 + NEAREST sampler (PSX-style material).
            var maskedDoubleSidedNearest = model.Meshes[0];
            Assert.True(maskedDoubleSidedNearest.IsDoubleSided);
            Assert.Equal(0.5f, maskedDoubleSidedNearest.AlphaCutoff);
            Assert.True(maskedDoubleSidedNearest.UseNearestFiltering);

            // Material 1: default OPAQUE, single-sided, no texture.
            var opaqueSingleSided = model.Meshes[1];
            Assert.False(opaqueSingleSided.IsDoubleSided);
            Assert.Equal(-1f, opaqueSingleSided.AlphaCutoff);
            Assert.False(opaqueSingleSided.UseNearestFiltering);

            // Material 2: OPAQUE with a LINEAR-filtered texture.
            var linearFiltered = model.Meshes[2];
            Assert.Equal(-1f, linearFiltered.AlphaCutoff);
            Assert.False(linearFiltered.UseNearestFiltering);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_SingleBoneSkin_KeepsOneBonePerVertexAndFullWeight()
    {
        string modelPath = CreateRigidPartsSkinGltfProbe();

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            Assert.NotNull(model);
            Assert.Equal(2, model.Meshes.Length);

            // Palette slot 0 is the dummy bone; the bones then follow the node tree order, which is
            // the reverse of the skin's joint order (skin joints are [BoneB, BoneA]).
            int boneAPaletteIndex = FindBonePaletteIndex(model, "BoneA");
            int boneBPaletteIndex = FindBonePaletteIndex(model, "BoneB");
            Assert.Equal(1, boneAPaletteIndex);
            Assert.Equal(2, boneBPaletteIndex);

            var partA = model.Meshes[0];
            var partB = model.Meshes[1];

            Assert.All(partA.Vertices, vertex =>
            {
                Assert.Equal(boneAPaletteIndex, vertex.BlendIndices.X);
                Assert.Equal(new Vector4(1f, 0f, 0f, 0f), vertex.BlendWeights);
            });
            Assert.All(partB.Vertices, vertex =>
            {
                Assert.Equal(boneBPaletteIndex, vertex.BlendIndices.X);
                Assert.Equal(new Vector4(1f, 0f, 0f, 0f), vertex.BlendWeights);
            });
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_SingleBoneSkin_PaletteMovesOnlyThePartOfTheRotatedBone()
    {
        string modelPath = CreateRigidPartsSkinGltfProbe();

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);
            Assert.NotNull(model);

            var partA = model.Meshes[0];
            var partB = model.Meshes[1];
            var restPartAPositions = partA.Vertices.Select(vertex => vertex.Position).ToArray();

            // BoneB turns 180 degrees about Z over one second: half way is 90 degrees, about its own
            // origin (2, 0, 0).
            var runtime = new SkinnedMeshAnimationRuntime(model);
            runtime.PlayAnimation(0);
            runtime.Update(0.5f);

            for (int i = 0; i < partA.Vertices.Length; i++)
            {
                AssertVectorEqual(restPartAPositions[i], SkinPosition(partA.Vertices[i], runtime.SkinningPalette));
            }

            // PartB rest positions: (2,0,0), (3,0,0), (2,1,0), turned 90 degrees about (2,0,0).
            AssertVectorEqual(new Vector3(2f, 0f, 0f), SkinPosition(partB.Vertices[0], runtime.SkinningPalette));
            AssertVectorEqual(new Vector3(2f, 1f, 0f), SkinPosition(partB.Vertices[1], runtime.SkinningPalette));
            AssertVectorEqual(new Vector3(1f, 0f, 0f), SkinPosition(partB.Vertices[2], runtime.SkinningPalette));
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_VertexColorAsFloatVec4_EncodesTheLinearColourAsADisplayColour()
    {
        string modelPath = CreateVertexColorGltfProbe(
            componentType: 5126, accessorType: "VEC4", normalized: false,
            colorBytes: FloatBytes(
                1f, 0f, 0f, 1f,
                0f, 0.5f, 0f, 0.25f,
                0.5f, 0.5f, 1f, 0f));

        try
        {
            var mesh = Assert.Single(new GltfRiggedModelReader().LoadAsset(modelPath).Meshes);

            Assert.True(mesh.HasVertexColors);
            AssertColorEqual(new Vector4(1f, 0f, 0f, 1f), mesh.Vertices[0].Color);
            AssertColorEqual(new Vector4(0f, DisplayHalf, 0f, 0.25f), mesh.Vertices[1].Color);
            AssertColorEqual(new Vector4(DisplayHalf, DisplayHalf, 1f, 0f), mesh.Vertices[2].Color);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_VertexColorAsFloatVec3_EncodesTheColourAndKeepsAnOpaqueAlpha()
    {
        string modelPath = CreateVertexColorGltfProbe(
            componentType: 5126, accessorType: "VEC3", normalized: false,
            colorBytes: FloatBytes(
                1f, 0f, 0f,
                0f, 0.5f, 0f,
                0.5f, 0.5f, 1f));

        try
        {
            var mesh = Assert.Single(new GltfRiggedModelReader().LoadAsset(modelPath).Meshes);

            Assert.True(mesh.HasVertexColors);
            AssertColorEqual(new Vector4(1f, 0f, 0f, 1f), mesh.Vertices[0].Color);
            AssertColorEqual(new Vector4(0f, DisplayHalf, 0f, 1f), mesh.Vertices[1].Color);
            AssertColorEqual(new Vector4(DisplayHalf, DisplayHalf, 1f, 1f), mesh.Vertices[2].Color);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_LinearVertexColourOfOneHalf_IsStoredAsAboutZeroPointSevenThree_WithTheAlphaUnchanged()
    {
        string modelPath = CreateVertexColorGltfProbe(
            componentType: 5126, accessorType: "VEC4", normalized: false,
            colorBytes: FloatBytes(
                0.5f, 0.5f, 0.5f, 0.5f,
                0f, 0f, 0f, 0.5f,
                1f, 1f, 1f, 1f));

        try
        {
            var mesh = Assert.Single(new GltfRiggedModelReader().LoadAsset(modelPath).Meshes);

            // The glTF colour is linear; the engine's vertex colours are display colours (ADR-0106): c ^ (1 / 2.2).
            Assert.InRange(mesh.Vertices[0].Color.X, 0.729f, 0.731f);
            Assert.Equal(mesh.Vertices[0].Color.X, mesh.Vertices[0].Color.Y);
            Assert.Equal(mesh.Vertices[0].Color.X, mesh.Vertices[0].Color.Z);
            Assert.Equal(0.5f, mesh.Vertices[0].Color.W);
            AssertColorEqual(new Vector4(0f, 0f, 0f, 0.5f), mesh.Vertices[1].Color);
            AssertColorEqual(Vector4.One, mesh.Vertices[2].Color);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_VertexColorAsNormalizedBytesVec4_ConvertsToZeroOneRangeAndKeepsTheLinearEndpoints()
    {
        string modelPath = CreateVertexColorGltfProbe(
            componentType: 5121, accessorType: "VEC4", normalized: true,
            colorBytes:
            [
                255, 0, 0, 255,
                0, 255, 0, 51,
                0, 0, 255, 0,
            ]);

        try
        {
            var mesh = Assert.Single(new GltfRiggedModelReader().LoadAsset(modelPath).Meshes);

            Assert.True(mesh.HasVertexColors);
            AssertColorEqual(new Vector4(1f, 0f, 0f, 1f), mesh.Vertices[0].Color);
            AssertColorEqual(new Vector4(0f, 1f, 0f, 0.2f), mesh.Vertices[1].Color);
            AssertColorEqual(new Vector4(0f, 0f, 1f, 0f), mesh.Vertices[2].Color);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_MeshWithoutVertexColor_HasNoVertexColorsAndOpaqueWhiteVertices()
    {
        string modelPath = CreateMinimalGltfProbe();

        try
        {
            var mesh = Assert.Single(new GltfRiggedModelReader().LoadAsset(modelPath).Meshes);

            Assert.False(mesh.HasVertexColors);
            Assert.All(mesh.Vertices, vertex => Assert.Equal(Vector4.One, vertex.Color));
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_StepChannel_ReadsTheRawKeysOfTheChannel()
    {
        string modelPath = CreateStepOrCubicChannelGltfProbe(cubic: false);

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            var animation = Assert.Single(model.OriginalAnimations);
            Assert.Equal("StepMove", animation.AnimationName);
            var node = Assert.Single(animation.AnimatedNodes);

            Assert.Equal(new[] { 0.0, 1.0, 2.0 }, node.PositionTime.ToArray());
            Assert.Equal(3, node.Position.Count);
            AssertVectorEqual(new Vector3(0f, 0f, 0f), node.Position[0]);
            AssertVectorEqual(new Vector3(1f, 0f, 0f), node.Position[1]);
            AssertVectorEqual(new Vector3(3f, 0f, 0f), node.Position[2]);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_StepChannel_GivesAStepTrackOnTheClipAndLeavesTheOtherChannelsLinear()
    {
        string modelPath = CreateStepOrCubicChannelGltfProbe(cubic: false);

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            var node = Assert.Single(Assert.Single(model.OriginalAnimations).AnimatedNodes);
            Assert.Equal(AnimationInterpolationMode.Step, node.PositionInterpolation);
            Assert.Equal(AnimationInterpolationMode.Linear, node.RotationInterpolation);
            Assert.Equal(AnimationInterpolationMode.Linear, node.ScaleInterpolation);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_LinearChannel_GivesALinearTrackOnTheClip()
    {
        string modelPath = CreateRigidPartsSkinGltfProbe();

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            var clip = Assert.Single(model.AnimationClips);
            var found = false;
            for (var jointIndex = 0; jointIndex < clip.Skeleton.Count; jointIndex++)
            {
                if (clip.TryGetJointTrack(jointIndex, out var track) && track?.RotationTrack != null)
                {
                    found = true;
                    Assert.Equal(AnimationInterpolationMode.Linear, track.RotationTrack.InterpolationMode);
                }
            }

            Assert.True(found);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_CubicSplineChannel_ReadsTheKeyValuesWithoutTangentsAsLinearAndWarnsOncePerLoad()
    {
        string modelPath = CreateStepOrCubicChannelGltfProbe(cubic: true);
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);

        try
        {
            RiggedModel model;
            try
            {
                model = new GltfRiggedModelReader().LoadAsset(modelPath);
            }
            finally
            {
                Logs.Close();
            }

            // The probe holds two CUBICSPLINE channels (one per animation): one warning for the load.
            var warning = Assert.Single(logger.Warnings);
            Assert.Contains("CUBICSPLINE", warning);
            Assert.Contains("CubicTurn", warning);
            Assert.Contains("rotation", warning);

            Assert.Equal(2, model.OriginalAnimations.Count);
            foreach (var animation in model.OriginalAnimations)
            {
                var node = Assert.Single(animation.AnimatedNodes);
                Assert.Equal(new[] { 0.0, 1.0 }, node.RotationTime.ToArray());
                Assert.Equal(2, node.Rotation.Count);
                Assert.Equal(new Quaternion(0f, 0f, 0f, 1f), node.Rotation[0]);
                Assert.Equal(new Quaternion(0f, 0f, 1f, 0f), node.Rotation[1]);
                Assert.Equal(AnimationInterpolationMode.Linear, node.RotationInterpolation);
            }
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    private static int FindBonePaletteIndex(RiggedModel model, string boneName)
    {
        var node = model.FlatListToBoneNodes.Single(bone => bone.Name == boneName);
        return node.BoneShaderFinalTransformIndex;
    }

    private static Vector3 SkinPosition(VertexPositionTextureNormalTangentWeights vertex, Matrix[] palette)
    {
        var result = Vector3.Zero;
        AddInfluence(ref result, vertex.Position, vertex.BlendIndices.X, vertex.BlendWeights.X, palette);
        AddInfluence(ref result, vertex.Position, vertex.BlendIndices.Y, vertex.BlendWeights.Y, palette);
        AddInfluence(ref result, vertex.Position, vertex.BlendIndices.Z, vertex.BlendWeights.Z, palette);
        AddInfluence(ref result, vertex.Position, vertex.BlendIndices.W, vertex.BlendWeights.W, palette);
        return result;
    }

    private static void AddInfluence(ref Vector3 result, Vector3 position, float index, float weight, Matrix[] palette)
    {
        if (weight != 0f)
        {
            result += Vector3.Transform(position, palette[(int)index]) * weight;
        }
    }

    private static void AssertVectorEqual(Vector3 expected, Vector3 actual)
    {
        Assert.True((expected - actual).Length() < 1e-4f, $"expected {expected} but was {actual}");
    }

    // 0.5 ^ (1 / 2.2): the display value of a linear 0.5.
    private static readonly float DisplayHalf = MathF.Pow(0.5f, 1.0f / 2.2f);

    private static void AssertColorEqual(Vector4 expected, Vector4 actual)
    {
        Assert.True((expected - actual).Length() < 1e-4f, $"expected {expected} but was {actual}");
    }

    private static byte[] FloatBytes(params float[] values)
    {
        var bytes = new byte[values.Length * sizeof(float)];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    /// <summary>
    /// One triangle with a COLOR_0 accessor of the given component type, to probe how the reader
    /// converts each colour encoding glTF allows.
    /// </summary>
    private static string CreateVertexColorGltfProbe(int componentType, string accessorType, bool normalized, byte[] colorBytes)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] positionBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f);
        byte[] indexBytes = [0, 0, 1, 0, 2, 0, 0, 0];

        var buffer = new MemoryStream();
        buffer.Write(positionBytes);
        int indexOffset = (int)buffer.Length;
        buffer.Write(indexBytes);
        int colorOffset = (int)buffer.Length;
        buffer.Write(colorBytes);
        string encodedBuffer = Convert.ToBase64String(buffer.ToArray());
        string normalizedJson = normalized ? "true" : "false";

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "ColourNode" } ],
          "meshes": [
            { "primitives": [ { "attributes": { "POSITION": 0, "COLOR_0": 2 }, "indices": 1 } ] }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": {{positionBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{indexOffset}}, "byteLength": 6, "target": 34963 },
            { "buffer": 0, "byteOffset": {{colorOffset}}, "byteLength": {{colorBytes.Length}}, "target": 34962 }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            { "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR", "max": [ 2 ], "min": [ 0 ] },
            { "bufferView": 2, "byteOffset": 0, "componentType": {{componentType}}, "normalized": {{normalizedJson}}, "count": 3, "type": "{{accessorType}}" }
          ]
        }
        """;

        string gltfPath = Path.Combine(directory, "vertex_colour.gltf");
        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    /// <summary>
    /// One node "Mover" with a single animation: "StepMove" translates it with a STEP channel (keys
    /// at 0, 1 and 2 seconds, x = 0, 1, 3), or, when <paramref name="cubic"/> is set, "CubicTurn"
    /// rotates it with a CUBICSPLINE channel (keys at 0 and 1 second, with in and out tangents around
    /// each value, as glTF stores them).
    /// </summary>
    private static string CreateStepOrCubicChannelGltfProbe(bool cubic)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] positionBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f);
        byte[] indexBytes = [0, 0, 1, 0, 2, 0];
        byte[] stepTimeBytes = FloatBytes(0f, 1f, 2f);
        byte[] stepValueBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f, 3f, 0f, 0f);
        byte[] cubicTimeBytes = FloatBytes(0f, 1f);
        // Per key: in tangent, value, out tangent. Key 0 is the identity, key 1 a half turn about Z.
        byte[] cubicValueBytes = FloatBytes(
            0f, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0.5f, 0f,
            0f, 0f, 0.5f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 0f);

        var buffer = new MemoryStream();
        int positionOffset = AppendToBuffer(buffer, positionBytes);
        int indexOffset = AppendToBuffer(buffer, indexBytes);
        int stepTimeOffset = AppendToBuffer(buffer, stepTimeBytes);
        int stepValueOffset = AppendToBuffer(buffer, stepValueBytes);
        int cubicTimeOffset = AppendToBuffer(buffer, cubicTimeBytes);
        int cubicValueOffset = AppendToBuffer(buffer, cubicValueBytes);
        string encodedBuffer = Convert.ToBase64String(buffer.ToArray());

        string animation = cubic
            ? """
            {
              "name": "CubicTurn",
              "channels": [ { "sampler": 0, "target": { "node": 0, "path": "rotation" } } ],
              "samplers": [ { "input": 4, "output": 5, "interpolation": "CUBICSPLINE" } ]
            },
            {
              "name": "CubicTurnAgain",
              "channels": [ { "sampler": 0, "target": { "node": 0, "path": "rotation" } } ],
              "samplers": [ { "input": 4, "output": 5, "interpolation": "CUBICSPLINE" } ]
            }
            """
            : """
            {
              "name": "StepMove",
              "channels": [ { "sampler": 0, "target": { "node": 0, "path": "translation" } } ],
              "samplers": [ { "input": 2, "output": 3, "interpolation": "STEP" } ]
            }
            """;

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "Mover" } ],
          "meshes": [
            { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1 } ] }
          ],
          "animations": [ {{animation}} ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": {{positionOffset}}, "byteLength": {{positionBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{indexOffset}}, "byteLength": {{indexBytes.Length}}, "target": 34963 },
            { "buffer": 0, "byteOffset": {{stepTimeOffset}}, "byteLength": {{stepTimeBytes.Length}} },
            { "buffer": 0, "byteOffset": {{stepValueOffset}}, "byteLength": {{stepValueBytes.Length}} },
            { "buffer": 0, "byteOffset": {{cubicTimeOffset}}, "byteLength": {{cubicTimeBytes.Length}} },
            { "buffer": 0, "byteOffset": {{cubicValueOffset}}, "byteLength": {{cubicValueBytes.Length}} }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            { "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR", "max": [ 2 ], "min": [ 0 ] },
            { "bufferView": 2, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "SCALAR", "max": [ 2.0 ], "min": [ 0.0 ] },
            { "bufferView": 3, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3" },
            { "bufferView": 4, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "SCALAR", "max": [ 1.0 ], "min": [ 0.0 ] },
            { "bufferView": 5, "byteOffset": 0, "componentType": 5126, "count": 6, "type": "VEC4" }
          ]
        }
        """;

        string gltfPath = Path.Combine(directory, "step_or_cubic.gltf");
        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    /// <summary>
    /// Two bones (BoneA at the origin, BoneB at x = 2) and one mesh of two single-triangle parts:
    /// PartA is bound to BoneA only, PartB to BoneB only, each vertex with weight 1. The skin lists
    /// its joints as [BoneB, BoneA], the reverse of the node order, so the reader's joint to palette
    /// translation is exercised. The animation "TurnB" turns BoneB 180 degrees about Z in one second.
    /// </summary>
    private static string CreateRigidPartsSkinGltfProbe()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        // PartA: (0,0,0), (1,0,0), (0,1,0). PartB: (2,0,0), (3,0,0), (2,1,0).
        byte[] positionBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f, 2f, 0f, 0f, 3f, 0f, 0f, 2f, 1f, 0f);
        // Local joint indices into the skin joints [BoneB, BoneA]: PartA uses 1, PartB uses 0.
        byte[] jointBytes =
        [
            1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        ];
        float[] weights = new float[6 * 4];
        for (int vertex = 0; vertex < 6; vertex++)
        {
            weights[vertex * 4] = 1f;
        }

        byte[] indexBytes = [0, 0, 1, 0, 2, 0, 0, 0];
        // Inverse bind matrices in skin joint order: BoneB (translation -2 on X), BoneA (identity).
        byte[] inverseBindBytes = FloatBytes(
            1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, -2f, 0f, 0f, 1f,
            1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f);
        byte[] animationTimeBytes = FloatBytes(0f, 1f);
        // Rotation about Z: identity, then 180 degrees (0, 0, 1, 0).
        byte[] animationRotationBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f, 1f, 0f);

        var buffer = new MemoryStream();
        int positionOffset = AppendToBuffer(buffer, positionBytes);
        int jointOffset = AppendToBuffer(buffer, jointBytes);
        int weightOffset = AppendToBuffer(buffer, FloatBytes(weights));
        int indexOffset = AppendToBuffer(buffer, indexBytes);
        int inverseBindOffset = AppendToBuffer(buffer, inverseBindBytes);
        int timeOffset = AppendToBuffer(buffer, animationTimeBytes);
        int rotationOffset = AppendToBuffer(buffer, animationRotationBytes);
        string encodedBuffer = Convert.ToBase64String(buffer.ToArray());

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0, 3 ] } ],
          "nodes": [
            { "name": "Root", "children": [ 1, 2 ] },
            { "name": "BoneA" },
            { "name": "BoneB", "translation": [ 2.0, 0.0, 0.0 ] },
            { "name": "SkinnedNode", "mesh": 0, "skin": 0 }
          ],
          "skins": [ { "joints": [ 2, 1 ], "inverseBindMatrices": 7 } ],
          "meshes": [
            {
              "name": "Parts",
              "primitives": [
                { "attributes": { "POSITION": 0, "JOINTS_0": 2, "WEIGHTS_0": 4 }, "indices": 6 },
                { "attributes": { "POSITION": 1, "JOINTS_0": 3, "WEIGHTS_0": 5 }, "indices": 6 }
              ]
            }
          ],
          "animations": [
            {
              "name": "TurnB",
              "channels": [ { "sampler": 0, "target": { "node": 2, "path": "rotation" } } ],
              "samplers": [ { "input": 8, "output": 9, "interpolation": "LINEAR" } ]
            }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": {{positionOffset}}, "byteLength": {{positionBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{jointOffset}}, "byteLength": {{jointBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{weightOffset}}, "byteLength": {{weights.Length * sizeof(float)}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{indexOffset}}, "byteLength": 6, "target": 34963 },
            { "buffer": 0, "byteOffset": {{inverseBindOffset}}, "byteLength": {{inverseBindBytes.Length}} },
            { "buffer": 0, "byteOffset": {{timeOffset}}, "byteLength": {{animationTimeBytes.Length}} },
            { "buffer": 0, "byteOffset": {{rotationOffset}}, "byteLength": {{animationRotationBytes.Length}} }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            {
              "bufferView": 0, "byteOffset": 36, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 3.0, 1.0, 0.0 ], "min": [ 2.0, 0.0, 0.0 ]
            },
            { "bufferView": 1, "byteOffset": 0, "componentType": 5121, "count": 3, "type": "VEC4" },
            { "bufferView": 1, "byteOffset": 12, "componentType": 5121, "count": 3, "type": "VEC4" },
            { "bufferView": 2, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC4" },
            { "bufferView": 2, "byteOffset": 48, "componentType": 5126, "count": 3, "type": "VEC4" },
            { "bufferView": 3, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR", "max": [ 2 ], "min": [ 0 ] },
            { "bufferView": 4, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "MAT4" },
            { "bufferView": 5, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "SCALAR", "max": [ 1.0 ], "min": [ 0.0 ] },
            { "bufferView": 6, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "VEC4" }
          ]
        }
        """;

        string gltfPath = Path.Combine(directory, "rigid_parts.gltf");
        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    private static int AppendToBuffer(MemoryStream buffer, byte[] data)
    {
        while (buffer.Length % 4 != 0)
        {
            buffer.WriteByte(0);
        }

        int offset = (int)buffer.Length;
        buffer.Write(data);
        return offset;
    }

    private static void DeleteProbeDirectory(string modelPath)
    {
        string? directory = Path.GetDirectoryName(modelPath);
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateMinimalGltfProbe()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] buffer = CreateTriangleBuffer();
        string encodedBuffer = Convert.ToBase64String(buffer);
        string gltfPath = Path.Combine(directory, "rig.gltf");

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "MeshNode" } ],
          "meshes": [
            {
              "primitives": [
                { "attributes": { "POSITION": 0 }, "indices": 1, "material": 0 }
              ]
            }
          ],
          "materials": [
            {
              "name": "Probe",
              "pbrMetallicRoughness": {
                "baseColorFactor": [ 1.0, 1.0, 1.0, 1.0 ],
                "roughnessFactor": 0.5
              }
            }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": 42 }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 36, "target": 34962 },
            { "buffer": 0, "byteOffset": 36, "byteLength": 6, "target": 34963 }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            {
              "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR",
              "max": [ 2 ], "min": [ 0 ]
            }
          ]
        }
        """;

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    private static byte[] CreateTriangleBuffer()
    {
        byte[] buffer = new byte[42];
        float[] positions = [0.0f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f, 1.0f, 0.0f];
        ushort[] indices = [0, 1, 2];

        for (int i = 0; i < positions.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(positions[i]), 0, buffer, i * sizeof(float), sizeof(float));
        }

        for (int i = 0; i < indices.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(indices[i]), 0, buffer, 36 + (i * sizeof(ushort)), sizeof(ushort));
        }

        return buffer;
    }

    /// <summary>
    /// A unit cube (8 shared vertices, 12 CCW/outward-winding glTF triangles) centered on the
    /// origin. Optionally omits NORMAL to probe the reader's generated-normal fallback.
    /// </summary>
    private static string CreateCubeGltfProbe(bool includeNormals)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] positionBytes = CreateCubePositionBytes();
        byte[] indexBytes = CreateCubeIndexBytes();
        byte[] buffer = new byte[positionBytes.Length + indexBytes.Length];
        Buffer.BlockCopy(positionBytes, 0, buffer, 0, positionBytes.Length);
        Buffer.BlockCopy(indexBytes, 0, buffer, positionBytes.Length, indexBytes.Length);

        string encodedBuffer = Convert.ToBase64String(buffer);
        string gltfPath = Path.Combine(directory, "cube.gltf");

        string normalAttribute = includeNormals ? ", \"NORMAL\": 2" : string.Empty;
        string normalAccessor = includeNormals
            ? """
            ,
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 8, "type": "VEC3"
            }
            """
            : string.Empty;

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "CubeNode" } ],
          "meshes": [
            {
              "primitives": [
                { "attributes": { "POSITION": 0{{normalAttribute}} }, "indices": 1 }
              ]
            }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": {{positionBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{positionBytes.Length}}, "byteLength": {{indexBytes.Length}}, "target": 34963 }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 8, "type": "VEC3",
              "max": [ 1.0, 1.0, 1.0 ], "min": [ -1.0, -1.0, -1.0 ]
            },
            {
              "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 36, "type": "SCALAR",
              "max": [ 7 ], "min": [ 0 ]
            }{{normalAccessor}}
          ]
        }
        """;

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    private static byte[] CreateCubePositionBytes()
    {
        float[] positions =
        [
            -1f, -1f, -1f,
             1f, -1f, -1f,
             1f,  1f, -1f,
            -1f,  1f, -1f,
            -1f, -1f,  1f,
             1f, -1f,  1f,
             1f,  1f,  1f,
            -1f,  1f,  1f,
        ];

        byte[] buffer = new byte[positions.Length * sizeof(float)];
        for (int i = 0; i < positions.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(positions[i]), 0, buffer, i * sizeof(float), sizeof(float));
        }

        return buffer;
    }

    private static byte[] CreateCubeIndexBytes()
    {
        // Outward-facing (CCW as seen from outside), matching glTF's default front-face winding.
        ushort[] indices =
        [
            0, 3, 2, 0, 2, 1, // -Z
            4, 5, 6, 4, 6, 7, // +Z
            0, 7, 3, 0, 4, 7, // -X
            1, 2, 6, 1, 6, 5, // +X
            0, 1, 5, 0, 5, 4, // -Y
            3, 6, 2, 3, 7, 6, // +Y
        ];

        byte[] buffer = new byte[indices.Length * sizeof(ushort)];
        for (int i = 0; i < indices.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(indices[i]), 0, buffer, i * sizeof(ushort), sizeof(ushort));
        }

        return buffer;
    }

    private static string CreateTriangleWithExplicitNormalGltfProbe()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        float[] positions = [0.0f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f, 1.0f, 0.0f];
        ushort[] indices = [0, 1, 2];
        float[] normals = [0f, 0f, -1f, 0f, 0f, -1f, 0f, 0f, -1f];

        byte[] buffer = new byte[(positions.Length + normals.Length) * sizeof(float) + indices.Length * sizeof(ushort)];
        int offset = 0;
        foreach (var value in positions)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(value), 0, buffer, offset, sizeof(float));
            offset += sizeof(float);
        }
        int indicesOffset = offset;
        foreach (var value in indices)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(value), 0, buffer, offset, sizeof(ushort));
            offset += sizeof(ushort);
        }
        int normalsOffset = offset;
        foreach (var value in normals)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(value), 0, buffer, offset, sizeof(float));
            offset += sizeof(float);
        }

        string encodedBuffer = Convert.ToBase64String(buffer);
        string gltfPath = Path.Combine(directory, "triangle_with_normal.gltf");

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "MeshNode" } ],
          "meshes": [
            {
              "primitives": [
                { "attributes": { "POSITION": 0, "NORMAL": 2 }, "indices": 1 }
              ]
            }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 36, "target": 34962 },
            { "buffer": 0, "byteOffset": {{indicesOffset}}, "byteLength": 6, "target": 34963 },
            { "buffer": 0, "byteOffset": {{normalsOffset}}, "byteLength": 36, "target": 34962 }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            {
              "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR",
              "max": [ 2 ], "min": [ 0 ]
            },
            {
              "bufferView": 2, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 0.0, 0.0, -1.0 ], "min": [ 0.0, 0.0, -1.0 ]
            }
          ]
        }
        """;

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    /// <summary>
    /// Three single-triangle meshes sharing one triangle buffer, each pointing at a different
    /// material so <see cref="Framework.Rendering.Models.RiggedModel.RiggedModelMesh.IsDoubleSided"/>,
    /// <c>AlphaCutoff</c> and <c>UseNearestFiltering</c> can be checked per combination.
    /// </summary>
    private static string CreateMaterialFlagsGltfProbe()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] buffer = CreateTriangleBuffer();
        string encodedBuffer = Convert.ToBase64String(buffer);
        string gltfPath = Path.Combine(directory, "material_flags.gltf");

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0, 1, 2 ] } ],
          "nodes": [
            { "mesh": 0, "name": "MaskedDoubleSidedNearestNode" },
            { "mesh": 1, "name": "OpaqueSingleSidedNode" },
            { "mesh": 2, "name": "LinearFilteredNode" }
          ],
          "meshes": [
            { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 0 } ] },
            { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 1 } ] },
            { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 2 } ] }
          ],
          "materials": [
            {
              "name": "MaskedDoubleSidedNearest",
              "doubleSided": true,
              "alphaMode": "MASK",
              "alphaCutoff": 0.5,
              "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } }
            },
            {
              "name": "OpaqueSingleSided"
            },
            {
              "name": "LinearFiltered",
              "pbrMetallicRoughness": { "baseColorTexture": { "index": 1 } }
            }
          ],
          "textures": [
            { "sampler": 0, "source": 0 },
            { "sampler": 1, "source": 0 }
          ],
          "samplers": [
            { "magFilter": 9728, "minFilter": 9728 },
            { "magFilter": 9729, "minFilter": 9729 }
          ],
          "images": [
            { "uri": "{{TinyPngDataUri}}" }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": 42 }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 36, "target": 34962 },
            { "buffer": 0, "byteOffset": 36, "byteLength": 6, "target": 34963 }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            {
              "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR",
              "max": [ 2 ], "min": [ 0 ]
            }
          ]
        }
        """;

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }
}
