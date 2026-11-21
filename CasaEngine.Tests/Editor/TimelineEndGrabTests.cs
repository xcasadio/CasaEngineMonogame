using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Editing;
using CasaEngine.Tests.ContentBrowser;
using Microsoft.Xna.Framework;
using MGUI.Core.UI;
using MGUI.Shared.Input.Mouse;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The two additions to the generic timeline for resizing a bar by its right edge: the precise hit test gives the
/// end of a resizable bar before any neighbour, and the snap context says which edge of the item the time stands for.</summary>
public sealed class TimelineEndGrabTests
{
    private const float Radius = TimelineControlMetrics.ItemHitRadius;
    private const float Handle = TimelineControlMetrics.ResizeHandleWidth;

    private static readonly TimelineViewTransform Transform = new() { PixelsPerSecond = 100f };
    private static readonly Rectangle TrackBounds = new(0, 0, 1000, 34);

    private static TimelineHitTestResult Precise(TimelineTrack track, List<TimelineItem> items, int x, int y = 17)
    {
        return TimelineHitTest.HitTestTrackPrecise(items, Transform, 0f, track, TrackBounds, Radius, Handle, new Point(x, y));
    }

    private static TimelineItem Bar(TimelineTrack track, float start, float duration, bool canResizeEnd, bool canResizeStart = false, TimelineItemKind kind = TimelineItemKind.Duration)
    {
        return new TimelineItem
        {
            TrackId = track.Id,
            StartTime = start,
            Duration = duration,
            Kind = kind,
            CanResizeEnd = canResizeEnd,
            CanResizeStart = canResizeStart,
        };
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    [InlineData(4f)]
    public void AtTheJunctionOfTwoBars_TheResizeOfTheFirstWins_WhateverTheLengthOfTheSecond(float secondDuration)
    {
        TimelineTrack track = new();
        TimelineItem first = Bar(track, 0f, 2f, canResizeEnd: true);
        TimelineItem second = Bar(track, 2f, secondDuration, canResizeEnd: true);

        foreach (var items in new[] { new List<TimelineItem> { first, second }, new List<TimelineItem> { second, first } })
        {
            foreach (int x in new[] { 195, 200, 205 })
            {
                var hit = Precise(track, items, x);
                Assert.Same(first, hit.Item);
                Assert.Equal(TimelineHitTestArea.ResizeEnd, hit.Area);
            }

            // Beyond the zone of the end, the body of the second bar is picked as before.
            Assert.Same(second, Precise(track, items, 215).Item);
            Assert.Equal(TimelineHitTestArea.ItemBody, Precise(track, items, 215).Area);
        }
    }

    [Fact]
    public void WithoutCanResizeEnd_TheJunctionGivesWhatItGaveBefore()
    {
        TimelineTrack track = new();
        TimelineItem first = Bar(track, 0f, 2f, canResizeEnd: false);
        TimelineItem second = Bar(track, 2f, 2f, canResizeEnd: false);
        List<TimelineItem> items = new() { first, second };

        var hit = Precise(track, items, 200);

        Assert.Same(second, hit.Item);
        Assert.Equal(TimelineHitTestArea.ItemBody, hit.Area);
    }

    [Fact]
    public void AMarkerAtTheEndOfTheBar_DoesNotTakeTheEndOfAResizableBar_ButStillWinsOverAFixedOne()
    {
        TimelineTrack track = new();
        TimelineItem marker = Bar(track, 2f, 0f, canResizeEnd: false, kind: TimelineItemKind.Marker);

        TimelineItem resizable = Bar(track, 0f, 2f, canResizeEnd: true);
        var hit = Precise(track, new List<TimelineItem> { resizable, marker }, 200);
        Assert.Same(resizable, hit.Item);
        Assert.Equal(TimelineHitTestArea.ResizeEnd, hit.Area);

        TimelineItem fixedBar = Bar(track, 0f, 2f, canResizeEnd: false);
        hit = Precise(track, new List<TimelineItem> { fixedBar, marker }, 200);
        Assert.Same(marker, hit.Item);

        // A marker in the middle of a resizable bar still wins there.
        TimelineItem middle = Bar(track, 1f, 0f, canResizeEnd: false, kind: TimelineItemKind.Marker);
        Assert.Same(middle, Precise(track, new List<TimelineItem> { resizable, middle }, 100).Item);
    }

    [Fact]
    public void ABarNarrowerThanTenPixels_HasNoResizeZone_AndReturnsItsBodyAcrossItsWidth()
    {
        TimelineTrack track = new();
        TimelineItem narrow = Bar(track, 0f, 0.09f, canResizeEnd: true);
        List<TimelineItem> items = new() { narrow };

        foreach (int x in new[] { 0, 4, 9, 13 })
        {
            var hit = Precise(track, items, x);
            Assert.Same(narrow, hit.Item);
            Assert.Equal(TimelineHitTestArea.ItemBody, hit.Area);
        }

        // At ten pixels the end is a resize zone again, and the body keeps its first pixels.
        TimelineItem wide = Bar(track, 0f, 0.1f, canResizeEnd: true);
        var wideHit = Precise(track, new List<TimelineItem> { wide }, 10);
        Assert.Equal(TimelineHitTestArea.ResizeEnd, wideHit.Area);
        Assert.Equal(TimelineHitTestArea.ItemBody, Precise(track, new List<TimelineItem> { wide }, 3).Area);
    }

    [Fact]
    public void TheNearestEndWins_WhenTwoResizableEndsAreInReach()
    {
        TimelineTrack track = new();
        TimelineItem a = Bar(track, 0f, 2f, canResizeEnd: true);
        TimelineItem b = Bar(track, 1f, 1.03f, canResizeEnd: true);

        Assert.Same(a, Precise(track, new List<TimelineItem> { a, b }, 199).Item);
        Assert.Same(b, Precise(track, new List<TimelineItem> { a, b }, 203).Item);
    }

    [Fact]
    public void TheResizeOfTheStart_AndTheMissesOutsideTheRow_AreUnchanged()
    {
        TimelineTrack track = new();
        TimelineItem both = Bar(track, 1f, 2f, canResizeEnd: true, canResizeStart: true);
        List<TimelineItem> items = new() { both };

        Assert.Equal(TimelineHitTestArea.ResizeStart, Precise(track, items, 100).Area);
        Assert.Equal(TimelineHitTestArea.ResizeEnd, Precise(track, items, 300).Area);
        Assert.Equal(TimelineHitTestArea.ItemBody, Precise(track, items, 200).Area);

        // Above or under the row of the bars, the end of a bar is not a target.
        Assert.Null(Precise(track, items, 300, y: 0).Item);
        Assert.Null(Precise(track, items, 300, y: 40).Item);
    }

    [Fact]
    public void TheSnapContext_SaysStartByDefault()
    {
        var context = new TimelineSnapContext { Model = new TimelineModel(), SnapSettings = new TimelineSnapSettings() };

        Assert.Equal(TimelineSnapEdge.Start, context.Edge);
    }

    private sealed class RecordingPolicy : ITimelineEditPolicy
    {
        public List<TimelineSnapEdge> Edges { get; } = new();

        public float SnapTime(float time, TimelineSnapContext context)
        {
            Edges.Add(context.Edge);
            return time;
        }

        public bool CanMoveItem(TimelineItem item, TimelineTrack targetTrack, float newStartTime) => true;

        public bool CanResizeItem(TimelineItem item, float newStartTime, float newDuration) => true;

        public bool CanInsertItem(TimelineTrack track, float time) => false;

        public TimelineValidationResult ValidateMove(TimelineModel model, TimelineItem item, TimelineTrack targetTrack, float newStartTime, float newDuration)
            => TimelineValidationResult.Valid;
    }

    private sealed class Rig
    {
        public required ContentBrowserViewTestHarness Harness { get; init; }

        public required TimelineControl Timeline { get; init; }

        public required TimelineTrack Track { get; init; }

        public required TimelineItem Bar { get; init; }

        public required RecordingPolicy Policy { get; init; }

        public List<(TimelineItem Item, float Start, float Duration)> Resizes { get; } = new();

        public List<(TimelineItem Item, float Time)> Moves { get; } = new();

        public int Time { get; set; } = 100;
    }

    private static Rig CreateRig()
    {
        const float pixelsPerSecond = 96f;
        var harness = ContentBrowserViewTestHarness.Create(1200, 200);
        var policy = new RecordingPolicy();
        var timeline = new TimelineControl(harness.Window, verticalScroll: false, preciseHitTest: true)
        {
            MinimumPixelsPerSecond = pixelsPerSecond,
            MaximumPixelsPerSecond = pixelsPerSecond * 4f,
            PixelsPerSecond = pixelsPerSecond,
            EditPolicy = policy,
        };
        harness.Window.SetContent(timeline);

        var track = new TimelineTrack { Label = "Track" };
        var model = new TimelineModel { DurationSeconds = 10f };
        model.Tracks.Add(track);
        var bar = new TimelineItem
        {
            TrackId = track.Id,
            StartTime = 2f,
            Duration = 1f,
            Kind = TimelineItemKind.Duration,
            ItemType = "Bar",
            IsEditable = true,
            CanMove = true,
            CanResizeEnd = true,
        };
        model.Items.Add(bar);
        timeline.SetModel(model);

        var rig = new Rig { Harness = harness, Timeline = timeline, Track = track, Bar = bar, Policy = policy };
        timeline.ItemResizeCommitted += (item, start, duration) => rig.Resizes.Add((item, start, duration));
        timeline.ItemTimeEditCommitted += (item, time) => rig.Moves.Add((item, time));
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);
        return rig;
    }

    private static MGElement ViewportOf(TimelineControl timeline)
    {
        var field = typeof(TimelineControl).GetField("_viewport", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return (MGElement)field!.GetValue(timeline)!;
    }

    private static Point ScreenPoint(Rig rig, float timeSeconds)
    {
        var viewport = ViewportOf(rig.Timeline);
        Rectangle layoutBounds = !viewport.ActualLayoutBounds.IsEmpty ? viewport.ActualLayoutBounds : viewport.LayoutBounds;
        Rectangle row = rig.Timeline.GetTrackBounds(layoutBounds, rig.Timeline.GetTrackIndex(rig.Track.Id));
        int x = layoutBounds.Left + TimelineControlMetrics.TimeAreaPaddingLeft + (int)MathF.Round(rig.Timeline.ViewTransform.TimeToViewportX(timeSeconds));
        return viewport.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, new Point(x, row.Center.Y));
    }

    private static void Drag(Rig rig, float grabSeconds, float dropSeconds)
    {
        Point from = ScreenPoint(rig, grabSeconds);
        Point to = ScreenPoint(rig, dropSeconds);
        var harness = rig.Harness;

        harness.AdvanceFrame(rig.Time += 16, from, MouseButton.Left);
        const int steps = 8;
        for (int step = 1; step <= steps; step++)
        {
            var position = new Point(from.X + ((to.X - from.X) * step / steps), from.Y);
            harness.AdvanceFrame(rig.Time += 16, position, MouseButton.Left);
        }

        harness.AdvanceFrame(rig.Time += 16, to, MouseButton.Left);
        harness.AdvanceFrame(rig.Time += 16, to);
        harness.AdvanceFrame(rig.Time += 16, to);
    }

    [Fact]
    public void AMoveGivesThePolicyTheStartEdge()
    {
        var rig = CreateRig();

        Drag(rig, 2.5f, 3.5f);

        Assert.NotEmpty(rig.Policy.Edges);
        Assert.All(rig.Policy.Edges, edge => Assert.Equal(TimelineSnapEdge.Start, edge));
        Assert.Single(rig.Moves);
        Assert.Empty(rig.Resizes);
    }

    [Fact]
    public void AResizeOfTheRightEdgeGivesThePolicyTheEndEdge_AndWritesTheNewDuration()
    {
        var rig = CreateRig();

        Drag(rig, 3.0f, 3.5f);

        Assert.NotEmpty(rig.Policy.Edges);
        Assert.All(rig.Policy.Edges, edge => Assert.Equal(TimelineSnapEdge.End, edge));
        Assert.Empty(rig.Moves);
        var resize = Assert.Single(rig.Resizes);
        Assert.Same(rig.Bar, resize.Item);
        Assert.Equal(2f, resize.Start, 3);
        Assert.Equal(1.5f, resize.Duration, 0.03f);
    }
}
