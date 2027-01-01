namespace CasaEngine.Framework.Animations;

public sealed class AnimationState
{
    public AnimationState(AnimationClip clip, bool loop, float speed = 1f)
    {
        Clip = clip ?? throw new ArgumentNullException(nameof(clip));
        _loop = loop;
        Speed = speed;
        IsPlaying = true;
    }

    public AnimationClip Clip { get; }

    private bool _loop;

    public float TimeSeconds { get; private set; }

    public float Speed { get; set; } = 1f;

    public bool Loop
    {
        get => _loop;
        set
        {
            LoopChanged |= _loop != value;
            _loop = value;
        }
    }

    /// <summary>Set when <see cref="Loop"/> changes during the playback, until the controller reads the next move.</summary>
    internal bool LoopChanged { get; set; }

    public bool IsPlaying { get; private set; }

    /// <summary>
    /// True once playback has reached the end of a non-looping clip: its duration when playing forward, time 0 when
    /// playing backward, or the first advance of a clip without duration. Set by an update that moved time, never by
    /// <see cref="Seek"/>, and kept until the state is replaced by a new one.
    /// </summary>
    internal bool EndReached { get; private set; }

    /// <summary>True once the controller has raised the finished signal of this state, which it raises only once.</summary>
    internal bool EndSignalled { get; set; }

    /// <summary>
    /// True until the state has moved or been moved by a <see cref="Seek"/>: the events at 0 s still wait for the clip to start
    /// playing (ADR-0617).
    /// </summary>
    internal bool StartEventsPending { get; set; } = true;

    public void Seek(float timeSeconds)
    {
        StartEventsPending = false;
        TimeSeconds = timeSeconds;
    }

    public void Pause()
    {
        IsPlaying = false;
    }

    public void Resume()
    {
        IsPlaying = true;
    }

    public void Stop()
    {
        TimeSeconds = 0f;
        IsPlaying = false;
        StartEventsPending = true;
    }

    public void Update(float elapsedSeconds)
    {
        if (!IsPlaying || elapsedSeconds == 0f)
        {
            return;
        }

        TimeSeconds += elapsedSeconds * Speed;
        MarkEndReached(elapsedSeconds * Speed);

        if (Loop || Clip.DurationSeconds <= 0f)
        {
            return;
        }

        if (TimeSeconds >= Clip.DurationSeconds)
        {
            TimeSeconds = Clip.DurationSeconds;
            IsPlaying = false;
        }
        else if (TimeSeconds <= 0f)
        {
            TimeSeconds = 0f;
            IsPlaying = false;
        }
    }

    /// <summary>
    /// Advances playback time by <paramref name="elapsedSeconds"/> regardless of the
    /// paused state, without flipping <see cref="IsPlaying"/>. Used for explicit
    /// single-step advancing while the controller is paused.
    /// </summary>
    public void AdvanceForced(float elapsedSeconds)
    {
        if (elapsedSeconds == 0f)
        {
            return;
        }

        TimeSeconds += elapsedSeconds * Speed;
        MarkEndReached(elapsedSeconds * Speed);

        if (Loop || Clip.DurationSeconds <= 0f)
        {
            return;
        }

        if (TimeSeconds >= Clip.DurationSeconds)
        {
            TimeSeconds = Clip.DurationSeconds;
        }
        else if (TimeSeconds <= 0f)
        {
            TimeSeconds = 0f;
        }
    }

    /// <summary>
    /// Sets the time a driver chose, forward only, as a step of playback rather than a seek (ADR-0304): a clip that is not
    /// looped is clamped to its duration and reaches its end there. The paused state is left as it is.
    /// </summary>
    internal void DriveTo(float timeSeconds)
    {
        float deltaSeconds = timeSeconds - TimeSeconds;
        TimeSeconds = timeSeconds;
        if (!Loop && Clip.DurationSeconds > 0f && TimeSeconds >= Clip.DurationSeconds)
        {
            TimeSeconds = Clip.DurationSeconds;
        }

        MarkEndReached(deltaSeconds > 0f ? deltaSeconds : float.Epsilon);
    }

    private void MarkEndReached(float deltaSeconds)
    {
        if (Loop || EndReached || deltaSeconds == 0f)
        {
            return;
        }

        var durationSeconds = Clip.DurationSeconds;
        if (durationSeconds <= 0f
            || (deltaSeconds > 0f ? TimeSeconds >= durationSeconds : TimeSeconds <= 0f))
        {
            EndReached = true;
        }
    }
}
