using CasaEngine.EditorServices;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The texture offset and scale tracks of a mesh element: track kind, version 13 format and validation (ADR-0414, ADR-0476).</summary>
public sealed class VisualEffectMeshUvFormatTests
{
    private const string ModelId = "11111111-1111-1111-1111-111111111111";

    private static string Full(int version = 13) => $$"""
        {
          "id": "44444444-4444-4444-4444-444444444444",
          "name": "Scroll",
          "type": "VisualEffectAsset",
          "version": {{version}},
          "schema_version": {{version}},
          "duration_seconds": 2.0,
          "parameters": { "speed": 1.0 },
          "elements": [
            {
              "type": "mesh",
              "model": "{{ModelId}}",
              "anchor": { "target": "$target" },
              "tracks": {
                "uv_offset": {
                  "interpolation": "step",
                  "scale_by": "speed",
                  "min": -4.0,
                  "max": 4.0,
                  "keys": [ { "t": 0.0, "v": { "x": 0.0, "y": 0.0 } }, { "t": 0.1, "v": { "x": 0.25, "y": 0.0 } }, { "t": 0.5, "v": { "x": 0.0, "y": 0.5 } } ]
                },
                "uv_scale": { "keys": [ { "t": 0.0, "v": { "x": 0.25, "y": -0.5 } } ] }
              }
            }
          ]
        }
        """;

    private static string WithTracks(string element, string tracks) => $$"""
        {
          "id": "44444444-4444-4444-4444-444444444444", "name": "E", "version": 13, "duration_seconds": 1.0,
          "elements": [ { {{element}}, "tracks": { {{tracks}} } } ]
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
        VisualEffectAssetJsonSerializer.Save(asset, node);
        return node;
    }

    private static void AssertError(VisualEffectValidationResult result, string path, string messagePart)
    {
        Assert.True(
            result.Errors.Any(error => error.Path == path && error.Message.Contains(messagePart, StringComparison.Ordinal)),
            $"No error at {path} with '{messagePart}': {string.Join("; ", result.Errors)}");
    }

    [Fact]
    public void Vector2Track_InterpolatesAndBoundsItsTwoComponentsOnly()
    {
        var track = new EffectTrack(EffectTrackKind.Vector2, EffectTrackInterpolation.Linear) { Min = 0.5f, Max = 3f };
        track.AddVector2Key(0.0, new Vector2(0f, 1f));
        track.AddVector2Key(1.0, new Vector2(2f, 3f));

        Assert.Equal(new Vector4(1f, 2f, 0f, 0f), track.Evaluate(0.5));
        Assert.Equal(new Vector4(2f, 3f, 0f, 0f), track.Evaluate(0.5, multiplier: 2f));
        Assert.Equal(new Vector4(0.5f, 1f, 0f, 0f), track.Evaluate(0.0));
    }

    [Fact]
    public void Vector2StepTrack_HoldsEachKeyForItsOwnDuration()
    {
        var track = new EffectTrack(EffectTrackKind.Vector2, EffectTrackInterpolation.Step);
        track.AddVector2Key(0.0, Vector2.Zero);
        track.AddVector2Key(0.1, new Vector2(0.25f, 0f));
        track.AddVector2Key(0.5, new Vector2(0f, 0.5f));

        Assert.Equal(Vector4.Zero, track.Evaluate(0.099));
        Assert.Equal(new Vector4(0.25f, 0f, 0f, 0f), track.Evaluate(0.1));
        Assert.Equal(new Vector4(0.25f, 0f, 0f, 0f), track.Evaluate(0.49));
        Assert.Equal(new Vector4(0f, 0.5f, 0f, 0f), track.Evaluate(0.5));
    }

    [Fact]
    public void BothTracks_AreReadAndWrittenBackAtVersion13()
    {
        VisualEffectAsset asset = Load(Full());
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        EffectTrack offset = asset.Elements[0].FindTrack(VisualEffectProperty.UvOffset)!;
        EffectTrack scale = asset.Elements[0].FindTrack(VisualEffectProperty.UvScale)!;
        Assert.Equal(EffectTrackKind.Vector2, offset.Kind);
        Assert.Equal(EffectTrackInterpolation.Step, offset.Interpolation);
        Assert.Equal(new Vector4(0.25f, -0.5f, 0f, 0f), scale.Keys[0].Value);

        JObject saved = Save(asset);
        Assert.True(JToken.DeepEquals(JObject.Parse(Full()), saved), saved.ToString());
        Assert.Equal(saved.ToString(), Save(Load(saved.ToString())).ToString());
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out JObject editorSaved));
        Assert.True(JToken.DeepEquals(saved, editorSaved));
    }

    [Theory]
    [InlineData(VisualEffectProperty.UvOffset, 12)]
    [InlineData(VisualEffectProperty.UvScale, 13)]
    public void OneTrack_AsksForItsVersion_AndRemovingItRestoresTheVersion(VisualEffectProperty property, int version)
    {
        VisualEffectAsset asset = Load(Full());
        VisualEffectElement mesh = asset.Elements[0];
        mesh.Tracks.RemoveAll(track => track.Property != property);
        Assert.Equal(version, (int)Save(asset)["version"]!);
        mesh.Tracks.Clear();
        Assert.Equal(VisualEffectAsset.LegacyWriteVersion, (int)Save(asset)["version"]!);
    }

    [Fact]
    public void BothTracks_AreRefusedUnderVersion10WithTheirPath()
    {
        VisualEffectValidationResult result = Load(Full(version: 10)).Validate();
        AssertError(result, "elements[0].tracks.uv_offset", "requires visual effect version 12");
        AssertError(result, "elements[0].tracks.uv_scale", "requires visual effect version 13");
        Assert.Equal(2, result.Errors.Count);
    }

    [Fact]
    public void AnOffsetInsideTheCellsOfAFlipbook_AsksForVersion13()
    {
        const string element = "\"type\": \"mesh\", \"model\": \"" + ModelId + "\", \"flipbook\": { \"columns\": 2, \"rows\": 2, \"frames_per_second\": 1.0 }";
        const string offset = "\"uv_offset\": { \"keys\": [ { \"t\": 0, \"v\": { \"x\": 0.5, \"y\": 0 } } ] }";
        VisualEffectAsset asset = Load(WithTracks(element, offset));
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        Assert.Equal(13, (int)Save(asset)["version"]!);

        VisualEffectValidationResult old = Load(WithTracks(element, offset).Replace("\"version\": 13", "\"version\": 12", StringComparison.Ordinal)).Validate();
        AssertError(old, "elements[0].tracks.uv_offset", "with a flipbook requires visual effect version 13");
        Assert.Single(old.Errors);
    }

    [Theory]
    [InlineData("0.5")]
    [InlineData("[ 0, 1 ]")]
    [InlineData("{ \"x\": 0 }")]
    [InlineData("{ \"x\": 0, \"y\": \"a\" }")]
    [InlineData("{ \"x\": 0, \"y\": 1e60 }")]
    public void AKeyThatIsNotTwoFiniteNumbers_IsRefusedWithItsPath(string value)
    {
        VisualEffectAsset asset = Load(WithTracks(
            $"\"type\": \"mesh\", \"model\": \"{ModelId}\"",
            $"\"uv_offset\": {{ \"keys\": [ {{ \"t\": 0, \"v\": {value} }} ] }}"));
        AssertError(asset.Validate(), "elements[0].tracks.uv_offset.keys[0].v", "two finite numbers");
    }

    [Theory]
    [InlineData("\"type\": \"particles\", \"particle\": \"" + ModelId + "\"", "particles")]
    [InlineData("\"type\": \"bound_meshes\", \"target\": \"Actor\"", "bound_meshes")]
    [InlineData("\"type\": \"trail\", \"anchor\": { \"target\": \"Actor\" }, \"segment_lifetime_seconds\": 0.1, \"base\": { \"x\": 0, \"y\": 0, \"z\": 0 }, \"tip\": { \"x\": 0, \"y\": 1, \"z\": 0 }", "trail")]
    public void OtherElements_RefuseBothTracks(string element, string type)
    {
        const string key = "{ \"keys\": [ { \"t\": 0, \"v\": { \"x\": 1, \"y\": 1 } } ] }";
        VisualEffectValidationResult result = Load(WithTracks(element, $"\"uv_offset\": {key}, \"uv_scale\": {key}")).Validate();
        AssertError(result, "elements[0].tracks.uv_offset", $"a {type} element cannot animate uv_offset");
        AssertError(result, "elements[0].tracks.uv_scale", $"a {type} element cannot animate uv_scale");
        Assert.Equal(2, result.Errors.Count);
    }

    [Fact]
    public void ATrackOfAnotherKind_IsRefused()
    {
        VisualEffectAsset asset = Load(Full());
        var wrong = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        wrong.AddVectorKey(0.0, Vector3.One);
        asset.Elements[0].Tracks[0] = new VisualEffectPropertyTrack(VisualEffectProperty.UvOffset, wrong);
        AssertError(asset.Validate(), "elements[0].tracks.uv_offset", "uv_offset takes Vector2");
    }
}
