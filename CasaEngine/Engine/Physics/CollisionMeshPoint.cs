using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>A named position of a <see cref="CollisionTriangleMesh"/>: data for the game, with no collision effect (ADR-0282).</summary>
public sealed class CollisionMeshPoint
{
    public CollisionMeshPoint(int id, Vector3 position, string kind = "", IReadOnlyDictionary<string, string> properties = null)
    {
        Id = id;
        Position = position;
        Kind = kind ?? string.Empty;
        Properties = properties ?? System.Collections.Frozen.FrozenDictionary<string, string>.Empty;
    }

    /// <summary>Identifier given by the asset, at least 0 and unique among the points.</summary>
    public int Id { get; }

    public Vector3 Position { get; }

    /// <summary>Free text chosen by the game, empty when absent.</summary>
    public string Kind { get; }

    public IReadOnlyDictionary<string, string> Properties { get; }
}
