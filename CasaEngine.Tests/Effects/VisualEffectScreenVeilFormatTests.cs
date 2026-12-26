using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The screen veil in a <c>.vfx</c> file: version 11 format and validation (ADR-0434 D7).</summary>
public sealed class VisualEffectScreenVeilFormatTests
{
    private const string Color = """ "color": { "keys": [ { "t": 0.0, "v": [ 1.0, 0.5, 0.25 ] } ] } """;
    private const string Flashes = """ "opacity": { "interpolation": "step", "keys": [ { "t": 0.0, "v": 1.0 }, { "t": 0.5, "v": 0.0 } ] } """;
    private const string Settings = """ "blend": "additive", "layer": "above_ui", "sort_order": 300, """;

    private static string Veil(int version = 11, string settings = "", string tracks = Color + "," + Flashes) => $$"""
        {
          "id": "77777777-7777-7777-7777-777777777777",
          "name": "Flash",
          "type": "VisualEffectAsset",
          "version": {{version}},
          "schema_version": {{version}},
          "duration_seconds": 2.0,
          "elements": [
            { "type": "screen_veil", "name": "White", "start_seconds": 0.25, "end_seconds": 1.5, {{settings}} "tracks": { {{tracks}} } }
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
    public void AVeilWithItsDefaults_WritesNoKeyForThem()
    {
        VisualEffectAsset asset = Load(Veil());
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        var element = Assert.IsType<VisualEffectScreenVeilElement>(Assert.Single(asset.Elements));
        Assert.Equal(SpriteBlendMode.AlphaBlend, element.Blend);
        Assert.Equal(ScreenEffectLayer.BelowUI, element.Layer);
        Assert.Null(element.SortOrder);

        Assert.Equal(JObject.Parse(Veil()).ToString(Formatting.None), Save(asset).ToString(Formatting.None));
    }

    [Theory]
    [InlineData(Settings)]
    [InlineData(""" "blend": "subtractive", """)]
    [InlineData(""" "layer": "above_ui", """)]
    [InlineData(""" "sort_order": 0, """)]
    public void AVeilWithItsSettings_IsReadAndWrittenBack(string settings)
    {
        VisualEffectAsset asset = Load(Veil(settings: settings));
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        Assert.Equal(JObject.Parse(Veil(settings: settings)).ToString(Formatting.None), Save(asset).ToString(Formatting.None));
    }

    [Fact]
    public void TheSettings_AreRead()
    {
        var element = Assert.IsType<VisualEffectScreenVeilElement>(Assert.Single(Load(Veil(settings: Settings)).Elements));
        Assert.Equal(SpriteBlendMode.Additive, element.Blend);
        Assert.Equal(ScreenEffectLayer.AboveUI, element.Layer);
        Assert.Equal(300, element.SortOrder);
    }

    [Fact]
    public void AVeil_IsRefusedUnderVersion10WithItsPath()
        => AssertOnlyError(Veil(version: 10), "elements[0].type", "screen_veil requires visual effect version 11.");

    [Theory]
    [InlineData(""" "blend": "opaque", """, "elements[0].blend", "must be one of alpha, additive, subtractive")]
    [InlineData(""" "layer": "middle", """, "elements[0].layer", "must be below_ui or above_ui")]
    [InlineData(""" "sort_order": 1.5, """, "elements[0].sort_order", "must be an integer")]
    public void AnUnknownSetting_IsRefusedWithItsPath(string settings, string path, string message)
        => AssertOnlyError(Veil(settings: settings), path, message);

    [Fact]
    public void ABlendOrALayerSetByCode_IsValidatedToo()
    {
        VisualEffectAsset asset = Load(Veil());
        var element = (VisualEffectScreenVeilElement)asset.Elements[0];
        element.Blend = SpriteBlendMode.Opaque;
        element.Layer = (ScreenEffectLayer)9;
        Assert.Equal(["elements[0].blend", "elements[0].layer"], asset.Validate().Errors.Select(error => error.Path));
    }

    [Fact]
    public void AVeilWithoutAColor_IsRefused()
        => AssertOnlyError(Veil(tracks: Flashes), "elements[0].tracks.color", "is required by a screen_veil element");

    [Fact]
    public void AnotherTrackOnAVeil_IsRefused()
        => AssertOnlyError(Veil(tracks: Color + """, "scale": { "keys": [ { "t": 0.0, "v": 1.0 } ] } """),
            "elements[0].tracks.scale", "a screen_veil element cannot animate scale");

    [Theory]
    [InlineData("-0.1")]
    [InlineData("1.1")]
    public void AnOpacityOutsideZeroToOne_IsRefused(string opacity)
        => AssertOnlyError(Veil(tracks: Color + $$""", "opacity": { "keys": [ { "t": 0.0, "v": {{opacity}} } ] } """),
            "elements[0].tracks.opacity.keys[0].v", "outside the range of the opacity of a screen veil");

    [Theory]
    [InlineData("[ 0.0, -0.5, 0.0 ]")]
    [InlineData("[ 0.0, 0.0, 1.5 ]")]
    public void AColorOutsideZeroToOne_IsRefused(string color)
        => AssertOnlyError(Veil(tracks: $$""" "color": { "keys": [ { "t": 0.0, "v": {{color}} } ] } """),
            "elements[0].tracks.color.keys[0].v", "the colour of a screen veil");
}
