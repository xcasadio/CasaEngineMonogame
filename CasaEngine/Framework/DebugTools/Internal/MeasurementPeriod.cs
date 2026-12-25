namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// The frames of one measured period: the work of each frame and the time of each step in it, in milliseconds. All the
/// memory is taken when the period is made; a frame added allocates nothing.
/// </summary>
internal sealed class MeasurementPeriod
{
    private readonly float[] _frames;
    private readonly float[] _steps;

    public MeasurementPeriod(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _frames = new float[capacity];
        _steps = new float[capacity * FrameRecorder.MaxSteps];
    }

    public int Count { get; private set; }

    public bool IsFull => Count == _frames.Length;

    /// <summary>Adds the last frame of the recorder.</summary>
    public void Add(FrameRecorder recorder) => Add(recorder, 0);

    public void Add(FrameRecorder recorder, int age)
    {
        if (IsFull)
        {
            return;
        }

        double toMs = 1000.0 / recorder.TicksPerSecond;
        _frames[Count] = (float)(recorder.GetFrameTicks(age) * toMs);
        for (int step = 0; step < recorder.StepCount; step++)
        {
            _steps[Count * FrameRecorder.MaxSteps + step] = (float)(recorder.GetStep(age, step).Total * toMs);
        }

        Count++;
    }

    public float Frame(int index) => _frames[index];

    public float Step(int index, int step) => _steps[index * FrameRecorder.MaxSteps + step];
}

/// <summary>The median of a set of times, the two quartiles around it and the 95th percentile.</summary>
internal readonly record struct Spread(float Median, float LowerQuartile, float UpperQuartile, float Percentile95)
{
    public static Spread Of(float[] values)
    {
        Array.Sort(values);
        int count = values.Length;
        return new Spread(values[count / 2], values[(count - 1) / 4], values[(count - 1) * 3 / 4], values[(count - 1) * 95 / 100]);
    }
}
