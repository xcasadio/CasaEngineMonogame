using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The texture offset track of an effect mesh: the kind of two numbers, version 12 format and validation (ADR-0414).</summary>
public sealed class VisualEffectMeshUvOffsetFormatTests
{
    private const string Mesh = "\"type\": \"mesh\", \"model\": \"11111111-1111-1111-1111-111111111111\"";
    private const string Track = "\"tracks\": { \"uv_offset\": { \"keys\": [ { \"t\": 0.0, \"v\": { \"x\": 0.0, \"y\": 0.0 } }, { \"t\": 1.0, \"v\": { \"x\": 2.0, \"y\": -0.5 } } ] } }";

    private static string Effect(string element, int version = 12, string parameters = "") => $$"""
        {
          "id": "77777777-7777-7777-7777-777777777777",
          "name": "Flow",
          "type": "VisualEffectAsset",
          "version": {{version}},
          "schema_version": {{version}},
          "duration_seconds": 1.0,{{parameters}}
          "elements": [ { {{element}} } ]
        }
        """;

    private static VisualEffectAsset Load(string json)
    {
        var asset = new VisualEffectAsset();
        asset.Load(JObject.Parse(json));
        return asset;
    }

    private static void AssertError(string json, string path, string reason)
    {
        VisualEffectValidationResult result = Load(json).Validate();
        Assert.Contains(result.Errors, error => error.Path == path && error.Message.Contains(reason, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\"interpolation\": \"step\", ")]
    [InlineData("\"interpolation\": \"ease\", \"min\": -1.0, \"max\": 3.0, ")]
    public void TheTrack_IsReadAndWrittenBackAtVersion12(string settings)
    {
        string json = Effect($"{Mesh}, {Track.Replace("\"keys\"", settings + "\"keys\"", StringComparison.Ordinal)}");

        VisualEffectAsset asset = Load(json);

        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        EffectTrack track = asset.Elements[0].FindTrack(VisualEffectProperty.UvOffset)!;
        Assert.Equal(EffectTrackKind.Vector2, track.Kind);
        Assert.Equal(new Vector4(2f, -0.5f, 0f, 0f), track.Keys[1].Value);
        var saved = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, saved);
        Assert.Equal(JObject.Parse(json).ToString(Formatting.None), saved.ToString(Formatting.None));
    }

    [Fact]
    public void TheTrack_IsRefusedUnderVersion12()
        => AssertError(Effect($"{Mesh}, {Track}", version: 10), "elements[0].tracks.uv_offset", "requires visual effect version 12");

    [Fact]
    public void AFlipbook_DoesNotTakeATextureOffset()
        => AssertError(
            Effect($"{Mesh}, \"flipbook\": {{ \"columns\": 2, \"rows\": 2, \"frames_per_second\": 4.0 }}, {Track}"),
            "elements[0].tracks.uv_offset",
            "cannot be used with a flipbook");

    [Theory]
    [InlineData("\"type\": \"particles\", \"particle\": \"22222222-2222-2222-2222-222222222222\"")]
    [InlineData("\"type\": \"bound_meshes\", \"target\": { \"role\": \"caster\" }")]
    [InlineData("\"type\": \"trail\"")]
    public void AnotherElement_DoesNotTakeTheTrack(string element)
        => AssertError(Effect($"{element}, {Track}"), "elements[0].tracks.uv_offset", "cannot animate uv_offset");

    [Theory]
    [InlineData("1.0")]
    [InlineData("[ 1.0, 2.0 ]")]
    [InlineData("{ \"x\": 1.0 }")]
    [InlineData("{ \"x\": 1.0, \"y\": \"2\" }")]
    public void AWrongValue_IsRefusedWithItsPath(string value)
        => AssertError(
            Effect($"{Mesh}, \"tracks\": {{ \"uv_offset\": {{ \"keys\": [ {{ \"t\": 0.0, \"v\": {value} }} ] }} }}"),
            "elements[0].tracks.uv_offset.keys[0].v",
            "two finite numbers");

    [Fact]
    public void ATrackOfTwoNumbers_IsScaledAndBoundedOnItsTwoNumbersOnly()
    {
        var track = new EffectTrack(EffectTrackKind.Vector2, EffectTrackInterpolation.Linear) { Min = 0.5f, Max = 3f };
        track.AddVector2Key(0.0, Vector2.Zero);
        track.AddVector2Key(1.0, new Vector2(2f, 4f));

        Assert.Equal(new Vector4(2f, 3f, 0f, 0f), track.Evaluate(0.5, 2f));
        Assert.Equal(new Vector4(0.5f, 0.5f, 0f, 0f), track.Evaluate(0.0));
    }
}
