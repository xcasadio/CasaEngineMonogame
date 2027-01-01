using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The smoothing of a trail element in a <c>.vfx</c>: format, version 17 and validation (ADR-0418).</summary>
public sealed class VisualEffectTrailSmoothingFormatTests
{
    private const string Band = """ "anchor": { "target": "Actor" }, "segment_lifetime_seconds": 0.2, "base": { "x": 0.0, "y": 0.0, "z": 0.0 }, "tip": { "x": 0.0, "y": 1.0, "z": 0.0 } """;

    private static string Effect(string keys, int version = 17) => $$"""
        {
          "id": "44444444-4444-4444-4444-444444444444", "name": "Smooth", "version": {{version}}, "duration_seconds": 1.0,
          "elements": [ { "type": "trail", {{keys}} } ]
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

    private static void AssertError(VisualEffectAsset asset, string path, string messagePart)
        => Assert.Contains(asset.Validate().Errors, error => error.Path == path && error.Message.Contains(messagePart, StringComparison.Ordinal));

    [Theory]
    [InlineData(Band)]
    [InlineData(""" "anchor": { "target": "Actor" }, "segment_lifetime_seconds": 0.2, "mode": "line", "width": 0.25 """)]
    public void ASmoothedTrail_RoundTripsAsVersion17(string trail)
    {
        VisualEffectAsset asset = Load(Effect(trail + """, "smoothing": { "max_segment_length": 0.25, "max_subdivisions": 4 }"""));

        Assert.Empty(asset.Validate().Errors);
        var element = (VisualEffectTrailElement)asset.Elements[0];
        Assert.Equal(0.25f, element.Smoothing.MaxSegmentLength);
        Assert.Equal(4, element.Smoothing.MaxSubdivisions);
        JObject saved = Save(asset);
        Assert.Equal(17, (int)saved["version"]!);
        Assert.Equal(0.25f, (float)saved["elements"]![0]!["smoothing"]!["max_segment_length"]!);
        Assert.Equal(4, (int)saved["elements"]![0]!["smoothing"]!["max_subdivisions"]!);
    }

    [Fact]
    public void ATrailWithoutSmoothing_KeepsItsVersionAndHasNoKey()
    {
        JObject saved = Save(Load(Effect(Band, 5)));

        Assert.Equal(5, (int)saved["version"]!);
        Assert.Null(saved["elements"]![0]!["smoothing"]);
    }

    [Fact]
    public void Smoothing_IsRefusedBelowVersion17()
        => AssertError(Load(Effect(Band + """, "smoothing": {}""", 16)), "elements[0].smoothing", "requires visual effect version 17");

    [Theory]
    [InlineData(""" { "max_segment_length": 0.0 } """, "elements[0].smoothing.max_segment_length", "greater than zero")]
    [InlineData(""" { "max_subdivisions": 1 } """, "elements[0].smoothing.max_subdivisions", "from 2 to 16")]
    [InlineData(""" { "max_subdivisions": 17 } """, "elements[0].smoothing.max_subdivisions", "from 2 to 16")]
    [InlineData(""" { "max_subdivisions": 2.5 } """, "elements[0].smoothing.max_subdivisions", "integer")]
    [InlineData(""" { "length": 1.0 } """, "elements[0].smoothing.length", "")]
    [InlineData("3", "elements[0].smoothing", "object")]
    public void AWrongSmoothing_IsRefusedWithItsPath(string smoothing, string path, string messagePart)
        => AssertError(Load(Effect(Band + ", \"smoothing\": " + smoothing)), path, messagePart);
}
