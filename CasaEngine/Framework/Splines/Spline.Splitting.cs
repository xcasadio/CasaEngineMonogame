using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Splines;

// Edits that start from the shape of the curve.
public sealed partial class Spline
{
    /// <summary>
    /// Adds a point on the curve, at <paramref name="t"/> of a segment, as a single change, and returns its index. A linear or a
    /// Bezier curve keeps its shape: the tangents around the point are cut with the segment. A Catmull-Rom curve goes through the
    /// new point but changes a little around it. The channels keep their value at that place, and the ranges stay where they were.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The curve has no such segment, or <paramref name="t"/> is not strictly between 0 and 1.</exception>
    public int SplitSegment(int segment, float t)
    {
        ThrowIfNotifying();
        ThrowIfNotAnItem(segment, SegmentCount, nameof(segment), "segments");
        if (!(t > 0f && t < 1f))
        {
            throw new ArgumentOutOfRangeException(nameof(t), t, "A segment is split strictly between 0 and 1.");
        }

        var point = new SplinePoint(EvaluatePosition(segment, t));
        GetSegmentPoints(segment, out _, out int startIndex, out int endIndex, out _);
        var start = _points[startIndex];
        var end = _points[endIndex];
        if (_interpolation == SplineInterpolation.Bezier)
        {
            CutTangents(ref start, ref point, ref end, t);
        }

        ThrowIfNotFinite(point);
        _points[startIndex] = start;
        _points[endIndex] = end;
        InsertPointInSegment(segment + 1, segment, t, point);
        ReportChange();
        return segment + 1;
    }

    /// <summary>
    /// Sets every tangent to the one that gives <see cref="SplineInterpolation.Bezier"/> the shape of
    /// <see cref="SplineInterpolation.CatmullRom"/>, as a single change. The mode stays as it is.
    /// </summary>
    public void ComputeSmoothTangents()
    {
        ThrowIfNotifying();
        int count = _points.Count;
        var tangents = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            var before = _points[_closed ? (i + count - 1) % count : Math.Max(i - 1, 0)].Position;
            var after = _points[_closed ? (i + 1) % count : Math.Min(i + 1, count - 1)].Position;

            // A third of the Catmull-Rom derivative at the point, which is half the way from the point before to the one after.
            tangents[i] = new Vector3(Sixth(before.X, after.X), Sixth(before.Y, after.Y), Sixth(before.Z, after.Z));
        }

        bool changed = false;
        for (int i = 0; i < count; i++)
        {
            var smooth = _points[i] with { TangentIn = Vector3.Zero - tangents[i], TangentOut = tangents[i] };
            changed |= !SameBits(_points[i], smooth);
            _points[i] = smooth;
        }

        if (changed)
        {
            ReportChange();
        }

        // In double, where the difference of two floats cannot overflow.
        static float Sixth(double before, double after) => (float)((after - before) / 6.0);
    }

    // De Casteljau in double, on the offsets from the points.
    private static void CutTangents(ref SplinePoint start, ref SplinePoint point, ref SplinePoint end, float t)
    {
        var (inX, outX) = Cut(start.Position.X, start.TangentOut.X, end.TangentIn.X, end.Position.X, t);
        var (inY, outY) = Cut(start.Position.Y, start.TangentOut.Y, end.TangentIn.Y, end.Position.Y, t);
        var (inZ, outZ) = Cut(start.Position.Z, start.TangentOut.Z, end.TangentIn.Z, end.Position.Z, t);
        point = point with { TangentIn = new Vector3(inX, inY, inZ), TangentOut = new Vector3(outX, outY, outZ) };
        start = start with { TangentOut = start.TangentOut * t };
        end = end with { TangentIn = end.TangentIn * (1f - t) };

        // At t, both tangents of the new point follow the derivative there: a third of it, by the length of each half.
        static (float In, float Out) Cut(double start, double tangentOut, double tangentIn, double end, double t)
        {
            double s = 1.0 - t;
            double third = s * s * tangentOut + 2.0 * s * t * (end + tangentIn - start - tangentOut) - t * t * tangentIn;
            return ((float)(-t * third), (float)(s * third));
        }
    }
}
