using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The axes source of an anchor and the position track of a mesh: version 9 format, default and validation (ADR-0396).</summary>
public sealed class VisualEffectAnchorAxesFormatTests
{
    private const string ModelId = "11111111-1111-1111-1111-111111111111";
    private const string ParticleId = "22222222-2222-2222-2222-222222222222";

    private static string FullAxes(int version = 9) => $$"""
        {
          "id": "55555555-5555-5555-5555-555555555555",
          "name": "Axes",
          "type": "VisualEffectAsset",
          "version": {{version}},
          "schema_version": {{version}},
          "duration_seconds": 2.0,
          "bone_walks": {
            "hands": {
              "target": "$target",
              "law": "uniform",
              "bones": [ "Hand_L", "Hand_R" ]
            }
          },
          "elements": [
            {
              "type": "mesh",
              "model": "{{ModelId}}",
              "anchor": {
                "target": "$target",
                "bone": "Hand_L",
                "inherit_bone_rotation": true,
                "axes": "root",
                "offset_in_bone_space": true,
                "offset": { "x": 0.0, "y": 0.0, "z": 0.5 }
              }
            },
            {
              "type": "particles",
              "particle": "{{ParticleId}}",
              "anchor": {
                "target": "$target",
                "bone_walk": "hands",
                "inherit_bone_rotation": true,
                "axes": "root_yaw"
              }
            },
            {
              "type": "mesh",
              "model": "{{ModelId}}",
              "anchor": {
                "target": "$target",
                "axes": "root_yaw",
                "offset_in_bone_space": true
              }
            }
          ]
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

    private static VisualEffectAsset MeshWith(EffectAnchorData anchor)
    {
        var asset = new VisualEffectAsset { DurationSeconds = 1.0 };
        asset.Elements.Add(new VisualEffectMeshElement { ModelAssetId = Guid.Parse(ModelId), Anchor = anchor });
        return asset;
    }

    [Fact]
    public void FullAxes_AreReadAndWrittenBackAtVersion9()
    {
        VisualEffectAsset asset = Load(FullAxes());
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        Assert.Equal(EffectAnchorAxes.Root, ((VisualEffectMeshElement)asset.Elements[0]).Anchor!.Axes);
        Assert.Equal(EffectAnchorAxes.RootYaw, ((VisualEffectParticlesElement)asset.Elements[1]).Anchor!.Axes);
        Assert.Equal(EffectAnchorAxes.RootYaw, ((VisualEffectMeshElement)asset.Elements[2]).Anchor!.Axes);

        JObject saved = Save(asset);
        Assert.Equal(VisualEffectAsset.PlacementVersion, (int)saved["version"]!);
        Assert.Equal(VisualEffectAsset.PlacementVersion, (int)saved["schema_version"]!);
        Assert.True(JToken.DeepEquals(JObject.Parse(FullAxes()), saved), saved.ToString());

        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out JObject editorSaved));
        Assert.True(JToken.DeepEquals(saved, editorSaved));
    }

    [Fact]
    public void BoneAxes_AreTheDefaultAndAreNotWritten()
    {
        VisualEffectAsset asset = Load(FullAxes().Replace("\"axes\": \"root\"", "\"axes\": \"bone\"", StringComparison.Ordinal));
        EffectAnchorData anchor = ((VisualEffectMeshElement)asset.Elements[0]).Anchor!;
        Assert.Equal(EffectAnchorAxes.Bone, anchor.Axes);
        Assert.Null(Save(asset)["elements"]![0]!["anchor"]!["axes"]);

        var plain = new EffectAnchorData { Target = "Actor", Bone = "Hand", InheritBoneRotation = true };
        Assert.Equal(VisualEffectAsset.ExtendedAnchorVersion, (int)Save(MeshWith(plain))["version"]!);
    }

    [Theory]
    [InlineData(EffectAnchorAxes.Root)]
    [InlineData(EffectAnchorAxes.RootYaw)]
    public void AnAxesSource_WritesVersion9(EffectAnchorAxes axes)
    {
        var anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", OffsetInBoneSpace = true, Axes = axes };
        Assert.Equal(9, (int)Save(MeshWith(anchor))["version"]!);
    }

    [Fact]
    public void Version9Keys_AreRefusedUnderVersion8WithTheirPath()
    {
        VisualEffectValidationResult result = Load(FullAxes(version: 8)).Validate();
        AssertError(result, "elements[0].anchor.axes", "requires visual effect version 9");
        AssertError(result, "elements[1].anchor.axes", "requires visual effect version 9");
        AssertError(result, "elements[2].anchor.axes", "requires visual effect version 9");
    }

    [Fact]
    public void UnknownAxes_AreRefusedWithThePathOfTheKey()
    {
        VisualEffectValidationResult result = Load(FullAxes().Replace("\"axes\": \"root\"", "\"axes\": \"world\"", StringComparison.Ordinal)).Validate();
        AssertError(result, "elements[0].anchor.axes", "must be \"bone\", \"root\" or \"root_yaw\"");
    }

    [Theory]
    [InlineData(EffectAnchorAxes.Root)]
    [InlineData(EffectAnchorAxes.RootYaw)]
    public void Axes_WithoutAnAxisOption_HaveNoEffect(EffectAnchorAxes axes)
    {
        var anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", Axes = axes };
        AssertError(MeshWith(anchor).Validate(), "elements[0].anchor.axes", "has no effect without inherit_bone_rotation or offset_in_bone_space");
    }

    [Fact]
    public void RootAxes_WithoutABone_AreRefused_AndRootYawIsAllowed()
    {
        var root = new EffectAnchorData { Target = "Actor", InheritBoneRotation = true, Axes = EffectAnchorAxes.Root };
        AssertError(MeshWith(root).Validate(), "elements[0].anchor.axes", "root needs a bone or a bone walk");

        var yaw = new EffectAnchorData { Target = "Actor", InheritBoneRotation = true, Axes = EffectAnchorAxes.RootYaw };
        Assert.True(MeshWith(yaw).Validate().IsValid, string.Join("; ", MeshWith(yaw).Validate().Errors));
    }

    [Fact]
    public void Axes_AreRefusedOnATrail()
    {
        var asset = new VisualEffectAsset { DurationSeconds = 1.0 };
        asset.Elements.Add(new VisualEffectTrailElement
        {
            Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", Axes = EffectAnchorAxes.Root },
            Base = Vector3.Zero,
            Tip = Vector3.UnitY,
            SegmentLifetimeSeconds = 0.5,
        });
        AssertError(asset.Validate(), "elements[0].anchor.axes", "The base and the tip are in the axes of the bone");
        Assert.Equal(9, (int)Save(asset)["version"]!);
    }

    private static string PositionTrackJson(int version = 9, string type = "mesh", string source = "\"model\": \"" + ModelId + "\"") => $$"""
        {
          "id": "66666666-6666-6666-6666-666666666666",
          "name": "Pivot",
          "type": "VisualEffectAsset",
          "version": {{version}},
          "schema_version": {{version}},
          "duration_seconds": 1.0,
          "elements": [
            {
              "type": "{{type}}",
              {{source}},
              "anchor": { "position": { "x": 0.0, "y": 0.0, "z": 0.0 } },
              "tracks": {
                "position": {
                  "keys": [
                    { "t": 0.0, "v": { "x": 0.0, "y": 1.0, "z": 0.0 } },
                    { "t": 1.0, "v": { "x": 0.0, "y": 1.5, "z": 0.0 } }
                  ]
                }
              }
            }
          ]
        }
        """;

    [Fact]
    public void APositionTrack_IsReadAndWrittenBackAtVersion9()
    {
        VisualEffectAsset asset = Load(PositionTrackJson());
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        EffectTrack track = asset.Elements[0].FindTrack(VisualEffectProperty.Position)!;
        Assert.Equal(EffectTrackKind.Vector3, track.Kind);
        Assert.Equal(new Vector3(0f, 1.5f, 0f), new Vector3(track.Keys[1].Value.X, track.Keys[1].Value.Y, track.Keys[1].Value.Z));

        JObject saved = Save(asset);
        Assert.Equal(VisualEffectAsset.PlacementVersion, (int)saved["version"]!);
        Assert.True(JToken.DeepEquals(JObject.Parse(PositionTrackJson()), saved), saved.ToString());
    }

    [Fact]
    public void APositionTrack_IsRefusedUnderVersion8WithItsPath()
    {
        AssertError(Load(PositionTrackJson(version: 8)).Validate(), "elements[0].tracks.position", "requires visual effect version 9");
    }

    [Theory]
    [InlineData("particles", "\"particle\": \"" + ParticleId + "\"")]
    [InlineData("bound_meshes", "\"target\": \"$target\"")]
    public void APositionTrack_IsRefusedOnOtherElementsThanMeshes(string type, string source)
    {
        VisualEffectValidationResult result = Load(PositionTrackJson(type: type, source: source)).Validate();
        Assert.Contains(result.Errors, error => error.Message.Contains("cannot animate position", StringComparison.Ordinal));
    }

    [Fact]
    public void APositionTrack_IsRefusedOnATrail()
    {
        var asset = new VisualEffectAsset { DurationSeconds = 1.0 };
        var trail = new VisualEffectTrailElement
        {
            Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand" },
            Base = Vector3.Zero,
            Tip = Vector3.UnitY,
            SegmentLifetimeSeconds = 0.5,
        };
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0.0, Vector3.UnitY);
        trail.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, track));
        asset.Elements.Add(trail);
        Assert.Contains(asset.Validate().Errors, error => error.Message.Contains("cannot animate position", StringComparison.Ordinal));
        Assert.Equal(9, (int)Save(asset)["version"]!);
    }
}
