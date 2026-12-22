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

/// <summary>The dissolve tracks and the noise size of a bound meshes element: version 8 format and validation (ADR-0359).</summary>
public sealed class VisualEffectDissolveFormatTests
{
    private static readonly Guid ModelId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ParticleId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static string FullDissolve(int version = 8) => $$"""
        {
          "id": "55555555-5555-5555-5555-555555555555", "name": "Dissolve", "type": "VisualEffectAsset",
          "version": {{version}}, "schema_version": {{version}}, "duration_seconds": 1.5,
          "elements": [{
            "type": "bound_meshes", "name": "Body", "target": "$actor", "dissolve_noise_cells": 12.5,
            "tracks": {
              "dissolve_amount": { "keys": [ { "t": 0.0, "v": 0.0 }, { "t": 1.5, "v": 1.0 } ] },
              "dissolve_edge_color": { "keys": [ { "t": 0.0, "v": [ 2.0, 0.86, 0.4 ] } ] },
              "dissolve_edge_width": { "interpolation": "step", "keys": [ { "t": 0.0, "v": 0.09 } ] }
            }
          }]
        }
        """;

    private static string OneElement(string element, int version) => $$"""
        { "id": "55555555-5555-5555-5555-555555555555", "name": "Dissolve", "version": {{version}}, "duration_seconds": 1.0, "elements": [ {{element}} ] }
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
        Assert.Contains(result.Errors, error => error.Path == path && error.Message.Contains(messagePart, StringComparison.Ordinal));
    }

    private static EffectTrack Track(EffectTrackKind kind, Vector4 value)
    {
        var track = new EffectTrack(kind, EffectTrackInterpolation.Linear);
        track.AddKey(0.0, value);
        return track;
    }

    private static VisualEffectAsset BoundWith(VisualEffectProperty property, Vector4 value, float noiseCells = SkinnedDissolve.DefaultNoiseCells)
    {
        var bound = new VisualEffectBoundMeshesElement { Target = "Actor", DissolveNoiseCells = noiseCells };
        bound.Tracks.Add(new VisualEffectPropertyTrack(property, Track(VisualEffectProperties.GetFixedKind(property)!.Value, value)));
        var asset = new VisualEffectAsset { DurationSeconds = 1.0 };
        asset.Elements.Add(bound);
        return asset;
    }

    [Fact]
    public void TheNewProperties_AreAddedAtTheEndOfTheEnum()
    {
        Assert.Equal(7, (int)VisualEffectProperty.Visible);
        Assert.Equal(8, (int)VisualEffectProperty.Rotation);
        Assert.Equal(9, (int)VisualEffectProperty.DissolveAmount);
        Assert.Equal(10, (int)VisualEffectProperty.DissolveEdgeColor);
        Assert.Equal(11, (int)VisualEffectProperty.DissolveEdgeWidth);
        Assert.Equal("dissolve_amount", VisualEffectProperties.GetName(VisualEffectProperty.DissolveAmount));
        Assert.Equal("dissolve_edge_color", VisualEffectProperties.GetName(VisualEffectProperty.DissolveEdgeColor));
        Assert.Equal("dissolve_edge_width", VisualEffectProperties.GetName(VisualEffectProperty.DissolveEdgeWidth));
        Assert.Equal(EffectTrackKind.Number, VisualEffectProperties.GetFixedKind(VisualEffectProperty.DissolveAmount));
        Assert.Equal(EffectTrackKind.Color, VisualEffectProperties.GetFixedKind(VisualEffectProperty.DissolveEdgeColor));
        Assert.Equal(EffectTrackKind.Number, VisualEffectProperties.GetFixedKind(VisualEffectProperty.DissolveEdgeWidth));
        Assert.True(VisualEffectProperties.TryParse("dissolve_edge_color", out VisualEffectProperty parsed));
        Assert.Equal(VisualEffectProperty.DissolveEdgeColor, parsed);
    }

    [Fact]
    public void FullDissolve_RoundTripsInVersionEightWithStableBytes()
    {
        Assert.Equal(8, VisualEffectAsset.DissolveVersion);
        VisualEffectAsset asset = Load(FullDissolve());
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));

        VisualEffectBoundMeshesElement bound = Assert.IsType<VisualEffectBoundMeshesElement>(Assert.Single(asset.Elements));
        Assert.Equal(12.5f, bound.DissolveNoiseCells);
        EffectTrack amount = bound.FindTrack(VisualEffectProperty.DissolveAmount)!;
        Assert.Equal(2, amount.KeyCount);
        Assert.Equal(1f, amount.Keys[1].Value.X);
        Assert.Equal(new Vector4(2f, 0.86f, 0.4f, 0f), bound.FindTrack(VisualEffectProperty.DissolveEdgeColor)!.Keys[0].Value);
        EffectTrack width = bound.FindTrack(VisualEffectProperty.DissolveEdgeWidth)!;
        Assert.Equal(EffectTrackInterpolation.Step, width.Interpolation);
        Assert.Equal(0.09f, width.Keys[0].Value.X);

        JObject saved = Save(asset);
        Assert.Equal(8, (int)saved["version"]!);
        Assert.Equal(8, (int)saved["schema_version"]!);
        Assert.Equal(12.5, (double)saved["elements"]![0]!["dissolve_noise_cells"]!);
        string written = saved.ToString(Formatting.Indented);

        VisualEffectAsset reloaded = Load(written);
        Assert.True(reloaded.Validate().IsValid, string.Join("; ", reloaded.Validate().Errors));
        Assert.Equal(written, Save(reloaded).ToString(Formatting.Indented));
    }

    [Fact]
    public void EditorSerializer_SavesADissolveLikeTheRuntimeSerializer()
    {
        VisualEffectAsset asset = Load(FullDissolve());
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out JObject root));
        Assert.Equal(Save(asset).ToString(Formatting.None), root.ToString(Formatting.None));
    }

    [Fact]
    public void TheDefaultNoiseSize_IsNotWritten_AndKeepsTheOlderVersion()
    {
        VisualEffectAsset asset = BoundWith(VisualEffectProperty.TintAmount, new Vector4(0.5f, 0f, 0f, 0f));
        JObject saved = Save(asset);
        Assert.Equal(1, (int)saved["version"]!);
        Assert.Null(saved["elements"]![0]!["dissolve_noise_cells"]);

        ((VisualEffectBoundMeshesElement)asset.Elements[0]).DissolveNoiseCells = 4f;
        saved = Save(asset);
        Assert.Equal(8, (int)saved["version"]!);
        Assert.Equal(4.0, (double)saved["elements"]![0]!["dissolve_noise_cells"]!);
    }

    [Theory]
    [InlineData(VisualEffectProperty.DissolveAmount)]
    [InlineData(VisualEffectProperty.DissolveEdgeColor)]
    [InlineData(VisualEffectProperty.DissolveEdgeWidth)]
    public void EachDissolveTrack_IsWrittenInVersionEight(VisualEffectProperty property)
    {
        Vector4 value = property == VisualEffectProperty.DissolveEdgeColor ? new Vector4(1f, 0.5f, 0.25f, 0f) : new Vector4(0.5f, 0f, 0f, 0f);
        Assert.Equal(8, (int)Save(BoundWith(property, value))["version"]!);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(7)]
    public void DissolveKeysUnderAnOlderVersion_AreRefusedWithTheirPath(int version)
    {
        VisualEffectAsset asset = Load(FullDissolve(version));
        VisualEffectValidationResult result = asset.Validate();
        AssertError(result, "elements[0].dissolve_noise_cells", "requires visual effect version 8");
        AssertError(result, "elements[0].tracks.dissolve_amount", "requires visual effect version 8");
        AssertError(result, "elements[0].tracks.dissolve_edge_color", "requires visual effect version 8");
        AssertError(result, "elements[0].tracks.dissolve_edge_width", "requires visual effect version 8");
        Assert.Equal(4, result.Errors.Count);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    public void VersionsSixAndSeven_WithoutADissolveKey_AreRead(int version)
    {
        VisualEffectAsset asset = Load(OneElement("""
            { "type": "bound_meshes", "target": "Actor", "tracks": { "tint_amount": { "keys": [ { "t": 0, "v": 0.5 } ] } } }
            """, version));
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        Assert.Equal(1, (int)Save(asset)["version"]!);
    }

    [Fact]
    public void DissolveTracks_AreRefusedOnMeshParticlesAndTrailElements()
    {
        VisualEffectAsset asset = Load(OneElement($$"""
            { "type": "mesh", "model": "{{ModelId}}", "tracks": { "dissolve_amount": { "keys": [ { "t": 0, "v": 0.5 } ] } } },
            { "type": "particles", "particle": "{{ParticleId}}", "tracks": { "dissolve_edge_color": { "keys": [ { "t": 0, "v": [ 1, 1, 1 ] } ] } } },
            { "type": "trail", "anchor": { "target": "Actor" }, "base": { "x": 0, "y": 0, "z": 0 }, "tip": { "x": 0, "y": 1, "z": 0 },
              "segment_lifetime_seconds": 0.1, "tracks": { "dissolve_edge_width": { "keys": [ { "t": 0, "v": 0.1 } ] } } }
            """, 8));

        VisualEffectValidationResult result = asset.Validate();
        AssertError(result, "elements[0].tracks.dissolve_amount", "a mesh element cannot animate dissolve_amount");
        AssertError(result, "elements[1].tracks.dissolve_edge_color", "a particles element cannot animate dissolve_edge_color");
        AssertError(result, "elements[2].tracks.dissolve_edge_width", "a trail element cannot animate dissolve_edge_width");

        foreach (VisualEffectElementType type in Enum.GetValues<VisualEffectElementType>())
        {
            foreach (VisualEffectProperty property in new[] { VisualEffectProperty.DissolveAmount, VisualEffectProperty.DissolveEdgeColor, VisualEffectProperty.DissolveEdgeWidth })
            {
                Assert.Equal(type == VisualEffectElementType.BoundMeshes, VisualEffectProperties.IsAllowed(type, property));
            }
        }
    }

    [Fact]
    public void TheNoiseSize_IsRefusedOutsideABoundMeshesElement()
    {
        VisualEffectAsset asset = Load(OneElement($$"""{ "type": "mesh", "model": "{{ModelId}}", "dissolve_noise_cells": 4 }""", 8));
        AssertError(asset.Validate(), "elements[0].dissolve_noise_cells", "only supported on bound_meshes elements");
    }

    [Theory]
    [InlineData("dissolve_amount", "-0.1")]
    [InlineData("dissolve_amount", "1.5")]
    [InlineData("dissolve_edge_width", "-0.01")]
    [InlineData("dissolve_edge_width", "2")]
    public void AnAmountOrAWidthOutsideZeroToOne_IsRefusedWithTheKeyPath(string property, string value)
    {
        VisualEffectAsset asset = Load(OneElement($$"""
            { "type": "bound_meshes", "target": "Actor", "tracks": { "{{property}}": { "keys": [ { "t": 0, "v": 0.5 }, { "t": 1, "v": {{value}} } ] } } }
            """, 8));
        VisualEffectValidationResult result = asset.Validate();
        AssertError(result, $"elements[0].tracks.{property}.keys[1].v", "(0 to 1)");
        Assert.Single(result.Errors);
    }

    [Fact]
    public void AnEdgeColour_AcceptsComponentsAboveOne_AndRefusesNegativeOnes()
    {
        VisualEffectAsset bright = Load(OneElement("""
            { "type": "bound_meshes", "target": "Actor", "tracks": { "dissolve_edge_color": { "keys": [ { "t": 0, "v": [ 4, 1.5, 0 ] } ] } } }
            """, 8));
        Assert.True(bright.Validate().IsValid, string.Join("; ", bright.Validate().Errors));

        VisualEffectAsset negative = Load(OneElement("""
            { "type": "bound_meshes", "target": "Actor", "tracks": { "dissolve_edge_color": { "keys": [ { "t": 0, "v": [ 1, -0.5, 0 ] } ] } } }
            """, 8));
        AssertError(negative.Validate(), "elements[0].tracks.dissolve_edge_color.keys[0].v", "0 or more");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-2")]
    public void ANoiseSizeOfZeroOrLess_IsRefused(string value)
    {
        VisualEffectAsset asset = Load(OneElement($$"""{ "type": "bound_meshes", "target": "Actor", "dissolve_noise_cells": {{value}} }""", 8));
        AssertError(asset.Validate(), "elements[0].dissolve_noise_cells", "finite number above 0");
    }

    [Fact]
    public void ANonFiniteNoiseSize_IsRefused()
    {
        VisualEffectAsset asset = BoundWith(VisualEffectProperty.DissolveAmount, Vector4.Zero, float.PositiveInfinity);
        AssertError(asset.Validate(), "elements[0].dissolve_noise_cells", "finite number above 0");
    }

    [Fact]
    public void ANoiseSizeThatIsNotANumber_IsReportedByTheReader()
    {
        VisualEffectAsset asset = Load(OneElement("""{ "type": "bound_meshes", "target": "Actor", "dissolve_noise_cells": "big" }""", 8));
        Assert.Contains(asset.Validate().Errors, error => error.Path == "elements[0].dissolve_noise_cells");
        Assert.Equal(SkinnedDissolve.DefaultNoiseCells, ((VisualEffectBoundMeshesElement)asset.Elements[0]).DissolveNoiseCells);
    }

    [Fact]
    public void TheEditor_StartsANewDissolveTrackAtItsNeutralOrSuggestedValue()
    {
        Assert.Equal(Vector4.Zero, VisualEffectAssetEditing.GetDefaultValue(VisualEffectProperty.DissolveAmount));
        Assert.Equal(new Vector4(1f, 0.43f, 0.2f, 0f), VisualEffectAssetEditing.GetDefaultValue(VisualEffectProperty.DissolveEdgeColor));
        Assert.Equal(new Vector4(0.09f, 0f, 0f, 0f), VisualEffectAssetEditing.GetDefaultValue(VisualEffectProperty.DissolveEdgeWidth));

        var bound = new VisualEffectBoundMeshesElement { Target = "Actor" };
        List<VisualEffectProperty> addable = VisualEffectAssetEditing.GetAddableProperties(bound);
        Assert.Contains(VisualEffectProperty.DissolveAmount, addable);
        Assert.Contains(VisualEffectProperty.DissolveEdgeColor, addable);
        Assert.Contains(VisualEffectProperty.DissolveEdgeWidth, addable);
        Assert.DoesNotContain(VisualEffectProperty.DissolveAmount, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectMeshElement()));
        Assert.True(VisualEffectAssetEditing.TryAddTrack(bound, VisualEffectProperty.DissolveEdgeColor));
        Assert.Equal(new Vector4(1f, 0.43f, 0.2f, 0f), bound.FindTrack(VisualEffectProperty.DissolveEdgeColor)!.Keys[0].Value);
    }
}
