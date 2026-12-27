namespace CasaEngine.Framework.Cutscenes;

public sealed class WaitCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.Wait;

    public float Seconds { get; set; }

    /// <summary>
    /// The longest time added at random to <see cref="Seconds"/>, drawn again each time the action runs (ADR-0544); 0, for a
    /// fixed time, when the file does not say. A negative value is refused by the validator.
    /// </summary>
    public float RandomExtraSeconds { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
