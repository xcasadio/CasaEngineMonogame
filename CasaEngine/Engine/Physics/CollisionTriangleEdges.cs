namespace CasaEngine.Engine.Physics;

/// <summary>
/// The edges of a collision triangle (ADR-0332): edge 0 goes from vertex 0 to vertex 1, edge 1 from vertex 1 to vertex 2,
/// edge 2 from vertex 2 to vertex 0. Used as the fallback edges of a triangle of a <see cref="TriangleMeshCollisionField"/>.
/// </summary>
[Flags]
public enum CollisionTriangleEdges : byte
{
    None = 0,

    /// <summary>The edge from vertex 0 to vertex 1.</summary>
    Edge0 = 1,

    /// <summary>The edge from vertex 1 to vertex 2.</summary>
    Edge1 = 2,

    /// <summary>The edge from vertex 2 to vertex 0.</summary>
    Edge2 = 4,

    All = Edge0 | Edge1 | Edge2,
}
