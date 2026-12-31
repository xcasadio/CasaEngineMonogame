using System;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Turns the elapsed time of the game into whole logic ticks of the layers, 60 per second: what does not make a tick yet is
/// kept for the next update.
/// </summary>
public sealed class Layers2dTickClock
{
    public const int TicksPerSecond = 60;

    // Part of a tick by which the accumulated time may fall short, so that rounding does not delay a tick.
    private const float Tolerance = 0.001f;

    private float _pendingTicks;

    /// <summary>The whole ticks that went by with <paramref name="elapsedSeconds"/>.</summary>
    public int Advance(float elapsedSeconds)
    {
        _pendingTicks += Math.Max(0f, elapsedSeconds) * TicksPerSecond;
        int ticks = (int)(_pendingTicks + Tolerance);
        _pendingTicks -= ticks;
        return ticks;
    }

    public void Reset() => _pendingTicks = 0f;
}
