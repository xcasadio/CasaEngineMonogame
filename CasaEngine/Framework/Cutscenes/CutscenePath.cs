using System;
using System.Collections.Generic;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The place and heading of the entity of a <see cref="FollowPathCutsceneActionData"/> as a function of the time since the start
/// of the action (ADR-0638): on the first point before its time, on the last one from its time on, and exactly on each point at
/// its time. Filled once with <see cref="SetPoints"/>; reading it allocates nothing.
/// <para/>
/// With <see cref="FollowPathShape.Linear"/> and <see cref="FollowPathEase.None"/> the position is linear between two points.
/// <see cref="FollowPathShape.Smooth"/> joins the points with a centripetal Catmull-Rom curve in the horizontal plane, its
/// height staying between those of the two points of each segment. With a smooth shape or an ease, the distance along the path is
/// a monotone cubic of the time through every point: the speed does not jump and the entity never goes back.
/// <para/>
/// Points that <see cref="CutsceneValidator"/> refuses are still read without an exception, for a tool that shows them: a time
/// that is not finite or goes back counts as that of the point before it, a position that is not finite as that of the point
/// before it, and two points at the same time are a jump.
/// </summary>
public sealed class CutscenePath
{
    // Points closer than this are one place, where the entity waits.
    private const float SamePlaceSquared = 1e-10f;

    // A segment with a shorter horizontal length is vertical.
    private const double VerticalLength = 1e-5;

    // The cells of the heading table: this many a second, and at least and at most this many between two points.
    private const double HeadingCellsPerSecond = 120.0;
    private const int MinimumCells = 4;
    private const int MaximumCells = 512;

    // A turn this close to a half turn is taken the positive way, whatever the rounding says.
    private const double HalfTurnTolerance = 1e-3;

    private float[] _times = Array.Empty<float>();
    private Vector3[] _positions = Array.Empty<Vector3>();

    // Per point: the node of the curve it stands on, the distance from the start, and the slope of distance against time.
    private int[] _nodes = Array.Empty<int>();
    private double[] _distances = Array.Empty<double>();
    private double[] _speeds = Array.Empty<double>();

    // The curve of a smooth path: one point for each place, consecutive points at the same place being one.
    private readonly Spline _curve = new() { Interpolation = SplineInterpolation.Bezier };
    private Vector3[] _places = Array.Empty<Vector3>();
    private double[] _knots = Array.Empty<double>();

    // The heading, constant on each cell of time: its start, its unwrapped angle and the integral of the angle before it.
    private double[] _cellStarts = Array.Empty<double>();
    private double[] _cellAngles = Array.Empty<double>();
    private double[] _cellSums = Array.Empty<double>();
    private int _cells;

    private FollowPathShape _shape;
    private float _turnSeconds;
    private bool _timed;
    private Vector3 _up = Vector3.Up;
    private Vector3 _east = Vector3.Right;
    private Vector3 _north = Vector3.Forward;

    /// <summary>The number of points.</summary>
    public int Count { get; private set; }

    /// <summary>The time of the first point, 0 without points.</summary>
    public float StartSeconds => Count == 0 ? 0f : _times[0];

    /// <summary>The time of the last point, 0 without points.</summary>
    public float EndSeconds => Count == 0 ? 0f : _times[Count - 1];

    /// <summary>
    /// Takes the times and positions of <paramref name="points"/>, and the way they are joined. <paramref name="up"/> is the
    /// vertical axis of the world, <see cref="Vector3.Up"/> when zero. <paramref name="turnSeconds"/> is the time
    /// <see cref="TryGetHeading"/> takes to turn. Allocates only when there is more to hold than before.
    /// </summary>
    public void SetPoints(
        IReadOnlyList<FollowPathPoint> points,
        FollowPathShape shape = FollowPathShape.Linear,
        FollowPathEase ease = FollowPathEase.None,
        Vector3 up = default,
        float turnSeconds = 0f)
    {
        ArgumentNullException.ThrowIfNull(points);

        Count = points.Count;
        if (_times.Length < Count)
        {
            _times = new float[Count];
            _positions = new Vector3[Count];
            _nodes = new int[Count];
            _distances = new double[Count];
            _speeds = new double[Count];
            _places = new Vector3[Count];
            _knots = new double[Count];
        }

        for (int index = 0; index < Count; index++)
        {
            float time = points[index].Time.GetValueOrDefault();
            float previous = index > 0 ? _times[index - 1] : float.MinValue;
            _times[index] = float.IsFinite(time) && time >= previous ? time : index > 0 ? previous : 0f;
            Vector3 position = points[index].Position.GetValueOrDefault();
            bool finite = float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
            _positions[index] = finite ? position : index > 0 ? _positions[index - 1] : Vector3.Zero;
        }

        _shape = shape;
        _turnSeconds = turnSeconds > 0f ? turnSeconds : 0f;
        _timed = shape != FollowPathShape.Linear || ease != FollowPathEase.None;
        SetAxes(up == Vector3.Zero ? Vector3.Up : Vector3.Normalize(up));
        if (shape == FollowPathShape.Smooth)
        {
            BuildCurve();
        }

        BuildDistances();
        if (_timed)
        {
            BuildSpeeds(ease);
        }

        BuildHeadings();
    }

    /// <summary>The distance travelled along the path from the first point to the point at <paramref name="index"/>.</summary>
    public double DistanceToPoint(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        return _distances[index];
    }

    /// <summary>The position at <paramref name="seconds"/> since the start of the action; zero without points.</summary>
    public Vector3 PositionAt(double seconds)
    {
        if (Count == 0)
        {
            return Vector3.Zero;
        }

        int last = Count - 1;
        if (last == 0 || seconds <= _times[0])
        {
            return _positions[0];
        }

        if (seconds >= _times[last])
        {
            return _positions[last];
        }

        int low = FindSegment(seconds);
        float from = _times[low];
        float to = _times[low + 1];
        if (!_timed)
        {
            float amount = (float)((seconds - from) / (to - from));
            return Vector3.Lerp(_positions[low], _positions[low + 1], amount);
        }

        if (seconds <= from)
        {
            return _positions[low];
        }

        double distance = DistanceAt(low, seconds);
        double length = _distances[low + 1] - _distances[low];
        if (length <= 0.0)
        {
            return _positions[low];
        }

        if (_shape != FollowPathShape.Smooth)
        {
            return Vector3.Lerp(_positions[low], _positions[low + 1], (float)((distance - _distances[low]) / length));
        }

        return _curve.EvaluatePosition(_curve.GetLocationAtDistance((float)distance));
    }

    /// <summary>
    /// The horizontal unit direction the entity faces at <paramref name="seconds"/>: that of the path, or, with a turn time, its
    /// average over that time centred on the instant, angles taken the shortest way. While the entity waits or only climbs, it
    /// is the direction of before. False when the path has no horizontal direction at all.
    /// </summary>
    public bool TryGetHeading(double seconds, out Vector3 direction)
    {
        if (_cells == 0)
        {
            direction = Vector3.Zero;
            return false;
        }

        // Beyond the window of the turn of an end, nothing changes any more: an infinite time is the end.
        seconds = Math.Clamp(seconds, (double)_times[0] - _turnSeconds, (double)_times[Count - 1] + _turnSeconds);

        double angle;
        if (_turnSeconds > 0f)
        {
            double half = _turnSeconds * 0.5;
            angle = (IntegralAt(seconds + half) - IntegralAt(seconds - half)) / _turnSeconds;
        }
        else if (TryGetTangent(seconds, out direction))
        {
            return true;
        }
        else
        {
            angle = _cellAngles[FindCell(seconds)];
        }

        direction = _east * (float)Math.Cos(angle) + _north * (float)Math.Sin(angle);
        return true;
    }

    // The horizontal direction of a smooth path at an instant strictly between its ends, when it moves there.
    private bool TryGetTangent(double seconds, out Vector3 direction)
    {
        direction = Vector3.Zero;
        if (_shape != FollowPathShape.Smooth || Count < 2 || seconds <= _times[0] || seconds >= _times[Count - 1])
        {
            return false;
        }

        int low = FindSegment(seconds);
        if (_distances[low + 1] <= _distances[low])
        {
            return false;
        }

        SplineLocation location = _curve.GetLocationAtDistance((float)DistanceAt(low, seconds));
        Vector3 tangent = _curve.EvaluateDerivative(location);
        tangent -= _up * Vector3.Dot(tangent, _up);
        float length = tangent.Length();
        if (!(length > 1e-5f))
        {
            return false;
        }

        direction = tangent / length;
        return true;
    }

    // The last segment that starts at or before the time.
    private int FindSegment(double seconds)
    {
        int low = 0;
        int high = Count - 2;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (_times[middle] <= seconds)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }

    private double DistanceAt(int segment, double seconds)
    {
        double span = (double)_times[segment + 1] - _times[segment];
        if (span <= 0.0)
        {
            return _distances[segment];
        }

        double u = (seconds - _times[segment]) / span;
        double u2 = u * u;
        double u3 = u2 * u;
        double from = _distances[segment];
        double to = _distances[segment + 1];
        double distance = (2 * u3 - 3 * u2 + 1) * from
            + (u3 - 2 * u2 + u) * span * _speeds[segment]
            + (-2 * u3 + 3 * u2) * to
            + (u3 - u2) * span * _speeds[segment + 1];
        return Math.Clamp(distance, from, to);
    }

    private void BuildDistances()
    {
        if (Count == 0)
        {
            return;
        }

        _distances[0] = 0.0;
        for (int index = 1; index < Count; index++)
        {
            double step = _shape != FollowPathShape.Smooth
                ? Vector3.Distance(_positions[index - 1], _positions[index])
                : _nodes[index] == _nodes[index - 1] ? 0.0 : _curve.GetSegmentLength(_nodes[index - 1]);
            _distances[index] = _distances[index - 1] + step;
        }
    }

    // Monotone cubic through the distances (weighted harmonic mean of the neighbouring speeds): it never goes back, it stops
    // where the entity waits, and equal speeds on every segment give a constant speed.
    private void BuildSpeeds(FollowPathEase ease)
    {
        if (Count == 0)
        {
            return;
        }

        int last = Count - 1;
        if (last == 0)
        {
            _speeds[0] = 0.0;
            return;
        }

        for (int index = 1; index < last; index++)
        {
            double before = _times[index] - _times[index - 1];
            double after = _times[index + 1] - _times[index];
            double slopeBefore = SegmentSpeed(index - 1);
            double slopeAfter = SegmentSpeed(index);
            if (slopeBefore <= 0.0 || slopeAfter <= 0.0)
            {
                _speeds[index] = 0.0;
                continue;
            }

            double weightBefore = 2.0 * after + before;
            double weightAfter = after + 2.0 * before;
            _speeds[index] = (weightBefore + weightAfter) / (weightBefore / slopeBefore + weightAfter / slopeAfter);
        }

        _speeds[0] = ease is FollowPathEase.In or FollowPathEase.InOut
            ? 0.0
            : SegmentSpeed(0);
        _speeds[last] = ease is FollowPathEase.Out or FollowPathEase.InOut
            ? 0.0
            : SegmentSpeed(last - 1);
    }

    // The mean speed on a segment, 0 for one without duration.
    private double SegmentSpeed(int segment)
    {
        double span = (double)_times[segment + 1] - _times[segment];
        return span > 0.0 ? (_distances[segment + 1] - _distances[segment]) / span : 0.0;
    }

    // Centripetal Catmull-Rom of the horizontal parts, written as Bezier tangents; the height has its own slope at each place,
    // bounded so that it is monotone on each segment. Both share the parameter, so the curve has no angle at a place.
    private void BuildCurve()
    {
        int places = 0;
        for (int index = 0; index < Count; index++)
        {
            if (places == 0 || Vector3.DistanceSquared(_places[places - 1], _positions[index]) > SamePlaceSquared)
            {
                _places[places++] = _positions[index];
            }

            _nodes[index] = places - 1;
        }

        for (int segment = 0; segment < places - 1; segment++)
        {
            double length = Flat(_places[segment + 1] - _places[segment]).Length();
            _knots[segment] = length > VerticalLength ? Math.Sqrt(length) : 0.0;
        }

        while (_curve.PointCount > places)
        {
            _curve.RemovePoint(_curve.PointCount - 1);
        }

        for (int node = 0; node < places; node++)
        {
            GetSlopes(node, places, out Vector3 flatSlope, out float heightSlope);
            Vector3 slope = flatSlope + _up * heightSlope;
            var point = new SplinePoint(
                _places[node],
                node > 0 ? -slope * (float)(_knots[node - 1] / 3.0) : Vector3.Zero,
                node < places - 1 ? slope * (float)(_knots[node] / 3.0) : Vector3.Zero);
            if (node < _curve.PointCount)
            {
                _curve.SetPoint(node, point);
            }
            else
            {
                _curve.AddPoint(point);
            }
        }
    }

    // The derivative at a place, per unit of the knot parameter. Zero next to a vertical segment, which stays vertical.
    private void GetSlopes(int node, int places, out Vector3 flatSlope, out float heightSlope)
    {
        flatSlope = Vector3.Zero;
        heightSlope = 0f;
        bool hasBefore = node > 0;
        bool hasAfter = node < places - 1;
        if ((hasBefore && _knots[node - 1] <= 0.0) || (hasAfter && _knots[node] <= 0.0) || (!hasBefore && !hasAfter))
        {
            return;
        }

        Vector3 place = _places[node];
        if (!hasBefore || !hasAfter)
        {
            int other = hasAfter ? node + 1 : node - 1;
            Vector3 chord = hasAfter ? _places[other] - place : place - _places[other];
            float knot = (float)_knots[hasAfter ? node : node - 1];
            flatSlope = Flat(chord) / knot;
            heightSlope = Vector3.Dot(chord, _up) / knot;
            return;
        }

        float before = (float)_knots[node - 1];
        float after = (float)_knots[node];
        Vector3 into = place - _places[node - 1];
        Vector3 outOf = _places[node + 1] - place;
        flatSlope = Flat(into) / before - Flat(into + outOf) / (before + after) + Flat(outOf) / after;

        float rise = Vector3.Dot(into, _up) / before;
        float nextRise = Vector3.Dot(outOf, _up) / after;
        if (rise * nextRise <= 0f)
        {
            return;
        }

        float mean = 2f * rise * nextRise / (rise + nextRise);
        float bound = 1.5f * MathF.Min(MathF.Abs(rise), MathF.Abs(nextRise));
        heightSlope = Math.Clamp(mean, -bound, bound);
    }

    private Vector3 Flat(Vector3 vector) => vector - _up * Vector3.Dot(vector, _up);

    private void SetAxes(Vector3 up)
    {
        _up = up;
        Vector3 helper = MathF.Abs(up.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY;
        _east = Vector3.Normalize(helper - up * Vector3.Dot(helper, up));
        _north = Vector3.Cross(up, _east);
    }

    // The cells follow the times of the points, so that a straight segment has its exact direction on its exact time.
    private void BuildHeadings()
    {
        _cells = 0;
        if (Count < 2)
        {
            return;
        }

        int needed = 0;
        for (int segment = 0; segment < Count - 1; segment++)
        {
            needed += GetCellCount(segment);
        }

        if (_cellStarts.Length < needed + 1)
        {
            _cellStarts = new double[needed + 1];
            _cellAngles = new double[needed];
            _cellSums = new double[needed + 1];
        }

        int cell = 0;
        int first = -1;
        double angle = 0.0;
        for (int segment = 0; segment < Count - 1; segment++)
        {
            int count = GetCellCount(segment);
            double start = _times[segment];
            double span = ((double)_times[segment + 1] - start) / count;
            for (int index = 0; index < count; index++, cell++)
            {
                _cellStarts[cell] = start + span * index;
                if (TryGetMove(segment, start + span * (index + 0.5), out Vector3 move))
                {
                    double next = Math.Atan2(Vector3.Dot(move, _north), Vector3.Dot(move, _east));
                    if (first < 0)
                    {
                        first = cell;
                        angle = next;
                    }
                    else
                    {
                        double turn = Math.IEEERemainder(next - angle, Math.Tau);
                        if (turn < -Math.PI + HalfTurnTolerance)
                        {
                            turn += Math.Tau;
                        }

                        angle += turn;
                    }
                }

                _cellAngles[cell] = angle;
            }
        }

        if (first < 0)
        {
            return;
        }

        _cells = cell;
        _cellStarts[cell] = _times[Count - 1];
        for (int index = 0; index < first; index++)
        {
            _cellAngles[index] = _cellAngles[first];
        }

        _cellSums[0] = 0.0;
        for (int index = 0; index < _cells; index++)
        {
            _cellSums[index + 1] = _cellSums[index] + _cellAngles[index] * (_cellStarts[index + 1] - _cellStarts[index]);
        }
    }

    private int GetCellCount(int segment)
    {
        double cells = Math.Ceiling(((double)_times[segment + 1] - _times[segment]) * HeadingCellsPerSecond);
        return (int)Math.Clamp(cells, MinimumCells, MaximumCells);
    }

    private bool TryGetMove(int segment, double seconds, out Vector3 move)
    {
        if (_shape == FollowPathShape.Smooth)
        {
            return TryGetTangent(seconds, out move);
        }

        move = Flat(_positions[segment + 1] - _positions[segment]);
        return move.LengthSquared() > 1e-10f;
    }

    private int FindCell(double seconds)
    {
        int low = 0;
        int high = _cells - 1;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (_cellStarts[middle] <= seconds)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }

    // The integral of the heading from the first point: before it and after the last one the heading keeps its value.
    private double IntegralAt(double seconds)
    {
        if (seconds >= _cellStarts[_cells])
        {
            return _cellSums[_cells] + _cellAngles[_cells - 1] * (seconds - _cellStarts[_cells]);
        }

        int cell = FindCell(seconds);
        return _cellSums[cell] + _cellAngles[cell] * (seconds - _cellStarts[cell]);
    }
}
