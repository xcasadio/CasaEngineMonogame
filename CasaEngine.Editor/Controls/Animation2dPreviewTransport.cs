#nullable enable

using System;
using System.Collections.Generic;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Playback;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The preview clock of one 2D animation document, driven by the shared playback bar (ADR-0550). Loop and speed are view
/// settings of the document: the loop starts from the animation type and is never written back to the asset.
/// </summary>
internal sealed class Animation2dPreviewTransport : ITimelineTransport
{
    private const double FrameLength = 1.0 / 60.0;

    private readonly Action<float> _applyTime;
    private readonly Action<List<float>> _collectKeyTimes;
    private readonly Action _playingChanged;
    private readonly Action _moved;
    private readonly List<float> _keyTimes = new();

    private bool _hasAnimation;
    private float _duration;
    private bool _assetLoops;
    private bool? _loopOverride;
    private bool _pingPong;
    private bool _backward;

    public Animation2dPreviewTransport(Action<float> applyTime, Action<List<float>> collectKeyTimes, Action playingChanged, Action moved)
    {
        _applyTime = applyTime ?? throw new ArgumentNullException(nameof(applyTime));
        _collectKeyTimes = collectKeyTimes ?? throw new ArgumentNullException(nameof(collectKeyTimes));
        _playingChanged = playingChanged ?? throw new ArgumentNullException(nameof(playingChanged));
        _moved = moved ?? throw new ArgumentNullException(nameof(moved));
    }

    public float Time { get; private set; }

    public float Duration => _duration;

    public bool IsPlaying { get; private set; }

    public string? UnavailableReason => !_hasAnimation
        ? "No document is open."
        : _duration <= 0f ? "This animation has nothing to play." : null;

    public TimelineTransportStatus Status => IsPlaying ? TimelineTransportStatus.Playing : TimelineTransportStatus.Paused;

    public double TimeSeconds => Time;

    public double? DurationSeconds => _duration;

    public double FrameSeconds => FrameLength;

    public float SeekProgress => 0f;

    public bool Loop => _loopOverride ?? _assetLoops;

    public float Speed { get; private set; } = 1f;

    /// <summary>What the preview now plays: called each time it is rebuilt from the asset.</summary>
    public void SetAnimation(bool hasAnimation, float durationSeconds, bool assetLoops)
    {
        _hasAnimation = hasAnimation;
        _duration = Math.Max(0f, durationSeconds);
        _assetLoops = assetLoops;
        Time = hasAnimation ? Math.Clamp(Time, 0f, _duration) : 0f;
        if (!hasAnimation)
        {
            SetPlaying(false);
        }
    }

    /// <summary>Moves to a time without changing whether the preview plays (a drag in the ruler).</summary>
    public void Place(float seconds)
    {
        _backward = false;
        Apply(seconds);
    }

    /// <summary>Keeps the time the preview component reports while paused.</summary>
    public void Sync(float seconds) => Time = seconds;

    public void Play()
    {
        if (UnavailableReason != null)
        {
            return;
        }

        if (!_pingPong && !Loop && Time >= _duration)
        {
            Place(0f);
        }

        SetPlaying(true);
    }

    public void Pause() => SetPlaying(false);

    public void Advance(float elapsedSeconds)
    {
        if (!IsPlaying)
        {
            return;
        }

        if (_duration <= 0f)
        {
            SetPlaying(false);
            return;
        }

        float elapsed = Math.Max(0f, elapsedSeconds) * Speed;
        if (_pingPong)
        {
            AdvancePingPong(elapsed);
            return;
        }

        float next = Time + elapsed;
        if (next >= _duration)
        {
            if (Loop)
            {
                next %= _duration;
            }
            else
            {
                next = _duration;
                SetPlaying(false);
            }
        }

        Place(next);
    }

    private void AdvancePingPong(float elapsed)
    {
        float period = 2f * _duration;
        float next = (_backward ? period - Time : Time) + elapsed;
        if (next >= period)
        {
            if (Loop)
            {
                next %= period;
            }
            else
            {
                next = 0f;
                SetPlaying(false);
            }
        }

        _backward = next > _duration;
        Apply(_backward ? period - next : next);
    }

    private void Apply(float seconds)
    {
        Time = Math.Clamp(seconds, 0f, _duration);
        _applyTime(Time);
    }

    public void TogglePlayPause()
    {
        if (IsPlaying)
        {
            Pause();
        }
        else
        {
            Play();
        }
    }

    public void GoToStart() => SeekTo(0d);

    public void SeekTo(double seconds)
    {
        Pause();
        Place((float)seconds);
        _moved();
    }

    /// <summary>One image of a 2D animation is the neighbouring key of its timeline.</summary>
    public void StepFrame(int direction)
    {
        _keyTimes.Clear();
        _collectKeyTimes(_keyTimes);

        float target = direction > 0 ? _duration : 0f;
        for (int index = 0; index < _keyTimes.Count; index++)
        {
            float key = _keyTimes[index];
            if (direction > 0 && key > Time + TimelineControlMetrics.Epsilon && key < target)
            {
                target = key;
            }
            else if (direction < 0 && key < Time - TimelineControlMetrics.Epsilon && key > target)
            {
                target = key;
            }
        }

        SeekTo(target);
    }

    public void CancelSeek()
    {
    }

    /// <summary>A PingPong goes forth and back; a loop turn is the whole of it, and <see cref="Time"/> is the time of the clip.</summary>
    public void SetPingPong(bool pingPong)
    {
        _pingPong = pingPong;
        _backward &= pingPong;
    }

    public void SetLoop(bool loop) => _loopOverride = loop;

    public void SetSpeed(float speed)
    {
        if (speed > 0f && float.IsFinite(speed))
        {
            Speed = speed;
        }
    }

    private void SetPlaying(bool playing)
    {
        if (IsPlaying == playing)
        {
            return;
        }

        IsPlaying = playing;
        _playingChanged();
    }
}
