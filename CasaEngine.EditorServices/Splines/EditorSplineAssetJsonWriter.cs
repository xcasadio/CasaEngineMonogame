using System.Globalization;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Splines;

/// <summary>
/// Writes a <c>.spline</c> file (ADR-0391). Every number is read back with the same bits, by the engine or by any JSON reader
/// that reads doubles, and the same curve always gives the same text.
/// </summary>
internal static class EditorSplineAssetJsonWriter
{
    /// <exception cref="InvalidOperationException">The asset has no name: the engine would refuse the file.</exception>
    public static void Save(SplineAsset asset, JObject node)
    {
        if (string.IsNullOrWhiteSpace(asset.Name))
        {
            throw new InvalidOperationException($"The spline asset '{asset.Id}' needs a name to be saved.");
        }

        var spline = asset.Spline;
        EditorJsonSaveHelper.SaveObjectBase(asset, node);
        node.Add("interpolation", spline.Interpolation switch
        {
            SplineInterpolation.Linear => "linear",
            SplineInterpolation.CatmullRom => "catmull_rom",
            SplineInterpolation.Bezier => "bezier",
            _ => throw new InvalidOperationException($"Unknown spline interpolation {spline.Interpolation}."),
        });
        node.Add("closed", spline.Closed);

        var points = new JArray();
        for (int i = 0; i < spline.PointCount; i++)
        {
            var point = spline.GetPoint(i);
            var pointNode = new JObject { ["position"] = Vector(point.Position) };
            AddTangent(pointNode, "tangent_in", point.TangentIn);
            AddTangent(pointNode, "tangent_out", point.TangentOut);
            points.Add(pointNode);
        }

        node.Add("points", points);
        AddUnlessEmpty(node, "channels", SaveChannels(spline));
        AddUnlessEmpty(node, "ranges", SaveRanges(spline));
        AddUnlessEmpty(node, "markers", SaveMarkers(spline));
    }

    /// <summary>
    /// The number to write for <paramref name="value"/>. Newtonsoft writes a double in its shortest form and reads a number as a
    /// double: the shortest text of the float is kept when that way gives its bits back, otherwise the exact double is written.
    /// </summary>
    internal static JValue Number(float value)
    {
        double shortest = double.Parse(value.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        bool isExact = BitConverter.SingleToInt32Bits((float)shortest) == BitConverter.SingleToInt32Bits(value);
        return new JValue(isExact ? shortest : (double)value);
    }

    private static JArray SaveChannels(Spline spline)
    {
        var channels = new JArray();
        for (int i = 0; i < spline.ChannelCount; i++)
        {
            var channel = spline.GetChannel(i);
            var values = new JArray();
            for (int point = 0; point < channel.ValueCount; point++)
            {
                values.Add(Number(channel.GetValue(point)));
            }

            channels.Add(new JObject
            {
                ["name"] = channel.Name,
                ["default"] = Number(channel.DefaultValue),
                ["interpolation"] = channel.Interpolation switch
                {
                    SplineChannelInterpolation.Step => "step",
                    SplineChannelInterpolation.Linear => "linear",
                    SplineChannelInterpolation.CatmullRom => "catmull_rom",
                    _ => throw new InvalidOperationException($"Unknown channel interpolation {channel.Interpolation}."),
                },
                ["values"] = values,
            });
        }

        return channels;
    }

    private static JArray SaveRanges(Spline spline)
    {
        var ranges = new JArray();
        for (int i = 0; i < spline.RangeCount; i++)
        {
            var range = spline.GetRange(i);
            ranges.Add(new JObject
            {
                ["name"] = range.Name,
                ["start"] = Location(range.Start),
                ["end"] = Location(range.End),
            });
        }

        return ranges;
    }

    private static JArray SaveMarkers(Spline spline)
    {
        var markers = new JArray();
        for (int i = 0; i < spline.MarkerCount; i++)
        {
            var marker = spline.GetMarker(i);
            markers.Add(new JObject
            {
                ["name"] = marker.Name,
                ["position"] = Vector(marker.Position),
                ["value"] = Number(marker.Value),
            });
        }

        return markers;
    }

    // Omitted only when every bit is zero: -0 is written.
    private static void AddTangent(JObject node, string key, Vector3 tangent)
    {
        if ((BitConverter.SingleToInt32Bits(tangent.X) | BitConverter.SingleToInt32Bits(tangent.Y) | BitConverter.SingleToInt32Bits(tangent.Z)) != 0)
        {
            node.Add(key, Vector(tangent));
        }
    }

    private static void AddUnlessEmpty(JObject node, string key, JArray list)
    {
        if (list.Count > 0)
        {
            node.Add(key, list);
        }
    }

    private static JObject Vector(Vector3 value)
        => new() { ["x"] = Number(value.X), ["y"] = Number(value.Y), ["z"] = Number(value.Z) };

    private static JObject Location(SplineLocation location)
        => new() { ["segment"] = location.Segment, ["t"] = Number(location.T) };
}
