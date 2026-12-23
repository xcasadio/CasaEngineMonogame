using System.Globalization;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Splines;

/// <summary>Positions, derivatives and directions of a <see cref="Spline"/> in its three modes (ADR-0391).</summary>
public class SplineEvaluationTests
{
    // Irregular points at large coordinates, as those of a race track.
    private static readonly Vector3[] TrackPoints =
    [
        new(1593.86609f, 943.755737f, 102.217514f), new(1325.83545f, 832.348f, 53.6925468f),
        new(1195.86243f, 693.090454f, 32.3657455f), new(1098.04626f, 485.563965f, 44.23577f),
        new(-713.25f, 12.0625f, -0f), new(-713.3f, 1e-3f, 871.115f), new(402.5f, 1720.9f, 12.75f),
    ];

    private static Spline CreateSpline(IEnumerable<Vector3> points, bool closed, SplineInterpolation interpolation = SplineInterpolation.CatmullRom)
    {
        var spline = new Spline { Closed = closed, Interpolation = interpolation };
        foreach (var point in points)
        {
            spline.AddPoint(new SplinePoint(point));
        }

        return spline;
    }

    private static Spline CreateBezier(bool closed = false)
    {
        var spline = new Spline { Closed = closed, Interpolation = SplineInterpolation.Bezier };
        spline.AddPoint(new SplinePoint(new Vector3(0, 0, 0), new Vector3(-1, 0, 2), new Vector3(3, 1, 0)));
        spline.AddPoint(new SplinePoint(new Vector3(10, 5, -2), new Vector3(-4, 2, 1), new Vector3(1, -3, 2)));
        spline.AddPoint(new SplinePoint(new Vector3(12, -5, 7), new Vector3(0, 4, 0), new Vector3(2, 2, 2)));
        return spline;
    }

    private static (int X, int Y, int Z) Bits(Vector3 value)
        => (BitConverter.SingleToInt32Bits(value.X), BitConverter.SingleToInt32Bits(value.Y), BitConverter.SingleToInt32Bits(value.Z));

    private static int CountDifferences(Spline spline, Vector3[] points, int samples)
    {
        int differences = 0;
        int count = points.Length;
        for (int segment = 0; segment < count; segment++)
        {
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                var expected = Vector3.CatmullRom(
                    points[(segment - 1 + count) % count], points[segment], points[(segment + 1) % count], points[(segment + 2) % count], t);
                if (Bits(expected) != Bits(spline.EvaluatePosition(segment, t)))
                {
                    differences++;
                }
            }
        }

        return differences;
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(7)]
    public void AClosedCatmullRomCurve_HasTheBitsOfMonoGame(int pointCount)
    {
        var points = TrackPoints[..pointCount];
        var spline = CreateSpline(points, closed: true);

        for (int samples = 1; samples <= 40; samples++)
        {
            Assert.Equal(0, CountDifferences(spline, points, samples));
        }
    }

    [Fact]
    public void OneBitInOnePoint_IsSeenByTheComparison()
    {
        var moved = (Vector3[])TrackPoints.Clone();
        moved[2].Y = MathF.BitIncrement(moved[2].Y);

        Assert.NotEqual(0, CountDifferences(CreateSpline(moved, closed: true), TrackPoints, 40));
    }

    // Frozen results: a MonoGame update that changes Vector3.CatmullRom would otherwise pass unseen.
    [Theory]
    [InlineData(0, 0.3f, "44CA0BF6 445791DC 42C1E437")]
    [InlineData(3, 0.7f, "C3790358 43009348 C250F5FB")]
    [InlineData(6, 1f, "44C73BB7 446BF05E 42CC6F5F")]
    public void CatmullRom_KeepsItsFrozenBits(int segment, float t, string expected)
    {
        var (x, y, z) = Bits(CreateSpline(TrackPoints, closed: true).EvaluatePosition(segment, t));

        Assert.Equal(expected, string.Create(CultureInfo.InvariantCulture, $"{x:X8} {y:X8} {z:X8}"));
    }

    [Fact]
    public void TheEndsOfAnOpenCurve_RepeatTheEndPoint()
    {
        var p = TrackPoints;
        var spline = CreateSpline(p, closed: false);

        Assert.Equal(Bits(Vector3.CatmullRom(p[0], p[0], p[1], p[2], 0.3f)), Bits(spline.EvaluatePosition(0, 0.3f)));
        Assert.Equal(Bits(Vector3.CatmullRom(p[4], p[5], p[6], p[6], 0.3f)), Bits(spline.EvaluatePosition(5, 0.3f)));

        var two = CreateSpline(p[..2], closed: false);
        Assert.Equal(Bits(Vector3.CatmullRom(p[0], p[0], p[1], p[1], 0.3f)), Bits(two.EvaluatePosition(0, 0.3f)));
    }

    [Fact]
    public void Linear_IsAStraightLine()
    {
        var spline = CreateSpline([Vector3.Zero, new Vector3(4, 0, 0), new Vector3(4, 8, 0)], closed: true, SplineInterpolation.Linear);

        Assert.Equal(new Vector3(1, 0, 0), spline.EvaluatePosition(0, 0.25f));
        Assert.Equal(new Vector3(4, 4, 0), spline.EvaluatePosition(1, 0.5f));
        Assert.Equal(new Vector3(2, 4, 0), spline.EvaluatePosition(2, 0.5f));
        Assert.Equal(new Vector3(0, 8, 0), spline.EvaluateDerivative(new SplineLocation(1, 0.9f)));
    }

    [Fact]
    public void Bezier_FollowsTheCubicOfItsTangents()
    {
        var spline = CreateBezier();
        var start = spline.GetPoint(0);
        var end = spline.GetPoint(1);
        foreach (float t in new[] { 0f, 0.2f, 0.5f, 0.9f, 1f })
        {
            // De Casteljau, on the four points the specification gives.
            Vector3 a = start.Position, b = start.Position + start.TangentOut, c = end.Position + end.TangentIn, d = end.Position;
            Vector3 ab = Vector3.Lerp(a, b, t), bc = Vector3.Lerp(b, c, t), cd = Vector3.Lerp(c, d, t);
            var expected = Vector3.Lerp(Vector3.Lerp(ab, bc, t), Vector3.Lerp(bc, cd, t), t);

            Assert.True(Vector3.Distance(expected, spline.EvaluatePosition(0, t)) < 1e-5f);
        }

        Assert.Equal(start.Position, spline.EvaluatePosition(0, 0f));
        Assert.Equal(end.Position, spline.EvaluatePosition(0, 1f));
    }

    [Fact]
    public void ABezierCurve_KeepsItsShapeThroughAnotherMode()
    {
        var spline = CreateBezier(closed: true);
        var before = spline.Clone();
        var position = spline.EvaluatePosition(2, 0.4f);

        spline.Interpolation = SplineInterpolation.Linear;
        Assert.NotEqual(position, spline.EvaluatePosition(2, 0.4f));
        spline.Interpolation = SplineInterpolation.Bezier;

        Assert.True(spline.ContentEquals(before));
        Assert.Equal(Bits(position), Bits(spline.EvaluatePosition(2, 0.4f)));
    }

    [Theory]
    [InlineData(SplineInterpolation.Linear)]
    [InlineData(SplineInterpolation.CatmullRom)]
    [InlineData(SplineInterpolation.Bezier)]
    public void TheDerivative_MatchesAFiniteDifference(SplineInterpolation interpolation)
    {
        var spline = CreateBezier(closed: true);
        spline.Interpolation = interpolation;
        const float step = 1f / 256f;
        for (int segment = 0; segment < spline.SegmentCount; segment++)
        {
            foreach (float t in new[] { 0.1f, 0.5f, 0.8f })
            {
                var location = new SplineLocation(segment, t);
                var difference = (spline.EvaluatePosition(segment, t + step) - spline.EvaluatePosition(segment, t - step)) / (2f * step);
                var derivative = spline.EvaluateDerivative(location);

                Assert.True(Vector3.Distance(difference, derivative) < 5e-3f, $"{segment}, {t}: {difference} and {derivative}");
                Assert.True(spline.TryEvaluateDirection(location, out var direction));
                Assert.True(Vector3.Distance(Vector3.Normalize(derivative), direction) < 1e-6f);
            }
        }
    }

    [Theory]
    [InlineData(SplineInterpolation.Linear)]
    [InlineData(SplineInterpolation.CatmullRom)]
    [InlineData(SplineInterpolation.Bezier)]
    public void PointsAtTheSamePlace_GiveNoDirection(SplineInterpolation interpolation)
    {
        var point = TrackPoints[0];
        var spline = CreateSpline([point, point, point], closed: true, interpolation);

        Assert.False(spline.TryEvaluateDirection(new SplineLocation(1, 0.3f), out var direction));
        Assert.Equal(Vector3.Zero, direction);
        Assert.Equal(point.X, spline.EvaluatePosition(1, 0.3f).X, 1e-3f);
    }

    [Fact]
    public void AZeroBezierTangent_GivesNoDirectionAtItsPointOnly()
    {
        var spline = new Spline { Interpolation = SplineInterpolation.Bezier };
        spline.AddPoint(new SplinePoint(TrackPoints[0], Vector3.Zero, new Vector3(0.1f, 7.3f, 0.7f)));
        spline.AddPoint(new SplinePoint(TrackPoints[1]));

        Assert.True(spline.TryEvaluateDirection(new SplineLocation(0, 0f), out _));
        Assert.True(spline.TryEvaluateDirection(new SplineLocation(0, MathF.BitDecrement(1f)), out _));
        Assert.False(spline.TryEvaluateDirection(new SplineLocation(0, 1f), out _));
    }

    [Fact]
    public void APlaceOutsideTheCurve_IsRefused()
    {
        var spline = CreateSpline(TrackPoints, closed: false);

        Assert.Throws<ArgumentOutOfRangeException>(() => spline.EvaluatePosition(6, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => spline.EvaluatePosition(-1, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => spline.EvaluatePosition(0, -0.01f));
        Assert.Throws<ArgumentOutOfRangeException>(() => spline.EvaluateDerivative(new SplineLocation(0, 1.01f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => spline.TryEvaluateDirection(new SplineLocation(0, float.NaN), out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Spline().EvaluatePosition(0, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateSpline(TrackPoints[..1], closed: true).EvaluatePosition(0, 0f));
    }

    [Theory]
    [InlineData(SplineInterpolation.Linear)]
    [InlineData(SplineInterpolation.CatmullRom)]
    [InlineData(SplineInterpolation.Bezier)]
    public void Evaluating_AllocatesNothing(SplineInterpolation interpolation)
    {
        var spline = CreateBezier(closed: true);
        spline.Interpolation = interpolation;
        float sum = 0f;
        Read(0);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 1000; i++)
        {
            Read(i);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(float.IsFinite(sum));

        void Read(int i)
        {
            var location = new SplineLocation(i % 3, i / 1000f);
            spline.TryEvaluateDirection(location, out var direction);
            sum += spline.EvaluatePosition(location).X + spline.EvaluateDerivative(location).Y + direction.Z;
        }
    }
}
