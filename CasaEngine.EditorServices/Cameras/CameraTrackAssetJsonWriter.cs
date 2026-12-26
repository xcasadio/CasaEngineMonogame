using CasaEngine.Core.Serialization;
using System.Text;
using CasaEngine.Framework.Scene.Cameras;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Cameras;

/// <summary>
/// Writes <c>.cameratrack</c> files at the current version (ADR-0393, D26). A version 1 file is turned into the version 2 JSON
/// that the loader makes of it in memory (<see cref="CameraTrackAssetUpgrader"/>), so the written file reads back bit for bit
/// equal to that upgrade: numbers are written in their shortest round-trip form, and a tangent the file does not give stays
/// absent, computed again on load. Keys the reader does not know are kept. The editor has no track document: this is the
/// writer of the tooling, called by the remote control operation <c>camera_track.upgrade</c>.
/// </summary>
public static class CameraTrackAssetJsonWriter
{
    // The root keys written first, in this order; the others follow in the order of the file.
    private static readonly string[] RootOrder = ["version", "schema_version", "frame_rate", "interpolation", "duration_seconds", "keys"];

    /// <summary>
    /// The version 2 text of the track <paramref name="json"/>, which must be a valid track of version 1 or 2;
    /// <paramref name="upgraded"/> tells whether it was a version 1 file. A version 2 file is written again with the same
    /// content, so that a written file, rewritten, gives the same text.
    /// </summary>
    /// <exception cref="InvalidDataException">The file is not a valid track; the message is the loader's.</exception>
    public static string WriteVersion2(string json, string name, out bool upgraded)
    {
        ArgumentNullException.ThrowIfNull(json);

        // The loader checks the whole file, in either version, with its own messages: nothing invalid is written.
        var asset = CameraTrackAsset.Parse(json, name);
        upgraded = asset.UpgradedFrom != null;

        var root = JsonHelper.ParseObject(json);
        if (upgraded)
        {
            root = CameraTrackAssetUpgrader.Upgrade(root, name);
        }

        return Format(root);
    }

    /// <summary>
    /// The text of a track: one root key per line, the keys of the track one per line, every value on one line.
    /// </summary>
    internal static string Format(JObject root)
    {
        ArgumentNullException.ThrowIfNull(root);

        var ordered = new List<JProperty>();
        foreach (string key in RootOrder)
        {
            if (root.Property(key, StringComparison.Ordinal) is { } property)
            {
                ordered.Add(property);
            }
        }

        foreach (var property in root.Properties())
        {
            if (Array.IndexOf(RootOrder, property.Name) < 0)
            {
                ordered.Add(property);
            }
        }

        var text = new StringBuilder();
        text.Append("{\n");
        for (int index = 0; index < ordered.Count; index++)
        {
            var property = ordered[index];
            text.Append("  ").Append(JsonConvert.ToString(property.Name)).Append(": ");
            if (property.Name == "keys" && property.Value is JArray keys)
            {
                AppendKeys(text, keys);
            }
            else
            {
                text.Append(property.Value.ToString(Formatting.None));
            }

            text.Append(index < ordered.Count - 1 ? ",\n" : "\n");
        }

        text.Append("}\n");
        return text.ToString();
    }

    // Each key on its line, its time first.
    private static void AppendKeys(StringBuilder text, JArray keys)
    {
        if (keys.Count == 0)
        {
            text.Append("[]");
            return;
        }

        text.Append("[\n");
        for (int index = 0; index < keys.Count; index++)
        {
            text.Append("    ");
            if (keys[index] is JObject key && key.Property("time_seconds", StringComparison.Ordinal) is { } time)
            {
                var ordered = new JObject(time.DeepClone());
                foreach (var property in key.Properties())
                {
                    if (!ReferenceEquals(property, time))
                    {
                        ordered.Add(property.DeepClone());
                    }
                }

                text.Append(ordered.ToString(Formatting.None));
            }
            else
            {
                text.Append(keys[index].ToString(Formatting.None));
            }

            text.Append(index < keys.Count - 1 ? ",\n" : "\n");
        }

        text.Append("  ]");
    }
}
