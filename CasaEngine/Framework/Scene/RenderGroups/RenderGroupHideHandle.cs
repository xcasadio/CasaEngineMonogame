namespace CasaEngine.Framework.Scene.RenderGroups;

/// <summary>
/// The hold of a source that hides a render group (ADR-0463 D2), given by <see cref="RenderGroupSystem.Hide"/>. A handle given to
/// <see cref="RenderGroupSystem.Show"/>, or the default value, is stale: using it does nothing.
/// </summary>
public readonly struct RenderGroupHideHandle : IEquatable<RenderGroupHideHandle>
{
    internal RenderGroupHideHandle(RenderGroupHide hide, int generation)
    {
        Hold = hide;
        Generation = generation;
    }

    internal RenderGroupHide Hold { get; }

    internal int Generation { get; }

    /// <summary>True while the system holds the hide of this handle.</summary>
    public bool IsValid => Hold != null && Hold.IsHeld && Hold.Generation == Generation;

    public bool Equals(RenderGroupHideHandle other) => ReferenceEquals(Hold, other.Hold) && Generation == other.Generation;

    public override bool Equals(object obj) => obj is RenderGroupHideHandle other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Hold, Generation);

    public static bool operator ==(RenderGroupHideHandle left, RenderGroupHideHandle right) => left.Equals(right);

    public static bool operator !=(RenderGroupHideHandle left, RenderGroupHideHandle right) => !left.Equals(right);
}
