using CasaEngine.Core.Logging;
using CasaEngine.Framework.Dialogue.Runtime;
using MGUI.Core.UI;
using MGUI.Core.UI.Text;

namespace CasaEngine.Framework.Dialogue.Presentation;

/// <summary>
/// The text of a dialogue line that shows live values (ADR-0547), as the formatted text block of the box is given it: each
/// value is in a block of fixed width (<c>[block=n]</c>, MGUI ADR-0061), so what follows does not move while it changes.
/// <para/>
/// The room of a value is a number of places as wide as the widest digit of the font: the <c>digits</c> of the tag, or the
/// characters of the first value of the line. It grows for a longer value and never shrinks before the next line.
/// <para/>
/// <see cref="Refresh"/> allocates nothing while the shown text stays the same.
/// </summary>
internal sealed class DialogueValueLine
{
    // The widest block the text block reads (four digits).
    private const int MaxBlockWidth = 9999;

    private static readonly string[] PlaceCharacters = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "-" };

    private readonly List<Slot> _slots = new();
    private readonly List<(int Index, DialogueMarkupAttribute Attribute)> _attributes = new();
    private readonly HashSet<string> _unknownNames = new(StringComparer.Ordinal);
    private string _prefix = string.Empty;
    private string _text = string.Empty;
    private char[] _characters = new char[128];
    private int _length;
    private float _placeWidth;
    private float _colonWidth;

    /// <summary>False for a line without values: its text is then the string <see cref="Reset"/> returned.</summary>
    public bool HasValues => _slots.Count > 0;

    /// <summary>The text of the line with its values, as of the last <see cref="Refresh"/>.</summary>
    public ReadOnlySpan<char> Text => _characters.AsSpan(0, _length);

    /// <summary>Takes a new line, whose attributes are valid, and returns its text without its values.</summary>
    /// <param name="block">The text block that shows the line, whose font gives the width of a place.</param>
    public string Reset(string prefix, string text, IReadOnlyList<DialogueMarkupAttribute> attributes, MGTextBlock block)
    {
        _slots.Clear();
        _attributes.Clear();
        _prefix = prefix;
        _text = DialogueTextBlockMarkup.WithTags(text, attributes, _attributes);
        if (_attributes.Count == 0)
        {
            return _text;
        }

        _placeWidth = 0f;
        for (int i = 0; i < PlaceCharacters.Length; i++)
        {
            _placeWidth = Math.Max(_placeWidth, block.MeasureText(PlaceCharacters[i], block.IsBold, block.IsItalic).X);
        }

        _colonWidth = block.MeasureText(":", block.IsBold, block.IsItalic).X;
        foreach ((int index, DialogueMarkupAttribute attribute) in _attributes)
        {
            DialogueValueTag.TryRead(attribute, out DialogueValueTag tag, out _, out _);
            _slots.Add(new Slot(index, tag));
        }

        return _text;
    }

    /// <summary>Forgets the values of the line.</summary>
    public void Clear() => _slots.Clear();

    /// <summary>Reads the values again. True when the text changed.</summary>
    /// <param name="warns">Whether a name without a value is reported, once for the box. Not when the line is given: the game may set
    /// its values right after.</param>
    /// <param name="isRoomChanged">A value takes another room: the lines of the text may change.</param>
    public bool Refresh(DialogueValues values, bool warns, out bool isRoomChanged)
    {
        bool isChanged = false;
        isRoomChanged = false;
        Span<char> written = stackalloc char[DialogueValueTag.MaxLength];
        for (int i = 0; i < _slots.Count; i++)
        {
            Slot slot = _slots[i];
            if (!values.TryGet(slot.Tag.Name, out double value))
            {
                if (warns && _unknownNames.Add(slot.Tag.Name))
                {
                    Logs.WriteWarning($"DialogueScreen: a line shows the value '{slot.Tag.Name}', which the game has not set. Its name is shown.");
                }

                if (slot.IsKnown != false)
                {
                    slot.IsKnown = false;
                    isChanged = true;
                    isRoomChanged = true;
                }

                continue;
            }

            int length = slot.Tag.Write(value, written);
            if (slot.IsKnown == true && written[..length].SequenceEqual(slot.Characters.AsSpan(0, slot.Length)))
            {
                continue;
            }

            isChanged = true;
            isRoomChanged |= slot.IsKnown != true;
            slot.IsKnown = true;
            written[..length].CopyTo(slot.Characters);
            slot.Length = length;
            isRoomChanged |= KeepRoom(slot, length);
        }

        if (isChanged)
        {
            Compose();
        }

        return isChanged;
    }

    /// <summary>Gives the value the room of <paramref name="length"/> characters. True when it had less.</summary>
    private bool KeepRoom(Slot slot, int length)
    {
        if (slot.Places == 0)
        {
            slot.Places = slot.Tag.Format == DialogueValueFormat.Time
                ? Math.Max(2, slot.Tag.Digits ?? 0) + 3
                : slot.Tag.Digits ?? length;
        }

        bool isWider = length > slot.Places;
        if (isWider)
        {
            slot.Places = length;
            if (slot.Tag.Digits is { } digits && !slot.IsOverflowReported)
            {
                slot.IsOverflowReported = true;
                Logs.WriteWarning(
                    $"DialogueScreen: the value '{slot.Tag.Name}' is wider than its digits={digits}: '{slot.Characters.AsSpan(0, length)}' is shown whole, and the text after it moves.");
            }
        }

        float width = slot.Tag.Format == DialogueValueFormat.Time
            ? (slot.Places - 1) * _placeWidth + _colonWidth
            : slot.Places * _placeWidth;
        slot.Width = Math.Clamp((int)MathF.Ceiling(width), 1, MaxBlockWidth);
        return isWider;
    }

    private void Compose()
    {
        _length = 0;
        Append(_prefix);
        int from = 0;
        Span<char> width = stackalloc char[8];
        for (int i = 0; i < _slots.Count; i++)
        {
            Slot slot = _slots[i];
            Append(_text.AsSpan(from, slot.Index - from));
            from = slot.Index;

            bool isKnown = slot.IsKnown == true;
            (isKnown ? slot.Width : 1).TryFormat(width, out int widthLength);
            Append("[block=");
            Append(width[..widthLength]);
            Append("]");
            Append(isKnown ? slot.Characters.AsSpan(0, slot.Length) : slot.EscapedName);
            Append("[/block]");
        }

        Append(_text.AsSpan(from));
    }

    private void Append(ReadOnlySpan<char> characters)
    {
        if (_characters.Length < _length + characters.Length)
        {
            Array.Resize(ref _characters, Math.Max(_characters.Length * 2, _length + characters.Length));
        }

        characters.CopyTo(_characters.AsSpan(_length));
        _length += characters.Length;
    }

    /// <summary>One value of the line.</summary>
    private sealed class Slot
    {
        public Slot(int index, DialogueValueTag tag)
        {
            Index = index;
            Tag = tag;

            // Escaped with the '[' of the closing tag that follows it, which is then taken off with its own backslash.
            EscapedName = FTTokenizer.EscapeMarkdown(tag.Name + "[")[..^2];
        }

        /// <summary>Where it is in the text of the line.</summary>
        public int Index { get; }

        public DialogueValueTag Tag { get; }
        public string EscapedName { get; }

        /// <summary>The characters shown, when <see cref="IsKnown"/>.</summary>
        public char[] Characters { get; } = new char[DialogueValueTag.MaxLength];

        public int Length;

        /// <summary>Whether the value was set at the last read; null before the first one.</summary>
        public bool? IsKnown;

        /// <summary>The characters whose room is kept; 0 before the first value.</summary>
        public int Places;

        public int Width;
        public bool IsOverflowReported;
    }
}
