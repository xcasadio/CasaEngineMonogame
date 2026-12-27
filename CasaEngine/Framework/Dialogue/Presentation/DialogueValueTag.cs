using System.Globalization;
using CasaEngine.Framework.Dialogue.Runtime;

namespace CasaEngine.Framework.Dialogue.Presentation;

/// <summary>
/// The live value of a dialogue line (ADR-0547): <c>[value=name format=number|time digits=n/]</c>, read from a
/// <see cref="DialogueValues"/> and written the same under every culture of the system.
/// </summary>
/// <param name="Name">The name the game gives to <see cref="DialogueValues.Set"/>.</param>
/// <param name="Format">How the value is written.</param>
/// <param name="Digits">The digits whose room is kept, those of the minutes for a time; null when the line gives none.</param>
public readonly record struct DialogueValueTag(string Name, DialogueValueFormat Format, int? Digits)
{
    /// <summary>The name of the attribute, and of the property that names the value.</summary>
    public const string ValueAttributeName = "value";

    /// <summary>The name of the property that chooses a <see cref="DialogueValueFormat"/>.</summary>
    public const string FormatPropertyName = "format";

    /// <summary>The name of the property that keeps the room of a number of digits.</summary>
    public const string DigitsPropertyName = "digits";

    /// <summary>The most digits a line can keep the room of.</summary>
    public const int MaxDigits = 18;

    /// <summary>The characters <see cref="Write"/> needs at most.</summary>
    public const int MaxLength = 32;

    /// <summary>
    /// Reads a <c>value</c> attribute. False, with what the wrong property must be, when the name, the format or the digits are
    /// invalid.
    /// </summary>
    internal static bool TryRead(DialogueMarkupAttribute attribute, out DialogueValueTag tag, out string property, out string expected)
    {
        tag = default;
        property = ValueAttributeName;
        expected = "the name of a value, a text";
        if (!attribute.Properties.TryGetValue(ValueAttributeName, out object rawName) || rawName is not string name || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var format = DialogueValueFormat.Number;
        if (attribute.Properties.TryGetValue(FormatPropertyName, out object rawFormat))
        {
            property = FormatPropertyName;
            expected = "'number' or 'time'";
            switch (rawFormat as string)
            {
                case "number":
                    break;
                case "time":
                    format = DialogueValueFormat.Time;
                    break;
                default:
                    return false;
            }
        }

        int? digits = null;
        if (attribute.Properties.TryGetValue(DigitsPropertyName, out object rawDigits))
        {
            property = DigitsPropertyName;
            expected = $"a whole number from 1 to {MaxDigits}";
            if (rawDigits is not int count || count is < 1 or > MaxDigits)
            {
                return false;
            }

            digits = count;
        }

        tag = new DialogueValueTag(name, format, digits);
        return true;
    }

    /// <summary>Writes <paramref name="value"/> into <paramref name="destination"/>, at least <see cref="MaxLength"/> long.
    /// Allocation-free.</summary>
    /// <returns>The number of characters written.</returns>
    public int Write(double value, Span<char> destination)
    {
        if (Format == DialogueValueFormat.Number)
        {
            ((long)Math.Round(value, MidpointRounding.AwayFromZero)).TryFormat(destination, out int length, default, CultureInfo.InvariantCulture);
            return length;
        }

        long seconds = (long)Math.Floor(Math.Max(0d, value));
        (seconds / 60).TryFormat(destination, out int written, "00", CultureInfo.InvariantCulture);
        destination[written++] = ':';
        (seconds % 60).TryFormat(destination[written..], out int secondsLength, "00", CultureInfo.InvariantCulture);
        return written + secondsLength;
    }
}
