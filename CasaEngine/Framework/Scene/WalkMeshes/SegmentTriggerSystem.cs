using System.Collections.Frozen;
using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.WalkMeshes;

/// <summary>
/// A trigger segment of a world: a line that a game reads walking characters against. It has no collision effect of its own.
/// Created by <see cref="SegmentTriggerSystem.Add(int, Vector3, Vector3, string, bool, bool, IReadOnlyDictionary{string, string})"/>;
/// its geometry and flags change only through the system, which keeps the segments ordered and valid.
/// </summary>
public sealed class SegmentTrigger
{
    internal SegmentTrigger(
        int id, Vector3 start, Vector3 end, string kind, bool active, bool noSlide, IReadOnlyDictionary<string, string> properties)
    {
        Id = id;
        Start = start;
        End = end;
        Kind = kind;
        Active = active;
        NoSlide = noSlide;
        Properties = properties;
    }

    public int Id { get; }

    public Vector3 Start { get; internal set; }

    public Vector3 End { get; internal set; }

    /// <summary>Free text chosen by the game, empty when absent.</summary>
    public string Kind { get; }

    /// <summary>True when the segment is evaluated.</summary>
    public bool Active { get; internal set; }

    /// <summary>True when a walker must not slide along the segment.</summary>
    public bool NoSlide { get; internal set; }

    public IReadOnlyDictionary<string, string> Properties { get; }
}

/// <summary>
/// The trigger segments and named points of a world (<see cref="Scene.World.World.SegmentTriggers"/>): the segments and points
/// of a loaded walk mesh (<c>WalkMeshComponent</c>) and the ones a game adds at run time. This holds the data and its
/// edits; the segments are kept ordered by increasing id, the order every evaluation follows.
/// Like <see cref="Scene.World.World.CollisionField"/> it is not serialized: <c>World.Clear</c> empties it,
/// <c>World.ClearEntities</c> leaves it, and the component that loaded an item removes it when it leaves the world.
/// </summary>
public sealed class SegmentTriggerSystem
{
    private static readonly Color ActiveColor = new(0, 220, 255);
    private static readonly Color NoSlideColor = new(255, 0, 255);
    private static readonly Color InactiveColor = new(90, 90, 90);

    private readonly List<SegmentTrigger> _segments = [];
    private readonly List<WalkMeshPoint> _points = [];

    /// <summary>The segments, by increasing id. Not to be changed while iterating.</summary>
    public IReadOnlyList<SegmentTrigger> Segments => _segments;

    /// <summary>The points, by increasing id.</summary>
    public IReadOnlyList<WalkMeshPoint> Points => _points;

    public bool ContainsSegment(int id) => FindSegment(id) >= 0;

    public bool ContainsPoint(int id) => FindPoint(id) >= 0;

    public bool TryGetSegment(int id, out SegmentTrigger segment)
    {
        var index = FindSegment(id);
        segment = index >= 0 ? _segments[index] : null;
        return index >= 0;
    }

    public bool TryGetPoint(int id, out WalkMeshPoint point)
    {
        var index = FindPoint(id);
        point = index >= 0 ? _points[index] : null;
        return index >= 0;
    }

    /// <summary>Adds a segment of a walk mesh asset, with its own <c>active</c> and <c>no_slide</c>.</summary>
    public SegmentTrigger Add(WalkMeshSegment segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        return Add(segment.Id, segment.Start, segment.End, segment.Kind, segment.Active, segment.NoSlide, segment.Properties);
    }

    /// <summary>Adds a segment.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="id"/> is negative.</exception>
    /// <exception cref="ArgumentException">The id is already used by a segment, or the two ends are the same point.</exception>
    public SegmentTrigger Add(
        int id, Vector3 start, Vector3 end, string kind = "", bool active = true, bool noSlide = false,
        IReadOnlyDictionary<string, string> properties = null)
    {
        if (id < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, "A segment id must be at least 0.");
        }

        if (start == end)
        {
            throw new ArgumentException($"Segment {id}: the two ends are the same point.", nameof(end));
        }

        var index = FindSegment(id);
        if (index >= 0)
        {
            throw new ArgumentException($"Segment {id} already exists.", nameof(id));
        }

        var segment = new SegmentTrigger(
            id, start, end, kind ?? string.Empty, active, noSlide,
            properties ?? FrozenDictionary<string, string>.Empty);
        _segments.Insert(~index, segment);
        return segment;
    }

    /// <summary>Moves a segment to new ends.</summary>
    /// <exception cref="ArgumentException">No segment has this id, or the two ends are the same point.</exception>
    public void Move(int id, Vector3 start, Vector3 end)
    {
        var segment = GetSegment(id);
        if (start == end)
        {
            throw new ArgumentException($"Segment {id}: the two ends are the same point.", nameof(end));
        }

        segment.Start = start;
        segment.End = end;
    }

    public void SetActive(int id, bool active) => GetSegment(id).Active = active;

    public void SetNoSlide(int id, bool noSlide) => GetSegment(id).NoSlide = noSlide;

    /// <summary>Removes a segment. Returns false when there is none with this id.</summary>
    public bool Remove(int id)
    {
        var index = FindSegment(id);
        if (index < 0)
        {
            return false;
        }

        _segments.RemoveAt(index);
        return true;
    }

    /// <summary>Adds a named point of a walk mesh asset.</summary>
    /// <exception cref="ArgumentException">The id is already used by a point.</exception>
    public void AddPoint(WalkMeshPoint point)
    {
        ArgumentNullException.ThrowIfNull(point);
        var index = FindPoint(point.Id);
        if (index >= 0)
        {
            throw new ArgumentException($"Point {point.Id} already exists.", nameof(point));
        }

        _points.Insert(~index, point);
    }

    /// <summary>Removes a point. Returns false when there is none with this id.</summary>
    public bool RemovePoint(int id)
    {
        var index = FindPoint(id);
        if (index < 0)
        {
            return false;
        }

        _points.RemoveAt(index);
        return true;
    }

    /// <summary>Removes every segment and every point.</summary>
    public void Clear()
    {
        _segments.Clear();
        _points.Clear();
    }

    /// <summary>
    /// Draws the segments with <paramref name="drawer"/>: cyan when active, magenta when active without sliding, grey when
    /// inactive. No allocation.
    /// </summary>
    public void DrawDebug(IPhysicsDebugDrawer drawer)
    {
        for (var i = 0; i < _segments.Count; i++)
        {
            var segment = _segments[i];
            var from = segment.Start;
            var to = segment.End;
            var color = !segment.Active ? InactiveColor : segment.NoSlide ? NoSlideColor : ActiveColor;
            drawer.DrawLine(ref from, ref to, color);
        }
    }

    private SegmentTrigger GetSegment(int id)
    {
        var index = FindSegment(id);
        if (index < 0)
        {
            throw new ArgumentException($"No segment has the id {id}.", nameof(id));
        }

        return _segments[index];
    }

    /// <summary>Index of the segment, or the complement of the index where it would be inserted.</summary>
    private int FindSegment(int id)
    {
        var low = 0;
        var high = _segments.Count - 1;
        while (low <= high)
        {
            var middle = low + ((high - low) >> 1);
            var value = _segments[middle].Id;
            if (value == id)
            {
                return middle;
            }

            if (value < id)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return ~low;
    }

    private int FindPoint(int id)
    {
        var low = 0;
        var high = _points.Count - 1;
        while (low <= high)
        {
            var middle = low + ((high - low) >> 1);
            var value = _points[middle].Id;
            if (value == id)
            {
                return middle;
            }

            if (value < id)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return ~low;
    }
}
