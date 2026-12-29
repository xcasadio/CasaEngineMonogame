using CasaEngine.Core.Serialization;
using System.Globalization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Cameras;

/// <summary>How a <see cref="CameraTrackAsset"/> produces a pose for a time that is not the time of a key.</summary>
public enum CameraTrackInterpolation
{
    /// <summary>The pose of the last key whose time is at or before the time.</summary>
    Step,

    /// <summary>Position, field of view and depth range blend linearly between the two keys, the rotation along the shortest arc.</summary>
    Linear,

    /// <summary>
    /// Cubic Hermite curves between the keys (ADR-0348): position, field of view and depth range follow the tangents of the
    /// keys, given or computed (Catmull-Rom); the rotation follows a spherical cubic (SQUAD) through control quaternions,
    /// given or computed.
    /// </summary>
    Hermite,
}

/// <summary>A camera pose: where the camera is, where it looks, how wide it sees and, when the track gives it, its depth range.</summary>
public readonly struct CameraTrackPose
{
    public CameraTrackPose(Vector3 position, Quaternion rotation, float fieldOfView, bool hasDepthRange, float nearPlane, float farPlane)
    {
        Position = position;
        Rotation = rotation;
        FieldOfView = fieldOfView;
        HasDepthRange = hasDepthRange;
        NearPlane = nearPlane;
        FarPlane = farPlane;
    }

    public Vector3 Position { get; }

    /// <summary>Unit quaternion. The camera looks down its local -Z axis with +Y up.</summary>
    public Quaternion Rotation { get; }

    /// <summary>Vertical field of view, in radians.</summary>
    public float FieldOfView { get; }

    /// <summary>True when <see cref="NearPlane"/> and <see cref="FarPlane"/> are set.</summary>
    public bool HasDepthRange { get; }

    public float NearPlane { get; }

    public float FarPlane { get; }
}

/// <summary>The pose of a <see cref="CameraTrackAsset"/> at a time.</summary>
public readonly struct CameraTrackKey
{
    public CameraTrackKey(double timeSeconds, CameraTrackPose pose)
    {
        TimeSeconds = timeSeconds;
        Pose = pose;
    }

    /// <summary>Time of the key from the start of the track, in seconds (ADR-0393).</summary>
    public double TimeSeconds { get; }

    public CameraTrackPose Pose { get; }
}

/// <summary>A frame rate as a fraction, <see cref="Numerator"/> / <see cref="Denominator"/> frames per second.</summary>
public readonly struct CameraTrackFrameRate
{
    public CameraTrackFrameRate(uint numerator, uint denominator)
    {
        Numerator = numerator;
        Denominator = denominator;
    }

    public uint Numerator { get; }

    public uint Denominator { get; }
}

/// <summary>
/// A <c>.cameratrack</c> asset (ADR-0266, keys in seconds since ADR-0393): camera poses at times of a shot, sampled at a time.
/// <para/>
/// JSON, version 2: <c>version</c> 2, <c>duration_seconds</c> (required, a finite number not below the time of the last key:
/// the end of the track), <c>frame_rate</c> {<c>numerator</c>, <c>denominator</c>} (optional, for display and snapping only,
/// never read for time), <c>interpolation</c> (<c>step</c>, the default, <c>linear</c> or <c>hermite</c>), and <c>keys</c>,
/// each with <c>time_seconds</c> (a finite number from 0, strictly increasing), <c>position</c> [x, y, z], <c>rotation</c>
/// [x, y, z, w] (not zero, normalised on load) and <c>field_of_view</c> (vertical, radians, in the bounds of
/// <c>PerspectiveCameraComponent.FieldOfView</c>). A key may also give <c>near_plane</c> and <c>far_plane</c>: then every key
/// must. A key <c>frame</c> is an error in version 2. Before the first key the track has no pose; after the last it keeps the
/// last. Every invalid field is reported by an <see cref="InvalidDataException"/> that names the asset, the key index when
/// there is one, and the field.
/// <para/>
/// A file without <c>version</c> (or <c>schema_version</c>) is a version 1 file, keyed by integer <c>frame</c> at a required
/// <c>frame_rate</c>: it is upgraded to version 2 on load (<see cref="UpgradedFrom"/>), and an invalid version 1 file is refused
/// with the message it had before (ADR-0393).
/// <para/>
/// With <c>interpolation</c> <c>hermite</c> (ADR-0348), each key may also give tangents, in units per second:
/// <c>position_in_tangent</c> and <c>position_out_tangent</c> [x, y, z], <c>field_of_view_in_tangent</c> and
/// <c>field_of_view_out_tangent</c>, and with a depth range <c>near_plane_in_tangent</c>, <c>near_plane_out_tangent</c>,
/// <c>far_plane_in_tangent</c> and <c>far_plane_out_tangent</c>; and the control quaternions of its rotation,
/// <c>rotation_in_tangent</c> and <c>rotation_out_tangent</c> [x, y, z, w]. Each is optional: a missing one is computed
/// (Catmull-Rom for the values, the SQUAD control point for the rotation). They are refused on another interpolation.
/// </summary>
public sealed class CameraTrackAsset
{
    /// <summary>Smallest vertical field of view a key may have, as in <c>PerspectiveCameraComponent.FieldOfView</c>.</summary>
    public const float MinFieldOfView = 0.1f;

    /// <summary>Largest vertical field of view a key may have, as in <c>PerspectiveCameraComponent.FieldOfView</c>.</summary>
    public const float MaxFieldOfView = MathHelper.Pi - 0.1f;

    private static readonly string[] TangentFields =
    {
        "position_in_tangent", "position_out_tangent", "field_of_view_in_tangent", "field_of_view_out_tangent",
        "near_plane_in_tangent", "near_plane_out_tangent", "far_plane_in_tangent", "far_plane_out_tangent",
        "rotation_in_tangent", "rotation_out_tangent",
    };

    /// <summary>The version of the <c>.cameratrack</c> format this reader reads and the tooling writes.</summary>
    public const int CurrentVersion = 2;

    /// <summary>
    /// A key is shown from this much before its time, on a track played on its own time or on the clock of a video (ADR-0393).
    /// </summary>
    internal const double TimeToleranceSeconds = 1e-6;

    /// <summary>A key is shown from this many steps before its step, on a game-driven director (ADR-0393).</summary>
    internal const double StepTolerance = 1e-6;

    private readonly CameraTrackKey[] _keys;
    private readonly HermiteKey[] _hermite;

    private CameraTrackAsset(
        string name, int? upgradedFrom, CameraTrackFrameRate? displayFrameRate, CameraTrackInterpolation interpolation,
        bool hasDepthRange, CameraTrackKey[] keys, HermiteKey[] hermite, double durationSeconds)
    {
        Name = name;
        UpgradedFrom = upgradedFrom;
        DisplayFrameRate = displayFrameRate;
        Interpolation = interpolation;
        HasDepthRange = hasDepthRange;
        _keys = keys;
        _hermite = hermite;
        DurationSeconds = durationSeconds;
    }

    // The tangents of a key of a Hermite track, per second, and the control quaternions of its rotation: In arrives at the
    // key, Out leaves it.
    private readonly struct HermiteKey
    {
        public HermiteKey(Vector3 positionIn, Vector3 positionOut, float fieldOfViewIn, float fieldOfViewOut, float nearIn, float nearOut,
            float farIn, float farOut, Quaternion rotationIn, Quaternion rotationOut)
        {
            PositionIn = positionIn;
            PositionOut = positionOut;
            FieldOfViewIn = fieldOfViewIn;
            FieldOfViewOut = fieldOfViewOut;
            NearIn = nearIn;
            NearOut = nearOut;
            FarIn = farIn;
            FarOut = farOut;
            RotationIn = rotationIn;
            RotationOut = rotationOut;
        }

        public Vector3 PositionIn { get; }
        public Vector3 PositionOut { get; }
        public float FieldOfViewIn { get; }
        public float FieldOfViewOut { get; }
        public float NearIn { get; }
        public float NearOut { get; }
        public float FarIn { get; }
        public float FarOut { get; }
        public Quaternion RotationIn { get; }
        public Quaternion RotationOut { get; }
    }

    /// <summary>Name of the asset, as given to <see cref="Parse"/>: its file path when loaded from a file.</summary>
    public string Name { get; }

    /// <summary>The version the file was upgraded from on load (1), or null for a version 2 file.</summary>
    public int? UpgradedFrom { get; }

    /// <summary>The rate the track is shown and snapped at, if the file gives one; never read for time.</summary>
    public CameraTrackFrameRate? DisplayFrameRate { get; }

    /// <summary>The end of the track, in seconds, not before the time of its last key.</summary>
    public double DurationSeconds { get; }

    public CameraTrackInterpolation Interpolation { get; }

    /// <summary>True when every key gives a near and a far plane.</summary>
    public bool HasDepthRange { get; }

    /// <summary>Number of keys, at least 1.</summary>
    public int KeyCount => _keys.Length;

    public CameraTrackKey GetKey(int index) => _keys[index];

    /// <summary>Reads the track file <paramref name="fileName"/>.</summary>
    public static CameraTrackAsset Load(string fileName)
        => Parse(File.ReadAllText(fileName), fileName);

    /// <summary>Reads a track from its JSON text. <paramref name="name"/> names the asset in errors.</summary>
    public static CameraTrackAsset Parse(string json, string name)
    {
        JObject root;
        try
        {
            root = JsonHelper.ParseObject(json);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Camera track '{name}': invalid JSON. {exception.Message}", exception);
        }

        int? upgradedFrom = null;
        var version = ReadVersion(root, name);
        if (version == 1)
        {
            root = CameraTrackAssetUpgrader.Upgrade(root, name);
            upgradedFrom = 1;
        }

        CameraTrackFrameRate? displayFrameRate = null;
        if (root["frame_rate"] != null)
        {
            var rate = root["frame_rate"] as JObject
                ?? throw Invalid(name, null, "frame_rate", "not an object");
            displayFrameRate = new CameraTrackFrameRate(
                ReadPositiveUInt(rate["numerator"], name, "frame_rate.numerator"),
                ReadPositiveUInt(rate["denominator"], name, "frame_rate.denominator"));
        }

        var interpolation = CameraTrackInterpolation.Step;
        var interpolationToken = root["interpolation"];
        if (interpolationToken != null)
        {
            var text = interpolationToken.Type == JTokenType.String ? interpolationToken.Value<string>() : null;
            interpolation = text switch
            {
                "step" => CameraTrackInterpolation.Step,
                "linear" => CameraTrackInterpolation.Linear,
                "hermite" => CameraTrackInterpolation.Hermite,
                _ => throw Invalid(name, null, "interpolation", $"{interpolationToken} is not \"step\", \"linear\" or \"hermite\""),
            };
        }

        if (root["keys"] is not JArray keyArray || keyArray.Count == 0)
        {
            throw Invalid(name, null, "keys", "missing or empty");
        }

        var keys = new CameraTrackKey[keyArray.Count];
        var hasDepthRange = false;
        for (var i = 0; i < keys.Length; i++)
        {
            var element = keyArray[i] as JObject
                ?? throw Invalid(name, i, "key", "is not an object");
            keys[i] = ReadKey(element, name, i);

            if (i == 0)
            {
                hasDepthRange = keys[i].Pose.HasDepthRange;
            }
            else if (keys[i].Pose.HasDepthRange != hasDepthRange)
            {
                throw Invalid(name, i, "near_plane/far_plane", "must be given by every key or by none");
            }

            if (i > 0 && keys[i].TimeSeconds <= keys[i - 1].TimeSeconds)
            {
                throw Invalid(name, i, "time_seconds",
                    $"{Format(keys[i].TimeSeconds)} is not greater than the previous key's time {Format(keys[i - 1].TimeSeconds)}");
            }
        }

        var durationToken = root["duration_seconds"];
        if (durationToken == null || (durationToken.Type != JTokenType.Float && durationToken.Type != JTokenType.Integer))
        {
            throw Invalid(name, null, "duration_seconds", "missing or not a number");
        }

        var durationSeconds = durationToken.Value<double>();
        if (!double.IsFinite(durationSeconds) || durationSeconds < keys[^1].TimeSeconds)
        {
            throw Invalid(name, null, "duration_seconds",
                $"{Format(durationSeconds)} must be a finite number not below the time of the last key, {Format(keys[^1].TimeSeconds)}");
        }

        HermiteKey[] hermite = null;
        if (interpolation == CameraTrackInterpolation.Hermite)
        {
            hermite = ReadHermite(keyArray, keys, hasDepthRange, name);
        }
        else
        {
            for (var i = 0; i < keys.Length; i++)
            {
                foreach (var field in TangentFields)
                {
                    if (keyArray[i][field] != null)
                    {
                        throw Invalid(name, i, field, "is only read with \"interpolation\": \"hermite\"");
                    }
                }
            }
        }

        return new CameraTrackAsset(name, upgradedFrom, displayFrameRate, interpolation, hasDepthRange, keys, hermite, durationSeconds);
    }

    /// <summary>
    /// The version a track file declares: <c>version</c>, else <c>schema_version</c>, else 1, the version of the files written
    /// before the key existed (ADR-0393). A version that is not 1 or 2 is refused.
    /// </summary>
    internal static int ReadVersion(JObject root, string name)
    {
        var field = root["version"] != null ? "version" : "schema_version";
        var token = root[field];
        if (token == null)
        {
            return 1;
        }

        if (token.Type != JTokenType.Integer || token.Value<long>() is not (1 or CurrentVersion))
        {
            throw Invalid(name, null, field, $"{token.ToString(Formatting.None)} is not 1 or {CurrentVersion}");
        }

        return token.Value<int>();
    }

    private static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    // Reads the tangents a Hermite track gives and computes the others. The rotations of the keys are put on the hemisphere
    // of the key before them, so that the track turns the short way and never changes sign between two samples.
    private static HermiteKey[] ReadHermite(JArray keyArray, CameraTrackKey[] keys, bool hasDepthRange, string name)
    {
        var count = keys.Length;
        var rotations = new Quaternion[count];
        for (var i = 0; i < count; i++)
        {
            var rotation = keys[i].Pose.Rotation;
            if (i > 0 && Quaternion.Dot(rotations[i - 1], rotation) < 0f)
            {
                rotation = -rotation;
            }

            rotations[i] = rotation;
            var pose = keys[i].Pose;
            keys[i] = new CameraTrackKey(keys[i].TimeSeconds,
                new CameraTrackPose(pose.Position, rotation, pose.FieldOfView, pose.HasDepthRange, pose.NearPlane, pose.FarPlane));
        }

        var hermite = new HermiteKey[count];
        for (var i = 0; i < count; i++)
        {
            var element = (JObject)keyArray[i];
            if (!hasDepthRange)
            {
                foreach (var field in new[] { "near_plane_in_tangent", "near_plane_out_tangent", "far_plane_in_tangent", "far_plane_out_tangent" })
                {
                    if (element[field] != null)
                    {
                        throw Invalid(name, i, field, "needs near_plane and far_plane on the keys");
                    }
                }
            }

            var position = CatmullRom(keys, i, static pose => pose.Position);
            var fieldOfView = CatmullRom(keys, i, static pose => pose.FieldOfView);
            var near = hasDepthRange ? CatmullRom(keys, i, static pose => pose.NearPlane) : 0f;
            var far = hasDepthRange ? CatmullRom(keys, i, static pose => pose.FarPlane) : 0f;
            var control = SquadControl(rotations, i);
            hermite[i] = new HermiteKey(
                ReadTangent(element, "position_in_tangent", position, name, i),
                ReadTangent(element, "position_out_tangent", position, name, i),
                ReadTangent(element, "field_of_view_in_tangent", fieldOfView, name, i),
                ReadTangent(element, "field_of_view_out_tangent", fieldOfView, name, i),
                ReadTangent(element, "near_plane_in_tangent", near, name, i),
                ReadTangent(element, "near_plane_out_tangent", near, name, i),
                ReadTangent(element, "far_plane_in_tangent", far, name, i),
                ReadTangent(element, "far_plane_out_tangent", far, name, i),
                ReadControl(element, "rotation_in_tangent", control, rotations[i], name, i),
                ReadControl(element, "rotation_out_tangent", control, rotations[i], name, i));
        }

        return hermite;
    }

    // The Catmull-Rom tangent of a key, per second, spaced by the times of the keys: the slope from the key before to the key
    // after; at an end, the slope to its neighbour; 0 for a single key.
    private static Vector3 CatmullRom(CameraTrackKey[] keys, int index, Func<CameraTrackPose, Vector3> value)
    {
        if (keys.Length == 1)
        {
            return Vector3.Zero;
        }

        var before = Math.Max(index - 1, 0);
        var after = Math.Min(index + 1, keys.Length - 1);
        return (value(keys[after].Pose) - value(keys[before].Pose)) / (float)(keys[after].TimeSeconds - keys[before].TimeSeconds);
    }

    private static float CatmullRom(CameraTrackKey[] keys, int index, Func<CameraTrackPose, float> value)
    {
        if (keys.Length == 1)
        {
            return 0f;
        }

        var before = Math.Max(index - 1, 0);
        var after = Math.Min(index + 1, keys.Length - 1);
        return (value(keys[after].Pose) - value(keys[before].Pose)) / (float)(keys[after].TimeSeconds - keys[before].TimeSeconds);
    }

    // The SQUAD control quaternion of a key: q exp(-(log(q⁻¹ q_next) + log(q⁻¹ q_previous)) / 4); the key itself at an end.
    private static Quaternion SquadControl(Quaternion[] rotations, int index)
    {
        if (index == 0 || index == rotations.Length - 1)
        {
            return rotations[index];
        }

        var inverse = Quaternion.Inverse(rotations[index]);
        var toNext = Log(inverse * rotations[index + 1]);
        var toPrevious = Log(inverse * rotations[index - 1]);
        var control = rotations[index] * Exp(-(toNext + toPrevious) / 4f);
        control.Normalize();
        return control;
    }

    // Logarithm of a unit quaternion, as a pure quaternion (w = 0).
    private static Vector3 Log(Quaternion rotation)
    {
        var axis = new Vector3(rotation.X, rotation.Y, rotation.Z);
        var sine = axis.Length();
        if (sine < 1e-7f)
        {
            return Vector3.Zero;
        }

        return axis * (MathF.Atan2(sine, rotation.W) / sine);
    }

    private static Quaternion Exp(Vector3 vector)
    {
        var angle = vector.Length();
        if (angle < 1e-7f)
        {
            return Quaternion.Identity;
        }

        var axis = vector * (MathF.Sin(angle) / angle);
        return new Quaternion(axis.X, axis.Y, axis.Z, MathF.Cos(angle));
    }

    private static Vector3 ReadTangent(JObject element, string field, Vector3 computed, string name, int index)
    {
        if (element[field] == null)
        {
            return computed;
        }

        var values = ReadVector(element[field], 3, name, index, field);
        return new Vector3(values[0], values[1], values[2]);
    }

    private static float ReadTangent(JObject element, string field, float computed, string name, int index)
    {
        var token = element[field];
        if (token == null)
        {
            return computed;
        }

        if (!TryReadFinite(token, out var value))
        {
            throw Invalid(name, index, field, "not a finite number");
        }

        return value;
    }

    // A given control quaternion is normalised and put on the hemisphere of its key.
    private static Quaternion ReadControl(JObject element, string field, Quaternion computed, Quaternion key, string name, int index)
    {
        if (element[field] == null)
        {
            return computed;
        }

        var values = ReadVector(element[field], 4, name, index, field);
        var control = new Quaternion(values[0], values[1], values[2], values[3]);
        var lengthSquared = control.LengthSquared();
        if (!(lengthSquared > 1e-12f) || !float.IsFinite(lengthSquared))
        {
            throw Invalid(name, index, field, "must be a non-zero quaternion");
        }

        control.Normalize();
        control = Quaternion.Dot(control, key) < 0f ? -control : control;

        // Within a quarter turn of rotation of its key, as every computed control is: farther, the curve of the keys and the
        // curve of the controls of SQUAD can come to opposite rotations, where their blend has no direction and the camera
        // would turn half a turn at once.
        if (Quaternion.Dot(control, key) < MaxControlDot)
        {
            throw Invalid(name, index, field, "must be within 90 degrees of rotation of the rotation of its key");
        }

        return control;
    }

    // Cosine of 45 degrees between two unit quaternions: 90 degrees between the rotations they stand for.
    private const float MaxControlDot = 0.70710677f;

    /// <summary>
    /// Gives the pose at <paramref name="seconds"/> from the start of the track (ADR-0393): the last key whose time is at or
    /// before it, within <see cref="TimeToleranceSeconds"/>; a step track gives that key, a linear or Hermite track blends it
    /// with the next one at the exact fraction of the time between them. After the last key, the last key. False, with a
    /// default pose, before the first key or for NaN. Allocates nothing.
    /// </summary>
    public bool TrySampleAt(double seconds, out CameraTrackPose pose)
    {
        if (!(seconds + TimeToleranceSeconds >= _keys[0].TimeSeconds))
        {
            pose = default;
            return false;
        }

        pose = PoseFrom(FindKeyAtOrBefore(seconds + TimeToleranceSeconds), seconds);
        return true;
    }

    /// <summary>
    /// The pose at the step <paramref name="step"/> of a director at <paramref name="stepsPerSecond"/> steps per second
    /// (ADR-0393): the last key whose time t satisfies t × steps per second ≤ step + <see cref="StepTolerance"/>, blended on
    /// a linear or Hermite track at the time step / steps per second. A fractional step is a time between two steps. False,
    /// with a default pose, before the first key or for NaN. Allocates nothing.
    /// </summary>
    internal bool TrySampleAtStep(double step, int stepsPerSecond, out CameraTrackPose pose)
    {
        if (!(step + StepTolerance >= _keys[0].TimeSeconds * stepsPerSecond))
        {
            pose = default;
            return false;
        }

        var low = 0;
        var high = _keys.Length - 1;
        while (low < high)
        {
            var middle = (low + high + 1) >> 1;
            if (_keys[middle].TimeSeconds * stepsPerSecond <= step + StepTolerance)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        pose = PoseFrom(low, step / stepsPerSecond);
        return true;
    }

    /// <summary>
    /// The index of the key <see cref="TrySampleAt"/> starts from at <paramref name="seconds"/>, or -1 before the first key.
    /// </summary>
    internal int KeyIndexAt(double seconds)
        => seconds + TimeToleranceSeconds >= _keys[0].TimeSeconds ? FindKeyAtOrBefore(seconds + TimeToleranceSeconds) : -1;

    // The pose from key low at the time: the key itself on a step track, after the last key or at or before its time; else
    // the blend toward the next key.
    private CameraTrackPose PoseFrom(int low, double seconds)
    {
        var key = _keys[low];
        if (Interpolation == CameraTrackInterpolation.Step || low == _keys.Length - 1 || !(seconds > key.TimeSeconds))
        {
            return key.Pose;
        }

        var next = _keys[low + 1];
        return Blend(low, (float)Math.Min((seconds - key.TimeSeconds) / (next.TimeSeconds - key.TimeSeconds), 1d));
    }

    // The pose between key low and the next one, at amount in [0, 1].
    private CameraTrackPose Blend(int low, float amount)
    {
        var from = _keys[low].Pose;
        var to = _keys[low + 1].Pose;
        var linearNear = MathHelper.Lerp(from.NearPlane, to.NearPlane, amount);
        var linearFar = MathHelper.Lerp(from.FarPlane, to.FarPlane, amount);
        if (Interpolation != CameraTrackInterpolation.Hermite)
        {
            return new CameraTrackPose(
                Vector3.Lerp(from.Position, to.Position, amount),
                Quaternion.Slerp(from.Rotation, to.Rotation, amount),
                MathHelper.Lerp(from.FieldOfView, to.FieldOfView, amount),
                from.HasDepthRange,
                linearNear,
                linearFar);
        }

        var span = (float)(_keys[low + 1].TimeSeconds - _keys[low].TimeSeconds);
        var out0 = _hermite[low];
        var in1 = _hermite[low + 1];
        var t = amount;
        var t2 = t * t;
        var t3 = t2 * t;
        var h00 = 2f * t3 - 3f * t2 + 1f;
        var h10 = t3 - 2f * t2 + t;
        var h01 = -2f * t3 + 3f * t2;
        var h11 = t3 - t2;

        // A value the tangents make infinite or not a number (huge finite tangents) blends linearly instead.
        var position = h00 * from.Position + h10 * span * out0.PositionOut + h01 * to.Position + h11 * span * in1.PositionIn;
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
        {
            position = Vector3.Lerp(from.Position, to.Position, amount);
        }

        var fieldOfView = h00 * from.FieldOfView + h10 * span * out0.FieldOfViewOut + h01 * to.FieldOfView + h11 * span * in1.FieldOfViewIn;
        if (!float.IsFinite(fieldOfView))
        {
            fieldOfView = MathHelper.Lerp(from.FieldOfView, to.FieldOfView, amount);
        }

        fieldOfView = MathHelper.Clamp(fieldOfView, MinFieldOfView, MaxFieldOfView);

        // The depth range stays between the planes of its two keys; where the two curves would cross, it blends linearly.
        var near = h00 * from.NearPlane + h10 * span * out0.NearOut + h01 * to.NearPlane + h11 * span * in1.NearIn;
        var far = h00 * from.FarPlane + h10 * span * out0.FarOut + h01 * to.FarPlane + h11 * span * in1.FarIn;
        near = MathHelper.Clamp(near, MathF.Min(from.NearPlane, to.NearPlane), MathF.Max(from.NearPlane, to.NearPlane));
        far = MathHelper.Clamp(far, MathF.Min(from.FarPlane, to.FarPlane), MathF.Max(from.FarPlane, to.FarPlane));
        if (!(far > near) || !float.IsFinite(near) || !float.IsFinite(far))
        {
            near = linearNear;
            far = linearFar;
        }

        // SQUAD: slerp(slerp(q0, q1, t), slerp(a0, b1, t), 2t(1 - t)), with slerps that never change hemisphere, so that the
        // curve stays continuous whatever the angle between the two inner curves (the keys and the controls are aligned at load).
        var rotation = SlerpNoFlip(
            SlerpNoFlip(from.Rotation, to.Rotation, t),
            SlerpNoFlip(out0.RotationOut, in1.RotationIn, t),
            2f * t * (1f - t));
        rotation.Normalize();

        return new CameraTrackPose(position, rotation, fieldOfView, from.HasDepthRange, near, far);
    }

    // Spherical interpolation along the arc from a to b as given, without taking the other hemisphere when the dot is negative.
    private static Quaternion SlerpNoFlip(Quaternion a, Quaternion b, float amount)
    {
        var dot = Math.Clamp(Quaternion.Dot(a, b), -1f, 1f);
        if (MathF.Abs(dot) > 0.9995f)
        {
            // Nearly the same rotation (b or -b): a straight blend, toward -b when b is on the other side, never through 0.
            var linear = a * (1f - amount) + (dot < 0f ? -b : b) * amount;
            linear.Normalize();
            return linear;
        }

        var angle = MathF.Acos(dot);
        var sine = MathF.Sin(angle);
        return a * (MathF.Sin((1f - amount) * angle) / sine) + b * (MathF.Sin(amount * angle) / sine);
    }

    // Index of the last key whose time is at or before the time; the time is at or after the first key.
    private int FindKeyAtOrBefore(double seconds)
    {
        var low = 0;
        var high = _keys.Length - 1;
        while (low < high)
        {
            var middle = (low + high + 1) >> 1;
            if (_keys[middle].TimeSeconds <= seconds)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }

    private static CameraTrackKey ReadKey(JObject element, string name, int index)
    {
        if (element["frame"] != null)
        {
            throw Invalid(name, index, "frame", "is a version 1 field; a version 2 key gives time_seconds");
        }

        var timeToken = element["time_seconds"];
        if (timeToken == null || (timeToken.Type != JTokenType.Float && timeToken.Type != JTokenType.Integer))
        {
            throw Invalid(name, index, "time_seconds", "missing or not a number");
        }

        var timeSeconds = timeToken.Value<double>();
        if (!double.IsFinite(timeSeconds) || timeSeconds < 0d)
        {
            throw Invalid(name, index, "time_seconds", $"{Format(timeSeconds)} must be a finite number from 0");
        }

        var position = ReadVector(element["position"], 3, name, index, "position");
        var rotation = ReadVector(element["rotation"], 4, name, index, "rotation");
        var quaternion = new Quaternion(rotation[0], rotation[1], rotation[2], rotation[3]);
        var lengthSquared = quaternion.LengthSquared();
        if (!(lengthSquared > 1e-12f) || !float.IsFinite(lengthSquared))
        {
            throw Invalid(name, index, "rotation", "must be a non-zero quaternion");
        }

        quaternion.Normalize();

        if (!TryReadFinite(element["field_of_view"], out var fieldOfView))
        {
            throw Invalid(name, index, "field_of_view", "missing or not a number");
        }

        if (fieldOfView < MinFieldOfView || fieldOfView > MaxFieldOfView)
        {
            throw Invalid(name, index, "field_of_view",
                $"{fieldOfView.ToString(CultureInfo.InvariantCulture)} is outside [{MinFieldOfView.ToString(CultureInfo.InvariantCulture)}, {MaxFieldOfView.ToString(CultureInfo.InvariantCulture)}] radians");
        }

        var nearToken = element["near_plane"];
        var farToken = element["far_plane"];
        var hasDepthRange = nearToken != null || farToken != null;
        var nearPlane = 0f;
        var farPlane = 0f;
        if (hasDepthRange)
        {
            if (!TryReadFinite(nearToken, out nearPlane) || nearPlane <= 0f)
            {
                throw Invalid(name, index, "near_plane", "must be a number greater than 0, given with far_plane");
            }

            if (!TryReadFinite(farToken, out farPlane) || farPlane <= nearPlane)
            {
                throw Invalid(name, index, "far_plane", "must be a number greater than near_plane, given with near_plane");
            }
        }

        return new CameraTrackKey(
            timeSeconds,
            new CameraTrackPose(
                new Vector3(position[0], position[1], position[2]),
                quaternion,
                fieldOfView,
                hasDepthRange,
                nearPlane,
                farPlane));
    }

    private static float[] ReadVector(JToken token, int length, string name, int index, string field)
    {
        if (token is not JArray array || array.Count != length)
        {
            throw Invalid(name, index, field, $"missing or not an array of {length} numbers");
        }

        var values = new float[length];
        for (var i = 0; i < length; i++)
        {
            if (!TryReadFinite(array[i], out values[i]))
            {
                throw Invalid(name, index, field, $"component {i} is not a finite number");
            }
        }

        return values;
    }

    private static bool TryReadFinite(JToken token, out float value)
    {
        value = 0f;
        if (token == null || (token.Type != JTokenType.Float && token.Type != JTokenType.Integer))
        {
            return false;
        }

        value = token.Value<float>();
        return float.IsFinite(value);
    }

    internal static uint ReadPositiveUInt(JToken token, string name, string field)
    {
        if (token == null || token.Type != JTokenType.Integer)
        {
            throw Invalid(name, null, field, "missing or not an integer");
        }

        var value = token.Value<long>();
        if (value < 1 || value > uint.MaxValue)
        {
            throw Invalid(name, null, field, $"{value} is out of range, it must be at least 1");
        }

        return (uint)value;
    }

    internal static InvalidDataException Invalid(string name, int? index, string field, string detail)
        => new(index.HasValue
            ? $"Camera track '{name}': key {index.Value}: invalid {field}: {detail}."
            : $"Camera track '{name}': invalid {field}: {detail}.");
}
