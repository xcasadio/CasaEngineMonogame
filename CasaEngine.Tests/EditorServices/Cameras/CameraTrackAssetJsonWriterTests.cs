using System.Globalization;
using System.Text.RegularExpressions;
using CasaEngine.EditorServices.Cameras;
using CasaEngine.Framework.Scene.Cameras;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cameras;

/// <summary>
/// The writer of version 2 tracks (ADR-0393, D26): a version 1 file written as version 2 reads back bit for bit equal to the
/// upgrade made in memory (R11), with every number in its shortest round-trip form and <c>duration_seconds</c> always written
/// (D23); a written file, rewritten, gives the same text; an invalid file is refused with the loader's message.
/// </summary>
public sealed class CameraTrackAssetJsonWriterTests
{
    // An NTSC rate, so that no time is a short decimal; a Hermite track with a depth range, some tangents given and some
    // computed, a control quaternion, and a key the reader does not know.
    private const string Version1Hermite = """
        {
          "frame_rate": { "numerator": 30000, "denominator": 1001 },
          "interpolation": "hermite",
          "comment": "kept",
          "keys": [
            { "frame": 0, "position": [0, 1, 2], "rotation": [0, 0, 0, 1], "field_of_view": 0.7, "near_plane": 0.5, "far_plane": 100, "position_out_tangent": [0.1, 0, -0.2] },
            { "frame": 7, "position": [1.5, 1, 2.25], "rotation": [0, 0.2, 0, 0.98], "field_of_view": 0.75, "near_plane": 0.5, "far_plane": 100, "field_of_view_in_tangent": 0.003, "rotation_out_tangent": [0, 0.21, 0, 0.977] },
            { "frame": 31, "position": [3, 1.25, 2.5], "rotation": [0.05, 0.3, 0, 0.95], "field_of_view": 0.8, "near_plane": 0.75, "far_plane": 90 },
            { "frame": 100, "position": [4, 1.5, 3], "rotation": [0.1, 0.4, 0, 0.91], "field_of_view": 0.9, "near_plane": 1, "far_plane": 80, "near_plane_in_tangent": -0.001 }
          ]
        }
        """;

    private const string Version1Linear = """
        { "frame_rate": { "numerator": 15, "denominator": 1 }, "interpolation": "linear", "keys": [
          { "frame": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 },
          { "frame": 15, "position": [1, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 },
          { "frame": 45, "position": [2, 0, 0], "rotation": [0, 0.1, 0, 0.99], "field_of_view": 0.8 } ] }
        """;

    private const string Version1Step = """
        { "frame_rate": { "numerator": 24, "denominator": 1 }, "keys": [
          { "frame": 3, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 },
          { "frame": 50, "position": [1, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 } ] }
        """;

    // A tangent per frame that a float holds, but not once per second: the upgrade keeps it at the largest float.
    private const string Version1HugeTangent = """
        { "frame_rate": { "numerator": 60, "denominator": 1 }, "interpolation": "hermite", "keys": [
          { "frame": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7, "field_of_view_out_tangent": 3e38 },
          { "frame": 2, "position": [1, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 } ] }
        """;

    public static TheoryData<string> Version1Files => new() { Version1Hermite, Version1Linear, Version1Step, Version1HugeTangent };

    [Theory]
    [MemberData(nameof(Version1Files))]
    public void AVersion1Track_WrittenAsVersion2_ReadsBackBitForBitEqualToTheUpgradeInMemory(string version1)
    {
        var inMemory = CameraTrackAsset.Parse(version1, "old");

        string written = CameraTrackAssetJsonWriter.WriteVersion2(version1, "old", out bool upgraded);
        var reread = CameraTrackAsset.Parse(written, "new");

        Assert.True(upgraded);
        Assert.Equal((int?)1, inMemory.UpgradedFrom);
        Assert.Null(reread.UpgradedFrom);
        Assert.Equal(inMemory.Interpolation, reread.Interpolation);
        Assert.Equal(inMemory.HasDepthRange, reread.HasDepthRange);
        Assert.Equal(inMemory.DisplayFrameRate, reread.DisplayFrameRate);
        Assert.Equal(Bits(inMemory.DurationSeconds), Bits(reread.DurationSeconds));
        Assert.Equal(inMemory.KeyCount, reread.KeyCount);
        for (int index = 0; index < inMemory.KeyCount; index++)
        {
            Assert.Equal(Bits(inMemory.GetKey(index).TimeSeconds), Bits(reread.GetKey(index).TimeSeconds));
            AssertSamePose(inMemory.GetKey(index).Pose, reread.GetKey(index).Pose);
        }

        // The tangents, given or computed, give the same poses between the keys.
        for (int sample = 0; sample <= 400; sample++)
        {
            double seconds = (inMemory.DurationSeconds + 0.1) * sample / 400;
            Assert.Equal(inMemory.TrySampleAt(seconds, out var expected), reread.TrySampleAt(seconds, out var actual));
            AssertSamePose(expected, actual);
        }
    }

    [Fact]
    public void TheWrittenFile_IsVersion2_WithItsDuration_ItsDisplayRate_AndTheKeysTheReaderDoesNotKnow()
    {
        string written = CameraTrackAssetJsonWriter.WriteVersion2(Version1Hermite, "old", out _);
        var root = JObject.Parse(written);

        Assert.StartsWith("{\n  \"version\": 2,\n", written, StringComparison.Ordinal);
        Assert.Equal(2, root["version"]!.Value<int>());
        Assert.Equal(101d * 1001d / 30000d, root["duration_seconds"]!.Value<double>());
        Assert.Equal(30000, root["frame_rate"]!["numerator"]!.Value<int>());
        Assert.Equal("kept", root["comment"]!.Value<string>());
        foreach (var key in (JArray)root["keys"]!)
        {
            Assert.Null(key["frame"]);
            Assert.Equal("time_seconds", ((JObject)key).Properties().First().Name);
        }

        // A tangent the file does not give stays absent, to be computed again on load.
        Assert.Null(root["keys"]![2]!["position_in_tangent"]);
        Assert.Equal(0.003 * 30000 / 1001, root["keys"]![1]!["field_of_view_in_tangent"]!.Value<double>());
    }

    [Fact]
    public void TheNumbersOfTheTimes_AreWrittenInTheirShortestRoundTripForm()
    {
        string written = CameraTrackAssetJsonWriter.WriteVersion2(Version1Hermite, "old", out _);
        var times = Regex.Matches(written, "\"(time_seconds|duration_seconds)\":\\s?([^,}\\n]+)").Select(match => match.Groups[2].Value).ToList();

        Assert.Equal(5, times.Count);
        foreach (string text in times)
        {
            double value = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            string shortest = value.ToString("R", CultureInfo.InvariantCulture);
            Assert.Equal(shortest.Contains('.') || shortest.Contains('E') ? shortest : shortest + ".0", text);
        }

        Assert.Contains("\"time_seconds\":0.23356666666666667", written);
    }

    [Theory]
    [MemberData(nameof(Version1Files))]
    public void AWrittenFile_RewrittenAsVersion2_GivesTheSameText_AndIsNotAnUpgrade(string version1)
    {
        string written = CameraTrackAssetJsonWriter.WriteVersion2(version1, "old", out _);

        string rewritten = CameraTrackAssetJsonWriter.WriteVersion2(written, "new", out bool upgraded);

        Assert.False(upgraded);
        Assert.Equal(written, rewritten);
    }

    [Fact]
    public void AVersion2FileWrittenByHand_KeepsItsContent()
    {
        const string version2 = """
            { "version": 2, "keys": [ { "time_seconds": 0.5, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 } ], "duration_seconds": 1.25 }
            """;

        string written = CameraTrackAssetJsonWriter.WriteVersion2(version2, "hand", out bool upgraded);

        Assert.False(upgraded);
        Assert.True(JToken.DeepEquals(JObject.Parse(version2), JObject.Parse(written)));
    }

    [Theory]
    [InlineData("""{ "frame_rate": { "numerator": 0, "denominator": 1 }, "keys": [ { "frame": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 } ] }""")]
    [InlineData("""{ "frame_rate": { "numerator": 15, "denominator": 1 }, "keys": [ { "frame": 4, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 }, { "frame": 2, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 } ] }""")]
    [InlineData("""{ "frame_rate": { "numerator": 15, "denominator": 1 }, "keys": [ { "frame": 0, "position": [0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 } ] }""")]
    [InlineData("""{ "version": 2, "keys": [ { "time_seconds": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "field_of_view": 0.7 } ] }""")]
    [InlineData("not json")]
    public void AnInvalidTrack_IsRefused_WithTheMessageOfTheLoader(string json)
    {
        var expected = Assert.Throws<InvalidDataException>(() => CameraTrackAsset.Parse(json, "bad"));

        var actual = Assert.Throws<InvalidDataException>(() => CameraTrackAssetJsonWriter.WriteVersion2(json, "bad", out _));

        Assert.Equal(expected.Message, actual.Message);
    }

    private static long Bits(double value) => BitConverter.DoubleToInt64Bits(value);

    private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);

    private static void AssertSamePose(CameraTrackPose expected, CameraTrackPose actual)
    {
        Assert.Equal(Bits(expected.Position.X), Bits(actual.Position.X));
        Assert.Equal(Bits(expected.Position.Y), Bits(actual.Position.Y));
        Assert.Equal(Bits(expected.Position.Z), Bits(actual.Position.Z));
        Assert.Equal(Bits(expected.Rotation.X), Bits(actual.Rotation.X));
        Assert.Equal(Bits(expected.Rotation.Y), Bits(actual.Rotation.Y));
        Assert.Equal(Bits(expected.Rotation.Z), Bits(actual.Rotation.Z));
        Assert.Equal(Bits(expected.Rotation.W), Bits(actual.Rotation.W));
        Assert.Equal(Bits(expected.FieldOfView), Bits(actual.FieldOfView));
        Assert.Equal(expected.HasDepthRange, actual.HasDepthRange);
        Assert.Equal(Bits(expected.NearPlane), Bits(actual.NearPlane));
        Assert.Equal(Bits(expected.FarPlane), Bits(actual.FarPlane));
    }
}
