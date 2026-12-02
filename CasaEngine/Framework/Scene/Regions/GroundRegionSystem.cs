using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Regions;

/// <summary>
/// The ground regions of a world (<see cref="Scene.World.World.GroundRegions"/>): polygons a game adds at run time and asks
/// about. The regions are kept in the order they were added, which is the order of every query. Like
/// <see cref="Scene.World.World.SegmentTriggers"/> it works with any collision field, or none, is not serialized, and
/// <c>World.Clear</c> empties it.
/// </summary>
public sealed class GroundRegionSystem
{
    /// <summary>Distance, in the plane of a region, under which a point counts as on an edge of the polygon.</summary>
    private const float BorderTolerance = 1e-5f;

    private readonly List<GroundRegion> _regions = [];
    private long _nextOrder;

    /// <summary>The regions, in the order they were added. Not to be changed while iterating.</summary>
    public IReadOnlyList<GroundRegion> Regions => _regions;

    public int Count => _regions.Count;

    public bool Contains(int id) => FindIndex(id) >= 0;

    public bool TryGet(int id, out GroundRegion region)
    {
        var index = FindIndex(id);
        region = index >= 0 ? _regions[index] : null;
        return index >= 0;
    }

    /// <summary>Adds a region after the others. The vertices are copied.</summary>
    /// <param name="id">Identifier of the region, unique in the system.</param>
    /// <param name="vertices">Corners of a simple polygon, in world coordinates, three at least, each coordinate finite.</param>
    /// <param name="up">Axis the polygon is flat against, finite and not zero; it is normalized.</param>
    /// <param name="active">Whether the region is considered.</param>
    /// <exception cref="ArgumentNullException"><paramref name="vertices"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There are fewer than three vertices, a coordinate is not finite, or the axis
    /// is zero or not finite.</exception>
    /// <exception cref="ArgumentException">The id is already used by a region.</exception>
    public GroundRegion Add(int id, IReadOnlyList<Vector3> vertices, Vector3 up, bool active = true)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        if (vertices.Count < 3)
        {
            throw new ArgumentOutOfRangeException(nameof(vertices), vertices.Count, $"Region {id}: a region needs at least 3 vertices.");
        }

        var copy = new Vector3[vertices.Count];
        for (var i = 0; i < copy.Length; i++)
        {
            var vertex = vertices[i];
            if (!IsFinite(vertex))
            {
                throw new ArgumentOutOfRangeException(nameof(vertices), vertex, $"Region {id}: vertex {i} is not finite.");
            }

            copy[i] = vertex;
        }

        if (!IsFinite(up) || up.LengthSquared() == 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(up), up, $"Region {id}: the up axis must be finite and not zero.");
        }

        if (FindIndex(id) >= 0)
        {
            throw new ArgumentException($"Region {id} already exists.", nameof(id));
        }

        var region = new GroundRegion(id, copy, Vector3.Normalize(up), active, _nextOrder++);
        _regions.Add(region);
        return region;
    }

    /// <summary>Removes a region. Returns false when there is none with this id.</summary>
    public bool Remove(int id)
    {
        var index = FindIndex(id);
        if (index < 0)
        {
            return false;
        }

        _regions.RemoveAt(index);
        return true;
    }

    /// <exception cref="ArgumentException">No region has this id.</exception>
    public void SetActive(int id, bool active)
    {
        var index = FindIndex(id);
        if (index < 0)
        {
            throw new ArgumentException($"No region has the id {id}.", nameof(id));
        }

        _regions[index].Active = active;
    }

    /// <summary>Removes every region.</summary>
    public void Clear()
    {
        _regions.Clear();
    }

    /// <summary>
    /// Whether <paramref name="point"/>, projected on the plane perpendicular to <see cref="GroundRegion.Up"/>, is inside the
    /// polygon of <paramref name="region"/>. The border counts as inside (within 1e-5 in the plane); the height of the point and
    /// <see cref="GroundRegion.Active"/> are ignored. A polygon that crosses itself is read with the even-odd rule. No allocation.
    /// </summary>
    public static bool Contains(GroundRegion region, Vector3 point)
    {
        ArgumentNullException.ThrowIfNull(region);
        var p = region.Project(point);
        var count = region.VertexCount;
        var inside = false;
        var previous = region.ProjectedVertex(count - 1);
        for (var i = 0; i < count; i++)
        {
            var current = region.ProjectedVertex(i);
            if (IsOnSegment(previous, current, p))
            {
                return true;
            }

            if ((current.Y > p.Y) != (previous.Y > p.Y)
                && p.X < (previous.X - current.X) * (p.Y - current.Y) / (previous.Y - current.Y) + current.X)
            {
                inside = !inside;
            }

            previous = current;
        }

        return inside;
    }

    /// <summary>
    /// The first active region, in the order they were added, that contains <paramref name="position"/> (see
    /// <see cref="Contains(GroundRegion, Vector3)"/>). No allocation.
    /// </summary>
    /// <returns>Whether there is one.</returns>
    public bool TryFindFirstContaining(Vector3 position, out GroundRegion region)
    {
        for (var i = 0; i < _regions.Count; i++)
        {
            var candidate = _regions[i];
            if (candidate.Active && Contains(candidate, position))
            {
                region = candidate;
                return true;
            }
        }

        region = null;
        return false;
    }

    private static bool IsOnSegment(Vector2 a, Vector2 b, Vector2 p)
    {
        var edge = b - a;
        var lengthSquared = edge.LengthSquared();
        var t = lengthSquared > 0f ? Vector2.Dot(p - a, edge) / lengthSquared : 0f;
        t = Math.Clamp(t, 0f, 1f);
        var foot = a + edge * t;
        return Vector2.DistanceSquared(p, foot) <= BorderTolerance * BorderTolerance;
    }

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    private int FindIndex(int id)
    {
        for (var i = 0; i < _regions.Count; i++)
        {
            if (_regions[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}
