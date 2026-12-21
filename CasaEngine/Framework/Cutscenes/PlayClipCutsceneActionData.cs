namespace CasaEngine.Framework.Cutscenes;

/// <summary>What a <see cref="PlayClipCutsceneActionData"/> waits for before the sequence goes on.</summary>
public enum PlayClipWait
{
    /// <summary>The action ends when the clip ends (or when another caller takes the component). Written <c>"end"</c>.</summary>
    End,

    /// <summary>The action ends as soon as the clip is started. Written <c>"none"</c>.</summary>
    None,
}

/// <summary>
/// Plays a named clip on the skeletal mesh of an entity (ADR-0303). The clip is played by the entity's root
/// <see cref="CasaEngine.Framework.Scene.Entities.Components.SkinnedMeshComponent"/>, or else by the first one among its
/// components. With <see cref="Wait"/> <see cref="PlayClipWait.End"/> the action ends with the clip, and never blocks the
/// play: when another caller takes the component (<c>SkinnedMeshComponent.AnimationPlayGeneration</c> changes) it ends too.
/// A stopped play leaves the clip running.
/// </summary>
public sealed class PlayClipCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.PlayClip;

    /// <summary>The entity's name, or <c>$role</c> (ADR-0302). Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The name of the clip in the animations of the component. Null when the file does not say, which the validator refuses.</summary>
    public string Clip { get; set; }

    /// <summary>True repeats the clip. Refused by the validator with <see cref="PlayClipWait.End"/>, which would never end.</summary>
    public bool Loop { get; set; }

    /// <summary>What the action waits for (default <see cref="PlayClipWait.End"/>).</summary>
    public PlayClipWait Wait { get; set; } = PlayClipWait.End;

    /// <summary>
    /// True keeps the last picture of a clip that is not looped after its end. A clip that is not looped always holds its
    /// last pose in the animation controller, so this flag asks for nothing more at run time: it is read and saved with the
    /// asset (ADR-0303).
    /// </summary>
    public bool Hold { get; set; }

    /// <summary>
    /// Playback speed, strictly positive (default 1). Applied to <c>SkinnedMeshComponent.AnimationPlaybackSpeed</c>, which the
    /// component keeps for the animations it plays afterwards.
    /// </summary>
    public float Speed { get; set; } = 1f;

    /// <summary>Seconds of cross-fade from the current animation into the clip; 0 (default) starts the clip at once.</summary>
    public float FadeSeconds { get; set; }

    /// <summary>
    /// Time of the clip, in seconds at speed 1, at which the clip starts (ADR-0305); 0 (default) starts it at its beginning.
    /// <see cref="StartSecondsAddParameter"/> adds a play parameter to it. Refused by the validator with a cross-fade.
    /// </summary>
    public float StartSeconds { get; set; }

    /// <summary>
    /// The name of a play parameter added to <see cref="StartSeconds"/> (ADR-0305), like <c>MoveRelative.stop_distance_add</c>;
    /// null or empty (default) adds nothing.
    /// </summary>
    public string StartSecondsAddParameter { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
