using System.Globalization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Scene.Cameras;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

public sealed class CameraTrackAssetTests
{
    private const string Name = "tracks/intro.cameratrack";

    private static string Key(int frame, float x = 0f, float fov = 0.8f, string rotation = "[0, 0, 0, 1]", string? extra = null)
        => string.Create(CultureInfo.InvariantCulture,
            $"{{\"frame\": {frame}, \"position\": [{x}, 0, 0], \"rotation\": {rotation}, \"field_of_view\": {fov}{(extra == null ? "" : ", " + extra)}}}");

    private static string Track(string keys, string interpolation = "", string rate = "{\"numerator\": 15, \"denominator\": 1}")
        => $"{{\"frame_rate\": {rate}, {interpolation}\"keys\": [{keys}]}}";

    private static CameraTrackAsset Parse(string json) => CameraTrackAsset.Parse(json, Name);

    // The pose at a frame of a version 1 track, upgraded on load: at the time frame × d / n of that frame (ADR-0393).
    private static bool TrySampleFrame(CameraTrackAsset asset, double frame, out CameraTrackPose pose)
    {
        CameraTrackFrameRate rate = asset.DisplayFrameRate!.Value;
        return asset.TrySampleAt(frame * rate.Denominator / rate.Numerator, out pose);
    }

    private static void AssertError(string json, string expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() => Parse(json));
        Assert.Contains(Name, exception.Message);
        Assert.Contains(expected, exception.Message);
    }

    [Fact]
    public void Parse_ReadsTheRateTheInterpolationAndTheKeys()
    {
        var asset = Parse(Track(Key(0, 1f) + "," + Key(4, 2f, 1.2f), "\"interpolation\": \"linear\", ",
            "{\"numerator\": 30000, \"denominator\": 1001}"));

        Assert.Equal(Name, asset.Name);
        Assert.Equal(30000u, asset.DisplayFrameRate!.Value.Numerator);
        Assert.Equal(1001u, asset.DisplayFrameRate.Value.Denominator);
        Assert.Equal(1, asset.UpgradedFrom);
        Assert.Equal(CameraTrackInterpolation.Linear, asset.Interpolation);
        Assert.False(asset.HasDepthRange);
        Assert.Equal(2, asset.KeyCount);
        Assert.Equal(4 * 1001d / 30000, asset.GetKey(1).TimeSeconds);
        Assert.Equal(5 * 1001d / 30000, asset.DurationSeconds);
        Assert.Equal(new Vector3(2f, 0f, 0f), asset.GetKey(1).Pose.Position);
        Assert.Equal(1.2f, asset.GetKey(1).Pose.FieldOfView);
    }

    [Fact]
    public void Parse_TheInterpolationDefaultsToStep()
        => Assert.Equal(CameraTrackInterpolation.Step, Parse(Track(Key(0))).Interpolation);

    [Fact]
    public void Parse_NormalisesTheRotation()
    {
        var asset = Parse(Track(Key(0, rotation: "[0, 0, 0, 4]")));

        Assert.Equal(Quaternion.Identity, asset.GetKey(0).Pose.Rotation);
    }

    [Fact]
    public void Parse_ReadsTheDepthRangeWhenEveryKeyGivesIt()
    {
        var asset = Parse(Track(
            Key(0, extra: "\"near_plane\": 0.5, \"far_plane\": 50") + "," + Key(2, extra: "\"near_plane\": 1, \"far_plane\": 90")));

        Assert.True(asset.HasDepthRange);
        Assert.True(asset.GetKey(1).Pose.HasDepthRange);
        Assert.Equal(0.5f, asset.GetKey(0).Pose.NearPlane);
        Assert.Equal(90f, asset.GetKey(1).Pose.FarPlane);
    }

    [Fact]
    public void Parse_InvalidJson_NamesTheAsset()
        => AssertError("{ not json", "invalid JSON");

    [Fact]
    public void Parse_FrameRate_Missing() => AssertError("{\"keys\": [" + Key(0) + "]}", "invalid frame_rate");

    [Theory]
    [InlineData("{\"numerator\": 0, \"denominator\": 1}", "frame_rate.numerator")]
    [InlineData("{\"numerator\": 15, \"denominator\": 0}", "frame_rate.denominator")]
    [InlineData("{\"numerator\": 15}", "frame_rate.denominator")]
    [InlineData("{\"numerator\": 1.5, \"denominator\": 1}", "frame_rate.numerator")]
    public void Parse_FrameRate_Invalid(string rate, string field)
        => AssertError(Track(Key(0), "", rate), "invalid " + field);

    [Fact]
    public void Parse_Interpolation_Unknown()
        => AssertError(Track(Key(0), "\"interpolation\": \"cubic\", "), "invalid interpolation");

    [Fact]
    public void Parse_Keys_Empty() => AssertError(Track(""), "invalid keys");

    [Fact]
    public void Parse_Keys_Missing()
        => AssertError("{\"frame_rate\": {\"numerator\": 15, \"denominator\": 1}}", "invalid keys");

    [Fact]
    public void Parse_Key_NotAnObject() => AssertError(Track(Key(0) + ",3"), "key 1: invalid key");

    [Fact]
    public void Parse_Frame_Negative() => AssertError(Track(Key(-1)), "key 0: invalid frame");

    [Fact]
    public void Parse_Frame_NotAnInteger()
        => AssertError(Track("{\"frame\": 1.5, \"position\": [0,0,0], \"rotation\": [0,0,0,1], \"field_of_view\": 1}"), "key 0: invalid frame");

    [Fact]
    public void Parse_Frames_NotSorted() => AssertError(Track(Key(3) + "," + Key(2)), "key 1: invalid frame");

    [Fact]
    public void Parse_Frames_Duplicated() => AssertError(Track(Key(2) + "," + Key(2)), "key 1: invalid frame");

    [Fact]
    public void Parse_Position_WrongLength()
        => AssertError(Track("{\"frame\": 0, \"position\": [0,0], \"rotation\": [0,0,0,1], \"field_of_view\": 1}"), "key 0: invalid position");

    [Fact]
    public void Parse_Position_NotANumber()
        => AssertError(Track("{\"frame\": 0, \"position\": [0,\"a\",0], \"rotation\": [0,0,0,1], \"field_of_view\": 1}"), "key 0: invalid position");

    [Fact]
    public void Parse_Rotation_Zero() => AssertError(Track(Key(0, rotation: "[0, 0, 0, 0]")), "key 0: invalid rotation");

    [Fact]
    public void Parse_Rotation_WrongLength() => AssertError(Track(Key(0, rotation: "[0, 0, 1]")), "key 0: invalid rotation");

    [Theory]
    [InlineData(0.05f)]
    [InlineData(3.1f)]
    public void Parse_FieldOfView_OutsideTheBoundsOfTheCamera(float fov)
        => AssertError(Track(Key(0) + "," + Key(1, fov: fov)), "key 1: invalid field_of_view");

    [Fact]
    public void Parse_FieldOfView_Missing()
        => AssertError(Track("{\"frame\": 0, \"position\": [0,0,0], \"rotation\": [0,0,0,1]}"), "key 0: invalid field_of_view");

    [Fact]
    public void Parse_FieldOfView_AtTheBoundsIsValid()
    {
        var asset = Parse(Track(Key(0, fov: 0.1f) + "," + Key(1, fov: CameraTrackAsset.MaxFieldOfView)));

        Assert.Equal(2, asset.KeyCount);
    }

    [Fact]
    public void Parse_DepthRange_OnlyOnSomeKeys()
        => AssertError(Track(Key(0, extra: "\"near_plane\": 1, \"far_plane\": 10") + "," + Key(1)), "key 1: invalid near_plane/far_plane");

    [Fact]
    public void Parse_DepthRange_NearWithoutFar()
        => AssertError(Track(Key(0, extra: "\"near_plane\": 1")), "key 0: invalid far_plane");

    [Fact]
    public void Parse_DepthRange_FarNotAfterNear()
        => AssertError(Track(Key(0, extra: "\"near_plane\": 5, \"far_plane\": 5")), "key 0: invalid far_plane");

    [Fact]
    public void Parse_DepthRange_NearNotPositive()
        => AssertError(Track(Key(0, extra: "\"near_plane\": 0, \"far_plane\": 5")), "key 0: invalid near_plane");

    [Fact]
    public void TrySample_BeforeTheFirstKey_HasNoPose()
    {
        var asset = Parse(Track(Key(3, 1f) + "," + Key(6, 2f)));

        Assert.False(TrySampleFrame(asset, 2, out var pose));
        Assert.Equal(default, pose.Position);
        Assert.False(TrySampleFrame(asset, -1, out _));
    }

    [Fact]
    public void TrySample_Step_KeepsTheLastKeyAtOrBeforeTheFrame()
    {
        var asset = Parse(Track(Key(0, 1f) + "," + Key(4, 2f) + "," + Key(8, 3f)));

        Assert.True(TrySampleFrame(asset, 0, out var pose));
        Assert.Equal(1f, pose.Position.X);
        TrySampleFrame(asset, 3, out pose);
        Assert.Equal(1f, pose.Position.X);
        TrySampleFrame(asset, 4, out pose);
        Assert.Equal(2f, pose.Position.X);
        TrySampleFrame(asset, 7, out pose);
        Assert.Equal(2f, pose.Position.X);
        TrySampleFrame(asset, 8, out pose);
        Assert.Equal(3f, pose.Position.X);
    }

    [Fact]
    public void TrySample_AfterTheLastKey_KeepsTheLastPose()
    {
        foreach (var interpolation in new[] { "", "\"interpolation\": \"linear\", " })
        {
            var asset = Parse(Track(Key(0, 1f) + "," + Key(4, 2f), interpolation));

            Assert.True(TrySampleFrame(asset, 1000, out var pose));
            Assert.Equal(2f, pose.Position.X);
        }
    }

    [Fact]
    public void TrySample_Linear_BlendsPositionFieldOfViewAndDepthRange()
    {
        var asset = Parse(Track(
            Key(0, 0f, 1f, extra: "\"near_plane\": 1, \"far_plane\": 100") + "," +
            Key(4, 8f, 2f, extra: "\"near_plane\": 3, \"far_plane\": 200"),
            "\"interpolation\": \"linear\", "));

        Assert.True(TrySampleFrame(asset, 1, out var pose));

        Assert.Equal(2f, pose.Position.X, 5);
        Assert.Equal(1.25f, pose.FieldOfView, 5);
        Assert.True(pose.HasDepthRange);
        Assert.Equal(1.5f, pose.NearPlane, 5);
        Assert.Equal(125f, pose.FarPlane, 5);
        TrySampleFrame(asset, 4, out pose);
        Assert.Equal(8f, pose.Position.X);
    }

    [Fact]
    public void TrySample_Linear_TakesTheShortestArcForTheRotation()
    {
        //  The second key is written with the opposite sign: it is the same orientation, and the blend must still
        //  go the short way, through 30 degrees, not the long way round.
        var a = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(10f));
        var b = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(50f));
        var flipped = new Quaternion(-b.X, -b.Y, -b.Z, -b.W);
        var asset = Parse(Track(
            Key(0, rotation: Format(a)) + "," + Key(2, rotation: Format(flipped)),
            "\"interpolation\": \"linear\", "));

        Assert.True(TrySampleFrame(asset, 1, out var pose));

        var expected = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(30f));
        var dot = Quaternion.Dot(pose.Rotation, expected);
        Assert.Equal(1f, MathF.Abs(dot), 4);
        Assert.Equal(1f, pose.Rotation.Length(), 4);
    }

    private static string Format(Quaternion q)
        => string.Create(CultureInfo.InvariantCulture, $"[{q.X:R}, {q.Y:R}, {q.Z:R}, {q.W:R}]");

    // ---- Continuous time (ADR-0350 D7) ----

    [Fact]
    public void TrySampleAtAFraction_Linear_BlendsAtTheExactFraction()
    {
        var asset = Parse(Track(
            Key(0, 0f, 0.5f, extra: "\"near_plane\": 1, \"far_plane\": 10") + "," + Key(4, 8f, 0.9f, extra: "\"near_plane\": 3, \"far_plane\": 50"),
            "\"interpolation\": \"linear\", "));

        Assert.True(TrySampleFrame(asset, 1.5, out var pose));

        Assert.Equal(3f, pose.Position.X, 5);
        Assert.Equal(0.65f, pose.FieldOfView, 5);
        Assert.Equal(1.75f, pose.NearPlane, 5);
        Assert.Equal(25f, pose.FarPlane, 5);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\"interpolation\": \"linear\", ")]
    [InlineData("\"interpolation\": \"hermite\", ")]
    public void TrySampleAtAWholeFrame_IsTheSampleOfThatFrame(string interpolation)
    {
        var asset = Parse(Track(Key(0, 0f, rotation: "[0, 0, 0, 1]") + "," + Key(3, 6f, 1.1f, rotation: "[0, 0.6, 0, 0.8]") + "," + Key(7, -2f, 0.4f, rotation: "[0.6, 0, 0, 0.8]"), interpolation));

        for (var frame = 0; frame < 10; frame++)
        {
            Assert.True(TrySampleFrame(asset, frame, out var whole));
            Assert.True(TrySampleFrame(asset, (double)frame, out var continuous));
            Assert.Equal(whole, continuous);
        }
    }

    [Fact]
    public void TrySampleAtAFraction_Step_KeepsTheKeyOfTheWholeFrame()
    {
        var asset = Parse(Track(Key(0, 1f) + "," + Key(4, 2f) + "," + Key(8, 3f)));

        for (var frame = 0.0; frame < 12.0; frame += 0.25)
        {
            Assert.True(TrySampleFrame(asset, frame, out var continuous));
            Assert.True(TrySampleFrame(asset, (int)Math.Floor(frame), out var whole));
            Assert.Equal(whole, continuous);
        }
    }

    [Fact]
    public void TrySampleAtAFraction_LeavesNoGapAtAKey()
    {
        var asset = Parse(Track(Key(0, 0f) + "," + Key(4, 8f) + "," + Key(6, 0f), "\"interpolation\": \"linear\", "));

        Assert.True(TrySampleFrame(asset, 4.0 - 1e-6, out var before));
        Assert.True(TrySampleFrame(asset, 4.0, out var at));
        Assert.True(TrySampleFrame(asset, 4.0 + 1e-6, out var after));

        Assert.Equal(at.Position.X, before.Position.X, 3);
        Assert.Equal(at.Position.X, after.Position.X, 3);
    }

    [Fact]
    public void TrySampleAtAFraction_BeforeTheFirstKey_NaN_AndPastTheEnd()
    {
        var asset = Parse(Track(Key(2, 1f) + "," + Key(6, 5f), "\"interpolation\": \"linear\", "));

        Assert.False(TrySampleFrame(asset, 1.999, out var none));
        Assert.Equal(default, none);
        Assert.False(TrySampleFrame(asset, double.NaN, out _));
        Assert.True(TrySampleFrame(asset, 6.5, out var past));
        Assert.Equal(5f, past.Position.X);
        Assert.True(TrySampleFrame(asset, double.PositiveInfinity, out var infinite));
        Assert.Equal(5f, infinite.Position.X);
    }

    [Fact]
    public void TrySampleAtAFraction_AllocatesNothing()
    {
        var asset = Parse(Track(Key(0, 0f) + "," + Key(10, 5f) + "," + Key(20, 9f), "\"interpolation\": \"linear\", "));
        TrySampleFrame(asset, 5.5, out _);
        var sum = 0f;

        var before = AllocationWindow.Start();
        for (var frame = -2.0; frame < 30.0; frame += 0.3)
        {
            TrySampleFrame(asset, frame, out var pose);
            sum += pose.Position.X;
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.True(sum > 0f);
    }

    // ---- Hermite keys (ADR-0348) ----

    private const string Hermite = "\"interpolation\": \"hermite\", ";

    private static float Fraction(CameraTrackAsset asset, double frame)
    {
        Assert.True(TrySampleFrame(asset, frame, out var pose));
        return pose.Position.X;
    }

    [Fact]
    public void Parse_Hermite_IsRead()
        => Assert.Equal(CameraTrackInterpolation.Hermite, Parse(Track(Key(0) + "," + Key(3, 1f), Hermite)).Interpolation);

    [Fact]
    public void Parse_Interpolation_Unknown_NamesTheThreeKinds()
        => AssertError(Track(Key(0), "\"interpolation\": \"cubic\", "), "\"hermite\"");

    [Theory]
    [InlineData("")]
    [InlineData("\"interpolation\": \"linear\", ")]
    public void Parse_ATangentOnATrackThatIsNotHermite_IsRefused(string interpolation)
        => AssertError(Track(Key(0) + "," + Key(3, extra: "\"position_out_tangent\": [1, 0, 0]"), interpolation), "key 1: invalid position_out_tangent");

    [Fact]
    public void Parse_ADepthRangeTangentWithoutADepthRange_IsRefused()
        => AssertError(Track(Key(0, extra: "\"near_plane_in_tangent\": 1") + "," + Key(3), Hermite), "key 0: invalid near_plane_in_tangent");

    [Theory]
    [InlineData("\"position_in_tangent\": [1, 0]", "position_in_tangent")]
    [InlineData("\"position_out_tangent\": [1, \"a\", 0]", "position_out_tangent")]
    [InlineData("\"field_of_view_out_tangent\": \"x\"", "field_of_view_out_tangent")]
    [InlineData("\"rotation_in_tangent\": [0, 0, 0, 0]", "rotation_in_tangent")]
    [InlineData("\"rotation_out_tangent\": [0, 0, 1]", "rotation_out_tangent")]
    public void Parse_AnInvalidTangent_NamesTheKeyAndTheField(string tangent, string field)
        => AssertError(Track(Key(0) + "," + Key(3, extra: tangent), Hermite), $"key 1: invalid {field}");

    [Fact]
    public void Hermite_GoesThroughTheKeys_WithTheirGivenTangents()
    {
        // Keys at frames 0 and 4; out tangent 3 per frame at the first, in tangent -1 per frame at the second.
        var asset = Parse(Track(
            Key(0, 0f, extra: "\"position_out_tangent\": [3, 0, 0]") + "," + Key(4, 8f, extra: "\"position_in_tangent\": [-1, 0, 0]"),
            Hermite));

        const double h = 1e-3;
        Assert.Equal(0f, Fraction(asset, 0.0), 5);
        Assert.Equal(8f, Fraction(asset, 4.0), 5);
        Assert.Equal(3f, (Fraction(asset, h) - Fraction(asset, 0.0)) / h, 1);
        Assert.Equal(-1f, (Fraction(asset, 4.0) - Fraction(asset, 4.0 - h)) / h, 1);
    }

    [Fact]
    public void Hermite_WithoutTangents_IsTheCatmullRomCurveOfTheKeys()
    {
        int[] frames = { 0, 2, 5, 9 };
        float[] x = { 0f, 4f, 1f, 7f };
        var asset = Parse(Track(string.Join(",", frames.Select((frame, i) => Key(frame, x[i]))), Hermite));

        // Reference: non-uniform Catmull-Rom slopes per frame, one-sided at the ends, and the cubic Hermite basis.
        float Slope(int i)
        {
            var before = Math.Max(i - 1, 0);
            var after = Math.Min(i + 1, frames.Length - 1);
            return (x[after] - x[before]) / (frames[after] - frames[before]);
        }

        for (var segment = 0; segment < frames.Length - 1; segment++)
        {
            for (var step = 1; step < 8; step++)
            {
                double t = step / 8.0;
                double span = frames[segment + 1] - frames[segment];
                double expected = (2 * t * t * t - 3 * t * t + 1) * x[segment] + (t * t * t - 2 * t * t + t) * span * Slope(segment)
                    + (-2 * t * t * t + 3 * t * t) * x[segment + 1] + (t * t * t - t * t) * span * Slope(segment + 1);
                Assert.Equal((float)expected, Fraction(asset, frames[segment] + t * span), 4);
            }
        }

        // The slope is the same on both sides of an inner key.
        const double h = 1e-3;
        var left = (Fraction(asset, 5.0) - Fraction(asset, 5.0 - h)) / h;
        var right = (Fraction(asset, 5.0 + h) - Fraction(asset, 5.0)) / h;
        Assert.Equal(left, right, 1);
    }

    [Fact]
    public void Hermite_TheRotationStaysUnit_TurnsTheShortWay_AndNeverChangesSign()
    {
        // The third key is written on the other hemisphere: the same rotation as its neighbour's side, with the opposite sign.
        var q1 = Quaternion.CreateFromAxisAngle(Vector3.Up, 0.9f);
        var q2 = -Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1f, 1f, 0f)), 1.4f);
        var asset = Parse(Track(
            Key(0) + "," + Key(3, 1f, rotation: Format(q1)) + "," + Key(7, 2f, rotation: Format(q2)) + "," + Key(10, 3f, rotation: Format(Quaternion.Identity)),
            Hermite));

        Assert.True(TrySampleFrame(asset, 0.0, out var previous));
        for (var frame = 0.05; frame <= 10.0; frame += 0.05)
        {
            Assert.True(TrySampleFrame(asset, frame, out var pose));
            Assert.Equal(1f, pose.Rotation.Length(), 4);
            Assert.True(Quaternion.Dot(previous.Rotation, pose.Rotation) > 0.99f, $"Sign jump or jump at frame {frame}.");
            previous = pose;
        }

        // The key is the rotation it gives, on the hemisphere of the key before it.
        Assert.True(TrySampleFrame(asset, 7, out var key));
        Assert.True(MathF.Abs(Quaternion.Dot(key.Rotation, q2)) > 0.99999f);
        Assert.True(Quaternion.Dot(key.Rotation, q2) < 0f);
    }

    [Fact]
    public void Hermite_TheFieldOfViewAndTheDepthRangeStayInTheirBounds()
    {
        // Steep given tangents would overshoot: the field of view is clamped to the bounds of the camera, the depth range to
        // the planes of its two keys, far beyond near.
        var asset = Parse(Track(
            Key(0, fov: 0.2f, extra: "\"near_plane\": 1, \"far_plane\": 2, \"field_of_view_out_tangent\": -5, \"near_plane_out_tangent\": 40, \"far_plane_out_tangent\": -40")
            + "," + Key(4, fov: 3f, extra: "\"near_plane\": 1.5, \"far_plane\": 3, \"field_of_view_in_tangent\": 5"),
            Hermite));

        for (var frame = 0.0; frame <= 4.0; frame += 0.1)
        {
            Assert.True(TrySampleFrame(asset, frame, out var pose));
            Assert.InRange(pose.FieldOfView, CameraTrackAsset.MinFieldOfView, CameraTrackAsset.MaxFieldOfView);
            Assert.InRange(pose.NearPlane, 1f, 1.5f);
            Assert.InRange(pose.FarPlane, 2f, 3f);
            Assert.True(pose.FarPlane > pose.NearPlane);
        }
    }

    // Reference SQUAD in double, with slerps that stay on the arc they are given.
    private static Quaternion ReferenceSquad(Quaternion q0, Quaternion q1, Quaternion a0, Quaternion b1, double t)
    {
        static double[] Slerp(double[] a, double[] b, double u)
        {
            var dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
            var angle = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
            if (angle < 1e-9)
            {
                return a;
            }

            double wa = Math.Sin((1 - u) * angle) / Math.Sin(angle), wb = Math.Sin(u * angle) / Math.Sin(angle);
            return new[] { wa * a[0] + wb * b[0], wa * a[1] + wb * b[1], wa * a[2] + wb * b[2], wa * a[3] + wb * b[3] };
        }

        static double[] D(Quaternion q) => new double[] { q.X, q.Y, q.Z, q.W };
        var r = Slerp(Slerp(D(q0), D(q1), t), Slerp(D(a0), D(b1), t), 2 * t * (1 - t));
        var length = Math.Sqrt(r[0] * r[0] + r[1] * r[1] + r[2] * r[2] + r[3] * r[3]);
        return new Quaternion((float)(r[0] / length), (float)(r[1] / length), (float)(r[2] / length), (float)(r[3] / length));
    }

    [Fact]
    public void Hermite_GivenRotationControls_AreNormalisedPutOnTheHemisphereOfTheirKey_AndUsed()
    {
        var q1 = Quaternion.CreateFromAxisAngle(Vector3.Up, 1.2f);
        var a0 = Quaternion.CreateFromAxisAngle(Vector3.Right, 0.5f);
        var b1 = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0f, 1f, 1f)), 0.8f);
        // a0 is written scaled by 3 and with the opposite sign: the track normalises it and puts it back near its key.
        var asset = Parse(Track(
            Key(0, extra: $"\"rotation_out_tangent\": {Format(a0 * -3f)}") + "," + Key(4, 1f, rotation: Format(q1), extra: $"\"rotation_in_tangent\": {Format(b1)}"),
            Hermite));

        for (var step = 1; step < 8; step++)
        {
            var t = step / 8.0;
            Assert.True(TrySampleFrame(asset, 4 * t, out var pose));
            var expected = ReferenceSquad(Quaternion.Identity, q1, a0, b1, t);
            var swapped = ReferenceSquad(Quaternion.Identity, q1, b1, a0, t);
            Assert.True(Quaternion.Dot(expected, pose.Rotation) > 0.99999f, $"t = {t}: {pose.Rotation} drawn, {expected} expected.");
            // Halfway the two controls weigh the same: swapping them changes nothing there.
            Assert.True(step == 4 || Quaternion.Dot(swapped, pose.Rotation) < 0.9999f, $"t = {t}: in and out controls look swapped.");
        }
    }

    [Fact]
    public void Hermite_AControlMoreThanAQuarterTurnFromItsKey_IsRefused()
    {
        // Controls this far let the curve of the keys and the curve of the controls reach opposite rotations, where SQUAD
        // turns the camera half a turn at once (a key at identity with an out control at -178 degrees, a key at 170 degrees
        // with an in control at 348 degrees, about the same axis).
        var a0 = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(-178f));
        AssertError(Track(Key(0, extra: $"\"rotation_out_tangent\": {Format(a0)}") + "," + Key(4), Hermite),
            "key 0: invalid rotation_out_tangent");

        var q1 = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(170f));
        var b1 = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(348f));
        AssertError(Track(Key(0) + "," + Key(4, rotation: Format(q1), extra: $"\"rotation_in_tangent\": {Format(b1)}"), Hermite),
            "key 1: invalid rotation_in_tangent");

        // 91 degrees of rotation is refused, 89 is read.
        AssertError(Track(Key(0, extra: $"\"rotation_out_tangent\": {Format(Quaternion.CreateFromAxisAngle(Vector3.Right, MathHelper.ToRadians(91f)))}") + "," + Key(4), Hermite),
            "key 0: invalid rotation_out_tangent");
        Parse(Track(Key(0, extra: $"\"rotation_out_tangent\": {Format(Quaternion.CreateFromAxisAngle(Vector3.Right, MathHelper.ToRadians(89f)))}") + "," + Key(4), Hermite));
    }

    [Fact]
    public void Hermite_ControlsAsFarAsAllowed_KeepTheRotationContinuous()
    {
        // Keys up to 179 degrees apart, given controls 89 degrees of rotation from their keys in seeded random directions: the
        // rotation moves continuously, without a half-turn snap, on every track.
        var random = new Random(1234);
        Quaternion RandomUnit()
        {
            var q = new Quaternion((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f,
                (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f);
            return Quaternion.Normalize(q);
        }

        Quaternion Turned(Quaternion key, float degrees)
        {
            var axis = Vector3.Normalize(new Vector3((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f));
            return Quaternion.Normalize(key * Quaternion.CreateFromAxisAngle(axis, MathHelper.ToRadians(degrees)));
        }

        for (var track = 0; track < 200; track++)
        {
            var q0 = RandomUnit();
            var q1 = Turned(q0, track % 2 == 0 ? 179f : (float)random.NextDouble() * 179f);
            var asset = Parse(Track(
                Key(0, rotation: Format(q0), extra: $"\"rotation_out_tangent\": {Format(Turned(q0, 89f))}")
                + "," + Key(4, 1f, rotation: Format(q1), extra: $"\"rotation_in_tangent\": {Format(Turned(q1, 89f))}"),
                Hermite));

            Assert.True(TrySampleFrame(asset, 0.0, out var previous));
            for (var frame = 0.005; frame <= 4.0; frame += 0.005)
            {
                Assert.True(TrySampleFrame(asset, frame, out var pose));
                Assert.Equal(1f, pose.Rotation.Length(), 4);
                Assert.True(Quaternion.Dot(previous.Rotation, pose.Rotation) > 0.99f, $"Track {track}: jump at frame {frame}.");
                previous = pose;
            }
        }
    }

    [Fact]
    public void Hermite_WhereTheTwoPlanesWouldCross_TheDepthRangeBlendsLinearly()
    {
        // The near plane overshoots up to the 5 of its next key, the far plane down to the 2 of its first: clamped, far would
        // be before near, so both blend linearly.
        var asset = Parse(Track(
            Key(0, extra: "\"near_plane\": 1, \"far_plane\": 2, \"near_plane_out_tangent\": 40, \"far_plane_out_tangent\": -40")
            + "," + Key(4, extra: "\"near_plane\": 5, \"far_plane\": 10"),
            Hermite));

        Assert.True(TrySampleFrame(asset, 1.0, out var pose));
        Assert.Equal(2f, pose.NearPlane, 4);
        Assert.Equal(4f, pose.FarPlane, 4);
        for (var frame = 0.0; frame <= 4.0; frame += 0.1)
        {
            Assert.True(TrySampleFrame(asset, frame, out pose));
            Assert.True(pose.FarPlane > pose.NearPlane, $"frame {frame}");
        }
    }

    [Fact]
    public void Hermite_TheFieldOfViewAndTheDepthRange_FollowTheirTangents()
    {
        // Field of view: Catmull-Rom through three keys; near plane: given tangents at both keys of the first segment.
        var asset = Parse(Track(
            Key(0, fov: 0.5f, extra: "\"near_plane\": 1, \"far_plane\": 50, \"near_plane_out_tangent\": 0.5")
            + "," + Key(2, fov: 0.9f, extra: "\"near_plane\": 2, \"far_plane\": 50, \"near_plane_in_tangent\": 0")
            + "," + Key(6, fov: 0.7f, extra: "\"near_plane\": 2, \"far_plane\": 50"),
            Hermite));

        static double Curve(double p0, double m0, double p1, double m1, double span, double t)
            => (2 * t * t * t - 3 * t * t + 1) * p0 + (t * t * t - 2 * t * t + t) * span * m0 + (-2 * t * t * t + 3 * t * t) * p1 + (t * t * t - t * t) * span * m1;

        var slope0 = (0.9 - 0.5) / 2.0;
        var slope1 = (0.7 - 0.5) / 6.0;
        var slope2 = (0.7 - 0.9) / 4.0;
        for (var step = 1; step < 8; step++)
        {
            var t = step / 8.0;
            Assert.True(TrySampleFrame(asset, 2 * t, out var first));
            Assert.Equal((float)Curve(0.5, slope0, 0.9, slope1, 2, t), first.FieldOfView, 4);
            Assert.Equal((float)Curve(1, 0.5, 2, 0, 2, t), first.NearPlane, 4);
            Assert.True(TrySampleFrame(asset, 2 + 4 * t, out var second));
            Assert.Equal((float)Curve(0.9, slope1, 0.7, slope2, 4, t), second.FieldOfView, 4);
        }
    }

    [Fact]
    public void Hermite_HugeTangents_NeverGiveNaN()
    {
        var asset = Parse(Track(
            Key(0, fov: 0.5f, extra: "\"position_out_tangent\": [3.4e38, 0, 0], \"field_of_view_out_tangent\": 3.4e38")
            + "," + Key(40, 8f, fov: 0.9f, extra: "\"position_in_tangent\": [3.4e38, 0, 0], \"field_of_view_in_tangent\": 3.4e38"),
            Hermite));

        // Over 40 frames each tangent term overflows to infinity, of opposite signs: their sum is not a number.
        for (var frame = 0.0; frame <= 40.0; frame += 2.5)
        {
            Assert.True(TrySampleFrame(asset, frame, out var pose));
            Assert.True(float.IsFinite(pose.Position.X), $"frame {frame}");
            Assert.True(float.IsFinite(pose.FieldOfView), $"frame {frame}");
        }
    }

    [Fact]
    public void Hermite_ASingleKey_IsItsPose()
    {
        var asset = Parse(Track(Key(2, 5f), Hermite));

        Assert.True(TrySampleFrame(asset, 2.5, out var pose));
        Assert.Equal(5f, pose.Position.X);
    }

    [Fact]
    public void Hermite_TrySample_AllocatesNothing()
    {
        var asset = Parse(Track(Key(0, 0f) + "," + Key(10, 5f, rotation: "[0, 0.6, 0, 0.8]") + "," + Key(20, 9f), Hermite));
        TrySampleFrame(asset, 5.5, out _);
        TrySampleFrame(asset, 5, out _);
        var sum = 0f;

        var before = AllocationWindow.Start();
        for (var frame = -2.0; frame < 30.0; frame += 0.3)
        {
            TrySampleFrame(asset, frame, out var pose);
            TrySampleFrame(asset, (int)frame, out var whole);
            sum += pose.Position.X + whole.Position.X;
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.True(sum > 0f);
    }

    [Fact]
    public void TrySample_AllocatesNothing()
    {
        var asset = Parse(Track(Key(0, 0f) + "," + Key(10, 5f) + "," + Key(20, 9f), "\"interpolation\": \"linear\", "));
        TrySampleFrame(asset, 5, out _);
        var sum = 0f;

        var before = AllocationWindow.Start();
        for (var frame = -2; frame < 30; frame++)
        {
            TrySampleFrame(asset, frame, out var pose);
            sum += pose.Position.X;
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.True(sum > 0f);
    }

    [Fact]
    public void Loader_LoadsAFileFromDisk()
    {
        var path = Path.Combine(Path.GetTempPath(), "casa-cameratrack-" + Guid.NewGuid().ToString("N") + ".cameratrack");
        File.WriteAllText(path, Track(Key(0, 1f)));
        try
        {
            var loader = new CameraTrackAssetLoader();

            var asset = Assert.IsType<CameraTrackAsset>(loader.LoadAsset(path, new AssetContentManager()));

            Assert.Equal(path, asset.Name);
            Assert.Equal(1, asset.KeyCount);
            Assert.True(loader.IsFileSupported(path));
            Assert.True(loader.IsFileSupported("A.CAMERATRACK"));
            Assert.False(loader.IsFileSupported("a.mdecvideo"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Loader_OnAnInvalidFile_ThrowsAnErrorNamingTheFileTheKeyAndTheField()
    {
        var path = Path.Combine(Path.GetTempPath(), "casa-cameratrack-" + Guid.NewGuid().ToString("N") + ".cameratrack");
        File.WriteAllText(path, Track(Key(0) + "," + Key(1, fov: 9f)));
        try
        {
            var exception = Assert.Throws<InvalidDataException>(
                () => new CameraTrackAssetLoader().LoadAsset(path, new AssetContentManager()));

            Assert.Contains(path, exception.Message);
            Assert.Contains("key 1: invalid field_of_view", exception.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Extension_IsDeclaredAndTheAssetTypeIsInferredFromIt()
    {
        Assert.Equal(".cameratrack", Constants.FileNameExtensions.CameraTrack);
        Assert.Equal("cameratrack", AssetInfo.InferAssetType(@"Tracks\intro.cameratrack"));
    }

    [Fact]
    public void Registry_RegistersTheLoader()
    {
        var manager = new AssetContentManager();
        Assert.False(manager.IsFileSupported("intro.cameratrack"));

        AssetLoaderRegistry.RegisterLoaders(manager);

        Assert.True(manager.IsFileSupported("intro.cameratrack"));
    }
}
