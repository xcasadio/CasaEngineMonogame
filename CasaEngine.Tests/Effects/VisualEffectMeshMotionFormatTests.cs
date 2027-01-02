using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The rotation track and the flipbook of a mesh element: version 6 format, defaults and validation (ADR-0384).</summary>
public sealed class VisualEffectMeshMotionFormatTests
{
    private const string ModelId = "11111111-1111-1111-1111-111111111111";

    private static string FullMesh(int version = 6) => $$"""
        {
          "id": "44444444-4444-4444-4444-444444444444",
          "name": "Crystal",
          "type": "VisualEffectAsset",
          "version": {{version}},
          "schema_version": {{version}},
          "duration_seconds": 2.0,
          "elements": [
            {
              "type": "mesh",
              "name": "Crystal",
              "model": "{{ModelId}}",
              "blend": "additive",
              "rotation_degrees": { "x": 10.0, "y": 20.0, "z": 30.0 },
              "anchor": { "target": "$target" },
              "flipbook": { "columns": 2, "rows": 4, "cells_per_page": 4, "frames_per_page": 8, "frames_per_second": 15.0, "start_frame": 3 },
              "tracks": {
                "rotation": {
                  "interpolation": "ease",
                  "scale_by": "turn",
                  "min": -720.0,
                  "max": 720.0,
                  "keys": [ { "t": 0.0, "v": { "x": 0.0, "y": 0.0, "z": 0.0 } }, { "t": 1.0, "v": { "x": 337.5, "y": 168.75, "z": 84.375 } } ]
                }
              }
            }
          ],
          "parameters": { "turn": 1.0 }
        }
        """;

    private static string OneMesh(string meshKeys, int version = 6) => $$"""
        {
          "id": "44444444-4444-4444-4444-444444444444", "name": "Crystal", "version": {{version}}, "duration_seconds": 1.0,
          "elements": [ { "type": "mesh", "model": "{{ModelId}}", "anchor": { "position": { "x": 0, "y": 0, "z": 0 } }, {{meshKeys}} } ]
        }
        """;

    private static VisualEffectAsset Load(string json)
    {
        var asset = new VisualEffectAsset();
        asset.Load(JObject.Parse(json));
        return asset;
    }

    private static JObject Save(VisualEffectAsset asset)
    {
        var node = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static void AssertError(VisualEffectValidationResult result, string path, string messagePart)
    {
        Assert.True(
            result.Errors.Any(error => error.Path == path && error.Message.Contains(messagePart, StringComparison.Ordinal)),
            $"No error at {path} with '{messagePart}': {string.Join("; ", result.Errors)}");
    }

    private static VisualEffectMeshElement ValidMesh() => new()
    {
        ModelAssetId = Guid.Parse(ModelId),
        Anchor = new EffectAnchorData { Position = Vector3.Zero },
    };

    private static VisualEffectAsset AssetWith(params VisualEffectElement[] elements)
    {
        var asset = new VisualEffectAsset { DurationSeconds = 1.0 };
        asset.Elements.AddRange(elements);
        return asset;
    }

    [Fact]
    public void FullMesh_IsReadAndWrittenBackAtVersion6()
    {
        VisualEffectAsset asset = Load(FullMesh());
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));

        var mesh = Assert.IsType<VisualEffectMeshElement>(Assert.Single(asset.Elements));
        VisualEffectMeshFlipbook flipbook = Assert.IsType<VisualEffectMeshFlipbook>(mesh.Flipbook);
        Assert.Equal(2, flipbook.Columns);
        Assert.Equal(4, flipbook.Rows);
        Assert.Equal(4, flipbook.CellsPerPage);
        Assert.Equal(8, flipbook.FramesPerPage);
        Assert.Equal(15.0, flipbook.FramesPerSecond);
        Assert.Equal(3, flipbook.StartFrame);
        EffectTrack rotation = Assert.IsType<EffectTrack>(mesh.FindTrack(VisualEffectProperty.Rotation));
        Assert.Equal(EffectTrackKind.Vector3, rotation.Kind);
        Assert.Equal(EffectTrackInterpolation.Ease, rotation.Interpolation);
        Assert.Equal(new Vector4(337.5f, 168.75f, 84.375f, 0f), rotation.Keys[1].Value);

        JObject saved = Save(asset);
        Assert.Equal(VisualEffectAsset.MeshMotionVersion, (int)saved["version"]!);
        Assert.Equal(VisualEffectAsset.MeshMotionVersion, (int)saved["schema_version"]!);
        Assert.True(JToken.DeepEquals(JObject.Parse(FullMesh()), saved), saved.ToString());

        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out JObject editorSaved));
        Assert.True(JToken.DeepEquals(saved, editorSaved));
    }

    [Fact]
    public void FlipbookDefaults_AreNotWritten()
    {
        VisualEffectAsset asset = Load(OneMesh("\"flipbook\": { \"columns\": 1, \"rows\": 1, \"start_frame\": 0, \"frames_per_second\": 12 }"));
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        var flipbook = ((VisualEffectMeshElement)asset.Elements[0]).Flipbook!;
        Assert.Null(flipbook.CellsPerPage);
        Assert.Null(flipbook.FramesPerPage);
        Assert.Equal(1, flipbook.EffectiveCellsPerPage);
        Assert.Equal(1, flipbook.EffectiveFramesPerPage);

        JObject written = (JObject)Save(asset)["elements"]![0]!["flipbook"]!;
        Assert.True(JToken.DeepEquals(new JObject { ["frames_per_second"] = 12.0 }, written), written.ToString());
    }

    [Fact]
    public void EffectiveCellsAndFramesPerPage_DefaultToTheWholeAtlasThenToTheCells()
    {
        var flipbook = new VisualEffectMeshFlipbook { Columns = 2, Rows = 4, FramesPerSecond = 15.0 };
        Assert.Equal(8, flipbook.CellCount);
        Assert.Equal(8, flipbook.EffectiveCellsPerPage);
        Assert.Equal(8, flipbook.EffectiveFramesPerPage);

        flipbook.CellsPerPage = 4;
        Assert.Equal(4, flipbook.EffectiveFramesPerPage);
        flipbook.FramesPerPage = 8;
        Assert.Equal(8, flipbook.EffectiveFramesPerPage);
    }

    [Fact]
    public void EffectWithoutRotationOrFlipbook_KeepsItsVersion()
    {
        var asset = AssetWith(ValidMesh());
        Assert.Equal(VisualEffectAsset.LegacyWriteVersion, (int)Save(asset)["version"]!);

        var withFlipbook = AssetWith(new VisualEffectMeshElement
        {
            ModelAssetId = Guid.Parse(ModelId),
            Anchor = new EffectAnchorData { Position = Vector3.Zero },
            Flipbook = new VisualEffectMeshFlipbook { FramesPerSecond = 10.0 },
        });
        Assert.Equal(6, (int)Save(withFlipbook)["version"]!);

        VisualEffectMeshElement turning = ValidMesh();
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0.0, Vector3.Zero);
        turning.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, track));
        Assert.Equal(6, (int)Save(AssetWith(turning))["version"]!);
    }

    [Fact]
    public void Version6Keys_AreRefusedUnderVersion5WithTheirPath()
    {
        VisualEffectValidationResult result = Load(FullMesh(version: 5)).Validate();
        AssertError(result, "elements[0].tracks.rotation", "requires visual effect version 6");
        AssertError(result, "elements[0].flipbook", "requires visual effect version 6");
    }

    // The number belongs to a feature this engine does not have: a key it does not know would be lost without a message.
    [Fact]
    public void TheVersionOfAnotherFeature_IsRefusedWithItsReason()
    {
        const int version = 13;
        Assert.False(VisualEffectAssetJsonSerializer.CanMigrate(version));
        string message = Assert.Throws<InvalidOperationException>(() => Load(FullMesh(version: version))).Message;
        Assert.Contains($"version {version} is not supported", message, StringComparison.Ordinal);
        Assert.Contains("a feature this engine does not have", message, StringComparison.Ordinal);
        Assert.Contains("up to 12 and from 14 to 18", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Version19_IsNewerThanTheReader()
    {
        Assert.True(VisualEffectAssetJsonSerializer.CanMigrate(9));
        Assert.True(VisualEffectAssetJsonSerializer.CanMigrate(14));
        Assert.True(VisualEffectAssetJsonSerializer.CanMigrate(15));
        Assert.True(VisualEffectAssetJsonSerializer.CanMigrate(16));
        Assert.True(VisualEffectAssetJsonSerializer.CanMigrate(17));
        Assert.True(VisualEffectAssetJsonSerializer.CanMigrate(18));
        Assert.False(VisualEffectAssetJsonSerializer.CanMigrate(19));
        Assert.Contains("supported version 18", Assert.Throws<InvalidOperationException>(() => Load(FullMesh(version: 19))).Message);
    }

    [Fact]
    public void RotationTrack_IsAllowedOnMeshesOnly()
    {
        Assert.True(VisualEffectProperties.IsAllowed(VisualEffectElementType.Mesh, VisualEffectProperty.Rotation));
        Assert.False(VisualEffectProperties.IsAllowed(VisualEffectElementType.Particles, VisualEffectProperty.Rotation));
        Assert.False(VisualEffectProperties.IsAllowed(VisualEffectElementType.BoundMeshes, VisualEffectProperty.Rotation));
        Assert.False(VisualEffectProperties.IsAllowed(VisualEffectElementType.Trail, VisualEffectProperty.Rotation));
        Assert.Equal("rotation", VisualEffectProperties.GetName(VisualEffectProperty.Rotation));
        Assert.Equal(EffectTrackKind.Vector3, VisualEffectProperties.GetFixedKind(VisualEffectProperty.Rotation));

        const string rotation = "\"tracks\": { \"rotation\": { \"keys\": [ { \"t\": 0, \"v\": { \"x\": 0, \"y\": 0, \"z\": 0 } } ] } }";
        string json = $$"""
            {
              "id": "44444444-4444-4444-4444-444444444444", "name": "E", "version": 6, "duration_seconds": 1.0,
              "elements": [
                { "type": "particles", "particle": "{{ModelId}}", {{rotation}} },
                { "type": "bound_meshes", "target": "Actor", {{rotation}} }
              ]
            }
            """;
        VisualEffectValidationResult result = Load(json).Validate();
        AssertError(result, "elements[0].tracks.rotation", "a particles element cannot animate rotation");
        AssertError(result, "elements[1].tracks.rotation", "a bound_meshes element cannot animate rotation");
    }

    [Fact]
    public void RotationTrack_HoldsVectorsOnly()
    {
        VisualEffectValidationResult result = Load(OneMesh("\"tracks\": { \"rotation\": { \"keys\": [ { \"t\": 0, \"v\": 90 } ] } }")).Validate();
        AssertError(result, "elements[0].tracks.rotation.keys[0].v", "three finite numbers");
    }

    [Theory]
    [InlineData("\"flipbook\": { }", "flipbook.frames_per_second", "is missing")]
    [InlineData("\"flipbook\": { \"frames_per_second\": 0 }", "flipbook.frames_per_second", "greater than zero")]
    [InlineData("\"flipbook\": { \"frames_per_second\": -2 }", "flipbook.frames_per_second", "greater than zero")]
    [InlineData("\"flipbook\": { \"frames_per_second\": 10, \"columns\": 0 }", "flipbook.columns", "greater than zero")]
    [InlineData("\"flipbook\": { \"frames_per_second\": 10, \"rows\": -1 }", "flipbook.rows", "greater than zero")]
    [InlineData("\"flipbook\": { \"frames_per_second\": 10, \"columns\": 2, \"rows\": 4, \"cells_per_page\": 3 }", "flipbook.cells_per_page", "does not divide columns × rows (8)")]
    [InlineData("\"flipbook\": { \"frames_per_second\": 10, \"cells_per_page\": 0 }", "flipbook.cells_per_page", "greater than zero")]
    [InlineData("\"flipbook\": { \"frames_per_second\": 10, \"frames_per_page\": 0 }", "flipbook.frames_per_page", "greater than zero")]
    [InlineData("\"flipbook\": { \"frames_per_second\": 10, \"start_frame\": -1 }", "flipbook.start_frame", "zero or more")]
    [InlineData("\"flipbook\": { \"frames_per_second\": 10, \"columns\": 1.5 }", "flipbook.columns", "must be an integer")]
    [InlineData("\"flipbook\": { \"frames_per_second\": 10, \"page\": 2 }", "flipbook.page", "is not supported in a flipbook")]
    [InlineData("\"flipbook\": { \"frames_per_second\": 10, \"columns\": 65536, \"rows\": 65536 }", "flipbook", "more cells than an atlas can have")]
    [InlineData("\"flipbook\": 3", "flipbook", "must be an object")]
    public void InvalidFlipbook_IsReportedWithThePathOfTheKey(string keys, string path, string message)
    {
        AssertError(Load(OneMesh(keys)).Validate(), $"elements[0].{path}", message);
    }

    [Fact]
    public void FlipbookOfFourCellsPerPage_IsValidOnAGridOfEight()
    {
        VisualEffectAsset asset = Load(OneMesh("\"flipbook\": { \"columns\": 2, \"rows\": 4, \"cells_per_page\": 4, \"frames_per_second\": 15 }"));
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
    }
}
