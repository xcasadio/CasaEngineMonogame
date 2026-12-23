using CasaEngine.Core.Logging;

namespace CasaEngine.Framework.Application;

/// <summary>
/// Owns the update and draw rate of a game (ADR-0348): applies a <see cref="DisplayRateSettings"/> to the game loop, keeps it
/// as applied (so that reading it back gives the same values, the cap included with a fixed step), refuses a rate the loop
/// cannot run, and caps the frames of a variable step through its <see cref="FrameRateLimiter"/>.
/// </summary>
internal sealed class DisplayRateController
{
    /// <summary>The timing of the game loop: <c>Game</c> in the engine, a fake in tests.</summary>
    internal interface ILoop
    {
        bool IsFixedTimeStep { get; set; }

        TimeSpan TargetElapsedTime { get; set; }

        TimeSpan MaxElapsedTime { get; }
    }

    private readonly ILoop _loop;
    private readonly FrameRateLimiter _limiter;
    private DisplayRateSettings _rate;

    public DisplayRateController(ILoop loop, FrameRateLimiter limiter)
    {
        _loop = loop;
        _limiter = limiter;
    }

    /// <summary>True once a rate was applied.</summary>
    public bool HasRate { get; private set; }

    /// <summary>The rate last applied, as it was given.</summary>
    public DisplayRateSettings Rate => _rate;

    /// <summary>
    /// True when the loop can run the rate: its fixed step, and the frame of its cap, no longer than the longest step of the
    /// loop (<c>MaxElapsedTime</c>, 500 ms by default); a longer frame would make the game time run slow.
    /// </summary>
    public bool Fits(DisplayRateSettings rate)
        => rate.FixedStep <= _loop.MaxElapsedTime
            && (rate.MaxFramesPerSecond == 0d || TimeSpan.FromTicks(DisplayRateSettings.ToTicks(rate.MaxFramesPerSecond)) <= _loop.MaxElapsedTime);

    /// <exception cref="ArgumentOutOfRangeException">The loop cannot run <paramref name="rate"/>.</exception>
    public void EnsureFits(DisplayRateSettings rate, string parameterName)
    {
        if (!Fits(rate))
        {
            throw new ArgumentOutOfRangeException(parameterName, rate.FixedStepsPerSecond,
                $"A fixed step of {rate.FixedStep.TotalMilliseconds} ms or a frame rate cap of {rate.MaxFramesPerSecond} per second "
                + $"is slower than the longest step of the game ({_loop.MaxElapsedTime.TotalMilliseconds} ms).");
        }
    }

    /// <summary>The rate if the loop can run it; else a warning naming <paramref name="source"/>, and the default rate.</summary>
    public DisplayRateSettings FittingOrDefault(DisplayRateSettings rate, string source)
    {
        if (Fits(rate))
        {
            return rate;
        }

        Logs.WriteWarning($"{source}: a fixed step of {rate.FixedStepsPerSecond} per second or a cap of {rate.MaxFramesPerSecond} "
            + $"frames per second is slower than the longest step of the game ({_loop.MaxElapsedTime.TotalMilliseconds} ms); the default rate is used.");
        return new DisplayRateSettings(rate.IsFixedTimeStep, DisplayRateSettings.DefaultFixedStepsPerSecond);
    }

    /// <summary>Applies the rate at once; true when it differs from the rate applied before.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The loop cannot run <paramref name="rate"/>; nothing changes.</exception>
    public bool Apply(DisplayRateSettings rate)
    {
        EnsureFits(rate, nameof(rate));
        bool changed = !HasRate || _rate != rate;
        _loop.IsFixedTimeStep = rate.IsFixedTimeStep;
        _loop.TargetElapsedTime = rate.FixedStep;

        // A fixed step sets the rate itself: the cap is kept in the rate, not used.
        _limiter.SetMaxFramesPerSecond(rate.IsFixedTimeStep ? 0d : rate.MaxFramesPerSecond);
        _rate = rate;
        HasRate = true;
        return changed;
    }

    /// <summary>Called once a frame is presented: waits for the cap of a variable step.</summary>
    public void EndFrame() => _limiter.EndFrame();
}
