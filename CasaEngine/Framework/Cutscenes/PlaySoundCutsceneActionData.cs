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

    /// <summary>Whether the voice stops with the current world (default), survives it, or stops with the play of the cutscene.</summary>
    public CutsceneAudioLifetime Lifetime { get; set; } = CutsceneAudioLifetime.World;

    /// <summary>
    /// The entity the sound is played at (ADR-0303): its name, or <c>$role</c> (ADR-0302). Optional: null or empty plays the sound
    /// without a position, as before. The entity is resolved when the action starts, and the sound is played at the world position
    /// of its root component at that moment, or of <see cref="Bone"/>; it follows them afterwards only with <see cref="Follow"/> (ADR-0317).
    /// </summary>
    public string EntityName { get; set; }

    /// <summary>
    /// A joint of the entity's skeleton the sound starts at (ADR-0317): its name in the skeleton of the mesh <c>PlayClip</c> would use (the
    /// root <see cref="CasaEngine.Framework.Scene.Entities.Components.SkinnedMeshComponent"/>, or else the first one). Optional, needs
    /// <see cref="EntityName"/>: null or empty starts the sound at the root. A missing mesh, pose or joint fails the play.
    /// </summary>
    public string Bone { get; set; }

    /// <summary>
    /// Whether the voice follows its source while it plays (ADR-0317): the joint's origin with <see cref="Bone"/>, else the entity's root.
    /// The following stops when the voice ends, when the entity leaves the world, or when the play is aborted or replaced; the voice then
    /// keeps its last position. Needs <see cref="EntityName"/>. False plays at the position of the start only.
    /// </summary>
    public bool Follow { get; set; }

    /// <summary>
    /// A name that makes the sound a held one (ADR-0419): it belongs to its play, and the
    /// FadeSound (ADR-0479) and StopSound actions of that play act on it. It stops when the play ends, is stopped, fails
    /// or is replaced, and when the entity it is played at leaves the world. The name counts in that play only, compares
    /// ordinally, and may be shared by several sounds, which add up. Optional: null or empty lets the sound play on by itself.
    /// Not allowed with <see cref="CutsceneAudioLifetime.Game"/>.
    /// </summary>
    public string Name { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
