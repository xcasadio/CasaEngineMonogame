namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Plays a named animation, plain or directional, on the animated sprite of an entity (ADR-0477): its root
/// <see cref="CasaEngine.Framework.Scene.Entities.Components.AnimatedSpriteComponent"/>, or else the first one among its
/// components. The animation restarts even when it is already the current one. With <see cref="Wait"/>
/// <see cref="PlayClipWait.End"/> the action ends with the animation, or when another caller takes the component. A stopped play
/// leaves the animation running.
/// </summary>
public sealed class PlaySpriteAnimationCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.PlaySpriteAnimation;

    /// <summary>The entity's name, or <c>$role</c> (ADR-0302). Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The name of the animation, or of the directional animation. Null when the file does not say, which the validator refuses.</summary>
    public string Animation { get; set; }

    /// <summary>What the action waits for (default <see cref="PlayClipWait.End"/>).</summary>
    public PlayClipWait Wait { get; set; } = PlayClipWait.End;

    /// <summary>
    /// True repeats the animation, false plays it once and holds its last image, null (default) follows its asset. True is refused
    /// by the validator with <see cref="PlayClipWait.End"/>, which would never end.
    /// </summary>
    public bool? Loop { get; set; }

    /// <summary>Playback speed of this playback only, strictly positive (default 1).</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>Where the animation starts, in seconds of the animation at speed 1; 0 (default) is its beginning.</summary>
    public float StartSeconds { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
