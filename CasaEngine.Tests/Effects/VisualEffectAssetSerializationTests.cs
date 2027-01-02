using CasaEngine.Tests.Particles;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Engine.Environment;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The visual effect asset: JSON round trip, named validation errors, loader and catalog (ADR-0351 P1 to P4, P6).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectAssetSerializationTests
{
    private static readonly Guid ModelId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ParticleId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static EffectTrack Number(EffectTrackInterpolation interpolation, params (double Time, float Value)[] keys)
    {
        var track = new EffectTrack(EffectTrackKind.Number, interpolation);
        foreach ((double time, float value) in keys)
        {
            track.AddNumberKey(time, value);
        }

        return track;
    }

    private static VisualEffectAsset BuildFullAsset()
    {
        var asset = new VisualEffectAsset
        {
            Name = "Crystal burst",
            DurationSeconds = 14.0 / 15.0,
            Seed = 42u,
        };
        asset.Parameters.Add(new VisualEffectParameter("size", 1.5f));
        asset.Parameters.Add(new VisualEffectParameter("lift", 0.25f));
        asset.Parameters.Add(new VisualEffectParameter("push", 0f));

        var mesh = new VisualEffectMeshElement
        {
            Name = "Column",
            ModelAssetId = ModelId,
            Blend = RiggedMaterialBlendMode.Additive,
            DoubleSided = true,
            RotationDegrees = new Vector3(0f, 90f, 0f),
            StartSeconds = 0.0,
            EndSeconds = 13.0 / 15.0,
            Anchor = new EffectAnchorData
            {
                Target = "$hero",
                Bone = "head",
                Offset = new Vector3(0f, 1f, 0f),
                Follow = false,
            },
        };
        mesh.Anchor.OffsetScaleParameters.AddRange(new[] { "size", "size", "size" });
        mesh.Anchor.OffsetTurnParameter = "push";
        mesh.Anchor.OffsetAddParameters.AddRange(new[] { "lift", "lift", "lift" });

        EffectTrack scale = Number(EffectTrackInterpolation.Ease, (0.0, 0f), (13.0 / 15.0, 3f));
        scale.ScaleByParameter = "size";
        scale.Min = 0f;
        scale.Max = 10f;
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, scale));

        var color = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Step);
        color.AddVectorKey(0.0, new Vector3(1f, 0.5f, 0.25f));
        color.AddVectorKey(1.0 / 15.0, new Vector3(0.1f, 0.2f, 0.3f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, color));

        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, Number(EffectTrackInterpolation.Linear, (0.0, 1f), (13.0 / 15.0, 0f))));

        var blend = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
        blend.AddEnumKey(0.0, (int)RiggedMaterialBlendMode.Additive);
        blend.AddEnumKey(0.5, (int)RiggedMaterialBlendMode.Subtractive);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Blend, blend));
        asset.Elements.Add(mesh);

        var particles = new VisualEffectParticlesElement
        {
            Name = "Sparks",
            ParticleAssetId = ParticleId,
            StartSeconds = 2.0 / 15.0,
            CameraOffsetParameter = "lift",
            Anchor = new EffectAnchorData { Position = new Vector3(1f, 2f, 3f) },
        };
        var scaleVector = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        scaleVector.AddVectorKey(0.0, new Vector3(1f, 1f, 1f));
        scaleVector.AddVectorKey(0.5, new Vector3(2f, 3f, 4f));
        particles.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, scaleVector));
        asset.Elements.Add(particles);

        var bound = new VisualEffectBoundMeshesElement
        {
            Name = "Fade",
            Target = "$hero",
            ComponentNameFilter = "Body",
            KeepAtEnd = true,
            EndSeconds = 14.0 / 15.0,
        };
        var tint = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Step);
        tint.AddVectorKey(0.0, new Vector3(1f, 0f, 0f));
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintColor, tint));
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (0.5, 1f))));
        var layering = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
        layering.AddEnumKey(0.0, (int)SkinnedBlendLayering.NearestLayer);
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Layering, layering));
        var visible = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Step);
        visible.AddBooleanKey(0.0, true);
        visible.AddBooleanKey(13.0 / 15.0, false);
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, visible));
        asset.Elements.Add(bound);

        return asset;
    }

    private static JObject Save(VisualEffectAsset asset)
    {
        var node = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static VisualEffectAsset LoadText(string json)
    {
        var asset = new VisualEffectAsset();
        asset.Load(JObject.Parse(json));
        return asset;
    }

    private static VisualEffectAsset LoadOneElement(string elements)
    {
        return LoadText($$"""
            {
              "id": "{{Guid.NewGuid()}}", "name": "test", "version": 1, "duration_seconds": 1.0,
              "parameters": { "size": 1.0 },
              "elements": [ {{elements}} ]
            }
            """);
    }

    private static void AssertError(VisualEffectValidationResult result, string path, string messagePart)
    {
        Assert.Contains(result.Errors, error => error.Path == path && error.Message.Contains(messagePart, StringComparison.Ordinal));
    }

    [Fact]
    public void ChildPaths_RoundTripAndAreOptional()
    {
        VisualEffectAsset asset = BuildFullAsset();
        ((VisualEffectMeshElement)asset.Elements[0]).Anchor!.ChildPath = "Rig/Lamp";
        ((VisualEffectBoundMeshesElement)asset.Elements[2]).ChildPath = "Rig/Body";
        JObject first = Save(asset);
        var loaded = new VisualEffectAsset();
        loaded.Load(first);

        Assert.True(loaded.Validate().IsValid);
        Assert.Equal("Rig/Lamp", ((VisualEffectMeshElement)loaded.Elements[0]).Anchor!.ChildPath);
        Assert.Equal("Rig/Body", ((VisualEffectBoundMeshesElement)loaded.Elements[2]).ChildPath);
        Assert.True(JToken.DeepEquals(first, Save(loaded)));
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"Rig//Lamp\"")]
    [InlineData("\"Rig/../Lamp\"")]
    [InlineData("\"Rig/ /Lamp\"")]
    [InlineData("null")]
    [InlineData("12")]
    public void ChildPaths_InvalidValuesAreRejected(string value)
    {
        VisualEffectAsset bound = LoadOneElement($$"""{"type":"bound_meshes","target":"hero","child_path":{{value}}}""");
        VisualEffectAsset anchor = LoadOneElement($"{{\"type\":\"mesh\",\"model\":\"{ModelId}\",\"anchor\":{{\"target\":\"hero\",\"child_path\":{value}}}}}");
        Assert.Contains(bound.Validate().Errors, e => e.Path == "elements[0].child_path");
        Assert.Contains(anchor.Validate().Errors, e => e.Path == "elements[0].anchor.child_path");
    }

    [Fact]
    public void ChildPath_RequiresASingleTarget()
    {
        VisualEffectAsset effect = LoadOneElement($"{{\"type\":\"mesh\",\"model\":\"{ModelId}\",\"anchor\":{{\"position\":{{\"x\":0,\"y\":0,\"z\":0}},\"child_path\":\"Rig\"}}}}");
        Assert.Contains(effect.Validate().Errors, e => e.Path == "elements[0].anchor.child_path");
    }

    [Fact]
    public void FullAsset_IsValid()
    {
        VisualEffectValidationResult result = BuildFullAsset().Validate();

        Assert.True(result.IsValid, string.Join("; ", result.Errors.Select(error => $"{error.Path}: {error.Message}")));
    }

    [Fact]
    public void SaveLoadSave_WritesTheSameJsonAndKeepsEveryField()
    {
        VisualEffectAsset asset = BuildFullAsset();
        JObject first = Save(asset);

        // Through text, as a file would: the written file must read back to what it was.
        var loaded = new VisualEffectAsset();
        loaded.Load(JObject.Parse(first.ToString(Formatting.Indented)));
        JObject second = Save(loaded);

        Assert.True(JToken.DeepEquals(first, second), first + Environment.NewLine + second);
        Assert.Empty(loaded.LoadErrors);
        Assert.Equal(asset.Id, loaded.Id);
        Assert.Equal("Crystal burst", loaded.Name);
        Assert.Equal(14.0 / 15.0, loaded.DurationSeconds);
        Assert.Equal(42u, loaded.Seed);
        Assert.Equal(3, loaded.Parameters.Count);
        Assert.Equal(1.5f, loaded.Parameters[0].DefaultValue);

        var mesh = Assert.IsType<VisualEffectMeshElement>(loaded.Elements[0]);
        Assert.Equal(ModelId, mesh.ModelAssetId);
        Assert.Equal(RiggedMaterialBlendMode.Additive, mesh.Blend);
        Assert.True(mesh.DoubleSided);
        Assert.Equal(new Vector3(0f, 90f, 0f), mesh.RotationDegrees);
        Assert.Equal(13.0 / 15.0, mesh.EndSeconds);
        Assert.NotNull(mesh.Anchor);
        Assert.Equal("$hero", mesh.Anchor.Target);
        Assert.Equal("head", mesh.Anchor.Bone);
        Assert.False(mesh.Anchor.Follow);
        Assert.Equal(new[] { "size", "size", "size" }, mesh.Anchor.OffsetScaleParameters);
        Assert.Equal("push", mesh.Anchor.OffsetTurnParameter);
        EffectTrack scale = mesh.FindTrack(VisualEffectProperty.Scale)!;
        Assert.Equal(EffectTrackKind.Number, scale.Kind);
        Assert.Equal(EffectTrackInterpolation.Ease, scale.Interpolation);
        Assert.Equal("size", scale.ScaleByParameter);
        Assert.Equal(0f, scale.Min);
        Assert.Equal(10f, scale.Max);
        Assert.Equal(2, scale.KeyCount);
        Assert.Equal(EffectTrackKind.Color, mesh.FindTrack(VisualEffectProperty.Color)!.Kind);
        Assert.Equal(EffectTrackInterpolation.Step, mesh.FindTrack(VisualEffectProperty.Color)!.Interpolation);
        EffectTrack blend = mesh.FindTrack(VisualEffectProperty.Blend)!;
        Assert.Equal((float)RiggedMaterialBlendMode.Subtractive, blend.Keys[1].Value.X);

        var particles = Assert.IsType<VisualEffectParticlesElement>(loaded.Elements[1]);
        Assert.Equal(ParticleId, particles.ParticleAssetId);
        Assert.Equal("lift", particles.CameraOffsetParameter);
        Assert.Equal(new Vector3(1f, 2f, 3f), particles.Anchor!.Position);
        Assert.Equal(EffectTrackKind.Vector3, particles.FindTrack(VisualEffectProperty.Scale)!.Kind);

        var bound = Assert.IsType<VisualEffectBoundMeshesElement>(loaded.Elements[2]);
        Assert.Equal("$hero", bound.Target);
        Assert.Equal("Body", bound.ComponentNameFilter);
        Assert.True(bound.KeepAtEnd);
        Assert.Equal((float)SkinnedBlendLayering.NearestLayer, bound.FindTrack(VisualEffectProperty.Layering)!.Keys[0].Value.X);
        Assert.False(bound.FindTrack(VisualEffectProperty.Visible)!.EvaluateBoolean(13.0 / 15.0));
    }

    [Fact]
    public void Save_DoesNotWriteDefaultValues()
    {
        var asset = new VisualEffectAsset { DurationSeconds = 2.0 };
        var mesh = new VisualEffectMeshElement { ModelAssetId = ModelId };
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, Number(EffectTrackInterpolation.Linear, (0.0, 1f))));
        asset.Elements.Add(mesh);
        asset.Elements.Add(new VisualEffectParticlesElement { ParticleAssetId = ParticleId, Anchor = new EffectAnchorData { Target = "hero" } });
        asset.Elements.Add(new VisualEffectBoundMeshesElement { Target = "hero" });

        JObject node = Save(asset);

        Assert.Null(node["seed"]);
        Assert.Null(node["parameters"]);
        var meshNode = (JObject)node["elements"]![0]!;
        Assert.Equal(new[] { "type", "model", "tracks" }, meshNode.Properties().Select(property => property.Name).ToArray());
        var opacity = (JObject)meshNode["tracks"]!["opacity"]!;
        Assert.Equal(new[] { "keys" }, opacity.Properties().Select(property => property.Name).ToArray());
        var anchor = (JObject)node["elements"]![1]!["anchor"]!;
        Assert.Equal(new[] { "target" }, anchor.Properties().Select(property => property.Name).ToArray());
        var boundNode = (JObject)node["elements"]![2]!;
        Assert.Equal(new[] { "type", "target" }, boundNode.Properties().Select(property => property.Name).ToArray());
    }

    [Fact]
    public void Load_MinimalFileTakesTheDefaults()
    {
        VisualEffectAsset asset = LoadText($$"""{ "id": "{{Guid.NewGuid()}}", "name": "empty" }""");

        Assert.Equal(1.0, asset.DurationSeconds);
        Assert.Equal(VisualEffectAsset.DefaultSeed, asset.Seed);
        Assert.Empty(asset.Elements);
        Assert.Empty(asset.LoadErrors);
        AssertError(asset.Validate(), "elements", "at least one element");
    }

    [Fact]
    public void Load_NewerVersionThrows()
    {
        var node = new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "future", ["version"] = VisualEffectAsset.CurrentVersion + 1 };

        Assert.Throws<InvalidOperationException>(() => new VisualEffectAsset().Load(node));
    }

    [Theory]
    [InlineData("inherit_bone_rotation", "true")]
    [InlineData("offset_in_bone_space", "true")]
    [InlineData("ground_height", "0.0")]
    public void Save_WritesVersionTwoOnlyWhenAnAnchorUsesANewOption(string key, string value)
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "anchor": { "target": "$actor", "bone": "Hand" } }
            """);
        Assert.Equal(1, (int)Save(asset)["version"]!);
        JObject versionTwo = Save(asset);
        versionTwo["version"] = 2;
        versionTwo["schema_version"] = 2;
        versionTwo["elements"]![0]!["anchor"]![key] = JToken.Parse(value);
        asset.Load(versionTwo);
        Assert.True(asset.Validate().IsValid);

        var anchor = Assert.IsType<VisualEffectMeshElement>(asset.Elements[0]).Anchor!;
        Assert.Equal(key == "inherit_bone_rotation", anchor.InheritBoneRotation);
        Assert.Equal(key == "offset_in_bone_space", anchor.OffsetInBoneSpace);
        Assert.Equal(key == "ground_height" ? 0f : (float?)null, anchor.GroundHeight);
        JObject saved = Save(asset);
        Assert.Equal(2, (int)saved["version"]!);
        Assert.Equal(2, (int)saved["schema_version"]!);
        Assert.True(JToken.DeepEquals(versionTwo["elements"], saved["elements"]));

        anchor.InheritBoneRotation = false;
        anchor.OffsetInBoneSpace = false;
        anchor.GroundHeight = null;
        JObject legacy = Save(asset);
        Assert.Equal(1, (int)legacy["version"]!);
        Assert.Equal(1, (int)legacy["schema_version"]!);
        Assert.Null(legacy["elements"]![0]!["anchor"]![key]);
    }

    [Fact]
    public void VersionThreeParticlesDoNotRaiseTheVersionOfALegacyEffectAnchor()
    {
        var particleAsset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        emitter.GetOrAddModule<MeshRotationModule>().YawDegrees = new DiscreteFloatRange(0, 90, 4);
        particleAsset.Emitters.Add(emitter);
        var particleJson = new JObject();
        FixedGroupParticleDocument.Save(particleAsset, particleJson);
        Assert.Equal(3, (int)particleJson["version"]!);

        var asset = new VisualEffectAsset();
        asset.Elements.Add(new VisualEffectParticlesElement
        {
            ParticleAssetId = particleAsset.Id,
            Anchor = new EffectAnchorData { Position = Vector3.Zero },
        });
        var vfx = Save(asset);
        Assert.Equal(1, (int)vfx["version"]!);
        Assert.Equal(1, (int)vfx["schema_version"]!);
        Assert.Equal(particleAsset.Id, Guid.Parse((string)vfx["elements"]![0]!["particle"]!));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void VelocityFrameRoundTripsAndRemovingItRestoresTheMinimumVersion(bool extendedAnchor, int legacyVersion)
    {
        var asset = new VisualEffectAsset();
        asset.Elements.Add(new VisualEffectParticlesElement
        {
            ParticleAssetId = ParticleId,
            Anchor = new EffectAnchorData { Target = "$actor", Bone = "Hand", InheritBoneRotation = extendedAnchor },
            VelocityFrame = new EffectVelocityFrameData
            {
                Target = "$aim", ChildPath = "Rig/Body", Bone = "Chest", Follow = false,
            },
        });

        var saved = Save(asset);
        Assert.Equal(3, (int)saved["version"]!);
        Assert.Equal(3, (int)saved["schema_version"]!);
        var loaded = new VisualEffectAsset();
        loaded.Load(saved);
        Assert.True(loaded.Validate().IsValid);
        Assert.True(JToken.DeepEquals(saved, Save(loaded)));

        var element = Assert.IsType<VisualEffectParticlesElement>(Assert.Single(loaded.Elements));
        Assert.True(element.Anchor!.Follow);
        Assert.False(element.VelocityFrame!.Follow);
        Assert.Equal("$aim", element.VelocityFrame.Target);
        Assert.Equal("Rig/Body", element.VelocityFrame.ChildPath);
        Assert.Equal("Chest", element.VelocityFrame.Bone);

        element.VelocityFrame.Follow = true;
        var following = Save(loaded);
        Assert.Null(following["elements"]![0]!["velocity_frame"]!["follow"]);
        loaded.Load(following);
        element = Assert.IsType<VisualEffectParticlesElement>(Assert.Single(loaded.Elements));
        Assert.True(element.VelocityFrame!.Follow);
        element.VelocityFrame = null;
        var legacy = Save(loaded);
        Assert.Equal(legacyVersion, (int)legacy["version"]!);
        Assert.Equal(legacyVersion, (int)legacy["schema_version"]!);
        Assert.Null(legacy["elements"]![0]!["velocity_frame"]);
    }

    [Theory]
    [InlineData(1, "particles", """{"target":"Actor"}""", "", "version 3")]
    [InlineData(2, "particles", """{"target":"Actor"}""", "", "version 3")]
    [InlineData(3, "mesh", """{"target":"Actor"}""", "", "only supported on particles")]
    [InlineData(3, "particles", "[]", "", "must be an object")]
    [InlineData(3, "particles", "{}", ".target", "must not be empty")]
    [InlineData(3, "particles", """{"target":"$bad role"}""", ".target", "not a role reference")]
    [InlineData(3, "particles", """{"target":"Actor","child_path":"../Rig"}""", ".child_path", "non-empty child names")]
    [InlineData(3, "particles", """{"target":"Actor","bone":" "}""", ".bone", "must name a bone")]
    [InlineData(3, "particles", """{"target":"Actor","follow":1}""", ".follow", "must be true or false")]
    [InlineData(3, "particles", """{"target":"Actor","offset":{}}""", ".offset", "not supported")]
    public void VelocityFrameReportsInvalidVersionPlacementAndStructure(int version, string type, string frame, string key, string message)
    {
        var asset = LoadText($$"""
            { "id": "{{Guid.NewGuid()}}", "name": "frame", "version": {{version}},
              "elements": [{ "type": "{{type}}", "model": "{{ModelId}}", "particle": "{{ParticleId}}", "velocity_frame": {{frame}} }] }
            """);

        AssertError(asset.Validate(), $"elements[0].velocity_frame{key}", message);
    }

    [Theory]
    [InlineData("mesh", 1)]
    [InlineData("mesh", 2)]
    [InlineData("particles", 3)]
    public void StepStartBonePoseRoundTripsAndRemovingItRestoresTheMinimumVersion(string type, int minimumVersion)
    {
        var node = JObject.Parse($$"""
            { "id": "{{ModelId}}", "name": "Step start", "version": 4,
              "elements": [{
                "type": "{{type}}", "model": "{{ModelId}}", "particle": "{{ParticleId}}",
                "anchor": { "target": "$actor", "child_path": "Rig/Body", "bone": "Hand", "bone_pose_sample": "step_start" }
              }] }
            """);
        if (minimumVersion == 2)
        {
            node["elements"]![0]!["anchor"]!["inherit_bone_rotation"] = true;
        }
        else if (minimumVersion == 3)
        {
            node["elements"]![0]!["velocity_frame"] = new JObject { ["target"] = "$actor" };
        }

        var asset = new VisualEffectAsset();
        asset.Load(node);
        Assert.True(asset.Validate().IsValid);
        JObject saved = Save(asset);
        Assert.Equal(4, (int)saved["version"]!);
        Assert.Equal(4, (int)saved["schema_version"]!);
        Assert.Equal("step_start", (string)saved["elements"]![0]!["anchor"]!["bone_pose_sample"]!);

        asset.Load(JObject.Parse(saved.ToString()));
        Assert.True(JToken.DeepEquals(saved, Save(asset)));
        EffectAnchorData anchor = asset.Elements[0] is VisualEffectMeshElement mesh
            ? mesh.Anchor!
            : Assert.IsType<VisualEffectParticlesElement>(asset.Elements[0]).Anchor!;
        Assert.Equal(EffectBonePoseSample.StepStart, anchor.BonePoseSample);
        anchor.BonePoseSample = EffectBonePoseSample.CurrentLogicalPose;
        JObject legacy = Save(asset);
        Assert.Equal(minimumVersion, (int)legacy["version"]!);
        Assert.Equal(minimumVersion, (int)legacy["schema_version"]!);
        Assert.Null(legacy["elements"]![0]!["anchor"]!["bone_pose_sample"]);
    }

    [Theory]
    [InlineData(3, """{"type":"mesh","anchor":{"target":"Actor","bone":"Hand","bone_pose_sample":"step_start"}}""", "anchor.", "version 4")]
    [InlineData(4, """{"type":"mesh","anchor":{"target":"Actor","bone_pose_sample":"step_start"}}""", "anchor.", "named bone")]
    [InlineData(4, """{"type":"mesh","anchor":{"targets":["Actor"],"bone":"Hand","bone_pose_sample":"step_start"}}""", "anchor.", "single target")]
    [InlineData(4, """{"type":"particles","anchor":{"target":"Actor","bone":"Hand","bone_pose_sample":"current"}}""", "anchor.", "must be \"step_start\"")]
    [InlineData(4, """{"type":"particles","anchor":{"target":"Actor","bone":"Hand","bone_pose_sample":null}}""", "anchor.", "string")]
    [InlineData(4, """{"type":"particles","anchor":{"target":"Actor","bone":"Hand","bone_pose_sample":2}}""", "anchor.", "string")]
    [InlineData(4, """{"type":"bound_meshes","anchor":{"target":"Actor","bone":"Hand","bone_pose_sample":"step_start"}}""", "anchor.", "only supported")]
    [InlineData(4, """{"type":"mesh","bone_pose_sample":"step_start"}""", "", "only supported")]
    [InlineData(4, """{"type":"particles","velocity_frame":{"target":"Actor","bone":"Hand","bone_pose_sample":"step_start"}}""", "velocity_frame.", "only supported")]
    public void StepStartBonePoseReportsInvalidVersionPlacementAndValue(int version, string element, string pathSuffix, string message)
    {
        var asset = LoadText($$"""
            { "id": "{{ModelId}}", "name": "Invalid sample", "version": {{version}}, "elements": [{{element}}] }
            """);
        AssertError(asset.Validate(), $"elements[0].{pathSuffix}bone_pose_sample", message);
    }

    [Fact]
    public void Load_ReportsOptionsWithALegacyVersionOrWithoutAValidSource()
    {
        var asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}",
              "anchor": { "position": { "x": 0, "y": 0, "z": 0 }, "inherit_bone_rotation": true, "ground_height": 1e100 } }
            """);
        AssertError(asset.Validate(), "elements[0].anchor", "require visual effect version 2");
        AssertError(asset.Validate(), "elements[0].anchor", "need a single target, with or without a bone");
        AssertError(asset.Validate(), "elements[0].anchor.ground_height", "finite number");
    }

    [Fact]
    public void Validate_MeshWithoutModel_NamesTheElement()
    {
        VisualEffectAsset asset = LoadOneElement("""{ "type": "mesh" }""");

        AssertError(asset.Validate(), "elements[0].model", "static model");
    }

    [Fact]
    public void Validate_ParticlesWithoutParticle_NamesTheElement()
    {
        VisualEffectAsset asset = LoadOneElement("""{ "type": "particles" }""");

        AssertError(asset.Validate(), "elements[0].particle", "particle effect");
    }

    [Fact]
    public void Validate_BoundMeshesWithoutTarget_NamesTheElement()
    {
        VisualEffectAsset asset = LoadOneElement("""{ "type": "bound_meshes" }""");

        AssertError(asset.Validate(), "elements[0].target", "entity");
    }

    [Fact]
    public void Validate_EmptyTrack_IsRefused()
    {
        VisualEffectAsset asset = LoadOneElement($$"""{ "type": "mesh", "model": "{{ModelId}}", "tracks": { "opacity": { "keys": [] } } }""");

        AssertError(asset.Validate(), "elements[0].tracks.opacity", "no key");
    }

    [Fact]
    public void Validate_TrackWithoutKeysEntry_IsRefused()
    {
        VisualEffectAsset asset = LoadOneElement($$"""{ "type": "mesh", "model": "{{ModelId}}", "tracks": { "opacity": { } } }""");

        AssertError(asset.Validate(), "elements[0].tracks.opacity", "no key");
    }

    [Fact]
    public void Validate_KeyOutsideTheDuration_NamesTheKey()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "tracks": { "opacity": { "keys": [ { "t": 0, "v": 1 }, { "t": 1.5, "v": 0 }, { "t": -0.1, "v": 0 } ] } } }
            """);

        VisualEffectValidationResult result = asset.Validate();

        // Keys are sorted by time on load: -0.1, 0, 1.5.
        AssertError(result, "elements[0].tracks.opacity.keys[0].t", "outside the duration");
        AssertError(result, "elements[0].tracks.opacity.keys[2].t", "outside the duration");
        Assert.DoesNotContain(result.Errors, error => error.Path.EndsWith("keys[1].t", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_KeyAtTheEndOfTheEffect_IsAccepted()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "tracks": { "opacity": { "keys": [ { "t": 0, "v": 1 }, { "t": 1.0, "v": 0 } ] } } }
            """);

        Assert.True(asset.Validate().IsValid);
    }

    /// <summary>ADR-0638: the smooth curve belongs to the cutscenes.</summary>
    [Fact]
    public void Load_TheSmoothCurveOfTheCutscenes_IsRefusedAsAnUnknownOne()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "tracks": { "opacity": { "interpolation": "smooth", "keys": [ { "t": 0, "v": 1, "interpolation": "smooth" } ] } } }
            """);

        AssertError(asset.Validate(), "elements[0].tracks.opacity.interpolation", "one of step, linear, ease, accelerate, decelerate");
        AssertError(asset.Validate(), "elements[0].tracks.opacity.keys[0].interpolation", "one of step, linear, ease, accelerate, decelerate");
    }

    [Fact]
    public void Load_UnknownInterpolation_IsReportedWithItsPath()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "tracks": { "opacity": { "interpolation": "bezier", "keys": [ { "t": 0, "v": 1 } ] } } }
            """);

        AssertError(asset.Validate(), "elements[0].tracks.opacity.interpolation", "one of step, linear, ease, accelerate, decelerate");
    }

    [Theory]
    [InlineData("\"interpolation\": \"decelerate\", \"keys\": [ { \"t\": 0.0, \"v\": 1.0 }, { \"t\": 1.0, \"v\": 0.0 } ]", "elements[0].tracks.opacity")]
    [InlineData("\"keys\": [ { \"t\": 0.0, \"v\": 1.0, \"interpolation\": \"accelerate\" }, { \"t\": 0.5, \"v\": 0.5, \"interpolation\": \"step\" }, { \"t\": 1.0, \"v\": 0.0 } ]", "elements[0].tracks.opacity")]
    public void ACurveOfVersion11_RoundTripsAtVersion11_AndAnOlderFileCannotHoldIt(string track, string path)
    {
        string element = $$"""{ "type": "mesh", "model": "{{ModelId}}", "tracks": { "opacity": { {{track}} } } }""";
        VisualEffectAsset asset = LoadText($$"""{ "id": "{{Guid.NewGuid()}}", "name": "test", "version": 11, "duration_seconds": 1.0, "elements": [ {{element}} ] }""");
        Assert.True(asset.Validate().IsValid);
        var saved = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, saved);
        Assert.Equal(11, saved["version"]!.Value<int>());
        Assert.Equal(JObject.Parse("{" + track + "}").ToString(), saved["elements"]![0]!["tracks"]!["opacity"]!.ToString());

        saved["version"] = 10;
        saved["schema_version"] = 10;
        var old = new VisualEffectAsset();
        VisualEffectAssetJsonSerializer.Load(old, saved);
        AssertError(old.Validate(), path, "require visual effect version 11");
    }

    [Fact]
    public void ATrackWithoutACurvePerKey_KeepsItsVersion()
    {
        VisualEffectAsset asset = LoadOneElement($$"""{ "type": "mesh", "model": "{{ModelId}}", "tracks": { "opacity": { "interpolation": "ease", "keys": [ { "t": 0, "v": 1 }, { "t": 1, "v": 0 } ] } } }""");
        var saved = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, saved);

        Assert.Equal(1, saved["version"]!.Value<int>());
        Assert.DoesNotContain("interpolation", saved["elements"]![0]!["tracks"]!["opacity"]!["keys"]!.ToString());
    }

    [Theory]
    [InlineData("opacity", "1", "\"bezier\"", "one of step, linear, ease, accelerate, decelerate")]
    [InlineData("visible", "true", "\"step\"", "always read as steps")]
    public void Load_ACurveAKeyCannotHave_IsReportedWithItsPath(string property, string value, string curve, string message)
    {
        VisualEffectAsset asset = LoadOneElement($$"""{ "type": "mesh", "model": "{{ModelId}}", "tracks": { "{{property}}": { "keys": [ { "t": 0, "v": {{value}}, "interpolation": {{curve}} } ] } } }""");

        AssertError(asset.Validate(), $"elements[0].tracks.{property}.keys[0].interpolation", message);
    }

    [Fact]
    public void Load_LinearInterpolationOnABooleanTrack_IsReported()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "tracks": { "visible": { "interpolation": "linear", "keys": [ { "t": 0, "v": true } ] } } }
            """);

        AssertError(asset.Validate(), "elements[0].tracks.visible.interpolation", "always read as steps");
    }

    [Fact]
    public void Validate_ParameterNotDeclared_NamesTheReference()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "anchor": { "target": "hero", "offset_turn_degrees": "angle" },
              "tracks": { "scale": { "scale_by": "missing", "keys": [ { "t": 0, "v": 1 } ] } } }
            """);

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "elements[0].tracks.scale.scale_by", "'missing' is not declared");
        AssertError(result, "elements[0].anchor.offset_turn_degrees", "'angle' is not declared");
    }

    [Fact]
    public void Validate_DeclaredParameter_IsAccepted()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "tracks": { "scale": { "scale_by": "size", "min": 0, "max": 2, "keys": [ { "t": 0, "v": 1 } ] } } }
            """);

        Assert.True(asset.Validate().IsValid);
    }

    [Fact]
    public void Load_NonFiniteNumbers_AreReportedWithTheirPath()
    {
        VisualEffectAsset asset = LoadText($$"""
            {
              "id": "{{Guid.NewGuid()}}", "name": "nan", "duration_seconds": NaN,
              "parameters": { "size": Infinity },
              "elements": [ { "type": "mesh", "model": "{{ModelId}}", "start_seconds": NaN,
                "tracks": { "opacity": { "min": NaN, "keys": [ { "t": 0, "v": NaN }, { "t": NaN, "v": 1 } ] } } } ]
            }
            """);

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "duration_seconds", "finite number");
        AssertError(result, "parameters.size", "finite number");
        AssertError(result, "elements[0].start_seconds", "finite number");
        AssertError(result, "elements[0].tracks.opacity.min", "finite number");
        AssertError(result, "elements[0].tracks.opacity.keys[0].v", "finite number");
        AssertError(result, "elements[0].tracks.opacity.keys[1].t", "finite number");
    }

    [Fact]
    public void Load_NumbersBeyondTheirRange_AreReportedWithTheirPathAndDoNotThrow()
    {
        VisualEffectAsset asset = LoadText($$"""
            {
              "id": "{{Guid.NewGuid()}}", "name": "huge", "seed": 100000000000000000000,
              "parameters": { "size": 1e39 },
              "elements": [ { "type": "mesh", "model": "{{ModelId}}", "start_seconds": 1e39,
                "tracks": { "opacity": { "keys": [ { "t": 100000000000000000000, "v": 1 }, { "t": 0, "v": 1e39 } ] } } } ]
            }
            """);

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "seed", "integer from 0 to");
        AssertError(result, "parameters.size", "finite number");
        AssertError(result, "elements[0].start_seconds", "finite number");
        AssertError(result, "elements[0].tracks.opacity.keys[1].v", "finite number");
        AssertError(result, "elements[0].tracks.opacity.keys[0].t", "outside");
    }

    [Fact]
    public void Validate_NonFiniteValuesSetInCode_AreRefused()
    {
        var asset = new VisualEffectAsset { DurationSeconds = double.NaN };
        asset.Parameters.Add(new VisualEffectParameter("size", float.PositiveInfinity));
        asset.Elements.Add(new VisualEffectMeshElement { ModelAssetId = ModelId, RotationDegrees = new Vector3(float.NaN, 0f, 0f) });

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "duration_seconds", "finite");
        AssertError(result, "parameters.size", "finite");
        AssertError(result, "elements[0].rotation_degrees", "finite");
    }

    [Fact]
    public void Validate_PropertyNotAllowedForTheElement_IsRefused()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "bound_meshes", "target": "hero", "tracks": { "scale": { "keys": [ { "t": 0, "v": 1 } ] } } },
            { "type": "mesh", "model": "{{ModelId}}", "tracks": { "layering": { "keys": [ { "t": 0, "v": "all_layers" } ] } } },
            { "type": "particles", "particle": "{{ParticleId}}", "tracks": { "opacity": { "keys": [ { "t": 0, "v": 1 } ] } } }
            """);

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "elements[0].tracks.scale", "cannot animate scale");
        AssertError(result, "elements[1].tracks.layering", "cannot animate layering");
        AssertError(result, "elements[2].tracks.opacity", "cannot animate opacity");
    }

    [Fact]
    public void Load_UnknownPropertyAndUnknownElementType_AreReported()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "tracks": { "glow": { "keys": [ { "t": 0, "v": 1 } ] } } },
            { "type": "ribbon" },
            { "name": "no type" }
            """);

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "elements[0].tracks.glow", "not an effect property");
        AssertError(result, "elements[1].type", "one of mesh, particles, bound_meshes");
        AssertError(result, "elements[2].type", "missing");
        Assert.Single(asset.Elements);
    }

    [Fact]
    public void Load_MixedAndDuplicateKeys_AreReported()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "tracks": {
                "scale": { "keys": [ { "t": 0, "v": 1 }, { "t": 0.5, "v": { "x": 1, "y": 2, "z": 3 } }, { "t": 0, "v": 2 } ] },
                "color": { "keys": [ { "t": 0, "v": [1, 0] } ] },
                "blend": { "keys": [ { "t": 0, "v": "multiply" } ] } } }
            """);

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "elements[0].tracks.scale.keys[1].v", "same kind");
        AssertError(result, "elements[0].tracks.scale.keys[2].t", "already the time");
        AssertError(result, "elements[0].tracks.color.keys[0].v", "[r, g, b]");
        AssertError(result, "elements[0].tracks.blend.keys[0].v", "one of alpha, additive, subtractive");
    }

    [Fact]
    public void Load_KeysInAnyOrder_AreSorted()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "tracks": { "opacity": { "keys": [ { "t": 0.5, "v": 0 }, { "t": 0, "v": 1 } ] } } }
            """);

        EffectTrack track = asset.Elements[0].FindTrack(VisualEffectProperty.Opacity)!;

        Assert.Equal(0.0, track.Keys[0].Time);
        Assert.Equal(0.5, track.Keys[1].Time);
    }

    [Fact]
    public void Validate_ElementBounds_AreChecked()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "start_seconds": 0.5, "end_seconds": 0.5 },
            { "type": "mesh", "model": "{{ModelId}}", "end_seconds": 2 },
            { "type": "mesh", "model": "{{ModelId}}", "start_seconds": -1 },
            { "type": "mesh", "model": "{{ModelId}}", "start_seconds": 1 }
            """);

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "elements[0].end_seconds", "after start_seconds");
        AssertError(result, "elements[1].end_seconds", "after the end of the effect");
        AssertError(result, "elements[2].start_seconds", "zero or more");
        AssertError(result, "elements[3].start_seconds", "not before the end");
    }

    [Fact]
    public void Validate_Anchor_IsChecked()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "anchor": { "position": { "x": 0, "y": 0, "z": 0 }, "target": "hero" } },
            { "type": "mesh", "model": "{{ModelId}}", "anchor": { "bone": "head", "position": { "x": 0, "y": 0, "z": 0 } } },
            { "type": "mesh", "model": "{{ModelId}}", "anchor": { "target": "$bad role" } },
            { "type": "mesh", "model": "{{ModelId}}", "anchor": { "target": "hero", "offset_scale": [ "size", "size" ] } },
            { "type": "mesh", "model": "{{ModelId}}", "anchor": { } }
            """);

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "elements[0].anchor", "exactly one of");
        AssertError(result, "elements[1].anchor.bone", "needs target");
        AssertError(result, "elements[2].anchor.target", "role reference");
        AssertError(result, "elements[3].anchor.offset_scale", "three parameter names");
        AssertError(result, "elements[4].anchor", "exactly one of");
    }

    [Fact]
    public void Validate_Parameters_AreChecked()
    {
        var asset = new VisualEffectAsset();
        asset.Parameters.Add(new VisualEffectParameter("seed", 1f));
        asset.Parameters.Add(new VisualEffectParameter("bad name", 1f));
        asset.Parameters.Add(new VisualEffectParameter("size", 1f));
        asset.Parameters.Add(new VisualEffectParameter("size", 2f));
        asset.Elements.Add(new VisualEffectMeshElement { ModelAssetId = ModelId });

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "parameters.seed", "reserved");
        AssertError(result, "parameters.bad name", "not a parameter name");
        AssertError(result, "parameters.size", "declared twice");
    }

    [Fact]
    public void Validate_MinGreaterThanMax_AndLimitsOnAStepTrack_AreRefused()
    {
        VisualEffectAsset asset = LoadOneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "tracks": {
                "opacity": { "min": 2, "max": 1, "keys": [ { "t": 0, "v": 1 } ] },
                "visible": { "scale_by": "size", "max": 1, "keys": [ { "t": 0, "v": true } ] } } }
            """);

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "elements[0].tracks.opacity", "greater than max");
        AssertError(result, "elements[0].tracks.visible.scale_by", "does not apply");
        AssertError(result, "elements[0].tracks.visible.max", "does not apply");
    }

    [Fact]
    public void Validate_WrongTrackKindSetInCode_IsRefused()
    {
        var asset = new VisualEffectAsset();
        var mesh = new VisualEffectMeshElement { ModelAssetId = ModelId };
        var wrong = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Step);
        wrong.AddBooleanKey(0.0, true);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, wrong));
        var undefined = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
        undefined.AddEnumKey(0.0, 99);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Blend, undefined));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Blend, undefined));
        asset.Elements.Add(mesh);

        VisualEffectValidationResult result = asset.Validate();

        AssertError(result, "elements[0].tracks.opacity", "takes Number");
        AssertError(result, "elements[0].tracks.blend.keys[0].v", "not a value of blend");
        AssertError(result, "elements[0].tracks.blend", "two tracks");
    }

    [Fact]
    public void Load_NonDefaultSeedAndBadSeed()
    {
        VisualEffectAsset good = LoadText($$"""{ "id": "{{Guid.NewGuid()}}", "name": "s", "seed": 4000000000 }""");
        VisualEffectAsset bad = LoadText($$"""{ "id": "{{Guid.NewGuid()}}", "name": "s", "seed": -1 }""");

        Assert.Equal(4000000000u, good.Seed);
        AssertError(bad.Validate(), "seed", "integer from 0");
    }

    [Fact]
    public void Loader_SupportsTheExtensionAndLoadsTheAsset()
    {
        string fileName = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + Constants.FileNameExtensions.VisualEffect);
        try
        {
            File.WriteAllText(fileName, Save(BuildFullAsset()).ToString(Formatting.Indented));

            var loader = new VisualEffectAssetLoader();

            Assert.Equal(".vfx", Constants.FileNameExtensions.VisualEffect);
            Assert.True(loader.IsFileSupported(fileName));
            Assert.False(loader.IsFileSupported(Path.ChangeExtension(fileName, ".particle")));
            var loaded = Assert.IsType<VisualEffectAsset>(loader.LoadAsset(fileName, new AssetContentManager()));
            Assert.Equal("Crystal burst", loaded.Name);
            Assert.Equal(3, loaded.Elements.Count);
        }
        finally
        {
            if (File.Exists(fileName))
            {
                File.Delete(fileName);
            }
        }
    }

    [Fact]
    public void AssetContentManager_LoadsTheEffectThroughTheCatalog()
    {
        Guid assetId = Guid.NewGuid();
        string rootDirectory = Path.Combine(Path.GetTempPath(), "CasaEngineVisualEffectTests", Guid.NewGuid().ToString("N"));
        string assetRelativePath = "CrystalBurst" + Constants.FileNameExtensions.VisualEffect;
        string catalogPath = Path.Combine(rootDirectory, "AssetInfos.json");
        string previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            Directory.CreateDirectory(rootDirectory);
            JObject assetNode = Save(BuildFullAsset());
            assetNode["id"] = assetId.ToString();
            File.WriteAllText(Path.Combine(rootDirectory, assetRelativePath), assetNode.ToString(Formatting.Indented));
            var catalogNode = new JObject
            {
                ["asset_infos"] = new JArray
                {
                    new JObject
                    {
                        ["id"] = assetId.ToString(),
                        ["name"] = "CrystalBurst",
                        ["file_name"] = assetRelativePath,
                        ["asset_type"] = "vfx",
                    },
                },
            };
            File.WriteAllText(catalogPath, catalogNode.ToString(Formatting.Indented));

            AssetCatalog.Load(catalogPath);
            EngineEnvironment.ProjectPath = rootDirectory;
            var assetContentManager = new AssetContentManager();
            AssetLoaderRegistry.RegisterLoaders(assetContentManager);

            VisualEffectAsset loaded = assetContentManager.LoadCopy<VisualEffectAsset>(assetId);

            Assert.Equal(assetId, loaded.AssetId);
            Assert.Equal("CrystalBurst", loaded.Name);
            Assert.True(loaded.Validate().IsValid);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            if (Directory.Exists(rootDirectory))
            {
                Directory.Delete(rootDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public void EditorSerializer_SavesAnEffectLikeTheRuntimeSerializer()
    {
        VisualEffectAsset asset = BuildFullAsset();

        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out JObject root));

        Assert.True(JToken.DeepEquals(Save(asset), root));
    }
}
