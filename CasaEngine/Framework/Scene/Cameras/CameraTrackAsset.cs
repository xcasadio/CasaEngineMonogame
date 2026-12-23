using System.Globalization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Cameras;

/// <summary>How a <see cref="CameraTrackAsset"/> produces a pose for a frame that is not a key frame.</summary>
public enum CameraTrackInterpolation
{
    /// <summary>The pose of the last key whose frame is at or before the frame.</summary>
    Step,

    /// <summary>Position, field of view and depth range blend linearly between the two keys, the rotation along the shortest arc.</summary>
    Linear,

    /// <summary>
    /// Cubic Hermite curves between the keys (ADR-0347): position, field of view and depth range follow the tangents of the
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

/// <summary>The pose of a <see cref="CameraTrackAsset"/> at a frame.</summary>
public readonly struct CameraTrackKey
{
    public CameraTrackKey(int frame, CameraTrackPose pose)
    {
        Frame = frame;
        Pose = pose;
    }

    /// <summary>Zero-based frame index, the base of <c>MdecVideoPlayer.CurrentFrameIndex</c>.</summary>
    public int Frame { get; }

    public CameraTrackPose Pose { get; }
}

/// <summary>
/// A <c>.cameratrack</c> asset (ADR-0266): one camera pose per key frame of a video, sampled by frame index.
/// <para/>
/// JSON: <c>frame_rate</c> {<c>numerator</c>, <c>denominator</c>}, <c>interpolation</c> (<c>step</c>, the default, or
/// <c>linear</c>), and <c>keys</c>, each with <c>frame</c> (integer from 0, strictly increasing), <c>position</c> [x, y, z],
/// <c>rotation</c> [x, y, z, w] (not zero, normalised on load) and <c>field_of_view</c> (vertical, radians, in the bounds of
/// <c>PerspectiveCameraComponent.FieldOfView</c>). A key may also give <c>near_plane</c> and <c>far_plane</c>: then every key
/// must. Before the first key the track has no pose; after the last it keeps the last. Every invalid field is reported by an
/// <see cref="InvalidDataException"/> that names the asset, the key index when there is one, and the field.
/// <para/>
/// With <c>interpolation</c> <c>hermite</c> (ADR-0347), each key may also give tangents, in units per frame:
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

    private readonly CameraTrackKey[] _keys;
    private readonly HermiteKey[] _hermite;

    private CameraTrackAsset(
        string name, uint rateNumerator, uint rateDenominator, CameraTrackInterpolation interpolation,
        bool hasDepthRange, CameraTrackKey[] keys, HermiteKey[] hermite)
    {
        Name = name;
        FrameRateNumerator = rateNumerator;
        FrameRateDenominator = rateDenominator;
        Interpolation = interpolation;
        HasDepthRange = hasDepthRange;
        _keys = keys;
        _hermite = hermite;
    }

    // The tangents of a key of a Hermite track, per frame, and the control quaternions of its rotation: In arrives at the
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

    /// <summary>Frames per second, numerator.</summary>
    public uint FrameRateNumerator { get; }

    /// <summary>Frames per second, denominator.</summary>
    public uint FrameRateDenominator { get; }

    public CameraTrackInterpolation Interpolation { get; }

    /// <summary>True when every key gives a near and a far plane.</summary>
    public bool HasDepthRange { get; }

    /// <summary>Number of keys, at least 1.</summary>
    public int KeyCount => _keys.Length;

    /// <summary>Frame of the last key.</summary>
    public int LastFrame => _keys[^1].Frame;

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
            root = JObject.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Camera track '{name}': invalid JSON. {exception.Message}", exception);
        }

        var rate = root["frame_rate"] as JObject
            ?? throw Invalid(name, null, "frame_rate", "missing");
        var rateNumerator = ReadPositiveUInt(rate["numerator"], name, "frame_rate.numerator");
        var rateDenominator = ReadPositiveUInt(rate["denominator"], name, "frame_rate.denominator");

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

            if (i > 0 && keys[i].Frame <= keys[i - 1].Frame)
            {
                throw Invalid(name, i, "frame", $"{keys[i].Frame} is not greater than the previous key's frame {keys[i - 1].Frame}");
            }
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

        return new CameraTrackAsset(name, rateNumerator, rateDenominator, interpolation, hasDepthRange, keys, hermite);
    }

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
            keys[i] = new CameraTrackKey(keys[i].Frame,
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

    // The Catmull-Rom tangent of a key, per frame, spaced by the frames of the keys: the slope from the key before to the key
    // after; at an end, the slope to its neighbour; 0 for a single key.
    private static Vector3 CatmullRom(CameraTrackKey[] keys, int index, Func<CameraTrackPose, Vector3> value)
    {
        if (keys.Length == 1)
        {
            return Vector3.Zero;
        }

        var before = Math.Max(index - 1, 0);
        var after = Math.Min(index + 1, keys.Length - 1);
        return (value(keys[after].Pose) - value(keys[before].Pose)) / (keys[after].Frame - keys[before].Frame);
    }

    private static float CatmullRom(CameraTrackKey[] keys, int index, Func<CameraTrackPose, float> value)
    {
        if (keys.Length == 1)
        {
            return 0f;
        }

        var before = Math.Max(index - 1, 0);
        var after = Math.Min(index + 1, keys.Length - 1);
        return (value(keys[after].Pose) - value(keys[before].Pose)) / (keys[after].Frame - keys[before].Frame);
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
    /// Gives the pose at <paramref name="frame"/>. False, with a default pose, before the first key. Allocates nothing.
    /// </summary>
    public bool TrySample(int frame, out CameraTrackPose pose)
    {
        if (frame < _keys[0].Frame)
        {
            pose = default;
            return false;
        }

        var low = FindKeyAtOrBefore(frame);
        var key = _keys[low];
        if (Interpolation == CameraTrackInterpolation.Step || low == _keys.Length - 1 || key.Frame == frame)
        {
            pose = key.Pose;
            return true;
        }

        var next = _keys[low + 1];
        pose = Blend(low, (frame - key.Frame) / (float)(next.Frame - key.Frame));
        return true;
    }

    /// <summary>
    /// Gives the pose at a fractional <paramref name="frame"/>, a time between two pictures (ADR-0349 D7): a
    /// <see cref="CameraTrackInterpolation.Step"/> track gives the last key at or before it, as
    /// <see cref="TrySample(int, out CameraTrackPose)"/> does for its whole part; a linear track blends the two keys around it
    /// at the exact fraction. On a whole frame it gives what <see cref="TrySample(int, out CameraTrackPose)"/> gives. False,
    /// with a default pose, before the first key or for NaN. Allocates nothing.
    /// </summary>
    public bool TrySample(double frame, out CameraTrackPose pose)
    {
        if (!(frame >= _keys[0].Frame))
        {
            pose = default;
            return false;
        }

        if (frame == Math.Floor(frame) && frame <= int.MaxValue)
        {
            return TrySample((int)frame, out pose);
        }

        var low = FindKeyAtOrBefore(frame);
        var key = _keys[low];
        if (Interpolation == CameraTrackInterpolation.Step || low == _keys.Length - 1)
        {
            pose = key.Pose;
            return true;
        }

        var next = _keys[low + 1];
        pose = Blend(low, (float)((frame - key.Frame) / (next.Frame - key.Frame)));
        return true;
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

        var span = _keys[low + 1].Frame - _keys[low].Frame;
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

    // Index of the last key whose frame is at or before the frame; the frame is at or after the first key.
    private int FindKeyAtOrBefore(double frame)
    {
        var low = 0;
        var high = _keys.Length - 1;
        while (low < high)
        {
            var middle = (low + high + 1) >> 1;
            if (_keys[middle].Frame <= frame)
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
        var frameToken = element["frame"];
        if (frameToken == null || frameToken.Type != JTokenType.Integer)
        {
            throw Invalid(name, index, "frame", "missing or not an integer");
        }

        var frame = frameToken.Value<long>();
        if (frame < 0 || frame > int.MaxValue)
        {
            throw Invalid(name, index, "frame", $"{frame} is out of range");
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
            (int)frame,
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

    private static uint ReadPositiveUInt(JToken token, string name, string field)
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

    private static InvalidDataException Invalid(string name, int? index, string field, string detail)
        => new(index.HasValue
            ? $"Camera track '{name}': key {index.Value}: invalid {field}: {detail}."
            : $"Camera track '{name}': invalid {field}: {detail}.");
}
