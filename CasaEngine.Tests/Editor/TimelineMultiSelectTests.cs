using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Tests.ContentBrowser;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The optional multiple selection of the generic timeline: off by default (a Ctrl+click then selects one item, as before), and with
/// the option, the selected items kept across a new model, moved together by one event and deleted together by one event.
/// </summary>
public sealed class TimelineMultiSelectTests
{
    private static (TimelineControl Timeline, TimelineItem First, TimelineItem Second, TimelineModel Model) Create(bool multiSelect)
    {
        var harness = ContentBrowserViewTestHarness.Create(1200, 300);
        var timeline = new TimelineControl(harness.Window, verticalScroll: false, preciseHitTest: false, multiSelect: multiSelect);
        harness.Window.SetContent(timeline);
        var track = new TimelineTrack { Label = "Track" };
        var model = new TimelineModel { DurationSeconds = 10f };
        model.Tracks.Add(track);
        var first = new TimelineItem { TrackId = track.Id, StartTime = 1f, Duration = 1f, Kind = TimelineItemKind.Duration, ItemType = "Bar", IsEditable = true };
        var second = new TimelineItem { TrackId = track.Id, StartTime = 4f, Duration = 1f, Kind = TimelineItemKind.Duration, ItemType = "Bar", IsEditable = true };
        model.Items.Add(first);
        model.Items.Add(second);
        timeline.SetModel(model);
        return (timeline, first, second, model);
    }

    [Fact]
    public void WithoutTheOption_ToggleSelectsOneItem_AndNoGroupIsKept()
    {
        var (timeline, first, second, _) = Create(multiSelect: false);
        Assert.False(timeline.MultiSelectEnabled);

        timeline.SetSelectedItemId(first.Id);
        timeline.ToggleItemSelection(second.Id, true);
        timeline.SetSelectedItemIds(first.Id, [second.Id]);

        Assert.Equal([first], timeline.GetSelectedItems());
        Assert.False(timeline.IsItemSelected(second.Id));
        Assert.False(timeline.MovesGroup(first.Id));
    }

    [Fact]
    public void WithTheOption_TheGroupIsKeptAcrossANewModel_MovesByOneEvent_AndIsDeletedByOneEvent()
    {
        var (timeline, first, second, model) = Create(multiSelect: true);
        IReadOnlyList<TimelineItem>? lastSelection = null;
        timeline.SelectedItemsChanged += items => lastSelection = items;
        (IReadOnlyList<TimelineItem> Items, float Offset)? moved = null;
        timeline.ItemsMoveCommitted += (items, offset) => moved = (items, offset);
        IReadOnlyList<TimelineItem>? deleted = null;
        timeline.ItemsDeleteRequested += items => deleted = items;

        timeline.SetSelectedItemId(first.Id);
        timeline.ToggleItemSelection(second.Id, true);
        Assert.Equal([second, first], lastSelection);
        Assert.True(timeline.MovesGroup(first.Id));

        timeline.SetModel(model);
        Assert.Equal([second, first], timeline.GetSelectedItems());

        timeline.CommitDraggedItems(first.Id, 1.5f);
        Assert.NotNull(moved);
        Assert.Equal([second, first], moved!.Value.Items);
        Assert.Equal(0.5f, moved.Value.Offset, 3);

        Assert.True(timeline.TryDeleteSelectedItem());
        Assert.Equal([second, first], deleted);

        // A selection made without Ctrl leaves the group.
        timeline.SetSelectedItemId(first.Id);
        Assert.Equal([first], timeline.GetSelectedItems());
    }
}
