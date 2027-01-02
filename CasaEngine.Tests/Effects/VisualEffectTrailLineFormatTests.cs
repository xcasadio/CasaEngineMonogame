using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The line mode of a trail element: version 17 format, defaults and validation (ADR-0409).</summary>
public sealed class VisualEffectTrailLineFormatTests
{
    private const string Anchor = """ "anchor": { "target": "Actor" }, "segment_lifetime_seconds": 0.2, "mode": "line", "width": 0.25 """;

    private static string Effect(string elements, int version = 17) => $$"""
        {
          "id": "44444444-4444-4444-4444-444444444444", "name": "Line", "version": {{version}}, "duration_seconds": 1.0,
          "elements": [ {{elements}} ]
        }
        """;

    private static string Trail(string keys) => $$"""{ "type": "trail", {{keys}} }""";

    private static string Mesh(string name, string anchor = """ { "target": "Actor" } """) => $$"""
        { "type": "mesh", "name": "{{name}}", "model": "11111111-1111-1111-1111-111111111111", "anchor": {{anchor}} }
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
    {
        VisualEffectValidationResult result = asset.Validate();
        Assert.Contains(result.Errors, error => error.Path == path && error.Message.Contains(messagePart, StringComparison.Ordinal));
    }

    [Fact]
    public void AFullLine_RoundTripsWithStableBytesAndKeepsEveryField()
    {
        string json = Effect(Trail("""
            "mode": "line", "anchor": { "target": "Actor", "bone": "Hand", "offset": { "x": 0.0, "y": 1.0, "z": 0.0 } },
            "width": 0.25, "width_over_trail": { "keys": [ { "time": 0.0, "value": 1.0 }, { "time": 1.0, "value": 0.0 } ] },
            "min_vertex_distance": 0.1, "alignment": "axis", "width_axis": { "x": 1.0, "y": 0.0, "z": 0.0 },
            "jitter": 0.05, "jitter_interval_seconds": 0.125, "segment_lifetime_seconds": 0.2, "max_samples": 32, "blend": "subtractive"
            """));

        VisualEffectAsset asset = Load(json);

        Assert.Empty(asset.Validate().Errors);
        var trail = Assert.IsType<VisualEffectTrailElement>(Assert.Single(asset.Elements));
        Assert.Equal((VisualEffectTrailMode.Line, 0.25f, 0.1f, RibbonAlignment.Axis), (trail.Mode, trail.Width, trail.MinVertexDistance, trail.Alignment));
        Assert.Equal((Vector3.UnitX, 0.05f, 0.125f), (trail.WidthAxis, trail.Jitter, trail.JitterIntervalSeconds));
        Assert.Equal(RiggedMaterialBlendMode.Subtractive, trail.Blend);
        Assert.Equal((1f, 0f), (trail.WidthOverTrail.Evaluate(0f), trail.WidthOverTrail.Evaluate(1f)));
        JObject saved = Save(asset);
        Assert.Equal(17, (int)saved["version"]!);
        var element = (JObject)saved["elements"]![0]!;
        Assert.Null(element["base"]);
        Assert.Null(element["tip"]);
        string first = saved.ToString(Formatting.Indented);
        Assert.Equal(first, Save(Load(first)).ToString(Formatting.Indented));
    }

    [Fact]
    public void AMinimalLine_DoesNotWriteItsDefaults()
    {
        VisualEffectAsset asset = Load(Effect(Trail(Anchor)));

        Assert.Empty(asset.Validate().Errors);
        var element = (JObject)Save(asset)["elements"]![0]!;
        Assert.Equal(
            new[] { "type", "mode", "anchor", "width", "segment_lifetime_seconds" },
            element.Properties().Select(property => property.Name).ToArray());
    }

    [Fact]
    public void ALineThatFollowsAnElement_RoundTrips()
    {
        VisualEffectAsset asset = Load(Effect(Mesh("Ball") + ", " + Trail(
            """ "mode": "line", "source_element": "Ball", "width": 0.25, "segment_lifetime_seconds": 0.2 """)));

        Assert.Empty(asset.Validate().Errors);
        JObject saved = Save(asset);
        Assert.Equal(17, (int)saved["version"]!);
        Assert.Equal("Ball", (string?)saved["elements"]![1]!["source_element"]);
        Assert.Null(saved["elements"]![1]!["anchor"]);
    }

    [Theory]
    [InlineData(""" "blend": "subtractive" """)]
    [InlineData(""" "tracks": { "blend": { "keys": [ { "t": 0.0, "v": "alpha" }, { "t": 0.5, "v": "subtractive" } ] } } """)]
    public void ASubtractiveBand_IsVersionSeventeen(string keys)
    {
        VisualEffectAsset asset = Load(Effect(Trail(
            """ "anchor": { "target": "Actor" }, "base": { "x": 0, "y": 0, "z": 0 }, "tip": { "x": 0, "y": 1, "z": 0 }, "segment_lifetime_seconds": 0.2, """ + keys)));

        Assert.Empty(asset.Validate().Errors);
        Assert.Equal(17, (int)Save(asset)["version"]!);
    }

    [Fact]
    public void AColourAboveOne_DoesNotRaiseTheVersionOfABand()
    {
        VisualEffectAsset asset = Load(Effect(Trail("""
            "anchor": { "target": "Actor" }, "base": { "x": 0, "y": 0, "z": 0 }, "tip": { "x": 0, "y": 1, "z": 0 }, "segment_lifetime_seconds": 0.2,
            "tracks": { "color": { "keys": [ { "t": 0.0, "v": [ 2.0, 2.0, 2.0 ] } ] } }
            """), version: 5));

        Assert.Empty(asset.Validate().Errors);
        Assert.Equal(5, (int)Save(asset)["version"]!);
    }

    [Theory]
    [InlineData(""" "mode": "band" """, "mode")]
    [InlineData(""" "mode": "line", "width": 0.1 """, "width")]
    [InlineData(""" "source_element": "Ball" """, "source_element")]
    [InlineData(""" "jitter": 0.0 """, "jitter")]
    [InlineData(""" "blend": "subtractive" """, "blend")]
    [InlineData(""" "tracks": { "blend": { "keys": [ { "t": 0.0, "v": "subtractive" } ] } } """, "tracks.blend")]
    public void TheKeysOfALine_AreRefusedInAnOlderVersion(string keys, string name)
    {
        VisualEffectAsset asset = Load(Effect(Trail(""" "anchor": { "target": "Actor" }, "segment_lifetime_seconds": 0.2, """ + keys), version: 16));

        AssertError(asset, $"elements[0].{name}", "version 17");
    }

    [Theory]
    [InlineData(""" "mode": "ribbon" """, "mode", "one of band, line")]
    [InlineData(""" "mode": "line", "width": 0.1, "base": { "x": 0, "y": 0, "z": 0 } """, "base", "only used with mode band")]
    [InlineData(""" "mode": "line", "width": 0.1, "tip": { "x": 0, "y": 1, "z": 0 } """, "tip", "only used with mode band")]
    [InlineData(""" "base": { "x": 0, "y": 0, "z": 0 }, "tip": { "x": 0, "y": 1, "z": 0 }, "width": 0.1 """, "width", "only used with mode line")]
    [InlineData(""" "mode": "line" """, "width", "is missing")]
    [InlineData(""" "mode": "line", "width": 0 """, "width", "greater than zero")]
    [InlineData(""" "mode": "line", "width": 0.1, "min_vertex_distance": -1 """, "min_vertex_distance", "zero or more")]
    [InlineData(""" "mode": "line", "width": 0.1, "alignment": "up" """, "alignment", "camera, axis")]
    [InlineData(""" "mode": "line", "width": 0.1, "width_axis": { "x": 0, "y": 0, "z": 0 } """, "width_axis", "not all zero")]
    [InlineData(""" "mode": "line", "width": 0.1, "jitter": -0.1 """, "jitter", "zero or more")]
    [InlineData(""" "mode": "line", "width": 0.1, "width_over_trail": { "keys": [ { "time": 0.0, "value": -1.0 } ] } """, "width_over_trail.keys[0].value", "zero or more")]
    public void ABadSetting_IsRefusedWithItsPath(string keys, string name, string message)
    {
        VisualEffectAsset asset = Load(Effect(Trail(""" "anchor": { "target": "Actor" }, "segment_lifetime_seconds": 0.2, """ + keys)));

        AssertError(asset, $"elements[0].{name}", message);
    }

    [Theory]
    [InlineData(""" "anchor": { "target": "Actor", "follow": false } """, "anchor.follow", "nothing would move")]
    [InlineData(""" "anchor": { "camera": { "mode": "billboard", "distance": 2.0 } } """, "anchor.camera", "no place in the world")]
    [InlineData(""" "max_samples": 16 """, "anchor", "needs an anchor or source_element")]
    public void ABadAnchorOfALine_IsRefused(string keys, string name, string message)
    {
        VisualEffectAsset asset = Load(Effect(Trail(""" "mode": "line", "width": 0.1, "segment_lifetime_seconds": 0.2, """ + keys)));

        AssertError(asset, $"elements[0].{name}", message);
    }

    [Fact]
    public void ABadSourceElement_IsRefusedAndNamed()
    {
        const string Line = """ "mode": "line", "width": 0.1, "segment_lifetime_seconds": 0.2 """;
        string Follow(string source, string more = "") => Trail($"{Line}, \"source_element\": \"{source}\" {more}");

        AssertError(Load(Effect(Follow("Ball"))), "elements[0].source_element", "names no element");
        AssertError(Load(Effect(Mesh("Ball") + "," + Mesh("Ball") + "," + Follow("Ball"))), "elements[2].source_element", "elements[0] and elements[1]");
        AssertError(Load(Effect(Follow("Self", """ , "name": "Self" """))), "elements[0].source_element", "not a mesh or particles");
        AssertError(Load(Effect(Mesh("Ball") + "," + Follow("Ball", """ , "anchor": { "target": "Actor" } """))), "elements[1].anchor", "exclusive with source_element");
        AssertError(Load(Effect(Mesh("Ball", """ { "camera": { "mode": "billboard", "distance": 2.0 } } """) + "," + Follow("Ball"))),
            "elements[1].source_element", "anchored to the camera");
        AssertError(Load(Effect(Mesh("Ball") + "," + Trail(""" "anchor": { "target": "Actor" }, "base": { "x": 0, "y": 0, "z": 0 }, "tip": { "x": 0, "y": 1, "z": 0 }, "segment_lifetime_seconds": 0.2, "source_element": "Ball" """))),
            "elements[1].source_element", "only used with mode line");
    }

    [Fact]
    public void EveryVisualEffectOfTheRepository_IsWrittenAsItsFile()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root != null && !Directory.Exists(Path.Combine(root.FullName, "Projects")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string[] files = new[] { "Projects", Path.Combine("CasaEngine.Demos", "Content") }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(root.FullName, folder), "*.vfx", SearchOption.AllDirectories))
            .ToArray();
        Assert.True(files.Length >= 20, $"{files.Length} files");
        var different = new List<string>();
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            var asset = new VisualEffectAsset();
            asset.Load(JObject.Parse(text));
            // Some of these files are written by hand: whole numbers ("t": 0), compared by value, and "start_seconds": 0, a default
            // the writer leaves out.
            JObject saved = Save(asset);
            if (!JToken.DeepEquals(WithRealNumbers(JObject.Parse(text)), WithRealNumbers(JObject.Parse(saved.ToString(Formatting.None)))))
            {
                different.Add($"{Path.GetFileName(file)} (version {JObject.Parse(text)["version"]} -> {saved["version"]})");
            }
        }

        Assert.True(different.Count == 0, string.Join(", ", different));
    }

    private static JToken WithRealNumbers(JToken token)
        => token switch
        {
            JObject node => new JObject(node.Properties()
                .Where(property => property.Name != "start_seconds" || (double)property.Value != 0.0)
                .Select(property => new JProperty(property.Name, WithRealNumbers(property.Value)))),
            JArray array => new JArray(array.Select(WithRealNumbers)),
            { Type: JTokenType.Integer } => new JValue((double)token),
            _ => token.DeepClone(),
        };
}
