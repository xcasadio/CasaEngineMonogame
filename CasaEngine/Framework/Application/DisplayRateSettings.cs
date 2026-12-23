namespace CasaEngine.Framework.Application;

/// <summary>
/// How often the game updates and draws: a fixed step at a rate, or a variable step with an optional frame rate cap
/// (ADR-0349). Applied by <c>CasaEngineGame.ApplyDisplaySettings</c> without a restart.
/// </summary>
public readonly struct DisplayRateSettings : IEquatable<DisplayRateSettings>
{
    /// <summary>The rate of the fixed step when none is given: 60 per second, the step a game has by default.</summary>
    public const double DefaultFixedStepsPerSecond = 60d;

    /// <summary>True: one update per fixed step (<see cref="FixedStepsPerSecond"/>); false: one update per frame.</summary>
    public bool IsFixedTimeStep { get; }

    /// <summary>Updates per second with a fixed step; kept, unused, with a variable step.</summary>
    public double FixedStepsPerSecond { get; }

    /// <summary>
    /// Highest number of frames per second with a variable step; 0 for none (the screen rate with vertical sync, else as
    /// fast as the game draws). Not used with a fixed step, which already sets the rate.
    /// </summary>
    public double MaxFramesPerSecond { get; }

    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="fixedStepsPerSecond"/> is not a finite number above zero, or so high that its step is shorter than a
    /// tick of 100 ns; or <paramref name="maxFramesPerSecond"/> is negative, not finite, or above zero and as high.
    /// </exception>
    public DisplayRateSettings(bool isFixedTimeStep, double fixedStepsPerSecond, double maxFramesPerSecond = 0d)
    {
        if (!double.IsFinite(fixedStepsPerSecond) || fixedStepsPerSecond <= 0d || ToTicks(fixedStepsPerSecond) < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(fixedStepsPerSecond), fixedStepsPerSecond,
                "The fixed step rate must be a finite number of steps per second above zero, with a step of at least 100 ns.");
        }

        if (!double.IsFinite(maxFramesPerSecond) || maxFramesPerSecond < 0d || (maxFramesPerSecond > 0d && ToTicks(maxFramesPerSecond) < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(maxFramesPerSecond), maxFramesPerSecond,
                "The frame rate cap must be 0 (none) or a finite number of frames per second above zero, with a frame of at least 100 ns.");
        }

        IsFixedTimeStep = isFixedTimeStep;
        FixedStepsPerSecond = fixedStepsPerSecond;
        MaxFramesPerSecond = maxFramesPerSecond;
    }

    /// <summary>The fixed step as a time span, rounded to the nearest tick: 166 667 ticks at 60 per second.</summary>
    public TimeSpan FixedStep => TimeSpan.FromTicks(ToTicks(FixedStepsPerSecond));

    /// <summary>The rate of a step of <paramref name="step"/>; the inverse of <see cref="FixedStep"/>.</summary>
    public static double StepsPerSecond(TimeSpan step) => TimeSpan.TicksPerSecond / (double)step.Ticks;

    public bool Equals(DisplayRateSettings other)
        => IsFixedTimeStep == other.IsFixedTimeStep
            && FixedStepsPerSecond.Equals(other.FixedStepsPerSecond)
            && MaxFramesPerSecond.Equals(other.MaxFramesPerSecond);

    public override bool Equals(object obj) => obj is DisplayRateSettings other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(IsFixedTimeStep, FixedStepsPerSecond, MaxFramesPerSecond);

    public static bool operator ==(DisplayRateSettings left, DisplayRateSettings right) => left.Equals(right);

    public static bool operator !=(DisplayRateSettings left, DisplayRateSettings right) => !left.Equals(right);

    internal static long ToTicks(double perSecond) => (long)Math.Round(TimeSpan.TicksPerSecond / perSecond);
}
