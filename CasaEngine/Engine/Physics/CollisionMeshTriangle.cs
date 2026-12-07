namespace CasaEngine.Engine.Physics;

/// <summary>
/// One triangle of a <see cref="CollisionTriangleMesh"/>: three vertex indices, the neighbour across
/// each edge, a group, a mask, an optional surface tag and free flags. The identifier of a triangle is its
/// index in the mesh.
/// </summary>
/// <remarks>
/// Edge k joins vertex k and vertex (k + 1) % 3; neighbour k is the triangle on the other side of
/// edge k, or <see cref="NoNeighbour"/> when the edge is a border of the mesh.
/// </remarks>
public readonly struct CollisionMeshTriangle
{
    /// <summary>Neighbour index of an edge with no triangle on its other side.</summary>
    public const int NoNeighbour = -1;

    public CollisionMeshTriangle(
        int vertex0,
        int vertex1,
        int vertex2,
        int neighbour0 = NoNeighbour,
        int neighbour1 = NoNeighbour,
        int neighbour2 = NoNeighbour,
        int group = 0,
        byte mask = 0,
        string surfaceTag = null,
        uint flags = 0)
    {
        Vertex0 = vertex0;
        Vertex1 = vertex1;
        Vertex2 = vertex2;
        Neighbour0 = neighbour0;
        Neighbour1 = neighbour1;
        Neighbour2 = neighbour2;
        Group = group;
        Mask = mask;
        SurfaceTag = surfaceTag;
        Flags = flags;
    }

    public int Vertex0 { get; }

    public int Vertex1 { get; }

    public int Vertex2 { get; }

    /// <summary>Triangle across the edge from vertex 0 to vertex 1.</summary>
    public int Neighbour0 { get; }

    /// <summary>Triangle across the edge from vertex 1 to vertex 2.</summary>
    public int Neighbour1 { get; }

    /// <summary>Triangle across the edge from vertex 2 to vertex 0.</summary>
    public int Neighbour2 { get; }

    /// <summary>Group of the triangle, used to toggle several triangles at once; zero or more.</summary>
    public int Group { get; }

    /// <summary>Initial 8-bit mask of the triangle, matched against the mask of an actor class.</summary>
    public byte Mask { get; }

    /// <summary>Free surface identifier, or null.</summary>
    public string SurfaceTag { get; }

    /// <summary>Free flags given by the asset, 0 when absent (version 1 files have none). The engine gives them no meaning.</summary>
    public uint Flags { get; }

    /// <summary>Vertex index <paramref name="corner"/> (0, 1 or 2).</summary>
    public int GetVertex(int corner) => corner switch
    {
        0 => Vertex0,
        1 => Vertex1,
        2 => Vertex2,
        _ => throw new ArgumentOutOfRangeException(nameof(corner)),
    };

    /// <summary>Neighbour across edge <paramref name="edge"/> (0, 1 or 2).</summary>
    public int GetNeighbour(int edge) => edge switch
    {
        0 => Neighbour0,
        1 => Neighbour1,
        2 => Neighbour2,
        _ => throw new ArgumentOutOfRangeException(nameof(edge)),
    };

    /// <summary>Copy of this triangle with other neighbours.</summary>
    public CollisionMeshTriangle WithNeighbours(int neighbour0, int neighbour1, int neighbour2)
        => new(Vertex0, Vertex1, Vertex2, neighbour0, neighbour1, neighbour2, Group, Mask, SurfaceTag, Flags);
}
