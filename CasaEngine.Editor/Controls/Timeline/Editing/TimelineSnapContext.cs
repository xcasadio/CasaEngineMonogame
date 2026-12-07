#nullable enable

namespace CasaEngine.Editor.Controls.Timeline.Editing;

public sealed class TimelineSnapContext
{
    public required TimelineModel Model { get; init; }

    public TimelineTrack? Track { get; init; }

    public TimelineItem? Item { get; init; }

    public required TimelineSnapSettings SnapSettings { get; init; }

    /// <summary>The edge of <see cref="Item"/> that the time stands for: <see cref="TimelineSnapEdge.End"/> while the
    /// right edge is resized, <see cref="TimelineSnapEdge.Start"/> otherwise.</summary>
    public TimelineSnapEdge Edge { get; init; } = TimelineSnapEdge.Start;
}
