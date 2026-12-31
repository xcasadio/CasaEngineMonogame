using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>The rules of the beam element (ADR-0416).</summary>
public static partial class VisualEffectValidator
{
    private static void ValidateBeam(VisualEffectAsset asset, VisualEffectBeamElement beam, string path, VisualEffectValidationResult result)
    {
        ValidateAnchor(asset, beam.Anchor, $"{path}.anchor", result);
        if (GetBeamAnchorError(beam.Anchor) is { } startError)
        {
            result.AddError($"{path}.anchor.{startError.Key}", startError.Problem);
        }

        if (beam.EndAnchor is { } end)
        {
            ValidateAnchor(asset, end, $"{path}.end_anchor", result);
            if (GetBeamAnchorError(end) is { } endError)
            {
                result.AddError($"{path}.end_anchor.{endError.Key}", endError.Problem);
            }

            if (end.BoneWalk != null)
            {
                result.AddError($"{path}.end_anchor.bone_walk", "is not supported at the end of a beam: an element draws one bone, for its first anchor.");
            }
        }
        else
        {
            result.AddError($"{path}.end_anchor", "is required by a beam element.");
        }

        ValidateIntegerRange(beam.Segments, 1, VisualEffectBeamElement.MaxSegments, $"{path}.segments", result);
        if (!float.IsFinite(beam.Width) || beam.Width <= 0f)
        {
            result.AddError($"{path}.width", "must be a finite number of metres greater than zero.");
        }

        if (beam.WidthOverLength is { } widths)
        {
            if (widths.Keys.Count == 0)
            {
                result.AddError($"{path}.width_over_length", "needs at least one key.");
            }

            for (int index = 0; index < widths.Keys.Count; index++)
            {
                if (widths.Keys[index].Value < 0f)
                {
                    result.AddError($"{path}.width_over_length.keys[{index}].value", "must be zero or more.");
                }
            }
        }

        if (beam.ColorOverLength is { ColorKeys.Count: 0, AlphaKeys.Count: 0 })
        {
            result.AddError($"{path}.color_over_length", "needs at least one key.");
        }

        if (!float.IsFinite(beam.Jitter) || beam.Jitter < 0f)
        {
            result.AddError($"{path}.jitter", "must be a finite number of metres, zero or more.");
        }

        if (!double.IsFinite(beam.JitterIntervalSeconds) || beam.JitterIntervalSeconds < 0.0)
        {
            result.AddError($"{path}.jitter_interval_seconds", "must be a finite number, zero or more.");
        }

        ValidateFinite(beam.JitterScrollSpeed, $"{path}.jitter_scroll_speed", result);
        ValidateBeamTexture(beam, path, result);
        if (!Enum.IsDefined(beam.Blend))
        {
            result.AddError($"{path}.blend", $"{(int)beam.Blend} is not a blend mode.");
        }

        if (beam.Branches is { } branches)
        {
            if (beam.Segments == 1)
            {
                result.AddError($"{path}.segments", "must be 2 or more with branches: a branch leaves from an inner point.");
            }

            ValidateBeamBranches(branches, $"{path}.branches", result);
        }
    }

    /// <summary>What an end of a beam, its own or the one of the action, does not take from its anchor, with its key; null when it takes it all.</summary>
    internal static (string Key, string Problem)? GetBeamAnchorError(EffectAnchorData? anchor)
        => anchor?.Camera != null ? ("camera", "is not supported at an end of a beam: the frame of a camera has no place in the world.")
            : anchor is { InheritBoneRotation: true } ? ("inherit_bone_rotation", "is not supported at an end of a beam: a beam has no orientation of its own.")
            : anchor?.Capture != null ? ("capture", "is only supported on mesh elements.")
            : null;

    private static void ValidateBeamTexture(VisualEffectBeamElement beam, string path, VisualEffectValidationResult result)
    {
        if (beam.TextureAssetId == Guid.Empty)
        {
            result.AddError($"{path}.texture", "must name a texture, or be left out for a white ribbon.");
        }

        if (!Enum.IsDefined(beam.TextureMode))
        {
            result.AddError($"{path}.texture_mode", $"{(int)beam.TextureMode} is not a texture mode.");
        }

        if (beam.TextureTileLength is { } length)
        {
            if (beam.TextureMode != VisualEffectBeamTextureMode.Tile)
            {
                result.AddError($"{path}.texture_tile_length", "is only used with texture_mode tile.");
            }
            else if (!float.IsFinite(length) || length <= 0f)
            {
                result.AddError($"{path}.texture_tile_length", "must be a finite number of metres greater than zero.");
            }
        }
        else if (beam.TextureMode == VisualEffectBeamTextureMode.Tile)
        {
            result.AddError($"{path}.texture_tile_length", "is required by texture_mode tile.");
        }
    }

    private static void ValidateBeamBranches(VisualEffectBeamBranches branches, string path, VisualEffectValidationResult result)
    {
        ValidateIntegerRange(branches.Count, 1, VisualEffectBeamBranches.MaxCount, $"{path}.count", result);
        ValidateIntegerRange(branches.Segments, 1, VisualEffectBeamElement.MaxSegments, $"{path}.segments", result);
        bool minValid = ValidatePositivePart(branches.LengthMin, $"{path}.length_min", result);
        bool maxValid = ValidatePositivePart(branches.LengthMax, $"{path}.length_max", result);
        if (minValid && maxValid && branches.LengthMin > branches.LengthMax)
        {
            result.AddError($"{path}.length_max", $"{branches.LengthMax} must be length_min ({branches.LengthMin}) or more.");
        }

        if (!(branches.AngleDegrees >= 0f && branches.AngleDegrees <= 90f))
        {
            result.AddError($"{path}.angle_degrees", "must be from 0 to 90.");
        }

        ValidatePositivePart(branches.WidthScale, $"{path}.width_scale", result);
    }

    private static string? GetBeamKeyError(VisualEffectProperty property, Vector4 value)
        => property == VisualEffectProperty.VisibleLength && !IsRatio(value.X) ? $"{value.X} is outside the range of visible_length (0 to 1)."
            : property == VisualEffectProperty.Color && !(value.X >= 0f && value.Y >= 0f && value.Z >= 0f && IsFinite(value))
                ? "the components of the colour of a beam must be finite numbers, 0 or more (above 1 is allowed)."
            : null;

    private static void ValidateIntegerRange(int value, int minimum, int maximum, string path, VisualEffectValidationResult result)
    {
        if (value < minimum || value > maximum)
        {
            result.AddError(path, $"{value} is not from {minimum} to {maximum}.");
        }
    }

    private static bool ValidatePositivePart(float value, string path, VisualEffectValidationResult result)
    {
        if (value > 0f && value <= 1f)
        {
            return true;
        }

        result.AddError(path, "must be above 0 and at most 1.");
        return false;
    }
}
