using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Application;

/// <summary>
/// The time of the simulation of one game, apart from the <c>TimeScale</c> the game writes itself: it pauses, steps and slows the
/// world, the physics, the interface and the effects (ADR-0486). Never paused and at speed 1, a game receives the very
/// <see cref="GameTime"/> of MonoGame. In a build without the debug tools it never pauses nor slows.
/// </summary>
public sealed class SimulationClock
{
    /// <summary>The slowest <see cref="Speed"/>.</summary>
    public const float MinimumSpeed = 0.05f;

    private const float DefaultStepSeconds = 1f / 60f;

    // Reused each frame, so a frame allocates nothing.
    private readonly GameTime _simulated = new();
    private float _speed = 1f;
    private float _drawElapsedSeconds;

    // True once the time given was not the one of MonoGame, until Reset: the total is then the simulated one.
    private bool _hasDiverged;

    // True from the start of a step to the end of its update; an exception of the game leaves it true.
    private bool _isStepRunning;

    public bool IsPaused { get; private set; }

    /// <summary>From <see cref="MinimumSpeed"/> to 1. A step ignores it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside these bounds, or not a number.</exception>
    public float Speed
    {
        get => _speed;
        set
        {
            if (!(value >= MinimumSpeed && value <= 1f))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, $"The speed goes from {MinimumSpeed} to 1.");
            }

#if CASAENGINE_DEBUG_TOOLS
            _speed = value;
#endif
        }
    }

    /// <summary>
    /// Changes when steps asked for were given up: pending ones dropped, or the clock reset (start or end of a play session) with
    /// steps pending or a step whose update did not end, as when the game throws during it.
    /// </summary>
    internal int StepInterruptions { get; private set; }

    /// <summary>The steps still to run.</summary>
    public int PendingSteps { get; private set; }

    /// <summary>True when the next update does not move the simulation: read it before the update of the game.</summary>
    public bool IsNextFrameHalted => IsPaused && PendingSteps == 0;

    /// <summary>True when this frame does not move the simulation: read it during and after the update of the game.</summary>
    public bool IsFrameHalted { get; private set; }

    /// <summary>Run on the game thread before a frame is computed: a pause asked from another thread applies there.</summary>
    internal Action FrameStarting { get; set; }

    /// <summary>Run when the clock is reset, at the start and at the end of a play session.</summary>
    internal Action Resetting { get; set; }

    /// <summary>Raised when <see cref="IsPaused"/> changes.</summary>
    public event Action PausedChanged;

    /// <summary>True when this frame is one step.</summary>
    internal bool IsStepFrame { get; private set; }

    /// <summary>The time of the last frame of MonoGame, whatever the simulation did with it.</summary>
    internal float RealElapsedSeconds { get; private set; }

    public void Pause()
    {
#if CASAENGINE_DEBUG_TOOLS
        SetPaused(true);
#endif
    }

    /// <summary>Runs again, and drops the pending steps.</summary>
    /// <summary>Pauses and gives up the steps asked for and not run, as a pause the game did not ask for does (ADR-0505).</summary>
    internal void PauseAndDropSteps()
    {
        if (PendingSteps > 0)
        {
            StepInterruptions++;
        }

        PendingSteps = 0;
        Pause();
    }

    public void Resume()
    {
        if (PendingSteps > 0)
        {
            StepInterruptions++;
        }

        PendingSteps = 0;
        SetPaused(false);
    }

    /// <summary>Pauses, then runs <paramref name="count"/> more steps, one per frame.</summary>
    public void RequestSteps(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
#if CASAENGINE_DEBUG_TOOLS
        SetPaused(true);
        PendingSteps += count;
#endif
    }

    /// <summary>
    /// The time of the frame to simulate, from the <paramref name="real"/> one: the same object while nothing paused nor slowed,
    /// zero while paused, <paramref name="fixedStepSeconds"/> (1/60 s when it is not positive) for a step.
    /// </summary>
    internal GameTime BeginFrame(GameTime real, float fixedStepSeconds)
    {
        FrameStarting?.Invoke();
        RealElapsedSeconds = (float)real.ElapsedGameTime.TotalSeconds;
        IsFrameHalted = false;
        IsStepFrame = false;

        if (!IsPaused && _speed == 1f && !_hasDiverged)
        {
            _drawElapsedSeconds += RealElapsedSeconds;
            return real;
        }

        if (!_hasDiverged)
        {
            _hasDiverged = true;
            _simulated.TotalGameTime = real.TotalGameTime - real.ElapsedGameTime;
        }

        TimeSpan elapsed;
        if (!IsPaused)
        {
            elapsed = TimeSpan.FromTicks((long)(real.ElapsedGameTime.Ticks * (double)_speed));
        }
        else if (PendingSteps > 0)
        {
            PendingSteps--;
            IsStepFrame = true;
            _isStepRunning = true;
            elapsed = StepDuration(fixedStepSeconds > 0f ? fixedStepSeconds : DefaultStepSeconds);
        }
        else
        {
            IsFrameHalted = true;
            elapsed = TimeSpan.Zero;
        }

        _simulated.ElapsedGameTime = elapsed;
        _simulated.TotalGameTime += elapsed;
        _simulated.IsRunningSlowly = real.IsRunningSlowly;
        _drawElapsedSeconds += (float)elapsed.TotalSeconds;
        return _simulated;
    }

    // Rounded up to the tick: a step is as long as a frame of MonoGame at that rate (166 667 ticks at 60 Hz), and never short of
    // the step of a system that accumulates the time, which a truncation would be.
    private static TimeSpan StepDuration(float seconds) => TimeSpan.FromTicks((long)Math.Ceiling(seconds * (double)TimeSpan.TicksPerSecond));

    /// <summary>
    /// The time simulated since the last draw, or <paramref name="realDrawSeconds"/> while the clock never changed the time.
    /// </summary>
    internal float TakeDrawElapsedSeconds(float realDrawSeconds)
    {
        float simulated = _drawElapsedSeconds;
        _drawElapsedSeconds = 0f;
        return _hasDiverged ? simulated : realDrawSeconds;
    }

    /// <summary>The update of the frame ran to its end: its step is not lost if the clock is reset now.</summary>
    internal void EndFrame() => _isStepRunning = false;

    /// <summary>With the reset of <see cref="LoadTimeDiscard"/>: the time of this frame is zero; the total stays, as in MonoGame.</summary>
    internal void DropFrameTime()
    {
        _simulated.ElapsedGameTime = TimeSpan.Zero;
        RealElapsedSeconds = 0f;
        _drawElapsedSeconds = 0f;
    }

    /// <summary>Running at full speed, with the time of MonoGame again.</summary>
    internal void Reset()
    {
        if (PendingSteps > 0 || _isStepRunning)
        {
            StepInterruptions++;
        }

        _isStepRunning = false;
        PendingSteps = 0;
        _speed = 1f;
        _hasDiverged = false;
        _drawElapsedSeconds = 0f;
        IsFrameHalted = false;
        IsStepFrame = false;
        SetPaused(false);
        Resetting?.Invoke();
    }

    private void SetPaused(bool paused)
    {
        if (IsPaused == paused)
        {
            return;
        }

        IsPaused = paused;
        PausedChanged?.Invoke();
    }
}
