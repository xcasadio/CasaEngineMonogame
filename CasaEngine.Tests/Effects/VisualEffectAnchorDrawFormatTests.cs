using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>Anchors on the rigid axes of the target root and bone walks: version 7 format, defaults and validation (ADR-0385).</summary>
public sealed class VisualEffectAnchorDrawFormatTests
{
    private const string ModelId = "11111111-1111-1111-1111-111111111111";
    private const string ParticleId = "22222222-2222-2222-2222-222222222222";

    private static string FullAnchors(int version = 7) => $$"""
        {
          "id": "55555555-5555-5555-5555-555555555555",
          "name": "Anchors",
          "type": "VisualEffectAsset",
          "version": {{version}},
          "schema_version": {{version}},
          "duration_seconds": 2.0,
          "bone_walks": {
            "sparks": {
              "target": "$target",
              "law": "walk",
              "step_min": 2,
              "step_max": 16,
              "initial": 3
            },
            "hands": {
              "target": "$target",
              "child_path": "Body",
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
                "inherit_bone_rotation": true,
                "offset_in_bone_space": true,
                "offset": { "x": 0.0, "y": 0.0, "z": 1.5 }
              }
            },
            {
              "type": "particles",
              "particle": "{{ParticleId}}",
              "anchor": {
                "target": "$target",
                "bone_walk": "sparks",
                "bone_pose_sample": "step_start",
                "inherit_bone_rotation": true,
                "follow": false
              }
            },
            {
              "type": "mesh",
              "model": "{{ModelId}}",
              "anchor": {
                "target": "$target",
                "child_path": "Body",
                "bone_walk": "hands"
              }
            }
          ]
        }
        """;

    private static string WithWalk(string walkKeys, string anchorKeys = "\"bone_walk\": \"w\"", int version = 7) => $$"""
        {
          "id": "55555555-5555-5555-5555-555555555555", "name": "Anchors", "version": {{version}}, "duration_seconds": 1.0,
          "bone_walks": { "w": { "target": "Actor", {{walkKeys}} } },
          "elements": [ { "type": "particles", "particle": "{{ParticleId}}", "anchor": { "target": "Actor", {{anchorKeys}} } } ]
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

    private static VisualEffectAsset AssetWith(EffectAnchorData anchor)
    {
        var asset = new VisualEffectAsset { DurationSeconds = 1.0 };
        asset.Elements.Add(new VisualEffectMeshElement { ModelAssetId = Guid.Parse(ModelId), Anchor = anchor });
        return asset;
    }

    [Fact]
    public void FullAnchors_AreReadAndWrittenBackAtVersion7()
    {
        VisualEffectAsset asset = Load(FullAnchors());
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));

        Assert.Equal(2, asset.BoneWalks.Count);
        VisualEffectBoneWalk sparks = asset.BoneWalks[0];
        Assert.Equal("sparks", sparks.Name);
        Assert.Equal("$target", sparks.Target);
        Assert.Null(sparks.ChildPath);
        Assert.Equal(VisualEffectBoneWalkLaw.Walk, sparks.Law);
        Assert.Equal(2, sparks.StepMin);
        Assert.Equal(16, sparks.StepMax);
        Assert.Equal(3, sparks.Initial);
        Assert.Null(sparks.Bones);
        VisualEffectBoneWalk hands = asset.BoneWalks[1];
        Assert.Equal("Body", hands.ChildPath);
        Assert.Equal(VisualEffectBoneWalkLaw.Uniform, hands.Law);
        Assert.Equal(["Hand_L", "Hand_R"], hands.Bones!);

        EffectAnchorData root = ((VisualEffectMeshElement)asset.Elements[0]).Anchor!;
        Assert.True(root.UsesRootAxes);
        Assert.Null(root.Bone);
        EffectAnchorData drawn = ((VisualEffectParticlesElement)asset.Elements[1]).Anchor!;
        Assert.Equal("sparks", drawn.BoneWalk);
        Assert.False(drawn.UsesRootAxes);
        Assert.Equal(EffectBonePoseSample.StepStart, drawn.BonePoseSample);

        JObject saved = Save(asset);
        Assert.Equal(VisualEffectAsset.AnchorDrawVersion, (int)saved["version"]!);
        Assert.Equal(VisualEffectAsset.AnchorDrawVersion, (int)saved["schema_version"]!);
        Assert.True(JToken.DeepEquals(JObject.Parse(FullAnchors()), saved), saved.ToString());

        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out JObject editorSaved));
        Assert.True(JToken.DeepEquals(saved, editorSaved));
    }

    [Fact]
    public void BoneWalkDefaults_AreNotWritten()
    {
        VisualEffectAsset asset = Load(WithWalk("\"law\": \"walk\", \"step_min\": 1, \"step_max\": 4, \"initial\": 0, \"bones\": \"skin\""));
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        VisualEffectBoneWalk walk = Assert.Single(asset.BoneWalks);
        Assert.Equal(VisualEffectBoneWalk.DefaultStepMin, walk.StepMin);
        Assert.Equal(0, walk.Initial);
        Assert.Null(walk.Bones);

        JObject written = (JObject)Save(asset)["bone_walks"]!["w"]!;
        var expected = new JObject { ["target"] = "Actor", ["law"] = "walk", ["step_max"] = 4 };
        Assert.True(JToken.DeepEquals(expected, written), written.ToString());
    }

    [Fact]
    public void EffectWithoutTheAdditions_KeepsItsVersion()
    {
        Assert.Equal(VisualEffectAsset.LegacyWriteVersion, (int)Save(AssetWith(new EffectAnchorData { Target = "Actor", Bone = "Hand" }))["version"]!);
        Assert.Equal(
            VisualEffectAsset.ExtendedAnchorVersion,
            (int)Save(AssetWith(new EffectAnchorData { Target = "Actor", Bone = "Hand", InheritBoneRotation = true }))["version"]!);

        Assert.Equal(7, (int)Save(AssetWith(new EffectAnchorData { Target = "Actor", OffsetInBoneSpace = true }))["version"]!);
        Assert.Equal(7, (int)Save(AssetWith(new EffectAnchorData { Target = "Actor", InheritBoneRotation = true }))["version"]!);
        Assert.Equal(7, (int)Save(AssetWith(new EffectAnchorData { Target = "Actor", BoneWalk = "w" }))["version"]!);

        VisualEffectAsset walkOnly = AssetWith(new EffectAnchorData { Position = Vector3.Zero });
        walkOnly.BoneWalks.Add(new VisualEffectBoneWalk { Name = "w", Target = "Actor", StepMax = 2 });
        Assert.Equal(7, (int)Save(walkOnly)["version"]!);
    }

    [Fact]
    public void Version7Keys_AreRefusedUnderVersion6WithTheirPath()
    {
        VisualEffectValidationResult result = Load(FullAnchors(version: 6)).Validate();
        AssertError(result, "bone_walks", "requires visual effect version 7");
        AssertError(result, "elements[0].anchor", "without a bone require visual effect version 7");
        AssertError(result, "elements[1].anchor.bone_walk", "requires visual effect version 7");
        AssertError(result, "elements[2].anchor.bone_walk", "requires visual effect version 7");
    }

    [Fact]
    public void RootAxes_NeedASingleTarget()
    {
        VisualEffectValidationResult fixedPosition = AssetWith(new EffectAnchorData { Position = Vector3.Zero, InheritBoneRotation = true }).Validate();
        AssertError(fixedPosition, "elements[0].anchor", "need a single target, with or without a bone");

        var several = new EffectAnchorData { OffsetInBoneSpace = true };
        several.Targets.Add("A");
        several.Targets.Add("B");
        AssertError(AssetWith(several).Validate(), "elements[0].anchor", "need a single target");

        Assert.True(AssetWith(new EffectAnchorData { Target = "Actor", InheritBoneRotation = true }).Validate().IsValid);
        Assert.True(AssetWith(new EffectAnchorData { Target = "Actor", ChildPath = "Body", OffsetInBoneSpace = true }).Validate().IsValid);
    }

    public static TheoryData<string, string, string> RefusedWalks => new()
    {
        { "\"step_max\": 4", "bone_walks.w.law", "must be \"uniform\" or \"walk\"" },
        { "\"law\": \"random\", \"step_max\": 4", "bone_walks.w.law", "must be \"uniform\" or \"walk\"" },
        { "\"law\": \"walk\"", "bone_walks.w.step_max", "is required by the walk law" },
        { "\"law\": \"walk\", \"step_min\": 5, \"step_max\": 4", "bone_walks.w.step_max", "must be step_min (5) or more" },
        { "\"law\": \"walk\", \"step_min\": -1, \"step_max\": 4", "bone_walks.w.step_min", "must be 0 or more" },
        { "\"law\": \"walk\", \"step_max\": 4, \"initial\": -2", "bone_walks.w.initial", "must be 0 or more" },
        { "\"law\": \"walk\", \"step_max\": 1.5", "bone_walks.w.step_max", "must be an integer" },
        { "\"law\": \"uniform\", \"step_max\": 4", "bone_walks.w.step_max", "is only used by the walk law" },
        { "\"law\": \"uniform\", \"step_min\": 2", "bone_walks.w.step_min", "is only used by the walk law" },
        { "\"law\": \"uniform\", \"initial\": 2", "bone_walks.w.initial", "is only used by the walk law" },
        { "\"law\": \"uniform\", \"bones\": []", "bone_walks.w.bones", "must name at least one joint, or be omitted for the skeleton bones of the skin" },
        { "\"law\": \"uniform\", \"bones\": [ \"Hand\", \"Hand\" ]", "bone_walks.w.bones[1]", "is listed twice" },
        { "\"law\": \"uniform\", \"bones\": [ \" \" ]", "bone_walks.w.bones[0]", "must name a joint" },
        { "\"law\": \"uniform\", \"bones\": \"all\"", "bone_walks.w.bones", "must be \"skin\" or an array of joint names" },
        { "\"law\": \"uniform\", \"seed\": 3", "bone_walks.w.seed", "is not supported in a bone walk" },
        { "\"law\": \"uniform\", \"child_path\": \"a//b\"", "bone_walks.w.child_path", "non-empty child names" },
    };

    [Theory]
    [MemberData(nameof(RefusedWalks))]
    public void BoneWalk_IsValidatedWithThePathOfTheKey(string walkKeys, string path, string message)
    {
        AssertError(Load(WithWalk(walkKeys)).Validate(), path, message);
    }

    [Fact]
    public void BoneWalk_NeedsATargetAndAName()
    {
        var asset = AssetWith(new EffectAnchorData { Position = Vector3.Zero });
        asset.BoneWalks.Add(new VisualEffectBoneWalk { Name = " ", Target = "Actor", StepMax = 1 });
        asset.BoneWalks.Add(new VisualEffectBoneWalk { Name = "w", Target = string.Empty, StepMax = 1 });
        asset.BoneWalks.Add(new VisualEffectBoneWalk { Name = "w", Target = "Actor", StepMax = 1 });
        VisualEffectValidationResult result = asset.Validate();
        AssertError(result, "bone_walks. ", "needs a name");
        AssertError(result, "bone_walks.w.target", "must not be empty");
        AssertError(result, "bone_walks.w", "names another bone walk too");
    }

    public static TheoryData<string, string, string> RefusedAnchors => new()
    {
        { "\"bone\": \"Hand\", \"bone_walk\": \"w\"", "elements[0].anchor.bone_walk", "bone and bone_walk are exclusive" },
        { "\"bone_walk\": \"other\"", "elements[0].anchor.bone_walk", "'other' names no bone walk of the effect" },
        { "\"child_path\": \"Body\", \"bone_walk\": \"w\"", "elements[0].anchor.bone_walk", "must be those of the bone walk 'w'" },
        { "\"bone_walk\": \"w\", \"targets\": [ \"Actor\" ]", "elements[0].anchor.bone_walk", "needs a single target" },
    };

    [Theory]
    [MemberData(nameof(RefusedAnchors))]
    public void AnchorThatNamesABoneWalk_IsValidated(string anchorKeys, string path, string message)
    {
        AssertError(Load(WithWalk("\"law\": \"walk\", \"step_max\": 2", anchorKeys)).Validate(), path, message);
    }

    [Fact]
    public void AnchorTargetThatDiffersFromTheWalk_IsRefused()
    {
        string json = WithWalk("\"law\": \"walk\", \"step_max\": 2").Replace("\"target\": \"Actor\", \"bone_walk\"", "\"target\": \"Other\", \"bone_walk\"", StringComparison.Ordinal);
        AssertError(Load(json).Validate(), "elements[0].anchor.bone_walk", "must be those of the bone walk 'w'");
    }

    [Fact]
    public void BoneWalk_IsRefusedOnTrailsAndVelocityFrames()
    {
        string json = """
            {
              "id": "55555555-5555-5555-5555-555555555555", "name": "Anchors", "version": 7, "duration_seconds": 1.0,
              "bone_walks": { "w": { "target": "Actor", "law": "walk", "step_max": 2 } },
              "elements": [
                { "type": "trail", "anchor": { "target": "Actor", "bone_walk": "w" }, "base": { "x": 0, "y": 0, "z": 0 },
                  "tip": { "x": 0, "y": 1, "z": 0 }, "segment_lifetime_seconds": 0.1 },
                { "type": "particles", "particle": "22222222-2222-2222-2222-222222222222",
                  "velocity_frame": { "target": "Actor", "bone_walk": "w" } }
              ]
            }
            """;
        VisualEffectValidationResult result = Load(json).Validate();
        AssertError(result, "elements[0].anchor.bone_walk", "is not supported in the anchor of a trail element");
        AssertError(result, "elements[1].velocity_frame.bone_walk", "is not supported in a velocity_frame");

        var trail = new VisualEffectTrailElement
        {
            Anchor = new EffectAnchorData { Target = "Actor", BoneWalk = "w" },
            Tip = Vector3.UnitY,
            SegmentLifetimeSeconds = 0.1,
        };
        var asset = new VisualEffectAsset { DurationSeconds = 1.0 };
        asset.Elements.Add(trail);
        AssertError(asset.Validate(), "elements[0].anchor.bone_walk", "is not supported in the anchor of a trail element");
    }

    [Fact]
    public void StepStart_AcceptsABoneWalkInPlaceOfABone()
    {
        Assert.True(Load(WithWalk("\"law\": \"walk\", \"step_max\": 2", "\"bone_walk\": \"w\", \"bone_pose_sample\": \"step_start\"")).Validate().IsValid);
        AssertError(
            Load(WithWalk("\"law\": \"walk\", \"step_max\": 2", "\"bone_pose_sample\": \"step_start\"")).Validate(),
            "elements[0].anchor.bone_pose_sample",
            "a named bone or a bone walk");
    }
}
