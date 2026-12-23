using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Splines;

/// <summary>
/// A 3D curve through control points, open or closed (ADR-0391). It belongs to nobody: an asset (<c>SplineAsset</c>), a
/// component or a game can hold one. With fewer than two points it is valid and has no segment.
/// <para/>
/// <b>Changes</b> (ADR-0392). <see cref="Revision"/> moves with every effective change. A reader compares it once per update and
/// builds a preview while <see cref="IsEditing"/> is true, everything otherwise. It also remembers that its last build was a
/// preview, and builds everything once <see cref="IsEditing"/> is false: a session that ends without a change does not move the
/// revision. A change that alters no bit reports nothing.
/// <para/>
/// <b>Errors.</b> A refused call leaves the curve as it was: <see cref="ArgumentOutOfRangeException"/> for an index, a segment or
/// a parameter outside the curve, <see cref="ArgumentException"/> for a value that is not finite or a name that is empty
/// or taken, <see cref="InvalidOperationException"/> for a change made from <see cref="Changed"/>.
/// <para/>
/// <b>Threads.</b> Read and change a curve on the game thread only: its tables are built by the first read. A background
/// computation works on a <see cref="Clone"/>.
/// </summary>
public sealed partial class Spline
{
    private readonly List<SplinePoint> _points = new();
    private SplineInterpolation _interpolation = SplineInterpolation.CatmullRom;
    private bool _closed;
    private bool _notifying;

    /// <summary>Creates an open Catmull-Rom curve without any point.</summary>
    public Spline()
    {
    }

    /// <summary>How the points are joined; <see cref="SplineInterpolation.CatmullRom"/> by default.</summary>
    public SplineInterpolation Interpolation
    {
        get => _interpolation;
        set
        {
            ThrowIfNotifying();
            if (value is < SplineInterpolation.Linear or > SplineInterpolation.Bezier)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown spline interpolation.");
            }

            if (_interpolation != value)
            {
                _interpolation = value;
                ReportChange();
            }
        }
    }

    /// <summary>
    /// True when a last segment joins the last point to the first one. Opening the curve moves the ends of the ranges that were
    /// on that segment to the new end of the curve.
    /// </summary>
    public bool Closed
    {
        get => _closed;
        set
        {
            ThrowIfNotifying();
            if (_closed != value)
            {
                if (!value)
                {
                    MoveRangesOffTheJunction();
                }

                _closed = value;
                ReportChange();
            }
        }
    }

    public int PointCount => _points.Count;

    /// <summary>0 below two points; otherwise <see cref="PointCount"/> when closed, one less when open.</summary>
    public int SegmentCount => CountSegments(_points.Count);

    public SplinePoint GetPoint(int index)
    {
        ThrowIfNotAPoint(index);
        return _points[index];
    }

    public void SetPoint(int index, SplinePoint point)
    {
        ThrowIfNotifying();
        ThrowIfNotAPoint(index);
        ThrowIfNotFinite(point);
        if (!SameBits(_points[index], point))
        {
            _points[index] = point;
            ReportChange();
        }
    }

    /// <summary>Moves a point; its tangents, offsets from it, follow.</summary>
    public void SetPointPosition(int index, Vector3 position)
    {
        ThrowIfNotAPoint(index);
        SetPoint(index, _points[index] with { Position = position });
    }

    /// <summary>Adds a point after the last one: <see cref="InsertPoint"/> at <see cref="PointCount"/>.</summary>
    public void AddPoint(SplinePoint point) => InsertPoint(_points.Count, point);

    /// <summary>
    /// Inserts a point before the point <paramref name="index"/>, or at the end for <see cref="PointCount"/>. Between two points,
    /// and anywhere on a closed curve, the point cuts a segment: the channels give it their value at the middle of that segment,
    /// and the ranges move as if the cut were there. Beyond an end of an open curve, it takes the channel values of that end.
    /// </summary>
    public void InsertPoint(int index, SplinePoint point)
    {
        ThrowIfNotifying();
        if ((uint)index > (uint)_points.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"The spline has {_points.Count} points.");
        }

        ThrowIfNotFinite(point);
        InsertPointWithData(index, point);
        ReportChange();
    }

    /// <summary>
    /// Removes a point with its channel values. The ends of the ranges move to the segment that takes the place of the two around
    /// the point; below two points left, the ranges are removed.
    /// </summary>
    public void RemovePoint(int index)
    {
        ThrowIfNotifying();
        ThrowIfNotAPoint(index);
        RemovePointWithData(index);
        ReportChange();
    }

    /// <summary>
    /// Moves with every effective change, and with the end of an edit session that changed the curve. Compare it for equality
    /// only. Two reads at the same revision give the same content.
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>True while an edit session is open.</summary>
    public bool IsEditing => EditSession != null;

    /// <summary>
    /// Raised after each effective change, once the curve is up to date, possibly several times per frame: raise a flag there,
    /// do not rebuild. A handler that changes the curve gets an <see cref="InvalidOperationException"/>. Every handler is called
    /// even if one throws; the caller of the change then gets the exception, or an <see cref="AggregateException"/> for several.
    /// The curve keeps its
    /// handlers alive until they unsubscribe; comparing <see cref="Revision"/> avoids that.
    /// </summary>
    public event SplineChangedHandler Changed;

    internal SplineEditSession EditSession { get; private set; }

    /// <summary>
    /// Opens an edit session: until it ends, the curve is <see cref="IsEditing"/> and its changes are previews. Use it with
    /// <c>using</c>, or end it with the gesture: a session left open refuses every later one.
    /// </summary>
    /// <exception cref="InvalidOperationException">A session is already open, or the call comes from <see cref="Changed"/>.</exception>
    public SplineEditSession BeginEdit()
    {
        ThrowIfNotifying();
        if (EditSession != null)
        {
            throw new InvalidOperationException("An edit session is already open on this spline.");
        }

        EditSession = new SplineEditSession(this);
        return EditSession;
    }

    internal void EndEdit(SplineEditSession session, bool cancel)
    {
        ThrowIfNotifying();
        EditSession = null;
        if (!session.HasChanges)
        {
            return;
        }

        if (cancel)
        {
            CopyContent(session.Origin);
        }

        Notify(cancel ? SplineChangeKind.Cancelled : SplineChangeKind.Committed);
    }

    /// <summary>A curve with the same content that shares nothing with this one: no handler, no session.</summary>
    public Spline Clone()
    {
        var clone = new Spline();
        clone.CopyContent(this);
        return clone;
    }

    /// <summary>Takes the content of <paramref name="other"/> as a single change, or none when it is already the same.</summary>
    public void CopyFrom(Spline other)
    {
        ArgumentNullException.ThrowIfNull(other);
        ThrowIfNotifying();
        if (!ContentEquals(other))
        {
            CopyContent(other);
            ReportChange();
        }
    }

    /// <summary>True when both curves hold the same content bit for bit: 0 and -0 are different.</summary>
    public bool ContentEquals(Spline other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (_interpolation != other._interpolation || _closed != other._closed || _points.Count != other._points.Count)
        {
            return false;
        }

        for (int i = 0; i < _points.Count; i++)
        {
            if (!SameBits(_points[i], other._points[i]))
            {
                return false;
            }
        }

        return DataEquals(other);
    }

    // Reports nothing: the callers do.
    private void CopyContent(Spline other)
    {
        _interpolation = other._interpolation;
        _closed = other._closed;
        _points.Clear();
        _points.AddRange(other._points);
        CopyData(other);
    }

    private int CountSegments(int pointCount)
        => pointCount < 2 ? 0 : _closed ? pointCount : pointCount - 1;

    // The four points that shape a segment. At the ends of an open curve, the missing neighbour is the end point itself.
    private void GetSegmentPoints(int segment, out int previous, out int start, out int end, out int next)
    {
        int count = _points.Count;
        start = segment;
        if (_closed)
        {
            previous = (segment + count - 1) % count;
            end = (segment + 1) % count;
            next = (segment + 2) % count;
        }
        else
        {
            previous = Math.Max(segment - 1, 0);
            end = segment + 1;
            next = Math.Min(segment + 2, count - 1);
        }
    }

    private void ReportChange()
    {
        if (EditSession != null)
        {
            EditSession.HasChanges = true;
        }

        Notify(EditSession != null ? SplineChangeKind.Preview : SplineChangeKind.Committed);
    }

    private void Notify(SplineChangeKind kind)
    {
        unchecked
        {
            Revision++;
        }

        var handler = Changed;
        if (handler == null)
        {
            return;
        }

        var errors = new SplineHandlerErrors();
        _notifying = true;
        foreach (var single in Delegate.EnumerateInvocationList(handler))
        {
            try
            {
                single(this, kind);
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }
        }

        _notifying = false;
        errors.ThrowIfAny();
    }

    private void ThrowIfNotifying()
    {
        if (_notifying)
        {
            throw new InvalidOperationException("A spline cannot be changed from its Changed event.");
        }
    }

    private void ThrowIfNotAPoint(int index, string parameterName = "index")
        => ThrowIfNotAnItem(index, _points.Count, parameterName, "points");

    private static void ThrowIfNotFinite(in SplinePoint point)
    {
        if (!IsFinite(point.Position) || !IsFinite(point.TangentIn) || !IsFinite(point.TangentOut))
        {
            throw new ArgumentException($"A spline point must be finite, given {point}.", nameof(point));
        }
    }

    private static bool IsFinite(Vector3 value)
        => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    private static bool SameBits(in SplinePoint left, in SplinePoint right)
        => SameBits(left.Position, right.Position)
           && SameBits(left.TangentIn, right.TangentIn)
           && SameBits(left.TangentOut, right.TangentOut);

    private static bool SameBits(Vector3 left, Vector3 right)
        => SameBits(left.X, right.X) && SameBits(left.Y, right.Y) && SameBits(left.Z, right.Z);

    private static bool SameBits(float left, float right)
        => BitConverter.SingleToInt32Bits(left) == BitConverter.SingleToInt32Bits(right);
}
