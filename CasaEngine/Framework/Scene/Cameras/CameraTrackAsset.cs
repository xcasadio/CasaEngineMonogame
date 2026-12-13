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
/// </summary>
public sealed class CameraTrackAsset
{
    /// <summary>Smallest vertical field of view a key may have, as in <c>PerspectiveCameraComponent.FieldOfView</c>.</summary>
    public const float MinFieldOfView = 0.1f;

    /// <summary>Largest vertical field of view a key may have, as in <c>PerspectiveCameraComponent.FieldOfView</c>.</summary>
    public const float MaxFieldOfView = MathHelper.Pi - 0.1f;

    private readonly CameraTrackKey[] _keys;

    private CameraTrackAsset(
        string name, uint rateNumerator, uint rateDenominator, CameraTrackInterpolation interpolation,
        bool hasDepthRange, CameraTrackKey[] keys)
    {
        Name = name;
        FrameRateNumerator = rateNumerator;
        FrameRateDenominator = rateDenominator;
        Interpolation = interpolation;
        HasDepthRange = hasDepthRange;
        _keys = keys;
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
                _ => throw Invalid(name, null, "interpolation", $"{interpolationToken} is not \"step\" or \"linear\""),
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

        return new CameraTrackAsset(name, rateNumerator, rateDenominator, interpolation, hasDepthRange, keys);
    }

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
        var amount = (frame - key.Frame) / (float)(next.Frame - key.Frame);
        var from = key.Pose;
        var to = next.Pose;
        pose = new CameraTrackPose(
            Vector3.Lerp(from.Position, to.Position, amount),
            Quaternion.Slerp(from.Rotation, to.Rotation, amount),
            MathHelper.Lerp(from.FieldOfView, to.FieldOfView, amount),
            from.HasDepthRange,
            MathHelper.Lerp(from.NearPlane, to.NearPlane, amount),
            MathHelper.Lerp(from.FarPlane, to.FarPlane, amount));
        return true;
    }

    /// <summary>
    /// Gives the pose at a fractional <paramref name="frame"/>, a time between two pictures (ADR-0318 D7): a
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
        var amount = (float)((frame - key.Frame) / (next.Frame - key.Frame));
        var from = key.Pose;
        var to = next.Pose;
        pose = new CameraTrackPose(
            Vector3.Lerp(from.Position, to.Position, amount),
            Quaternion.Slerp(from.Rotation, to.Rotation, amount),
            MathHelper.Lerp(from.FieldOfView, to.FieldOfView, amount),
            from.HasDepthRange,
            MathHelper.Lerp(from.NearPlane, to.NearPlane, amount),
            MathHelper.Lerp(from.FarPlane, to.FarPlane, amount));
        return true;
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
