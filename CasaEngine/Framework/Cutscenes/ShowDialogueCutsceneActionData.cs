using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Shows a line in the dialogue box <see cref="Box"/> of the world (ADR-0569): the box opens, or an open box of this play shows its
/// next line. The line is <see cref="Text"/>, or the line <see cref="Line"/> of the dialogue asset <see cref="Dialogue"/>, never both.
/// The box stays after the action, waiting for no key, until <c>CloseDialogue</c>, another line in the same box, or the end of the
/// play, which closes the boxes the play opened and no other. A play fails rather than take a box a script or another play opened.
/// </summary>
public sealed class ShowDialogueCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.ShowDialogue;

    /// <summary>The name of the box in the world. Null when the file does not say, which the validator refuses.</summary>
    public string Box { get; set; }

    /// <summary>The line itself, with its markup. Null or blank when the line comes from <see cref="Dialogue"/>.</summary>
    public string Text { get; set; }

    /// <summary>The name or the id of the dialogue asset that holds the line. Needs <see cref="Line"/>.</summary>
    public string Dialogue { get; set; }

    /// <summary>The id of a line of <see cref="Dialogue"/>, such as <c>line:hurry</c>.</summary>
    public string Line { get; set; }

    /// <summary>The left edge of the box, in units of the design resolution. The four fields of the place go together: without them the
    /// box has its default place, centred at the bottom.</summary>
    public int? X { get; set; }

    /// <summary>The top edge of the box.</summary>
    public int? Y { get; set; }

    /// <summary>The width of the box, above zero.</summary>
    public int? Width { get; set; }

    /// <summary>The height of the box, above zero. A line too high for it makes the box grow, with a warning.</summary>
    public int? Height { get; set; }

    /// <summary>
    /// True (default): the action waits for the player. A first press shows the whole line, the next one ends the action. It needs
    /// the <c>UIInputMapping</c> of the project. False: the action ends at once and the box takes no key.
    /// </summary>
    public bool AcceptsInput { get; set; } = true;

    /// <summary>True (default): the player reads no device while the box is open. False leaves the player free.</summary>
    public bool BlocksPlayer { get; set; } = true;

    /// <summary>The speed of the typed reveal, 0 or more; 0 shows the line at once. Null takes the speed of
    /// <see cref="CasaEngine.Framework.Dialogue.UI.DialogueBoxes.DefaultOptions"/>.</summary>
    public float? CharactersPerSecond { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();

    /// <summary>The place of the box, or null for its default place. Only for a validated action.</summary>
    internal Rectangle? Placement
        => X is { } x && Y is { } y && Width is { } width && Height is { } height ? new Rectangle(x, y, width, height) : null;
}
