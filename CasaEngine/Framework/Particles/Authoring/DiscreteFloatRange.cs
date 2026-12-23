namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>Uniform samples from <c>origin + step * index</c> for <c>0 &lt;= index &lt; count</c>.</summary>
public sealed record DiscreteFloatRange
{
    public float Origin { get; }
    public float Step { get; }
    public int Count { get; }

    public DiscreteFloatRange(float origin, float step, int count)
    {
        if (!float.IsFinite(origin))
        {
            throw new ArgumentOutOfRangeException(nameof(origin), "The grid origin must be finite.");
        }

        if (!float.IsFinite(step) || step <= 0.0f)
        {
            throw new ArgumentOutOfRangeException(nameof(step), "The grid step must be positive and finite.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        Origin = origin;
        Step = step;
        Count = count;

        float last = ValueAt(count - 1);
        if (!float.IsFinite(last))
        {
            throw new ArgumentOutOfRangeException(nameof(count), "The grid endpoint must be a finite single-precision value.");
        }

        if (count > 1 && !HasDistinctValues(last))
        {
            throw new ArgumentOutOfRangeException(nameof(step), "Adjacent points of the grid round to the same single-precision value.");
        }
    }

    public float Sample(ref ParticleRandom random)
        => Count == 1 ? Origin : ValueAt(random.NextUniformIndex(Count));

    private float ValueAt(int index)
        => (float)Math.FusedMultiplyAdd(Step, index, Origin);

    private bool HasDistinctValues(float lastValue)
    {
        if (Step > MathF.Max(Spacing(Binade(Origin)), Spacing(Binade(lastValue))))
        {
            return true;
        }

        // In each signed exponent band, the rounded float values are equally spaced.
        // Below that spacing no float can be skipped. At equal spacing, midpoint ties can alternate between repeats and skips.
        int last = Count - 1;
        int first = 0;
        while (first < last)
        {
            float start = ValueAt(first);
            int band = Binade(start);
            int end = LastIndexInBand(first, last, band);
            if (end > first)
            {
                float spacing = Spacing(band);
                if (Step < spacing && Math.Abs(BitConverter.SingleToInt32Bits(ValueAt(end)) - BitConverter.SingleToInt32Bits(start)) < end - first)
                {
                    return false;
                }

                if (Step == spacing)
                {
                    float next = ValueAt(first + 1);
                    if (next == start || (end - first >= 2 && ValueAt(first + 2) == next))
                    {
                        return false;
                    }
                }
            }

            if (end < last && ValueAt(end) == ValueAt(end + 1))
            {
                return false; // The two signed zeroes are not distinct values.
            }

            first = end + 1;
        }

        return true;
    }

    private int LastIndexInBand(int low, int high, int band)
    {
        while (low < high)
        {
            int middle = low + (high - low + 1) / 2;
            if (Binade(ValueAt(middle)) == band)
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

    private static int Binade(float value) => BitConverter.SingleToInt32Bits(value) >>> 23;

    private static float Spacing(int band) => MathF.ScaleB(1.0f, Math.Max(-149, (band & 0xff) - 150));
}
