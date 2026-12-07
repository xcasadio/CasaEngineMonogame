using System.Collections.Frozen;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities.Components;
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
/// of a loaded collision mesh (<c>CollisionMeshComponent</c>) and the ones a game adds at run time. This holds the data and its
/// edits; the segments are kept ordered by increasing id, the order every evaluation follows. It also raises the events of the
/// segments for the walking characters (<see cref="EventRaised"/>, see <see cref="Evaluate"/>).
/// Like <see cref="Scene.World.World.CollisionField"/> it is not serialized: <c>World.Clear</c> empties it,
/// <c>World.ClearEntities</c> leaves it, and the component that loaded an item removes it in its OnDisable (ADR-0257).
/// </summary>
public sealed class SegmentTriggerSystem
{
    private static readonly Color ActiveColor = new(0, 220, 255);
    private static readonly Color NoSlideColor = new(255, 0, 255);
    private static readonly Color InactiveColor = new(90, 90, 90);

    private readonly List<SegmentTrigger> _segments = [];
    private readonly List<CollisionMeshPoint> _points = [];
    private readonly List<SegmentEvent> _pendingEvents = new(16);
    private float _facingHalfAngle = MathF.PI / 2f;

    /// <summary>
    /// Raised, once per event and with no allocation, by <see cref="Evaluate"/>: in the order of the characters of the motion
    /// system, then of the segment ids, then <see cref="SegmentEventKind"/>. A handler can change the segments (add, move,
    /// remove, activate): the events of an evaluation are all computed before the first one is raised, and the changes apply
    /// from the next evaluation.
    /// </summary>
    public event Action<SegmentEvent> EventRaised;

    /// <summary>
    /// Half angle, in radians, of the cone in which the heading of a character must point toward a touched segment for
    /// <see cref="SegmentEventKind.Facing"/>. From 0 to pi, default pi / 2 (90 degrees).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not in [0, pi].</exception>
    public float FacingHalfAngle
    {
        get => _facingHalfAngle;
        set
        {
            if (!(value >= 0f && value <= MathF.PI))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The facing half angle must be in [0, pi].");
            }

            _facingHalfAngle = value;
        }
    }

    /// <summary>The segments, by increasing id. Not to be changed while iterating.</summary>
    public IReadOnlyList<SegmentTrigger> Segments => _segments;

    /// <summary>The points, by increasing id.</summary>
    public IReadOnlyList<CollisionMeshPoint> Points => _points;

    public bool ContainsSegment(int id) => FindSegment(id) >= 0;

    public bool ContainsPoint(int id) => FindPoint(id) >= 0;

    public bool TryGetSegment(int id, out SegmentTrigger segment)
    {
        var index = FindSegment(id);
        segment = index >= 0 ? _segments[index] : null;
        return index >= 0;
    }

    public bool TryGetPoint(int id, out CollisionMeshPoint point)
    {
        var index = FindPoint(id);
        point = index >= 0 ? _points[index] : null;
        return index >= 0;
    }

    /// <summary>Adds a segment of a collision mesh, with its own <c>active</c> and <c>no_slide</c>.</summary>
    public SegmentTrigger Add(CollisionMeshSegment segment)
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

    /// <summary>Adds a named point of a collision mesh.</summary>
    /// <exception cref="ArgumentException">The id is already used by a point.</exception>
    public void AddPoint(CollisionMeshPoint point)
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
    /// Evaluates the active segments against the characters whose controller has
    /// <see cref="CharacterControllerSettings.RaisesSegmentEvents"/> and ran a step on a walk mesh, then raises the events.
    /// Called by the motion system once per step, right after the controllers were updated.
    /// </summary>
    /// <remarks>
    /// All the geometry is in the horizontal plane of the walk mesh. A segment is <b>touched</b> by a character when the
    /// perpendicular from the position <b>before the step</b> falls on the segment (its ends included; a segment with no
    /// horizontal extent is never touched) and is shorter than <see cref="CharacterControllerSettings.Radius"/>. The step is then
    /// <see cref="SegmentEventKind.Crossed"/> when the line of the segment separates the position before the step from the last
    /// point the step tried to reach, even a step that was refused. A point on the line counts as the positive side of
    /// <c>cross(end - start, point - start)</c>, so that a crossing is reported once whether or not the character stops
    /// exactly on the line. <see cref="SegmentEventKind.Facing"/> means the angle between the heading of the character
    /// (<see cref="CharacterControllerComponent.CurrentHeading"/>, in the sense of the heading of the field) and the vector from the position to the foot of the
    /// perpendicular is at most <see cref="FacingHalfAngle"/>; a position on the segment faces it. A touched segment that has
    /// <see cref="SegmentTrigger.NoSlide"/> limits the next step of the character to two deflection passes. A character that ran
    /// no step (disabled, no triangle) is left alone, its touches kept.
    /// </remarks>
    internal void Evaluate(List<CharacterControllerComponent> controllers)
    {
        _pendingEvents.Clear();
        for (var i = 0; i < controllers.Count; i++)
        {
            var controller = controllers[i];
            if (!controller.Settings.RaisesSegmentEvents || !controller.TryGetWalkMeshAxes(out var axisA, out var axisB, out var walkMesh))
            {
                controller.SegmentTouches.Clear();
                continue;
            }

            if (controller.SegmentStepValid)
            {
                EvaluateController(controller, axisA, axisB, walkMesh);
            }
        }

        for (var i = 0; i < _pendingEvents.Count; i++)
        {
            EventRaised?.Invoke(_pendingEvents[i]);
        }

        _pendingEvents.Clear();
    }

    private void EvaluateController(CharacterControllerComponent controller, Vector3 axisA, Vector3 axisB, TriangleMeshCollisionField walkMesh)
    {
        var start = controller.SegmentStepStart;
        var candidate = controller.SegmentStepCandidate;
        var startA = Vector3.Dot(start, axisA);
        var startB = Vector3.Dot(start, axisB);
        var candidateA = Vector3.Dot(candidate, axisA);
        var candidateB = Vector3.Dot(candidate, axisB);
        var radius = controller.Settings.Radius;
        var radiusSquared = radius * radius;
        var heading = controller.CurrentHeading;
        walkMesh.GetHeadingDirection(heading, out var headingA, out var headingB);
        var cosHalfAngle = MathF.Cos(_facingHalfAngle);

        var previous = controller.SegmentTouches;
        var touches = controller.SegmentTouchesNext;
        touches.Clear();
        var previousIndex = 0;

        for (var i = 0; i < _segments.Count; i++)
        {
            var segment = _segments[i];
            while (previousIndex < previous.Count && previous[previousIndex].Id < segment.Id)
            {
                _pendingEvents.Add(new SegmentEvent(SegmentEventKind.TouchEnd, previous[previousIndex], controller));
                previousIndex++;
            }

            var wasTouched = previousIndex < previous.Count && previous[previousIndex].Id == segment.Id;
            if (wasTouched)
            {
                previousIndex++;
            }

            var touched = false;
            var crossed = false;
            var facing = false;
            if (segment.Active)
            {
                var fromA = Vector3.Dot(segment.Start, axisA);
                var fromB = Vector3.Dot(segment.Start, axisB);
                var directionA = Vector3.Dot(segment.End, axisA) - fromA;
                var directionB = Vector3.Dot(segment.End, axisB) - fromB;
                var lengthSquared = directionA * directionA + directionB * directionB;
                if (lengthSquared > 0f)
                {
                    var t = ((startA - fromA) * directionA + (startB - fromB) * directionB) / lengthSquared;
                    if (t >= 0f && t <= 1f)
                    {
                        var toFootA = fromA + t * directionA - startA;
                        var toFootB = fromB + t * directionB - startB;
                        var distanceSquared = toFootA * toFootA + toFootB * toFootB;
                        if (distanceSquared < radiusSquared)
                        {
                            touched = true;
                            var sideBefore = directionA * (startB - fromB) - directionB * (startA - fromA);
                            var sideAfter = directionA * (candidateB - fromB) - directionB * (candidateA - fromA);
                            crossed = (sideBefore >= 0f) != (sideAfter >= 0f);
                            facing = toFootA * headingA + toFootB * headingB >= cosHalfAngle * MathF.Sqrt(distanceSquared);
                        }
                    }
                }
            }

            if (crossed)
            {
                _pendingEvents.Add(new SegmentEvent(SegmentEventKind.Crossed, segment, controller));
            }

            if (touched)
            {
                touches.Add(segment);
                if (!wasTouched)
                {
                    _pendingEvents.Add(new SegmentEvent(SegmentEventKind.TouchBegin, segment, controller));
                }

                _pendingEvents.Add(new SegmentEvent(SegmentEventKind.Touching, segment, controller));
                if (facing)
                {
                    _pendingEvents.Add(new SegmentEvent(SegmentEventKind.Facing, segment, controller));
                }

                if (segment.NoSlide)
                {
                    controller.LimitNextStepPasses();
                }
            }
            else if (wasTouched)
            {
                _pendingEvents.Add(new SegmentEvent(SegmentEventKind.TouchEnd, segment, controller));
            }
        }

        while (previousIndex < previous.Count)
        {
            _pendingEvents.Add(new SegmentEvent(SegmentEventKind.TouchEnd, previous[previousIndex], controller));
            previousIndex++;
        }

        previous.Clear();
        for (var i = 0; i < touches.Count; i++)
        {
            previous.Add(touches[i]);
        }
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
