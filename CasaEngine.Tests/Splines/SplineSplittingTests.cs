using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Splines;

/// <summary><see cref="Spline.SplitSegment"/> and <see cref="Spline.ComputeSmoothTangents"/> (ADR-0391).</summary>
public class SplineSplittingTests
{
    private static Spline CreateSpline(SplineInterpolation interpolation, bool closed)
    {
        var spline = new Spline { Interpolation = interpolation, Closed = closed };
        spline.AddPoint(new SplinePoint(new Vector3(0, 0, 0), new Vector3(-2, -1, 0), new Vector3(3, 4, 0)));
        spline.AddPoint(new SplinePoint(new Vector3(10, 2, 5), new Vector3(-1, 3, 2), new Vector3(2, -2, 4)));
        spline.AddPoint(new SplinePoint(new Vector3(6, 15, -4), new Vector3(3, 1, 0), new Vector3(-5, 0, 1)));
        spline.AddPoint(new SplinePoint(new Vector3(-8, 9, 1), new Vector3(1, 6, 0), new Vector3(0, -3, -3)));
        spline.AddChannel("width", 0f);
        for (int i = 0; i < spline.PointCount; i++)
        {
            spline.SetChannelValue(0, i, 10f * i);
        }

        return spline;
    }

    private static List<SplineChangeKind> Record(Spline spline)
    {
        var kinds = new List<SplineChangeKind>();
        spline.Changed += (_, kind) => kinds.Add(kind);
        return kinds;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 2e-5f, $"{expected} expected, {actual} given");

    [Theory]
    [InlineData(SplineInterpolation.Bezier, false, 1, 0.25f)]
    [InlineData(SplineInterpolation.Bezier, true, 0, 0.7f)]
    [InlineData(SplineInterpolation.Bezier, true, 3, 0.4f)]
    [InlineData(SplineInterpolation.Linear, false, 1, 0.25f)]
    [InlineData(SplineInterpolation.Linear, true, 3, 0.4f)]
    public void ASplitBezierOrLinearCurve_KeepsItsShape(SplineInterpolation interpolation, bool closed, int segment, float t)
    {
        var spline = CreateSpline(interpolation, closed);
        var before = spline.Clone();
        var kinds = Record(spline);

        Assert.Equal(segment + 1, spline.SplitSegment(segment, t));

        Assert.Equal([SplineChangeKind.Committed], kinds);
        Assert.Equal(before.PointCount + 1, spline.PointCount);
        for (int old = 0; old < before.SegmentCount; old++)
        {
            for (int i = 0; i <= 50; i++)
            {
                float u = i / 50f;
                int now = old <= segment ? old : old + 1;
                float v = u;
                if (old == segment)
                {
                    now = u < t ? old : old + 1;
                    v = u < t ? u / t : (u - t) / (1f - t);
                }

                AssertNear(before.EvaluatePosition(old, u), spline.EvaluatePosition(now, v));
                Assert.Equal(before.EvaluateChannel(0, new SplineLocation(old, u)), spline.EvaluateChannel(0, new SplineLocation(now, v)), 1e-4f);
            }
        }
    }

    [Fact]
    public void ASplitCatmullRomCurve_GoesThroughTheEvaluatedPosition()
    {
        var spline = CreateSpline(SplineInterpolation.CatmullRom, closed: true);
        var tangents = spline.GetPoint(1);
        var expected = spline.EvaluatePosition(1, 0.3f);

        int index = spline.SplitSegment(1, 0.3f);

        Assert.Equal(new SplinePoint(expected), spline.GetPoint(index));
        Assert.Equal(tangents, spline.GetPoint(1));
    }

    [Fact]
    public void TheDataOfTheCurve_StaysInPlace()
    {
        var spline = CreateSpline(SplineInterpolation.CatmullRom, closed: true);
        spline.AddRange(new SplineRange("a", new SplineLocation(1, 0.5f), new SplineLocation(3, 0.1f)));
        spline.SplitSegment(1, 0.25f);

        Assert.Equal(2, spline.GetRange(0).Start.Segment);
        Assert.Equal(1f / 3f, spline.GetRange(0).Start.T, 1e-6f);
        Assert.Equal(new SplineLocation(4, 0.1f), spline.GetRange(0).End);
        Assert.Equal(12.5f, spline.GetChannel(0).GetValue(2));

        // The junction: its first half stays the last but one segment, its second half is the new last one.
        spline = CreateSpline(SplineInterpolation.CatmullRom, closed: true);
        spline.AddRange(new SplineRange("a", new SplineLocation(3, 0.125f), new SplineLocation(3, 0.625f)));
        Assert.Equal(4, spline.SplitSegment(3, 0.25f));
        Assert.Equal(new SplineRange("a", new SplineLocation(3, 0.5f), new SplineLocation(4, 0.5f)), spline.GetRange(0));
        Assert.Equal(22.5f, spline.GetChannel(0).GetValue(4));
    }

    [Fact]
    public void AnInvalidSplit_IsRefusedWithoutEffect()
    {
        var spline = CreateSpline(SplineInterpolation.Bezier, closed: false);
        var before = spline.Clone();
        var kinds = Record(spline);

        foreach (float t in new[] { 0f, 1f, -1f, float.NaN })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.SplitSegment(0, t));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => spline.SplitSegment(3, 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Spline().SplitSegment(0, 0.5f));
        Assert.Empty(kinds);
        Assert.True(spline.ContentEquals(before));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SmoothTangents_GiveBezierTheCatmullRomShape(bool closed)
    {
        var spline = CreateSpline(SplineInterpolation.CatmullRom, closed);
        var catmullRom = spline.Clone();
        var kinds = Record(spline);

        spline.ComputeSmoothTangents();
        Assert.Equal([SplineChangeKind.Committed], kinds);
        Assert.Equal(SplineInterpolation.CatmullRom, spline.Interpolation);

        spline.ComputeSmoothTangents();
        Assert.Single(kinds);

        spline.Interpolation = SplineInterpolation.Bezier;
        for (int segment = 0; segment < spline.SegmentCount; segment++)
        {
            for (int i = 0; i <= 50; i++)
            {
                AssertNear(catmullRom.EvaluatePosition(segment, i / 50f), spline.EvaluatePosition(segment, i / 50f));
            }
        }
    }

    [Fact]
    public void SmoothTangents_OfASinglePoint_AreZero()
    {
        var spline = new Spline();
        spline.ComputeSmoothTangents();
        spline.AddPoint(new SplinePoint(Vector3.One, Vector3.Up, Vector3.Up));

        spline.ComputeSmoothTangents();

        Assert.Equal(new SplinePoint(Vector3.One), spline.GetPoint(0));
    }
}
