namespace CasaEngine.Framework.Scene.RenderGroups;

/// <summary>
/// The hold of a source on its tint of a render group (ADR-0404 D2), given by <see cref="RenderGroupSystem.AddTint"/>. A handle
/// whose tint was removed, or the default value, is stale: using it does nothing.
/// </summary>
public readonly struct RenderGroupTintHandle : IEquatable<RenderGroupTintHandle>
{
    internal RenderGroupTintHandle(RenderGroupContribution contribution, int generation)
    {
        Contribution = contribution;
        Generation = generation;
    }

    internal RenderGroupContribution Contribution { get; }

    internal int Generation { get; }

    /// <summary>True while the tint of this handle is held by its system.</summary>
    public bool IsValid => Contribution != null && Contribution.IsHeld && Contribution.Generation == Generation;

    public bool Equals(RenderGroupTintHandle other) => ReferenceEquals(Contribution, other.Contribution) && Generation == other.Generation;

    public override bool Equals(object obj) => obj is RenderGroupTintHandle other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Contribution, Generation);

    public static bool operator ==(RenderGroupTintHandle left, RenderGroupTintHandle right) => left.Equals(right);

    public static bool operator !=(RenderGroupTintHandle left, RenderGroupTintHandle right) => !left.Equals(right);
}
