#nullable enable

using System;

namespace CasaEngine.Editor.Controls.Timeline.Playback;

/// <summary>What a button of the bar and a key of the timeline ask, in one place so that they cannot differ.</summary>
internal static class TimelineTransportCommands
{
    /// <summary>Plays or pauses; a paused preview that reached its end starts again from 0.</summary>
    public static void PlayPause(ITimelineTransport transport)
    {
        if (transport.Status == TimelineTransportStatus.Paused && transport.DurationSeconds is { } duration && duration > 0
            && transport.TimeSeconds >= duration - (transport.FrameSeconds / 2))
        {
            transport.GoToStart();
        }

        transport.TogglePlayPause();
    }

    public static void GoToEnd(ITimelineTransport transport)
    {
        if (transport.DurationSeconds is { } duration)
        {
            transport.SeekTo(Math.Max(0d, duration));
        }
    }
}
