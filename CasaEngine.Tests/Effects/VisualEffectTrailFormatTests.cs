using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Effects;

/// <summary>The trail element of a visual effect: version 5 format, defaults and validation (ADR-0380).</summary>
public sealed class VisualEffectTrailFormatTests(ITestOutputHelper output)
{
    private static readonly Guid TextureId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid ModelId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static string FullTrail(int version = 5) => $$"""
        {
          "id": "44444444-4444-4444-4444-444444444444", "name": "Trail", "type": "VisualEffectAsset",
          "version": {{version}}, "schema_version": {{version}}, "duration_seconds": 1.0,
          "elements": [{
            "type": "trail", "name": "Hand trail", "start_seconds": 0.1, "end_seconds": 0.8,
            "anchor": { "target": "$actor", "child_path": "Rig/Body", "bone": "RightHand", "bone_pose_sample": "step_start" },
            "base": { "x": 0.0, "y": 0.0, "z": 0.0 },
            "tip": { "x": 0.0, "y": 0.0, "z": -0.625 },
            "texture": "{{TextureId}}",
            "uv_rect": { "u0": 0.5, "v0": 0.0, "u1": 0.75, "v1": 0.3125 },
            "texture_mode": "repeat_per_segment",
            "segment_lifetime_seconds": 0.0666667,
            "max_samples": 32,
            "blend": "additive",
            "age_color": { "start": { "r": 1.0, "g": 0.5, "b": 0.25, "a": 1.0 }, "end": { "r": 1.0, "g": 1.0, "b": 1.0, "a": 0.0 } },
            "tracks": { "opacity": { "keys": [ { "t": 0.1, "v": 1.0 }, { "t": 0.8, "v": 0.0 } ] } }
          }]
        }
        """;

    private static string OneTrail(string trailKeys, int version = 5) => $$"""
        {
          "id": "44444444-4444-4444-4444-444444444444", "name": "Trail", "version": {{version}}, "duration_seconds": 1.0,
          "elements": [ { "type": "trail", {{trailKeys}} } ]
        }
        """;

    private const string MinimalKeys = """
        "anchor": { "target": "Actor" }, "base": { "x": 0, "y": 0, "z": 0 }, "tip": { "x": 0, "y": 1, "z": 0 },
        "segment_lifetime_seconds": 0.1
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
        Assert.Contains(result.Errors, error => error.Path == path && error.Message.Contains(messagePart, StringComparison.Ordinal));
    }

    private static VisualEffectTrailElement ValidTrail() => new()
    {
        Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand" },
        Tip = new Vector3(0f, 1f, 0f),
        SegmentLifetimeSeconds = 0.1,
    };

    private static VisualEffectAsset AssetWith(VisualEffectElement element)
    {
        var asset = new VisualEffectAsset { DurationSeconds = 1.0 };
        asset.Elements.Add(element);
        return asset;
    }

    [Fact]
    public void FullTrail_RoundTripsWithStableBytesAndKeepsEveryField()
    {
        VisualEffectAsset asset = Load(FullTrail());
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));

        VisualEffectTrailElement trail = Assert.IsType<VisualEffectTrailElement>(Assert.Single(asset.Elements));
        Assert.Equal(VisualEffectElementType.Trail, trail.Type);
        Assert.Equal("Hand trail", trail.Name);
        Assert.Equal("$actor", trail.Anchor!.Target);
        Assert.Equal("Rig/Body", trail.Anchor.ChildPath);
        Assert.Equal("RightHand", trail.Anchor.Bone);
        Assert.Equal(EffectBonePoseSample.StepStart, trail.Anchor.BonePoseSample);
        Assert.Equal(Vector3.Zero, trail.Base);
        Assert.Equal(new Vector3(0f, 0f, -0.625f), trail.Tip);
        Assert.Equal(TextureId, trail.TextureAssetId);
        Assert.Equal(new VisualEffectUvRect(0.5f, 0f, 0.75f, 0.3125f), trail.UvRect);
        Assert.Equal(VisualEffectTrailTextureMode.RepeatPerSegment, trail.TextureMode);
        Assert.Equal(0.0666667, trail.SegmentLifetimeSeconds);
        Assert.Equal(32, trail.MaxSamples);
        Assert.Equal(RiggedMaterialBlendMode.Additive, trail.Blend);
        Assert.Equal(new Vector4(1f, 0.5f, 0.25f, 1f), trail.AgeColorStart);
        Assert.Equal(new Vector4(1f, 1f, 1f, 0f), trail.AgeColorEnd);
        Assert.NotNull(trail.FindTrack(VisualEffectProperty.Opacity));

        JObject saved = Save(asset);
        Assert.Equal(5, (int)saved["version"]!);
        Assert.Equal(5, (int)saved["schema_version"]!);
        Assert.True(JToken.DeepEquals(JObject.Parse(FullTrail())["elements"], saved["elements"]));

        string first = saved.ToString(Formatting.Indented);
        string second = Save(Load(first)).ToString(Formatting.Indented);
        Assert.Equal(first, second);
    }

    [Fact]
    public void MinimalTrail_TakesTheDefaultsAndDoesNotWriteThem()
    {
        VisualEffectAsset asset = Load(OneTrail(MinimalKeys));
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));

        VisualEffectTrailElement trail = Assert.IsType<VisualEffectTrailElement>(Assert.Single(asset.Elements));
        Assert.Null(trail.TextureAssetId);
        Assert.Equal(VisualEffectUvRect.Full, trail.UvRect);
        Assert.Equal(VisualEffectTrailTextureMode.Stretch, trail.TextureMode);
        Assert.Equal(VisualEffectTrailElement.DefaultMaxSamples, trail.MaxSamples);
        Assert.Equal(16, trail.MaxSamples);
        Assert.Equal(RiggedMaterialBlendMode.Alpha, trail.Blend);
        Assert.Null(trail.AgeColorStart);
        Assert.Null(trail.AgeColorEnd);
        Assert.Equal(EffectBonePoseSample.CurrentLogicalPose, trail.Anchor!.BonePoseSample);

        JObject element = (JObject)Save(asset)["elements"]![0]!;
        Assert.Equal(
            new[] { "type", "anchor", "base", "tip", "segment_lifetime_seconds" },
            element.Properties().Select(property => property.Name).ToArray());
        Assert.Equal(new[] { "target" }, ((JObject)element["anchor"]!).Properties().Select(property => property.Name).ToArray());
    }

    [Fact]
    public void TrailRaisesTheVersionToFiveAndRemovingItRestoresTheMinimumVersion()
    {
        var asset = new VisualEffectAsset { DurationSeconds = 1.0 };
        asset.Elements.Add(new VisualEffectMeshElement { ModelAssetId = ModelId });
        asset.Elements.Add(ValidTrail());
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        Assert.Equal(5, (int)Save(asset)["version"]!);

        asset.Elements.RemoveAt(1);
        JObject legacy = Save(asset);
        Assert.Equal(1, (int)legacy["version"]!);
        Assert.Equal(1, (int)legacy["schema_version"]!);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void TrailUnderAnOlderVersion_IsRefused(int version)
    {
        VisualEffectAsset asset = Load(FullTrail(version));
        AssertError(asset.Validate(), "elements[0].type", "requires visual effect version 5");
    }

    [Fact]
    public void VersionNewerThanTheReader_Throws()
    {
        Assert.Equal(17, VisualEffectAsset.CurrentVersion);
        Assert.Throws<InvalidOperationException>(() => Load(FullTrail(18)));
    }

    [Theory]
    [InlineData("\"position\": { \"x\": 0, \"y\": 0, \"z\": 0 }", "position")]
    [InlineData("\"targets\": [ \"Other\" ]", "targets")]
    [InlineData("\"offset\": { \"x\": 0, \"y\": 0, \"z\": 0 }", "offset")]
    [InlineData("\"offset_scale\": [ \"a\", \"b\", \"c\" ]", "offset_scale")]
    [InlineData("\"offset_turn_degrees\": \"a\"", "offset_turn_degrees")]
    [InlineData("\"offset_add\": [ \"a\", \"b\", \"c\" ]", "offset_add")]
    [InlineData("\"inherit_bone_rotation\": false", "inherit_bone_rotation")]
    [InlineData("\"offset_in_bone_space\": true", "offset_in_bone_space")]
    [InlineData("\"ground_height\": 0", "ground_height")]
    [InlineData("\"follow\": false", "follow")]
    [InlineData("\"follow\": true", "follow")]
    public void TrailAnchor_RefusesEveryKeyButTargetChildPathBoneAndPoseSample(string key, string name)
    {
        VisualEffectAsset asset = Load(OneTrail($$"""
            "anchor": { "target": "Actor", "bone": "Hand", {{key}} }, "base": { "x": 0, "y": 0, "z": 0 },
            "tip": { "x": 0, "y": 1, "z": 0 }, "segment_lifetime_seconds": 0.1
            """));

        VisualEffectValidationResult result = asset.Validate();
        AssertError(result, $"elements[0].anchor.{name}", "not supported in the anchor of a trail");
        Assert.Single(result.Errors);
    }

    [Fact]
    public void TrailAnchorSetInCode_RefusesEveryOptionOfOtherElements()
    {
        VisualEffectTrailElement trail = ValidTrail();
        trail.Anchor!.Position = Vector3.One;
        trail.Anchor.Targets.Add("Other");
        trail.Anchor.Offset = Vector3.One;
        trail.Anchor.OffsetScaleParameters.AddRange(new[] { "a", "b", "c" });
        trail.Anchor.OffsetTurnParameter = "a";
        trail.Anchor.OffsetAddParameters.AddRange(new[] { "a", "b", "c" });
        trail.Anchor.InheritBoneRotation = true;
        trail.Anchor.OffsetInBoneSpace = true;
        trail.Anchor.GroundHeight = 0f;
        trail.Anchor.Follow = false;

        VisualEffectValidationResult result = AssetWith(trail).Validate();
        foreach (string key in new[]
                 {
                     "position", "targets", "offset", "offset_scale", "offset_turn_degrees", "offset_add",
                     "inherit_bone_rotation", "offset_in_bone_space", "ground_height", "follow",
                 })
        {
            AssertError(result, $"elements[0].anchor.{key}", "not supported in the anchor of a trail");
        }
    }

    [Fact]
    public void TrailWithoutAnchorOrTarget_IsRefused()
    {
        VisualEffectTrailElement withoutAnchor = ValidTrail();
        withoutAnchor.Anchor = null;
        AssertError(AssetWith(withoutAnchor).Validate(), "elements[0].anchor", "needs an anchor with a target");

        VisualEffectAsset withoutTarget = Load(OneTrail("""
            "anchor": { "bone": "Hand" }, "base": { "x": 0, "y": 0, "z": 0 }, "tip": { "x": 0, "y": 1, "z": 0 },
            "segment_lifetime_seconds": 0.1
            """));
        AssertError(withoutTarget.Validate(), "elements[0].anchor.target", "needs the name of an entity");
    }

    [Fact]
    public void StepStartWithoutABone_IsRefused()
    {
        VisualEffectAsset asset = Load(OneTrail("""
            "anchor": { "target": "Actor", "bone_pose_sample": "step_start" }, "base": { "x": 0, "y": 0, "z": 0 },
            "tip": { "x": 0, "y": 1, "z": 0 }, "segment_lifetime_seconds": 0.1
            """));
        AssertError(asset.Validate(), "elements[0].anchor.bone_pose_sample", "named bone");
    }

    [Fact]
    public void MissingRequiredKeys_AreReportedWithTheirPath()
    {
        VisualEffectAsset asset = Load(OneTrail("""
            "anchor": { "target": "Actor" }
            """));

        VisualEffectValidationResult result = asset.Validate();
        AssertError(result, "elements[0].base", "is missing");
        AssertError(result, "elements[0].tip", "is missing");
        AssertError(result, "elements[0].segment_lifetime_seconds", "is missing");
    }

    [Theory]
    [InlineData("\"tip\": { \"x\": 0, \"y\": 0, \"z\": 0 }", "tip", "must differ from base")]
    [InlineData("\"segment_lifetime_seconds\": 0", "segment_lifetime_seconds", "greater than zero")]
    [InlineData("\"segment_lifetime_seconds\": -1", "segment_lifetime_seconds", "greater than zero")]
    [InlineData("\"max_samples\": 1", "max_samples", "from 2 to 256")]
    [InlineData("\"max_samples\": 257", "max_samples", "from 2 to 256")]
    [InlineData("\"max_samples\": 16.5", "max_samples", "must be an integer")]
    [InlineData("\"max_samples\": \"16\"", "max_samples", "must be an integer")]
    [InlineData("\"blend\": \"subtractive\"", "blend", "requires visual effect version 17")]
    [InlineData("\"blend\": \"multiply\"", "blend", "one of alpha, additive, subtractive")]
    [InlineData("\"texture\": \"00000000-0000-0000-0000-000000000000\"", "texture", "must name a texture")]
    [InlineData("\"texture\": \"not a guid\"", "texture", "asset id")]
    [InlineData("\"uv_rect\": { \"u0\": 0, \"v0\": 0, \"u1\": 1 }", "uv_rect", "four finite numbers")]
    [InlineData("\"texture_mode\": \"tile\"", "texture_mode", "one of stretch, repeat_per_segment")]
    [InlineData("\"age_color\": { \"start\": { \"r\": 1, \"g\": 1, \"b\": 1, \"a\": 1 } }", "age_color.end", "is missing")]
    [InlineData("\"age_color\": { \"start\": { \"r\": 1, \"g\": 1, \"b\": 1 }, \"end\": { \"r\": 1, \"g\": 1, \"b\": 1, \"a\": 0 } }", "age_color.start", "four finite numbers")]
    [InlineData("\"age_color\": 1", "age_color", "start and end")]
    [InlineData("\"base\": { \"x\": 0, \"y\": 0 }", "base", "three finite numbers")]
    public void InvalidTrailValues_AreReportedWithTheirPath(string key, string path, string message)
    {
        string keys = key.StartsWith("\"tip\"", StringComparison.Ordinal)
            ? $$"""
              "anchor": { "target": "Actor" }, "base": { "x": 0, "y": 0, "z": 0 }, {{key}}, "segment_lifetime_seconds": 0.1
              """
            : key.StartsWith("\"segment_lifetime_seconds\"", StringComparison.Ordinal)
                ? $$"""
                  "anchor": { "target": "Actor" }, "base": { "x": 0, "y": 0, "z": 0 }, "tip": { "x": 0, "y": 1, "z": 0 }, {{key}}
                  """
                : key.StartsWith("\"base\"", StringComparison.Ordinal)
                    ? $$"""
                      "anchor": { "target": "Actor" }, {{key}}, "tip": { "x": 0, "y": 1, "z": 0 }, "segment_lifetime_seconds": 0.1
                      """
                    : MinimalKeys + ", " + key;

        AssertError(Load(OneTrail(keys)).Validate(), $"elements[0].{path}", message);
    }

    [Fact]
    public void TrailValuesSetInCode_AreChecked()
    {
        VisualEffectTrailElement trail = ValidTrail();
        trail.Base = new Vector3(float.NaN, 0f, 0f);
        trail.Blend = (RiggedMaterialBlendMode)7;
        trail.UvRect = new VisualEffectUvRect(float.PositiveInfinity, 0f, 1f, 1f);
        trail.TextureMode = (VisualEffectTrailTextureMode)7;
        trail.SegmentLifetimeSeconds = double.NaN;
        trail.AgeColorStart = Vector4.One;

        VisualEffectValidationResult result = AssetWith(trail).Validate();
        AssertError(result, "elements[0].base", "three finite numbers");
        AssertError(result, "elements[0].blend", "not a blend mode");
        AssertError(result, "elements[0].uv_rect", "four finite numbers");
        AssertError(result, "elements[0].texture_mode", "not a texture mode");
        AssertError(result, "elements[0].segment_lifetime_seconds", "greater than zero");
        AssertError(result, "elements[0].age_color", "both start and end");
    }

    [Fact]
    public void TrailTracks_TakeColorOpacityBlendAndVisibleOnly_AndSubtractiveNeedsVersion17()
    {
        VisualEffectAsset asset = Load(OneTrail(MinimalKeys + """
            , "tracks": {
              "color": { "keys": [ { "t": 0, "v": [ 1, 0, 0 ] } ] },
              "opacity": { "keys": [ { "t": 0, "v": 1 } ] },
              "blend": { "keys": [ { "t": 0, "v": "additive" }, { "t": 0.5, "v": "subtractive" } ] },
              "visible": { "keys": [ { "t": 0, "v": true } ] },
              "scale": { "keys": [ { "t": 0, "v": 1 } ] },
              "tint_color": { "keys": [ { "t": 0, "v": [ 1, 0, 0 ] } ] },
              "tint_amount": { "keys": [ { "t": 0, "v": 1 } ] },
              "layering": { "keys": [ { "t": 0, "v": "all_layers" } ] }
            }
            """));

        VisualEffectValidationResult result = asset.Validate();
        AssertError(result, "elements[0].tracks.blend", "requires visual effect version 17");
        AssertError(result, "elements[0].tracks.scale", "a trail element cannot animate scale");
        AssertError(result, "elements[0].tracks.tint_color", "cannot animate tint_color");
        AssertError(result, "elements[0].tracks.tint_amount", "cannot animate tint_amount");
        AssertError(result, "elements[0].tracks.layering", "cannot animate layering");
        Assert.Equal(5, result.Errors.Count);

        foreach (VisualEffectProperty property in Enum.GetValues<VisualEffectProperty>())
        {
            bool allowed = property is VisualEffectProperty.Color or VisualEffectProperty.Opacity
                or VisualEffectProperty.Blend or VisualEffectProperty.Visible;
            Assert.Equal(allowed, VisualEffectProperties.IsAllowed(VisualEffectElementType.Trail, property));
        }
    }

    [Fact]
    public void BonePoseSample_IsAcceptedInATrailAnchor()
    {
        VisualEffectAsset asset = Load(FullTrail());
        Assert.DoesNotContain(asset.Validate().Errors, error => error.Path.EndsWith("bone_pose_sample", StringComparison.Ordinal));
    }

    [Fact]
    public void EditorSerializer_SavesATrailLikeTheRuntimeSerializer()
    {
        VisualEffectAsset asset = Load(FullTrail());
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out JObject root));
        Assert.True(JToken.DeepEquals(Save(asset), root));
    }

    /// <summary>
    /// The SHA-256 of the UTF-8 text that the serializer of the base commit (<c>0a7d6145e</c>) writes for each <c>.vfx</c> of
    /// <c>Projects/</c>, indented, measured on 2026-12-21. The files are written by hand, so this text is not the file itself
    /// (<c>2</c> becomes <c>2.0</c>): what must not move is the text the serializer writes for them.
    /// <c>AttachPointSpark.vfx</c> came with the merge of <c>main</c> <c>5369372bb</c>: its print is the text the serializer of
    /// that commit writes, measured on 2026-12-21; the serializer did not change between the base and that commit.
    /// </summary>
    private static readonly Dictionary<string, string> BaseWrites = new(StringComparer.Ordinal)
    {
        ["AnchorStepPose.vfx"] = "0D034A7909682771202706C32DE89408FD30D14198F37E0369CFDD8D9C2AC96B",
        ["AttachPointSpark.vfx"] = "15B5866188DFCAE8E01B1EC9FA9EE833C52D71B1BA0208A1B75345540E948310",
        ["HandSparkPreview.vfx"] = "97B1418A457D751FFA1E5EBDF28D11FF8D9E4D0DAAD0497394A22AD54BED1F5B",
        ["ParticleBillboardPivot.vfx"] = "EED63F257743652E2A5973EA0FD41C611DBEDBD5C29506164BB350CC88CB1084",
        ["ParticleContacts.vfx"] = "EE3B2E3CE886D70A5A93E1504EDFE8D009ADD193BFA243825C815A32686BFDA0",
        ["ParticleRestSpeed.vfx"] = "8FB4F4C55BBBDFE5DDCD809715EBAFA9EE93117E577B6C6F3DD4C05D9C9F8077",
        ["ParticleSpawnFrames.vfx"] = "0219FA1506A1106D6CD4034024631E8762314A21FC851CDD51E6CFD51580FDB1",
        ["RenderClockImpact.vfx"] = "1CF39C1CE9CAB572A8ECC4CAE9604F8742FC796114712EC0C3104176309C277D",
        ["SoldierFade.vfx"] = "FB0E751E6B1201002C3AA53EC3CA5A241D90CFF0B1FC51FF7E6E2E8BA643F890",
    };

    /// <summary>The trail sample, written by the serializer: it is read and written back with the bytes of the file.</summary>
    private const string TrailSample = "HandTrail.vfx";

    /// <summary>The dissolve sample (ADR-0386), written by the serializer: it is read and written back with the bytes of the file.</summary>
    private const string DissolveSample = "SoldierDissolve.vfx";

    /// <summary>
    /// The samples written by the serializer after the base commit, with the version they are written at: they are read and
    /// written back with the bytes of their file. The trail sample holds trails (ADR-0380), <c>MeshMotion.vfx</c> a rotation
    /// track, a mesh flipbook (ADR-0384) and a draw order (ADR-0590), the dissolve sample the dissolve tracks (ADR-0386),
    /// <c>AnchorAxesHdr.vfx</c> the anchor axes, the position track of a mesh (ADR-0396) and the colour track of particles (ADR-0397),
    /// <c>SkinWalkSparks.vfx</c> a bone walk (ADR-0385, ADR-0395).
    /// </summary>
    private static readonly Dictionary<string, int> WrittenSamples = new(StringComparer.Ordinal)
    {
        [TrailSample] = VisualEffectAsset.TrailVersion,
        ["MeshMotion.vfx"] = VisualEffectAsset.DrawOrderVersion,
        ["AnchorDraws.vfx"] = VisualEffectAsset.AnchorDrawVersion,
        [DissolveSample] = VisualEffectAsset.DissolveVersion,
        ["AnchorAxesHdr.vfx"] = VisualEffectAsset.ParticleColorVersion,
        ["BackgroundSky.vfx"] = VisualEffectAsset.ElementViewVersion,
        ["TextureFlow.vfx"] = VisualEffectAsset.ElementViewVersion,
        ["MorphShapes.vfx"] = VisualEffectAsset.ElementViewVersion,
        ["CameraFrame.vfx"] = VisualEffectAsset.ElementViewVersion,
        ["AnchorPath.vfx"] = VisualEffectAsset.ElementViewVersion,
        ["CaptureGround.vfx"] = VisualEffectAsset.CaptureVersion,
        ["CaptureCut.vfx"] = VisualEffectAsset.CaptureVersion,
        ["CaptureGroup.vfx"] = VisualEffectAsset.CaptureVersion,
        ["LightningStrikes.vfx"] = VisualEffectAsset.BeamVersion,
        ["HandArc.vfx"] = VisualEffectAsset.BeamVersion,
        ["SkinWalkSparks.vfx"] = VisualEffectAsset.AnchorDrawVersion,
    };

    /// <summary>
    /// Every <c>.vfx</c> of <c>Projects/</c> that existed at the base commit is read and written back with the same version and
    /// the same bytes as the serializer of the base commit wrote them, and the same bytes from one write to the next. None holds a
    /// trail, so none moves to version 5. The written samples are read and written back at their version with the bytes of their
    /// file.
    /// </summary>
    [Fact]
    public void ProjectEffects_AreWrittenBackWithTheBytesOfTheBaseCommit()
    {
        string root = FindRepositoryRoot();
        string[] files = Directory.GetFiles(Path.Combine(root, "Projects"), "*.vfx", SearchOption.AllDirectories);
        Array.Sort(files, StringComparer.Ordinal);
        Assert.Equal(BaseWrites.Keys.Concat(WrittenSamples.Keys).OrderBy(name => name, StringComparer.Ordinal), files.Select(Path.GetFileName));

        foreach (string file in files)
        {
            JObject source = JObject.Parse(File.ReadAllText(file));
            var asset = new VisualEffectAsset();
            asset.Load(source);
            Assert.True(asset.Validate().IsValid, $"{file}: {string.Join("; ", asset.Validate().Errors)}");

            Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out JObject saved));
            Assert.Equal((int)source["version"]!, (int)saved["version"]!);
            string written = saved.ToString(Formatting.Indented);
            string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(written)));
            output.WriteLine($"{hash} {Path.GetFileName(file)}");
            if (WrittenSamples.TryGetValue(Path.GetFileName(file), out int sampleVersion))
            {
                Assert.Equal(sampleVersion, (int)saved["version"]!);
                Assert.Equal(File.ReadAllText(file).ReplaceLineEndings("\n"), written.ReplaceLineEndings("\n"));
            }
            else
            {
                Assert.Equal(BaseWrites[Path.GetFileName(file)], hash);
            }

            var reloaded = new VisualEffectAsset();
            reloaded.Load(JObject.Parse(written));
            Assert.True(EditorAssetJsonSerializer.TrySerialize(reloaded, out JObject again));
            Assert.Equal(written, again.ToString(Formatting.Indented));
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }
}
