using CasaEngine.Core.Math;

namespace CasaEngine.Framework.Scene.Interpolation;

/// <summary>
/// The clock of a logic that poses its entities at steps (ADR-0350). Its owner validates a step with <see cref="Commit()"/>
/// when the state it poses really changed; the entities attached to the clock then keep their state before and after the
/// step, and are drawn between the two at <see cref="Alpha"/>, one step late at most. A cycle of the logic that does not run
/// commits nothing, so the measured interval covers it.
/// </summary>
/// <remarks>
/// The clock counts its own time: the world advances it with its frame time (<see cref="AdvancesWithWorld"/>), or its
/// owner does with <see cref="Advance"/>. Logic, physics, audio and traces never read an interpolated value: the drawn state
/// is only visible inside a render scope (<see cref="OpenRenderScope"/>), which the game opens around its drawing.
/// </remarks>
public sealed class RenderInterpolationClock : IRenderScope
{
    private const double StepRoundingTolerance = 1e-9;

    // The render scopes open on all the clocks of the process: while it is 0, no entity is drawn at a render time, so the draw
    // paths can skip asking the clocks (ADR-0378). Counted across threads, so a scope open anywhere keeps the full check.
    private static int _openRenderScopeCount;

    private readonly List<IRenderInterpolated> _targets = [];
    private double _lastCommitSeconds;
    private double _intervalSeconds;
    private int _commitCount;
    private int _renderScopeDepth;
    private int _renderScopeVersion;

    /// <param name="nominalStepSeconds">The step of the logic, used as the interval until two steps were committed.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="nominalStepSeconds"/> is not a positive finite number.</exception>
    public RenderInterpolationClock(double nominalStepSeconds)
        : this(nominalStepSeconds, captureSkinnedPosesSynchronously: false)
    {
    }

    /// <param name="nominalStepSeconds">The step of the logic, used as the interval until two steps were committed.</param>
    /// <param name="captureSkinnedPosesSynchronously">
    /// Capture skinned poses at the root commit. Use only if logic finalizes the root and skeleton before each commit and reset.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="nominalStepSeconds"/> is not a positive finite number.</exception>
    public RenderInterpolationClock(double nominalStepSeconds, bool captureSkinnedPosesSynchronously)
    {
        if (!double.IsFinite(nominalStepSeconds) || nominalStepSeconds <= 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(nominalStepSeconds), nominalStepSeconds, "The nominal step must be a positive finite number of seconds.");
        }

        NominalStepSeconds = nominalStepSeconds;
        _intervalSeconds = nominalStepSeconds;
        CaptureSkinnedPosesSynchronously = captureSkinnedPosesSynchronously;
    }

    internal bool CaptureSkinnedPosesSynchronously { get; }

    // For targets during CaptureStep: identical and earlier commits use the last effective date.
    internal double CaptureStepSeconds => _lastCommitSeconds;

    /// <summary>The step of the logic, used as the interval until two steps were committed.</summary>
    public double NominalStepSeconds { get; }

    /// <summary>The time of the clock, in seconds, advanced by <see cref="Advance"/>.</summary>
    public double TimeSeconds { get; private set; }

    /// <summary>When false, <see cref="Alpha"/> is 1: the entities are drawn at their last committed state. True by default.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// When true (the default), the world that created the clock advances it with the time of each of its updates; when
    /// false, the owner calls <see cref="Advance"/> itself.
    /// </summary>
    public bool AdvancesWithWorld { get; set; } = true;

    /// <summary>The interval measured between the two last committed steps, or <see cref="NominalStepSeconds"/> before them.</summary>
    public double IntervalSeconds => _intervalSeconds;

    /// <summary>The number of steps committed since the clock was created.</summary>
    public int CommitCount => _commitCount;

    /// <summary>
    /// How far the drawing is between the state before the last committed step (0) and the state of that step (1): the time
    /// since the step over the last measured interval, clamped to [0, 1]. Always 1 when <see cref="IsEnabled"/> is false.
    /// </summary>
    public float Alpha
    {
        get
        {
            if (!IsEnabled || _commitCount == 0)
            {
                return 1f;
            }

            double alpha = (TimeSeconds - _lastCommitSeconds) / _intervalSeconds;
            return alpha <= 0d ? 0f : alpha >= 1d ? 1f : (float)alpha;
        }
    }

    /// <summary>True while a render scope is open: the attached entities return their drawn state.</summary>
    public bool IsRenderScopeOpen => _renderScopeDepth > 0;

    /// <summary>True while a render scope is open on any clock of the process; false means none draws at a render time.</summary>
    internal static bool IsAnyRenderScopeOpen => Volatile.Read(ref _openRenderScopeCount) > 0;

    /// <summary>Changes each time a render scope is opened: the drawn states computed in a scope are reused until the next one.</summary>
    public int RenderScopeVersion => _renderScopeVersion;

    /// <summary>Advances the time of the clock. A zero or negative time changes nothing, so a paused world freezes <see cref="Alpha"/>.</summary>
    public void Advance(double elapsedSeconds)
    {
        if (elapsedSeconds > 0d)
        {
            TimeSeconds += elapsedSeconds;
        }
    }

    /// <summary>Validates a step of the logic at the current time of the clock.</summary>
    public void Commit()
    {
        Commit(0d);
    }

    /// <summary>
    /// Validates a step of the logic that happened <paramref name="lateSeconds"/> before the current time of the clock: a
    /// fixed-step system gives it (<c>CharacterMotionSystem.CurrentStepLateSeconds</c>), so that the interval stays exact when
    /// the screen rate is not a multiple of the step rate. A second step committed at the same time keeps the state before the
    /// first one as the state to draw from, and the interval of the first one. A step committed before the drawing reached the
    /// previous one (a shorter interval than the last) draws on from the state drawn at its instant, so a change of rate
    /// does not jump.
    /// </summary>
    /// <exception cref="InvalidOperationException">A render scope is open.</exception>
    public void Commit(double lateSeconds)
    {
        if (_renderScopeDepth > 0)
        {
            throw new InvalidOperationException("A step cannot be committed while the clock is drawn.");
        }

        double commitSeconds = TimeSeconds - (lateSeconds > 0d ? lateSeconds : 0d);
        bool sameInstant = _commitCount > 0 && commitSeconds <= _lastCommitSeconds;
        float fromAlpha = 1f;
        if (!sameInstant)
        {
            if (_commitCount > 0 && IsEnabled)
            {
                // Where the drawing is at the instant of the step: the step after a shorter interval starts from there.
                double alpha = (commitSeconds - _lastCommitSeconds) / _intervalSeconds;
                // Steps at a steady rate give 1 up to rounding: they keep the last step exactly.
                fromAlpha = alpha >= 1d - StepRoundingTolerance ? 1f : (float)alpha;
            }

            if (_commitCount > 0)
            {
                _intervalSeconds = commitSeconds - _lastCommitSeconds;
            }

            _lastCommitSeconds = commitSeconds;
        }

        _commitCount++;
        for (int index = 0; index < _targets.Count; index++)
        {
            _targets[index].CaptureStep(keepPrevious: sameInstant, fromAlpha);
        }
    }

    /// <summary>Opens a render scope: until <see cref="CloseRenderScope"/>, the attached entities return their drawn state.</summary>
    public void OpenRenderScope()
    {
        if (_renderScopeDepth == 0)
        {
            _renderScopeVersion++;
        }

        _renderScopeDepth++;
        Interlocked.Increment(ref _openRenderScopeCount);
        TransformWriteGuard.Enter();
    }

    /// <summary>Closes a scope opened by <see cref="OpenRenderScope"/>.</summary>
    /// <exception cref="InvalidOperationException">No scope is open.</exception>
    public void CloseRenderScope()
    {
        if (_renderScopeDepth == 0)
        {
            throw new InvalidOperationException("No render scope is open on this clock.");
        }

        _renderScopeDepth--;
        Interlocked.Decrement(ref _openRenderScopeCount);
        TransformWriteGuard.Exit();
    }

    /// <summary>The number of states attached to the clock.</summary>
    public int AttachedCount => _targets.Count;

    internal void Attach(IRenderInterpolated target)
    {
        if (!_targets.Contains(target))
        {
            _targets.Add(target);
        }
    }

    internal void Detach(IRenderInterpolated target)
    {
        _targets.Remove(target);
    }
}
