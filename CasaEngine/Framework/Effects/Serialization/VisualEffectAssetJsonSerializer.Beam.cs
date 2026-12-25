using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Effects.Serialization;

/// <summary>The beam element (ADR-0416).</summary>
public static partial class VisualEffectAssetJsonSerializer
{
    private const string BeamTypeName = "beam";

    private static readonly string[] BeamKeys =
    [
        "type", "name", "start_seconds", "end_seconds", "tracks", "anchor", EndAnchorKey, "segments", "width", "width_over_length", "color_over_length",
        "jitter", "jitter_interval_seconds", "jitter_smooth", "jitter_scroll_speed", "branches", "texture", "texture_mode", "texture_tile_length", "blend",
    ];

    /// <summary>The name of a texture mode of a beam in a <c>.vfx</c> file.</summary>
    public static string GetTextureModeName(VisualEffectBeamTextureMode mode)
    {
        return mode switch
        {
            VisualEffectBeamTextureMode.Stretch => "stretch",
            VisualEffectBeamTextureMode.RepeatPerSegment => "repeat_per_segment",
            VisualEffectBeamTextureMode.Tile => "tile",
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown beam texture mode."),
        };
    }

    private static void SaveBeam(VisualEffectBeamElement beam, JObject node)
    {
        if (beam.Anchor != null)
        {
            node["anchor"] = SaveAnchor(beam.Anchor);
        }

        if (beam.EndAnchor != null)
        {
            node[EndAnchorKey] = SaveAnchor(beam.EndAnchor);
        }

        if (beam.Segments != VisualEffectBeamElement.DefaultSegments)
        {
            node["segments"] = beam.Segments;
        }

        node["width"] = beam.Width;
        if (beam.WidthOverLength != null)
        {
            node["width_over_length"] = ParticleEffectAssetJsonSerializer.SaveFloatCurve(beam.WidthOverLength);
        }

        if (beam.ColorOverLength != null)
        {
            node["color_over_length"] = ParticleEffectAssetJsonSerializer.SaveColorGradient(beam.ColorOverLength);
        }

        SaveUnlessZero(node, "jitter", beam.Jitter);
        if (beam.JitterIntervalSeconds != 0.0)
        {
            node["jitter_interval_seconds"] = beam.JitterIntervalSeconds;
        }

        if (beam.JitterSmooth)
        {
            node["jitter_smooth"] = true;
        }

        SaveUnlessZero(node, "jitter_scroll_speed", beam.JitterScrollSpeed);
        if (beam.Branches is { } branches)
        {
            node["branches"] = SaveBeamBranches(branches);
        }

        if (beam.TextureAssetId is { } texture)
        {
            node["texture"] = texture.ToString();
        }

        if (beam.TextureMode != VisualEffectBeamTextureMode.Stretch)
        {
            node["texture_mode"] = GetTextureModeName(beam.TextureMode);
        }

        if (beam.TextureTileLength is { } tileLength)
        {
            node["texture_tile_length"] = tileLength;
        }

        if (beam.Blend != RiggedMaterialBlendMode.Alpha)
        {
            node["blend"] = VisualEffectProperties.GetBlendName(beam.Blend);
        }
    }

    private static JObject SaveBeamBranches(VisualEffectBeamBranches branches)
    {
        var node = new JObject { ["count"] = branches.Count };
        if (branches.LengthMin != VisualEffectBeamBranches.DefaultLengthMin)
        {
            node["length_min"] = branches.LengthMin;
        }

        if (branches.LengthMax != VisualEffectBeamBranches.DefaultLengthMax)
        {
            node["length_max"] = branches.LengthMax;
        }

        if (branches.AngleDegrees != VisualEffectBeamBranches.DefaultAngleDegrees)
        {
            node["angle_degrees"] = branches.AngleDegrees;
        }

        if (branches.Segments != VisualEffectBeamBranches.DefaultSegments)
        {
            node["segments"] = branches.Segments;
        }

        if (branches.WidthScale != VisualEffectBeamBranches.DefaultWidthScale)
        {
            node["width_scale"] = branches.WidthScale;
        }

        return node;
    }

    private static VisualEffectBeamElement LoadBeam(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        ReadSettings(node, path, errors, "a beam element", BeamKeys);
        var beam = new VisualEffectBeamElement
        {
            Anchor = ReadAnchor(node, "anchor", path, errors),
            EndAnchor = ReadAnchor(node, EndAnchorKey, path, errors),
            Segments = ReadInteger(node, "segments", path, errors) ?? VisualEffectBeamElement.DefaultSegments,
            Width = ReadFloat(node, "width", path, errors) ?? 0f,
            WidthOverLength = ReadLengthCurve(node, "width_over_length", path, errors),
            ColorOverLength = ReadLengthGradient(node, "color_over_length", path, errors),
            Jitter = ReadFloat(node, "jitter", path, errors) ?? 0f,
            JitterIntervalSeconds = ReadNumber(node, "jitter_interval_seconds", path, errors) ?? 0.0,
            JitterSmooth = ReadBoolean(node, "jitter_smooth", path, errors) ?? false,
            JitterScrollSpeed = ReadFloat(node, "jitter_scroll_speed", path, errors) ?? 0f,
            Branches = ReadBeamBranches(node, path, errors),
            TextureAssetId = ReadGuid(node, "texture", path, errors),
            TextureTileLength = ReadFloat(node, "texture_tile_length", path, errors),
        };

        if (ReadString(node, "texture_mode", path, errors) is { } modeName)
        {
            if (TryParseName(modeName, GetTextureModeName, out VisualEffectBeamTextureMode mode))
            {
                beam.TextureMode = mode;
            }
            else
            {
                AddError(errors, Join(path, "texture_mode"), $"must be one of stretch, repeat_per_segment, tile, but is \"{modeName}\".");
            }
        }

        if (ReadString(node, "blend", path, errors) is { } blendName)
        {
            if (TryParseName(blendName, VisualEffectProperties.GetBlendName, out RiggedMaterialBlendMode blend))
            {
                beam.Blend = blend;
            }
            else
            {
                AddError(errors, Join(path, "blend"), $"must be one of alpha, additive, subtractive, but is \"{blendName}\".");
            }
        }

        return beam;
    }

    private static bool TryParseName<TValue>(string name, Func<TValue, string> getName, out TValue value)
        where TValue : struct, Enum
    {
        foreach (TValue candidate in Enum.GetValues<TValue>())
        {
            if (string.Equals(getName(candidate), name, StringComparison.Ordinal))
            {
                value = candidate;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static VisualEffectBeamBranches? ReadBeamBranches(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node["branches"] is not { } token)
        {
            return null;
        }

        string branchesPath = Join(path, "branches");
        if (ReadSettings(token, branchesPath, errors, "the branches of a beam", "count", "length_min", "length_max", "angle_degrees", "segments", "width_scale") is not { } branches)
        {
            return null;
        }

        return new VisualEffectBeamBranches
        {
            Count = ReadInteger(branches, "count", branchesPath, errors) ?? 0,
            LengthMin = ReadFloat(branches, "length_min", branchesPath, errors) ?? VisualEffectBeamBranches.DefaultLengthMin,
            LengthMax = ReadFloat(branches, "length_max", branchesPath, errors) ?? VisualEffectBeamBranches.DefaultLengthMax,
            AngleDegrees = ReadFloat(branches, "angle_degrees", branchesPath, errors) ?? VisualEffectBeamBranches.DefaultAngleDegrees,
            Segments = ReadInteger(branches, "segments", branchesPath, errors) ?? VisualEffectBeamBranches.DefaultSegments,
            WidthScale = ReadFloat(branches, "width_scale", branchesPath, errors) ?? VisualEffectBeamBranches.DefaultWidthScale,
        };
    }

    // The curve and the gradient have the keys of those of a particle effect. Every malformed key is reported here, where the reader
    // of a particle effect stops at the first one.
    private static FloatCurve? ReadLengthCurve(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] is not { } token)
        {
            return null;
        }

        string curvePath = Join(path, key);
        var curve = new FloatCurve();
        if (ReadSettings(token, curvePath, errors, "a curve", "keys") is { } curveNode)
        {
            foreach ((JObject keyNode, string keyPath, float time) in ReadLengthKeys(curveNode, "keys", curvePath, errors, "value"))
            {
                if (ReadRequiredFloat(keyNode, "value", keyPath, errors) is { } value)
                {
                    curve.AddKey(time, value);
                }
            }
        }

        return curve;
    }

    private static ColorGradient? ReadLengthGradient(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] is not { } token)
        {
            return null;
        }

        string gradientPath = Join(path, key);
        var gradient = new ColorGradient();
        if (ReadSettings(token, gradientPath, errors, "a gradient", "color_keys", "alpha_keys") is not { } gradientNode)
        {
            return gradient;
        }

        foreach ((JObject keyNode, string keyPath, float time) in ReadLengthKeys(gradientNode, "color_keys", gradientPath, errors, "color", "intensity"))
        {
            float intensity = ReadFloat(keyNode, "intensity", keyPath, errors) ?? 1f;
            if (!ColorGradientKey.IsValidIntensity(intensity))
            {
                AddError(errors, Join(keyPath, "intensity"), "must be zero or more.");
            }
            else if (ReadByteColor(keyNode, "color", keyPath, errors) is { } color)
            {
                gradient.AddColorKey(time, color, intensity);
            }
        }

        foreach ((JObject keyNode, string keyPath, float time) in ReadLengthKeys(gradientNode, "alpha_keys", gradientPath, errors, "alpha"))
        {
            if (ReadRequiredFloat(keyNode, "alpha", keyPath, errors) is not { } alpha)
            {
                continue;
            }

            if (alpha is >= 0f and <= 1f)
            {
                gradient.AddAlphaKey(time, alpha);
            }
            else
            {
                AddError(errors, Join(keyPath, "alpha"), "must be from 0 to 1.");
            }
        }

        return gradient;
    }

    // The keys of a list whose time is a place along the beam, 0 to 1; a malformed key is reported and left out.
    private static List<(JObject Node, string Path, float Time)> ReadLengthKeys(JObject node, string listKey, string path, List<VisualEffectValidationMessage> errors, params string[] keys)
    {
        var read = new List<(JObject, string, float)>();
        if (node[listKey] is not { } token)
        {
            return read;
        }

        string listPath = Join(path, listKey);
        if (token is not JArray list)
        {
            AddError(errors, listPath, $"must be an array, but is {Describe(token)}.");
            return read;
        }

        for (int index = 0; index < list.Count; index++)
        {
            string keyPath = $"{listPath}[{index}]";
            if (ReadSettings(list[index], keyPath, errors, "a key", ["time", .. keys]) is not { } keyNode
                || ReadRequiredFloat(keyNode, "time", keyPath, errors) is not { } time)
            {
                continue;
            }

            if (time is >= 0f and <= 1f)
            {
                read.Add((keyNode, keyPath, time));
            }
            else
            {
                AddError(errors, Join(keyPath, "time"), "must be from 0 to 1.");
            }
        }

        return read;
    }

    private static float? ReadRequiredFloat(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] == null)
        {
            AddError(errors, Join(path, key), "is missing.");
        }

        return ReadFloat(node, key, path, errors);
    }

    private static Color? ReadByteColor(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        string colorPath = Join(path, key);
        if (node[key] is not { } token)
        {
            AddError(errors, colorPath, "is missing.");
            return null;
        }

        if (ReadSettings(token, colorPath, errors, "a colour", "r", "g", "b", "a") is not { } color)
        {
            return null;
        }

        return ReadChannel("r") is { } red && ReadChannel("g") is { } green && ReadChannel("b") is { } blue && ReadChannel("a") is { } alpha
            ? new Color(red, green, blue, alpha)
            : null;

        byte? ReadChannel(string channel)
        {
            if (color[channel] is JValue { Value: long value } && value is >= byte.MinValue and <= byte.MaxValue)
            {
                return (byte)value;
            }

            AddError(errors, Join(colorPath, channel), "must be an integer from 0 to 255.");
            return null;
        }
    }
}
