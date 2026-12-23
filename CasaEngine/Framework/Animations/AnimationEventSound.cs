using CasaEngine.Framework.Audio;

namespace CasaEngine.Framework.Animations;

/// <summary>
/// Sound an animation event plays when it is crossed (ADR-0408). The engine plays it on the skinned mesh
/// component that crosses the event, at the origin of <see cref="BoneName"/> or at the entity root.
/// </summary>
/// <param name="SoundAssetId">Id of the <c>.sound</c> asset to play.</param>
/// <param name="Volume">Multiplier of the <c>.sound</c> volume, zero or more.</param>
/// <param name="BoneName">Bone the sound is played at; empty plays it at the entity root.</param>
/// <param name="Follow">True moves the voice with the bone, or the root, while it plays.</param>
/// <param name="Group">
/// Per-component group, compared without case: a sound of a non-empty group stops the voice the previous
/// sound of the same group started on the same component.
/// </param>
public sealed record AnimationEventSound(
    Guid SoundAssetId,
    float Volume = 1f,
    string BoneName = "",
    bool Follow = false,
    string Group = "")
{
    /// <summary>Index of <see cref="BoneName"/> in the clip skeleton, -1 for the entity root.</summary>
    public int JointIndex { get; init; } = -1;

    /// <summary>The loaded <c>.sound</c>, null when it could not be loaded: nothing is played then.</summary>
    public SoundAsset SoundAsset { get; init; }
}
