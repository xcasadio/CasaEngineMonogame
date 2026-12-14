using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Tests.ContentBrowser;
using Microsoft.Xna.Framework;
using MGUI.Core.UI;
using MGUI.Shared.Input.Mouse;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The optional track change of the generic timeline: off by default, an item dragged to another track is dropped on it when the
/// option is on, even at an unchanged time.
/// </summary>
public sealed class TimelineTrackChangeTests
{
    private const float PixelsPerSecond = 96f;

    private sealed class Rig
    {
        public required ContentBrowserViewTestHarness Harness { get; init; }

        public required TimelineControl Timeline { get; init; }

        public required TimelineTrack First { get; init; }

        public required TimelineTrack Second { get; init; }

        public required TimelineItem Bar { get; init; }

        public List<(TimelineItem Item, float Time)> TimeCommits { get; } = new();

        public List<(TimelineItem Item, TimelineTrack Track, float Time)> TrackCommits { get; } = new();

        public int Time { get; set; } = 100;
    }

    private static Rig CreateRig(bool trackChange, bool verticalScroll = false)
    {
        var harness = ContentBrowserViewTestHarness.Create(1200, 300);
        var timeline = new TimelineControl(harness.Window, verticalScroll: verticalScroll, preciseHitTest: false, trackChange: trackChange)
        {
            MinimumPixelsPerSecond = PixelsPerSecond,
            MaximumPixelsPerSecond = PixelsPerSecond * 4f,
            PixelsPerSecond = PixelsPerSecond,
        };
        harness.Window.SetContent(timeline);

        var first = new TimelineTrack { Label = "First" };
        var second = new TimelineTrack { Label = "Second" };
        var model = new TimelineModel { DurationSeconds = 10f };
        model.Tracks.Add(first);
        model.Tracks.Add(second);
        var bar = new TimelineItem { TrackId = first.Id, StartTime = 2f, Duration = 1f, Kind = TimelineItemKind.Duration, ItemType = "Bar" };
        model.Items.Add(bar);
        timeline.SetModel(model);

        var rig = new Rig { Harness = harness, Timeline = timeline, First = first, Second = second, Bar = bar };
        timeline.ItemTimeEditCommitted += (item, time) => rig.TimeCommits.Add((item, time));
        timeline.ItemTrackChangeCommitted += (item, track, time) => rig.TrackCommits.Add((item, track, time));
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);
        return rig;
    }

    private static MGElement ViewportOf(TimelineControl timeline)
    {
        var field = typeof(TimelineControl).GetField("_viewport", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return (MGElement)field!.GetValue(timeline)!;
    }

    private static Rectangle LayoutBounds(MGElement viewport)
        => !viewport.ActualLayoutBounds.IsEmpty ? viewport.ActualLayoutBounds : viewport.LayoutBounds;

    private static Point ScreenPoint(Rig rig, float timeSeconds, TimelineTrack track)
    {
        var viewport = ViewportOf(rig.Timeline);
        Rectangle layoutBounds = LayoutBounds(viewport);
        Rectangle row = rig.Timeline.GetTrackBounds(layoutBounds, rig.Timeline.GetTrackIndex(track.Id));
        return viewport.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, new Point(TimeX(rig, layoutBounds, timeSeconds), row.Center.Y));
    }

    private static int TimeX(Rig rig, Rectangle layoutBounds, float timeSeconds)
        => layoutBounds.Left + TimelineControlMetrics.TimeAreaPaddingLeft + (int)MathF.Round(rig.Timeline.ViewTransform.TimeToViewportX(timeSeconds));

    private static void Drag(Rig rig, Point from, Point to)
    {
        var harness = rig.Harness;
        harness.AdvanceFrame(rig.Time += 16, from, MouseButton.Left);
        const int steps = 8;
        for (int step = 1; step <= steps; step++)
        {
            var position = new Point(from.X + ((to.X - from.X) * step / steps), from.Y + ((to.Y - from.Y) * step / steps));
            harness.AdvanceFrame(rig.Time += 16, position, MouseButton.Left);
        }

        harness.AdvanceFrame(rig.Time += 16, to, MouseButton.Left);
        harness.AdvanceFrame(rig.Time += 16, to);
        harness.AdvanceFrame(rig.Time += 16, to);
    }

    [Fact]
    public void TheOptionIsOffByDefault()
    {
        var harness = ContentBrowserViewTestHarness.Create(400, 200);

        Assert.False(new TimelineControl(harness.Window).TrackChangeEnabled);
        Assert.False(new TimelineControl(harness.Window, true, true, keepGrabOffset: true).TrackChangeEnabled);
        Assert.True(new TimelineControl(harness.Window, true, true, trackChange: true).TrackChangeEnabled);
    }

    [Fact]
    public void WithoutTheOption_ADropOnAnotherTrack_ChangesOnlyTheTime_AsBefore()
    {
        var rig = CreateRig(trackChange: false);

        Drag(rig, ScreenPoint(rig, 2.0f, rig.First), ScreenPoint(rig, 3.0f, rig.Second));

        Assert.Empty(rig.TrackCommits);
        var commit = Assert.Single(rig.TimeCommits);
        Assert.Same(rig.Bar, commit.Item);
        Assert.Equal(3.0f, commit.Time, 0.03f);
    }

    [Fact]
    public void WithTheOption_ADropOnAnotherTrack_GivesThatTrackAndTheTime()
    {
        var rig = CreateRig(trackChange: true);

        Drag(rig, ScreenPoint(rig, 2.0f, rig.First), ScreenPoint(rig, 3.0f, rig.Second));

        Assert.Empty(rig.TimeCommits);
        var commit = Assert.Single(rig.TrackCommits);
        Assert.Same(rig.Bar, commit.Item);
        Assert.Same(rig.Second, commit.Track);
        Assert.Equal(3.0f, commit.Time, 0.03f);
    }

    [Fact]
    public void WithTheOption_AStraightDragToAnotherTrack_AtTheSameTime_IsStillATrackChange()
    {
        var rig = CreateRig(trackChange: true);

        Drag(rig, ScreenPoint(rig, 2.0f, rig.First), ScreenPoint(rig, 2.0f, rig.Second));

        Assert.Empty(rig.TimeCommits);
        var commit = Assert.Single(rig.TrackCommits);
        Assert.Same(rig.Second, commit.Track);
        Assert.Equal(2.0f, commit.Time, 0.03f);
    }

    [Fact]
    public void WithTheOption_ADropOnTheSameTrack_ChangesOnlyTheTime()
    {
        var rig = CreateRig(trackChange: true);

        Drag(rig, ScreenPoint(rig, 2.0f, rig.First), ScreenPoint(rig, 3.0f, rig.First));

        Assert.Empty(rig.TrackCommits);
        Assert.Equal(3.0f, Assert.Single(rig.TimeCommits).Time, 0.03f);
    }

    [Fact]
    public void WithTheOption_ADropAboveTheTracks_ChangesOnlyTheTime()
    {
        var rig = CreateRig(trackChange: true);
        var viewport = ViewportOf(rig.Timeline);
        Rectangle layoutBounds = LayoutBounds(viewport);
        Rectangle first = rig.Timeline.GetTrackBounds(layoutBounds, 0);
        Point above = viewport.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, new Point(TimeX(rig, layoutBounds, 3.0f), first.Top - 6));

        Drag(rig, ScreenPoint(rig, 2.0f, rig.First), above);

        Assert.Empty(rig.TrackCommits);
        Assert.Equal(3.0f, Assert.Single(rig.TimeCommits).Time, 0.03f);
    }
}
