using System.Globalization;
using System.Text;
using CasaEngine.Framework.Scene.Cameras;

namespace CasaEngine.Tests.Video;

/// <summary>
/// The camera track of Projects/VideoCameraTrackSample (plan P8): a slow arc of the camera around a point of the scene, one key
/// per picture of the clip of <see cref="VideoSampleClip"/>, so the picture and the pose of the camera change together. The
/// numbers are written with a fixed count of decimals, so the bytes are the same on every machine; a data test compares them
/// with the committed file. The file is at version 2 (ADR-0393): keys and end in seconds, the times written in their shortest
/// round-trip form, computed as the upgrade of version 1 computes them, so the file reads back equal to the version 1 file it
/// replaces once upgraded (<see cref="BuildVersion1"/>).
/// </summary>
internal static class VideoCameraTrackSampleTrack
{
    /// <summary>The point of the scene the camera looks at.</summary>
    public const double TargetX = 0.0;
    public const double TargetY = 1.0;
    public const double TargetZ = 0.0;

    /// <summary>Distance of the camera from the vertical line through the target, and its height above the target.</summary>
    public const double Radius = 9.0;
    public const double Height = 3.0;

    /// <summary>The arc, in degrees around the vertical axis: the camera moves from -60 to +60 degrees over the clip.</summary>
    public const double ArcStartDegrees = -60.0;
    public const double ArcEndDegrees = 60.0;

    public const double FieldOfView = 0.7;
    public const double NearPlane = 0.5;
    public const double FarPlane = 100.0;

    /// <summary>One key per picture of the clip.</summary>
    public const int KeyCount = VideoSampleClip.FrameCount;

    /// <summary>
    /// The pictures that carry a key in the smooth track (ADR-0348): five keys on the same arc, a Hermite track whose tangents
    /// are computed (Catmull-Rom), sampled between its keys at the played time of the clip.
    /// </summary>
    public static readonly int[] SmoothKeyFrames = { 0, 15, 30, 45, 59 };

    /// <summary>Angle of the camera around the vertical axis at the given key, in radians.</summary>
    public static double Angle(int key)
        => (ArcStartDegrees + (ArcEndDegrees - ArcStartDegrees) * key / (KeyCount - 1)) * Math.PI / 180.0;

    /// <summary>Position of the camera at the given key.</summary>
    public static (double X, double Y, double Z) Position(int key)
    {
        var angle = Angle(key);
        return (TargetX + Radius * Math.Sin(angle), TargetY + Height, TargetZ + Radius * Math.Cos(angle));
    }

    /// <summary>
    /// Orientation of the camera at the given key: a turn about the vertical axis, then a pitch down to the target. The camera
    /// looks down its local -Z axis, so the turn that puts it at (sin, 0, cos) already faces the target.
    /// </summary>
    public static (double X, double Y, double Z, double W) Rotation(int key)
    {
        var halfYaw = Angle(key) * 0.5;
        var halfPitch = -Math.Atan2(Height, Radius) * 0.5;
        double cy = Math.Cos(halfYaw), sy = Math.Sin(halfYaw), cp = Math.Cos(halfPitch), sp = Math.Sin(halfPitch);
        return (cy * sp, sy * cp, -sy * sp, cy * cp);
    }

    /// <summary>The whole <c>.cameratrack</c> file, in UTF-8 with no byte order mark and a line feed after each line.</summary>
    public static byte[] Build() => Build(Enumerable.Range(0, KeyCount).ToArray(), "step", version: 2);

    /// <summary>The smooth track: the keys of <see cref="SmoothKeyFrames"/>, Hermite, with no tangent given.</summary>
    public static byte[] BuildSmooth() => Build(SmoothKeyFrames, "hermite", version: 2);

    /// <summary>The version 1 file <see cref="Build"/> replaces, keyed by picture index.</summary>
    public static byte[] BuildVersion1() => Build(Enumerable.Range(0, KeyCount).ToArray(), "step", version: 1);

    /// <summary>The version 1 file <see cref="BuildSmooth"/> replaces.</summary>
    public static byte[] BuildSmoothVersion1() => Build(SmoothKeyFrames, "hermite", version: 1);

    private static byte[] Build(int[] frames, string interpolation, int version)
    {
        var text = new StringBuilder();
        text.Append("{\n");
        if (version >= 2)
        {
            text.Append(CultureInfo.InvariantCulture, $"  \"version\": {version},\n");
        }

        text.Append(CultureInfo.InvariantCulture, $"  \"frame_rate\": {{ \"numerator\": {VideoSampleClip.FramesPerSecond}, \"denominator\": 1 }},\n");
        text.Append(CultureInfo.InvariantCulture, $"  \"interpolation\": \"{interpolation}\",\n");
        if (version >= 2)
        {
            text.Append(CultureInfo.InvariantCulture, $"  \"duration_seconds\": {Seconds(frames[^1] + 1)},\n");
        }

        text.Append("  \"keys\": [\n");
        for (var index = 0; index < frames.Length; index++)
        {
            var key = frames[index];
            var position = Position(key);
            var rotation = Rotation(key);
            var time = version >= 2 ? $"\"time_seconds\": {Seconds(key)}" : $"\"frame\": {key}";
            text.Append(CultureInfo.InvariantCulture,
                $"    {{ {time}, \"position\": [{F(position.X)}, {F(position.Y)}, {F(position.Z)}], \"rotation\": [{F(rotation.X)}, {F(rotation.Y)}, {F(rotation.Z)}, {F(rotation.W)}], \"field_of_view\": {F(FieldOfView)}, \"near_plane\": {F(NearPlane)}, \"far_plane\": {F(FarPlane)} }}");
            text.Append(index < frames.Length - 1 ? ",\n" : "\n");
        }

        text.Append("  ]\n}\n");
        return new UTF8Encoding(false).GetBytes(text.ToString());
    }

    // The time of a picture, as the upgrade of version 1 computes it, in its shortest round-trip form.
    private static string Seconds(int frame)
        => CameraTrackAssetUpgrader.Seconds(frame, (uint)VideoSampleClip.FramesPerSecond, 1).ToString("R", CultureInfo.InvariantCulture);

    private static string F(double value)
    {
        var text = value.ToString("F5", CultureInfo.InvariantCulture);
        return text == "-0.00000" ? "0.00000" : text;
    }
}
