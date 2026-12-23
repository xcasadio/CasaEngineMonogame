using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Splines;

/// <summary>Channels, ranges and markers of a <see cref="Spline"/>, and how they follow its points (ADR-0391).</summary>
public class SplineDataTests
{
    private static Spline CreateSpline(int pointCount, bool closed = false)
    {
        var spline = new Spline { Closed = closed };
        for (int i = 0; i < pointCount; i++)
        {
            spline.AddPoint(new SplinePoint(new Vector3(i, i * i, -i)));
        }

        return spline;
    }

    // A channel whose value is the index of the point times 10.
    private static Spline CreateSplineWithChannel(int pointCount, bool closed = false)
    {
        var spline = CreateSpline(pointCount, closed);
        spline.AddChannel("width", 1f);
        for (int i = 0; i < pointCount; i++)
        {
            spline.SetChannelValue(0, i, i * 10f);
        }

        return spline;
    }

    private static float[] Values(Spline spline, int channel = 0)
    {
        var view = spline.GetChannel(channel);
        Assert.Equal(spline.PointCount, view.ValueCount);
        return Enumerable.Range(0, view.ValueCount).Select(view.GetValue).ToArray();
    }

    private static SplineLocation At(int segment, float t) => new(segment, t);

    private static void AssertRange(Spline spline, SplineLocation start, SplineLocation end, int index = 0)
    {
        Assert.Equal(new SplineRange("covered", start, end), spline.GetRange(index));
    }

    private static Spline WithRange(Spline spline, SplineLocation start, SplineLocation end)
    {
        spline.AddRange(new SplineRange("covered", start, end));
        return spline;
    }

    private static int CountChanges(Spline spline, Action change)
    {
        int count = 0;
        SplineChangedHandler handler = (_, _) => count++;
        spline.Changed += handler;
        change();
        spline.Changed -= handler;
        return count;
    }

    [Fact]
    public void ALinearChannel_BlendsBetweenTwoPoints()
    {
        var spline = CreateSpline(3);
        int channel = spline.AddChannel("width", 1f);
        spline.SetChannelValue(channel, 1, 3f);

        Assert.Equal(2f, spline.EvaluateChannel(channel, At(0, 0.5f)));
        Assert.Equal(1f, spline.EvaluateChannel(channel, At(0, 0f)));
        Assert.Equal(3f, spline.EvaluateChannel(channel, At(0, 1f)));
    }

    [Fact]
    public void AStepChannel_HoldsTheFirstValueUpToTheNextPoint()
    {
        var spline = CreateSplineWithChannel(3);
        spline.SetChannelInterpolation(0, SplineChannelInterpolation.Step);

        Assert.Equal(10f, spline.EvaluateChannel(0, At(1, 0f)));
        Assert.Equal(10f, spline.EvaluateChannel(0, At(1, 0.999f)));
        Assert.Equal(20f, spline.EvaluateChannel(0, At(1, 1f)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACatmullRomChannel_UsesTheNeighboursOfTheSegment(bool closed)
    {
        var spline = CreateSplineWithChannel(4, closed);
        spline.SetChannelInterpolation(0, SplineChannelInterpolation.CatmullRom);

        Assert.Equal(MathHelper.CatmullRom(0f, 10f, 20f, 30f, 0.3f), spline.EvaluateChannel(0, At(1, 0.3f)));
        Assert.Equal(
            closed ? MathHelper.CatmullRom(10f, 20f, 30f, 0f, 0.3f) : MathHelper.CatmullRom(10f, 20f, 30f, 30f, 0.3f),
            spline.EvaluateChannel(0, At(2, 0.3f)));
    }

    [Fact]
    public void ADuplicateChannel_IsRefusedByName()
    {
        var spline = CreateSplineWithChannel(2);

        var exception = Assert.Throws<ArgumentException>(() => spline.AddChannel("width", 0f));

        Assert.Contains("'width'", exception.Message);
        Assert.Equal(1, spline.ChannelCount);
        Assert.Equal(1, spline.AddChannel("Width", 0f));
    }

    [Fact]
    public void AChannel_IsRenamedAndItsInterpolationChanged()
    {
        var spline = CreateSplineWithChannel(2);
        spline.AddChannel("roll", 0f);

        Assert.Throws<ArgumentException>(() => spline.RenameChannel(1, ""));
        Assert.Throws<ArgumentException>(() => spline.RenameChannel(1, " "));
        Assert.Throws<ArgumentException>(() => spline.RenameChannel(1, "width"));
        Assert.Equal("roll", spline.GetChannel(1).Name);

        Assert.Equal(1, CountChanges(spline, () => spline.RenameChannel(1, "bank")));
        Assert.Equal(1, spline.FindChannel("bank"));
        Assert.Equal(-1, spline.FindChannel("roll"));
        Assert.Equal(1, CountChanges(spline, () => spline.SetChannelInterpolation(1, SplineChannelInterpolation.Step)));
        Assert.Equal(SplineChannelInterpolation.Step, spline.GetChannel(1).Interpolation);

        Assert.Equal(0, CountChanges(spline, () =>
        {
            spline.RenameChannel(1, "bank");
            spline.SetChannelInterpolation(1, SplineChannelInterpolation.Step);
            spline.SetChannelValue(1, 0, 0f);
        }));
        Assert.Equal(1, CountChanges(spline, () => spline.SetChannelValue(1, 0, -0f)));

        spline.RemoveChannelAt(0);
        Assert.Equal(0, spline.FindChannel("bank"));
    }

    [Fact]
    public void InvalidData_IsRefusedWithoutEffect()
    {
        var spline = WithRange(CreateSplineWithChannel(3), At(0, 0f), At(1, 1f));
        spline.AddMarker(new SplineMarker("sign", Vector3.One, 1f));
        var before = spline.Clone();

        Assert.Equal(0, CountChanges(spline, () =>
        {
            Assert.Throws<ArgumentException>(() => spline.AddChannel("", 0f));
            Assert.Throws<ArgumentException>(() => spline.AddChannel("a", float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.AddChannel("a", 0f, (SplineChannelInterpolation)9));
            Assert.Throws<ArgumentException>(() => spline.SetChannelValue(0, 0, float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.SetChannelValue(0, 3, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.GetChannel(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.GetChannel(0).GetValue(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.EvaluateChannel(0, At(2, 0f)));
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.EvaluateChannel(0, At(0, 1.1f)));
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.EvaluateChannel(0, At(0, float.NaN)));
            Assert.Throws<ArgumentException>(() => spline.AddRange(new SplineRange("", At(0, 0f), At(0, 1f))));
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.AddRange(new SplineRange("a", At(0, 0f), At(2, 0f))));
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.SetRange(0, new SplineRange("a", At(0, -0.1f), At(1, 0f))));
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.GetRange(1));
            Assert.Throws<ArgumentException>(() => spline.AddMarker(new SplineMarker(null, Vector3.Zero, 0f)));
            Assert.Throws<ArgumentException>(() => spline.AddMarker(new SplineMarker("a", new Vector3(0, float.NaN, 0), 0f)));
            Assert.Throws<ArgumentException>(() => spline.SetMarker(0, new SplineMarker("a", Vector3.Zero, float.NaN)));
            Assert.Throws<ArgumentOutOfRangeException>(() => spline.RemoveMarkerAt(1));
        }));

        Assert.True(spline.ContentEquals(before));
    }

    [Fact]
    public void RangesAndMarkers_KeepTheirOrderAndDuplicates()
    {
        var spline = CreateSpline(3);
        spline.AddRange(new SplineRange("a", At(0, 0f), At(1, 0.5f)));
        spline.AddRange(new SplineRange("a", At(0, 0.5f), At(1, 1f)));
        spline.AddMarker(new SplineMarker("m", Vector3.One, 1f));
        spline.AddMarker(new SplineMarker("m", Vector3.One, 1f));
        spline.AddMarker(new SplineMarker("n", Vector3.Zero, 2f));

        spline.RemoveRangeAt(0);
        spline.RemoveMarkerAt(1);
        spline.SetRange(0, new SplineRange("b", At(0, 0.5f), At(1, 1f)));
        spline.SetMarker(0, new SplineMarker("m", Vector3.One, 3f));

        Assert.Equal(1, spline.RangeCount);
        Assert.Equal("b", spline.GetRange(0).Name);
        Assert.Equal(2, spline.MarkerCount);
        Assert.Equal(new SplineMarker("m", Vector3.One, 3f), spline.GetMarker(0));
        Assert.Equal(new SplineMarker("n", Vector3.Zero, 2f), spline.GetMarker(1));
        Assert.Equal(0, CountChanges(spline, () =>
        {
            spline.SetRange(0, spline.GetRange(0));
            spline.SetMarker(0, spline.GetMarker(0));
        }));
    }

    [Fact]
    public void AMarker_DoesNotFollowThePoints()
    {
        var spline = CreateSpline(3);
        var marker = new SplineMarker("width", new Vector3(-0f, 1e-40f, 1098.04626f), 1.8f);
        spline.AddMarker(marker);

        spline.SetPointPosition(0, Vector3.One);
        spline.RemovePoint(1);

        var read = spline.GetMarker(0);
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f), BitConverter.SingleToInt32Bits(read.Position.X));
        Assert.Equal(marker, read);
    }

    [Fact]
    public void ARangeThroughTheJunction_HoldsBothSides()
    {
        var spline = WithRange(CreateSpline(4, closed: true), At(3, 0.5f), At(0, 0.5f));

        Assert.True(spline.IsInRange(0, At(3, 0.6f)));
        Assert.True(spline.IsInRange(0, At(3, 1f)));
        Assert.True(spline.IsInRange(0, At(0, 0f)));
        Assert.True(spline.IsInRange(0, At(0, 0.5f)));
        Assert.False(spline.IsInRange(0, At(0, 0.6f)));
        Assert.False(spline.IsInRange(0, At(1, 0.1f)));
        Assert.False(spline.IsInRange(0, At(3, 0.4f)));

        spline.Closed = false;
        Assert.False(spline.IsInRange(0, At(0, 0.1f)));
    }

    [Fact]
    public void TheEndOfASegment_IsTheStartOfTheNext()
    {
        var spline = WithRange(CreateSpline(4, closed: true), At(1, 1f), At(3, 1f));

        Assert.True(spline.IsInRange(0, At(2, 0f)));
        Assert.True(spline.IsInRange(0, At(1, 1f)));
        Assert.True(spline.IsInRange(0, At(0, 0f)));
        Assert.False(spline.IsInRange(0, At(0, 0.1f)));
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 4)]
    [InlineData(true, 1)]
    public void APointAddedAtTheEnd_TakesTheChannelValue(bool closed, int points)
    {
        var spline = CreateSplineWithChannel(points, closed);
        Assert.Equal(1, CountChanges(spline, () => spline.AddPoint(new SplinePoint(Vector3.One))));

        // A closed curve is cut at its junction: the value there is halfway between its two sides.
        float expected = closed && points > 1 ? (points - 1) * 10f / 2f : (points - 1) * 10f;
        Assert.Equal(expected, Values(spline)[^1]);
    }

    [Fact]
    public void TheFirstPoint_TakesTheDefaultValue()
    {
        var spline = new Spline();
        spline.AddChannel("width", 7f);
        spline.AddPoint(default);

        Assert.Equal([7f], Values(spline));
    }

    [Fact]
    public void InsertingInAnOpenCurve_MovesTheRanges()
    {
        // At the start: every segment is one further.
        var spline = WithRange(CreateSplineWithChannel(4), At(0, 0.25f), At(2, 1f));
        spline.InsertPoint(0, default);
        AssertRange(spline, At(1, 0.25f), At(3, 1f));
        Assert.Equal([0f, 0f, 10f, 20f, 30f], Values(spline));

        // In the middle: segment 1 is cut in two halves.
        spline = WithRange(CreateSplineWithChannel(4), At(1, 0.25f), At(1, 0.75f));
        spline.AddRange(new SplineRange("covered", At(0, 0.5f), At(2, 0.5f)));
        spline.InsertPoint(2, default);
        AssertRange(spline, At(1, 0.5f), At(2, 0.5f));
        AssertRange(spline, At(0, 0.5f), At(3, 0.5f), 1);
        Assert.Equal([0f, 10f, 15f, 20f, 30f], Values(spline));

        // At the end: nothing moves.
        spline = WithRange(CreateSplineWithChannel(4), At(1, 0.25f), At(2, 1f));
        spline.AddPoint(default);
        AssertRange(spline, At(1, 0.25f), At(2, 1f));
    }

    [Fact]
    public void InsertingBeforeARange_MovesItOneSegmentFurther()
    {
        var spline = WithRange(CreateSpline(7), At(4, 0.3f), At(5, 0.6f));

        spline.InsertPoint(2, default);

        AssertRange(spline, At(5, 0.3f), At(6, 0.6f));
    }

    [Fact]
    public void InsertingInAClosedCurve_CutsTheJunctionAtBothEnds()
    {
        // At PointCount: the first half stays segment 3, the second one is segment 4.
        var spline = WithRange(CreateSplineWithChannel(4, closed: true), At(3, 0.25f), At(3, 0.75f));
        spline.AddPoint(default);
        AssertRange(spline, At(3, 0.5f), At(4, 0.5f));

        // At 0: the first half is segment 4, the second one is segment 0.
        spline = WithRange(CreateSplineWithChannel(4, closed: true), At(3, 0.25f), At(3, 0.75f));
        spline.AddRange(new SplineRange("covered", At(0, 0.1f), At(2, 0.2f)));
        spline.InsertPoint(0, default);
        AssertRange(spline, At(4, 0.5f), At(0, 0.5f));
        AssertRange(spline, At(1, 0.1f), At(3, 0.2f), 1);
        Assert.Equal([15f, 0f, 10f, 20f, 30f], Values(spline));
    }

    [Fact]
    public void RemovingFromAnOpenCurve_MovesTheRanges()
    {
        // The start: the ends of segment 0 go to the new start.
        var spline = WithRange(CreateSplineWithChannel(4), At(0, 0.25f), At(2, 0.5f));
        spline.RemovePoint(0);
        AssertRange(spline, At(0, 0f), At(1, 0.5f));
        Assert.Equal([10f, 20f, 30f], Values(spline));

        // The middle: segments 0 and 1 become segment 0.
        spline = WithRange(CreateSplineWithChannel(4), At(0, 0.5f), At(1, 0.5f));
        spline.AddRange(new SplineRange("covered", At(0, 0f), At(2, 0.5f)));
        spline.RemovePoint(1);
        AssertRange(spline, At(0, 0.25f), At(0, 0.75f));
        AssertRange(spline, At(0, 0f), At(1, 0.5f), 1);
        Assert.Equal([0f, 20f, 30f], Values(spline));

        // The end: the ends of segment 2 go to the new end.
        spline = WithRange(CreateSplineWithChannel(4), At(0, 0.5f), At(2, 0.5f));
        spline.RemovePoint(3);
        AssertRange(spline, At(0, 0.5f), At(1, 1f));
    }

    [Fact]
    public void RemovingFromAClosedCurve_MergesTheSegmentsAroundThePoint()
    {
        var spline = WithRange(CreateSplineWithChannel(4, closed: true), At(3, 0.5f), At(0, 0.5f));
        spline.AddRange(new SplineRange("covered", At(1, 0.1f), At(2, 0.2f)));
        spline.RemovePoint(0);
        AssertRange(spline, At(2, 0.25f), At(2, 0.75f));
        AssertRange(spline, At(0, 0.1f), At(1, 0.2f), 1);

        spline = WithRange(CreateSplineWithChannel(4, closed: true), At(2, 0.5f), At(3, 0.5f));
        spline.RemovePoint(3);
        AssertRange(spline, At(2, 0.25f), At(2, 0.75f));

        spline = WithRange(CreateSplineWithChannel(4, closed: true), At(1, 0.5f), At(3, 0.5f));
        spline.RemovePoint(1);
        AssertRange(spline, At(0, 0.75f), At(2, 0.5f));
    }

    [Fact]
    public void OpeningAClosedCurve_BringsTheJunctionBackToTheEnd()
    {
        var spline = WithRange(CreateSpline(4, closed: true), At(1, 0.5f), At(3, 0.5f));

        spline.Closed = false;

        AssertRange(spline, At(1, 0.5f), At(2, 1f));
    }

    [Fact]
    public void ARangeOverAWholeLoop_KeepsCoveringIt()
    {
        foreach (int index in new[] { 0, 1, 3 })
        {
            var spline = WithRange(CreateSpline(4, closed: true), At(0, 0f), At(3, 1f));
            spline.InsertPoint(index, default);
            AssertCoversAll(spline);
            spline.RemovePoint(index);
            AssertCoversAll(spline);
            spline.RemovePoint(0);
            AssertCoversAll(spline);
            spline.InsertPoint(0, default);
            spline.Closed = false;
            AssertCoversAll(spline);
        }

        static void AssertCoversAll(Spline spline)
        {
            for (int segment = 0; segment < spline.SegmentCount; segment++)
            {
                foreach (float t in new[] { 0f, 0.4f, 0.9f, 1f })
                {
                    Assert.True(spline.IsInRange(0, At(segment, t)), $"{segment}, {t} of {spline.GetRange(0)}");
                }
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutAnySegmentLeft_TheRangesGoAndTheRestStays(bool closed)
    {
        var spline = WithRange(CreateSplineWithChannel(2, closed), At(0, 0f), At(0, 1f));
        spline.AddMarker(new SplineMarker("sign", Vector3.One, 1f));

        spline.RemovePoint(0);

        Assert.Equal(0, spline.RangeCount);
        Assert.Equal([10f], Values(spline));
        Assert.Equal(1, spline.MarkerCount);
    }

    [Fact]
    public void ACancelledSession_RestoresTheData()
    {
        var spline = WithRange(CreateSplineWithChannel(4, closed: true), At(0, 0.3f), At(3, 0.7f));
        spline.SetChannelValue(0, 2, -0f);
        spline.AddMarker(new SplineMarker("sign", Vector3.One, 1f));
        var view = spline.GetChannel(0);
        var before = spline.Clone();

        using (spline.BeginEdit())
        {
            spline.RemovePoint(2);
            spline.RemoveMarkerAt(0);
            spline.AddChannel("roll", 0f);
            spline.SetRange(0, new SplineRange("other", At(0, 0f), At(1, 0f)));
        }

        Assert.True(spline.ContentEquals(before));
        Assert.Same(view, spline.GetChannel(0));
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f), BitConverter.SingleToInt32Bits(view.GetValue(2)));
    }

    [Fact]
    public void ContentEquals_SeesEveryPieceOfData()
    {
        var spline = WithRange(CreateSplineWithChannel(3), At(0, 0f), At(1, 0.5f));
        spline.AddMarker(new SplineMarker("sign", Vector3.One, 1f));
        var changes = new Action<Spline>[]
        {
            s => s.SetChannelValue(0, 0, -0f),
            s => s.RenameChannel(0, "roll"),
            s => s.SetChannelInterpolation(0, SplineChannelInterpolation.Step),
            s => s.AddChannel("roll", 0f),
            s => s.SetRange(0, new SplineRange("covered", At(0, -0f), At(1, 0.5f))),
            s => s.SetRange(0, new SplineRange("Covered", At(0, 0f), At(1, 0.5f))),
            s => s.RemoveRangeAt(0),
            s => s.SetMarker(0, new SplineMarker("sign", Vector3.One, 2f)),
            s => s.AddMarker(new SplineMarker("sign", Vector3.One, 1f)),
        };

        foreach (var change in changes)
        {
            var copy = spline.Clone();
            Assert.True(copy.ContentEquals(spline));
            Assert.Equal(1, CountChanges(copy, () => change(copy)));
            Assert.False(copy.ContentEquals(spline));
            Assert.Equal(1, CountChanges(copy, () => copy.CopyFrom(spline)));
            Assert.True(copy.ContentEquals(spline));
        }
    }

    [Fact]
    public void ReadingTheData_AllocatesNothing()
    {
        var spline = WithRange(CreateSplineWithChannel(5, closed: true), At(3, 0.5f), At(1, 0.5f));
        spline.AddChannel("roll", 0f, SplineChannelInterpolation.CatmullRom);
        float sum = 0f;
        Read();

        long before = AllocationWindow.Start();
        for (int i = 0; i < 1000; i++)
        {
            Read();
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(float.IsFinite(sum));

        void Read()
        {
            var location = At(2, 0.3f);
            sum += spline.EvaluateChannel(0, location) + spline.EvaluateChannel(1, location) + spline.GetChannel(0).GetValue(1);
            sum += spline.IsInRange(0, location) ? 1f : 0f;
        }
    }
}
