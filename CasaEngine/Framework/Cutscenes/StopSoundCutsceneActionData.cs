namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Stops the sounds the same play started under a name (ADR-0419), all of them. Non blocking, even with a fade out: the
/// cutscene does not wait for the silence. Nothing happens when no sound of that name is left.
/// </summary>
public sealed class StopSoundCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.StopSound;

    /// <summary>The <see cref="PlaySoundCutsceneActionData.Name"/> of the sounds to stop, compared ordinally. Required.</summary>
    public string Name { get; set; }

    /// <summary>
    /// The seconds the sounds take to fade out, on the time of the audio service whatever the clock of the play. Zero stops them
    /// with a fade of ten milliseconds, which only avoids a click. Replaces the fade of an earlier stop, from the volume reached.
    /// </summary>
    public float FadeOutSeconds { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
