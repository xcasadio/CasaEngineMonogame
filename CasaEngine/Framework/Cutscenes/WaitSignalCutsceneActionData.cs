namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Holds the sequence until the game sends the signal <see cref="Name"/> through <see cref="CutsceneDirector.Signal"/>
/// (ADR-0344). A signal sent earlier in the same play, and not consumed yet, ends it at once. With
/// <see cref="TimeoutSeconds"/> the wait also ends when that delay is over; that end is not a failure.
/// </summary>
public sealed class WaitSignalCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.WaitSignal;

    /// <summary>The name of the signal, compared ordinally. Null when the file does not say, which the validator refuses.</summary>
    public string Name { get; set; }

    /// <summary>
    /// The longest wait, in seconds; null waits without end. When given it is greater than zero, which the validator checks.
    /// On a game-driven clock it lasts an exact number of steps, like <c>Wait</c> (ADR-0304).
    /// </summary>
    public float? TimeoutSeconds { get; set; }

    /// <summary>
    /// What the loader found malformed, by JSON key: a field left out stays null and is not listed here.
    /// The validator reports these.
    /// </summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
