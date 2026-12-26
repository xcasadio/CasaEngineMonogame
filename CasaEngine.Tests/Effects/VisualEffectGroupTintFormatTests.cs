using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The tint of a render group in a <c>.vfx</c> file: version 11 format and validation (ADR-0436 D6).</summary>
public sealed class VisualEffectGroupTintFormatTests
{
    private const string Color = """ "tint_color": { "interpolation": "step", "keys": [ { "t": 0.0, "v": [ 0.0, 0.0, 0.0 ] }, { "t": 1.0, "v": [ 0.5, 1.5, 0.125 ] } ] } """;
    private const string Amount = """ "tint_amount": { "keys": [ { "t": 0.0, "v": 0.0 }, { "t": 0.5, "v": 1.0 } ] } """;

    private static string Tint(int version = 11, string group = """ "group": "scenery", """, string tracks = Color + "," + Amount, string extra = "") => $$"""
        {
          "id": "77777777-7777-7777-7777-777777777777",
          "name": "Dark",
          "type": "VisualEffectAsset",
          "version": {{version}},
          "schema_version": {{version}},
          "duration_seconds": 2.0,
          "elements": [
            { "type": "group_tint", "name": "Night", "start_seconds": 0.25, "end_seconds": 1.5, {{group}} {{extra}} "tracks": { {{tracks}} } }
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

    private static void AssertOnlyError(string json, string path, string message)
    {
        VisualEffectValidationMessage error = Assert.Single(Load(json).Validate().Errors);
        Assert.Equal(path, error.Path);
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AGroupTint_IsReadAndWrittenBackAtVersion11()
    {
        VisualEffectAsset asset = Load(Tint());
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        var element = Assert.IsType<VisualEffectGroupTintElement>(Assert.Single(asset.Elements));
        Assert.Equal("scenery", element.Group);
        Assert.Equal("Night", element.Name);
        Assert.Equal(1.5f, element.FindTrack(VisualEffectProperty.TintColor)!.Keys[1].Value.Y);

        Assert.Equal(JObject.Parse(Tint()).ToString(Formatting.None), Save(asset).ToString(Formatting.None));
    }

    [Fact]
    public void AGroupTint_IsRefusedUnderVersion10WithItsPath()
        => AssertOnlyError(Tint(version: 10), "elements[0].type", "group_tint requires visual effect version 11.");

    [Theory]
    [InlineData("")]
    [InlineData(""" "group": "", """)]
    [InlineData(""" "group": "  ", """)]
    public void AGroupTintWithoutAGroup_IsRefused(string group)
        => AssertOnlyError(Tint(group: group), "elements[0].group", "needs the name of a render group");

    [Theory]
    [InlineData(Amount, "tint_color")]
    [InlineData(Color, "tint_amount")]
    public void AGroupTintWithoutOneOfItsTracks_IsRefused(string tracks, string missing)
        => AssertOnlyError(Tint(tracks: tracks), $"elements[0].tracks.{missing}", "is required by a group_tint element");

    [Fact]
    public void AnotherTrackOnAGroupTint_IsRefused()
        => AssertOnlyError(Tint(tracks: Color + "," + Amount + """, "opacity": { "keys": [ { "t": 0.0, "v": 1.0 } ] } """),
            "elements[0].tracks.opacity", "a group_tint element cannot animate opacity");

    [Theory]
    [InlineData("-0.1")]
    [InlineData("1.1")]
    public void AnAmountOutsideZeroToOne_IsRefused(string amount)
        => AssertOnlyError(Tint(tracks: Color + $$""", "tint_amount": { "keys": [ { "t": 0.0, "v": {{amount}} } ] } """),
            "elements[0].tracks.tint_amount.keys[0].v", "outside the range of the amount of a group tint");

    [Fact]
    public void AColorBelowZero_IsRefused()
        => AssertOnlyError(Tint(tracks: Amount + """, "tint_color": { "keys": [ { "t": 0.0, "v": [ 0.0, -0.5, 0.0 ] } ] } """),
            "elements[0].tracks.tint_color.keys[0].v", "the colour of a group tint");

    [Fact]
    public void AFileWithoutAGroupTint_KeepsItsVersionAndItsText()
    {
        const string version10 = """
            {
              "id": "77777777-7777-7777-7777-777777777777",
              "name": "Glow",
              "type": "VisualEffectAsset",
              "version": 10,
              "schema_version": 10,
              "duration_seconds": 1.0,
              "elements": [
                {
                  "type": "particles",
                  "particle": "22222222-2222-2222-2222-222222222222",
                  "anchor": { "position": { "x": 0.0, "y": 0.0, "z": 0.0 } },
                  "tracks": { "color": { "keys": [ { "t": 0.0, "v": [ 2.0, 1.5, 0.5 ] } ] } }
                }
              ]
            }
            """;
        Assert.Equal(JObject.Parse(version10).ToString(Formatting.Indented), Save(Load(version10)).ToString(Formatting.Indented));
    }
}
