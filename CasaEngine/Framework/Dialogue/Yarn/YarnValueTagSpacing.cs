using System.Text;
using CasaEngine.Framework.Dialogue.Presentation;

namespace CasaEngine.Framework.Dialogue.Yarn;

/// <summary>
/// Keeps the space that follows a <c>[value=name/]</c> (ADR-0547). Yarn drops the space after a tag closed on itself, unless the
/// tag says <c>trimwhitespace=false</c>: this adds it to the raw line, before it is parsed, so that the positions of the other tags
/// stay right.
/// </summary>
internal static class YarnValueTagSpacing
{
    private const string TrimPropertyName = "trimwhitespace";
    private const string NoMarkupOpen = "[nomarkup]";
    private const string NoMarkupClose = "[/nomarkup]";

    /// <summary><paramref name="rawText"/> itself, with no allocation, when no tag needs it. An escaped tag, the content of
    /// <c>nomarkup</c>, and a tag whose author wrote <c>trimwhitespace</c> are left as they are.</summary>
    public static string Keep(string rawText)
    {
        StringBuilder builder = null;
        int copied = 0;
        int index = 0;
        while (index < rawText.Length)
        {
            char character = rawText[index];
            if (character == '\\')
            {
                index += 2;
                continue;
            }

            if (character != '[')
            {
                index++;
                continue;
            }

            if (string.CompareOrdinal(rawText, index, NoMarkupOpen, 0, NoMarkupOpen.Length) == 0)
            {
                int close = rawText.IndexOf(NoMarkupClose, index, StringComparison.Ordinal);
                index = close < 0 ? rawText.Length : close + NoMarkupClose.Length;
                continue;
            }

            int end = FindEnd(rawText, index + 1, out bool hasTrim);
            if (end < 0)
            {
                break;
            }

            int slash = end - 1;
            while (slash > index && char.IsWhiteSpace(rawText[slash]))
            {
                slash--;
            }

            if (!hasTrim && rawText[slash] == '/' && IsValueTag(rawText, index + 1))
            {
                builder ??= new StringBuilder(rawText.Length + 32);
                builder.Append(rawText, copied, slash - copied).Append(' ').Append(TrimPropertyName).Append("=false");
                copied = slash;
            }

            index = end + 1;
        }

        return builder == null ? rawText : builder.Append(rawText, copied, rawText.Length - copied).ToString();
    }

    // The ']' that closes the tag, quoted texts skipped; -1 when there is none.
    private static int FindEnd(string text, int start, out bool hasTrim)
    {
        hasTrim = false;
        bool isQuoted = false;
        for (int i = start; i < text.Length; i++)
        {
            char character = text[i];
            if (isQuoted && character == '\\')
            {
                i++;
            }
            else if (character == '"')
            {
                isQuoted = !isQuoted;
            }
            else if (!isQuoted && character == ']')
            {
                return i;
            }
            else if (!isQuoted && !hasTrim)
            {
                hasTrim = IsWordAt(text, i, TrimPropertyName);
            }
        }

        return -1;
    }

    private static bool IsValueTag(string text, int start)
    {
        while (start < text.Length && char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        return IsWordAt(text, start, DialogueValueTag.ValueAttributeName);
    }

    private static bool IsWordAt(string text, int index, string word)
        => string.CompareOrdinal(text, index, word, 0, word.Length) == 0
           && !IsWordCharacter(text, index - 1)
           && !IsWordCharacter(text, index + word.Length);

    private static bool IsWordCharacter(string text, int index)
        => index >= 0 && index < text.Length && (char.IsLetterOrDigit(text[index]) || text[index] == '_');
}
