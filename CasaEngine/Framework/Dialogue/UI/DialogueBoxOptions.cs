using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Dialogue.UI;

/// <summary>
/// How <see cref="DialogueBoxes.Show(string, string, DialogueBoxOptions)"/> opens a box of the world, or what it changes on an
/// open one (ADR-0547). An option left null is not given: a box that opens takes it from
/// <see cref="DialogueBoxes.DefaultOptions"/>, then from the defaults of <see cref="DialogueScreen"/>; an open box keeps what it has.
/// </summary>
public sealed class DialogueBoxOptions
{
    private readonly Rectangle? _placement;
    private readonly float? _charactersPerSecond;

    /// <summary>The rectangle of the box (<see cref="DialogueScreen.Placement"/>). Not with <see cref="Anchor"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The width or the height is not positive.</exception>
    public Rectangle? Placement
    {
        get => _placement;
        init
        {
            if (value is { } rectangle && (rectangle.Width <= 0 || rectangle.Height <= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The placement must have a positive width and height.");
            }

            _placement = value;
        }
    }

    /// <summary>The world point the box follows (<see cref="DialogueScreen.Anchor"/>). Not with <see cref="Placement"/>.</summary>
    public DialogueAnchor Anchor { get; init; }

    /// <summary>Whether the box waits for keys (<see cref="DialogueScreen.AcceptsInput"/>).</summary>
    public bool? AcceptsInput { get; init; }

    /// <summary>Whether the box keeps the player from reading the devices (<see cref="DialogueScreen.BlocksPlayer"/>).</summary>
    public bool? BlocksPlayer { get; init; }

    /// <summary>The speed of the typed reveal (<see cref="DialogueScreen.CharactersPerSecond"/>); 0 shows a line at once.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, infinite or not a number.</exception>
    public float? CharactersPerSecond
    {
        get => _charactersPerSecond;
        init
        {
            if (value is { } speed && (!(speed >= 0f) || !float.IsFinite(speed)))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The speed of the reveal must be a finite number of characters per second, 0 or more.");
            }

            _charactersPerSecond = value;
        }
    }

    /// <summary>The font family of the box, as given to the constructor of <see cref="DialogueScreen"/>. Read when the box opens.</summary>
    public string FontFamily { get; init; }

    /// <summary>How the box opens (<see cref="DialogueScreen.OpenAnimation"/>). Read when the box opens.</summary>
    public DialogueWindowAnimation OpenAnimation { get; init; }

    /// <summary>How the box closes (<see cref="DialogueScreen.CloseAnimation"/>).</summary>
    public DialogueWindowAnimation CloseAnimation { get; init; }
}
