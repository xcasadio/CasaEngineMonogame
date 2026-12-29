using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The beam element of a visual effect: version 15 format, defaults and validation (ADR-0416).</summary>
public sealed class VisualEffectBeamFormatTests
{
    private const string Texture = "33333333-3333-3333-3333-333333333333";
    private const string Ends = """ "end_anchor": { "target": "Foe" } """;
    private const string Minimal = Ends + """, "width": 0.25 """;

    private const string Full = """
        {
          "type": "beam", "name": "Bolt", "start_seconds": 0.1, "end_seconds": 0.8,
          "anchor": { "target": "$target", "bone": "Hand", "bone_pose_sample": "step_start", "offset": { "x": 0.0, "y": 12.0, "z": 0.0 } },
          "end_anchor": { "target": "$target", "bone": "Head", "bone_pose_sample": "step_start", "follow": false },
          "segments": 20, "width": 0.25,
          "width_over_length": { "keys": [ { "time": 0.0, "value": 1.0 }, { "time": 1.0, "value": 0.5 } ] },
          "color_over_length": {
            "color_keys": [ { "time": 0.0, "color": { "r": 255, "g": 128, "b": 0, "a": 255 }, "intensity": 4.0 } ],
            "alpha_keys": [ { "time": 0.5, "alpha": 0.25 } ]
          },
          "jitter": 0.5, "jitter_interval_seconds": 0.15, "jitter_smooth": true, "jitter_scroll_speed": -1.5,
          "branches": { "count": 3, "length_min": 0.1, "length_max": 0.5, "angle_degrees": 45.0, "segments": 4, "width_scale": 0.25 },
          "texture": "33333333-3333-3333-3333-333333333333", "texture_mode": "tile", "texture_tile_length": 2.0,
          "blend": "subtractive",
          "tracks": {
            "visible_length": { "keys": [ { "t": 0.0, "v": 0.0 }, { "t": 0.3, "v": 1.0 } ] },
            "uv_offset": { "keys": [ { "t": 0.0, "v": { "x": 0.0, "y": 0.0 } }, { "t": 1.0, "v": { "x": -2.0, "y": 0.0 } } ] }
          }
        }
        """;

    private static string Effect(string element, int version = 15) => $$"""
        {
          "id": "44444444-4444-4444-4444-444444444444", "name": "Beam", "type": "VisualEffectAsset",
          "version": {{version}}, "schema_version": {{version}}, "duration_seconds": 1.0, "elements": [ {{element}} ]
        }
        """;

    private static string Beam(string keys) => Effect($$"""{ "type": "beam", {{keys}} }""");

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

    private static void AssertValid(VisualEffectAsset asset)
        => Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));

    private static void AssertError(string json, string path, string messagePart)
    {
        IReadOnlyList<VisualEffectValidationMessage> errors = Load(json).Validate().Errors;
        Assert.True(errors.Any(error => error.Path == path && error.Message.Contains(messagePart, StringComparison.Ordinal)),
            $"expected '{path}: {messagePart}' in: {string.Join("; ", errors)}");
    }

    [Fact]
    public void FullBeam_RoundTripsWithStableBytesAndKeepsEveryField()
    {
        VisualEffectAsset asset = Load(Effect(Full));
        AssertValid(asset);
        var beam = Assert.IsType<VisualEffectBeamElement>(Assert.Single(asset.Elements));
        Assert.Equal(VisualEffectElementType.Beam, beam.Type);
        Assert.Equal("Hand", beam.Anchor!.Bone);
        Assert.Equal("Head", beam.EndAnchor!.Bone);
        Assert.False(beam.EndAnchor.Follow);
        Assert.Equal(20, beam.Segments);
        Assert.Equal(0.25f, beam.Width);
        Assert.Equal(0.75f, beam.WidthOverLength!.Evaluate(0.5f));
        Assert.Equal(4f, beam.ColorOverLength!.EvaluateIntensity(0f));
        Assert.Equal(new Color(255, 128, 0, 64), beam.ColorOverLength.Evaluate(0f));
        Assert.Equal(0.5f, beam.Jitter);
        Assert.Equal(0.15, beam.JitterIntervalSeconds);
        Assert.True(beam.JitterSmooth);
        Assert.Equal(-1.5f, beam.JitterScrollSpeed);
        Assert.Equal((3, 0.1f, 0.5f, 45f, 4, 0.25f), (beam.Branches!.Count, beam.Branches.LengthMin, beam.Branches.LengthMax,
            beam.Branches.AngleDegrees, beam.Branches.Segments, beam.Branches.WidthScale));
        Assert.Equal(Guid.Parse(Texture), beam.TextureAssetId);
        Assert.Equal(VisualEffectBeamTextureMode.Tile, beam.TextureMode);
        Assert.Equal(2f, beam.TextureTileLength);
        Assert.Equal(RiggedMaterialBlendMode.Subtractive, beam.Blend);

        JObject saved = Save(asset);
        Assert.Equal(15, (int)saved["version"]!);
        Assert.Equal(15, (int)saved["schema_version"]!);
        Assert.True(JToken.DeepEquals(JObject.Parse(Full), JObject.Parse(saved["elements"]![0]!.ToString())), saved.ToString());
        string first = saved.ToString(Formatting.Indented);
        Assert.Equal(first, Save(Load(first)).ToString(Formatting.Indented));
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out JObject editorSaved));
        Assert.True(JToken.DeepEquals(saved, editorSaved));
    }

    [Fact]
    public void MinimalBeam_TakesTheDefaultsAndDoesNotWriteThem()
    {
        VisualEffectAsset asset = Load(Beam(Minimal + """, "branches": { "count": 1 } """));
        AssertValid(asset);
        var beam = Assert.IsType<VisualEffectBeamElement>(Assert.Single(asset.Elements));
        Assert.Null(beam.Anchor);
        Assert.Equal(16, beam.Segments);
        Assert.Equal((0f, 0.0, false, 0f), (beam.Jitter, beam.JitterIntervalSeconds, beam.JitterSmooth, beam.JitterScrollSpeed));
        Assert.Null(beam.WidthOverLength);
        Assert.Null(beam.ColorOverLength);
        Assert.Null(beam.TextureAssetId);
        Assert.Equal(VisualEffectBeamTextureMode.Stretch, beam.TextureMode);
        Assert.Equal(RiggedMaterialBlendMode.Alpha, beam.Blend);
        Assert.Equal((0.2f, 0.4f, 30f, 6, 0.5f), (beam.Branches!.LengthMin, beam.Branches.LengthMax, beam.Branches.AngleDegrees,
            beam.Branches.Segments, beam.Branches.WidthScale));

        var saved = (JObject)Save(asset)["elements"]![0]!;
        Assert.Equal(["type", "end_anchor", "width", "branches"], saved.Properties().Select(property => property.Name));
        Assert.Equal(["count"], ((JObject)saved["branches"]!).Properties().Select(property => property.Name));
    }

    [Theory]
    [InlineData("alpha")]
    [InlineData("additive")]
    [InlineData("subtractive")]
    public void EveryBlend_IsAcceptedOnTheElementAndOnItsTrack(string blend)
        => AssertValid(Load(Beam($$"""{{Minimal}}, "blend": "{{blend}}", "tracks": { "blend": { "keys": [ { "t": 0, "v": "{{blend}}" } ] } } """)));

    [Fact]
    public void Beam_IsRefusedUnderVersion15() => AssertError(Effect(Full, version: 12), "elements[0].type", "beam requires visual effect version 15");

    [Theory]
    [InlineData(""" "width": 1 """, "end_anchor", "is required")]
    [InlineData(Ends, "width", "greater than zero")]
    [InlineData(Ends + """, "width": 0 """, "width", "greater than zero")]
    [InlineData(Ends + """, "width": "1" """, "width", "must be a number")]
    [InlineData(Minimal + """, "segments": 0 """, "segments", "from 1 to 64")]
    [InlineData(Minimal + """, "segments": 65 """, "segments", "from 1 to 64")]
    [InlineData(Minimal + """, "segments": 1.5 """, "segments", "must be an integer")]
    [InlineData(Minimal + """, "segments": 1, "branches": { "count": 1 } """, "segments", "2 or more with branches")]
    [InlineData(Minimal + """, "width_over_length": { "keys": [] } """, "width_over_length", "at least one key")]
    [InlineData(Minimal + """, "width_over_length": { "keys": [ { "time": 0, "value": -1 } ] } """, "width_over_length.keys[0].value", "zero or more")]
    [InlineData(Minimal + """, "width_over_length": { "keys": [ { "time": 2, "value": 1 } ] } """, "width_over_length.keys[0].time", "from 0 to 1")]
    [InlineData(Minimal + """, "width_over_length": { "keys": [ { "value": 1 } ] } """, "width_over_length.keys[0].time", "is missing")]
    [InlineData(Minimal + """, "width_over_length": 1 """, "width_over_length", "must be an object")]
    [InlineData(Minimal + """, "color_over_length": { } """, "color_over_length", "at least one key")]
    [InlineData(Minimal + """, "color_over_length": { "color_keys": 1 } """, "color_over_length.color_keys", "must be an array")]
    [InlineData(Minimal + """, "color_over_length": { "color_keys": [ { "time": 0 } ] } """, "color_over_length.color_keys[0].color", "is missing")]
    [InlineData(Minimal + """, "color_over_length": { "color_keys": [ { "time": 0, "color": { "r": 300, "g": 0, "b": 0, "a": 0 } } ] } """, "color_over_length.color_keys[0].color.r", "0 to 255")]
    [InlineData(Minimal + """, "color_over_length": { "color_keys": [ { "time": 0, "color": { "r": 0, "g": 0, "b": 0, "a": 0 }, "intensity": -1 } ] } """, "color_over_length.color_keys[0].intensity", "zero or more")]
    [InlineData(Minimal + """, "color_over_length": { "alpha_keys": [ { "time": 0, "alpha": 2 } ] } """, "color_over_length.alpha_keys[0].alpha", "from 0 to 1")]
    [InlineData(Minimal + """, "jitter": -1 """, "jitter", "zero or more")]
    [InlineData(Minimal + """, "jitter": 1e60 """, "jitter", "finite number")]
    [InlineData(Minimal + """, "jitter_interval_seconds": -1 """, "jitter_interval_seconds", "zero or more")]
    [InlineData(Minimal + """, "jitter_smooth": 1 """, "jitter_smooth", "true or false")]
    [InlineData(Minimal + """, "jitter_scroll_speed": "fast" """, "jitter_scroll_speed", "must be a number")]
    [InlineData(Minimal + """, "texture": "00000000-0000-0000-0000-000000000000" """, "texture", "must name a texture")]
    [InlineData(Minimal + """, "texture_mode": "repeat" """, "texture_mode", "stretch, repeat_per_segment, tile")]
    [InlineData(Minimal + """, "texture_mode": "tile" """, "texture_tile_length", "is required")]
    [InlineData(Minimal + """, "texture_mode": "tile", "texture_tile_length": 0 """, "texture_tile_length", "greater than zero")]
    [InlineData(Minimal + """, "texture_tile_length": 1 """, "texture_tile_length", "only used with texture_mode tile")]
    [InlineData(Minimal + """, "blend": "screen" """, "blend", "alpha, additive, subtractive")]
    [InlineData(Minimal + """, "branches": { } """, "branches.count", "from 1 to 8")]
    [InlineData(Minimal + """, "branches": { "count": 9 } """, "branches.count", "from 1 to 8")]
    [InlineData(Minimal + """, "branches": { "count": 1, "length_min": 0 } """, "branches.length_min", "above 0")]
    [InlineData(Minimal + """, "branches": { "count": 1, "length_max": 1.5 } """, "branches.length_max", "at most 1")]
    [InlineData(Minimal + """, "branches": { "count": 1, "length_min": 0.5 } """, "branches.length_max", "must be length_min")]
    [InlineData(Minimal + """, "branches": { "count": 1, "angle_degrees": 91 } """, "branches.angle_degrees", "from 0 to 90")]
    [InlineData(Minimal + """, "branches": { "count": 1, "segments": 65 } """, "branches.segments", "from 1 to 64")]
    [InlineData(Minimal + """, "branches": { "count": 1, "width_scale": 0 } """, "branches.width_scale", "above 0")]
    [InlineData(Minimal + """, "branches": { "count": 1, "depth": 2 } """, "branches.depth", "is not supported")]
    [InlineData(Minimal + """, "branches": 3 """, "branches", "must be an object")]
    [InlineData(Minimal + """, "path": { } """, "path", "is not supported in a beam element")]
    [InlineData(Minimal + """, "jiter": 1 """, "jiter", "is not supported in a beam element")]
    [InlineData(Minimal + """, "tracks": { "visible_length": { "keys": [ { "t": 0, "v": 1.5 } ] } } """, "tracks.visible_length.keys[0].v", "0 to 1")]
    [InlineData(Minimal + """, "tracks": { "color": { "keys": [ { "t": 0, "v": [ -1, 0, 0 ] } ] } } """, "tracks.color.keys[0].v", "0 or more")]
    [InlineData(Minimal + """, "tracks": { "path_progress": { "keys": [ { "t": 0, "v": 0 } ] } } """, "tracks.path_progress", "a beam element cannot animate")]
    [InlineData(Minimal + """, "tracks": { "scale": { "keys": [ { "t": 0, "v": 1 } ] } } """, "tracks.scale", "a beam element cannot animate")]
    public void InvalidValue_IsRefusedWithItsPath(string keys, string path, string message) => AssertError(Beam(keys), $"elements[0].{path}", message);

    [Theory]
    [InlineData("anchor", """{ "camera": { "distance": 5 } }""", "camera", "no place in the world")]
    [InlineData("end_anchor", """{ "camera": { "distance": 5 } }""", "camera", "no place in the world")]
    [InlineData("anchor", """{ "target": "Foe", "inherit_bone_rotation": true }""", "inherit_bone_rotation", "no orientation")]
    [InlineData("end_anchor", """{ "target": "Foe", "inherit_bone_rotation": true }""", "inherit_bone_rotation", "no orientation")]
    [InlineData("end_anchor", """{ "target": "Foe", "bone_walk": "skin" }""", "bone_walk", "draws one bone")]
    public void Ends_RefuseWhatABeamCannotTake(string end, string anchor, string key, string message)
    {
        string other = end == "anchor" ? """, "end_anchor": { "target": "Foe" } """ : string.Empty;
        AssertError(Beam($$""" "width": 1, "{{end}}": {{anchor}}{{other}} """), $"elements[0].{end}.{key}", message);
    }

    [Fact]
    public void FirstEnd_CanDrawItsBoneFromAWalk()
    {
        JObject node = JObject.Parse(Beam(Minimal + """, "anchor": { "target": "Foe", "bone_walk": "skin" } """));
        node["bone_walks"] = JObject.Parse("""{ "skin": { "target": "Foe", "law": "uniform" } }""");
        AssertValid(Load(node.ToString()));
    }

    [Theory]
    [InlineData("""{ "type": "mesh", "model": "33333333-3333-3333-3333-333333333333", """)]
    [InlineData("""{ "type": "particles", "particle": "33333333-3333-3333-3333-333333333333", """)]
    [InlineData("""{ "type": "bound_meshes", "target": "Foe", """)]
    public void VisibleLength_IsRefusedOnAnotherElement(string element)
        => AssertError(Effect(element + """ "tracks": { "visible_length": { "keys": [ { "t": 0, "v": 1 } ] } } }"""),
            "elements[0].tracks.visible_length", "cannot animate visible_length");

    [Fact]
    public void UndefinedValues_AreRefusedByTheValidator()
    {
        var beam = new VisualEffectBeamElement
        {
            EndAnchor = new EffectAnchorData { Target = "Foe" },
            Width = float.NaN,
            Jitter = float.PositiveInfinity,
            JitterIntervalSeconds = double.NaN,
            JitterScrollSpeed = float.NaN,
            TextureMode = (VisualEffectBeamTextureMode)9,
            Blend = (RiggedMaterialBlendMode)9,
            Branches = new VisualEffectBeamBranches { Count = 1, AngleDegrees = float.NaN, WidthScale = float.NaN },
        };
        var asset = new VisualEffectAsset();
        asset.Elements.Add(beam);
        Assert.Equal(
            ["width", "jitter", "jitter_interval_seconds", "jitter_scroll_speed", "texture_mode", "blend", "branches.angle_degrees", "branches.width_scale"],
            asset.Validate().Errors.Select(error => error.Path["elements[0].".Length..]));
    }
}
