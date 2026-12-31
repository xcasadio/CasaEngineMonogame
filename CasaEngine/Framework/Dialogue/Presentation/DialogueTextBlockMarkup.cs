using System.Globalization;
using System.Text;
using CasaEngine.Framework.Dialogue.Runtime;

namespace CasaEngine.Framework.Dialogue.Presentation;

/// <summary>
/// The markup of a dialogue line that the dialogue box hands on to its formatted text block, as that block's own tags.
/// <para/>
/// <c>[space=n/]</c> in a Yarn line (an attribute named <see cref="SpaceAttributeName"/> whose value is a whole number from 1
/// to <see cref="MaxSpaceWidth"/>) becomes the <c>[space=n]</c> tag of the text block at its position: a horizontal space of n
/// layout pixels that counts no character, so the reveal is unchanged (MGUI ADR-0052). Any other value makes the line invalid,
/// as an invalid speed or pause does (<see cref="DialogueRevealSchedule.TryValidate"/>).
/// </summary>
public static class DialogueTextBlockMarkup
{
    /// <summary>The name of the attribute that inserts a fixed horizontal space, and of its value.</summary>
    public const string SpaceAttributeName = "space";

    /// <summary>The widest space, in layout pixels, the text block reads (four digits).</summary>
    public const int MaxSpaceWidth = 9999;

    /// <summary>True when <paramref name="attribute"/> is a space with a whole number of pixels from 1 to <see cref="MaxSpaceWidth"/>.</summary>
    public static bool IsValidSpace(DialogueMarkupAttribute attribute)
        => attribute.Properties.TryGetValue(SpaceAttributeName, out object raw) && raw is int width && width is >= 1 and <= MaxSpaceWidth;

    /// <summary>
    /// <paramref name="text"/> with the <c>[space=n]</c> tag of each space attribute at its position, in the order the
    /// attributes are declared; <paramref name="text"/> itself, with no allocation, when the line has no space. A tag that
    /// would follow a backslash is put before the run of backslashes, which would otherwise escape it; the characters drawn
    /// and counted stay the same.
    /// </summary>
    /// <exception cref="FormatException">A space attribute has an invalid width.</exception>
    public static string WithSpaceTags(string text, IReadOnlyList<DialogueMarkupAttribute> attributes)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(attributes);
        return WithTags(text, attributes, values: null);
    }

    /// <summary><see cref="WithSpaceTags"/>, which also gives where each live value of the line goes in the result
    /// (<see cref="DialogueValueTag"/>): its attribute and an index, in order. A tag put there is not escaped by the backslashes
    /// before it: they are doubled, which draws the same.</summary>
    /// <param name="values">Receives the values, or null to leave them out.</param>
    internal static string WithTags(string text, IReadOnlyList<DialogueMarkupAttribute> attributes, List<(int Index, DialogueMarkupAttribute Attribute)> values)
    {
        int tags = 0;
        for (int i = 0; i < attributes.Count; i++)
        {
            if (attributes[i].Name == SpaceAttributeName)
            {
                if (!IsValidSpace(attributes[i]))
                {
                    throw new FormatException(InvalidSpace(text, attributes[i]));
                }

                tags++;
            }
            else if (IsValue(attributes[i], values))
            {
                tags++;
            }
        }

        if (tags == 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length + tags * 12);
        for (int index = 0; index <= text.Length; index++)
        {
            int runEnd = index;
            while (runEnd < text.Length && text[runEnd] == '\\')
            {
                runEnd++;
            }

            // A backslash just before a '[' would escape the tag. Spaces inside the run go before it; with a value there, each tag
            // stays in its place and the backslashes before it are doubled.
            bool keepsPlaces = HasValueIn(attributes, text.Length, index + 1, runEnd, values);
            int written = index;
            for (int position = index; position <= runEnd; position++)
            {
                if (keepsPlaces && position > written && HasTagAt(attributes, text.Length, position, values))
                {
                    builder.Append('\\', 2 * (position - written));
                    written = position;
                }

                AppendTags(builder, attributes, text.Length, position, values);
            }

            builder.Append(text, written, runEnd - written);
            if (runEnd < text.Length)
            {
                builder.Append(text[runEnd]);
            }

            index = runEnd;
        }

        return builder.ToString();
    }

    internal static string InvalidSpace(string text, DialogueMarkupAttribute attribute)
    {
        string value = attribute.Properties.TryGetValue(SpaceAttributeName, out object raw)
            ? Convert.ToString(raw, CultureInfo.InvariantCulture)
            : "(none)";
        return $"Dialogue line \"{text}\": the attribute '{attribute.Name}' at {attribute.Position} has the value '{value}'; it must be a whole number of pixels from 1 to {MaxSpaceWidth}.";
    }

    private static bool IsValue(DialogueMarkupAttribute attribute, List<(int Index, DialogueMarkupAttribute Attribute)> values)
        => values != null && attribute.Name == DialogueValueTag.ValueAttributeName;

    private static bool HasValueIn(IReadOnlyList<DialogueMarkupAttribute> attributes, int length, int first, int last, List<(int Index, DialogueMarkupAttribute Attribute)> values)
    {
        for (int i = 0; i < attributes.Count; i++)
        {
            int position = Math.Min(attributes[i].Position, length);
            if (position >= first && position <= last && IsValue(attributes[i], values))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasTagAt(IReadOnlyList<DialogueMarkupAttribute> attributes, int length, int position, List<(int Index, DialogueMarkupAttribute Attribute)> values)
    {
        for (int i = 0; i < attributes.Count; i++)
        {
            if (Math.Min(attributes[i].Position, length) == position && (attributes[i].Name == SpaceAttributeName || IsValue(attributes[i], values)))
            {
                return true;
            }
        }

        return false;
    }

    private static void AppendTags(StringBuilder builder, IReadOnlyList<DialogueMarkupAttribute> attributes, int length, int position, List<(int Index, DialogueMarkupAttribute Attribute)> values)
    {
        for (int i = 0; i < attributes.Count; i++)
        {
            DialogueMarkupAttribute attribute = attributes[i];
            if (Math.Min(attribute.Position, length) != position)
            {
                continue;
            }

            if (attribute.Name == SpaceAttributeName)
            {
                builder.Append("[space=").Append((int)attribute.Properties[SpaceAttributeName]).Append(']');
            }
            else if (IsValue(attribute, values))
            {
                values.Add((builder.Length, attribute));
            }
        }
    }
}
