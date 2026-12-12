#nullable enable

using System;
using System.Collections.Generic;
using CasaEngine.Editor.Controls.Timeline;

namespace CasaEngine.Editor.Controls.Cutscenes;

/// <summary>
/// Where the label of each item of the cutscene timeline may go, so that labels never meet: a marker has room up to the
/// next item of its track and none on a bar; a bar label starts after a marker drawn on its start (an inset) and ends
/// before a marker drawn over it. The items of a track are sorted by start once, so the cost is n log n, not a comparison
/// of every pair. The buffers are kept from one call to the next.
/// </summary>
internal sealed class CutsceneTimelineLabelRoom
{
    /// <summary>A marker closer than this to the start of a bar sits on that start: the bar label is inset.</summary>
    public const float SameStartSeconds = 0.05f;

    /// <summary>Room kept at the left of a bar label for a marker drawn on the start of the bar.</summary>
    public const float MarkerInset = 14f;

    private readonly Dictionary<Guid, int> _trackOrdinals = new();
    private readonly OrderComparer _comparer;
    private int[] _order = Array.Empty<int>();
    private int[] _trackOfItem = Array.Empty<int>();
    private float[] _durationEndPrefix = Array.Empty<float>();
    private int[] _nextInstant = Array.Empty<int>();
    private double[] _nextStart = Array.Empty<double>();
    private float[] _inset = Array.Empty<float>();
    private double[] _labelEnd = Array.Empty<double>();
    private IReadOnlyList<TimelineItem> _items = Array.Empty<TimelineItem>();

    public CutsceneTimelineLabelRoom()
    {
        _comparer = new OrderComparer(this);
    }

    /// <summary>Start of the next item on the same track, the start of the item itself when it is a marker over a bar, or infinity.</summary>
    public double GetNextStartSeconds(int itemIndex) => _nextStart[itemIndex];

    /// <summary>Space kept free at the left of a bar label, for a marker drawn on the start of the bar; 0 for a marker.</summary>
    public float GetLabelInset(int itemIndex) => _inset[itemIndex];

    /// <summary>Where the label of a bar must end: the end of the bar, or the first marker drawn over it.</summary>
    public double GetLabelEndSeconds(int itemIndex) => _labelEnd[itemIndex];

    public void Compute(IReadOnlyList<TimelineItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        int count = items.Count;
        _items = items;
        EnsureCapacity(count);

        _trackOrdinals.Clear();
        for (int index = 0; index < count; index++)
        {
            Guid trackId = items[index].TrackId;
            if (!_trackOrdinals.TryGetValue(trackId, out int ordinal))
            {
                ordinal = _trackOrdinals.Count;
                _trackOrdinals.Add(trackId, ordinal);
            }

            _trackOfItem[index] = ordinal;
            _order[index] = index;
        }

        Array.Sort(_order, 0, count, _comparer);

        int groupStart = 0;
        while (groupStart < count)
        {
            int groupEnd = groupStart + 1;
            while (groupEnd < count && _trackOfItem[_order[groupEnd]] == _trackOfItem[_order[groupStart]])
            {
                groupEnd++;
            }

            ComputeTrack(groupStart, groupEnd);
            groupStart = groupEnd;
        }

        _items = Array.Empty<TimelineItem>();
    }

    private void ComputeTrack(int groupStart, int groupEnd)
    {
        // Prefix of the latest end among the bars (Duration items) up to each position, and the first marker at or after it.
        float latestEnd = float.NegativeInfinity;
        for (int position = groupStart; position < groupEnd; position++)
        {
            var item = _items[_order[position]];
            if (item.Kind == TimelineItemKind.Duration)
            {
                latestEnd = Math.Max(latestEnd, item.StartTime + item.Duration);
            }

            _durationEndPrefix[position] = latestEnd;
        }

        int nextInstant = -1;
        for (int position = groupEnd - 1; position >= groupStart; position--)
        {
            if (_items[_order[position]].Kind == TimelineItemKind.Instant)
            {
                nextInstant = position;
            }

            _nextInstant[position] = nextInstant;
        }

        int runStart = groupStart;
        while (runStart < groupEnd)
        {
            float start = _items[_order[runStart]].StartTime;
            int runEnd = runStart + 1;
            while (runEnd < groupEnd && _items[_order[runEnd]].StartTime == start)
            {
                runEnd++;
            }

            // Every item of the run shares its start: same next start, same bars that cover it.
            double nextStart = runEnd < groupEnd ? _items[_order[runEnd]].StartTime : double.PositiveInfinity;
            bool coveredByBar = _durationEndPrefix[runEnd - 1] > start;
            for (int position = runStart; position < runEnd; position++)
            {
                int itemIndex = _order[position];
                var item = _items[itemIndex];
                bool isMarker = item.Kind == TimelineItemKind.Instant;
                _nextStart[itemIndex] = isMarker && coveredByBar ? start : nextStart;
                _inset[itemIndex] = 0f;
                _labelEnd[itemIndex] = item.StartTime + item.Duration;
                if (!isMarker)
                {
                    ComputeBarLabel(groupStart, groupEnd, runStart, runEnd, itemIndex, item);
                }
            }

            runStart = runEnd;
        }
    }

    private void ComputeBarLabel(int groupStart, int groupEnd, int runStart, int runEnd, int itemIndex, TimelineItem item)
    {
        float start = item.StartTime;
        bool inset = false;

        // Markers whose start is closer than SameStartSeconds, before the run, in it and after it.
        for (int position = runStart - 1; position >= groupStart && Math.Abs(_items[_order[position]].StartTime - start) < SameStartSeconds; position--)
        {
            inset |= _items[_order[position]].Kind == TimelineItemKind.Instant;
        }

        int after = runStart;
        while (after < groupEnd && Math.Abs(_items[_order[after]].StartTime - start) < SameStartSeconds)
        {
            inset |= _items[_order[after]].Kind == TimelineItemKind.Instant;
            after++;
        }

        // From 'after' on every start is later than the bar start by SameStartSeconds or more: the first marker there ends the label.
        if (after < runEnd)
        {
            after = runEnd;
        }

        double labelEnd = _labelEnd[itemIndex];
        int marker = after < groupEnd ? _nextInstant[after] : -1;
        if (marker >= 0)
        {
            float markerStart = _items[_order[marker]].StartTime;
            if (markerStart > start && markerStart < labelEnd)
            {
                labelEnd = markerStart;
            }
        }

        _inset[itemIndex] = inset ? MarkerInset : 0f;
        _labelEnd[itemIndex] = labelEnd;
    }

    private void EnsureCapacity(int count)
    {
        if (_order.Length >= count)
        {
            return;
        }

        int capacity = Math.Max(count, _order.Length * 2);
        _order = new int[capacity];
        _trackOfItem = new int[capacity];
        _durationEndPrefix = new float[capacity];
        _nextInstant = new int[capacity];
        _nextStart = new double[capacity];
        _inset = new float[capacity];
        _labelEnd = new double[capacity];
    }

    private sealed class OrderComparer : IComparer<int>
    {
        private readonly CutsceneTimelineLabelRoom _owner;

        public OrderComparer(CutsceneTimelineLabelRoom owner)
        {
            _owner = owner;
        }

        public int Compare(int left, int right)
        {
            int byTrack = _owner._trackOfItem[left].CompareTo(_owner._trackOfItem[right]);
            if (byTrack != 0)
            {
                return byTrack;
            }

            int byStart = _owner._items[left].StartTime.CompareTo(_owner._items[right].StartTime);
            return byStart != 0 ? byStart : left.CompareTo(right);
        }
    }
}
