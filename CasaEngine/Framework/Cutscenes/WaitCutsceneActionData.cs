namespace CasaEngine.Framework.Cutscenes;

public sealed class WaitCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.Wait;

    public float Seconds { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
