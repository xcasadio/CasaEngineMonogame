#nullable enable

namespace CasaEngine.Editor.Controls.Timeline.Playback;

internal enum TimelineTransportStatus
{
    Paused,
    Playing,
    Seeking,
}

/// <summary>
/// The preview of one document, as the shared playback bar and the keys of its timeline see it (ADR-0550): a read-only state,
/// read on every frame, and the requests. Reading the state must not allocate.
/// </summary>
internal interface ITimelineTransport
{
    /// <summary>Null when the preview can be driven; otherwise what to say to the user (a constant string).</summary>
    string? UnavailableReason { get; }

    TimelineTransportStatus Status { get; }

    double TimeSeconds { get; }

    /// <summary>Null for a preview with no end.</summary>
    double? DurationSeconds { get; }

    /// <summary>The length of one image, for the display of a time as an image number.</summary>
    double FrameSeconds { get; }

    /// <summary>From 0 to 1 while <see cref="Status"/> is <see cref="TimelineTransportStatus.Seeking"/>.</summary>
    float SeekProgress { get; }

    /// <summary>Whether playing from here has nothing left to show, so that the play command starts again from 0.</summary>
    bool IsAtEnd => DurationSeconds is { } duration && duration > 0 && TimeSeconds >= duration - (FrameSeconds / 2);

    bool Loop { get; }

    float Speed { get; }

    /// <summary>Plays from the current time, or pauses.</summary>
    void TogglePlayPause();

    /// <summary>Pauses at time 0.</summary>
    void GoToStart();

    /// <summary>Goes to a time, between 0 and the end, and leaves the preview paused there.</summary>
    void SeekTo(double seconds);

    /// <summary>Pauses and moves one image back (-1) or forward (+1).</summary>
    void StepFrame(int direction);

    /// <summary>Stops a move in progress, paused at the time reached.</summary>
    void CancelSeek();

    void SetLoop(bool loop);

    void SetSpeed(float speed);
}
