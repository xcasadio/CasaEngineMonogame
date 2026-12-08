using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities.Components;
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

    private static readonly Color ActiveColor = new(255, 220, 0);
    private static readonly Color InactiveColor = new(110, 110, 110);

    private readonly List<GroundRegion> _regions = [];
    private readonly List<GroundRegionEvent> _pendingEvents = new(16);
    private long _nextOrder;

    /// <summary>
    /// Raised, once per event and with no allocation, by the evaluation of the motion system (see <see cref="Evaluate"/>): in
    /// the order of the characters of the motion system, then for each one the exits, the entries and the presences, each in the
    /// order of addition of the regions. A handler can change the regions (add, remove, activate): the events of an evaluation
    /// are all computed before the first one is raised, and the changes apply from the next evaluation.
    /// </summary>
    public event Action<GroundRegionEvent> EventRaised;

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

    /// <summary>
    /// Evaluates the active regions against the characters whose controller has
    /// <see cref="CharacterControllerSettings.RaisesRegionEvents"/>, then raises the events. Called by the motion system once
    /// per step, right after <see cref="Scene.World.World.SegmentTriggers"/>.
    /// </summary>
    /// <remarks>
    /// A character is in a region when the position of its root is in an active region (see <see cref="Contains"/>), whatever the
    /// collision field of the world. For each character, in the order of the motion system, the events are: the exits (regions it
    /// was in at the previous evaluation and is not in now: moved out, made inactive, or removed), then the entries, then the
    /// presences (every region it is in, the ones just entered included), each group in the order the regions were added; a
    /// removed region keeps the place it had. A controller without the setting has its memberships emptied, without event, and
    /// a character with no owner or no root is left alone.
    /// </remarks>
    internal void Evaluate(List<CharacterControllerComponent> controllers)
    {
        _pendingEvents.Clear();
        for (var i = 0; i < controllers.Count; i++)
        {
            var controller = controllers[i];
            if (!controller.Settings.RaisesRegionEvents)
            {
                controller.GroundRegionMemberships.Clear();
                continue;
            }

            var root = controller.Owner?.RootComponent;
            if (root == null)
            {
                continue;
            }

            EvaluateController(controller, root.Position);
        }

        for (var i = 0; i < _pendingEvents.Count; i++)
        {
            EventRaised?.Invoke(_pendingEvents[i]);
        }

        _pendingEvents.Clear();
    }

    /// <summary>
    /// Sets the memberships of <paramref name="controller"/> to the active regions that contain <paramref name="position"/>, with
    /// no event: what a group shift does (ADR-0290), so that the next evaluation reports no entry and no exit for the move.
    /// A controller without <see cref="CharacterControllerSettings.RaisesRegionEvents"/> has its memberships emptied.
    /// </summary>
    internal void RefreshMemberships(CharacterControllerComponent controller, Vector3 position)
    {
        var memberships = controller.GroundRegionMemberships;
        memberships.Clear();
        if (!controller.Settings.RaisesRegionEvents)
        {
            return;
        }

        for (var i = 0; i < _regions.Count; i++)
        {
            var region = _regions[i];
            if (region.Active && Contains(region, position))
            {
                memberships.Add(region);
            }
        }
    }

    private void EvaluateController(CharacterControllerComponent controller, Vector3 position)
    {
        var previous = controller.GroundRegionMemberships;
        var current = controller.GroundRegionMembershipsNext;
        current.Clear();
        for (var i = 0; i < _regions.Count; i++)
        {
            var region = _regions[i];
            if (region.Active && Contains(region, position))
            {
                current.Add(region);
            }
        }

        //  Both lists are by increasing order of addition: a merge finds the exits, then the entries.
        var previousIndex = 0;
        var currentIndex = 0;
        while (previousIndex < previous.Count)
        {
            var region = previous[previousIndex];
            while (currentIndex < current.Count && current[currentIndex].Order < region.Order)
            {
                currentIndex++;
            }

            if (currentIndex < current.Count && current[currentIndex].Order == region.Order)
            {
                currentIndex++;
            }
            else
            {
                _pendingEvents.Add(new GroundRegionEvent(GroundRegionEventKind.Exited, region, controller));
            }

            previousIndex++;
        }

        previousIndex = 0;
        for (var i = 0; i < current.Count; i++)
        {
            var region = current[i];
            while (previousIndex < previous.Count && previous[previousIndex].Order < region.Order)
            {
                previousIndex++;
            }

            if (previousIndex >= previous.Count || previous[previousIndex].Order != region.Order)
            {
                _pendingEvents.Add(new GroundRegionEvent(GroundRegionEventKind.Entered, region, controller));
            }
        }

        for (var i = 0; i < current.Count; i++)
        {
            _pendingEvents.Add(new GroundRegionEvent(GroundRegionEventKind.Inside, current[i], controller));
        }

        previous.Clear();
        for (var i = 0; i < current.Count; i++)
        {
            previous.Add(current[i]);
        }
    }

    /// <summary>
    /// Draws the outline of every region with <paramref name="drawer"/>, one line per edge, closing the polygon: yellow when
    /// active, grey when inactive. Whatever the collision field of the world. No allocation.
    /// </summary>
    public void DrawDebug(IPhysicsDebugDrawer drawer)
    {
        for (var i = 0; i < _regions.Count; i++)
        {
            var region = _regions[i];
            var color = region.Active ? ActiveColor : InactiveColor;
            var count = region.VertexCount;
            var from = region.Vertex(count - 1);
            for (var j = 0; j < count; j++)
            {
                var to = region.Vertex(j);
                drawer.DrawLine(ref from, ref to, color);
                from = to;
            }
        }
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
