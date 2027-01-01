namespace CasaEngine.Framework.Assets.Animations;

public sealed class Animation2dCompositionSampler
{
    private readonly Animation2dCompositionData _composition;

    // The playback is at its start and its events at 0 s are still to dispatch: the next update does it.
    private bool _startEventsPending;

    // Elapsed time inside the period of a PingPong, in [0, 2 x duration]: the second half plays backward.
    private float _pingPongTime;

    public Animation2dCompositionRuntimeState RuntimeState { get; } = new();

    public event Action<AnimationEventAsset> AnimationEventTriggered;

    /// <summary>Time of the clip now shown, in [0, <see cref="DurationSeconds"/>]: it goes back down on the way back of a PingPong.</summary>
    public float CurrentTime { get; private set; }

    public bool IsFinished { get; private set; }

    /// <summary>Duration of the animation in seconds (the time of its last key).</summary>
    public float DurationSeconds => _composition.DurationSeconds;

    public AnimationType AnimationType => _composition.AnimationType;

    /// <summary>
    /// Number of loop turns completed by the last <see cref="Update"/> (0 for a Once animation). A turn of a PingPong is a
    /// whole period, forward and back. Read by the owner right after the update to raise one event per turn.
    /// </summary>
    public int LastUpdateLoopTurns { get; private set; }

    /// <summary>
    /// Index in <see cref="CollisionKeyframes"/> of the fixture set active at <see cref="CurrentTime"/>,
    /// or -1 before the first keyframe. Step semantics: the last keyframe whose time is at or before
    /// the current time.
    /// </summary>
    public int CurrentCollisionKeyframeIndex { get; private set; } = -1;

    public IReadOnlyList<Animation2dCollisionKeyframeData> CollisionKeyframes => _composition.CollisionKeyframes;

    public Animation2dCompositionSampler(Animation2dCompositionData composition)
    {
        _composition = composition ?? throw new ArgumentNullException(nameof(composition));
        Reset();
    }

    public void Reset()
    {
        CurrentTime = 0f;
        _pingPongTime = 0f;
        IsFinished = false;
        _startEventsPending = true;
        RuntimeState.Reset(_composition);
        ApplyTracks(0f);
    }

    /// <summary>Moves the time without dispatching any event, those at 0 s included, even when it goes back to 0.</summary>
    public void Seek(float timeSeconds)
    {
        _startEventsPending = false;
        float actualTimeSeconds = MathF.Max(0f, timeSeconds);
        if (_composition.AnimationType == AnimationType.PingPong)
        {
            _pingPongTime = WrapLoopTime(actualTimeSeconds, 2f * MathF.Max(0f, _composition.DurationSeconds));
            CurrentTime = PingPongClipTime(_pingPongTime);
        }
        else
        {
            CurrentTime = NormalizeTime(actualTimeSeconds);
        }

        IsFinished = _composition.AnimationType == AnimationType.Once
            && _composition.DurationSeconds > 0f
            && actualTimeSeconds >= _composition.DurationSeconds;
        ApplyTracks(CurrentTime);
    }

    /// <summary>
    /// Advances the time and dispatches the events it crosses, those at its new time included. The events at 0 s are dispatched
    /// by the first update after <see cref="Reset"/>, whatever its elapsed time, and each time a loop returns to its start.
    /// A PingPong dispatches its events on the way forth and on the way back, once at each of its two turn points.
    /// </summary>
    public bool Update(float elapsedTime)
    {
        LastUpdateLoopTurns = 0;
        // Cleared first: a handler may reset this very playback.
        var startEventsPending = _startEventsPending;
        _startEventsPending = false;
        if (_composition.AnimationType == AnimationType.Loop)
        {
            UpdateLooping(MathF.Max(0f, elapsedTime), startEventsPending);
            return false;
        }

        if (_composition.AnimationType == AnimationType.PingPong)
        {
            UpdatePingPong(MathF.Max(0f, elapsedTime), startEventsPending);
            return false;
        }

        if (_composition.DurationSeconds <= 0f)
        {
            IsFinished = true;
            if (startEventsPending)
            {
                DispatchStartEvents(AnimationEventTriggered);
            }

            ApplyTracks(0f);
            return IsFinished;
        }

        var previousTime = CurrentTime;
        CurrentTime += MathF.Max(0f, elapsedTime);
        if (CurrentTime >= _composition.DurationSeconds)
        {
            CurrentTime = _composition.DurationSeconds;
            IsFinished = true;
        }

        var handler = AnimationEventTriggered;
        if (startEventsPending)
        {
            DispatchStartEvents(handler);
        }

        DispatchEventRange(handler, previousTime, CurrentTime);
        ApplyTracks(CurrentTime);
        return IsFinished;
    }

    private void UpdateLooping(float elapsedTime, bool startEventsPending)
    {
        var handler = AnimationEventTriggered;
        if (startEventsPending)
        {
            DispatchStartEvents(handler);
        }

        float restartTimeSeconds = _composition.DurationSeconds;
        if (restartTimeSeconds <= 0f)
        {
            CurrentTime = 0f;
            IsFinished = false;
            ApplyTracks(0f);
            return;
        }

        float previousTime = CurrentTime;
        float remainingTime = elapsedTime;
        while (remainingTime > 0f)
        {
            float timeUntilRestart = restartTimeSeconds - previousTime;
            if (timeUntilRestart <= 0f)
            {
                //Already at (or past) the duration, e.g. after Seek(Duration): the time wraps right away.
                previousTime = 0f;
                LastUpdateLoopTurns++;
                DispatchStartEvents(handler);
                continue;
            }

            //The sum may land exactly on the duration in float32 even when remainingTime < timeUntilRestart:
            //only a time strictly inside the cycle stays in it.
            float currentTime = previousTime + remainingTime;
            if (currentTime < restartTimeSeconds)
            {
                DispatchEventRange(handler, previousTime, currentTime);
                previousTime = currentTime;
                remainingTime = 0f;
                break;
            }

            DispatchEventRange(handler, previousTime, restartTimeSeconds);
            remainingTime -= timeUntilRestart;
            previousTime = 0f;
            LastUpdateLoopTurns++;
            DispatchStartEvents(handler);
        }

        CurrentTime = previousTime;
        IsFinished = false;
        ApplyTracks(CurrentTime);
    }

    private void UpdatePingPong(float elapsedTime, bool startEventsPending)
    {
        var handler = AnimationEventTriggered;
        if (startEventsPending)
        {
            DispatchStartEvents(handler);
        }

        var duration = _composition.DurationSeconds;
        var period = 2f * duration;
        var time = duration > 0f ? _pingPongTime : 0f;
        var remainingTime = duration > 0f ? elapsedTime : 0f;

        // One pass per half period: the way forth excludes the time it leaves and includes the one it reaches, the way
        // back does the same downward, so each turn point is dispatched once.
        while (remainingTime > 0f)
        {
            if (time < duration)
            {
                var end = time + remainingTime;
                if (end < duration)
                {
                    DispatchEventRange(handler, time, end);
                    time = end;
                    break;
                }

                DispatchEventRange(handler, time, duration);
                remainingTime -= duration - time;
                time = duration;
            }
            else
            {
                var end = time + remainingTime;
                if (end < period)
                {
                    DispatchEventRangeBackward(handler, period - time, period - end);
                    time = end;
                    break;
                }

                DispatchEventRangeBackward(handler, period - time, 0f);
                remainingTime -= MathF.Max(0f, period - time);
                time = 0f;
                LastUpdateLoopTurns++;
            }
        }

        _pingPongTime = time;
        CurrentTime = PingPongClipTime(time);
        IsFinished = false;
        ApplyTracks(CurrentTime);
    }

    private float PingPongClipTime(float timeInPeriod)
    {
        var duration = _composition.DurationSeconds;
        if (duration <= 0f)
        {
            return 0f;
        }

        return timeInPeriod <= duration ? timeInPeriod : 2f * duration - timeInPeriod;
    }

    private void DispatchEventRangeBackward(Action<AnimationEventAsset>? handler, float startExclusive, float endInclusive)
    {
        if (handler == null)
        {
            return;
        }

        var events = _composition.Events;
        for (var index = events.Count - 1; index >= 0; index--)
        {
            var animationEvent = events[index];
            if (animationEvent.TimeSeconds < startExclusive && animationEvent.TimeSeconds >= endInclusive)
            {
                handler(animationEvent);
            }
        }
    }

    private void DispatchStartEvents(Action<AnimationEventAsset>? handler)
    {
        if (handler == null)
        {
            return;
        }

        var events = _composition.Events;
        for (var index = 0; index < events.Count; index++)
        {
            if (events[index].TimeSeconds == 0f)
            {
                handler(events[index]);
            }
        }
    }

    private void DispatchEventRange(Action<AnimationEventAsset>? handler, float startExclusive, float endInclusive)
    {
        if (handler == null || _composition.Events.Count == 0)
        {
            return;
        }

        var events = _composition.Events;
        for (var index = 0; index < events.Count; index++)
        {
            var animationEvent = events[index];
            if (animationEvent.TimeSeconds > startExclusive && animationEvent.TimeSeconds <= endInclusive)
            {
                handler(animationEvent);
            }
        }
    }

    private float NormalizeTime(float timeSeconds)
    {
        if (_composition.AnimationType == AnimationType.Loop)
        {
            return WrapLoopTime(timeSeconds, _composition.DurationSeconds);
        }

        if (_composition.DurationSeconds <= 0f)
        {
            return 0f;
        }

        return MathF.Min(timeSeconds, _composition.DurationSeconds);
    }

    private static float WrapLoopTime(float timeSeconds, float restartTimeSeconds)
    {
        if (restartTimeSeconds <= 0f || timeSeconds <= restartTimeSeconds)
        {
            return timeSeconds;
        }

        return timeSeconds % restartTimeSeconds;
    }

    private void ApplyTracks(float sampleTime)
    {
        CurrentCollisionKeyframeIndex = EvaluateCollisionKeyframeIndex(sampleTime);
        RuntimeState.ApplyDefaults(_composition);

        var tracks = _composition.Tracks;
        for (var index = 0; index < tracks.Count; index++)
        {
            var track = tracks[index];
            if (!RuntimeState.TryGetPart(track.TargetPartId, out var part))
            {
                continue;
            }

            ApplyTrack(track, part, sampleTime);
        }

        RuntimeState.UpdateDrawOrder();
    }

    private int EvaluateCollisionKeyframeIndex(float sampleTime)
    {
        var collisionKeyframes = _composition.CollisionKeyframes;
        int activeIndex = -1;

        for (var index = 0; index < collisionKeyframes.Count; index++)
        {
            if (collisionKeyframes[index].TimeSeconds > sampleTime)
            {
                break;
            }

            activeIndex = index;
        }

        return activeIndex;
    }

    private static void ApplyTrack(Animation2dTrackData track, Animation2dPartRuntimeState part, float sampleTime)
    {
        if (track.Interpolation != Animation2dInterpolationMode.Step)
        {
            throw new NotSupportedException($"Animation2d interpolation '{track.Interpolation}' is not supported.");
        }

        switch (track.Property)
        {
            case Animation2dTrackProperty.Sprite:
                if (TryEvaluateGuid(track.SpriteKeyframes, sampleTime, out var spriteId))
                {
                    part.SpriteId = spriteId;
                }
                break;
            case Animation2dTrackProperty.Position:
                if (TryEvaluateVector2(track.PositionKeyframes, sampleTime, out var position))
                {
                    part.Position = position;
                }
                break;
            case Animation2dTrackProperty.Visible:
                if (TryEvaluateBool(track.VisibleKeyframes, sampleTime, out var visible))
                {
                    part.Visible = visible;
                }
                break;
            case Animation2dTrackProperty.DrawOrder:
                if (TryEvaluateInt(track.DrawOrderKeyframes, sampleTime, out var drawOrder))
                {
                    part.DrawOrder = drawOrder;
                }
                break;
            case Animation2dTrackProperty.FlipX:
            case Animation2dTrackProperty.FlipY:
                if (TryEvaluateBool(track.FlipKeyframes, sampleTime, out var flip))
                {
                    if (track.Property == Animation2dTrackProperty.FlipX)
                    {
                        part.FlipX = flip;
                    }
                    else
                    {
                        part.FlipY = flip;
                    }
                }
                break;
            case Animation2dTrackProperty.Rotation:
                if (TryEvaluateFloat(track.RotationKeyframes, sampleTime, out var rotation))
                {
                    part.Rotation = rotation;
                }
                break;
            case Animation2dTrackProperty.Corners:
                if (TryEvaluateCorners(track.CornerKeyframes, sampleTime, out var corners))
                {
                    part.HasCorners = corners.Enabled;
                    part.CornerTopLeft = corners.TopLeft;
                    part.CornerTopRight = corners.TopRight;
                    part.CornerBottomLeft = corners.BottomLeft;
                    part.CornerBottomRight = corners.BottomRight;
                    part.CornerSourceOffset = corners.SourceOffset;
                }
                break;
            default:
                throw new NotSupportedException($"Animation2d track property '{track.Property}' is not supported.");
        }
    }

    private static bool TryEvaluateGuid(List<Animation2dGuidKeyframeData> keyframes, float sampleTime, out Guid value)
    {
        value = Guid.Empty;
        var hasValue = false;
        for (var index = 0; index < keyframes.Count; index++)
        {
            var keyframe = keyframes[index];
            if (keyframe.TimeSeconds > sampleTime)
            {
                break;
            }

            value = keyframe.Value;
            hasValue = true;
        }

        return hasValue;
    }

    private static bool TryEvaluateVector2(List<Animation2dVector2KeyframeData> keyframes, float sampleTime, out Microsoft.Xna.Framework.Vector2 value)
    {
        value = Microsoft.Xna.Framework.Vector2.Zero;
        var hasValue = false;
        for (var index = 0; index < keyframes.Count; index++)
        {
            var keyframe = keyframes[index];
            if (keyframe.TimeSeconds > sampleTime)
            {
                break;
            }

            value = keyframe.Value;
            hasValue = true;
        }

        return hasValue;
    }

    private static bool TryEvaluateBool(List<Animation2dBoolKeyframeData> keyframes, float sampleTime, out bool value)
    {
        value = false;
        var hasValue = false;
        for (var index = 0; index < keyframes.Count; index++)
        {
            var keyframe = keyframes[index];
            if (keyframe.TimeSeconds > sampleTime)
            {
                break;
            }

            value = keyframe.Value;
            hasValue = true;
        }

        return hasValue;
    }

    private static bool TryEvaluateFloat(List<Animation2dFloatKeyframeData> keyframes, float sampleTime, out float value)
    {
        value = 0f;
        var hasValue = false;
        for (var index = 0; index < keyframes.Count; index++)
        {
            var keyframe = keyframes[index];
            if (keyframe.TimeSeconds > sampleTime)
            {
                break;
            }

            value = keyframe.Value;
            hasValue = true;
        }

        return hasValue;
    }

    private static bool TryEvaluateCorners(List<Animation2dCornersKeyframeData> keyframes, float sampleTime, out Animation2dCornersKeyframeData value)
    {
        value = default;
        var hasValue = false;
        for (var index = 0; index < keyframes.Count; index++)
        {
            var keyframe = keyframes[index];
            if (keyframe.TimeSeconds > sampleTime)
            {
                break;
            }

            value = keyframe;
            hasValue = true;
        }

        return hasValue;
    }

    private static bool TryEvaluateInt(List<Animation2dIntKeyframeData> keyframes, float sampleTime, out int value)
    {
        value = 0;
        var hasValue = false;
        for (var index = 0; index < keyframes.Count; index++)
        {
            var keyframe = keyframes[index];
            if (keyframe.TimeSeconds > sampleTime)
            {
                break;
            }

            value = keyframe.Value;
            hasValue = true;
        }

        return hasValue;
    }
}
