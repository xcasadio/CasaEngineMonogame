using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

public sealed class TimelineAllocationTests
{
    private const int Rounds = 100;

    [Fact]
    public void TheTicksOfTheRulerAreFormattedOnce()
    {
        var cache = new TimelineTimeLabelCache();
        Read(cache);

        long before = AllocationWindow.Start();
        Read(cache);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal("1.5", cache.Get(1.5f, TimelineTimeUnit.Seconds, 60f));
        Assert.Equal("90", cache.Get(1.5f, TimelineTimeUnit.Frames, 60f));
    }

    private static void Read(TimelineTimeLabelCache cache)
    {
        for (int round = 0; round < Rounds; round++)
        {
            for (int tick = 0; tick < 20; tick++)
            {
                cache.Get(tick * 0.5f, TimelineTimeUnit.Seconds, 60f);
            }
        }
    }

    [Fact]
    public void TheRenderContextIsReused()
    {
        var model = new TimelineModel();
        var transform = new TimelineViewTransform();
        TimelineRenderContext cached = TimelineRenderContext.Refresh(null, model, transform, 0f, null, null, 1f);

        long before = AllocationWindow.Start();
        TimelineRenderContext next = cached;
        for (int round = 0; round < Rounds; round++)
        {
            next = TimelineRenderContext.Refresh(next, model, transform, round, null, null, 2f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Same(cached, next);
        Assert.Equal(Rounds - 1, next.CurrentTime);
        Assert.Equal(2f, next.FontScale);
    }

    [Fact]
    public void HittingATrackDoesNotAllocate()
    {
        TimelineTrack track = new();
        var items = new List<TimelineItem>
        {
            new() { TrackId = track.Id, StartTime = 0f, Duration = 4f, Kind = TimelineItemKind.Duration },
            new() { TrackId = track.Id, StartTime = 2f, Kind = TimelineItemKind.Marker },
        };
        var transform = new TimelineViewTransform { PixelsPerSecond = 100f };
        var bounds = new Rectangle(0, 0, 1000, 34);
        Hit();

        long before = AllocationWindow.Start();
        for (int round = 0; round < Rounds; round++)
        {
            Hit();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Hit()
        {
            for (int x = 0; x < 600; x += 100)
            {
                _ = TimelineHitTest.HitTestTrack(items, transform, 0f, track, bounds, 8f, 6f, new Point(x, 17)).Item;
                _ = TimelineHitTest.HitTestTrackPrecise(items, transform, 0f, track, bounds, 8f, 6f, new Point(x, 17)).Item;
            }
        }
    }
}
