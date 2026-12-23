using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Cameras;

/// <summary>
/// Turns a version 1 <c>.cameratrack</c>, keyed by integer frames at a required <c>frame_rate</c> n / d, into the version 2
/// JSON that <see cref="CameraTrackAsset"/> reads (ADR-0393 D21), before it is read:
/// <list type="bullet">
/// <item><c>time_seconds</c> = frame × d / n and <c>duration_seconds</c> = (last frame + 1) × d / n, computed in
/// <c>double</c> from the exact integer product, so that the last key stays shown for one whole frame as in version 1;</item>
/// <item>the value tangents a Hermite key gives (per frame) are multiplied by n / d (per second); the control quaternions of
/// the rotations do not change;</item>
/// <item><c>frame_rate</c> is kept as the display rate, and <c>version</c> (and <c>schema_version</c> if present) becomes 2.</item>
/// </list>
/// The checks that need the frames are made here with the messages a version 1 file had: the rate, and each key's
/// <c>frame</c> and its order. The other fields are left to the reader, which reports them with the same messages. A file with
/// several errors may report another of them first than before. A given tangent that a <c>float</c> holds per frame but not per
/// second is kept at the largest <c>float</c> of its sign.
/// </summary>
internal static class CameraTrackAssetUpgrader
{
    // The value tangents of a Hermite key, per frame in version 1 and per second in version 2.
    private static readonly string[] ValueTangentFields =
    {
        "position_in_tangent", "position_out_tangent", "field_of_view_in_tangent", "field_of_view_out_tangent",
        "near_plane_in_tangent", "near_plane_out_tangent", "far_plane_in_tangent", "far_plane_out_tangent",
    };

    /// <summary>A version 2 deep copy of the version 1 <paramref name="source"/>; <paramref name="name"/> names it in errors.</summary>
    /// <exception cref="InvalidDataException">The rate, or the frame of a key, is not valid in version 1.</exception>
    public static JObject Upgrade(JObject source, string name)
    {
        ArgumentNullException.ThrowIfNull(source);

        var target = (JObject)source.DeepClone();
        var rate = target["frame_rate"] as JObject
            ?? throw CameraTrackAsset.Invalid(name, null, "frame_rate", "missing");
        var numerator = CameraTrackAsset.ReadPositiveUInt(rate["numerator"], name, "frame_rate.numerator");
        var denominator = CameraTrackAsset.ReadPositiveUInt(rate["denominator"], name, "frame_rate.denominator");

        target["version"] = CameraTrackAsset.CurrentVersion;
        if (target["schema_version"] != null)
        {
            target["schema_version"] = CameraTrackAsset.CurrentVersion;
        }

        // An invalid interpolation or key list is reported by the reader, as before.
        var hermite = target["interpolation"] is JValue { Type: JTokenType.String } interpolation
            && (string)interpolation == "hermite";
        if (target["keys"] is not JArray keys || keys.Count == 0)
        {
            return target;
        }

        long previous = -1;
        for (var i = 0; i < keys.Count; i++)
        {
            if (keys[i] is not JObject key)
            {
                // Reported by the reader at this key, before any later one.
                return target;
            }

            var frameToken = key["frame"];
            if (frameToken == null || frameToken.Type != JTokenType.Integer)
            {
                throw CameraTrackAsset.Invalid(name, i, "frame", "missing or not an integer");
            }

            var frame = frameToken.Value<long>();
            if (frame < 0 || frame > int.MaxValue)
            {
                throw CameraTrackAsset.Invalid(name, i, "frame", $"{frame} is out of range");
            }

            if (i > 0 && frame <= previous)
            {
                throw CameraTrackAsset.Invalid(name, i, "frame", $"{frame} is not greater than the previous key's frame {previous}");
            }

            previous = frame;

            // A version 1 reader ignored a time_seconds key: the converted frame replaces it.
            key.Remove("time_seconds");
            key.Property("frame")!.Replace(new JProperty("time_seconds", Seconds(frame, numerator, denominator)));
            if (hermite)
            {
                foreach (var field in ValueTangentFields)
                {
                    if (key[field] is { } tangent)
                    {
                        key[field] = PerSecond(tangent, numerator, denominator);
                    }
                }
            }
        }

        target["duration_seconds"] = Seconds(previous + 1, numerator, denominator);
        return target;
    }

    /// <summary>
    /// The time of <paramref name="frame"/> at <paramref name="numerator"/> / <paramref name="denominator"/> frames per second:
    /// frame × denominator / numerator, the integer product (exact below 2^53) divided once in <c>double</c>.
    /// </summary>
    internal static double Seconds(long frame, uint numerator, uint denominator)
        => (double)(frame * (long)denominator) / numerator;

    // A tangent per frame turned into a tangent per second; what is not a number is left for the reader to report. A value
    // a float holds per frame but not per second is kept at the largest float of its sign, so that the file still loads; such
    // a tangent already made version 1 blend linearly instead on most of its span.
    private static JToken PerSecond(JToken token, uint numerator, uint denominator)
    {
        switch (token)
        {
            case JValue { Type: JTokenType.Integer or JTokenType.Float } value:
                var perSecond = value.Value<double>() * numerator / denominator;
                return new JValue(float.IsFinite(value.Value<float>()) ? Math.Clamp(perSecond, -float.MaxValue, float.MaxValue) : perSecond);
            case JArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    array[i] = PerSecond(array[i], numerator, denominator);
                }

                return array;
            default:
                return token;
        }
    }
}
