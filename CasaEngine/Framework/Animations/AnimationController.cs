using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Animations;

public sealed class AnimationController
{
    private readonly AnimationClipSampler _sampler = new();
    private readonly SkeletonPoseLocal _sourcePose;
    private readonly SkeletonPoseLocal _targetPose;
    private readonly SkeletonPoseLocal _transitionPose;
    private readonly SkeletonPoseLocal _layerPose;
    private readonly SkeletonPoseLocal _referencePose;
    private readonly SkeletonPoseLocal _previousOutputPose;
    private readonly SkeletonPoseLocal _prePreviousOutputPose;
    private readonly JointInertializationState[] _inertializationStates;
    private readonly List<AnimationLayer> _layers = new();
    private BoneTransform _previousSampledRootTransform = BoneTransform.Identity;
    private bool _hasPreviousSampledRootTransform;
    private bool _rootMotionTrackingReset;
    private Quaternion _rootMotionStartRotation = Quaternion.Identity;

    // The sway the character has been given by the last step read from the clips; null when a playback starts or the move was
    // measured on the pose, and the next step then takes the sway of the pose it starts from (ADR-0618).
    private Quaternion? _appliedSway;
    private int _rootJointIndex;
    private readonly Dictionary<AnimationClip, bool> _swayingClips = new();
    // Per clip node of the playing graph, the root rotation the character takes as facing forward. Held here: a node can be shared.
    private readonly Dictionary<AnimationClipNode, Quaternion> _graphStartRotations = new();
    private float _lastFrameDeltaSeconds;
    private bool _isPaused;
    private Vector3 _preservedRootOffset;

    private AnimationState _currentState;
    private AnimationState _targetState;
    private float _crossFadeDurationSeconds;
    private float _crossFadeElapsedSeconds;
    private AnimationCrossFadeSettings _crossFadeSettings = AnimationCrossFadeSettings.Default;
    private IAnimationGraphNode _graphRoot;
    private bool _graphPlaying;
    private float _graphTimeSeconds;
    private AnimationClip _pendingFinishedClip;
    private AnimationClip _pendingPromotedFinishedClip;
    private AnimationClip _pendingLoopedClip;
    private int _pendingLoopCount;

    public AnimationController(SkeletonDefinition skeleton)
    {
        Skeleton = skeleton ?? throw new ArgumentNullException(nameof(skeleton));
        _rootJointIndex = skeleton.RootIndex;
        OutputPose = skeleton.CreateLocalBindPose();
        _sourcePose = skeleton.CreateLocalBindPose();
        _targetPose = skeleton.CreateLocalBindPose();
        _transitionPose = skeleton.CreateLocalBindPose();
        _layerPose = skeleton.CreateLocalBindPose();
        _referencePose = skeleton.CreateLocalBindPose();
        _previousOutputPose = skeleton.CreateLocalBindPose();
        _prePreviousOutputPose = skeleton.CreateLocalBindPose();
        _inertializationStates = new JointInertializationState[skeleton.Count];
    }

    /// <summary>
    /// Per-joint decay state captured at the start of an <see cref="AnimationTransitionMode.Inertialize"/>
    /// transition: the translation offset/velocity are tracked per axis, the rotation offset/velocity as a
    /// single scalar (signed angle) around a fixed axis captured at transition start. All six quintic
    /// coefficients are precomputed once so evaluating the curve every frame is a handful of multiplies.
    /// </summary>
    private struct JointInertializationState
    {
        public Vector3 TranslationX0;
        public Vector3 TranslationV0;
        public Vector3 TranslationDuration;
        public Vector3 TranslationCoeffA;
        public Vector3 TranslationCoeffB;
        public Vector3 TranslationCoeffC;

        public Vector3 RotationAxis;
        public float RotationX0;
        public float RotationV0;
        public float RotationDuration;
        public float RotationCoeffA;
        public float RotationCoeffB;
        public float RotationCoeffC;
    }

    public SkeletonDefinition Skeleton { get; }

    public SkeletonPoseLocal OutputPose { get; }

    public int RootJointIndex
    {
        get => _rootJointIndex;
        set
        {
            _rootJointIndex = value;
            _swayingClips.Clear();
            RestartSway();
        }
    }

    public RootMotionMode RootMotionMode { get; set; } = RootMotionMode.Observe;

    public RootMotionDelta CurrentRootMotionDelta { get; private set; } = RootMotionDelta.Identity;

    public AnimationState CurrentState => _currentState;

    public AnimationState TargetState => _targetState;

    public IAnimationGraphNode GraphRoot => _graphRoot;

    public float CurrentTimeSeconds => _currentState?.TimeSeconds ?? _graphTimeSeconds;

    public bool HasAnimationGraph => _graphRoot != null;

    public bool IsPlaying => _graphRoot != null
        ? _graphPlaying
        : _currentState?.IsPlaying == true || _targetState != null;

    public bool IsCrossFading => _targetState != null;

    public float CrossFadeBlendWeight
    {
        get
        {
            if (_targetState == null)
            {
                return 1f;
            }

            var linearBlendWeight = _crossFadeDurationSeconds <= 0f
                ? 1f
                : Math.Clamp(_crossFadeElapsedSeconds / _crossFadeDurationSeconds, 0f, 1f);
            return AnimationTransitionEasing.Evaluate(_crossFadeSettings.EasingMode, linearBlendWeight);
        }
    }

    public IReadOnlyList<AnimationLayer> Layers => _layers;

    /// <summary>
    /// Reads or writes the playback speed of the current (and, mid-transition, the target)
    /// animation state. Returns 1 when no state-based animation is playing (e.g. graph
    /// playback). Setting it while a transition is in progress applies to both states.
    /// </summary>
    public float PlaybackSpeed
    {
        get => _currentState?.Speed ?? 1f;
        set
        {
            if (_currentState != null)
            {
                _currentState.Speed = value;
            }

            if (_targetState != null)
            {
                _targetState.Speed = value;
            }
        }
    }

    public event Action<AnimationEventKeyframe> AnimationEventTriggered;

    /// <summary>
    /// Raised once when the current non-looping state reaches the end of its clip: the duration when playing
    /// forward, time 0 when playing backward, the first update of a clip without duration. It follows time, not
    /// <see cref="AnimationState.IsPlaying"/>, so a clip without events and <see cref="Advance"/> signal it too. A zero
    /// speed raises nothing, and a state that has signalled does not signal again (even after <see cref="Seek"/> and
    /// <see cref="Resume"/>): only a new <see cref="Play"/> or <see cref="CrossFade"/> arms it again. A cross-fade
    /// target that ends before it is promoted signals at its promotion. Layers and graphs never signal. Raised last
    /// in <see cref="Update"/> and <see cref="Advance"/>, when the state is stable, so a handler can start another
    /// animation.
    /// </summary>
    public event Action<AnimationClip> AnimationFinished;

    /// <summary>
    /// Raised once per turn of the current looping state, counted by <see cref="AnimationClip.LoopPeriodSeconds"/> in
    /// both directions: several times when one step covers several turns. Same rules as <see cref="AnimationFinished"/>
    /// for the current state, the cross-fade target and the moment it is raised.
    /// </summary>
    public event Action<AnimationClip> AnimationLooped;

    public void Play(AnimationClip clip, bool loop = true, float speed = 1f)
    {
        ValidateClip(clip);
        ClearGraphPlayback();
        _isPaused = false;

        _currentState = new AnimationState(clip, loop, speed);
        _targetState = null;
        _crossFadeDurationSeconds = 0f;
        _crossFadeElapsedSeconds = 0f;
        _crossFadeSettings = AnimationCrossFadeSettings.Default;
        _sampler.Sample(clip, 0f, OutputPose, loop);
        StartRootMotionTrackingFromOutputPose();
        if (RootMotionMode == RootMotionMode.Apply)
        {
            RemoveRootMotionFromOutputPose();
        }

        CurrentRootMotionDelta = RootMotionDelta.Identity;
        CaptureOutputPoseHistory(0f);
    }

    public void PlayGraph(IAnimationGraphNode graphRoot)
    {
        ValidateGraph(graphRoot);

        _isPaused = false;
        _graphRoot = graphRoot;
        _graphPlaying = true;
        _graphTimeSeconds = 0f;
        _currentState = null;
        _targetState = null;
        _crossFadeDurationSeconds = 0f;
        _crossFadeElapsedSeconds = 0f;
        _crossFadeSettings = AnimationCrossFadeSettings.Default;
        graphRoot.Evaluate(OutputPose);
        _graphStartRotations.Clear();
        (graphRoot as IAnimationGraphRootMotionNode)?.BeginRootMotionStep(this);
        StartRootMotionTrackingFromOutputPose();
        if (RootMotionMode == RootMotionMode.Apply)
        {
            RemoveRootMotionFromOutputPose();
        }

        CurrentRootMotionDelta = RootMotionDelta.Identity;
        CaptureOutputPoseHistory(0f);
    }

    public void CrossFade(AnimationClip clip, float durationSeconds, bool loop = true, float speed = 1f)
    {
        CrossFade(clip, durationSeconds, AnimationCrossFadeSettings.Default, loop, speed);
    }

    public void CrossFade(AnimationClip clip, float durationSeconds, AnimationCrossFadeSettings settings, bool loop = true, float speed = 1f)
    {
        ValidateClip(clip);
        settings ??= AnimationCrossFadeSettings.Default;
        settings.Validate();

        if (_currentState == null || durationSeconds <= 0f)
        {
            Play(clip, loop, speed);
            return;
        }

        _isPaused = false;
        _preservedRootOffset = Vector3.Zero;
        _targetState = new AnimationState(clip, loop, speed);
        _crossFadeDurationSeconds = durationSeconds;
        _crossFadeElapsedSeconds = 0f;
        _crossFadeSettings = settings;

        if (settings.TransitionMode == AnimationTransitionMode.Inertialize)
        {
            BeginInertializedTransition(clip, durationSeconds, settings, loop);
        }
    }

    public void Stop()
    {
        ClearGraphPlayback();
        _isPaused = false;
        _currentState = null;
        _targetState = null;
        _crossFadeDurationSeconds = 0f;
        _crossFadeElapsedSeconds = 0f;
        _crossFadeSettings = AnimationCrossFadeSettings.Default;
        for (var layerIndex = 0; layerIndex < _layers.Count; layerIndex++)
        {
            _layers[layerIndex].Clear();
        }
        OutputPose.ResetToBindPose();
        StartRootMotionTrackingFromOutputPose();
        CurrentRootMotionDelta = RootMotionDelta.Identity;
        CaptureOutputPoseHistory(0f);
    }

    public RootMotionDelta ConsumeRootMotionDelta()
    {
        var rootMotionDelta = CurrentRootMotionDelta;
        CurrentRootMotionDelta = RootMotionDelta.Identity;
        return rootMotionDelta;
    }

    /// <summary>
    /// Pauses the states, the graph, the layers and the running cross-fade, until <see cref="Resume"/>. A new
    /// <see cref="Play"/>, <see cref="CrossFade(AnimationClip, float, bool, float)"/> or <see cref="PlayGraph"/> lets its own
    /// clip or graph and the transition clock run, but leaves the layers paused, and the source clip of a cross-fade too.
    /// <see cref="Stop"/> clears everything.
    /// </summary>
    public void Pause()
    {
        _isPaused = true;
        _graphPlaying = false;
        _currentState?.Pause();
        _targetState?.Pause();
        for (var layerIndex = 0; layerIndex < _layers.Count; layerIndex++)
        {
            _layers[layerIndex].Pause();
        }
    }

    public void Resume()
    {
        _isPaused = false;
        if (_graphRoot != null)
        {
            _graphPlaying = true;
        }

        _currentState?.Resume();
        _targetState?.Resume();
        for (var layerIndex = 0; layerIndex < _layers.Count; layerIndex++)
        {
            _layers[layerIndex].Resume();
        }
    }

    /// <summary>
    /// Plays the current state up to <paramref name="timeSeconds"/>, chosen by a driver, as one step of
    /// <paramref name="elapsedSeconds"/> (ADR-0304 P5, P6): unlike <see cref="Seek"/>, the clip's event keyframes crossed since
    /// the previous time are dispatched, and the looped and finished signals are raised, as normal playback does. The
    /// paused state is not read. Does nothing with an animation graph, without a current state or during a cross-fade.
    /// </summary>
    internal void DriveCurrentState(float timeSeconds, float elapsedSeconds)
    {
        if (_graphRoot != null || _currentState == null || _targetState != null)
        {
            return;
        }

        var state = _currentState;
        var previousTimeSeconds = state.TimeSeconds;
        _rootMotionTrackingReset = false;
        state.DriveTo(timeSeconds);
        var drivenTimeSeconds = state.TimeSeconds;
        _sampler.Sample(state.Clip, state.TimeSeconds, OutputPose, state.Loop);
        ApplyLayers();
        var clipDelta = ReadStateRootMotion(state, previousTimeSeconds, drivenTimeSeconds);
        DispatchAnimationEvents(state, previousTimeSeconds, state.TimeSeconds);

        // An event handler may have stopped or replaced the state: it owes no signal then.
        if (ReferenceEquals(_currentState, state))
        {
            CollectCurrentStateSignals(state, previousTimeSeconds);
        }

        UpdateRootMotionDelta(clipDelta);
        CaptureOutputPoseHistory(elapsedSeconds);
        RaisePendingSignals();
    }

    public void Seek(float timeSeconds)
    {
        if (_currentState == null)
        {
            return;
        }

        _currentState.Seek(timeSeconds);
        _sampler.Sample(_currentState.Clip, _currentState.TimeSeconds, OutputPose, _currentState.Loop);
        ResetRootMotionTrackingFromOutputPose();
        if (RootMotionMode == RootMotionMode.Apply)
        {
            RemoveRootMotionFromOutputPose();
        }

        CurrentRootMotionDelta = RootMotionDelta.Identity;
        CaptureOutputPoseHistory(0f);
    }

    public void SetLayerAnimation(
        int layerIndex,
        AnimationClip clip,
        BoneMask mask = null,
        float weight = 1f,
        AnimationLayerBlendMode blendMode = AnimationLayerBlendMode.Override,
        bool loop = true,
        float speed = 1f)
    {
        ValidateClip(clip);
        var layer = GetOrCreateLayer(layerIndex);
        layer.Configure(clip, mask, weight, blendMode, loop, speed);
    }

    public void ClearLayer(int layerIndex)
    {
        if (layerIndex < 0 || layerIndex >= _layers.Count)
        {
            return;
        }

        _layers[layerIndex].Clear();
    }

    public void SetLayerWeight(int layerIndex, float weight)
    {
        GetOrCreateLayer(layerIndex).SetWeight(weight);
    }

    public void Update(float elapsedSeconds)
    {
        if (_graphRoot != null)
        {
            _rootMotionTrackingReset = false;
            (_graphRoot as IAnimationGraphRootMotionNode)?.BeginRootMotionStep(this);
            if (_graphPlaying && _graphRoot is IAnimationGraphRuntimeNode runtimeNode)
            {
                runtimeNode.Advance(elapsedSeconds);
                _graphTimeSeconds += elapsedSeconds;
            }

            AdvanceLayers(elapsedSeconds, forced: false);
            _graphRoot.Evaluate(OutputPose);
            ApplyLayers();
            UpdateRootMotionDelta(ReadGraphRootMotion());
            CaptureOutputPoseHistory(elapsedSeconds);
            DispatchLayerEvents();
            return;
        }

        if (_currentState == null)
        {
            OutputPose.ResetToBindPose();
            StartRootMotionTrackingFromOutputPose();
            CurrentRootMotionDelta = RootMotionDelta.Identity;
            CaptureOutputPoseHistory(elapsedSeconds);
            return;
        }

        AdvanceLayers(elapsedSeconds, forced: false);
        EvaluateStateTransition(elapsedSeconds, forced: false);
        CaptureOutputPoseHistory(elapsedSeconds);
        DispatchLayerEvents();
        RaisePendingSignals();
    }

    /// <summary>
    /// Advances playback by <paramref name="elapsedSeconds"/> regardless of the paused
    /// state, then re-evaluates the output pose. Mirrors <see cref="Update"/> but bypasses
    /// the paused gate, enabling explicit single-step advancing.
    /// </summary>
    public void Advance(float elapsedSeconds)
    {
        if (elapsedSeconds == 0f)
        {
            return;
        }

        if (_graphRoot != null)
        {
            _rootMotionTrackingReset = false;
            (_graphRoot as IAnimationGraphRootMotionNode)?.BeginRootMotionStep(this);
            if (_graphRoot is IAnimationGraphRuntimeNode runtimeNode)
            {
                runtimeNode.Advance(elapsedSeconds);
                _graphTimeSeconds += elapsedSeconds;
            }

            AdvanceLayers(elapsedSeconds, forced: true);
            _graphRoot.Evaluate(OutputPose);
            ApplyLayers();
            UpdateRootMotionDelta(ReadGraphRootMotion());
            CaptureOutputPoseHistory(elapsedSeconds);
            DispatchLayerEvents();
            return;
        }

        if (_currentState == null)
        {
            return;
        }

        AdvanceLayers(elapsedSeconds, forced: true);
        EvaluateStateTransition(elapsedSeconds, forced: true);
        CaptureOutputPoseHistory(elapsedSeconds);
        DispatchLayerEvents();
        RaisePendingSignals();
    }

    /// <summary>
    /// Advances the current (and, mid-transition, target) state by <paramref name="elapsedSeconds"/>
    /// and re-evaluates <see cref="OutputPose"/>. Shared by <see cref="Update"/> and
    /// <see cref="Advance"/>, which only differ in whether playback respects the paused state
    /// (<paramref name="forced"/> = false) or always advances (<paramref name="forced"/> = true).
    /// </summary>
    private void EvaluateStateTransition(float elapsedSeconds, bool forced)
    {
        var currentState = _currentState;
        var previousCurrentTime = currentState.TimeSeconds;
        _rootMotionTrackingReset = false;
        if (forced)
        {
            currentState.AdvanceForced(elapsedSeconds);
        }
        else
        {
            currentState.Update(elapsedSeconds);
        }

        if (_targetState == null)
        {
            var steppedTimeSeconds = currentState.TimeSeconds;
            _sampler.Sample(currentState.Clip, steppedTimeSeconds, OutputPose, currentState.Loop);
            ApplyLayers();
            var stateDelta = ReadStateRootMotion(currentState, previousCurrentTime, steppedTimeSeconds);
            DispatchAnimationEvents(currentState, previousCurrentTime, steppedTimeSeconds);

            // An event handler may have stopped or replaced the state: it owes no signal then.
            if (ReferenceEquals(_currentState, currentState))
            {
                CollectCurrentStateSignals(currentState, previousCurrentTime);
            }

            UpdateRootMotionDelta(stateDelta);
            return;
        }

        var targetState = _targetState;
        var previousTargetTime = targetState.TimeSeconds;

        if (forced)
        {
            targetState.AdvanceForced(elapsedSeconds);
        }
        else
        {
            targetState.Update(elapsedSeconds);
        }

        // The target raises no event during the fade, so the start it leaves is not owed afterwards.
        if (targetState.TimeSeconds != previousTargetTime)
        {
            targetState.StartEventsPending = false;
        }

        var fadeFrozen = _isPaused && !forced;
        if (!fadeFrozen)
        {
            _crossFadeElapsedSeconds += elapsedSeconds;
        }

        var linearBlendWeight = _crossFadeDurationSeconds <= 0f
            ? 1f
            : Math.Clamp(_crossFadeElapsedSeconds / _crossFadeDurationSeconds, 0f, 1f);

        bool transitionComplete;
        if (_crossFadeSettings.TransitionMode == AnimationTransitionMode.Inertialize)
        {
            EvaluateInertializedTransition();
            transitionComplete = linearBlendWeight >= 1f;
        }
        else
        {
            _sampler.Sample(_currentState.Clip, _currentState.TimeSeconds, _sourcePose, _currentState.Loop);
            _sampler.Sample(_targetState.Clip, _targetState.TimeSeconds, _targetPose, _targetState.Loop);

            PreserveRootTranslationVelocity(previousCurrentTime, elapsedSeconds, fadeFrozen);
            var blendWeight = AnimationTransitionEasing.Evaluate(_crossFadeSettings.EasingMode, linearBlendWeight);

            AnimationPoseBlender.Blend(_sourcePose, _targetPose, blendWeight, OutputPose);
            transitionComplete = blendWeight >= 1f;
        }

        ApplyLayers();

        // Each state gives its own move and the fade mixes them: the gap between the two clips is not a move. Read before the
        // events, so a handler that starts another fade does not change the move of this step.
        RootMotionStep? fadeDelta = LayersLeaveTheRootAlone()
            ? BlendRootMotion(
                ComputeStateRootMotion(currentState, previousCurrentTime, currentState.TimeSeconds),
                ComputeStateRootMotion(targetState, previousTargetTime, targetState.TimeSeconds),
                CrossFadeBlendWeight)
            : null;
        DispatchAnimationEvents(currentState, previousCurrentTime, currentState.TimeSeconds);

        // An event handler may have stopped or replaced the current state, or replaced the target: the replaced
        // current state owes no signal, and a stale target is not promoted over what the handler installed.
        var currentStateKept = ReferenceEquals(_currentState, currentState);
        if (currentStateKept)
        {
            CollectCurrentStateSignals(currentState, previousCurrentTime);
        }

        UpdateRootMotionDelta(fadeDelta);

        if (transitionComplete && currentStateKept && ReferenceEquals(_targetState, targetState))
        {
            if (targetState.EndReached && !targetState.EndSignalled)
            {
                targetState.EndSignalled = true;
                _pendingPromotedFinishedClip = targetState.Clip;
            }

            // Read from the clips, the character faces as the clip faded in tells: a later move measured on the pose does too.
            if (fadeDelta.HasValue)
            {
                _rootMotionStartRotation = ClipStartRotation(targetState.Clip);
            }

            _currentState = targetState;
            _targetState = null;
            _crossFadeDurationSeconds = 0f;
            _crossFadeElapsedSeconds = 0f;
            _crossFadeSettings = AnimationCrossFadeSettings.Default;
        }
    }

    /// <summary>Records the signals the current state owes after this step; <see cref="RaisePendingSignals"/> raises them.</summary>
    private void CollectCurrentStateSignals(AnimationState state, float previousTimeSeconds)
    {
        if (state.EndReached && !state.EndSignalled)
        {
            state.EndSignalled = true;
            _pendingFinishedClip = state.Clip;
        }

        var periodSeconds = state.Clip.LoopPeriodSeconds;
        if (state.Loop && periodSeconds > 0f)
        {
            var previousLoopIndex = (int)MathF.Floor(previousTimeSeconds / periodSeconds);
            var currentLoopIndex = (int)MathF.Floor(state.TimeSeconds / periodSeconds);
            var loopCount = Math.Abs(currentLoopIndex - previousLoopIndex);
            if (loopCount > 0)
            {
                _pendingLoopedClip = state.Clip;
                _pendingLoopCount = loopCount;
            }
        }
    }

    private void RaisePendingSignals()
    {
        var loopedClip = _pendingLoopedClip;
        var loopCount = _pendingLoopCount;
        var finishedClip = _pendingFinishedClip;
        var promotedFinishedClip = _pendingPromotedFinishedClip;
        if (loopCount == 0 && finishedClip == null && promotedFinishedClip == null)
        {
            return;
        }

        _pendingLoopedClip = null;
        _pendingLoopCount = 0;
        _pendingFinishedClip = null;
        _pendingPromotedFinishedClip = null;

        for (var loopIndex = 0; loopIndex < loopCount; loopIndex++)
        {
            AnimationLooped?.Invoke(loopedClip);
        }

        if (finishedClip != null)
        {
            AnimationFinished?.Invoke(finishedClip);
        }

        if (promotedFinishedClip != null)
        {
            AnimationFinished?.Invoke(promotedFinishedClip);
        }
    }

    private void ValidateClip(AnimationClip clip)
    {
        if (!ReferenceEquals(clip.Skeleton, Skeleton))
        {
            throw new ArgumentException("The animation clip targets a different skeleton.", nameof(clip));
        }
    }

    private void ValidateGraph(IAnimationGraphNode graphRoot)
    {
        ArgumentNullException.ThrowIfNull(graphRoot);

        if (!ReferenceEquals(graphRoot.Skeleton, Skeleton))
        {
            throw new ArgumentException("The animation graph targets a different skeleton.", nameof(graphRoot));
        }
    }

    private void ClearGraphPlayback()
    {
        _graphRoot = null;
        _graphPlaying = false;
        _graphTimeSeconds = 0f;
        _graphStartRotations.Clear();
    }

    private BoneTransform GetCurrentRootTransform()
    {
        return GetRootTransform(OutputPose);
    }

    private BoneTransform GetRootTransform(SkeletonPoseLocal pose)
    {
        if (pose.Count == 0 || RootJointIndex < 0 || RootJointIndex >= pose.Count)
        {
            return BoneTransform.Identity;
        }

        return pose.GetTransform(RootJointIndex);
    }

    /// <summary>A playback starts: from here the frame of the character is the frame of the model.</summary>
    private void StartRootMotionTrackingFromOutputPose()
    {
        ResetRootMotionTrackingFromOutputPose();
        _rootMotionStartRotation = RotationOrIdentity(_previousSampledRootTransform.Rotation);
    }

    /// <summary>The root jumps without moving the character (<see cref="Seek"/>), which keeps facing the same way.</summary>
    private void ResetRootMotionTrackingFromOutputPose()
    {
        _previousSampledRootTransform = GetCurrentRootTransform();
        _hasPreviousSampledRootTransform = true;
        _rootMotionTrackingReset = true;
        _appliedSway = null;
    }

    /// <summary>The move of a state from its clip, or null when the output pose has to tell it.</summary>
    private RootMotionStep? ReadStateRootMotion(AnimationState state, float previousTimeSeconds, float currentTimeSeconds)
    {
        return LayersLeaveTheRootAlone()
            ? ComputeStateRootMotion(state, previousTimeSeconds, currentTimeSeconds)
            : null;
    }

    /// <summary>False when a layer writes the root joint, or when there is no root joint to read.</summary>
    private bool LayersLeaveTheRootAlone()
    {
        if (RootJointIndex < 0 || RootJointIndex >= Skeleton.Count)
        {
            return false;
        }

        for (var layerIndex = 0; layerIndex < _layers.Count; layerIndex++)
        {
            var layer = _layers[layerIndex];
            if (layer.Enabled && layer.State != null && layer.Weight > 0f && layer.Mask.GetWeight(RootJointIndex) > 0f
                // Added to the pose, a clip without a track for the root changes nothing there. Replacing it, it does.
                && (layer.BlendMode != AnimationLayerBlendMode.Additive || layer.State.Clip.TryGetJointTrack(RootJointIndex, out _)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The move of the graph from its clips, or null when the output pose has to tell it.</summary>
    private RootMotionStep? ReadGraphRootMotion()
    {
        return LayersLeaveTheRootAlone()
            && _graphRoot is IAnimationGraphRootMotionNode node
            && node.TryGetRootMotion(this, out var step)
            ? step
            : null;
    }

    /// <summary>A state plays its clip from time 0: the root rotation there is facing forward.</summary>
    private RootMotionStep ComputeStateRootMotion(AnimationState state, float previousTimeSeconds, float currentTimeSeconds)
    {
        if (state.LoopChanged)
        {
            state.LoopChanged = false;
            RestartSway();
        }

        return ComputeClipRootMotionStep(state.Clip, state.Loop, previousTimeSeconds, currentTimeSeconds, ClipStartRotation(state.Clip));
    }

    /// <summary>
    /// Holds, for a clip node of the playing graph seen for the first time (at <see cref="PlayGraph"/> or when it joins the graph),
    /// the root rotation at its time: the character faces forward from there (ADR-0495).
    /// </summary>
    internal void HoldGraphClipFacing(AnimationClipNode node)
    {
        if (RootJointIndex >= 0 && RootJointIndex < Skeleton.Count && !_graphStartRotations.ContainsKey(node))
        {
            _graphStartRotations.Add(node, RotationOrIdentity(SampleRoot(node.Clip, node.TimeSeconds).Rotation));
        }
    }

    internal Quaternion GetGraphClipFacing(AnimationClipNode node)
    {
        return _graphStartRotations.TryGetValue(node, out var rotation) ? rotation : ClipStartRotation(node.Clip);
    }

    /// <summary>
    /// The next step takes the sway of the pose it starts from, without turning the character: a clip that stops or starts looping
    /// stops or starts having a sway while its pose does not jump.
    /// </summary>
    internal void RestartSway() => _appliedSway = null;

    /// <summary>The move of a clip, with the sway of a looping clip set apart so that it can be blended like the pose (ADR-0618).</summary>
    internal RootMotionStep ComputeClipRootMotionStep(
        AnimationClip clip,
        bool loop,
        float previousTimeSeconds,
        float currentTimeSeconds,
        Quaternion startRotation)
    {
        var delta = ComputeClipRootMotion(clip, loop, previousTimeSeconds, currentTimeSeconds, startRotation);
        var translation = delta.Translation - RootPivotOffset(delta.Rotation);
        var periodSeconds = clip.LoopPeriodSeconds;
        if (!loop || periodSeconds <= 0f || !IsSwaying(clip))
        {
            return new RootMotionStep(delta with { Translation = translation }, Quaternion.Identity, Quaternion.Identity);
        }

        var swayBefore = Sway(clip, previousTimeSeconds, periodSeconds, startRotation);
        var sway = Sway(clip, currentTimeSeconds, periodSeconds, startRotation);
        var move = new RootMotionDelta(
            Vector3.Transform(translation, swayBefore),
            Quaternion.Normalize(swayBefore * delta.Rotation * Quaternion.Inverse(sway)))
        {
            ModelTranslation = delta.ModelTranslation,
        };
        return new RootMotionStep(move, swayBefore, sway);
    }

    /// <summary>How the root of a looping clip is turned from the facing it is held at, as a rotation of the character.</summary>
    private Quaternion Sway(AnimationClip clip, float timeSeconds, float periodSeconds, Quaternion startRotation)
    {
        var timeInTurn = timeSeconds - MathF.Floor(timeSeconds / periodSeconds) * periodSeconds;
        var bindRotation = RotationOrIdentity(Skeleton.GetBindLocalTransform(RootJointIndex).Rotation);
        var rotation = Quaternion.Inverse(startRotation) * RotationOrIdentity(SampleRoot(clip, timeInTurn).Rotation);
        return Quaternion.Normalize(bindRotation * rotation * Quaternion.Inverse(bindRotation));
    }

    /// <summary>
    /// True when the root of the looping clip comes back to the rotation it starts with, within 1 degree, and never leaves it by 90
    /// degrees or more: it sways. A clip that really turns is not one of them. Decided once for each clip.
    /// </summary>
    private bool IsSwaying(AnimationClip clip)
    {
        if (_swayingClips.TryGetValue(clip, out var swaying))
        {
            return swaying;
        }

        swaying = false;
        if (clip.TryGetJointTrack(RootJointIndex, out var track) && track?.RotationTrack is { KeyframeCount: > 0 } rotations)
        {
            var start = RotationOrIdentity(SampleRoot(clip, 0f).Rotation);
            swaying = AngleBetween(start, RotationOrIdentity(SampleRoot(clip, clip.DurationSeconds).Rotation)) <= MathHelper.ToRadians(1f);
            var previousTimeSeconds = 0f;
            for (var index = 0; swaying && index < rotations.KeyframeCount; index++)
            {
                // The keys and the middle of each interval: a spline can go further between two keys.
                var timeSeconds = rotations.GetKeyframe(index).TimeSeconds;
                swaying = AngleBetween(start, RotationOrIdentity(SampleRoot(clip, timeSeconds).Rotation)) < MathHelper.PiOver2
                    && AngleBetween(start, RotationOrIdentity(SampleRoot(clip, (previousTimeSeconds + timeSeconds) * 0.5f).Rotation))
                    < MathHelper.PiOver2;
                previousTimeSeconds = timeSeconds;
            }
        }

        _swayingClips.Add(clip, swaying);
        return swaying;
    }

    private static float AngleBetween(Quaternion first, Quaternion second)
    {
        var dot = Math.Abs(Quaternion.Dot(Quaternion.Normalize(first), Quaternion.Normalize(second)));
        return 2f * MathF.Acos(Math.Min(dot, 1f));
    }

    /// <summary>The move the component makes to turn about the root joint instead of about its own origin.</summary>
    private Vector3 RootPivotOffset(Quaternion rotation)
    {
        var bind = RootJointIndex >= 0 && RootJointIndex < Skeleton.Count
            ? Skeleton.GetBindLocalTransform(RootJointIndex).Translation
            : Vector3.Zero;
        return bind != Vector3.Zero && rotation != Quaternion.Identity ? bind - Vector3.Transform(bind, rotation) : Vector3.Zero;
    }

    internal static RootMotionStep BlendRootMotion(in RootMotionStep source, in RootMotionStep target, float weight)
    {
        return new RootMotionStep(
            BlendRootMotion(source.Move, target.Move, weight),
            Quaternion.Slerp(source.SwayBefore, target.SwayBefore, weight),
            Quaternion.Slerp(source.Sway, target.Sway, weight));
    }

    /// <summary>The move given to the game: the sway the character had is replaced by the sway of the blend.</summary>
    private RootMotionDelta ApplySway(in RootMotionStep step)
    {
        var inverseApplied = Quaternion.Inverse(_appliedSway ?? step.SwayBefore);
        var rotation = Quaternion.Normalize(inverseApplied * step.Move.Rotation * step.Sway);
        var translation = Vector3.Transform(step.Move.Translation, inverseApplied) + RootPivotOffset(rotation);
        _appliedSway = step.Sway;
        return new RootMotionDelta(translation, rotation) { ModelTranslation = step.Move.ModelTranslation };
    }

    /// <summary>
    /// The move of the character while a clip goes from one time to another (ADR-0579). Looped, a step that leaves a turn is the move to
    /// the end of the clip, the whole turns, then the move from the start of the clip, so it never goes back to where the clip began.
    /// </summary>
    private RootMotionDelta ComputeClipRootMotion(
        AnimationClip clip,
        bool loop,
        float previousTimeSeconds,
        float currentTimeSeconds,
        Quaternion startRotation)
    {
        var periodSeconds = clip.LoopPeriodSeconds;
        if (!loop || periodSeconds <= 0f)
        {
            return ComputeRootMotionDelta(SampleRoot(clip, previousTimeSeconds), SampleRoot(clip, currentTimeSeconds), startRotation);
        }

        var previousTurn = (int)MathF.Floor(previousTimeSeconds / periodSeconds);
        var currentTurn = (int)MathF.Floor(currentTimeSeconds / periodSeconds);
        var previousRoot = SampleRoot(clip, previousTimeSeconds - previousTurn * periodSeconds);
        var currentRoot = SampleRoot(clip, currentTimeSeconds - currentTurn * periodSeconds);
        if (previousTurn == currentTurn)
        {
            return ComputeRootMotionDelta(previousRoot, currentRoot, startRotation);
        }

        var start = SampleRoot(clip, 0f);
        var end = SampleRoot(clip, clip.DurationSeconds);
        var forward = currentTurn > previousTurn;
        var leaving = forward ? end : start;
        var entering = forward ? start : end;

        var delta = ComputeRootMotionDelta(previousRoot, leaving, startRotation);
        var wholeTurn = ComputeRootMotionDelta(entering, leaving, startRotation);
        for (var turn = 1; turn < Math.Abs(currentTurn - previousTurn); turn++)
        {
            delta = ComposeRootMotion(delta, wholeTurn);
        }

        return ComposeRootMotion(delta, ComputeRootMotionDelta(entering, currentRoot, startRotation));
    }

    /// <summary>The rotation the root of the clip starts with: the clip played alone takes it as facing forward.</summary>
    private Quaternion ClipStartRotation(AnimationClip clip)
    {
        return RotationOrIdentity(SampleRoot(clip, 0f).Rotation);
    }

    /// <summary>The root of the clip at a time held inside it: past the last key it stays there instead of going back to the first.</summary>
    private BoneTransform SampleRoot(AnimationClip clip, float timeSeconds)
    {
        return AnimationClipSampler.SampleJointClamped(clip, RootJointIndex, timeSeconds);
    }

    /// <summary>The move <paramref name="first"/> followed by the move <paramref name="second"/>, which starts turned by the first one.</summary>
    private static RootMotionDelta ComposeRootMotion(in RootMotionDelta first, in RootMotionDelta second)
    {
        return new RootMotionDelta(
            first.Translation + Vector3.Transform(second.Translation, first.Rotation),
            Quaternion.Normalize(first.Rotation * second.Rotation))
        {
            ModelTranslation = first.ModelTranslation + second.ModelTranslation,
        };
    }

    internal static RootMotionDelta BlendRootMotion(in RootMotionDelta source, in RootMotionDelta target, float weight)
    {
        return new RootMotionDelta(
            Vector3.Lerp(source.Translation, target.Translation, weight),
            Quaternion.Slerp(source.Rotation, target.Rotation, weight))
        {
            ModelTranslation = Vector3.Lerp(source.ModelTranslation, target.ModelTranslation, weight),
        };
    }

    private void UpdateRootMotionDelta(RootMotionStep? clipStep)
    {
        // An event handler restarted or sought the playback during this step: it starts from there, as outside an update.
        if (_rootMotionTrackingReset && _hasPreviousSampledRootTransform)
        {
            CurrentRootMotionDelta = RootMotionDelta.Identity;
            return;
        }

        var currentRootTransform = GetCurrentRootTransform();
        if (!_hasPreviousSampledRootTransform)
        {
            StartRootMotionTrackingFromOutputPose();

            if (RootMotionMode == RootMotionMode.Apply)
            {
                RemoveRootMotionFromOutputPose();
            }

            CurrentRootMotionDelta = RootMotionDelta.Identity;
            return;
        }

        if (clipStep is { } step)
        {
            CurrentRootMotionDelta = ApplySway(step);
        }
        else
        {
            _appliedSway = null;
            CurrentRootMotionDelta =
                ComputeRootMotionDelta(_previousSampledRootTransform, currentRootTransform, _rootMotionStartRotation);
        }

        _previousSampledRootTransform = currentRootTransform;

        if (RootMotionMode == RootMotionMode.Apply)
        {
            RemoveRootMotionFromOutputPose();
        }
    }

    /// <summary>
    /// The step of the character that shows the root at its bind transform, in the frame this character had at the previous step
    /// (ADR-0495): a consumer turns the translation by the orientation of its component, then composes the rotation with it. That
    /// frame is the frame of the model at <paramref name="startRotation"/>, the rotation the root starts with, so a clip that does
    /// not turn gives the plain difference of the two root positions.
    /// </summary>
    private RootMotionDelta ComputeRootMotionDelta(in BoneTransform previous, in BoneTransform current, Quaternion startRotation)
    {
        var bind = RootJointIndex >= 0 && RootJointIndex < Skeleton.Count
            ? Skeleton.GetBindLocalTransform(RootJointIndex)
            : BoneTransform.Identity;
        var bindRotation = RotationOrIdentity(bind.Rotation);
        var inverseBindRotation = Quaternion.Inverse(bindRotation);
        var previousRotation = RotationOrIdentity(previous.Rotation);
        var inversePreviousRotation = Quaternion.Inverse(previousRotation);

        var rotation = inversePreviousRotation * RotationOrIdentity(current.Rotation);
        if (bindRotation != Quaternion.Identity)
        {
            rotation = bindRotation * rotation * inverseBindRotation;
        }

        rotation = Quaternion.Normalize(rotation);

        var translation = current.Translation - previous.Translation;
        if (previousRotation != startRotation)
        {
            var modelToCharacter = bindRotation * inversePreviousRotation * startRotation * inverseBindRotation;
            translation = Vector3.Transform(translation, Quaternion.Normalize(modelToCharacter));
        }

        // The component turns about its own origin, the clip about the root joint.
        if (bind.Translation != Vector3.Zero && rotation != Quaternion.Identity)
        {
            translation += bind.Translation - Vector3.Transform(bind.Translation, rotation);
        }

        return new RootMotionDelta(translation, rotation) { ModelTranslation = current.Translation - previous.Translation };
    }

    private static Quaternion RotationOrIdentity(Quaternion rotation)
    {
        return rotation.LengthSquared() <= float.Epsilon ? Quaternion.Identity : rotation;
    }

    private void RemoveRootMotionFromOutputPose()
    {
        if (OutputPose.Count == 0 || RootJointIndex < 0 || RootJointIndex >= OutputPose.Count)
        {
            return;
        }

        OutputPose.SetTransformDirect(RootJointIndex, Skeleton.GetBindLocalTransform(RootJointIndex));
        OutputPose.MarkDirtyFrom(RootJointIndex);
    }

    private AnimationLayer GetOrCreateLayer(int layerIndex)
    {
        if (layerIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(layerIndex));
        }

        while (_layers.Count <= layerIndex)
        {
            _layers.Add(new AnimationLayer(_layers.Count, Skeleton));
        }

        return _layers[layerIndex];
    }

    private void AdvanceLayers(float elapsedSeconds, bool forced)
    {
        for (var layerIndex = 0; layerIndex < _layers.Count; layerIndex++)
        {
            var layer = _layers[layerIndex];
            var state = layer.Enabled && layer.Weight > 0f ? layer.State : null;
            layer.EventState = state;
            layer.EventPreviousTimeSeconds = state?.TimeSeconds ?? 0f;
            var layerTimeSeconds = layer.State?.TimeSeconds ?? 0f;
            if (forced)
            {
                layer.AdvanceForced(elapsedSeconds);
            }
            else
            {
                layer.Update(elapsedSeconds);
            }

            layer.EventCurrentTimeSeconds = state?.TimeSeconds ?? 0f;
            if (state == null && layer.State != null && layer.State.TimeSeconds != layerTimeSeconds)
            {
                layer.State.StartEventsPending = false;
            }
        }
    }

    /// <summary>The events the layers crossed in this step, by layer number, after the ones of the current state (ADR-0579).</summary>
    private void DispatchLayerEvents()
    {
        for (var layerIndex = 0; layerIndex < _layers.Count; layerIndex++)
        {
            var layer = _layers[layerIndex];
            var state = layer.EventState;
            if (state == null)
            {
                continue;
            }

            layer.EventState = null;
            DispatchAnimationEvents(state, layer.EventPreviousTimeSeconds, layer.EventCurrentTimeSeconds);
        }
    }

    private void ApplyLayers()
    {
        for (var layerIndex = 0; layerIndex < _layers.Count; layerIndex++)
        {
            var layer = _layers[layerIndex];
            if (!layer.Enabled || layer.State == null || layer.Weight <= 0f)
            {
                continue;
            }

            _sampler.Sample(layer.State.Clip, layer.State.TimeSeconds, _layerPose, layer.State.Loop);
            ApplyLayerPose(layer, _layerPose, OutputPose, _referencePose);
        }
    }

    private void PreserveRootTranslationVelocity(float previousCurrentTime, float elapsedSeconds, bool fadeFrozen)
    {
        if (!_crossFadeSettings.PreserveRootTranslationVelocity
            || _currentState == null
            || RootJointIndex < 0
            || RootJointIndex >= Skeleton.Count)
        {
            return;
        }

        // Paused, the source does not move: the offset of the last step is kept, or the pose would jump.
        if (!fadeFrozen)
        {
            _preservedRootOffset = ComputePreservedRootOffset(previousCurrentTime, elapsedSeconds);
        }

        if (_preservedRootOffset == Vector3.Zero)
        {
            return;
        }

        var targetRoot = GetRootTransform(_targetPose);
        _targetPose.SetTransformDirect(
            RootJointIndex,
            new BoneTransform(
                targetRoot.Translation + _preservedRootOffset,
                targetRoot.Rotation,
                targetRoot.Scale));
        _targetPose.MarkDirtyFrom(RootJointIndex);
    }

    private Vector3 ComputePreservedRootOffset(float previousCurrentTime, float elapsedSeconds)
    {
        if (elapsedSeconds <= float.Epsilon)
        {
            return Vector3.Zero;
        }

        _sampler.Sample(_currentState.Clip, previousCurrentTime, _transitionPose, _currentState.Loop);

        var previousSourceRoot = GetRootTransform(_transitionPose);
        var currentSourceRoot = GetRootTransform(_sourcePose);
        var remainingTimeSeconds = Math.Max(_crossFadeDurationSeconds - _crossFadeElapsedSeconds, 0f);
        if (remainingTimeSeconds <= 0f)
        {
            return Vector3.Zero;
        }

        var sourceVelocity = (currentSourceRoot.Translation - previousSourceRoot.Translation) / elapsedSeconds;
        if (sourceVelocity.LengthSquared() <= float.Epsilon)
        {
            return Vector3.Zero;
        }

        return sourceVelocity * remainingTimeSeconds * _crossFadeSettings.RootTranslationVelocityWeight;
    }

    /// <summary>
    /// Captures the pose discontinuity at the start of an inertialization transition and
    /// precomputes the quintic decay coefficients for every joint. The root joint is treated
    /// like any other joint: its local-space offset is decayed the same way, and the existing
    /// root-motion extraction (<see cref="UpdateRootMotionDelta"/>) keeps reading whatever
    /// ends up in <see cref="OutputPose"/> afterwards, exactly as it does for a cross-fade.
    /// </summary>
    private void BeginInertializedTransition(AnimationClip targetClip, float durationSeconds, AnimationCrossFadeSettings settings, bool loop)
    {
        _sampler.Sample(targetClip, 0f, _targetPose, loop);

        var dt = _lastFrameDeltaSeconds;
        var maxTranslationOffset = settings.InertializeMaxTranslationOffset;
        var maxTranslationOffsetVector = new Vector3(maxTranslationOffset, maxTranslationOffset, maxTranslationOffset);

        for (var jointIndex = 0; jointIndex < Skeleton.Count; jointIndex++)
        {
            var previousTransform = _previousOutputPose.GetTransform(jointIndex);
            var prePreviousTransform = _prePreviousOutputPose.GetTransform(jointIndex);
            var targetTransform = _targetPose.GetTransform(jointIndex);

            var state = new JointInertializationState();

            var translationX0 = Vector3.Clamp(
                previousTransform.Translation - targetTransform.Translation,
                -maxTranslationOffsetVector,
                maxTranslationOffsetVector);
            var translationV0 = dt > float.Epsilon
                ? (previousTransform.Translation - prePreviousTransform.Translation) / dt
                : Vector3.Zero;

            state.TranslationX0 = translationX0;
            state.TranslationV0 = translationV0;
            state.TranslationDuration = new Vector3(
                InertializationMath.ComputeEffectiveDuration(translationX0.X, translationV0.X, durationSeconds),
                InertializationMath.ComputeEffectiveDuration(translationX0.Y, translationV0.Y, durationSeconds),
                InertializationMath.ComputeEffectiveDuration(translationX0.Z, translationV0.Z, durationSeconds));

            InertializationMath.ComputeCoefficients(translationX0.X, translationV0.X, state.TranslationDuration.X, out var translationAx, out var translationBx, out var translationCx);
            InertializationMath.ComputeCoefficients(translationX0.Y, translationV0.Y, state.TranslationDuration.Y, out var translationAy, out var translationBy, out var translationCy);
            InertializationMath.ComputeCoefficients(translationX0.Z, translationV0.Z, state.TranslationDuration.Z, out var translationAz, out var translationBz, out var translationCz);
            state.TranslationCoeffA = new Vector3(translationAx, translationAy, translationAz);
            state.TranslationCoeffB = new Vector3(translationBx, translationBy, translationBz);
            state.TranslationCoeffC = new Vector3(translationCx, translationCy, translationCz);

            var previousRotation = NormalizeOrIdentity(previousTransform.Rotation);
            var prePreviousRotation = NormalizeOrIdentity(prePreviousTransform.Rotation);
            var targetRotation = NormalizeOrIdentity(targetTransform.Rotation);

            var offsetRotation = Quaternion.Normalize(previousRotation * Quaternion.Inverse(targetRotation));
            ExtractShortestAxisAngle(offsetRotation, out var rotationAxis, out var rotationAngle0);

            var deltaRotation = Quaternion.Normalize(previousRotation * Quaternion.Inverse(prePreviousRotation));
            ExtractShortestAxisAngle(deltaRotation, out var deltaAxis, out var deltaAngle);
            var rotationV0 = dt > float.Epsilon
                ? Vector3.Dot(deltaAxis * deltaAngle, rotationAxis) / dt
                : 0f;

            state.RotationAxis = rotationAxis;
            state.RotationX0 = rotationAngle0;
            state.RotationV0 = rotationV0;
            state.RotationDuration = InertializationMath.ComputeEffectiveDuration(rotationAngle0, rotationV0, durationSeconds);
            InertializationMath.ComputeCoefficients(rotationAngle0, rotationV0, state.RotationDuration, out state.RotationCoeffA, out state.RotationCoeffB, out state.RotationCoeffC);

            _inertializationStates[jointIndex] = state;
        }
    }

    /// <summary>
    /// Evaluates the inertialization decay for every joint and writes the result directly into
    /// <see cref="OutputPose"/>: the target clip plays back unmodified, and the captured
    /// per-joint translation/rotation offset is decayed towards zero and added on top. Scale
    /// channels are not inertialized; the target scale is used as-is.
    /// </summary>
    private void EvaluateInertializedTransition()
    {
        _sampler.Sample(_targetState.Clip, _targetState.TimeSeconds, _targetPose, _targetState.Loop);

        var t = _crossFadeElapsedSeconds;

        for (var jointIndex = 0; jointIndex < Skeleton.Count; jointIndex++)
        {
            var state = _inertializationStates[jointIndex];
            var targetTransform = _targetPose.GetTransform(jointIndex);

            var translationOffset = new Vector3(
                InertializationMath.Evaluate(t, state.TranslationX0.X, state.TranslationV0.X, state.TranslationDuration.X, state.TranslationCoeffA.X, state.TranslationCoeffB.X, state.TranslationCoeffC.X),
                InertializationMath.Evaluate(t, state.TranslationX0.Y, state.TranslationV0.Y, state.TranslationDuration.Y, state.TranslationCoeffA.Y, state.TranslationCoeffB.Y, state.TranslationCoeffC.Y),
                InertializationMath.Evaluate(t, state.TranslationX0.Z, state.TranslationV0.Z, state.TranslationDuration.Z, state.TranslationCoeffA.Z, state.TranslationCoeffB.Z, state.TranslationCoeffC.Z));

            var rotationAngle = InertializationMath.Evaluate(t, state.RotationX0, state.RotationV0, state.RotationDuration, state.RotationCoeffA, state.RotationCoeffB, state.RotationCoeffC);

            var outputRotation = targetTransform.Rotation;
            if (MathF.Abs(rotationAngle) > 1e-6f && state.RotationAxis.LengthSquared() > float.Epsilon)
            {
                var rotationOffset = Quaternion.CreateFromAxisAngle(state.RotationAxis, rotationAngle);
                outputRotation = Quaternion.Normalize(rotationOffset * targetTransform.Rotation);
            }

            OutputPose.SetTransformDirect(
                jointIndex,
                new BoneTransform(targetTransform.Translation + translationOffset, outputRotation, targetTransform.Scale));
        }

        OutputPose.MarkDirtyFrom(0);
    }

    /// <summary>
    /// Snapshots <see cref="OutputPose"/> into the P-1/P-2 history buffers used to estimate
    /// velocity when starting an inertialization transition, and records the frame duration
    /// (P-2 to P-1) used for that estimate. Called once per frame at the end of every
    /// <see cref="Update"/>/<see cref="Advance"/> call (and, with a zero duration, whenever
    /// <see cref="OutputPose"/> is set discontinuously by <see cref="Play"/>, <see cref="PlayGraph"/>,
    /// <see cref="Stop"/> or <see cref="Seek"/>) so it is never allocated per-frame. The root is the sampled one, also
    /// when <see cref="RootMotionMode.Apply"/> has put it back to its bind transform in <see cref="OutputPose"/>: the
    /// transition starts from the clip in both modes.
    /// </summary>
    private void CaptureOutputPoseHistory(float elapsedSeconds)
    {
        _prePreviousOutputPose.CopyFrom(_previousOutputPose);
        _previousOutputPose.CopyFrom(OutputPose);
        if (RootMotionMode == RootMotionMode.Apply && RootJointIndex >= 0 && RootJointIndex < _previousOutputPose.Count)
        {
            _previousOutputPose.SetTransformDirect(RootJointIndex, _previousSampledRootTransform);
            _previousOutputPose.MarkDirtyFrom(RootJointIndex);
        }

        _lastFrameDeltaSeconds = elapsedSeconds;
    }

    private static Quaternion NormalizeOrIdentity(Quaternion rotation)
    {
        return rotation.LengthSquared() <= float.Epsilon ? Quaternion.Identity : Quaternion.Normalize(rotation);
    }

    /// <summary>
    /// Decomposes a rotation into an axis and a shortest-path angle in [0, pi]. Because a
    /// quaternion double-covers SO(3), negating it when W is negative picks the equivalent
    /// rotation with the smaller angle (e.g. a 350-degree offset becomes -10 degrees around the
    /// opposite axis instead of decaying the long way around).
    /// </summary>
    private static void ExtractShortestAxisAngle(Quaternion rotation, out Vector3 axis, out float angle)
    {
        var normalized = NormalizeOrIdentity(rotation);
        if (normalized.W < 0f)
        {
            normalized = new Quaternion(-normalized.X, -normalized.Y, -normalized.Z, -normalized.W);
        }

        var clampedW = Math.Clamp(normalized.W, -1f, 1f);
        angle = 2f * MathF.Acos(clampedW);

        var sinHalfAngle = MathF.Sqrt(Math.Max(1f - clampedW * clampedW, 0f));
        axis = sinHalfAngle > 1e-6f
            ? new Vector3(normalized.X, normalized.Y, normalized.Z) / sinHalfAngle
            : Vector3.UnitX;
    }

    private static void ApplyLayerPose(AnimationLayer layer, SkeletonPoseLocal layerPose, SkeletonPoseLocal basePose, SkeletonPoseLocal referencePose)
    {
        for (var jointIndex = 0; jointIndex < basePose.Count; jointIndex++)
        {
            var maskWeight = layer.Mask.GetWeight(jointIndex) * layer.Weight;
            if (maskWeight <= 0f)
            {
                continue;
            }

            var baseTransform = basePose.GetTransform(jointIndex);
            var layerTransform = layerPose.GetTransform(jointIndex);
            BoneTransform resultTransform;

            if (layer.BlendMode == AnimationLayerBlendMode.Additive)
            {
                var referenceTransform = referencePose.GetTransform(jointIndex);
                var translationDelta = layerTransform.Translation - referenceTransform.Translation;
                var scaleDelta = layerTransform.Scale - referenceTransform.Scale;
                var referenceRotation = referenceTransform.Rotation.LengthSquared() <= float.Epsilon
                    ? Quaternion.Identity
                    : referenceTransform.Rotation;
                var layerRotation = layerTransform.Rotation.LengthSquared() <= float.Epsilon
                    ? Quaternion.Identity
                    : layerTransform.Rotation;
                var deltaRotation = Quaternion.Normalize(Quaternion.Inverse(referenceRotation) * layerRotation);
                var weightedDeltaRotation = Quaternion.Slerp(Quaternion.Identity, deltaRotation, maskWeight);

                resultTransform = new BoneTransform(
                    baseTransform.Translation + translationDelta * maskWeight,
                    Quaternion.Normalize(weightedDeltaRotation * baseTransform.Rotation),
                    baseTransform.Scale + scaleDelta * maskWeight);
            }
            else
            {
                resultTransform = new BoneTransform(
                    Vector3.Lerp(baseTransform.Translation, layerTransform.Translation, maskWeight),
                    Quaternion.Slerp(baseTransform.Rotation, layerTransform.Rotation, maskWeight),
                    Vector3.Lerp(baseTransform.Scale, layerTransform.Scale, maskWeight));
            }

            basePose.SetTransformDirect(jointIndex, resultTransform);
        }

        basePose.MarkDirtyFrom(0);
    }

    private void DispatchAnimationEvents(AnimationState state, float previousTimeSeconds, float currentTimeSeconds)
    {
        // Cleared before any handler runs: a handler may restart this very playback.
        var startEventsPending = state.StartEventsPending;
        if (currentTimeSeconds != previousTimeSeconds)
        {
            state.StartEventsPending = false;
        }

        var eventTrack = state.Clip.EventTrack;
        if (eventTrack == null || eventTrack.Count == 0)
        {
            return;
        }

        var durationSeconds = state.Clip.LoopPeriodSeconds; // one cycle of a looping state
        if (currentTimeSeconds < previousTimeSeconds)
        {
            DispatchAnimationEventsBackward(eventTrack, previousTimeSeconds, currentTimeSeconds, state.Loop ? durationSeconds : 0f);
            return;
        }

        if (startEventsPending && currentTimeSeconds > previousTimeSeconds)
        {
            DispatchStartEvents(eventTrack);
        }

        if (!state.Loop || durationSeconds <= 0f)
        {
            DispatchAnimationEventsInRange(eventTrack, previousTimeSeconds, currentTimeSeconds);
            return;
        }

        var previousLoopIndex = (int)MathF.Floor(previousTimeSeconds / durationSeconds);
        var currentLoopIndex = (int)MathF.Floor(currentTimeSeconds / durationSeconds);
        var previousWrappedTime = WrapTime(previousTimeSeconds, durationSeconds);
        var currentWrappedTime = WrapTime(currentTimeSeconds, durationSeconds);

        if (currentLoopIndex == previousLoopIndex)
        {
            DispatchAnimationEventsInRange(eventTrack, previousWrappedTime, currentWrappedTime);
            return;
        }

        // At each turn: the events of the end of the turn, then those at 0 s of the next one.
        DispatchAnimationEventsInRange(eventTrack, previousWrappedTime, durationSeconds);
        DispatchStartEvents(eventTrack);

        for (var loopIndex = previousLoopIndex + 1; loopIndex < currentLoopIndex; loopIndex++)
        {
            DispatchAnimationEventsInRange(eventTrack, 0f, durationSeconds);
            DispatchStartEvents(eventTrack);
        }

        DispatchAnimationEventsInRange(eventTrack, 0f, currentWrappedTime);
    }

    private void DispatchAnimationEventsInRange(AnimationEventTrack eventTrack, float startTimeSeconds, float endTimeSeconds)
    {
        for (var eventIndex = 0; eventIndex < eventTrack.Count; eventIndex++)
        {
            var keyframe = eventTrack.GetKeyframe(eventIndex);
            if (keyframe.TimeSeconds > startTimeSeconds && keyframe.TimeSeconds <= endTimeSeconds)
            {
                AnimationEventTriggered?.Invoke(keyframe);
            }
        }
    }

    // The forward rule mirrored (ADR-0579): the same events, in the reverse order, on [current, previous). A duration of 0 is a
    // clip that does not loop.
    private void DispatchAnimationEventsBackward(AnimationEventTrack eventTrack, float previousTimeSeconds, float currentTimeSeconds, float loopDurationSeconds)
    {
        if (loopDurationSeconds <= 0f)
        {
            DispatchAnimationEventsInBackwardRange(eventTrack, currentTimeSeconds, previousTimeSeconds);
            return;
        }

        var (previousTurn, previousTurnTime) = SplitTurn(previousTimeSeconds, loopDurationSeconds);
        var (currentTurn, currentTurnTime) = SplitTurn(currentTimeSeconds, loopDurationSeconds);
        for (var turn = previousTurn; turn >= currentTurn; turn--)
        {
            DispatchAnimationEventsInBackwardRange(
                eventTrack,
                turn == currentTurn ? currentTurnTime : float.Epsilon,
                turn == previousTurn ? previousTurnTime : float.PositiveInfinity,
                loopDurationSeconds);

            // The start of this turn has been reached: its events at 0 s, before the end of the turn before.
            if (turn > currentTurn)
            {
                DispatchAnimationEventsInBackwardRange(eventTrack, 0f, float.Epsilon);
            }
        }
    }

    private void DispatchAnimationEventsInBackwardRange(
        AnimationEventTrack eventTrack, float startTimeSeconds, float endTimeSeconds, float maximumTimeSeconds = float.PositiveInfinity)
    {
        for (var eventIndex = eventTrack.Count - 1; eventIndex >= 0; eventIndex--)
        {
            var keyframe = eventTrack.GetKeyframe(eventIndex);
            var timeSeconds = keyframe.TimeSeconds;
            if (timeSeconds >= startTimeSeconds && timeSeconds < endTimeSeconds && timeSeconds <= maximumTimeSeconds)
            {
                AnimationEventTriggered?.Invoke(keyframe);
            }
        }
    }

    /// <summary>The turn a looping time is in and its time within it, in (0, duration]: the end of a turn belongs to that turn.</summary>
    private static (int Turn, float TimeSeconds) SplitTurn(float timeSeconds, float durationSeconds)
    {
        var turnTimeSeconds = WrapTime(timeSeconds, durationSeconds);
        var turn = (int)MathF.Round((timeSeconds - turnTimeSeconds) / durationSeconds);
        return turnTimeSeconds > 0f ? (turn, turnTimeSeconds) : (turn - 1, durationSeconds);
    }

    private void DispatchStartEvents(AnimationEventTrack eventTrack)
    {
        for (var eventIndex = 0; eventIndex < eventTrack.Count; eventIndex++)
        {
            var keyframe = eventTrack.GetKeyframe(eventIndex);
            if (keyframe.TimeSeconds == 0f)
            {
                AnimationEventTriggered?.Invoke(keyframe);
            }
        }
    }

    private static float WrapTime(float timeSeconds, float durationSeconds)
    {
        if (durationSeconds <= 0f)
        {
            return 0f;
        }

        var wrappedTime = timeSeconds % durationSeconds;
        if (wrappedTime < 0f)
        {
            wrappedTime += durationSeconds;
        }

        return wrappedTime;
    }
}