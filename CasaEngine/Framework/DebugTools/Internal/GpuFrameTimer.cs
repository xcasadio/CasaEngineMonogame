namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>Timestamp queries of a graphics card (ADR-0507), on the thread that owns its context.</summary>
internal interface IGpuQueries
{
    int Create();

    void Delete(int query);

    /// <summary>Asks the card to write its clock in the query once it reaches this command.</summary>
    void Timestamp(int query);

    /// <summary>Never waits.</summary>
    bool IsReady(int query);

    /// <summary>Only for a query <see cref="IsReady"/> answered true for: it would wait otherwise.</summary>
    ulong Nanoseconds(int query);
}

/// <summary>
/// The time the graphics card spends in each drawn step of a frame. A frame is read a few frames after it was drawn,
/// once all its results are there: nothing waits. All the memory is taken when the timer is made.
/// </summary>
internal sealed class GpuFrameTimer : IDisposable
{
    public const int SlotCount = 8;
    public const int MaxPairs = 64;
    public const int SampleCapacity = 60;

    private readonly IGpuQueries _queries;
    private readonly Slot[] _slots = new Slot[SlotCount];
    private readonly int[] _openPairs = new int[FrameRecorder.MaxDepth];
    private readonly float[] _samples = new float[SampleCapacity * FrameRecorder.MaxSteps];
    private readonly float[] _sum = new float[FrameRecorder.MaxSteps];
    private readonly long[] _latencies = new long[SampleCapacity];
    private int _depth;
    private int _writing = -1;
    private int _next;
    private int _pending;
    private int _nextSample;
    private long _frame;

    public GpuFrameTimer(IGpuQueries queries)
    {
        ArgumentNullException.ThrowIfNull(queries);
        _queries = queries;
        for (int i = 0; i < SlotCount; i++)
        {
            _slots[i] = new Slot();
        }
    }

    /// <summary>Frames read, at most <see cref="SampleCapacity"/>.</summary>
    public int SampleCount { get; private set; }

    /// <summary>Frames not timed because the results of the earlier ones were not there yet.</summary>
    public int SkippedFrames { get; private set; }

    /// <summary>Steps not timed because their frame had more than <see cref="MaxPairs"/>.</summary>
    public int UntimedSteps { get; private set; }

    /// <summary>Mean milliseconds of a step over the frames read.</summary>
    public float Average(int step)
    {
        float total = 0f;
        for (int i = 0; i < SampleCount; i++)
        {
            total += _samples[i * FrameRecorder.MaxSteps + step];
        }

        return SampleCount > 0 ? total / SampleCount : 0f;
    }

    /// <summary>Mean number of frames between the drawing of a frame and the reading of its result.</summary>
    public float AverageLatency()
    {
        long total = 0;
        for (int i = 0; i < SampleCount; i++)
        {
            total += _latencies[i];
        }

        return SampleCount > 0 ? (float)total / SampleCount : 0f;
    }

    public void BeginFrame()
    {
        _frame++;
        _depth = 0;
        _writing = _pending < SlotCount ? _next : -1;
        if (_writing >= 0)
        {
            _slots[_writing].Count = 0;
        }
    }

    public void Open(int step)
    {
        if (_depth >= _openPairs.Length)
        {
            return;
        }

        int pair = -1;
        if (_writing >= 0 && _slots[_writing].Count >= MaxPairs)
        {
            UntimedSteps++;
        }
        else if (_writing >= 0)
        {
            var slot = _slots[_writing];
            pair = slot.Count++;
            if (slot.Start[pair] == 0)
            {
                slot.Start[pair] = _queries.Create();
                slot.End[pair] = _queries.Create();
            }

            slot.Step[pair] = step;
            _queries.Timestamp(slot.Start[pair]);
        }

        _openPairs[_depth++] = pair;
    }

    public void Close()
    {
        if (_depth == 0)
        {
            return;
        }

        int pair = _openPairs[--_depth];
        if (pair >= 0)
        {
            var slot = _slots[_writing];
            _queries.Timestamp(slot.End[pair]);
        }
    }

    /// <param name="keep">False for a frame the recorder discarded.</param>
    public void EndFrame(bool keep)
    {
        if (_writing < 0)
        {
            SkippedFrames++;
        }
        else if (keep && _slots[_writing].Count > 0)
        {
            _slots[_writing].Frame = _frame;
            _next = (_next + 1) % SlotCount;
            _pending++;
        }

        _writing = -1;
        Read();
    }

    public void Dispose()
    {
        foreach (var slot in _slots)
        {
            for (int pair = 0; pair < MaxPairs; pair++)
            {
                if (slot.Start[pair] != 0)
                {
                    _queries.Delete(slot.Start[pair]);
                    _queries.Delete(slot.End[pair]);
                    slot.Start[pair] = slot.End[pair] = 0;
                }
            }
        }

        _writing = -1;
        _pending = 0;
    }

    private void Read()
    {
        while (_pending > 0)
        {
            var slot = _slots[(_next - _pending + SlotCount) % SlotCount];
            for (int pair = slot.Count - 1; pair >= 0; pair--)
            {
                if (!_queries.IsReady(slot.End[pair]) || !_queries.IsReady(slot.Start[pair]))
                {
                    return;
                }
            }

            Array.Clear(_sum);
            for (int pair = 0; pair < slot.Count; pair++)
            {
                _sum[slot.Step[pair]] += (_queries.Nanoseconds(slot.End[pair]) - _queries.Nanoseconds(slot.Start[pair])) / 1_000_000f;
            }

            Array.Copy(_sum, 0, _samples, _nextSample * FrameRecorder.MaxSteps, FrameRecorder.MaxSteps);
            _latencies[_nextSample] = _frame - slot.Frame;
            _nextSample = (_nextSample + 1) % SampleCapacity;
            SampleCount = Math.Min(SampleCount + 1, SampleCapacity);
            _pending--;
        }
    }

    private sealed class Slot
    {
        public readonly int[] Start = new int[MaxPairs];
        public readonly int[] End = new int[MaxPairs];
        public readonly int[] Step = new int[MaxPairs];
        public int Count;
        public long Frame;
    }
}
