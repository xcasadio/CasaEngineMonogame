#nullable enable

using CasaEngine.Editor.Controls.Timeline.Playback;

namespace CasaEngine.Tests.Editor;

/// <summary>A preview that records what the bar and the keys ask of it.</summary>
internal sealed class FakeTimelineTransport : ITimelineTransport
{
    public List<string> Requests { get; } = [];

    public string? UnavailableReason { get; set; }
    public TimelineTransportStatus Status { get; set; }
    public double TimeSeconds { get; set; }
    public double? DurationSeconds { get; set; } = 2d;
    public double FrameSeconds { get; set; } = 1d / 60;
    public float SeekProgress { get; set; }
    public bool Loop { get; set; }
    public float Speed { get; set; } = 1f;

    public void TogglePlayPause()
    {
        Requests.Add("toggle");
        Status = Status == TimelineTransportStatus.Paused ? TimelineTransportStatus.Playing : TimelineTransportStatus.Paused;
    }

    public void GoToStart()
    {
        Requests.Add("start");
        TimeSeconds = 0;
        Status = TimelineTransportStatus.Paused;
    }

    public void SeekTo(double seconds)
    {
        Requests.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"seek {seconds:0.###}"));
        TimeSeconds = seconds;
        Status = TimelineTransportStatus.Paused;
    }

    public void StepFrame(int direction) => Requests.Add($"step {direction}");

    public void CancelSeek()
    {
        Requests.Add("cancel");
        Status = TimelineTransportStatus.Paused;
    }

    public void SetLoop(bool loop)
    {
        Requests.Add($"loop {loop}");
        Loop = loop;
    }

    public void SetSpeed(float speed)
    {
        Requests.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"speed {speed}"));
        Speed = speed;
    }
}
