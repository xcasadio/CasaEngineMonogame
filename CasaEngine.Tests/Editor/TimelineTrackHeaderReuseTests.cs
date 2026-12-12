using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The header rows of the timeline are kept when a new model shows the same tracks, and rebuilt when the tracks change.</summary>
public class TimelineTrackHeaderReuseTests
{
    [Fact]
    public void SameTracks_KeepTheHeaderRows()
    {
        var timeline = Create(out var harness);
        var tracks = CreateTracks(3);
        timeline.SetModel(CreateModel(tracks));
        harness.AdvanceFrame(0);
        var before = Rows(timeline);

        timeline.SetModel(CreateModel(tracks));
        harness.AdvanceFrame(16);

        Assert.Equal(before, Rows(timeline));
    }

    [Fact]
    public void NewTracks_OrAChangedLabel_RebuildTheHeaderRows()
    {
        var timeline = Create(out var harness);
        var tracks = CreateTracks(3);
        timeline.SetModel(CreateModel(tracks));
        harness.AdvanceFrame(0);
        var first = Rows(timeline);

        timeline.SetModel(CreateModel(CreateTracks(3)));
        harness.AdvanceFrame(16);
        var second = Rows(timeline);
        Assert.NotSame(first[1], second[1]);

        var current = timeline.Model!.Tracks;
        current[0].Label = "Renamed";
        timeline.SetModel(CreateModel(current));
        harness.AdvanceFrame(32);
        Assert.NotSame(second[1], Rows(timeline)[1]);
    }

    private static TimelineControl Create(out ContentBrowserViewTestHarness harness)
    {
        harness = ContentBrowserViewTestHarness.Create(600, 400);
        var timeline = new TimelineControl(harness.Window);
        harness.Window.SetContent(timeline);
        return timeline;
    }

    private static MGElement[] Rows(TimelineControl timeline) => timeline.TrackHeaderPanel.Children.ToArray();

    private static List<TimelineTrack> CreateTracks(int count)
    {
        var tracks = new List<TimelineTrack>();
        for (int index = 0; index < count; index++)
        {
            tracks.Add(new TimelineTrack { Label = "Track " + index, IsEditable = false });
        }

        return tracks;
    }

    private static TimelineModel CreateModel(IEnumerable<TimelineTrack> tracks)
    {
        var model = new TimelineModel { DurationSeconds = 3f };
        model.Tracks.AddRange(tracks);
        return model;
    }
}
