using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Splines;

/// <summary>Length of a <see cref="Spline"/> and conversions between a distance and a place on it (ADR-0391).</summary>
public class SplineArcLengthTests
{
    private static readonly Vector3[] Points =
    [
        new(0, 0, 0), new(1, 0, 0), new(40, 5, -3), new(42, 30, 10), new(-10, 80, 2), new(-60, 20, 25),
    ];

    private static Spline CreateSpline(SplineInterpolation interpolation, bool closed)
    {
        var spline = new Spline { Interpolation = interpolation, Closed = closed };
        for (int i = 0; i < Points.Length; i++)
        {
            spline.AddPoint(new SplinePoint(Points[i], new Vector3(-3 * i, 2, 1), new Vector3(4, 3 * i, -2)));
        }

        return spline;
    }

    // Independent of the table: the polynomial of the segment in double, from the points the curve gives.
    private static double MeasureSegment(Spline spline, int segment, double from, double to, int chords)
    {
        int count = spline.PointCount;
        int Index(int index) => spline.Closed ? (index + count) % count : Math.Clamp(index, 0, count - 1);
        var before = spline.GetPoint(Index(segment - 1));
        var start = spline.GetPoint(Index(segment));
        var end = spline.GetPoint(Index(segment + 1));
        var after = spline.GetPoint(Index(segment + 2));

        double total = 0.0;
        var previous = At(from);
        for (int i = 1; i <= chords; i++)
        {
            var next = At(from + (to - from) * i / chords);
            total += Math.Sqrt(Square(next.X - previous.X) + Square(next.Y - previous.Y) + Square(next.Z - previous.Z));
            previous = next;
        }

        return total;

        (double X, double Y, double Z) At(double t) => (
            Axis(before.Position.X, start.Position.X, start.TangentOut.X, end.TangentIn.X, end.Position.X, after.Position.X, t),
            Axis(before.Position.Y, start.Position.Y, start.TangentOut.Y, end.TangentIn.Y, end.Position.Y, after.Position.Y, t),
            Axis(before.Position.Z, start.Position.Z, start.TangentOut.Z, end.TangentIn.Z, end.Position.Z, after.Position.Z, t));

        double Axis(double p0, double p1, double tangentOut, double tangentIn, double p2, double p3, double t)
        {
            double s = 1.0 - t;
            return spline.Interpolation switch
            {
                SplineInterpolation.Linear => s * p1 + t * p2,
                SplineInterpolation.CatmullRom => 0.5 * (2.0 * p1 + (p2 - p0) * t + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t * t
                                                         + (3.0 * p1 - p0 - 3.0 * p2 + p3) * t * t * t),
                _ => s * s * s * p1 + 3.0 * s * s * t * (p1 + tangentOut) + 3.0 * s * t * t * (p2 + tangentIn) + t * t * t * p2,
            };
        }

        static double Square(double value) => value * value;
    }

    private static void AssertRelative(double expected, double actual, double tolerance)
        => Assert.True(Math.Abs(expected - actual) <= tolerance * Math.Abs(expected), $"{expected} expected, {actual} given");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALinearCurve_HasTheLengthOfItsLines(bool closed)
    {
        var spline = CreateSpline(SplineInterpolation.Linear, closed);
        double expected = 0.0;
        for (int i = 0; i < spline.SegmentCount; i++)
        {
            double line = Vector3.Distance(Points[i], Points[(i + 1) % Points.Length]);
            AssertRelative(line, spline.GetSegmentLength(i), 1e-6);
            expected += line;
        }

        AssertRelative(expected, spline.Length, 1e-6);
    }

    [Theory]
    [InlineData(SplineInterpolation.CatmullRom, false)]
    [InlineData(SplineInterpolation.CatmullRom, true)]
    [InlineData(SplineInterpolation.Bezier, false)]
    [InlineData(SplineInterpolation.Bezier, true)]
    public void TheLength_IsWithinItsTolerance(SplineInterpolation interpolation, bool closed)
    {
        var spline = CreateSpline(interpolation, closed);
        double expected = 0.0;
        for (int i = 0; i < spline.SegmentCount; i++)
        {
            expected += MeasureSegment(spline, i, 0.0, 1.0, 4096);
        }

        AssertRelative(expected, spline.Length, 1e-4);
    }

    [Theory]
    [InlineData(SplineInterpolation.Linear, false)]
    [InlineData(SplineInterpolation.CatmullRom, true)]
    [InlineData(SplineInterpolation.Bezier, true)]
    public void EvenDistances_GiveEvenArcs(SplineInterpolation interpolation, bool closed)
    {
        const int steps = 97;
        var spline = CreateSpline(interpolation, closed);
        double step = spline.Length / (double)steps;
        double travelled = 0.0;
        var previous = new SplineLocation(0, 0f);
        for (int i = 1; i < steps; i++)
        {
            var location = spline.GetLocationAtDistance((float)(i * step));
            double arc = previous.Segment == location.Segment
                ? MeasureSegment(spline, location.Segment, previous.T, location.T, 512)
                : MeasureSegment(spline, previous.Segment, previous.T, 1.0, 512) + MeasureSegment(spline, location.Segment, 0.0, location.T, 512);
            for (int segment = previous.Segment + 1; segment < location.Segment; segment++)
            {
                arc += MeasureSegment(spline, segment, 0.0, 1.0, 512);
            }

            // Each arc within a hundredth, which bounds the speed, and no drift along the curve.
            AssertRelative(step, arc, 1e-2);
            travelled += arc;
            Assert.True(Math.Abs(travelled - i * step) < 2e-4 * spline.Length);
            previous = location;
        }
    }

    [Theory]
    [InlineData(SplineInterpolation.Linear, false)]
    [InlineData(SplineInterpolation.CatmullRom, false)]
    [InlineData(SplineInterpolation.CatmullRom, true)]
    [InlineData(SplineInterpolation.Bezier, true)]
    public void ADistance_ComesBackThroughItsLocation(SplineInterpolation interpolation, bool closed)
    {
        var spline = CreateSpline(interpolation, closed);
        for (int i = 0; i < 1000; i++)
        {
            float distance = spline.Length * i / 1000f;

            Assert.Equal(distance, spline.GetDistanceAtLocation(spline.GetLocationAtDistance(distance)), 1e-3f);
        }

        float start = 0f;
        for (int segment = 0; segment < spline.SegmentCount; segment++)
        {
            Assert.Equal(start, spline.GetDistanceAtLocation(new SplineLocation(segment, 0f)), 1e-3f);
            start += spline.GetSegmentLength(segment);
        }

        Assert.Equal(spline.Length, spline.GetDistanceAtLocation(new SplineLocation(spline.SegmentCount - 1, 1f)));
    }

    [Fact]
    public void ADistanceOutsideAnOpenCurve_GivesTheNearestEnd()
    {
        var spline = CreateSpline(SplineInterpolation.CatmullRom, closed: false);

        Assert.Equal(new SplineLocation(0, 0f), spline.GetLocationAtDistance(-1f));
        Assert.Equal(new SplineLocation(0, 0f), spline.GetLocationAtDistance(0f));
        Assert.Equal(new SplineLocation(4, 1f), spline.GetLocationAtDistance(spline.Length));
        Assert.Equal(new SplineLocation(4, 1f), spline.GetLocationAtDistance(1e30f));
    }

    [Fact]
    public void ADistanceOutsideAClosedCurve_GoesRoundAgain()
    {
        var spline = CreateSpline(SplineInterpolation.Linear, closed: true);
        float length = spline.Length;

        Assert.Equal(new SplineLocation(0, 0f), spline.GetLocationAtDistance(length));
        AssertSamePlace(10f, 10f + length);
        AssertSamePlace(10f, 10f + 3f * length);
        AssertSamePlace(length - 10f, -10f);

        void AssertSamePlace(float expected, float distance)
        {
            var location = spline.GetLocationAtDistance(distance);
            Assert.Equal(expected, spline.GetDistanceAtLocation(location), 1e-2f);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACurveWithoutLength_GivesItsStart(bool closed)
    {
        var spline = new Spline { Closed = closed };
        Assert.Equal(0f, spline.Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => spline.GetLocationAtDistance(0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => spline.GetSegmentLength(0));

        spline.AddPoint(new SplinePoint(Vector3.One));
        spline.AddPoint(new SplinePoint(Vector3.One));
        Assert.Equal(0f, spline.Length);
        Assert.Equal(0, spline.GetLocationAtDistance(0f).Segment);
        Assert.Equal(0f, spline.GetDistanceAtLocation(spline.GetLocationAtDistance(5f)));
        Assert.Throws<ArgumentException>(() => spline.GetLocationAtDistance(float.NaN));
        Assert.Throws<ArgumentException>(() => spline.GetLocationAtDistance(float.PositiveInfinity));
    }

    [Fact]
    public void ADistance_IsFoundPastPointsAtTheSamePlace()
    {
        var spline = new Spline { Interpolation = SplineInterpolation.Linear };
        foreach (float x in new[] { 0f, 10f, 10f, 20f })
        {
            spline.AddPoint(new SplinePoint(new Vector3(x, 0, 0)));
        }

        Assert.Equal(15f, spline.EvaluatePosition(spline.GetLocationAtDistance(15f)).X, 1e-4f);
        Assert.Equal(10f, spline.EvaluatePosition(spline.GetLocationAtDistance(10f)).X, 1e-4f);
    }

    [Fact]
    public void TheLength_FollowsEveryChange()
    {
        var spline = CreateSpline(SplineInterpolation.Linear, closed: false);
        float length = spline.Length;

        spline.SetPointPosition(5, Points[4]);
        Assert.Equal(length - Vector3.Distance(Points[4], Points[5]), spline.Length, 1e-3f);

        using (spline.BeginEdit())
        {
            spline.RemovePoint(0);
            Assert.Equal(length - Vector3.Distance(Points[4], Points[5]) - 1f, spline.Length, 1e-3f);
        }

        Assert.Equal(length - Vector3.Distance(Points[4], Points[5]), spline.Length, 1e-3f);
        spline.SetPointPosition(5, Points[5]);
        Assert.Equal(length, spline.Length, 1e-3f);
    }

    [Fact]
    public void ReadingDistances_AllocatesNothingOnceTheTableIsBuilt()
    {
        var spline = CreateSpline(SplineInterpolation.CatmullRom, closed: true);
        float sum = spline.Length;
        sum += spline.GetDistanceAtLocation(spline.GetLocationAtDistance(1f));
        var point = spline.GetPoint(0).Position;

        long before = AllocationWindow.Start();
        for (int i = 0; i < 1000; i++)
        {
            sum += spline.GetDistanceAtLocation(spline.GetLocationAtDistance(i));
            if (i % 100 == 0)
            {
                // A change that adds no point builds the table again in the same array.
                spline.SetPointPosition(0, point + new Vector3(i, 0, 0));
            }
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(float.IsFinite(sum));
    }
}
