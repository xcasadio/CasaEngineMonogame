using Microsoft.Xna.Framework;
using static CasaEngine.Core.Math.Extensions.MathUtils;

namespace CasaEngine.Framework.Splines;

// The free data of the curve: channels, ranges and markers, and how they follow the points (ADR-0404).
public sealed partial class Spline
{
    // Where a point inserted by index is assumed to cut its segment, and where a removed point is assumed to join two.
    private const float InsertionParameter = 0.5f;

    private readonly List<SplineChannel> _channels = new();
    private readonly List<SplineRange> _ranges = new();
    private readonly List<SplineMarker> _markers = new();

    public int ChannelCount => _channels.Count;

    public SplineChannel GetChannel(int channelIndex)
    {
        ThrowIfNotAChannel(channelIndex);
        return _channels[channelIndex];
    }

    /// <summary>The index of the channel <paramref name="name"/>, or -1.</summary>
    public int FindChannel(string name)
    {
        for (int i = 0; i < _channels.Count; i++)
        {
            if (string.Equals(_channels[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Adds a channel whose value is <paramref name="defaultValue"/> at every point, and returns its index.</summary>
    /// <exception cref="ArgumentException">The name is empty or already used, or the value is not finite.</exception>
    public int AddChannel(string name, float defaultValue, SplineChannelInterpolation interpolation = SplineChannelInterpolation.Linear)
    {
        ThrowIfNotifying();
        ThrowIfNotAFreeChannelName(name);
        ThrowIfNotFinite(defaultValue, nameof(defaultValue));
        ThrowIfUnknown(interpolation);

        var channel = new SplineChannel(name, defaultValue, interpolation);
        for (int i = 0; i < _points.Count; i++)
        {
            channel.Values.Add(defaultValue);
        }

        _channels.Add(channel);
        ReportChange();
        return _channels.Count - 1;
    }

    public void RemoveChannelAt(int channelIndex)
    {
        ThrowIfNotifying();
        ThrowIfNotAChannel(channelIndex);
        _channels.RemoveAt(channelIndex);
        ReportChange();
    }

    /// <exception cref="ArgumentException">The name is empty or used by another channel.</exception>
    public void RenameChannel(int channelIndex, string name)
    {
        ThrowIfNotifying();
        ThrowIfNotAChannel(channelIndex);
        var channel = _channels[channelIndex];
        if (string.Equals(channel.Name, name, StringComparison.Ordinal))
        {
            return;
        }

        ThrowIfNotAFreeChannelName(name);
        channel.Name = name;
        ReportChange();
    }

    public void SetChannelInterpolation(int channelIndex, SplineChannelInterpolation interpolation)
    {
        ThrowIfNotifying();
        ThrowIfNotAChannel(channelIndex);
        ThrowIfUnknown(interpolation);
        var channel = _channels[channelIndex];
        if (channel.Interpolation != interpolation)
        {
            channel.Interpolation = interpolation;
            ReportChange();
        }
    }

    public void SetChannelValue(int channelIndex, int pointIndex, float value)
    {
        ThrowIfNotifying();
        ThrowIfNotAChannel(channelIndex);
        ThrowIfNotAPoint(pointIndex, nameof(pointIndex));
        ThrowIfNotFinite(value, nameof(value));
        var values = _channels[channelIndex].Values;
        if (!SameBits(values[pointIndex], value))
        {
            values[pointIndex] = value;
            ReportChange();
        }
    }

    /// <summary>
    /// The value of a channel at a place of the curve. At T = 1 it is the value of the end point, for a
    /// <see cref="SplineChannelInterpolation.Step"/> channel too. Allocates nothing.
    /// </summary>
    public float EvaluateChannel(int channelIndex, SplineLocation location)
    {
        ThrowIfNotAChannel(channelIndex);
        ThrowIfNotALocation(location, nameof(location));
        var channel = _channels[channelIndex];
        var values = channel.Values;
        GetSegmentPoints(location.Segment, out int previous, out int start, out int end, out int next);
        if (location.T == 0f)
        {
            return values[start];
        }

        if (location.T == 1f)
        {
            return values[end];
        }

        return channel.Interpolation switch
        {
            SplineChannelInterpolation.Step => values[start],
            SplineChannelInterpolation.CatmullRom
                => MathHelper.CatmullRom(values[previous], values[start], values[end], values[next], location.T),
            _ => Blend(values[start], values[end], location.T),
        };
    }

    public int RangeCount => _ranges.Count;

    public SplineRange GetRange(int rangeIndex)
    {
        ThrowIfNotAnItem(rangeIndex, _ranges.Count, nameof(rangeIndex), "ranges");
        return _ranges[rangeIndex];
    }

    /// <exception cref="ArgumentException">The name is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An end is not on the curve.</exception>
    public void AddRange(SplineRange range)
    {
        ThrowIfNotifying();
        ThrowIfInvalid(range);
        _ranges.Add(range);
        ReportChange();
    }

    /// <inheritdoc cref="AddRange"/>
    public void SetRange(int rangeIndex, SplineRange range)
    {
        ThrowIfNotifying();
        ThrowIfNotAnItem(rangeIndex, _ranges.Count, nameof(rangeIndex), "ranges");
        ThrowIfInvalid(range);
        if (!SameBits(_ranges[rangeIndex], range))
        {
            _ranges[rangeIndex] = range;
            ReportChange();
        }
    }

    public void RemoveRangeAt(int rangeIndex)
    {
        ThrowIfNotifying();
        ThrowIfNotAnItem(rangeIndex, _ranges.Count, nameof(rangeIndex), "ranges");
        _ranges.RemoveAt(rangeIndex);
        ReportChange();
    }

    /// <summary>
    /// True when <paramref name="location"/> is in the range, ends included. The end of a segment and the start of the next one
    /// are the same place. Allocates nothing.
    /// </summary>
    public bool IsInRange(int rangeIndex, SplineLocation location)
    {
        ThrowIfNotAnItem(rangeIndex, _ranges.Count, nameof(rangeIndex), "ranges");
        ThrowIfNotALocation(location, nameof(location));
        var range = _ranges[rangeIndex];
        bool wraps = Compare(range.End, range.Start) < 0;
        if (wraps && !_closed)
        {
            return false;
        }

        var start = Canonical(range.Start);
        var end = Canonical(range.End);
        var place = Canonical(location);
        if (IsBetween(place, start, end, wraps))
        {
            return true;
        }

        // The junction of a closed curve is both its first and its last place.
        int segments = SegmentCount;
        return _closed && place.T == 0f && (place.Segment == 0 || place.Segment == segments)
               && IsBetween(new SplineLocation(segments - place.Segment, 0f), start, end, wraps);
    }

    public int MarkerCount => _markers.Count;

    public SplineMarker GetMarker(int markerIndex)
    {
        ThrowIfNotAnItem(markerIndex, _markers.Count, nameof(markerIndex), "markers");
        return _markers[markerIndex];
    }

    /// <exception cref="ArgumentException">The name is empty, or a value is not finite.</exception>
    public void AddMarker(SplineMarker marker)
    {
        ThrowIfNotifying();
        ThrowIfInvalid(marker);
        _markers.Add(marker);
        ReportChange();
    }

    /// <inheritdoc cref="AddMarker"/>
    public void SetMarker(int markerIndex, SplineMarker marker)
    {
        ThrowIfNotifying();
        ThrowIfNotAnItem(markerIndex, _markers.Count, nameof(markerIndex), "markers");
        ThrowIfInvalid(marker);
        if (!SameBits(_markers[markerIndex], marker))
        {
            _markers[markerIndex] = marker;
            ReportChange();
        }
    }

    public void RemoveMarkerAt(int markerIndex)
    {
        ThrowIfNotifying();
        ThrowIfNotAnItem(markerIndex, _markers.Count, nameof(markerIndex), "markers");
        _markers.RemoveAt(markerIndex);
        ReportChange();
    }

    private void InsertPointWithData(int index, in SplinePoint point)
    {
        int count = _points.Count;
        if (count >= 2 && (_closed || (index > 0 && index < count)))
        {
            InsertPointInSegment(index, index == 0 ? count - 1 : index - 1, InsertionParameter, point);
            return;
        }

        // Beyond an end of an open curve: no segment is cut, and the new point takes the values of its neighbour.
        for (int i = 0; i < _channels.Count; i++)
        {
            var values = _channels[i].Values;
            values.Insert(index, count == 0 ? _channels[i].DefaultValue : values[index == 0 ? 0 : count - 1]);
        }

        if (index == 0)
        {
            RemapRanges(static location => location with { Segment = location.Segment + 1 }, CountSegments(count + 1), _closed);
        }

        _points.Insert(index, point);
    }

    // The new point, at index, cuts segment at t. At index 0, that segment is the junction of a closed curve: its second half
    // becomes segment 0.
    private void InsertPointInSegment(int index, int segment, float t, in SplinePoint point)
    {
        var cut = new SplineLocation(segment, t);
        for (int i = 0; i < _channels.Count; i++)
        {
            float value = EvaluateChannel(i, cut);
            if (!float.IsFinite(value))
            {
                // Only Catmull-Rom between huge values can overflow; a straight blend cannot.
                GetSegmentPoints(segment, out _, out int start, out int end, out _);
                value = Blend(_channels[i].Values[start], _channels[i].Values[end], t);
            }

            _channels[i].Values.Insert(index, value);
        }

        int shift = index == 0 ? 1 : 0;
        int secondHalf = index == 0 ? 0 : segment + 1;
        RemapRanges(
            location =>
            {
                if (location.Segment < segment)
                {
                    return location with { Segment = location.Segment + shift };
                }

                if (location.Segment > segment)
                {
                    return location with { Segment = location.Segment + 1 };
                }

                return location.T < t
                    ? new SplineLocation(segment + shift, location.T / t)
                    : new SplineLocation(secondHalf, (location.T - t) / (1f - t));
            },
            CountSegments(_points.Count + 1), _closed);
        _points.Insert(index, point);
    }

    private void RemovePointWithData(int index)
    {
        for (int i = 0; i < _channels.Count; i++)
        {
            _channels[i].Values.RemoveAt(index);
        }

        int count = _points.Count;
        int newSegmentCount = CountSegments(count - 1);
        if (newSegmentCount == 0)
        {
            _ranges.Clear();
        }
        else if (!_closed && index == 0)
        {
            RemapRanges(
                static location => location.Segment == 0 ? new SplineLocation(0, 0f) : location with { Segment = location.Segment - 1 },
                newSegmentCount, _closed);
        }
        else if (!_closed && index == count - 1)
        {
            RemapRanges(
                location => location.Segment >= newSegmentCount ? new SplineLocation(newSegmentCount - 1, 1f) : location,
                newSegmentCount, _closed);
        }
        else
        {
            // The segments before and after the point become one, the last one when the first point of a closed curve goes.
            int before = index == 0 ? count - 1 : index - 1;
            int merged = index == 0 ? newSegmentCount - 1 : index - 1;
            RemapRanges(
                location =>
                {
                    if (location.Segment == before)
                    {
                        return new SplineLocation(merged, location.T * InsertionParameter);
                    }

                    if (location.Segment == index)
                    {
                        return new SplineLocation(merged, InsertionParameter + location.T * InsertionParameter);
                    }

                    return location.Segment > index ? location with { Segment = location.Segment - 1 } : location;
                },
                newSegmentCount, _closed);
        }

        _points.RemoveAt(index);
    }

    // The ends in the junction of a closed curve that opens go to its new end.
    private void MoveRangesOffTheJunction()
    {
        int newSegmentCount = _points.Count - 1;
        if (newSegmentCount > 0)
        {
            RemapRanges(
                location => location.Segment >= newSegmentCount ? new SplineLocation(newSegmentCount - 1, 1f) : location,
                newSegmentCount, closed: false);
        }
    }

    // Called before the points or the closed state change. A range that covers a whole closed curve keeps covering it: moving
    // its two ends apart would otherwise make them meet, and leave a single place.
    private void RemapRanges(Func<SplineLocation, SplineLocation> map, int newSegmentCount, bool closed)
    {
        for (int i = 0; i < _ranges.Count; i++)
        {
            var range = _ranges[i];
            var moved = new SplineRange(range.Name, map(range.Start), map(range.End));
            if (_closed && CoversLoop(range, SegmentCount) && !(closed && CoversLoop(moved, newSegmentCount)))
            {
                moved = new SplineRange(range.Name, new SplineLocation(0, 0f), new SplineLocation(newSegmentCount - 1, 1f));
            }

            _ranges[i] = moved;
        }
    }

    private static bool CoversLoop(in SplineRange range, int segmentCount)
    {
        var start = Canonical(range.Start);
        var end = Canonical(range.End);
        return Compare(range.End, range.Start) < 0
            ? Compare(start, end) == 0
            : Compare(start, new SplineLocation(0, 0f)) == 0 && Compare(end, new SplineLocation(segmentCount, 0f)) == 0;
    }

    private static bool IsBetween(SplineLocation place, SplineLocation start, SplineLocation end, bool wraps)
        => wraps
            ? Compare(place, start) >= 0 || Compare(place, end) <= 0
            : Compare(place, start) >= 0 && Compare(place, end) <= 0;

    // The end of a segment written as the start of the next one, which may be one past the last segment.
    private static SplineLocation Canonical(SplineLocation location)
        => location.T == 1f ? new SplineLocation(location.Segment + 1, 0f) : location;

    private static int Compare(SplineLocation left, SplineLocation right)
        => left.Segment != right.Segment ? left.Segment.CompareTo(right.Segment) : left.T.CompareTo(right.T);

    // In double, so that it cannot overflow.
    private static float Blend(float start, float end, float t)
        => (float)(start * (1.0 - t) + end * (double)t);

    private bool DataEquals(Spline other)
    {
        if (_channels.Count != other._channels.Count || _ranges.Count != other._ranges.Count || _markers.Count != other._markers.Count)
        {
            return false;
        }

        for (int i = 0; i < _channels.Count; i++)
        {
            if (!SameBits(_channels[i], other._channels[i]))
            {
                return false;
            }
        }

        for (int i = 0; i < _ranges.Count; i++)
        {
            if (!SameBits(_ranges[i], other._ranges[i]))
            {
                return false;
            }
        }

        for (int i = 0; i < _markers.Count; i++)
        {
            if (!SameBits(_markers[i], other._markers[i]))
            {
                return false;
            }
        }

        return true;
    }

    private void CopyData(Spline other)
    {
        // A channel that stays under the same name keeps its view.
        var previous = _channels.ToArray();
        _channels.Clear();
        foreach (var source in other._channels)
        {
            var channel = Array.Find(previous, candidate => string.Equals(candidate.Name, source.Name, StringComparison.Ordinal))
                          ?? new SplineChannel(source.Name, source.DefaultValue, source.Interpolation);
            channel.DefaultValue = source.DefaultValue;
            channel.Interpolation = source.Interpolation;
            channel.Values.Clear();
            channel.Values.AddRange(source.Values);
            _channels.Add(channel);
        }

        _ranges.Clear();
        _ranges.AddRange(other._ranges);
        _markers.Clear();
        _markers.AddRange(other._markers);
    }

    private static bool SameBits(SplineChannel left, SplineChannel right)
    {
        if (!string.Equals(left.Name, right.Name, StringComparison.Ordinal) || left.Interpolation != right.Interpolation
            || !SameBits(left.DefaultValue, right.DefaultValue) || left.Values.Count != right.Values.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Values.Count; i++)
        {
            if (!SameBits(left.Values[i], right.Values[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool SameBits(in SplineRange left, in SplineRange right)
        => string.Equals(left.Name, right.Name, StringComparison.Ordinal)
           && SameBits(left.Start, right.Start) && SameBits(left.End, right.End);

    private static bool SameBits(SplineLocation left, SplineLocation right)
        => left.Segment == right.Segment && SameBits(left.T, right.T);

    private static bool SameBits(in SplineMarker left, in SplineMarker right)
        => string.Equals(left.Name, right.Name, StringComparison.Ordinal)
           && SameBits(left.Position, right.Position) && SameBits(left.Value, right.Value);

    private void ThrowIfNotAChannel(int channelIndex)
        => ThrowIfNotAnItem(channelIndex, _channels.Count, nameof(channelIndex), "channels");

    private static void ThrowIfNotAnItem(int index, int count, string parameterName, string items)
    {
        if ((uint)index >= (uint)count)
        {
            throw new ArgumentOutOfRangeException(parameterName, index, $"The spline has {count} {items}.");
        }
    }

    private void ThrowIfNotALocation(SplineLocation location, string parameterName)
    {
        if ((uint)location.Segment >= (uint)SegmentCount)
        {
            throw new ArgumentOutOfRangeException(parameterName, location, $"The spline has {SegmentCount} segments.");
        }

        if (!(location.T >= 0f && location.T <= 1f))
        {
            throw new ArgumentOutOfRangeException(parameterName, location, "The parameter of a segment is between 0 and 1.");
        }
    }

    private void ThrowIfNotAFreeChannelName(string name)
    {
        ThrowIfEmpty(name, "channel");
        if (FindChannel(name) >= 0)
        {
            throw new ArgumentException($"The spline already has a channel '{name}'.", nameof(name));
        }
    }

    private void ThrowIfInvalid(in SplineRange range)
    {
        ThrowIfEmpty(range.Name, "range");
        ThrowIfNotALocation(range.Start, nameof(range));
        ThrowIfNotALocation(range.End, nameof(range));
    }

    private static void ThrowIfInvalid(in SplineMarker marker)
    {
        ThrowIfEmpty(marker.Name, "marker");
        if (!IsFinite(marker.Position) || !float.IsFinite(marker.Value))
        {
            throw new ArgumentException($"A spline marker must be finite, given {marker}.", nameof(marker));
        }
    }

    private static void ThrowIfEmpty(string name, string item)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"A spline {item} needs a name.", nameof(name));
        }
    }

    private static void ThrowIfNotFinite(float value, string parameterName)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentException($"A spline value must be finite, given {value}.", parameterName);
        }
    }

    private static void ThrowIfUnknown(SplineChannelInterpolation interpolation)
    {
        if (interpolation is < SplineChannelInterpolation.Step or > SplineChannelInterpolation.CatmullRom)
        {
            throw new ArgumentOutOfRangeException(nameof(interpolation), interpolation, "Unknown channel interpolation.");
        }
    }
}
