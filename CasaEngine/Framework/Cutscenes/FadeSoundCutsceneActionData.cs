namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Brings the volume of a named sound of the cutscene (<see cref="PlaySoundCutsceneActionData.Name"/>, ADR-0425) to a target, from
/// the volume it has reached. Blocking, like <see cref="FadeMusicCutsceneActionData"/>: the action lasts its duration, even when
/// the sound is over or could not be played, so that the timing of the scene does not depend on the audio.
/// </summary>
public sealed class FadeSoundCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.FadeSound;

    /// <summary>The <c>name</c> of a PlaySound action of the same cutscene. Null when the file does not say, which the validator refuses.</summary>
    public string Name { get; set; }

    /// <summary>
    /// Target volume in [0,1], on the scale of <see cref="PlaySoundCutsceneActionData.Volume"/>: 1 is the own volume of the sound.
    /// A sound at 0 keeps playing. Null when the file does not say, which the validator refuses.
    /// </summary>
    public float? TargetVolume { get; set; }

    /// <summary>Zero (default) applies the target immediately.</summary>
    public float DurationSeconds { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
