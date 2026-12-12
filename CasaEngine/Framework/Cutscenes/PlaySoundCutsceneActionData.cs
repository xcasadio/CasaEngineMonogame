namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Plays a sound effect. Non blocking: the cutscene moves on immediately, because a cutscene
/// usually wants a sound over an action, not instead of it.
/// </summary>
public sealed class PlaySoundCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.PlaySound;

    /// <summary>Id of the <c>.sound</c> asset to play.</summary>
    public Guid SoundAssetId { get; set; } = Guid.Empty;

    /// <summary>Scales the asset volume, in [0,1].</summary>
    public float Volume { get; set; } = 1f;

    /// <summary>Empty keeps the bus declared by the asset.</summary>
    public string BusName { get; set; } = string.Empty;

    /// <summary>Whether the voice stops with the current world (default) or survives it.</summary>
    public CutsceneAudioLifetime Lifetime { get; set; } = CutsceneAudioLifetime.World;

    /// <summary>
    /// The entity the sound is played at (ADR-0303): its name, or <c>$role</c> (ADR-0302). Optional: null or empty plays the sound
    /// without a position, as before. The entity is resolved when the action starts, and the sound is played at the world position
    /// of its root component at that moment; it does not follow the entity afterwards.
    /// </summary>
    public string EntityName { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
