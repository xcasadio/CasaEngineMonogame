namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Stops a named sound of the cutscene (<see cref="PlaySoundCutsceneActionData.Name"/>, ADR-0425). Non blocking, even with a fade
/// out, like <see cref="StopMusicCutsceneActionData"/>. A sound that is over, or not started yet, is ignored.
/// </summary>
public sealed class StopSoundCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.StopSound;

    /// <summary>The <c>name</c> of a PlaySound action of the same cutscene. Null when the file does not say, which the validator refuses.</summary>
    public string Name { get; set; }

    /// <summary>Zero (default) stops immediately, otherwise the sound fades out.</summary>
    public float FadeOutSeconds { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
