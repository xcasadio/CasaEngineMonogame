using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Splines;

/// <summary>Points, revision, notification, edit session, copy and comparison of a <see cref="Spline"/> (ADR-0391, ADR-0392).</summary>
public class SplineEditingTests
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

    private static List<SplineChangeKind> Record(Spline spline)
    {
        var kinds = new List<SplineChangeKind>();
        spline.Changed += (_, kind) => kinds.Add(kind);
        return kinds;
    }

    [Theory]
    [InlineData(0, false, 0)]
    [InlineData(0, true, 0)]
    [InlineData(1, false, 0)]
    [InlineData(1, true, 0)]
    [InlineData(2, false, 1)]
    [InlineData(2, true, 2)]
    [InlineData(4, false, 3)]
    [InlineData(4, true, 4)]
    public void SegmentCount_FollowsThePointsAndTheClosedState(int points, bool closed, int segments)
    {
        Assert.Equal(segments, CreateSpline(points, closed).SegmentCount);
    }

    [Fact]
    public void ANewSpline_IsOpenCatmullRomAndEmpty()
    {
        var spline = new Spline();

        Assert.False(spline.Closed);
        Assert.Equal(SplineInterpolation.CatmullRom, spline.Interpolation);
        Assert.Equal(0, spline.PointCount);
        Assert.False(spline.IsEditing);
    }

    [Fact]
    public void Points_AreInsertedMovedAndRemovedInOrder()
    {
        var spline = CreateSpline(2);
        var tangentIn = new Vector3(1, 2, 3);
        spline.InsertPoint(1, new SplinePoint(new Vector3(9, 9, 9), tangentIn, -tangentIn));
        spline.SetPointPosition(1, new Vector3(8, 8, 8));

        Assert.Equal(new SplinePoint(new Vector3(8, 8, 8), tangentIn, -tangentIn), spline.GetPoint(1));

        spline.RemovePoint(0);

        Assert.Equal(2, spline.PointCount);
        Assert.Equal(new Vector3(8, 8, 8), spline.GetPoint(0).Position);
    }

    [Fact]
    public void TheSameValue_ReportsNothing()
    {
        var spline = CreateSpline(3);
        var kinds = Record(spline);
        int revision = spline.Revision;

        spline.SetPoint(1, spline.GetPoint(1));
        spline.SetPointPosition(1, spline.GetPoint(1).Position);
        spline.Closed = false;
        spline.Interpolation = SplineInterpolation.CatmullRom;
        spline.CopyFrom(spline.Clone());

        Assert.Equal(revision, spline.Revision);
        Assert.Empty(kinds);
    }

    [Fact]
    public void NegativeZero_IsAnotherValue()
    {
        var spline = CreateSpline(1);
        var other = spline.Clone();
        int revision = spline.Revision;

        spline.SetPointPosition(0, new Vector3(-0f, 0f, 0f));

        Assert.NotEqual(revision, spline.Revision);
        Assert.False(spline.ContentEquals(other));
    }

    [Fact]
    public void Refusals_LeaveTheCurveUnchanged()
    {
        var spline = CreateSpline(3);
        var before = spline.Clone();
        var kinds = Record(spline);
        int revision = spline.Revision;

        foreach (float value in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentException>(() => spline.SetPointPosition(0, new Vector3(0, value, 0)));
            Assert.Throws<ArgumentException>(() => spline.AddPoint(new SplinePoint(Vector3.Zero, new Vector3(value, 0, 0), Vector3.Zero)));
            Assert.Throws<ArgumentException>(() => spline.SetPoint(0, new SplinePoint(Vector3.Zero, Vector3.Zero, new Vector3(0, 0, value))));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => spline.GetPoint(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => spline.SetPointPosition(-1, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => spline.InsertPoint(4, default));
        Assert.Throws<ArgumentOutOfRangeException>(() => spline.RemovePoint(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => spline.Interpolation = (SplineInterpolation)3);

        Assert.True(spline.ContentEquals(before));
        Assert.Equal(revision, spline.Revision);
        Assert.Empty(kinds);
    }

    [Fact]
    public void Polling_SeesOneChangeForSeveralEdits()
    {
        var spline = CreateSpline(3);
        int read = spline.Revision;

        for (int i = 1; i <= 10; i++)
        {
            spline.SetPointPosition(0, new Vector3(0, i, 0));
        }

        Assert.NotEqual(read, spline.Revision);
        read = spline.Revision;
        Assert.Equal(10f, spline.GetPoint(0).Position.Y);
        Assert.Equal(read, spline.Revision);
    }

    [Fact]
    public void ACommittedSession_ReportsPreviewsThenACommit()
    {
        var spline = CreateSpline(3);
        var kinds = Record(spline);
        var editing = new List<bool>();
        spline.Changed += (changed, _) => editing.Add(changed.IsEditing);

        var session = spline.BeginEdit();
        Assert.True(spline.IsEditing);
        for (int i = 1; i <= 3; i++)
        {
            spline.SetPointPosition(1, new Vector3(i, 50, 0));
        }

        int previewRevision = spline.Revision;
        session.Commit();

        Assert.Equal(
            [SplineChangeKind.Preview, SplineChangeKind.Preview, SplineChangeKind.Preview, SplineChangeKind.Committed], kinds);
        Assert.Equal([true, true, true, false], editing);
        Assert.NotEqual(previewRevision, spline.Revision);
        Assert.False(spline.IsEditing);
        Assert.False(session.IsOpen);
        Assert.Equal(new Vector3(3, 50, 0), spline.GetPoint(1).Position);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACancelledOrDisposedSession_RestoresTheContent(bool dispose)
    {
        var spline = CreateSpline(3);
        spline.SetPointPosition(0, new Vector3(-0f, float.Epsilon, 0));
        var before = spline.Clone();
        var kinds = Record(spline);

        var session = spline.BeginEdit();
        spline.SetPointPosition(0, Vector3.One);
        spline.RemovePoint(1);
        spline.Closed = true;
        spline.Interpolation = SplineInterpolation.Bezier;
        int previewRevision = spline.Revision;
        if (dispose)
        {
            session.Dispose();
        }
        else
        {
            session.Cancel();
        }

        Assert.True(spline.ContentEquals(before));
        Assert.NotEqual(previewRevision, spline.Revision);
        Assert.Equal(SplineChangeKind.Cancelled, kinds[^1]);
        Assert.Equal(5, kinds.Count);
        Assert.False(spline.IsEditing);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASessionWithoutChange_ReportsNothing(bool commit)
    {
        var spline = CreateSpline(3);
        var kinds = Record(spline);
        int revision = spline.Revision;

        var session = spline.BeginEdit();
        if (commit)
        {
            session.Commit();
        }
        else
        {
            session.Cancel();
        }

        Assert.Equal(revision, spline.Revision);
        Assert.Empty(kinds);
        Assert.False(spline.IsEditing);
    }

    [Fact]
    public void AGestureThatComesBack_IsStillCommitted()
    {
        var spline = CreateSpline(3);
        var origin = spline.GetPoint(0).Position;
        var kinds = Record(spline);

        using (var session = spline.BeginEdit())
        {
            spline.SetPointPosition(0, Vector3.One);
            spline.SetPointPosition(0, origin);
            session.Commit();
        }

        Assert.Equal([SplineChangeKind.Preview, SplineChangeKind.Preview, SplineChangeKind.Committed], kinds);
    }

    [Fact]
    public void ASecondSession_IsRefusedAndTheFirstGoesOn()
    {
        var spline = CreateSpline(3);
        var session = spline.BeginEdit();

        Assert.Throws<InvalidOperationException>(() => spline.BeginEdit());

        Assert.True(session.IsOpen);
        spline.SetPointPosition(0, Vector3.One);
        session.Commit();
        Assert.Equal(Vector3.One, spline.GetPoint(0).Position);
    }

    [Fact]
    public void AClosedSession_DisposesWithoutEffectAndRefusesToCloseAgain()
    {
        var spline = CreateSpline(3);
        var session = spline.BeginEdit();
        spline.SetPointPosition(0, Vector3.One);
        session.Commit();
        int revision = spline.Revision;

        session.Dispose();
        Assert.Throws<InvalidOperationException>(session.Commit);
        Assert.Throws<InvalidOperationException>(session.Cancel);

        // An old session has no hold on the next one either.
        using var next = spline.BeginEdit();
        session.Dispose();
        Assert.True(next.IsOpen);
        Assert.Equal(revision, spline.Revision);
        Assert.Equal(Vector3.One, spline.GetPoint(0).Position);
    }

    [Fact]
    public void AChangeFromTheEvent_IsRefused()
    {
        var spline = CreateSpline(3);
        var refusals = 0;
        spline.Changed += (changed, _) =>
        {
            Assert.Throws<InvalidOperationException>(() => changed.SetPointPosition(1, Vector3.One));
            Assert.Throws<InvalidOperationException>(() => changed.RemovePoint(0));
            Assert.Throws<InvalidOperationException>(() => changed.Closed = true);
            Assert.Throws<InvalidOperationException>(() => changed.CopyFrom(new Spline()));
            Assert.Throws<InvalidOperationException>(() => changed.BeginEdit());
            refusals++;
        };

        spline.SetPointPosition(0, Vector3.One);

        Assert.Equal(1, refusals);
        Assert.Equal(3, spline.PointCount);
        Assert.False(spline.Closed);
    }

    [Fact]
    public void AHandlerThatThrows_LeavesTheCurveUsable()
    {
        var spline = CreateSpline(3);
        SplineChangedHandler handler = (_, _) => throw new NotSupportedException();
        spline.Changed += handler;

        Assert.Throws<NotSupportedException>(() => spline.SetPointPosition(0, Vector3.One));
        Assert.Equal(Vector3.One, spline.GetPoint(0).Position);

        var session = spline.BeginEdit();
        Assert.Throws<NotSupportedException>(() => spline.SetPointPosition(0, Vector3.Zero));
        Assert.Throws<NotSupportedException>(session.Cancel);
        Assert.False(spline.IsEditing);
        Assert.Equal(Vector3.One, spline.GetPoint(0).Position);

        spline.Changed -= handler;
        spline.SetPointPosition(0, Vector3.Up);
        Assert.Equal(Vector3.Up, spline.GetPoint(0).Position);
    }

    [Fact]
    public void AClone_HasTheContentButNoHandlerNorSession()
    {
        var spline = CreateSpline(3, closed: true);
        spline.Interpolation = SplineInterpolation.Bezier;
        var kinds = Record(spline);
        using var session = spline.BeginEdit();

        var clone = spline.Clone();
        Assert.True(clone.ContentEquals(spline));
        Assert.False(clone.IsEditing);

        clone.SetPointPosition(0, Vector3.One);
        Assert.Empty(kinds);
        Assert.False(clone.ContentEquals(spline));
        Assert.Equal(Vector3.Zero, spline.GetPoint(0).Position);
    }

    [Fact]
    public void CopyFrom_IsOneChange()
    {
        var spline = CreateSpline(4);
        var before = spline.Clone();
        spline.RemovePoint(0);
        spline.Closed = true;
        spline.SetPointPosition(1, Vector3.One);
        var kinds = Record(spline);
        int revision = spline.Revision;

        spline.CopyFrom(before);

        Assert.True(spline.ContentEquals(before));
        Assert.Equal([SplineChangeKind.Committed], kinds);
        Assert.Equal(revision + 1, spline.Revision);
    }

    // The reader that docs/engine/splines.md recommends, polled once per update.
    private sealed class PollingReader
    {
        private int _builtRevision;
        private bool _builtAsPreview;

        public int Previews { get; private set; }

        public Spline Built { get; private set; }

        public void Update(Spline spline)
        {
            if (spline.Revision != _builtRevision || (_builtAsPreview && !spline.IsEditing))
            {
                _builtRevision = spline.Revision;
                _builtAsPreview = spline.IsEditing;
                if (_builtAsPreview)
                {
                    Previews++;
                }
                else
                {
                    Built = spline.Clone();
                }
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APollingReader_BuildsEverythingAfterASessionWithoutChange(bool commit)
    {
        var spline = CreateSpline(3);
        var reader = new PollingReader();
        reader.Update(spline);

        // An undo commits, then a click opens a session before the reader looks again.
        spline.SetPointPosition(0, Vector3.One);
        var session = spline.BeginEdit();
        reader.Update(spline);
        Assert.Equal(1, reader.Previews);
        Assert.False(reader.Built.ContentEquals(spline));

        if (commit)
        {
            session.Commit();
        }
        else
        {
            session.Cancel();
        }

        reader.Update(spline);

        Assert.True(reader.Built.ContentEquals(spline));
        var built = reader.Built;
        reader.Update(spline);
        Assert.Same(built, reader.Built);
    }

    [Fact]
    public void AHandlerThatThrows_DoesNotHideTheChangeFromTheOthers()
    {
        var spline = CreateSpline(3);
        var first = new NotSupportedException("first");
        var second = new NotSupportedException("second");
        SplineChangedHandler throwsFirst = (_, _) => throw first;
        SplineChangedHandler throwsSecond = (_, _) => throw second;
        spline.Changed += throwsFirst;
        var kinds = Record(spline);

        Assert.Same(first, Assert.Throws<NotSupportedException>(() => spline.SetPointPosition(0, Vector3.One)));
        Assert.Equal([SplineChangeKind.Committed], kinds);

        spline.Changed += throwsSecond;
        var both = Assert.Throws<AggregateException>(() => spline.SetPointPosition(0, Vector3.Zero));
        Assert.Equal([first, second], both.InnerExceptions);
        Assert.Equal(2, kinds.Count);

        spline.Changed -= throwsFirst;
        spline.Changed -= throwsSecond;
        spline.SetPointPosition(0, Vector3.Up);
        Assert.Equal(3, kinds.Count);
    }
}
