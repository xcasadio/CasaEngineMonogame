namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Closes the dialogue box <see cref="Box"/> that a <c>ShowDialogue</c> of the same play opened (ADR-0569), with its closing
/// animation. Does not wait for that animation. When no such box is open the play goes on, with a warning.
/// </summary>
public sealed class CloseDialogueCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.CloseDialogue;

    /// <summary>The name of the box in the world. Null when the file does not say, which the validator refuses.</summary>
    public string Box { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
