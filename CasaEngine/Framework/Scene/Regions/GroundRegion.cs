using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Regions;

/// <summary>
/// A polygonal region of the ground of a world: a simple polygon, convex or not, given by its vertices in world coordinates and
/// an up axis. A point is inside when its projection on the plane perpendicular to the up axis is inside the projection of the
/// polygon, the border included; the height of the point is ignored. Created by <see cref="GroundRegionSystem.Add"/>; the
/// geometry never changes, only <see cref="Active"/> does, through the system.
/// </summary>
public sealed class GroundRegion
{
    private readonly Vector3[] _vertices;
    private readonly Vector2[] _projected;

    internal GroundRegion(int id, Vector3[] vertices, Vector3 up, bool active, long order)
    {
        Id = id;
        _vertices = vertices;
        Up = up;
        Active = active;
        Order = order;

        BuildBasis(up, out var axisU, out var axisV);
        AxisU = axisU;
        AxisV = axisV;
        _projected = new Vector2[vertices.Length];
        for (var i = 0; i < vertices.Length; i++)
        {
            _projected[i] = Project(vertices[i]);
        }
    }

    public int Id { get; }

    /// <summary>The vertices, in world coordinates, in the order given when the region was added.</summary>
    public IReadOnlyList<Vector3> Vertices => _vertices;

    /// <summary>Unit vector the polygon is flat against: the points are projected on the plane perpendicular to it.</summary>
    public Vector3 Up { get; }

    /// <summary>True when the region is considered by the queries and the events of <see cref="GroundRegionSystem"/>.</summary>
    public bool Active { get; internal set; }

    /// <summary>Rank of the addition in its system; the order of the regions, kept by a region that was removed.</summary>
    internal long Order { get; }

    internal Vector3 AxisU { get; }

    internal Vector3 AxisV { get; }

    internal int VertexCount => _projected.Length;

    internal Vector2 ProjectedVertex(int index) => _projected[index];

    internal Vector3 Vertex(int index) => _vertices[index];

    internal Vector2 Project(in Vector3 point) => new(Vector3.Dot(point, AxisU), Vector3.Dot(point, AxisV));

    /// <summary>Two unit vectors, perpendicular to each other and to <paramref name="up"/>.</summary>
    private static void BuildBasis(Vector3 up, out Vector3 axisU, out Vector3 axisV)
    {
        var reference = MathF.Abs(up.X) <= MathF.Abs(up.Y) && MathF.Abs(up.X) <= MathF.Abs(up.Z)
            ? Vector3.UnitX
            : MathF.Abs(up.Y) <= MathF.Abs(up.Z) ? Vector3.UnitY : Vector3.UnitZ;
        axisU = Vector3.Normalize(Vector3.Cross(up, reference));
        axisV = Vector3.Cross(up, axisU);
    }
}
