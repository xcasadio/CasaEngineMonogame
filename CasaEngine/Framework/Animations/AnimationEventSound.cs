using CasaEngine.Framework.Audio;

namespace CasaEngine.Framework.Animations;

/// <summary>
/// Sound an animation event plays when it is crossed (ADR-0444). The engine plays it on the skinned mesh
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

    /// <summary>
    /// Sounds played instead of this one on a ground of their surface tag (ADR-0536), in the order of the file. Empty by
    /// default; never null. The tags of two entries never differ only by case.
    /// </summary>
    public IReadOnlyList<AnimationEventSurfaceSound> Surfaces { get; init; } = Array.Empty<AnimationEventSurfaceSound>();

    /// <summary>
    /// Equal when every member is equal, the <see cref="Surfaces"/> compared entry by entry, as
    /// <see cref="CasaEngine.Framework.Assets.Animations.AnimationEventSoundAsset"/> does.
    /// </summary>
    public bool Equals(AnimationEventSound other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null
            || SoundAssetId != other.SoundAssetId
            || !Volume.Equals(other.Volume)
            || !string.Equals(BoneName, other.BoneName, StringComparison.Ordinal)
            || Follow != other.Follow
            || !string.Equals(Group, other.Group, StringComparison.Ordinal)
            || JointIndex != other.JointIndex
            || !EqualityComparer<SoundAsset>.Default.Equals(SoundAsset, other.SoundAsset))
        {
            return false;
        }

        var surfaces = Surfaces ?? Array.Empty<AnimationEventSurfaceSound>();
        var otherSurfaces = other.Surfaces ?? Array.Empty<AnimationEventSurfaceSound>();
        if (surfaces.Count != otherSurfaces.Count)
        {
            return false;
        }

        for (var index = 0; index < surfaces.Count; index++)
        {
            if (!Equals(surfaces[index], otherSurfaces[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override int GetHashCode()
        => HashCode.Combine(SoundAssetId, Volume, BoneName, Follow, Group, JointIndex, SoundAsset, Surfaces?.Count ?? 0);
}

/// <summary>
/// Sound an <see cref="AnimationEventSound"/> plays on a ground whose surface tag equals <see cref="Surface"/>, compared
/// without case (ADR-0536). The volume, bone, follow and group are the ones of the event sound.
/// </summary>
/// <param name="Surface">Surface tag of the ground, not empty.</param>
/// <param name="SoundAssetId">Id of the <c>.sound</c> asset to play on that surface.</param>
public sealed record AnimationEventSurfaceSound(string Surface, Guid SoundAssetId)
{
    /// <summary>The loaded <c>.sound</c>, null when it could not be loaded: nothing is played on that surface then.</summary>
    public SoundAsset SoundAsset { get; init; }
}
