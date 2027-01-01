using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// The samples of a trail element (ADR-0380): the world positions of its base and tip and the time of the effect at each sample,
/// in a ring allocated once. The logic keeps the last <see cref="MaxSamples"/> samples; the ring holds one more, so that the
/// view of the step before the last commit (<see cref="EffectTrailView"/>) stays readable after the next sample.
/// </summary>
internal sealed class EffectTrailSamples
{
    private readonly Vector3[] _bases;
    private readonly Vector3[] _tips;
    private readonly double[] _times;
    private int _head = -1;
    private int _stored;
    private long _added;

    public EffectTrailSamples(int maxSamples, double segmentLifetimeSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxSamples, VisualEffectTrailElement.MinSamples);
        MaxSamples = maxSamples;
        SegmentLifetimeSeconds = segmentLifetimeSeconds;
        int capacity = maxSamples + 1;
        _bases = new Vector3[capacity];
        _tips = new Vector3[capacity];
        _times = new double[capacity];
    }

    /// <summary>How many samples the logic keeps.</summary>
    public int MaxSamples { get; }

    /// <summary>How long a segment is drawn, in seconds of the effect.</summary>
    public double SegmentLifetimeSeconds { get; }

    /// <summary>The samples the logic keeps, the most recent first.</summary>
    public EffectTrailView Logic => new(_head, Math.Min(_stored, MaxSamples), _added);

    /// <summary>Adds a sample; the oldest one is overwritten once the ring is full. Allocates nothing.</summary>
    public void Add(Vector3 basePosition, Vector3 tipPosition, double time)
    {
        _head = (_head + 1) % _times.Length;
        _bases[_head] = basePosition;
        _tips[_head] = tipPosition;
        _times[_head] = time;
        _stored = Math.Min(_stored + 1, _times.Length);
        _added++;
    }

    /// <summary>
    /// <paramref name="view"/> without the samples overwritten or forgotten since it was taken: the ring keeps one sample more than
    /// the logic, so the view of the step before the last commit stays whole after one new sample (ADR-0380).
    /// </summary>
    public EffectTrailView Readable(EffectTrailView view)
    {
        long since = _added - view.Serial;
        int left = since >= _stored ? 0 : _stored - (int)since;
        return view with { Count = Math.Clamp(view.Count, 0, left) };
    }

    /// <summary>
    /// Moves every stored sample by <paramref name="offset"/>, those only older views still read included: the samples are world
    /// coordinates, which an origin shift changes (ADR-0323). Allocates nothing.
    /// </summary>
    public void Translate(Vector3 offset)
    {
        for (int index = 0; index < _times.Length; index++)
        {
            _bases[index] += offset;
            _tips[index] += offset;
        }
    }

    /// <summary>Forgets every sample.</summary>
    public void Clear()
    {
        _head = -1;
        _stored = 0;
    }

    /// <summary>The sample <paramref name="age"/> places before the most recent one of <paramref name="view"/> (0 is the most recent).</summary>
    public void Get(EffectTrailView view, int age, out Vector3 basePosition, out Vector3 tipPosition, out double time)
    {
        if ((uint)age >= (uint)view.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(age), age, "The view does not hold this sample.");
        }

        int index = (view.Head - age + _times.Length) % _times.Length;
        basePosition = _bases[index];
        tipPosition = _tips[index];
        time = _times[index];
    }

    /// <summary>The time of the sample <paramref name="age"/> places before the most recent one of <paramref name="view"/>.</summary>
    public double GetTime(EffectTrailView view, int age)
    {
        Get(view, age, out _, out _, out double time);
        return time;
    }

    /// <summary>
    /// The segments of <paramref name="view"/> still drawn at <paramref name="time"/>, the most recent first: a segment links the
    /// samples <c>k</c> and <c>k + 1</c> and lives while its most recent sample is younger than the lifetime, within
    /// <see cref="EffectTrack.StepSnapSeconds"/>, so that a lifetime of <c>1 / c</c> keeps exactly one step.
    /// </summary>
    public int CountLivingSegments(EffectTrailView view, double time)
    {
        int segments = 0;
        for (int age = 0; age + 1 < view.Count; age++)
        {
            if (time - GetTime(view, age) >= SegmentLifetimeSeconds - EffectTrack.StepSnapSeconds)
            {
                break;
            }

            segments++;
        }

        return segments;
    }
}

/// <summary>
/// A view of the samples of a trail: the index of its most recent sample in the ring, how many samples it holds, and how many
/// samples the ring had received when it was taken.
/// </summary>
internal readonly record struct EffectTrailView(int Head, int Count, long Serial);
