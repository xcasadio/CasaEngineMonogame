using System.Globalization;
using System.Text;
using CasaEngine.Framework.Dialogue.Runtime;

namespace CasaEngine.Framework.Dialogue.Presentation;

/// <summary>
/// The markup of a dialogue line that the dialogue box hands on to its formatted text block, as that block's own tags.
/// <para/>
/// <c>[space=n/]</c> in a Yarn line (an attribute named <see cref="SpaceAttributeName"/> whose value is a whole number from 1
/// to <see cref="MaxSpaceWidth"/>) becomes the <c>[space=n]</c> tag of the text block at its position: a horizontal space of n
/// layout pixels that counts no character, so the reveal is unchanged (MGUI ADR-0047). Any other value makes the line invalid,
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

        int spaces = 0;
        for (int i = 0; i < attributes.Count; i++)
        {
            if (attributes[i].Name == SpaceAttributeName)
            {
                if (!IsValidSpace(attributes[i]))
                {
                    throw new FormatException(InvalidSpace(text, attributes[i]));
                }

                spaces++;
            }
        }

        if (spaces == 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length + spaces * 12);
        for (int index = 0; index <= text.Length; index++)
        {
            int runEnd = index;
            while (runEnd < text.Length && text[runEnd] == '\\')
            {
                runEnd++;
            }

            // Tags of the positions inside the run go before it: a backslash just before a '[' would escape the tag.
            for (int position = index; position <= runEnd; position++)
            {
                AppendSpaceTags(builder, attributes, text.Length, position);
                if (position == runEnd)
                {
                    break;
                }
            }

            builder.Append(text, index, runEnd - index);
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

    private static void AppendSpaceTags(StringBuilder builder, IReadOnlyList<DialogueMarkupAttribute> attributes, int length, int position)
    {
        for (int i = 0; i < attributes.Count; i++)
        {
            DialogueMarkupAttribute attribute = attributes[i];
            if (attribute.Name == SpaceAttributeName && Math.Min(attribute.Position, length) == position)
            {
                builder.Append("[space=").Append((int)attribute.Properties[SpaceAttributeName]).Append(']');
            }
        }
    }
}
