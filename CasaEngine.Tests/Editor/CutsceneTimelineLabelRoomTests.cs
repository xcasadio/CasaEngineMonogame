using CasaEngine.Editor.Controls.Cutscenes;
using CasaEngine.Editor.Controls.Timeline;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The place of the labels of the cutscene timeline, sorted by track, gives what the comparison of every pair gave.</summary>
public class CutsceneTimelineLabelRoomTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void SortedComputation_GivesWhatThePairwiseComputationGave(int seed)
    {
        var random = new Random(seed);
        var tracks = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var items = new List<TimelineItem>();
        for (int index = 0; index < 400; index++)
        {
            var kind = (TimelineItemKind)random.Next(0, 3); // Instant, Duration, Range
            // Starts on a coarse grid with small offsets, so equal starts and markers closer than 0.05 s happen often.
            float start = random.Next(0, 60) * 0.25f + (random.Next(0, 4) == 0 ? random.Next(-3, 4) * 0.02f : 0f);
            items.Add(new TimelineItem
            {
                TrackId = tracks[random.Next(tracks.Length)],
                StartTime = Math.Max(0f, start),
                Duration = kind == TimelineItemKind.Instant ? 0f : random.Next(0, 20) * 0.1f,
                Kind = kind,
            });
        }

        var room = new CutsceneTimelineLabelRoom();
        room.Compute(items);

        for (int index = 0; index < items.Count; index++)
        {
            Pairwise(items, index, out double next, out float inset, out double labelEnd);
            Assert.Equal(next, room.GetNextStartSeconds(index));
            Assert.Equal(inset, room.GetLabelInset(index));
            Assert.Equal(labelEnd, room.GetLabelEndSeconds(index));
        }
    }

    [Fact]
    public void BuffersAreReused_ForASmallerSecondCall()
    {
        var track = Guid.NewGuid();
        var room = new CutsceneTimelineLabelRoom();
        room.Compute(new List<TimelineItem>
        {
            new() { TrackId = track, StartTime = 0f, Duration = 2f, Kind = TimelineItemKind.Duration },
            new() { TrackId = track, StartTime = 1f, Kind = TimelineItemKind.Instant },
            new() { TrackId = track, StartTime = 3f, Kind = TimelineItemKind.Instant },
        });

        Assert.Equal(1d, room.GetLabelEndSeconds(0));
        Assert.Equal(1d, room.GetNextStartSeconds(1));
        Assert.Equal(double.PositiveInfinity, room.GetNextStartSeconds(2));

        room.Compute(new List<TimelineItem> { new() { TrackId = track, StartTime = 5f, Kind = TimelineItemKind.Instant } });
        Assert.Equal(double.PositiveInfinity, room.GetNextStartSeconds(0));
    }

    // The computation the timeline made before: every pair of items compared.
    private static void Pairwise(List<TimelineItem> items, int index, out double next, out float inset, out double labelEnd)
    {
        var current = items[index];
        bool isMarker = current.Kind == TimelineItemKind.Instant;
        next = double.PositiveInfinity;
        labelEnd = current.StartTime + current.Duration;
        inset = 0f;
        for (int other = 0; other < items.Count; other++)
        {
            var candidate = items[other];
            if (other == index || candidate.TrackId != current.TrackId)
            {
                continue;
            }

            if (candidate.StartTime > current.StartTime && candidate.StartTime < next)
            {
                next = candidate.StartTime;
            }

            if (isMarker && candidate.Kind == TimelineItemKind.Duration
                && candidate.StartTime <= current.StartTime && candidate.StartTime + candidate.Duration > current.StartTime)
            {
                next = current.StartTime;
            }

            if (!isMarker && candidate.Kind == TimelineItemKind.Instant)
            {
                if (Math.Abs(candidate.StartTime - current.StartTime) < 0.05f)
                {
                    inset = 14f;
                }
                else if (candidate.StartTime > current.StartTime && candidate.StartTime < labelEnd)
                {
                    labelEnd = candidate.StartTime;
                }
            }
        }
    }
}
