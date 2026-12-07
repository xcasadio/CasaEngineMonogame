using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>
/// A segment of a <see cref="CollisionTriangleMesh"/> that a game can use as a trigger line (ADR-0282). It has no collision
/// effect of its own: the world reads it through its trigger segment system.
/// </summary>
public sealed class CollisionMeshSegment
{
    public CollisionMeshSegment(
        int id, Vector3 start, Vector3 end, string kind = "", bool active = true, bool noSlide = false, IReadOnlyDictionary<string, string> properties = null)
    {
        Id = id;
        Start = start;
        End = end;
        Kind = kind ?? string.Empty;
        Active = active;
        NoSlide = noSlide;
        Properties = properties ?? System.Collections.Frozen.FrozenDictionary<string, string>.Empty;
    }

    /// <summary>Identifier given by the asset, at least 0 and unique among the segments.</summary>
    public int Id { get; }

    public Vector3 Start { get; }

    public Vector3 End { get; }

    /// <summary>Free text chosen by the game, empty when absent.</summary>
    public string Kind { get; }

    /// <summary>True when the segment is evaluated once loaded.</summary>
    public bool Active { get; }

    /// <summary>True when the segment must not let a walker slide along it.</summary>
    public bool NoSlide { get; }

    public IReadOnlyDictionary<string, string> Properties { get; }
}
