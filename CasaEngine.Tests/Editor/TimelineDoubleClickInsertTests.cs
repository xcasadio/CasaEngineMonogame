using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Tests.ContentBrowser;
using Microsoft.Xna.Framework;
using MGUI.Core.UI;
using MGUI.Shared.Input.Mouse;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The optional insertion by double-click of the generic timeline: off by default, only on the empty part of an editable track.</summary>
public sealed class TimelineDoubleClickInsertTests
{
    private const float PixelsPerSecond = 96f;

    private sealed class Rig
    {
        public required ContentBrowserViewTestHarness Harness { get; init; }

        public required TimelineControl Timeline { get; init; }

        public required TimelineTrack Editable { get; init; }

        public required TimelineTrack ReadOnly { get; init; }

        public List<(TimelineTrack Track, float Time)> Inserts { get; } = new();

        public int Time { get; set; } = 100;
    }

    private static Rig CreateRig(bool insertOnDoubleClick)
    {
        var harness = ContentBrowserViewTestHarness.Create(1200, 300);
        var timeline = new TimelineControl(harness.Window)
        {
            InsertOnDoubleClick = insertOnDoubleClick,
            MinimumPixelsPerSecond = PixelsPerSecond,
            MaximumPixelsPerSecond = PixelsPerSecond * 4f,
            PixelsPerSecond = PixelsPerSecond,
        };
        harness.Window.SetContent(timeline);

        var editable = new TimelineTrack { Label = "Events" };
        var readOnly = new TimelineTrack { Label = "Locked", IsEditable = false };
        var model = new TimelineModel { DurationSeconds = 10f };
        model.Tracks.Add(editable);
        model.Tracks.Add(readOnly);
        model.Items.Add(new TimelineItem { TrackId = editable.Id, StartTime = 4f, Kind = TimelineItemKind.Instant, ItemType = "Marker" });
        timeline.SetModel(model);

        var rig = new Rig { Harness = harness, Timeline = timeline, Editable = editable, ReadOnly = readOnly };
        timeline.InsertRequested += (track, time) => rig.Inserts.Add((track, time));
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);
        return rig;
    }

    private static Point ScreenPoint(Rig rig, TimelineTrack track, float timeSeconds)
    {
        var field = typeof(TimelineControl).GetField("_viewport", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var viewport = (MGElement)field!.GetValue(rig.Timeline)!;
        Rectangle layoutBounds = !viewport.ActualLayoutBounds.IsEmpty ? viewport.ActualLayoutBounds : viewport.LayoutBounds;
        Rectangle row = rig.Timeline.GetTrackBounds(layoutBounds, rig.Timeline.GetTrackIndex(track.Id));
        int x = layoutBounds.Left + TimelineControlMetrics.TimeAreaPaddingLeft + (int)MathF.Round(rig.Timeline.ViewTransform.TimeToViewportX(timeSeconds));
        return viewport.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, new Point(x, row.Center.Y));
    }

    private static void DoubleClick(Rig rig, TimelineTrack track, float timeSeconds)
    {
        Point point = ScreenPoint(rig, track, timeSeconds);
        rig.Time = rig.Harness.Click(rig.Time + 16, point);
        rig.Time = rig.Harness.Click(rig.Time + 16, point);
        rig.Harness.AdvanceFrame(rig.Time += 16, point);
    }

    [Fact]
    public void DoubleClickOnTheEmptyPartInsertsAtTheCursor()
    {
        var rig = CreateRig(insertOnDoubleClick: true);

        DoubleClick(rig, rig.Editable, 1f);

        var insert = Assert.Single(rig.Inserts);
        Assert.Same(rig.Editable, insert.Track);
        Assert.Equal(1f, insert.Time, 2);
    }

    [Fact]
    public void DoubleClickOnAnItemInsertsNothing()
    {
        var rig = CreateRig(insertOnDoubleClick: true);

        DoubleClick(rig, rig.Editable, 4f);

        Assert.Empty(rig.Inserts);
    }

    [Fact]
    public void DoubleClickOnAReadOnlyTrackInsertsNothing()
    {
        var rig = CreateRig(insertOnDoubleClick: true);

        DoubleClick(rig, rig.ReadOnly, 1f);

        Assert.Empty(rig.Inserts);
    }

    [Fact]
    public void DoubleClickInsertsNothingByDefault()
    {
        var rig = CreateRig(insertOnDoubleClick: false);

        DoubleClick(rig, rig.Editable, 1f);

        Assert.Empty(rig.Inserts);
    }
}
