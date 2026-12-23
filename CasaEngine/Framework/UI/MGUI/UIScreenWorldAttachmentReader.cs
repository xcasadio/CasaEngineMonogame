using CasaEngine.Core.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.UI.MGUI;

/// <summary>
/// Reads the <c>world_attachments</c> field of a screen envelope (ADR-0399). What it cannot read is reported and not thrown,
/// for the reason given by <see cref="UIScreenAsset.CommandFormatErrors"/>.
/// </summary>
internal static class UIScreenWorldAttachmentReader
{
    public const string FieldName = "world_attachments";

    /// <summary>Fills <paramref name="attachments"/> from <paramref name="envelope"/>.</summary>
    /// <param name="errors">Receives what makes the entries unusable.</param>
    /// <param name="previewErrors">Receives what is wrong with a <c>preview_point</c>, which only the screen editor uses: the
    /// entry keeps the centre of the view.</param>
    public static void Read(JObject envelope, List<UIScreenWorldAttachmentData> attachments, List<string> errors, List<string> previewErrors)
    {
        attachments.Clear();
        errors.Clear();
        previewErrors.Clear();

        if (envelope[FieldName] is not { } field)
        {
            return;
        }

        if (field is not JArray entries)
        {
            errors.Add($"'{FieldName}' must be an array, but is a {field.Type}.");
            return;
        }

        var elements = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < entries.Count; i++)
        {
            string location = $"{FieldName}[{i}]";
            if (entries[i] is not JObject entry)
            {
                errors.Add($"{location} must be an object, but is a {entries[i].Type}.");
                continue;
            }

            var attachment = ReadEntry(entry, location, errors, previewErrors);
            attachments.Add(attachment);

            if (!string.IsNullOrWhiteSpace(attachment.Element) && !elements.Add(attachment.Element))
            {
                errors.Add($"{location}.element names '{attachment.Element}' a second time.");
            }
        }
    }

    private static UIScreenWorldAttachmentData ReadEntry(JObject entry, string location, List<string> errors, List<string> previewErrors)
    {
        string element = ReadName(entry, "element", location, errors);
        if (element != null && string.IsNullOrWhiteSpace(element) || entry["element"] == null)
        {
            errors.Add($"{location}.element must name an element of the document.");
        }

        var defaults = UIWorldAttachmentSettings.Default;
        var pivot = ReadPair(entry, "pivot", location, defaults.Pivot, isUnit: true, errors);
        var offset = ReadPair(entry, "offset", location, defaults.Offset, isUnit: false, errors);
        ReadBounds(entry, location, errors, out var mode, out var margins);

        var whenTargetLost = defaults.WhenTargetLost;
        if (ReadName(entry, "when_target_lost", location, errors) is { } lostName && !UIScreenWorldAttachmentNames.TryParse(lostName, out whenTargetLost))
        {
            errors.Add($"{location}.when_target_lost is '{lostName}', which is neither '{UIScreenWorldAttachmentNames.Hide}' nor '{UIScreenWorldAttachmentNames.Keep}'.");
        }

        return new UIScreenWorldAttachmentData
        {
            Element = element ?? string.Empty,
            Settings = new UIWorldAttachmentSettings(pivot, offset, mode, margins, whenTargetLost),
            PreviewPoint = ReadPair(entry, "preview_point", location, UIScreenWorldAttachmentData.DefaultPreviewPoint, isUnit: true, previewErrors),
        };
    }

    private static void ReadBounds(JObject entry, string location, List<string> errors, out UIWorldAttachmentBoundsMode mode, out UIWorldAttachmentMargins margins)
    {
        mode = UIWorldAttachmentBoundsMode.None;
        margins = default;

        if (entry["bounds"] is not { } field)
        {
            return;
        }

        location += ".bounds";
        if (field is not JObject bounds)
        {
            errors.Add($"{location} must be an object, but is a {field.Type}.");
            return;
        }

        if (ReadName(bounds, "mode", location, errors) is { } modeName && !UIScreenWorldAttachmentNames.TryParse(modeName, out mode))
        {
            errors.Add($"{location}.mode is '{modeName}', which is not '{UIScreenWorldAttachmentNames.None}', '{UIScreenWorldAttachmentNames.Clamp}' or '{UIScreenWorldAttachmentNames.Hide}'.");
        }

        margins = new UIWorldAttachmentMargins(
            ReadMargin(bounds, "left", location, errors),
            ReadMargin(bounds, "top", location, errors),
            ReadMargin(bounds, "right", location, errors),
            ReadMargin(bounds, "bottom", location, errors));
    }

    private static float ReadMargin(JObject bounds, string key, string location, List<string> errors)
    {
        if (bounds[key] is not { } value)
        {
            return 0f;
        }

        if (TryReadNumber(value, out float margin) && margin >= 0f)
        {
            return margin;
        }

        errors.Add($"{location}.{key} must be a number, zero or more, but is {value.ToString(Formatting.None)}.");
        return 0f;
    }

    private static Vector2 ReadPair(JObject entry, string key, string location, Vector2 defaultValue, bool isUnit, List<string> errors)
    {
        if (entry[key] is not { } value)
        {
            return defaultValue;
        }

        if (value is JArray { Count: 2 } pair
            && TryReadNumber(pair[0], out float x) && TryReadNumber(pair[1], out float y)
            && (!isUnit || (x is >= 0f and <= 1f && y is >= 0f and <= 1f)))
        {
            return new Vector2(x, y);
        }

        errors.Add($"{location}.{key} must be an array of two numbers{(isUnit ? " from 0 to 1" : string.Empty)}, but is {value.ToString(Formatting.None)}.");
        return defaultValue;
    }

    private static bool TryReadNumber(JToken token, out float number)
    {
        number = 0f;
        if (token.Type is not (JTokenType.Float or JTokenType.Integer))
        {
            return false;
        }

        number = token.GetSingle();
        return float.IsFinite(number);
    }

    /// <summary>Null when the key is absent or is not a string, which is reported.</summary>
    private static string ReadName(JObject entry, string key, string location, List<string> errors)
    {
        if (entry[key] is not { } value)
        {
            return null;
        }

        if (value.Type == JTokenType.String)
        {
            return value.GetString();
        }

        errors.Add($"{location}.{key} must be a string, but is a {value.Type}.");
        return null;
    }
}
