namespace CasaEngine.Framework.Splines;

// Arc length, measured along chords in the local space of the curve.
public sealed partial class Spline
{
    // The table keeps 64 distances per segment, each measured along two chords: one chord alone misses the tolerance of 1e-4 on
    // a segment that turns a lot.
    private const int StepsPerSegment = 64;
    private const int ChordsPerStep = 2;

    // The distance from the start of the curve to each step. Only the first SegmentCount * StepsPerSegment + 1 values
    // count: the array is kept and reused when the curve changes.
    private double[] _distances = [];
    private int _distancesRevision;
    private bool _hasDistances;

    /// <summary>
    /// The length of the curve in its local space, 0 without a segment. Measured along 128 chords per segment, a little short of
    /// the true length (less than 1e-4 of it on usual curves). A component with a scale does not have the same length in the
    /// world. Like every distance query, it allocates only when the curve grew since the last one.
    /// </summary>
    public float Length => SegmentCount == 0 ? 0f : (float)GetDistances()[SegmentCount * StepsPerSegment];

    /// <exception cref="ArgumentOutOfRangeException">The curve has no such segment.</exception>
    public float GetSegmentLength(int segment)
    {
        ThrowIfNotAnItem(segment, SegmentCount, nameof(segment), "segments");
        var distances = GetDistances();
        return (float)(distances[(segment + 1) * StepsPerSegment] - distances[segment * StepsPerSegment]);
    }

    /// <summary>
    /// The place at <paramref name="distance"/> from the start, along the curve: steady distances give a steady speed. Outside
    /// [0, <see cref="Length"/>], an open curve gives its nearest end and a closed one goes round again.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="distance"/> is not finite.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The curve has no segment.</exception>
    public SplineLocation GetLocationAtDistance(float distance)
    {
        ThrowIfNotFinite(distance, nameof(distance));
        int segments = SegmentCount;
        if (segments == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(distance), distance, "The spline has no segment.");
        }

        var distances = GetDistances();
        int steps = segments * StepsPerSegment;
        double length = distances[steps];
        double target = distance;
        if (_closed && length > 0.0 && (target < 0.0 || distance >= (float)length))
        {
            // Length itself, rounded to a float, is the start again.
            target = distance == (float)length ? 0.0 : target % length;
            if (target < 0.0)
            {
                target += length;
            }
        }

        if (target <= 0.0)
        {
            return new SplineLocation(0, 0f);
        }

        if (target >= length || (!_closed && distance >= (float)length))
        {
            return new SplineLocation(segments - 1, 1f);
        }

        // The last step that starts at or before the target. The next one starts after it, so this one has a length.
        int low = 0;
        int high = steps - 1;
        while (low < high)
        {
            int middle = (low + high + 1) >> 1;
            if (distances[middle] <= target)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        double share = (target - distances[low]) / (distances[low + 1] - distances[low]);
        return new SplineLocation(low / StepsPerSegment, (float)((low % StepsPerSegment + share) / StepsPerSegment));
    }

    /// <summary>The distance from the start of the curve to a place, along the curve.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The place is not on the curve.</exception>
    public float GetDistanceAtLocation(SplineLocation location)
    {
        ThrowIfNotALocation(location, nameof(location));
        var distances = GetDistances();
        double step = location.T * (double)StepsPerSegment;
        int index = Math.Min((int)step, StepsPerSegment - 1);
        int first = location.Segment * StepsPerSegment + index;
        return (float)(distances[first] + (distances[first + 1] - distances[first]) * (step - index));
    }

    private double[] GetDistances()
    {
        if (_hasDistances && _distancesRevision == Revision)
        {
            return _distances;
        }

        int segments = SegmentCount;
        if (_distances.Length < segments * StepsPerSegment + 1)
        {
            _distances = new double[segments * StepsPerSegment + 1];
        }

        _distances[0] = 0.0;
        double total = 0.0;
        for (int segment = 0; segment < segments; segment++)
        {
            var cubic = GetCubic(segment);
            cubic.Position(0.0, out double x, out double y, out double z);
            for (int chord = 1; chord <= StepsPerSegment * ChordsPerStep; chord++)
            {
                cubic.Position(chord / (double)(StepsPerSegment * ChordsPerStep), out double nextX, out double nextY, out double nextZ);
                double dx = nextX - x, dy = nextY - y, dz = nextZ - z;
                total += Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (chord % ChordsPerStep == 0)
                {
                    _distances[segment * StepsPerSegment + chord / ChordsPerStep] = total;
                }

                x = nextX;
                y = nextY;
                z = nextZ;
            }
        }

        _distancesRevision = Revision;
        _hasDistances = true;
        return _distances;
    }
}
