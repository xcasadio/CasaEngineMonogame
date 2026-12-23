using System.Diagnostics;

namespace CasaEngine.Framework.Application;

/// <summary>
/// Caps the frame rate of a variable step (ADR-0349, open point P6 (a)): after each presented frame it waits until the
/// deadline of the next one, sleeping a millisecond at a time while at least two remain, then yielding, as the fixed step
/// of the game waits for its next step. Deadlines follow one another by one frame, so the average rate is the cap even when
/// a wait ends late; a frame later than its deadline by more than a whole frame starts the count again from now, without
/// rushing the following frames to catch up. Allocates nothing.
/// </summary>
internal sealed class FrameRateLimiter
{
    /// <summary>The time source of the limiter; a test gives its own.</summary>
    internal interface IClock
    {
        long Frequency { get; }

        long Timestamp { get; }

        void Sleep();

        void Yield();
    }

    private sealed class StopwatchClock : IClock
    {
        public long Frequency => Stopwatch.Frequency;

        public long Timestamp => Stopwatch.GetTimestamp();

        public void Sleep() => Thread.Sleep(1);

        public void Yield() => Thread.Yield();
    }

    private readonly IClock _clock;
    private readonly long _sleepMargin;
    private long _period;
    private long _deadline;
    private bool _hasDeadline;

    public FrameRateLimiter()
        : this(new StopwatchClock())
    {
    }

    internal FrameRateLimiter(IClock clock)
    {
        _clock = clock;
        _sleepMargin = clock.Frequency * 2 / 1000;
    }

    /// <summary>Frames per second; 0 when the limiter does not wait.</summary>
    public double MaxFramesPerSecond { get; private set; }

    /// <summary>Sets the cap, 0 for none; a new cap starts its count from the next frame.</summary>
    public void SetMaxFramesPerSecond(double maxFramesPerSecond)
    {
        if (!double.IsFinite(maxFramesPerSecond) || maxFramesPerSecond < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(maxFramesPerSecond), maxFramesPerSecond, "The cap must be 0 or a finite number above zero.");
        }

        MaxFramesPerSecond = maxFramesPerSecond;
        _period = maxFramesPerSecond > 0d ? Math.Max(1L, (long)Math.Round(_clock.Frequency / maxFramesPerSecond)) : 0L;
        _hasDeadline = false;
    }

    /// <summary>Forgets the deadline: the next frame starts the count again, without waiting.</summary>
    public void Reset() => _hasDeadline = false;

    /// <summary>Called once a frame is presented: waits until the deadline of the next frame.</summary>
    public void EndFrame()
    {
        if (_period == 0L)
        {
            return;
        }

        long now = _clock.Timestamp;
        if (!_hasDeadline || now - _deadline > _period)
        {
            _deadline = now + _period;
            _hasDeadline = true;
            return;
        }

        while (_deadline - now > 0L)
        {
            if (_deadline - now >= _sleepMargin)
            {
                _clock.Sleep();
            }
            else
            {
                _clock.Yield();
            }

            now = _clock.Timestamp;
        }

        _deadline += _period;
    }
}
