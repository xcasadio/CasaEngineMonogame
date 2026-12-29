using System.Globalization;
using CasaEngine.Framework.Dialogue.Runtime;

namespace CasaEngine.Framework.Dialogue.Presentation;

/// <summary>
/// When each character of a dialogue line becomes visible while it is typed (ADR-0421): a pure schedule, with no UI, built
/// once per line and asked for the number of visible characters at a time elapsed since the reveal started.
/// <para/>
/// The characters counted are those the formatted text block of the dialogue box counts for <see cref="DialogueLine.Text"/>
/// (<see cref="CountCharacters"/>): a line break (<c>'\r'</c>, <c>'\n'</c>) counts none and costs no time, a tab counts
/// <see cref="TabCharacters"/> (the spaces the text block draws for it), and a backslash that escapes a <c>'['</c> counts
/// none. A <c>'['</c> that forms a tag of the text block is still counted: such tags are not read here. Character k (from 0)
/// is visible from the end of its own interval: at a speed c, the first character shows at 1 / c seconds.
/// <para/>
/// Markup: <c>[speed=c]…[/speed]</c> types the characters it covers at c characters per second (c above 0), the innermost
/// attribute winning when two overlap; <c>[pause=s/]</c> holds the reveal s seconds (0 or more) before the character at its
/// position, or at the end of the line after the last character. A live value, <c>[value=name/]</c>, counts as one character
/// at its position, whatever it shows (<see cref="DialogueValueTag"/>). Any other attribute is ignored, <c>[space=n/]</c> included: the box
/// hands it to its text block as a tag that counts no character (<see cref="DialogueTextBlockMarkup"/>). A value that is not a number, a speed of 0 or less, a negative pause, or a space
/// that is not a whole number of pixels from 1 to 9999 makes
/// the line invalid whatever the speed of the box: <see cref="Validate"/> and <see cref="Reset"/> throw a
/// <see cref="FormatException"/> that names the attribute and its value, <see cref="TryValidate"/> gives the same message.
/// <see cref="DialogueService"/> refuses such a line before it changes anything.
/// <para/>
/// The count at a time is computed from the bounds of the segments of constant speed, never accumulated, so it depends on
/// the time only and not on the rate of the updates. <see cref="Reset"/> reuses the buffers of the previous line;
/// <see cref="VisibleCharactersAt"/> allocates nothing.
/// </summary>
public sealed class DialogueRevealSchedule
{
    /// <summary>The name of the attribute that sets a local speed, and of its value.</summary>
    public const string SpeedAttributeName = "speed";

    /// <summary>The name of the attribute that holds the reveal, and of its value.</summary>
    public const string PauseAttributeName = "pause";

    /// <summary>The characters the text block counts for a tab: the spaces it draws in its place (MGUI <c>MGTextRun.TabSpacesCount</c>).</summary>
    public const int TabCharacters = 4;

    // Absorbs the rounding of a time that lands exactly on the end of an interval (0.25 s at 60 characters per second).
    private const double BoundaryTolerance = 1e-9;

    private readonly List<Segment> _segments = new();

    /// <summary>The number of characters the reveal counts.</summary>
    public int CharacterCount { get; private set; }

    /// <summary>The time at which the last character becomes visible, in seconds; 0 for a line shown at once.</summary>
    public double DurationSeconds { get; private set; }

    /// <summary>
    /// Builds the schedule of <paramref name="text"/> typed at <paramref name="charactersPerSecond"/>, with the local speeds
    /// and the pauses of <paramref name="attributes"/> (positions in <paramref name="text"/>). A speed of 0 or less shows
    /// the whole line at once. The attributes are validated first, whatever the speed.
    /// </summary>
    /// <exception cref="FormatException">A <c>speed</c> or a <c>pause</c> attribute has an invalid value.</exception>
    public void Reset(string text, IReadOnlyList<DialogueMarkupAttribute> attributes, float charactersPerSecond)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(attributes);

        if (!TryValidate(text, attributes, out string error))
        {
            throw new FormatException(error);
        }

        _segments.Clear();
        CharacterCount = CountCharacters(text) + CountValues(attributes);
        DurationSeconds = 0d;

        if (!(charactersPerSecond > 0f) || CharacterCount == 0)
        {
            return;
        }

        double time = 0d;
        int count = 0;
        int segment = -1;
        double segmentSeconds = 0d;

        // The pauses and the values of a position come before its character, in the order of the line. A pause after the last
        // character holds the end of the reveal.
        for (int index = 0; index <= text.Length; index++)
        {
            for (int i = 0; i < attributes.Count; i++)
            {
                DialogueMarkupAttribute attribute = attributes[i];
                if (attribute.Position != index)
                {
                    continue;
                }

                if (attribute.Name == DialogueValueTag.ValueAttributeName)
                {
                    Type(1);
                }
                else if (attribute.Name == PauseAttributeName && TryReadNumber(attribute, PauseAttributeName, out double pause) && pause > 0d)
                {
                    time += pause;
                    segment = -1;
                }
            }

            int characters = index < text.Length ? CharactersAt(text, index) : 0;
            if (characters > 0)
            {
                Type(characters);
            }

            void Type(int typed)
            {
                double secondsPerCharacter = 1d / SpeedAt(attributes, index, charactersPerSecond);
                if (segment < 0 || secondsPerCharacter != segmentSeconds)
                {
                    _segments.Add(new Segment(time, count, secondsPerCharacter));
                    segment = _segments.Count - 1;
                    segmentSeconds = secondsPerCharacter;
                }

                Segment current = _segments[segment];
                current.Count += typed;
                _segments[segment] = current;
                count += typed;
                time += typed * secondsPerCharacter;
            }
        }

        DurationSeconds = time;
    }

    private static int CountValues(IReadOnlyList<DialogueMarkupAttribute> attributes)
    {
        int count = 0;
        for (int i = 0; i < attributes.Count; i++)
        {
            if (attributes[i].Name == DialogueValueTag.ValueAttributeName)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>True when the reveal is over <paramref name="seconds"/> after it started: every character is visible and a pause at
    /// the end of the line has elapsed. Always true for a line shown at once.</summary>
    public bool IsCompleteAt(double seconds)
        => _segments.Count == 0 || seconds + BoundaryTolerance >= DurationSeconds;

    /// <summary>The number of characters visible <paramref name="seconds"/> after the reveal started.</summary>
    public int VisibleCharactersAt(double seconds)
    {
        if (_segments.Count == 0)
        {
            return CharacterCount;
        }

        for (int i = 0; i < _segments.Count; i++)
        {
            Segment segment = _segments[i];
            if (seconds < segment.StartSeconds)
            {
                return segment.FirstCharacter;
            }

            double shown = Math.Floor((seconds - segment.StartSeconds) / segment.SecondsPerCharacter + BoundaryTolerance);
            if (shown < segment.Count)
            {
                return segment.FirstCharacter + (int)shown;
            }
        }

        return CharacterCount;
    }

    /// <summary>The characters of <paramref name="text"/> the reveal counts, those the formatted text block counts: no line break,
    /// <see cref="TabCharacters"/> for a tab, none for a backslash that escapes a <c>'['</c>.</summary>
    public static int CountCharacters(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        int count = 0;
        for (int i = 0; i < text.Length; i++)
        {
            count += CharactersAt(text, i);
        }

        return count;
    }

    // The characters the text block draws for text[index], as its scanner reads it (MGUI FormattedTextScanner.ScanText): a run of n
    // backslashes before a '[' draws n / 2 backslashes, the second of each pair standing for one, and an odd last one escapes the
    // '[', which is then drawn as one character of its own.
    private static int CharactersAt(string text, int index)
    {
        char character = text[index];
        if (character is '\r' or '\n')
        {
            return 0;
        }

        if (character == '\t')
        {
            return TabCharacters;
        }

        if (character != '\\')
        {
            return 1;
        }

        int start = index;
        while (start > 0 && text[start - 1] == '\\')
        {
            start--;
        }

        int end = index;
        while (end < text.Length && text[end] == '\\')
        {
            end++;
        }

        if (end == text.Length || text[end] != '[')
        {
            return 1;
        }

        return ((index - start) & 1) == 1 ? 1 : 0;
    }

    /// <summary>
    /// Throws when the reveal markup of <paramref name="line"/> is invalid, whatever the speed it would be typed at.
    /// <see cref="DialogueService"/> calls it before a line changes its state.
    /// </summary>
    /// <exception cref="FormatException">A <c>speed</c>, a <c>pause</c> or a <c>space</c> attribute has an invalid value; the message names it and its value.</exception>
    public static void Validate(DialogueLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (!TryValidate(line.Text, line.Attributes, out string error))
        {
            throw new FormatException(error);
        }
    }

    /// <summary>
    /// False, with a message that names the attribute and its value, when a <c>speed</c>, a <c>pause</c>, a <c>space</c>
    /// (<see cref="DialogueTextBlockMarkup"/>) or a <c>value</c> (<see cref="DialogueValueTag"/>) attribute of the line has an invalid value. Allocates only for an invalid line.
    /// </summary>
    public static bool TryValidate(string text, IReadOnlyList<DialogueMarkupAttribute> attributes, out string error)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(attributes);

        for (int i = 0; i < attributes.Count; i++)
        {
            DialogueMarkupAttribute attribute = attributes[i];
            if (attribute.Name == SpeedAttributeName)
            {
                if (!TryReadNumber(attribute, SpeedAttributeName, out double speed) || !(speed > 0d) || !double.IsFinite(speed))
                {
                    error = InvalidValue(text, attribute, SpeedAttributeName, "a number of characters per second above 0");
                    return false;
                }
            }
            else if (attribute.Name == PauseAttributeName)
            {
                if (!TryReadNumber(attribute, PauseAttributeName, out double pause) || !(pause >= 0d) || !double.IsFinite(pause))
                {
                    error = InvalidValue(text, attribute, PauseAttributeName, "a number of seconds, 0 or more");
                    return false;
                }
            }
            else if (attribute.Name == DialogueValueTag.ValueAttributeName)
            {
                if (!DialogueValueTag.TryRead(attribute, out _, out string property, out string expected))
                {
                    error = InvalidValue(text, attribute, property, expected);
                    return false;
                }
            }
            else if (attribute.Name == DialogueTextBlockMarkup.SpaceAttributeName && !DialogueTextBlockMarkup.IsValidSpace(attribute))
            {
                error = DialogueTextBlockMarkup.InvalidSpace(text, attribute);
                return false;
            }
        }

        error = null;
        return true;
    }

    private static string InvalidValue(string text, DialogueMarkupAttribute attribute, string property, string expected)
    {
        string value = attribute.Properties.TryGetValue(property, out object raw)
            ? Convert.ToString(raw, CultureInfo.InvariantCulture)
            : "(none)";
        return $"Dialogue line \"{text}\": {Subject(attribute, property)} has the value '{value}'; it must be {expected}.";
    }

    // The property of the same name as its attribute is written once: [speed=5].
    private static string Subject(DialogueMarkupAttribute attribute, string property)
        => property == attribute.Name
            ? $"the attribute '{attribute.Name}' at {attribute.Position}"
            : $"the property '{property}' of the attribute '{attribute.Name}' at {attribute.Position}";

    private static bool TryReadNumber(DialogueMarkupAttribute attribute, string property, out double value)
    {
        if (attribute.Properties.TryGetValue(property, out object raw))
        {
            switch (raw)
            {
                case int integer:
                    value = integer;
                    return true;
                case float single:
                    value = single;
                    return true;
            }
        }

        value = 0d;
        return false;
    }

    // The innermost speed attribute that covers index: the one that starts last, the latest declared on a tie.
    private static double SpeedAt(IReadOnlyList<DialogueMarkupAttribute> attributes, int index, float defaultSpeed)
    {
        double speed = defaultSpeed;
        int start = -1;
        for (int i = 0; i < attributes.Count; i++)
        {
            DialogueMarkupAttribute attribute = attributes[i];
            if (attribute.Name == SpeedAttributeName
                && index >= attribute.Position && index < attribute.Position + attribute.Length
                && attribute.Position >= start
                && TryReadNumber(attribute, SpeedAttributeName, out double value))
            {
                speed = value;
                start = attribute.Position;
            }
        }

        return speed;
    }

    private struct Segment
    {
        public Segment(double startSeconds, int firstCharacter, double secondsPerCharacter)
        {
            StartSeconds = startSeconds;
            FirstCharacter = firstCharacter;
            SecondsPerCharacter = secondsPerCharacter;
            Count = 0;
        }

        public double StartSeconds;
        public int FirstCharacter;
        public double SecondsPerCharacter;
        public int Count;
    }
}
