using System.Globalization;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// The reading of a number typed in the editor outside the Inspector's own number editors: the one of those editors, so that "1,5" is 1.5
/// in a decimal field and refused by an integer one (MGUI ADR-0053 and ADR-0079).
/// </summary>
internal static class EditorNumberText
{
    public static bool TryReadFloat(string? text, out float value)
    {
        value = 0f;
        return text != null && InspectorNumberEditor<float>.TryRead(text, out value) && float.IsFinite(value);
    }

    public static bool TryReadDouble(string? text, out double value)
    {
        value = 0d;
        return text != null && InspectorNumberEditor<double>.TryRead(text, out value) && double.IsFinite(value);
    }

    public static bool TryReadInt(string? text, out int value)
    {
        value = 0;
        return text != null && InspectorNumberEditor<int>.TryRead(text, out value);
    }

    /// <summary>A decimal text with a comma, written with a point, as it goes in a file. Any other text is returned unchanged.</summary>
    public static string WithDecimalPoint(string text)
        => text.Contains(',') && TryReadDouble(text, out double value) ? value.ToString("R", CultureInfo.InvariantCulture) : text;
}
