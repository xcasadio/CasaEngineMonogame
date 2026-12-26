using System.Globalization;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The <c>.cameratrack</c> format version 2, keyed in seconds, and the upgrade of a version 1 file on load (ADR-0393 D20, D21,
/// D23, D24, D28).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraTrackAssetUpgradeTests
{
    private const string Name = "tracks/shot.cameratrack";

    private static string Key2(string time, float x = 0f, float fov = 0.8f, string? extra = null)
        => string.Create(CultureInfo.InvariantCulture,
            $"{{\"time_seconds\": {time}, \"position\": [{x}, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": {fov}{(extra == null ? "" : ", " + extra)}}}");

    private static string Track2(string keys, string duration, string interpolation = "step", string? rate = null)
        => $"{{\"version\": 2, {(rate == null ? "" : "\"frame_rate\": " + rate + ", ")}\"interpolation\": \"{interpolation}\", \"duration_seconds\": {duration}, \"keys\": [{keys}]}}";

    private static string Key1(int frame, float x = 0f, float fov = 0.8f, string? extra = null)
        => string.Create(CultureInfo.InvariantCulture,
            $"{{\"frame\": {frame}, \"position\": [{x}, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": {fov}{(extra == null ? "" : ", " + extra)}}}");

    private static string Track1(string keys, string interpolation = "step", uint numerator = 15, uint denominator = 1)
        => $"{{\"frame_rate\": {{\"numerator\": {numerator}, \"denominator\": {denominator}}}, \"interpolation\": \"{interpolation}\", \"keys\": [{keys}]}}";

    private static CameraTrackAsset Parse(string json) => CameraTrackAsset.Parse(json, Name);

    private static void AssertError(string json, string expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() => Parse(json));
        Assert.Contains(Name, exception.Message);
        Assert.Contains(expected, exception.Message);
    }

    // ---- Version 2 ----

    [Theory]
    [InlineData("step")]
    [InlineData("linear")]
    [InlineData("hermite")]
    public void AVersion2Track_IsReadInSeconds_WithoutARate(string interpolation)
    {
        var asset = Parse(Track2(Key2("0", 1f) + "," + Key2("0.5", 2f) + "," + Key2("1.25", 3f), "2", interpolation));

        Assert.Null(asset.UpgradedFrom);
        Assert.Null(asset.DisplayFrameRate);
        Assert.Equal(3, asset.KeyCount);
        Assert.Equal(0.5d, asset.GetKey(1).TimeSeconds);
        Assert.Equal(1.25d, asset.GetKey(2).TimeSeconds);
        Assert.Equal(2d, asset.DurationSeconds);
        Assert.True(asset.TrySampleAt(0.5d, out var pose));
        Assert.Equal(2f, pose.Position.X);
        Assert.True(asset.TrySampleAt(5d, out pose));
        Assert.Equal(3f, pose.Position.X);
    }

    [Fact]
    public void AVersion2Track_KeepsItsDisplayRate()
    {
        var asset = Parse(Track2(Key2("0"), "1", rate: "{\"numerator\": 30000, \"denominator\": 1001}"));

        Assert.Equal(30000u, asset.DisplayFrameRate!.Value.Numerator);
        Assert.Equal(1001u, asset.DisplayFrameRate.Value.Denominator);
    }

    [Fact]
    public void ALinearVersion2Track_BlendsAtTheFractionOfTheTimeBetweenItsKeys()
    {
        var asset = Parse(Track2(Key2("1", 10f) + "," + Key2("3", 30f), "3", "linear"));

        Assert.False(asset.TrySampleAt(0.5d, out _));
        Assert.True(asset.TrySampleAt(1.5d, out var pose));
        Assert.Equal(15f, pose.Position.X, 5);
        Assert.True(asset.TrySampleAt(2.5d, out pose));
        Assert.Equal(25f, pose.Position.X, 5);
        Assert.False(asset.TrySampleAt(double.NaN, out _));
    }

    [Fact]
    public void AKey_IsShownFromAMicrosecondBeforeItsTime()
    {
        var asset = Parse(Track2(Key2("1", 10f) + "," + Key2("2", 20f), "3"));

        Assert.True(asset.TrySampleAt(1d - 0.5e-6, out var pose));
        Assert.Equal(10f, pose.Position.X);
        Assert.False(asset.TrySampleAt(1d - 2e-6, out _));
        Assert.True(asset.TrySampleAt(2d - 0.5e-6, out pose));
        Assert.Equal(20f, pose.Position.X);
        Assert.True(asset.TrySampleAt(2d - 2e-6, out pose));
        Assert.Equal(10f, pose.Position.X);
    }

    [Fact]
    public void AHermiteVersion2Track_ReadsItsTangentsPerSecond()
    {
        // Over 2 s, an out tangent of 5 per second from 0 to 10: the curve h10 · span · 5 + h01 · 10 at t = 0.5 is 0.125 · 2 · 5 + 0.5 · 10.
        var asset = Parse(Track2(
            Key2("0", 0f, extra: "\"position_out_tangent\": [5, 0, 0]") + "," + Key2("2", 10f, extra: "\"position_in_tangent\": [5, 0, 0]"),
            "2", "hermite"));

        Assert.True(asset.TrySampleAt(1d, out var pose));
        Assert.Equal((0.125f * 2f * 5f) + 5f + (-0.125f * 2f * 5f), pose.Position.X, 4);
    }

    [Theory]
    [InlineData("{\"version\": 2, \"duration_seconds\": 1, \"keys\": [{\"frame\": 0, \"time_seconds\": 0, \"position\": [0, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.8}]}", "key 0: invalid frame")]
    [InlineData("{\"version\": 2, \"keys\": [{\"time_seconds\": 0, \"position\": [0, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.8}]}", "invalid duration_seconds: missing")]
    [InlineData("{\"version\": 2, \"duration_seconds\": \"1\", \"keys\": [{\"time_seconds\": 0, \"position\": [0, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.8}]}", "invalid duration_seconds: missing")]
    [InlineData("{\"version\": 2, \"duration_seconds\": 0.5, \"keys\": [{\"time_seconds\": 1, \"position\": [0, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.8}]}", "invalid duration_seconds: 0.5 must be a finite number not below the time of the last key, 1")]
    [InlineData("{\"version\": 2, \"duration_seconds\": 1, \"keys\": [{\"position\": [0, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.8}]}", "key 0: invalid time_seconds: missing")]
    [InlineData("{\"version\": 2, \"duration_seconds\": 1, \"keys\": [{\"time_seconds\": -0.1, \"position\": [0, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.8}]}", "key 0: invalid time_seconds: -0.1 must be a finite number from 0")]
    [InlineData("{\"version\": 3, \"duration_seconds\": 1, \"keys\": []}", "invalid version: 3 is not 1 or 2")]
    [InlineData("{\"version\": \"2\", \"duration_seconds\": 1, \"keys\": []}", "invalid version: \"2\" is not 1 or 2")]
    [InlineData("{\"version\": 2, \"frame_rate\": 15, \"duration_seconds\": 1, \"keys\": []}", "invalid frame_rate: not an object")]
    public void AnInvalidVersion2Track_IsRefused_NamingTheField(string json, string expected) => AssertError(json, expected);

    [Fact]
    public void Version2Keys_MustIncreaseInTime()
        => AssertError(Track2(Key2("0.5") + "," + Key2("0.5"), "1"), "key 1: invalid time_seconds: 0.5 is not greater than the previous key's time 0.5");

    [Fact]
    public void ASchemaVersionWithoutVersion_IsTheVersion()
    {
        var asset = Parse("{\"schema_version\": 2, \"duration_seconds\": 1, \"keys\": [" + Key2("0") + "]}");

        Assert.Null(asset.UpgradedFrom);
        Assert.Equal(1d, asset.DurationSeconds);
    }

    // ---- Upgrade of version 1 ----

    [Theory]
    [InlineData(15u, 1u)]
    [InlineData(24u, 1u)]
    [InlineData(30000u, 1001u)]
    public void AVersion1Track_IsUpgraded_FrameTimesDOverN_AndItsEndOneFrameAfterItsLastKey(uint numerator, uint denominator)
    {
        var asset = Parse(Track1(Key1(0) + "," + Key1(7) + "," + Key1(449), numerator: numerator, denominator: denominator));

        Assert.Equal(1, asset.UpgradedFrom);
        Assert.Equal(numerator, asset.DisplayFrameRate!.Value.Numerator);
        Assert.Equal(denominator, asset.DisplayFrameRate.Value.Denominator);
        Assert.Equal(0d, asset.GetKey(0).TimeSeconds);
        Assert.Equal((double)(7L * denominator) / numerator, asset.GetKey(1).TimeSeconds);
        Assert.Equal((double)(449L * denominator) / numerator, asset.GetKey(2).TimeSeconds);
        Assert.Equal((double)(450L * denominator) / numerator, asset.DurationSeconds);
    }

    [Fact]
    public void AVersion1HermiteTrack_HasItsGivenValueTangentsPerSecond_AndItsControlsUnchanged()
    {
        var json = Track1(
            Key1(0, 0f, extra: "\"position_out_tangent\": [0.5, 1, -2], \"field_of_view_out_tangent\": 0.25, \"rotation_out_tangent\": [0, 0.1, 0, 1]")
            + "," + Key1(30, 10f), "hermite", numerator: 30, denominator: 1);

        var upgraded = CameraTrackAssetUpgrader.Upgrade(JObject.Parse(json), Name);
        JToken key = upgraded["keys"]![0]!;
        Assert.Equal(new[] { 15d, 30d, -60d }, key["position_out_tangent"]!.Values<double>());
        Assert.Equal(7.5d, key.Value<double>("field_of_view_out_tangent"));
        Assert.Equal(new[] { 0d, 0.1d, 0d, 1d }, key["rotation_out_tangent"]!.Values<double>());
        Assert.Null(key["frame"]);
        Assert.Equal(2, upgraded.Value<int>("version"));
        Assert.Equal(31d / 30d, upgraded.Value<double>("duration_seconds"));
    }

    [Fact]
    public void AVersion1Tangent_TooLargePerSecondForAFloat_IsKeptAtTheLargestFloat()
    {
        var upgraded = CameraTrackAssetUpgrader.Upgrade(JObject.Parse(Track1(
            Key1(0, extra: "\"position_out_tangent\": [3.4e38, -3.4e38, 0]") + "," + Key1(40, 8f), "hermite")), Name);

        Assert.Equal(new[] { (double)float.MaxValue, -(double)float.MaxValue, 0d }, upgraded["keys"]![0]!["position_out_tangent"]!.Values<double>());
    }

    [Theory]
    [InlineData("step")]
    [InlineData("linear")]
    [InlineData("hermite")]
    public void TheUpgradeInMemory_WrittenAndReadBack_IsBitForBitTheSameTrack(string interpolation)
    {
        var json = Track1(
            Key1(0, 1f, extra: interpolation == "hermite" ? "\"position_out_tangent\": [0.3, 0, 0]" : null)
            + "," + Key1(7, 4f, 0.6f) + "," + Key1(23, -2f, 1.1f)
            + "," + Key1(61, 9f, extra: interpolation == "hermite" ? "\"field_of_view_in_tangent\": 0.01" : null),
            interpolation, numerator: 30000, denominator: 1001);
        var upgradedText = CameraTrackAssetUpgrader.Upgrade(JObject.Parse(json), Name).ToString(Formatting.None);

        var fromVersion1 = Parse(json);
        var fromFile = Parse(upgradedText);

        Assert.Null(fromFile.UpgradedFrom);
        Assert.Equal(fromVersion1.KeyCount, fromFile.KeyCount);
        Assert.Equal(fromVersion1.DurationSeconds, fromFile.DurationSeconds);
        for (var index = 0; index < fromFile.KeyCount; index++)
        {
            Assert.Equal(fromVersion1.GetKey(index).TimeSeconds, fromFile.GetKey(index).TimeSeconds);
        }

        for (var seconds = 0d; seconds <= fromFile.DurationSeconds; seconds += 0.01)
        {
            Assert.True(fromVersion1.TrySampleAt(seconds, out var expected));
            Assert.True(fromFile.TrySampleAt(seconds, out var actual));
            Assert.Equal((expected.Position, expected.Rotation, expected.FieldOfView), (actual.Position, actual.Rotation, actual.FieldOfView));
        }
    }

    [Fact]
    public void AVersion1HermiteTrack_AndTheSameTrackWrittenInSeconds_GiveTheSamePoses()
    {
        // Tangents per frame at 15 frames per second, against tangents per second (x 15) at the times of the frames.
        var version1 = Parse(Track1(
            Key1(0, 0f, extra: "\"position_out_tangent\": [0.4, 0, 0]") + "," + Key1(15, 6f) + "," + Key1(45, 2f, extra: "\"position_in_tangent\": [-0.2, 0, 0]"),
            "hermite"));
        var version2 = Parse(Track2(
            Key2("0", 0f, extra: "\"position_out_tangent\": [6, 0, 0]") + "," + Key2("1", 6f) + "," + Key2("3", 2f, extra: "\"position_in_tangent\": [-3, 0, 0]"),
            "3.0666666666666664", "hermite"));

        for (var frame = 0d; frame <= 46d; frame += 0.25)
        {
            Assert.True(version1.TrySampleFrame(frame, out var expected));
            Assert.True(version2.TrySampleAt(frame / 15d, out var actual));
            Assert.InRange(Vector3.Distance(expected.Position, actual.Position), 0f, 1e-5f);
            Assert.InRange(MathF.Abs(expected.FieldOfView - actual.FieldOfView), 0f, 1e-6f);
            Assert.True(Quaternion.Dot(expected.Rotation, actual.Rotation) >= 1f - 1e-6f);
        }
    }

    // ---- Playing a version 2 track ----

    [Fact]
    public void OnItsOwnTime_AVersion2Track_EndsAtItsDuration_AfterItsLastKey()
    {
        using var rig = new CameraTrackTestRig(Track2(Key2("0", 10f) + "," + Key2("0.25", 20f), "1"));
        Entity entity = rig.AddCamera(null);
        CameraTrackComponent track = CameraTrackTestRig.Track(entity);
        PerspectiveCameraComponent camera = CameraTrackTestRig.Camera(entity);
        track.Play();

        for (var update = 1; update <= 7; update++)
        {
            entity.Update(0.125f);
            Assert.True(track.IsPlaying, $"update {update}");
        }

        Assert.Equal(20f, camera.LocalPosition.X);
        entity.Update(0.125f);
        Assert.False(track.IsPlaying);
        Assert.True(track.IsEnded);
        Assert.Equal(20f, camera.LocalPosition.X);
    }

    [Theory]
    [InlineData(10, 9)]
    [InlineData(4, 3)]
    public void OnADrivenDirector_AVersion2Track_EndsOnTheStepBeforeItsDuration(int stepsPerSecond, int endStep)
    {
        // Duration 1 s: the step s with s + 1 = ceil(1 x S - 1e-6) is S - 1.
        using var rig = new CameraTrackTestRig(Track2(Key2("0", 10f) + "," + Key2("0.25", 20f), "1"));
        Entity entity = rig.AddCamera(null);
        CameraTrackComponent track = CameraTrackTestRig.Track(entity);
        PerspectiveCameraComponent camera = CameraTrackTestRig.Camera(entity);
        CutsceneDirector director = rig.World.RuntimeSystems.CreateCutsceneDirector(stepsPerSecond);
        director.Play(new CutsceneAsset { Name = "Driven", RootAction = new PlayCameraTrackCutsceneActionData { EntityName = entity.Name } });

        for (var step = 0; step <= endStep; step++)
        {
            director.Step();
            Assert.Equal(step < endStep, track.IsPlaying);
            Assert.Equal(step * 4 < stepsPerSecond ? 10f : 20f, camera.LocalPosition.X);
        }

        Assert.True(track.IsEnded);
    }
}
