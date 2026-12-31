using System.Diagnostics;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>What one step cost in one frame, in ticks of the clock of the recorder.</summary>
/// <param name="Total">Time spent in the step, its nested steps included.</param>
/// <param name="Self">Time spent in the step, its nested steps left out.</param>
/// <param name="Calls">Times the step was opened.</param>
internal readonly record struct FrameStepSample(long Total, long Self, int Calls);

/// <summary>
/// Records the steps of the last <see cref="FrameCapacity"/> frames of one game (ADR-0506). A step is a name under a
/// parent step. All the memory is taken when the recorder is made: recording allocates nothing.
/// </summary>
/// <remarks>
/// <see cref="BeginFrame"/> makes it the recorder of the calling thread, <see cref="EndFrame"/> withdraws it. A frame
/// that ends with an open step, or closes a step that is not open, is discarded and counted.
/// </remarks>
internal sealed class FrameRecorder
{
    public const int MaxSteps = 128;
    public const int MaxDepth = 16;
    public const int FrameCapacity = 600;

    private static readonly int CounterCount = Enum.GetValues<FrameCounter>().Length;

    private readonly Func<long> _timestamp;

    // The steps met so far.
    private readonly string[] _names = new string[MaxSteps];
    private readonly int[] _parents = new int[MaxSteps];

    private readonly bool[] _isDrawn = new bool[MaxSteps];

    // The frame being recorded.
    private readonly FrameStepSample[] _current = new FrameStepSample[MaxSteps];
    private readonly int[] _openSteps = new int[MaxDepth];
    private readonly long[] _openStarts = new long[MaxDepth];
    private readonly long[] _openChildren = new long[MaxDepth];
    private int _depth;
    private int _skipped;
    private bool _isBroken;
    private bool _isInFrame;
    private long _frameStart;

    // The frames kept, as a ring.
    private readonly FrameStepSample[] _history = new FrameStepSample[FrameCapacity * MaxSteps];
    private readonly long[] _frameTicks = new long[FrameCapacity];
    private readonly int[] _currentCounts = new int[CounterCount];
    private readonly int[] _countHistory = new int[FrameCapacity * CounterCount];
    private int _next;

    public FrameRecorder()
        : this(Stopwatch.GetTimestamp, Stopwatch.Frequency)
    {
    }

    /// <param name="timestamp">The clock.</param>
    /// <param name="ticksPerSecond">Unit of the clock.</param>
    public FrameRecorder(Func<long> timestamp, long ticksPerSecond)
    {
        ArgumentNullException.ThrowIfNull(timestamp);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(ticksPerSecond, 0);
        _timestamp = timestamp;
        TicksPerSecond = ticksPerSecond;
    }

    public long TicksPerSecond { get; }

    /// <summary>Times the drawn steps on the graphics card; null without it.</summary>
    public GpuFrameTimer Gpu { get; set; }

    /// <summary>The step is <c>draw</c> or one nested in it: the graphics card has work there.</summary>
    public bool IsDrawnStep(int step) => _isDrawn[CheckStep(step)];

    /// <summary>Frames that can be read, at most <see cref="FrameCapacity"/>.</summary>
    public int FrameCount { get; private set; }

    public int DiscardedFrames { get; private set; }

    /// <summary>Steps not recorded because <see cref="MaxSteps"/> or <see cref="MaxDepth"/> was reached.</summary>
    public int OverflowCount { get; private set; }

    public int StepCount { get; private set; }

    public string GetStepName(int step) => _names[CheckStep(step)];

    /// <summary>The index of the step this one is nested in, or -1.</summary>
    public int GetStepParent(int step) => _parents[CheckStep(step)];

    /// <param name="age">0 for the last frame recorded.</param>
    public long GetFrameTicks(int age) => _frameTicks[Slot(age)];

    /// <param name="age">0 for the last frame recorded.</param>
    /// <param name="step">Index of the step, below <see cref="StepCount"/>.</param>
    public FrameStepSample GetStep(int age, int step) => _history[Slot(age) * MaxSteps + CheckStep(step)];

    /// <param name="age">0 for the last frame recorded.</param>
    /// <param name="counter">The count to read.</param>
    public int GetCount(int age, FrameCounter counter) => _countHistory[Slot(age) * CounterCount + (int)counter];

    public bool IsInFrame => _isInFrame;

    /// <summary>A step was opened and not closed.</summary>
    public bool HasOpenStep => _depth > 0 || _skipped > 0;

    /// <summary>Drops the frame being recorded, if any, without counting it.</summary>
    public void Abandon()
    {
        _isInFrame = false;
        FrameProfiler.Detach(this);
    }

    public void BeginFrame()
    {
        Array.Clear(_current);
        Array.Clear(_currentCounts);
        _depth = 0;
        _skipped = 0;
        _isBroken = false;
        _isInFrame = true;
        Gpu?.BeginFrame();
        FrameProfiler.Attach(this);
        _frameStart = _timestamp();
    }

    /// <returns>True when the frame is kept.</returns>
    public bool EndFrame()
    {
        if (!_isInFrame)
        {
            return false;
        }

        var end = _timestamp();
        _isInFrame = false;
        FrameProfiler.Detach(this);

        var keep = !_isBroken && _depth == 0 && _skipped == 0;
        Gpu?.EndFrame(keep);
        if (!keep)
        {
            DiscardedFrames++;
            return false;
        }

        Array.Copy(_current, 0, _history, _next * MaxSteps, MaxSteps);
        Array.Copy(_currentCounts, 0, _countHistory, _next * CounterCount, CounterCount);
        _frameTicks[_next] = end - _frameStart;
        _next = (_next + 1) % FrameCapacity;
        FrameCount = Math.Min(FrameCount + 1, FrameCapacity);
        return true;
    }

    public void Begin(string name)
    {
        var step = _skipped == 0 && _depth < MaxDepth ? FindOrAdd(name, _depth == 0 ? -1 : _openSteps[_depth - 1]) : -1;
        if (step < 0)
        {
            // Its time stays in the step around it.
            _skipped++;
            OverflowCount++;
            return;
        }

        _openSteps[_depth] = step;
        _openChildren[_depth] = 0;
        _openStarts[_depth] = _timestamp();
        _depth++;
        if (_isDrawn[step])
        {
            Gpu?.Open(step);
        }
    }

    public void End()
    {
        if (_skipped > 0)
        {
            _skipped--;
            return;
        }

        if (_depth == 0)
        {
            _isBroken = true;
            return;
        }

        var end = _timestamp();
        _depth--;
        var elapsed = end - _openStarts[_depth];
        var step = _openSteps[_depth];
        if (_isDrawn[step])
        {
            Gpu?.Close();
        }

        var sample = _current[step];
        _current[step] = new FrameStepSample(sample.Total + elapsed, sample.Self + elapsed - _openChildren[_depth], sample.Calls + 1);
        if (_depth > 0)
        {
            _openChildren[_depth - 1] += elapsed;
        }
    }

    /// <summary>A world size is kept as the largest given, so two views of one world do not count it twice; the other
    /// counts add up.</summary>
    public void Count(FrameCounter counter, int value)
    {
        var index = (int)counter;
        _currentCounts[index] = counter is FrameCounter.IndexedEntities or FrameCounter.UnboundedEntities
            ? Math.Max(_currentCounts[index], value)
            : _currentCounts[index] + value;
    }

    private int FindOrAdd(string name, int parent)
    {
        for (var i = 0; i < StepCount; i++)
        {
            if (_parents[i] == parent && string.Equals(_names[i], name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        if (StepCount == MaxSteps)
        {
            return -1;
        }

        _names[StepCount] = name;
        _parents[StepCount] = parent;
        _isDrawn[StepCount] = parent < 0 ? name == "draw" : _isDrawn[parent];
        return StepCount++;
    }

    private int CheckStep(int step)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(step);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(step, StepCount);
        return step;
    }

    private int Slot(int age)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(age);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(age, FrameCount);
        return (_next - 1 - age + FrameCapacity) % FrameCapacity;
    }
}
