using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Splines;

/// <summary>Reading of the <c>.spline</c> format (ADR-0391).</summary>
public class SplineAssetLoadTests
{
    // The example of docs/engine/splines.md.
    internal const string Example = """
        {
          "id": "5f0c7f0e-6f0b-4a53-9a3e-0b8d4f5a1c22",
          "name": "patrol",
          "interpolation": "catmull_rom",
          "closed": true,
          "points": [
            { "position": { "x": 1593.86609, "y": 943.755737, "z": 102.217514 } },
            { "position": { "x": 1325.83545, "y": 832.348, "z": 53.6925468 } },
            {
              "position": { "x": 1195.86243, "y": 693.090454, "z": 32.3657455 },
              "tangent_in": { "x": -10.0, "y": 0.0, "z": 0.0 },
              "tangent_out": { "x": 10.0, "y": 0.0, "z": 0.0 }
            }
          ],
          "channels": [
            { "name": "width", "default": 1.0, "interpolation": "linear", "values": [ 1.0, 1.5, 1.0 ] }
          ],
          "ranges": [
            { "name": "covered", "start": { "segment": 0, "t": 0.25 }, "end": { "segment": 1, "t": 0.5 } }
          ],
          "markers": [
            { "name": "width", "position": { "x": 1098.04626, "y": 485.563965, "z": 44.23577 }, "value": 1.8 }
          ]
        }
        """;

    private static readonly Guid ExampleId = Guid.Parse("5f0c7f0e-6f0b-4a53-9a3e-0b8d4f5a1c22");

    [Fact]
    public void TheExample_LoadsWithAllItsValues()
    {
        var asset = SplineAsset.Parse(Example, "patrol.spline");
        var spline = asset.Spline;

        Assert.Equal(ExampleId, asset.Id);
        Assert.Equal("patrol", asset.Name);
        Assert.Equal(SplineInterpolation.CatmullRom, spline.Interpolation);
        Assert.True(spline.Closed);
        Assert.Equal(3, spline.PointCount);
        Assert.Equal(new SplinePoint(new Vector3(1593.86609f, 943.755737f, 102.217514f)), spline.GetPoint(0));
        Assert.Equal(new SplinePoint(new Vector3(1325.83545f, 832.348f, 53.6925468f)), spline.GetPoint(1));
        Assert.Equal(
            new SplinePoint(new Vector3(1195.86243f, 693.090454f, 32.3657455f), new Vector3(-10, 0, 0), new Vector3(10, 0, 0)),
            spline.GetPoint(2));

        Assert.Equal(1, spline.ChannelCount);
        var channel = spline.GetChannel(0);
        Assert.Equal("width", channel.Name);
        Assert.Equal(1f, channel.DefaultValue);
        Assert.Equal(SplineChannelInterpolation.Linear, channel.Interpolation);
        Assert.Equal([1f, 1.5f, 1f], new[] { channel.GetValue(0), channel.GetValue(1), channel.GetValue(2) });

        Assert.Equal(1, spline.RangeCount);
        Assert.Equal(new SplineRange("covered", new SplineLocation(0, 0.25f), new SplineLocation(1, 0.5f)), spline.GetRange(0));
        Assert.Equal(1, spline.MarkerCount);
        Assert.Equal(new SplineMarker("width", new Vector3(1098.04626f, 485.563965f, 44.23577f), 1.8f), spline.GetMarker(0));
        Assert.False(spline.IsEditing);
    }

    [Fact]
    public void AMinimalFile_TakesTheDefaults()
    {
        var spline = SplineAsset.Parse(
            """{ "id": "5f0c7f0e-6f0b-4a53-9a3e-0b8d4f5a1c22", "name": "2026-12-23T00:00:00", "points": [], "later": 1 }""", "a.spline").Spline;

        Assert.Equal(SplineInterpolation.CatmullRom, spline.Interpolation);
        Assert.False(spline.Closed);
        Assert.Equal(0, spline.PointCount + spline.ChannelCount + spline.RangeCount + spline.MarkerCount);
    }

    [Fact]
    public void OptionalFieldsOfTheElements_TakeTheirDefaults()
    {
        var root = JObject.Parse(Example);
        ((JObject)root["channels"][0]).Remove("default");
        ((JObject)root["channels"][0]).Remove("interpolation");
        ((JObject)root["markers"][0]).Remove("value");

        var spline = SplineAsset.Parse(root.ToString(), "a.spline").Spline;

        Assert.Equal(0f, spline.GetChannel(0).DefaultValue);
        Assert.Equal(SplineChannelInterpolation.Linear, spline.GetChannel(0).Interpolation);
        Assert.Equal(0f, spline.GetMarker(0).Value);
    }

    // The path of a token, its new JSON (null removes it), and what the error must name.
    [Theory]
    [InlineData("id", null, "\"id\"")]
    [InlineData("id", "\"abc\"", "\"id\"")]
    [InlineData("name", null, "\"name\"")]
    [InlineData("name", "\"\"", "\"name\"")]
    [InlineData("points", null, "\"points\"")]
    [InlineData("points", "{}", "\"points\"")]
    [InlineData("interpolation", "\"cubic\"", "\"interpolation\"", "'cubic'")]
    [InlineData("interpolation", "1", "\"interpolation\"")]
    [InlineData("closed", "\"true\"", "\"closed\"")]
    [InlineData("points[1]", "3", "point 1")]
    [InlineData("points[1].position", null, "point 1", "\"position\"")]
    [InlineData("points[1].position.y", null, "point 1", "\"position.y\"", "missing")]
    [InlineData("points[1].position.y", "1e60", "point 1", "\"position.y\"", "1E+60")]
    [InlineData("points[1].position.y", "NaN", "point 1", "\"position.y\"", "NaN")]
    [InlineData("points[1].position.y", "-Infinity", "point 1", "\"position.y\"")]
    [InlineData("points[1].position.y", "\"12.5\"", "point 1", "\"position.y\"", "not a number")]
    [InlineData("points[2].tangent_in", "4", "point 2", "\"tangent_in\"")]
    [InlineData("points[2].tangent_out.z", "1e60", "point 2", "\"tangent_out.z\"")]
    [InlineData("channels", "{}", "\"channels\"")]
    [InlineData("channels[0].name", "\"\"", "channel 0", "\"name\"")]
    [InlineData("channels[0].default", "1e60", "channel 'width'", "\"default\"")]
    [InlineData("channels[0].interpolation", "\"bezier\"", "channel 'width'", "\"interpolation\"", "'bezier'")]
    [InlineData("channels[0].values", "[1.0, 2.0]", "channel 'width'", "\"values\"", "2 values", "3 points")]
    [InlineData("channels[0].values", null, "channel 'width'", "\"values\"", "0 values", "3 points")]
    [InlineData("channels[0].values[1]", "null", "channel 'width'", "\"values[1]\"", "missing")]
    [InlineData("ranges[0].name", null, "range 0", "\"name\"")]
    [InlineData("ranges[0].start", null, "range 0 'covered'", "\"start\"")]
    [InlineData("ranges[0].start.segment", "0.5", "range 0 'covered'", "\"start.segment\"")]
    [InlineData("ranges[0].end.segment", "3", "range 0 'covered'", "\"end.segment\"", "3 segments")]
    [InlineData("ranges[0].end.segment", "99999999999999999999999", "range 0 'covered'", "\"end.segment\"")]
    [InlineData("ranges[0].end.t", "1.5", "range 0 'covered'", "\"end.t\"", "1.5")]
    [InlineData("markers[0].name", "\" \"", "marker 0", "\"name\"")]
    [InlineData("markers[0].position", null, "marker 0 'width'", "\"position\"")]
    [InlineData("markers[0].value", "NaN", "marker 0 'width'", "\"value\"")]
    public void AnInvalidField_IsRefusedWithItsContext(string path, string json, params string[] expected)
    {
        var root = JObject.Parse(Example);
        var token = root.SelectToken(path, errorWhenNoMatch: true);
        if (json == null)
        {
            token.Parent.Remove();
        }
        else
        {
            token.Replace(JToken.Parse(json));
        }

        var exception = Assert.Throws<InvalidDataException>(() => SplineAsset.Parse(root.ToString(), "Splines/patrol.spline"));

        Assert.Contains("'Splines/patrol.spline'", exception.Message);
        foreach (string text in expected)
        {
            Assert.Contains(text, exception.Message);
        }
    }

    [Fact]
    public void ADuplicateChannel_IsRefused()
    {
        var root = JObject.Parse(Example);
        ((JArray)root["channels"]).Add(root["channels"][0].DeepClone());

        var exception = Assert.Throws<InvalidDataException>(() => SplineAsset.Parse(root.ToString(), "a.spline"));

        Assert.Contains("channel 'width'", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("{} {}")]
    public void InvalidJson_IsRefusedWithTheFileName(string json)
    {
        var exception = Assert.Throws<InvalidDataException>(() => SplineAsset.Parse(json, "a.spline"));

        Assert.Contains("'a.spline'", exception.Message);
    }

    [Fact]
    public void ARefusedLoad_LeavesTheAssetUnchanged()
    {
        var asset = SplineAsset.Parse(Example, "a.spline");
        var before = asset.Spline.Clone();
        var root = JObject.Parse(Example);
        root["name"] = "other";
        root["points"][0]["position"]["x"] = 5f;
        root["markers"][0]["position"] = null;

        Assert.Throws<InvalidDataException>(() => asset.Load(root));

        Assert.Equal("patrol", asset.Name);
        Assert.True(asset.Spline.ContentEquals(before));
    }

    [Fact]
    public void ACataloguedSpline_IsSharedByItsHolders()
    {
        string folder = Directory.CreateTempSubdirectory("casaengine-spline-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "patrol.spline"), Example);
            var info = new AssetInfo(ExampleId) { Name = "patrol", FileName = "patrol.spline" };
            var manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, folder, id => id == ExampleId ? info : null),
            };
            AssetLoaderRegistry.RegisterLoaders(manager);

            using var first = manager.Acquire<SplineAsset>(ExampleId);
            using var second = manager.Acquire<SplineAsset>(ExampleId);

            Assert.Same(first.Asset, second.Asset);
            Assert.Equal(ExampleId, first.Asset.AssetId);
            Assert.Equal("patrol.spline", first.Asset.FileName);
            Assert.Equal(3, first.Asset.Spline.PointCount);
            Assert.Equal("spline", AssetInfo.InferAssetType(info.FileName));
            Assert.True(manager.IsFileSupported("a" + Constants.FileNameExtensions.Spline));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("-0", int.MinValue)]
    [InlineData("-0.0", int.MinValue)]
    [InlineData("0", 0)]
    [InlineData("-10", unchecked((int)0xC1200000))]
    [InlineData("1000000000000000000000000000000", 0x7149F2CA)]
    [InlineData("-1000000000000000000000000000000", unchecked((int)0xF149F2CA))]
    public void AnIntegerLiteral_KeepsItsSignAndSize(string literal, int bits)
    {
        // On one line, at the end of a line and before a comment: the literal is found wherever it stands.
        foreach (string after in new[] { "", "\r\n", "\n", "\r", " ", "/* 0 */" })
        {
            string json = $$"""
                { "id": "5f0c7f0e-6f0b-4a53-9a3e-0b8d4f5a1c22", "name": "é",
                  "points": [ { "position": { "x": {{literal}}{{after}}, "y":{{literal}}{{after}},
                  "z": {{literal}}{{after}}} } ] }
                """;

            var position = SplineAsset.Parse(json, "a.spline").Spline.GetPoint(0).Position;

            Assert.Equal([bits, bits, bits], new[] { position.X, position.Y, position.Z }.Select(BitConverter.SingleToInt32Bits));
        }
    }

    [Fact]
    public void AnIntegerLiteralTooLargeForAFloat_IsRefusedWithItsContext()
    {
        string json = Example.Replace("943.755737", "1" + new string('0', 60));

        var exception = Assert.Throws<InvalidDataException>(() => SplineAsset.Parse(json, "a.spline"));

        Assert.Contains("'a.spline'", exception.Message);
        Assert.Contains("point 0", exception.Message);
        Assert.Contains("\"position.y\"", exception.Message);
    }

    [Theory]
    [InlineData("\"name\": \"patrol\",", "\"name\": \"patrol\", \"name\": \"other\",", "'name'")]
    [InlineData("\"y\": 832.348,", "\"y\": 832.348, \"y\": 1.0,", "'y'", "points[1].position")]
    [InlineData("\"default\": 1.0,", "\"default\": 1.0, \"default\": 1.0,", "'default'", "channels[0]")]
    public void ADuplicateKey_IsRefusedWithItsField(string text, string replacement, params string[] expected)
    {
        Assert.Contains(text, Example);

        var exception = Assert.Throws<InvalidDataException>(() => SplineAsset.Parse(Example.Replace(text, replacement), "a.spline"));

        Assert.Contains("'a.spline'", exception.Message);
        foreach (string part in expected)
        {
            Assert.Contains(part, exception.Message);
        }
    }
}
