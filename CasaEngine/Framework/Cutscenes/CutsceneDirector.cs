using System.Collections;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

public sealed class CutsceneDirector
{
    private readonly World _world;
    private readonly List<NavigationAgentComponent> _activeNavigationAgents = [];
    private readonly Dictionary<string, Entity> _roleBindings = new(StringComparer.Ordinal);
    private readonly Dictionary<string, float> _playParameters = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RolePose> _rolePoses = new(StringComparer.Ordinal);
    // Signals sent during the play and not consumed yet, by name (ADR-0344). Kept between plays and cleared, so that it
    // only allocates when a new name is first seen.
    private readonly Dictionary<string, int> _pendingSignals = new(StringComparer.Ordinal);
    private readonly List<string> _signalWaits = [];
    private string _activeActionSignalName;
    private CutsceneAsset _currentAsset;
    private CutsceneValidationResult _lastValidation = new();
    private CoroutineHandle _activeHandle = CoroutineHandle.Invalid;
    private CoroutineHandle _inputWatchHandle = CoroutineHandle.Invalid;
    private CutsceneRuntimeState _state = CutsceneRuntimeState.Idle;
    private string _activeActionType;
    private string _activeActionEntityName;
    private Vector3? _activeActionDestination;
    private string _activeActionState;
    private string _activeActionStopReason;
    private int _playToken;
    private bool _endRaised = true;

    // The random draws of the play in progress (ADR-0544), null when none of its actions draws.
    private CutsceneRandomDraws _randomDraws;

    private readonly CoroutineManager _manualCoroutines;
    private long _manualStepIndex;
    private bool _isStepping;

    // The camera tracks this director poses at its steps (ADR-0352): one entry per driven play, kept and reused.
    private readonly List<DrivenCameraTrack> _drivenCameraTracks = [];

    // The camera shots this director poses (ADR-0355): one per camera, kept and reused. A pass is one pose of all of them.
    private readonly List<CameraShotRuntime> _cameraShots = [];
    private readonly List<HeldPicture> _heldPictures = [];

    // While a play ends or is replaced, the pictures it gave back, and how many cutscenes had started before.
    private readonly List<PictureFollowCameraComponent> _givenBackPictures = [];
    private int _transitionDepth;
    private long _startedBeforeTransition;

    // The number of the play in progress among the cutscenes of the world.
    private long _startNumber;
    private long _shotTick;
    private float _lastShotDelta;

    // The visual effects this director advances (ADR-0351 P8): the ones a PlayEffect action started, which belong to the play,
    // and the ones PlayEffect(...) started, which do not. Kept and reused; ended effects leave it at the end of the phase.
    private readonly List<VisualEffectRuntime> _effects = [];

    // The elements of effects, and the tints and the hides of completed plays, drawn on a render clock whose logic ended, kept until their last step was drawn
    // (ADR-0378). Not seen by EffectCount nor IsEffectPlaying; its capacity is reserved when an effect starts.
    private readonly List<EffectElementRenderState> _drawnEndedElements = [];
    private int _nextEffectId;

    // The tints of render groups the play holds (ADR-0436 D7), one per group its TintGroup actions named.
    private readonly List<CutsceneGroupTint> _groupTints = [];

    // The render groups the play hides, or showed again after it hid them (ADR-0463 D6), one per group its SetVisible actions hid.
    private readonly List<(string Group, RenderGroupHideHandle Handle)> _groupHides = [];

    // The screen fades this director poses at its steps and that are not over (ADR-0434 D5).
    private readonly List<CutsceneSteppedScreenFade> _steppedScreenFades = new(4);
    private bool _effectPhaseDone = true;

    // The AnimateTransform actions in progress that give their start pose back, however the play ends (ADR-0437 D5).
    private readonly List<CutsceneTransformAnimation> _restoredAnimations = new(4);

    // The camera shakes the play gives their time to (ADR-0417 D5); they end with it.
    private readonly List<PlayedCameraShake> _cameraShakes = new(4);
    private readonly List<CutsceneParticleRamp> _particleRamps = new(4);

    // The named sounds of the play in progress, which end with it (ADR-0419).
    private readonly CutsceneHeldSounds _heldSounds;

    // The dialogue boxes of the play in progress, which end with it (ADR-0569).
    private readonly CutsceneDialogueBoxes _dialogueBoxes;

    public CutsceneDirector(World world)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _heldSounds = new CutsceneHeldSounds(world);
        _dialogueBoxes = new CutsceneDialogueBoxes(world);
    }

    /// <summary>
    /// A director on a clock the game advances (ADR-0304): its coroutines run on a manager of its own, which only
    /// <see cref="Step"/> updates, <paramref name="stepsPerSecond"/> steps per second.
    /// </summary>
    internal CutsceneDirector(World world, int stepsPerSecond)
        : this(world, stepsPerSecond, false)
    {
    }

    internal CutsceneDirector(World world, int stepsPerSecond, bool sampleClipAnchorPoses)
        : this(world)
    {
        if (stepsPerSecond <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(stepsPerSecond), stepsPerSecond, "A game-driven clock needs a positive number of steps per second.");
        }

        StepsPerSecond = stepsPerSecond;
        SampleClipAnchorPoses = sampleClipAnchorPoses;
        _manualCoroutines = new CoroutineManager { RunsStartedCoroutinesInSameUpdate = true };
    }

    internal bool SampleClipAnchorPoses { get; }

    /// <summary>The index of the current or next step of a game-driven clock; it grows by one after each <see cref="Step"/>.</summary>
    internal long ManualStepIndex => _manualStepIndex;

    /// <summary>True for a director whose clock only <see cref="Step"/> advances (ADR-0304); the world never advances it.</summary>
    public bool IsManualClock => _manualCoroutines != null;

    /// <summary>The steps per second of a game-driven clock (ADR-0304); 0 for a director the world advances.</summary>
    public int StepsPerSecond { get; }

    private RenderInterpolationClock _renderInterpolationClock;
    private readonly List<SceneComponent> _renderAttachedRoots = [];
    private readonly List<SceneComponent> _visibilityAttachedRoots = [];
    private readonly List<SkinnedMeshComponent> _fadeAttachedMeshes = [];
    private readonly List<SkinnedMeshComponent> _flipbookAttachedMeshes = [];
    private readonly HashSet<SceneComponent> _renderRefusedRoots = [];
    private bool _renderDetachPending;

    /// <summary>
    /// The clock on which the entities this director poses are drawn interpolated (ADR-0350), or null (the default) to draw
    /// them at their steps. The root of an entity is attached to it before the director first writes its transform or poses its
    /// clip, unless it is already attached to a clock or cannot be drawn interpolated (a warning is logged once per play then).
    /// An entity the director only shows, hides or fades has its visibility, or its opacity and blending, attached and nothing
    /// else (ADR-0463). The roots the director attached are detached at the first <see cref="Step"/> after the end of a play
    /// that no other play follows, so that the last step of the play is still drawn between its steps; at once when the
    /// clock is changed and when the world releases the director. A play that starts before that step keeps them attached
    /// until its own end. Once detached they are drawn at their logic state. A clip driven on the
    /// steps gives its meshes the render time of the step, so that the pose drawn at step k is key k; the state of the clip
    /// is posed as without a clock. The director does not validate the steps: the game commits the clock once per frame of
    /// its logic in which steps ran, after all the <see cref="Step"/> calls of that frame. A gesture of no duration on an
    /// entity of this clock is a placement: its transform is drawn at the new place without interpolating the jump. So is the
    /// first pose of a camera track this director drives (ADR-0352 P7), for a camera its owner attached to this clock: the
    /// director never attaches a camera.
    /// </summary>
    /// <exception cref="InvalidOperationException">Set on a director the world advances.</exception>
    public RenderInterpolationClock RenderInterpolationClock
    {
        get => _renderInterpolationClock;
        set
        {
            if (value != null && _manualCoroutines == null)
            {
                throw new InvalidOperationException("Only a director on a game-driven clock (WorldRuntimeSystems.CreateCutsceneDirector(int)) draws its entities on a render interpolation clock.");
            }

            if (!ReferenceEquals(value, _renderInterpolationClock))
            {
                DetachRenderAttachedRoots();
            }

            _renderInterpolationClock = value;
        }
    }

    // Detaches the roots this director attached and that are still on its clock (ADR-0350); also called by the world when
    // it releases the director, whose play may have ended before.
    internal void DetachRenderAttachedRoots()
    {
        for (int index = 0; index < _renderAttachedRoots.Count; index++)
        {
            SceneComponent root = _renderAttachedRoots[index];
            if (ReferenceEquals(root.RenderInterpolationClock, _renderInterpolationClock))
            {
                root.DetachRenderInterpolation();
            }
        }

        for (int index = 0; index < _visibilityAttachedRoots.Count; index++)
        {
            _visibilityAttachedRoots[index].DetachVisibilityRendering(_renderInterpolationClock);
        }

        for (int index = 0; index < _fadeAttachedMeshes.Count; index++)
        {
            _fadeAttachedMeshes[index].DetachFadeRendering();
        }

        for (int index = 0; index < _flipbookAttachedMeshes.Count; index++)
        {
            _flipbookAttachedMeshes[index].DetachFlipbookRendering();
        }

        _renderAttachedRoots.Clear();
        _visibilityAttachedRoots.Clear();
        _flipbookAttachedMeshes.Clear();
        _fadeAttachedMeshes.Clear();
        _renderRefusedRoots.Clear();
        _renderDetachPending = false;
    }

    /// <summary>Attaches the root of an entity this director is about to pose to its render interpolation clock, if any.</summary>
    internal void AttachForRendering(SceneComponent root)
    {
        var clock = _renderInterpolationClock;
        if (clock == null || root == null || root.RenderInterpolationClock != null)
        {
            return;
        }

        if (root.TryAttachRenderInterpolation(clock, out string refusal))
        {
            _renderAttachedRoots.Add(root);
        }
        else if (refusal != null && _renderRefusedRoots.Add(root))
        {
            Logs.WriteWarning($"Cutscene '{_currentAsset?.Name}': {refusal} It is drawn at its steps.");
        }
    }

    /// <summary>
    /// Draws the visibility of an entity this director is about to show or hide with the steps of its render interpolation clock,
    /// if any, and leaves its transform and its poses as they are (ADR-0463).
    /// </summary>
    internal void AttachVisibilityForRendering(SceneComponent root)
    {
        if (_renderInterpolationClock != null && root != null && root.TryAttachVisibilityRendering(_renderInterpolationClock))
        {
            _visibilityAttachedRoots.Add(root);
        }
    }

    /// <summary>
    /// Draws the opacity and the blending of a mesh this director is about to fade with the steps of its render interpolation
    /// clock, if any, and leaves the rest as it is (ADR-0463). An entity already on a clock draws them with its render pose.
    /// </summary>
    internal void AttachFadeForRendering(SkinnedMeshComponent mesh)
    {
        if (mesh.Owner?.RootComponent?.RenderInterpolationClock != null)
        {
            mesh.StartRenderPose();
        }
        else if (_renderInterpolationClock != null && mesh.TryAttachFadeRendering(_renderInterpolationClock))
        {
            _fadeAttachedMeshes.Add(mesh);
        }
    }

    /// <summary>
    /// Draws the flipbook image a mesh is about to hold or release with the steps of this director's render interpolation
    /// clock, if any (ADR-0648). An entity already on a clock draws it with its render pose.
    /// </summary>
    internal void AttachFlipbookForRendering(SkinnedMeshComponent mesh)
    {
        if (mesh.Owner?.RootComponent?.RenderInterpolationClock != null)
        {
            mesh.StartRenderPose();
        }
        else if (_renderInterpolationClock != null && mesh.TryAttachFlipbookRendering(_renderInterpolationClock))
        {
            _flipbookAttachedMeshes.Add(mesh);
        }
    }

    /// <summary>
    /// The steps a positive duration lasts on a game-driven clock (ADR-0304 P2, amended by ADR-0392): the first step at which
    /// the elapsed time reaches it, within a thousandth of a step plus the rounding of the float that stores it (2^-22 of the
    /// steps), and at least one, as a positive wait of the world lasts at least one update. A duration of N steps stored as the
    /// float N / R gives back N steps up to 3 000 000 steps at every rate; above, it can give one step fewer, and above
    /// 2^23 steps a float no longer tells two steps apart.
    /// </summary>
    internal int StepsFor(double seconds)
    {
        double exact = seconds * StepsPerSecond;
        double steps = Math.Ceiling(exact - (StepTolerance + (exact * FloatRoundingOfSteps)));
        return steps < 1d ? 1 : steps >= int.MaxValue ? int.MaxValue : (int)steps;
    }

    // A thousandth of a step, and the relative rounding of a duration stored as a float (four times its half ulp, 2^-24).
    private const double StepTolerance = 0.001;
    private const double FloatRoundingOfSteps = 1d / (1 << 22);

    /// <summary>
    /// The coroutine manager the plays of this director run on: the world's, or its own for a game-driven clock (ADR-0304).
    /// Read lazily, because the world's own director is built before the world holds its runtime systems.
    /// </summary>
    internal CoroutineManager Coroutines => _manualCoroutines ?? _world.RuntimeSystems.CoroutineManager;

    /// <summary>
    /// Advances a director on a game-driven clock by one step (ADR-0304): its coroutines run once with a delta of
    /// 1 / <see cref="StepsPerSecond"/>, then the camera tracks it drives are posed (ADR-0352), then the play clock counts
    /// the step, if the same play is still running. The camera tracks are posed after every action of the step, whatever the
    /// order of the branches, so that a camera that follows a bone reads the bone of this step. The time of the play is the
    /// step count divided by the rate, so that it never drifts. Exceptions of the coroutines follow
    /// <see cref="CoroutineManager.ThrowCoroutineExceptionsInDebug"/> of the world's manager.
    /// </summary>
    /// <exception cref="InvalidOperationException">The world advances this director, or a handler calls Step during a step.</exception>
    public void Step()
    {
        if (_manualCoroutines == null)
        {
            throw new InvalidOperationException("Step only advances a director created with a game-driven clock (WorldRuntimeSystems.CreateCutsceneDirector(int)).");
        }

        if (_isStepping)
        {
            throw new InvalidOperationException("Step cannot be called while the same director is stepping.");
        }

        if (_renderDetachPending && !IsPlaying)
        {
            DetachRenderAttachedRoots();
        }

        ReleaseDrawnEndedElements();
        _isStepping = true;
        _effectPhaseDone = false;
        try
        {
            int playToken = _playToken;
            float delta = 1f / StepsPerSecond;
            _manualCoroutines.ThrowCoroutineExceptionsInDebug = _world.RuntimeSystems.CoroutineManager.ThrowCoroutineExceptionsInDebug;
            _manualCoroutines.Update(new CoroutineUpdateContext(delta, delta, 1f, _manualStepIndex));
            _manualStepIndex++;
            PoseDrivenCameraTracks();
            PoseCameraShots(delta);
            AdvanceEffects(delta);
            _effectPhaseDone = true;
            RefreshHeldSounds();
            AdvancePlayClock(playToken, delta);
        }
        finally
        {
            _isStepping = false;
            _effectPhaseDone = true;
        }
    }

    /// <summary>
    /// Raised at most once per started play (see the exceptions below), after the state is set: with Completed or Failed when the play finishes,
    /// with Stopped when a running play is stopped (including by <c>World.Clear</c> or a replacing <see cref="Play"/>).
    /// A play of an invalid asset starts nothing and raises nothing.
    /// Failed is raised once the play unwinds to its end, after every branch it still runs is stopped, or when a failed
    /// play is stopped or replaced before that.
    /// An exception thrown by a handler is logged with its context, like a coroutine exception, and does not interrupt
    /// the director; it is rethrown only when <see cref="CoroutineManager.ThrowCoroutineExceptionsInDebug"/> is set.
    /// A handler may call <see cref="Play"/>: when it does so while a replacing <see cref="Play"/> stops the previous
    /// play, the play started by the handler stands and the replacing call starts nothing.
    /// A <see cref="Play"/> started by a handler while <c>World.Clear</c> runs does not run, because the clear stops every
    /// coroutine: no Ended is raised for it, and the director stays Playing with <see cref="IsPlaying"/> false until a later
    /// <see cref="Stop"/> raises Stopped.
    /// </summary>
    public event EventHandler<CutsceneEndedEventArgs> Ended;

    /// <summary>
    /// How an ExitOnInput action finds its devices, mapping and next cutscene. Null reads them from the running game;
    /// tests set it. Returns the watch, or why it cannot be built.
    /// </summary>
    internal Func<ExitOnInputCutsceneActionData, (CutsceneInputWatch Watch, string Failure)> ExitOnInputResolver { get; set; }

    /// <summary>
    /// Supplies the sound and the screen fades of the plays and can refuse their requests to the game. Null, the default,
    /// uses the services of the world's game and lets every request through.
    /// </summary>
    public ICutsceneEffectHost EffectHost { get; set; }

    /// <summary>
    /// The seed of the next plays of this director (ADR-0544): the same seed gives the same <c>RandomChoice</c> branches and the
    /// same <c>random_extra_seconds</c>, whatever the update rate, and the same seeds to the visual effects a <c>PlayEffect</c>
    /// action starts when their asset asks for a new one at each play (<see cref="VisualEffectAsset.RandomSeed"/>). An effect
    /// started by <see cref="PlayEffect"/>, outside a cutscene, draws its seed from this one and from the number of such calls since
    /// this property was set: the effects differ, and setting the seed again gives the same ones in the same order. Null, the
    /// default, takes a new seed at each play.
    /// </summary>
    public int? RandomSeed
    {
        get => _randomSeed;
        set
        {
            _randomSeed = value;
            _startedEffectCount = 0;
        }
    }

    private int? _randomSeed;
    private int _startedEffectCount;

    /// <summary>
    /// The seed of the play in progress or, without one, of the last play that started; 0 before the first. Give it to
    /// <see cref="RandomSeed"/> to play the same draws again, the seeds of the visual effects the play starts included.
    /// </summary>
    public int PlayRandomSeed { get; private set; }

    /// <summary>
    /// Raised when the code of an action starts, containers included, with the play clock at that moment. Only while the
    /// play is neither failed, superseded nor stopped. Without a subscriber nothing is done. An exception thrown by a
    /// handler is logged and does not interrupt the play (rethrown only when
    /// <see cref="CoroutineManager.ThrowCoroutineExceptionsInDebug"/> is set).
    /// </summary>
    public event CutsceneActionNotificationHandler ActionStarted;

    /// <summary>
    /// Raised when the code of an action ends without failure: normal end, an action that never returns, a request
    /// refused by the host, an empty Parallel. Not raised for a failing action, nor for the running actions of a stopped,
    /// failed or replaced play. For MoveSprite and TintSprite it follows ActionStarted at once: the duration of their
    /// effect is not the duration of the action.
    /// </summary>
    public event CutsceneActionNotificationHandler ActionEnded;

    /// <summary>
    /// Raised when an Event action runs, with the play clock at that moment (ADR-0302). Only while the play is neither failed,
    /// superseded nor stopped. Without a subscriber nothing is done. An exception thrown by a handler is logged and does not
    /// interrupt the play (rethrown only when <see cref="CoroutineManager.ThrowCoroutineExceptionsInDebug"/> is set). A handler
    /// may call <see cref="Stop"/> or <see cref="Play(CutsceneAsset)"/>: the play it ends runs nothing more, and a play it starts
    /// stands, as when an <see cref="Ended"/> handler does so.
    /// </summary>
    public event CutsceneEventHandler EventRaised;

    /// <summary>
    /// Seconds of the play in progress, counted by the scaled frame delta that the coroutines use. Zero at each
    /// <see cref="Play"/>, advanced after the coroutine update of every update that leaves the same play running, so that
    /// the first step of a play sees 0.
    /// </summary>
    public double PlayElapsedSeconds { get; private set; }

    /// <summary>Updates of the play in progress that advanced <see cref="PlayElapsedSeconds"/>.</summary>
    public long PlayElapsedFrames { get; private set; }

    public bool IsPlaying => _activeHandle.IsValid && Coroutines.IsRunning(_activeHandle);

    /// <summary>
    /// Sends the signal <paramref name="name"/> to the play in progress (ADR-0344). The first <c>WaitSignal</c> of that name
    /// that waits, or that is reached later in the same play, consumes it and lets the sequence go on at its next check. A
    /// signal nobody consumed is kept for the rest of the play and forgotten when it ends, is stopped or is replaced. Without a
    /// play in progress nothing is done. Names compare ordinally. May be called from a handler of <see cref="EventRaised"/>.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null, empty or blank.</exception>
    public void Signal(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A signal has a name.", nameof(name));
        }

        if (_state != CutsceneRuntimeState.Playing || _endRaised)
        {
            return;
        }

        _pendingSignals[name] = _pendingSignals.TryGetValue(name, out int count) ? count + 1 : 1;
    }

    /// <summary>True while a <c>WaitSignal</c> of the play in progress waits for <paramref name="name"/> (ADR-0344).</summary>
    public bool IsWaitingForSignal(string name)
    {
        for (int index = 0; index < _signalWaits.Count; index++)
        {
            if (string.Equals(_signalWaits[index], name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Consumes one signal of that name sent to the play identified by <paramref name="playToken"/>, if there is one.</summary>
    internal bool TryConsumeSignal(string name, int playToken)
    {
        if (!IsPlayingToken(playToken) || !_pendingSignals.TryGetValue(name, out int count) || count <= 0)
        {
            return false;
        }

        _pendingSignals[name] = count - 1;
        return true;
    }

    /// <summary>Notes that a WaitSignal of the play waits, for <see cref="IsWaitingForSignal"/> and the debug snapshot.</summary>
    internal void BeginSignalWait(string name, int playToken)
    {
        if (!IsPlayingToken(playToken))
        {
            return;
        }

        _signalWaits.Add(name);
        _activeActionType = CutsceneActionTypes.WaitSignal;
        _activeActionEntityName = null;
        _activeActionDestination = null;
        _activeActionSignalName = name;
        _activeActionState = "Waiting";
        _activeActionStopReason = string.Empty;
    }

    /// <summary>Notes how a WaitSignal of the play ended: <paramref name="stopReason"/> is <c>Signal</c> or <c>Timeout</c>.</summary>
    internal void EndSignalWait(string name, int playToken, string state, string stopReason)
    {
        if (playToken != _playToken)
        {
            return;
        }

        _signalWaits.Remove(name);
        if (stopReason != null && _state == CutsceneRuntimeState.Playing)
        {
            _activeActionType = CutsceneActionTypes.WaitSignal;
            _activeActionSignalName = name;
            _activeActionState = state;
            _activeActionStopReason = stopReason;
        }
    }

    private void ClearSignals()
    {
        _pendingSignals.Clear();
        _signalWaits.Clear();
    }

    /// <summary>Plays an asset that binds no role. An asset that declares roles is invalid for this call.</summary>
    public void Play(CutsceneAsset asset)
    {
        PlayCore(asset, null, null);
    }

    /// <summary>
    /// Plays an asset, binding each role it declares to an entity (ADR-0302). An action that targets <c>$name</c> acts on
    /// the entity bound to <c>name</c>, looked up when the action starts: it fails like an entity that is not found when
    /// that entity is no longer in the world. A declared role without a bound entity starts nothing: the state is
    /// Invalid and the validation messages name the role. Bindings of roles the asset does not declare are ignored. The
    /// bindings are copied: they do not outlive the play, and changing <paramref name="roles"/> later changes nothing.
    /// The play also records the local pose of the root component of each bound entity, which a RestoreTransform action
    /// returns the entity to (ADR-0303). Everything else is as for <see cref="Play(CutsceneAsset)"/>.
    /// </summary>
    public void Play(CutsceneAsset asset, IReadOnlyDictionary<string, Entity> roles)
    {
        ArgumentNullException.ThrowIfNull(roles);

        PlayCore(asset, roles, null);
    }

    /// <summary>
    /// Plays an asset like <see cref="Play(CutsceneAsset, IReadOnlyDictionary{string, Entity})"/>, and gives it named numbers
    /// that its actions read (ADR-0303), like the <c>stop_distance_add</c> of <c>MoveRelative</c>. An action that names a
    /// parameter this call does not supply starts nothing: the state is Invalid and the validation messages name the
    /// parameter and the cutscene. Parameters the asset does not name are ignored. Names compare ordinally, whatever the
    /// comparer of <paramref name="parameters"/>. The parameters are copied: they do not outlive the play, and changing
    /// <paramref name="parameters"/> later changes nothing.
    /// </summary>
    public void Play(CutsceneAsset asset, IReadOnlyDictionary<string, Entity> roles, IReadOnlyDictionary<string, float> parameters)
    {
        ArgumentNullException.ThrowIfNull(roles);
        ArgumentNullException.ThrowIfNull(parameters);

        PlayCore(asset, roles, parameters);
    }

    private void PlayCore(CutsceneAsset asset, IReadOnlyDictionary<string, Entity> roles, IReadOnlyDictionary<string, float> parameters)
    {
        // One transition with the end of the play this one replaces.
        BeginTransition();
        try
        {
            StartPlay(asset, roles, parameters);
        }
        finally
        {
            EndTransition();
        }
    }

    private void StartPlay(CutsceneAsset asset, IReadOnlyDictionary<string, Entity> roles, IReadOnlyDictionary<string, float> parameters)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (IsReleased)
        {
            throw new InvalidOperationException("This CutsceneDirector was released by its world and cannot play.");
        }

        if (IsPlaying || IsFailureAwaitingEnd)
        {
            int tokenBeforeStop = _playToken;
            Stop();
            if (tokenBeforeStop != _playToken)
            {
                // An Ended handler re-entered Play while the previous play was being stopped: that newer play stands.
                return;
            }
        }

        _currentAsset = asset;
        _playToken++;
        PlayElapsedSeconds = 0d;
        PlayElapsedFrames = 0;
        _endRaised = true;
        ResetActiveActionDebug();
        _roleBindings.Clear();
        _playParameters.Clear();
        _rolePoses.Clear();
        ClearSignals();
        // Copied first, so that the check below reads the bindings the actions will read: role names compare ordinally,
        // whatever the comparer of the caller's dictionary.
        if (roles != null)
        {
            foreach (KeyValuePair<string, Entity> binding in roles)
            {
                _roleBindings[binding.Key] = binding.Value;
            }
        }

        if (parameters != null)
        {
            foreach (KeyValuePair<string, float> parameter in parameters)
            {
                _playParameters[parameter.Key] = parameter.Value;
            }
        }

        _lastValidation = asset.Validate();
        ReportUnboundRoles(asset);
        ReportMissingParameters(asset);
        if (_manualCoroutines != null && asset.RootAction != null)
        {
            ReportWorldTimeActions(asset, asset.RootAction, "root_action");
        }

        if (!_lastValidation.IsValid)
        {
            _roleBindings.Clear();
            _playParameters.Clear();
            _rolePoses.Clear();
            _activeHandle = CoroutineHandle.Invalid;
            _state = CutsceneRuntimeState.Invalid;
            return;
        }

        RecordRolePoses();
        PlayRandomSeed = RandomSeed ?? Random.Shared.Next();
        _randomDraws = CutsceneRandomDraws.Create(asset.RootAction, PlayRandomSeed);

        _state = CutsceneRuntimeState.Playing;
        _endRaised = false;
        _startNumber = ++_world.RuntimeSystems.StartedCutsceneCount;
        _renderDetachPending = false;
        _renderRefusedRoots.Clear();
        // A play started during a step runs from the next step (ADR-0306 P3), even on a manager that runs the coroutines
        // started during its update.
        _activeHandle = Coroutines.StartCoroutineOnNextUpdate(RunAsset(asset, _playToken), this, $"Cutscene:{asset.Name}");
    }

    public void Stop()
    {
        bool failureAwaitingEnd = IsFailureAwaitingEnd;
        if (!_activeHandle.IsValid && _state != CutsceneRuntimeState.Playing && !failureAwaitingEnd && !_world.RuntimeSystems.CharacterMotion.HasRequestsFor(this))
        {
            return;
        }

        // A failed play keeps the reason of its failure in the debug state; a stopped one is cancelled.
        StopOwnedWork(failureAwaitingEnd ? _activeActionStopReason : "Cancelled");
        _activeHandle = CoroutineHandle.Invalid;
        if (!failureAwaitingEnd)
        {
            _state = CutsceneRuntimeState.Stopped;
        }

        // A failed play torn down before it unwound still owes its Ended, and it is Failed, not Stopped.
        RaiseEnded(_state);
    }

    public CutsceneDebugSnapshot GetDebugSnapshot()
    {
        return new CutsceneDebugSnapshot(
            _state,
            _currentAsset?.AssetId ?? Guid.Empty,
            _currentAsset?.Name,
            _currentAsset?.FileName,
            _activeHandle,
            CopyValidationMessages(),
                GetActiveCutsceneCoroutines(),
                _activeActionType,
                _activeActionEntityName,
                _activeActionDestination,
                _activeActionState,
                _activeActionStopReason,
                _activeActionSignalName);
    }

    public override string ToString()
    {
        return nameof(CutsceneDirector);
    }

    private IEnumerator RunAsset(CutsceneAsset asset, int playToken)
    {
        yield return CutsceneActionCoroutineFactory.Create(asset.RootAction!, _world, this, playToken);

        if (playToken != _playToken)
        {
            // A newer play owns the director state now (started from an Ended handler).
            yield break;
        }

        _activeHandle = CoroutineHandle.Invalid;
        if (_state == CutsceneRuntimeState.Playing)
        {
            _state = CutsceneRuntimeState.Completed;
        }
        else if (_state == CutsceneRuntimeState.Failed)
        {
            // A parallel branch started after the failing one may still run: nothing of a failed play outlives its end.
            StopOwnedWork(_activeActionStopReason);
        }

        RaiseEnded(_state);
    }

    /// <summary>The entity bound to the role by the play in progress, or null when none is bound (or no play holds bindings).</summary>
    internal Entity GetBoundEntity(string roleName)
        => _roleBindings.TryGetValue(roleName, out Entity entity) ? entity : null;

    /// <summary>
    /// Draws the child a RandomChoice of the play plays (ADR-0544); -1 when it has none. False when the play is over or was
    /// replaced, by a handler of <see cref="ActionStarted"/> for example: the draws of the new play are left alone.
    /// </summary>
    internal bool TryDrawBranch(RandomChoiceCutsceneActionData choice, int playToken, out int branch)
    {
        branch = -1;
        if (IsPlayAborted(playToken))
        {
            return false;
        }

        branch = (_randomDraws ??= CutsceneRandomDraws.Create(choice, PlayRandomSeed)).NextBranch(choice);
        return true;
    }

    /// <summary>
    /// Draws the seconds a Wait or an At of the play lasts (ADR-0544). False when it draws and the play is over or was replaced,
    /// as for <see cref="TryDrawBranch"/>.
    /// </summary>
    internal bool TryDrawSeconds(CutsceneActionData action, float seconds, float randomExtraSeconds, int playToken, out float drawnSeconds)
    {
        drawnSeconds = seconds;
        if (randomExtraSeconds <= 0f)
        {
            return true;
        }

        if (IsPlayAborted(playToken))
        {
            return false;
        }

        drawnSeconds = (_randomDraws ??= CutsceneRandomDraws.Create(action, PlayRandomSeed)).NextSeconds(action, seconds, randomExtraSeconds);
        return true;
    }

    /// <summary>
    /// Draws the seed of the effect a PlayEffect of the play starts, for an effect that asks for a new one (ADR-0416, ADR-0544).
    /// False when the play is over or was replaced, as for <see cref="TryDrawBranch"/>.
    /// </summary>
    internal bool TryDrawEffectSeed(PlayEffectCutsceneActionData action, int playToken, out uint seed)
    {
        seed = 0u;
        if (IsPlayAborted(playToken))
        {
            return false;
        }

        seed = (_randomDraws ??= CutsceneRandomDraws.Create(action, PlayRandomSeed)).NextEffectSeed(action);
        return true;
    }

    /// <summary>The name of the cutscene in progress, for messages.</summary>
    internal string CurrentCutsceneName => _currentAsset?.Name;

    /// <summary>The value of the play parameter given by the play in progress, false when it gave none under that name.</summary>
    internal bool TryGetPlayParameter(string parameterName, out float value)
        => _playParameters.TryGetValue(parameterName, out value);

    /// <summary>
    /// The local pose the root component of the entity bound to the role had when the play started, false when the play bound
    /// no entity with a root component under that role. Read by RestoreTransform (ADR-0303).
    /// </summary>
    internal bool TryGetRolePose(string roleName, out Vector3 localPosition, out Quaternion localOrientation)
    {
        if (_rolePoses.TryGetValue(roleName, out RolePose pose))
        {
            localPosition = pose.LocalPosition;
            localOrientation = pose.LocalOrientation;
            return true;
        }

        localPosition = Vector3.Zero;
        localOrientation = Quaternion.Identity;
        return false;
    }

    /// <summary>
    /// Records the local pose (relative to the parent, never the world one) of the root component of each bound entity, for
    /// RestoreTransform. Called once per valid play, after the bindings are copied and before anything runs, in the kept
    /// dictionary: nothing is allocated once it has grown to the number of roles the game binds.
    /// </summary>
    private void RecordRolePoses()
    {
        foreach (KeyValuePair<string, Entity> binding in _roleBindings)
        {
            SceneComponent root = binding.Value?.RootComponent;
            if (root != null)
            {
                _rolePoses[binding.Key] = new RolePose(root.LocalPosition, root.LocalOrientation);
            }
        }
    }

    /// <summary>The local pose of a root component, recorded when a play starts.</summary>
    private readonly record struct RolePose(Vector3 LocalPosition, Quaternion LocalOrientation);

    /// <summary>Makes the play invalid, with a message that names the role, for each declared role without an entity.</summary>
    private void ReportUnboundRoles(CutsceneAsset asset)
    {
        for (int index = 0; index < asset.Roles.Count; index++)
        {
            string roleName = asset.Roles[index];
            if (roleName == null || !_roleBindings.TryGetValue(roleName, out Entity entity) || entity == null)
            {
                _lastValidation.AddError($"roles[{index}]", $"Role '{roleName}' of cutscene '{asset.Name}' is not bound to an entity.");
            }
        }
    }

    /// <summary>
    /// Makes the play invalid, with a message that names the parameter and the cutscene, for each action that reads a play
    /// parameter the play did not supply. The validator does not know the parameters of a play, so this is checked here, on
    /// the ordinal copy the actions will read.
    /// </summary>
    private void ReportMissingParameters(CutsceneAsset asset)
    {
        if (asset.RootAction != null)
        {
            ReportMissingParameters(asset, asset.RootAction, "root_action");
        }
    }

    private void ReportMissingShotParameters(CutsceneAsset asset, CameraShotPointData point, string path)
    {
        if (point == null)
        {
            return;
        }

        ReportMissingShotParameter(asset, point.OffsetTurnParameter, path);
        for (int index = 0; index < point.OffsetScaleParameters.Count; index++)
        {
            ReportMissingShotParameter(asset, point.OffsetScaleParameters[index], path);
        }

        for (int index = 0; index < point.OffsetAddParameters.Count; index++)
        {
            ReportMissingShotParameter(asset, point.OffsetAddParameters[index], path);
        }
    }

    private void ReportMissingShotParameter(CutsceneAsset asset, string parameterName, string path)
    {
        if (!string.IsNullOrEmpty(parameterName) && !_playParameters.ContainsKey(parameterName))
        {
            _lastValidation.AddError(path, $"Play parameter '{parameterName}' of cutscene '{asset.Name}' is not supplied, and {CutsceneActionTypes.CameraShot} reads it.");
        }
    }

    private void ReportMissingParameters(CutsceneAsset asset, CutsceneActionData action, string path)
    {
        string parameterName = CutscenePlayParameters.GetParameterReference(action);
        if (parameterName != null && !_playParameters.ContainsKey(parameterName))
        {
            _lastValidation.AddError(path, $"Play parameter '{parameterName}' of cutscene '{asset.Name}' is not supplied, and {action.Type} reads it.");
        }

        foreach (string trackParameter in CutscenePlayParameters.GetTrackParameterReferences(action))
        {
            if (!_playParameters.ContainsKey(trackParameter))
            {
                _lastValidation.AddError(path, $"Play parameter '{trackParameter}' of cutscene '{asset.Name}' is not supplied, and {action.Type} reads it.");
            }
        }

        if (action is CameraShotCutsceneActionData cameraShot)
        {
            ReportMissingShotParameters(asset, cameraShot.Eye, path);
            ReportMissingShotParameters(asset, cameraShot.Focus, path);
        }

        List<CutsceneActionData> children = CutsceneValidator.GetChildren(action);

        if (children == null)
        {
            return;
        }

        for (int index = 0; index < children.Count; index++)
        {
            if (children[index] != null)
            {
                ReportMissingParameters(asset, children[index], $"{path}.actions[{index}]");
            }
        }
    }

    /// <summary>
    /// Why an action cannot run on a game-driven clock (ADR-0304 P4), or null when it can: its effect follows the world's
    /// time or the world's frames, which the director's steps do not drive. PlaySound, StopSound, PlayMusic and StopMusic only
    /// start something at a step and are allowed; FadeMusic follows the steps of the director. PlayCameraTrack is allowed: the
    /// director poses its track at each step (ADR-0352), and so is FadeScreen (ADR-0434). StartCameraTrack is not: the track it starts outlives the cutscene.
    /// </summary>
    internal static string GetWorldTimeReason(CutsceneActionData action) => action switch
    {
        MoveToCutsceneActionData => "the character motion system moves the entity on the world's updates",
        NavigateToCutsceneActionData => "the navigation agent moves the entity on the world's updates",
        PlayVideoCutsceneActionData => "a video plays on its own time",
        PlayVideoSpriteCutsceneActionData => "a video plays on its own time",
        StartVideoSpriteCutsceneActionData => "a video plays on its own time",
        StartCameraTrackCutsceneActionData => "the camera track outlives the cutscene, so only the world's updates, not the steps of the director, would advance it",
        MoveSpriteCutsceneActionData => "the sprite moves on the world's updates",
        TintSpriteCutsceneActionData => "the sprite is tinted on the world's updates",
        ScrollLayerCutsceneActionData { Duration: > 0f } => "the speed of the layer changes on the world's updates",
        ExitOnInputCutsceneActionData => "input is read on the world's frames",
        PlayClipCutsceneActionData { FadeSeconds: > 0f } => "a cross-fade of clips advances on the world's updates",
        _ => null,
    };

    private void ReportWorldTimeActions(CutsceneAsset asset, CutsceneActionData action, string path)
    {
        string reason = GetWorldTimeReason(action);
        if (reason != null)
        {
            _lastValidation.AddError(path, $"{action.Type} of cutscene '{asset.Name}' cannot play on a game-driven clock: {reason} (it follows the world's time).");
        }

        List<CutsceneActionData> children = CutsceneValidator.GetChildren(action);

        if (children == null)
        {
            return;
        }

        for (int index = 0; index < children.Count; index++)
        {
            if (children[index] != null)
            {
                ReportWorldTimeActions(asset, children[index], $"{path}.actions[{index}]");
            }
        }
    }

    /// <summary>
    /// Starts the watch of an ExitOnInput action for the rest of the play, in place of the one in progress. A superseded
    /// or failed play arms nothing.
    /// </summary>
    internal void ArmInputWatch(CutsceneInputWatch watch, int playToken)
    {
        ArgumentNullException.ThrowIfNull(watch);

        if (IsPlayAborted(playToken))
        {
            return;
        }

        StopInputWatch();
        _inputWatchHandle = Coroutines.StartCoroutine(watch.Run(), this, "CutsceneInputWatch");
    }

    /// <summary>Stops the watch, if any. Called before every Ended, so that no watch survives its play.</summary>
    private void StopInputWatch()
    {
        if (_inputWatchHandle.IsValid)
        {
            Coroutines.StopCoroutine(_inputWatchHandle);
            _inputWatchHandle = CoroutineHandle.Invalid;
        }
    }

    private void StopOwnedWork(string navigationStopReason)
    {
        // Stopping the coroutines runs their finally blocks, which forget the fades and the agents of their actions: what
        // the end of the play still owes them is done first (ADR-0586).
        FinishSteppedScreenFades();
        CancelActiveNavigationAgents(navigationStopReason);
        Coroutines.StopAllCoroutines(this);
        _world.RuntimeSystems.CharacterMotion.CancelOwner(this);
    }

    private void RaiseEnded(CutsceneRuntimeState state)
    {
        if (_endRaised)
        {
            return;
        }

        _endRaised = true;
        BeginTransition();
        try
        {
            EndPlay(state);
        }
        finally
        {
            EndTransition();
        }
    }

    private void EndPlay(CutsceneRuntimeState state)
    {
        StopInputWatch();
        FinishParticleRamps();
        if (IsReleased)
        {
            DetachRenderAttachedRoots();
        }
        else
        {
            _renderDetachPending = true;
        }

        // The bindings, the parameters, the recorded poses and the signals end with their play, before a handler can start the
        // next one with its own.
        // So do the camera tracks it drives: nothing of a stopped or ended play poses the camera (the coroutines of those plays
        // give the tracks back as they finish).
        for (int index = 0; index < _drivenCameraTracks.Count; index++)
        {
            var driven = _drivenCameraTracks[index];
            if (driven.PlayToken == _playToken && driven.Track.PlayGeneration == driven.Generation)
            {
                driven.Track.ReleaseRenderSource();
            }
        }

        _drivenCameraTracks.Clear();
        if (state == CutsceneRuntimeState.Completed && _cameraShots.Count > 0)
        {
            // The last pose of a play that completed: the actions of its last step are done, and a play that an Ended handler
            // starts next would not pose it. A stopped or failed play poses nothing more.
            PoseCameraShots(ShotDelta);
        }

        EndCameraShots();
        StopPlayEffects(state);
        ReleaseGroupTints(state);
        ReleaseGroupHides(state);
        FinishSteppedScreenFades();
        RestoreAnimatedTransforms();
        ReleasePictures(state);
        EndCameraShakes(state);
        _heldSounds.StopAll(letFadesFinish: state == CutsceneRuntimeState.Completed);
        _roleBindings.Clear();
        _playParameters.Clear();
        _rolePoses.Clear();
        ClearSignals();

        // Last, with the asset read before: a handler of a box that closes may start the next play.
        CutsceneAsset asset = _currentAsset;
        _dialogueBoxes.CloseAll();
        EventHandler<CutsceneEndedEventArgs> handler = Ended;
        if (handler == null)
        {
            return;
        }

        try
        {
            handler(this, new CutsceneEndedEventArgs(state, asset));
        }
        catch (Exception exception)
        {
            // Treated like an exception thrown by a coroutine: logged with its context, so that Stop, a replacing Play
            // and World.Clear always finish their work.
            Logs.WriteException(new Exception($"A handler of CutsceneDirector.Ended threw for cutscene '{asset?.Name}' ({state}).", exception));
            if (_world.RuntimeSystems.CoroutineManager.ThrowCoroutineExceptionsInDebug)
            {
                throw;
            }
        }
    }

    private bool IsFailureAwaitingEnd => _state == CutsceneRuntimeState.Failed && !_endRaised;

    /// <summary>The identifier of the current play, read by the world before its coroutine update.</summary>
    internal int PlayToken => _playToken;

    /// <summary>
    /// The value of <see cref="PlayToken"/> that the world noted at the start of its update, for an extra director (ADR-0302):
    /// each director keeps its own, so that a director created or released during the update shifts no one else's.
    /// </summary>
    internal int PreUpdateToken { get; set; }

    /// <summary>True once the world released this extra director: it is stopped, and it takes no new play.</summary>
    internal bool IsReleased { get; set; }

    /// <summary>
    /// Starts a camera track this director poses at each of its steps (ADR-0352), for a PlayCameraTrack action of the play
    /// identified by <paramref name="playToken"/>: the first picture is posed at the end of this very step, by
    /// <see cref="Step"/>. A track that cannot start (see <see cref="CameraTrackComponent"/>) is not kept: it is already ended.
    /// </summary>
    internal void PlayDrivenCameraTrack(CameraTrackComponent track, AssetHandle<CameraTrackAsset> given, ICameraTrackFollowSource follow, int playToken)
    {
        if (_manualCoroutines == null)
        {
            throw new InvalidOperationException("Only a director on a game-driven clock (WorldRuntimeSystems.CreateCutsceneDirector(int)) poses camera tracks at its steps.");
        }

        track.PlayDriven(given, follow);
        if (track.IsPlaying)
        {
            _drivenCameraTracks.Add(new DrivenCameraTrack(track, track.PlayGeneration, playToken, PlayElapsedFrames));
            HoldPicture(track, playToken, endsWithPlay: true);
        }
    }

    /// <summary>
    /// The phase of <see cref="Step"/> that poses the camera tracks this director drives (ADR-0352 P1): after the update of the
    /// coroutines, so after every PlayClip and MoveBy of the step, and before the play clock counts the step. A track whose
    /// play ended, was stopped or taken over by another play, whose entity left the world, or whose director play stopped or
    /// was replaced, is dropped without a pose. Allocates nothing.
    /// </summary>
    private void PoseDrivenCameraTracks()
    {
        int kept = 0;
        for (int index = 0; index < _drivenCameraTracks.Count; index++)
        {
            DrivenCameraTrack driven = _drivenCameraTracks[index];
            CameraTrackComponent track = driven.Track;
            if (!IsPlayingToken(driven.PlayToken) || !track.IsPlaying || track.PlayGeneration != driven.Generation)
            {
                continue;
            }

            long step = PlayElapsedFrames - driven.StartFrame;
            track.PoseDriven(step, StepsPerSecond);
            if (step == 0)
            {
                // The start of a piece is a cut: drawn interpolated, the camera does not travel from its previous place.
                track.ResetRenderInterpolation(_renderInterpolationClock);
            }

            if (track.IsPlaying)
            {
                _drivenCameraTracks[kept++] = driven;
            }
        }

        _drivenCameraTracks.RemoveRange(kept, _drivenCameraTracks.Count - kept);
    }

    // A camera whose picture follows an entity, held up to the end of the play, and the track of the play that last posed it.
    private readonly record struct HeldPicture(PictureFollowCameraComponent Picture, CameraTrackComponent Track, int Generation);

    /// <summary>
    /// Holds the picture of the camera of a track that just started, up to the end of the play (ADR-0609 D6): between two tracks the
    /// picture stays the one of the last key. With <paramref name="endsWithPlay"/>, the track does not outlive the play. Does nothing
    /// for a track that did not start, or a camera whose picture follows nothing.
    /// </summary>
    internal void HoldPicture(CameraTrackComponent track, int playToken, bool endsWithPlay)
    {
        if (track.IsPlaying)
        {
            HoldPicture(track.Owner?.GetComponent<PerspectiveCameraComponent>(), endsWithPlay ? track : null, playToken);
        }
    }

    private void HoldPicture(PerspectiveCameraComponent camera, CameraTrackComponent track, int playToken)
    {
        if (_endRaised || !IsPlayingToken(playToken) || PictureFollowCameraComponent.Of(camera) is not { } picture)
        {
            return;
        }

        var held = new HeldPicture(picture, track, track?.PlayGeneration ?? 0);
        for (int index = 0; index < _heldPictures.Count; index++)
        {
            if (ReferenceEquals(_heldPictures[index].Picture, picture))
            {
                _heldPictures[index] = held;
                return;
            }
        }

        _heldPictures.Add(held);
        picture.HoldPicture(this);
    }

    // Before Ended, so that a handler finds the pose of before the play and may write another one.
    private void ReleasePictures(CutsceneRuntimeState state)
    {
        for (int index = 0; index < _heldPictures.Count; index++)
        {
            HeldPicture held = _heldPictures[index];
            if (held.Track is { IsPlaying: true } track && track.PlayGeneration == held.Generation)
            {
                // A play stopped by one of its own actions ends before its coroutine stops the track.
                track.Stop();
            }

            if (held.Picture.ReleasePicture(this, drawsToItsEnd: state == CutsceneRuntimeState.Completed))
            {
                _givenBackPictures.Add(held.Picture);
            }
        }

        _heldPictures.Clear();
    }

    private void BeginTransition()
    {
        if (_transitionDepth++ == 0)
        {
            _startedBeforeTransition = _world.RuntimeSystems.StartedCutsceneCount;
        }
    }

    /// <summary>
    /// Once a play ended and its handlers ran, a picture it gave back goes to the cutscene they started, when that one frames the same
    /// camera (ADR-0609 D6): the view of the game is not shown between the two.
    /// </summary>
    private void EndTransition()
    {
        if (--_transitionDepth > 0)
        {
            return;
        }

        for (int index = 0; index < _givenBackPictures.Count; index++)
        {
            _world.RuntimeSystems.PassPictureOn(_givenBackPictures[index], _startedBeforeTransition);
        }

        _givenBackPictures.Clear();
    }

    /// <summary>
    /// Holds a picture another play just gave back up to the end of the play in progress, when it started after the first
    /// <paramref name="startedBefore"/> cutscenes and one of its actions frames the camera, even later.
    /// </summary>
    internal void TakePictureOn(PictureFollowCameraComponent picture, long startedBefore)
    {
        if (_state != CutsceneRuntimeState.Playing || _endRaised || _startNumber <= startedBefore || !Frames(_currentAsset.RootAction, picture.Owner))
        {
            return;
        }

        for (int index = 0; index < _heldPictures.Count; index++)
        {
            if (ReferenceEquals(_heldPictures[index].Picture, picture))
            {
                return;
            }
        }

        _heldPictures.Add(new HeldPicture(picture, null, 0));
        picture.TakePictureBack(this);
    }

    private bool Frames(CutsceneActionData action, Entity camera)
    {
        string name = action switch
        {
            PlayCameraTrackCutsceneActionData track => track.EntityName,
            StartCameraTrackCutsceneActionData track => track.EntityName,
            CameraShotCutsceneActionData shot => shot.EntityName,
            _ => null,
        };
        if (name != null)
        {
            return ReferenceEquals(CutsceneActionCoroutineFactory.ResolveEntity(_world, this, name), camera);
        }

        List<CutsceneActionData> children = CutsceneValidator.GetChildren(action);
        for (int index = 0; index < children?.Count; index++)
        {
            if (Frames(children[index], camera))
            {
                return true;
            }
        }

        return false;
    }

    private float ShotDelta => IsManualClock ? 1f / StepsPerSecond : _lastShotDelta;

    /// <summary>
    /// Starts the points of a camera shot (ADR-0355) for the action of the play identified by <paramref name="playToken"/>: they
    /// replace the live points of the camera, starting from their values at this step, or join the shot of the camera. A track
    /// that plays on the camera is stopped (P8); a later play of a track on it ends the shot.
    /// </summary>
    internal void StartCameraShot(PerspectiveCameraComponent camera, CameraTrackComponent track, CameraShotPointState eye, CameraShotPointState focus, int playToken)
    {
        // Before the track stops: the camera is not given back in between.
        HoldPicture(camera, null, playToken);
        if (track != null && track.IsPlaying)
        {
            track.Stop();
        }

        // A naturally ended track can still present its final interval, but a shot takes the camera immediately.
        camera.SetTrackRenderSource(null);

        CameraShotRuntime shot = null;
        for (int index = 0; index < _cameraShots.Count; index++)
        {
            CameraShotRuntime candidate = _cameraShots[index];
            if (!ReferenceEquals(candidate.Camera, camera))
            {
                continue;
            }

            if (candidate.PlayToken == playToken && candidate.OwnsCamera)
            {
                shot = candidate;
            }
            else
            {
                candidate.Kill();
                _cameraShots.RemoveAt(index);
            }

            break;
        }

        if (shot == null)
        {
            shot = new CameraShotRuntime(camera, track, playToken);
            _cameraShots.Add(shot);
        }

        shot.Install(eye, focus, camera, this, _shotTick + 1, ShotDelta);
    }

    /// <summary>
    /// True when the camera has a live shot of the play <paramref name="playToken"/> with a focus point (ADR-0387 P1): the
    /// centre a new relative eye of that play turns around.
    /// </summary>
    internal bool HasLiveCameraShotFocus(PerspectiveCameraComponent camera, int playToken)
    {
        for (int index = 0; index < _cameraShots.Count; index++)
        {
            CameraShotRuntime shot = _cameraShots[index];
            if (ReferenceEquals(shot.Camera, camera))
            {
                return shot.PlayToken == playToken && shot.OwnsCamera && shot.Focus != null;
            }
        }

        return false;
    }

    internal CasaEngine.Framework.Scene.Interpolation.RenderInterpolationClock RenderClock => _renderInterpolationClock;

    /// <summary>
    /// The phase that poses the camera shots (ADR-0355 P7): at the end of <see cref="Step"/> after the camera tracks, and for a
    /// director the world advances at the end of the update of the world, by <c>WorldRuntimeSystems.PoseCameraShots</c>. A shot
    /// whose play ended, was stopped or replaced, whose camera left the world, or that a camera track took over, is dropped
    /// without a pose. Allocates nothing.
    /// </summary>
    internal void PoseCameraShots(float delta)
    {
        if (_cameraShots.Count == 0)
        {
            return;
        }

        _lastShotDelta = delta;
        long tick = ++_shotTick;
        Vector3 up = CutsceneActionCoroutineFactory.ResolveUp(_world);
        string cutsceneName = _currentAsset?.Name;
        int kept = 0;
        for (int index = 0; index < _cameraShots.Count; index++)
        {
            CameraShotRuntime shot = _cameraShots[index];
            bool playing = shot.PlayToken == _playToken && _state is CutsceneRuntimeState.Playing or CutsceneRuntimeState.Completed;
            if (!playing || !shot.OwnsCamera || !CutsceneActionCoroutineFactory.IsEntityInWorld(_world, shot.Camera.Owner))
            {
                shot.Kill();
                continue;
            }

            if (shot.Pose(this, tick, delta, up, cutsceneName))
            {
                // A cut is a cut for the scenery that gives way to the camera (ADR-0394 D11), with or without a clock.
                shot.Camera.NoteCut();
                if (_renderInterpolationClock != null && ReferenceEquals(shot.Camera.RenderInterpolationClock, _renderInterpolationClock))
                {
                    // A cut is drawn as a cut: the camera does not travel from its previous place.
                    shot.Camera.ResetTransformInterpolation();
                }
            }

            _cameraShots[kept++] = shot;
        }

        _cameraShots.RemoveRange(kept, _cameraShots.Count - kept);
    }

    /// <summary>
    /// The phase that advances the visual effects (ADR-0351 P8), after the camera shots: at the end of <see cref="Step"/> on a
    /// game-driven clock, one step for each effect, and for a director the world advances at the end of the update of the world,
    /// by <c>WorldRuntimeSystems.PoseCameraShots</c>, by the time of that update. An effect started during the coroutines of the
    /// step shows its first picture after that step and its second one after the next (P5). Effects that ended leave the list.
    /// Allocates nothing.
    /// </summary>
    internal void AdvanceEffects(float delta)
    {
        if (_effects.Count == 0)
        {
            return;
        }

        int kept = 0;
        for (int index = 0; index < _effects.Count; index++)
        {
            VisualEffectRuntime effect = _effects[index];
            if (effect.SkipNextAdvance)
            {
                effect.SkipNextAdvance = false;
            }
            else if (_manualCoroutines != null)
            {
                effect.AdvanceStep();
            }
            else
            {
                effect.Advance(delta);
            }

            if (!effect.IsEnded)
            {
                _effects[kept++] = effect;
            }
        }

        _effects.RemoveRange(kept, _effects.Count - kept);
    }

    /// <summary>
    /// Plays a visual effect (ADR-0351 P7) that no cutscene owns: it advances with this director even when the director plays
    /// nothing, survives a new <see cref="Play(CutsceneAsset)"/> and the end of the play, and ends at its duration or by
    /// <see cref="StopEffect"/> or <see cref="StopEffects"/>. On a director with a game-driven clock it shows its first picture
    /// at once and its next one at each <see cref="Step"/>, except that an effect started during a <see cref="Step"/> (by a
    /// handler of <see cref="Ended"/>, say) shows its second picture after the next step, not after the same one.
    /// </summary>
    /// <param name="asset">The effect to play. Its elements are built now; the asset is not kept once the effect ended.</param>
    /// <param name="anchor">The anchor of the elements that have none of their own; may be null when every one has its own.</param>
    /// <param name="roles">The entities the <c>$role</c> references of the effect and of its anchor name; copied. May be null.</param>
    /// <param name="parameters">The values of the parameters of the effect, and the play parameter <c>seed</c>; copied. May be null.</param>
    /// <returns>The identifier of the effect, positive; 0 when it could not start, the reason being logged and kept in <see cref="LastEffectFailure"/>.</returns>
    public int PlayEffect(
        VisualEffectAsset asset,
        EffectAnchorData anchor = null,
        IReadOnlyDictionary<string, Entity> roles = null,
        IReadOnlyDictionary<string, float> parameters = null)
    {
        ArgumentNullException.ThrowIfNull(asset);
        if (IsReleased)
        {
            throw new InvalidOperationException("This CutsceneDirector was released by its world and cannot play effects.");
        }

        VisualEffectRuntime effect = StartEffect(asset, anchor, roles, parameters, 0, CutsceneRandomDraws.GetEffectSeed(_randomSeed ?? Random.Shared.Next(), _startedEffectCount++), out string failure);
        if (effect == null)
        {
            LastEffectFailure = failure;
            Logs.WriteWarning($"Visual effect '{asset.Name}' does not start: {failure}");
            return 0;
        }

        LastEffectFailure = null;
        return effect.Id;
    }

    /// <summary>Why the last <see cref="PlayEffect(VisualEffectAsset, EffectAnchorData, IReadOnlyDictionary{string, Entity}, IReadOnlyDictionary{string, float})"/> did not start, or null when it started.</summary>
    public string LastEffectFailure { get; private set; }

    /// <summary>The number of visual effects this director advances, the ones of the play included.</summary>
    public int EffectCount => _effects.Count;

    /// <summary>The effect <paramref name="effectId"/> this director advances, or null.</summary>
    internal VisualEffectRuntime FindEffect(int effectId)
    {
        for (int index = 0; index < _effects.Count; index++)
        {
            if (_effects[index].Id == effectId)
            {
                return _effects[index];
            }
        }

        return null;
    }

    /// <summary>True while the effect <paramref name="effectId"/> plays on this director.</summary>
    public bool IsEffectPlaying(int effectId)
    {
        for (int index = 0; index < _effects.Count; index++)
        {
            if (_effects[index].Id == effectId && !_effects[index].IsEnded)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Stops the effect <paramref name="effectId"/> now (see <see cref="VisualEffectRuntime.Stop"/>); does nothing for an id that is
    /// not playing. The elements of that effect still drawn after the end of their logic (ADR-0378) are removed at once too.
    /// </summary>
    public void StopEffect(int effectId)
    {
        ReleaseDrawnEndedElementsOf(effectId, playToken: 0);
        for (int index = 0; index < _effects.Count; index++)
        {
            VisualEffectRuntime effect = _effects[index];
            if (effect.Id == effectId)
            {
                _effects.RemoveAt(index);
                effect.Stop();
                return;
            }
        }
    }

    /// <summary>
    /// Stops every effect of this director now, the ones of the play and the others, and removes at once the elements still
    /// drawn after the end of their logic (ADR-0378).
    /// </summary>
    public void StopEffects()
    {
        while (_effects.Count > 0)
        {
            VisualEffectRuntime effect = _effects[^1];
            _effects.RemoveAt(_effects.Count - 1);
            effect.Stop();
        }

        for (int index = _drawnEndedElements.Count - 1; index >= 0; index--)
        {
            _drawnEndedElements[index].Release();
        }

        _drawnEndedElements.Clear();
    }

    /// <summary>The number of mesh and particles elements kept after the end of their logic until their last step was drawn (ADR-0378).</summary>
    internal int DrawnEndedElementCount => _drawnEndedElements.Count;

    // ADR-0378: an element whose last step was drawn, or whose clock left the world, is released at the start of a step.
    private void ReleaseDrawnEndedElements()
    {
        int kept = 0;
        for (int index = 0; index < _drawnEndedElements.Count; index++)
        {
            EffectElementRenderState element = _drawnEndedElements[index];
            if (element.IsDrawnToItsEnd)
            {
                element.Release();
            }
            else
            {
                _drawnEndedElements[kept++] = element;
            }
        }

        _drawnEndedElements.RemoveRange(kept, _drawnEndedElements.Count - kept);
    }

    // Releases at once the waiting elements of the effect effectId or, when playToken is not 0, of every effect the play
    // playToken started. The elements an earlier completed play left waiting keep their deferred release (ADR-0378).
    private void ReleaseDrawnEndedElementsOf(int effectId, int playToken)
    {
        int kept = 0;
        for (int index = 0; index < _drawnEndedElements.Count; index++)
        {
            EffectElementRenderState element = _drawnEndedElements[index];
            // The tint of a TintGroup action and the hide of a SetVisible have no effect: only a completed play leaves one here.
            bool matches = element.Effect != null && (playToken != 0 ? element.Effect.PlayToken == playToken : element.Effect.Id == effectId);
            if (matches)
            {
                element.Release();
            }
            else
            {
                _drawnEndedElements[kept++] = element;
            }
        }

        _drawnEndedElements.RemoveRange(kept, _drawnEndedElements.Count - kept);
    }

    /// <summary>Starts an effect for a <c>PlayEffect</c> action of the play identified by <paramref name="playToken"/>; it ends with that play.</summary>
    internal VisualEffectRuntime StartPlayEffect(VisualEffectAsset asset, EffectAnchorData anchor, int playToken, uint drawnSeed, out string failure)
        => StartEffect(asset, anchor, _roleBindings, _playParameters, playToken, drawnSeed, out failure);

    private VisualEffectRuntime StartEffect(
        VisualEffectAsset asset,
        EffectAnchorData anchor,
        IReadOnlyDictionary<string, Entity> roles,
        IReadOnlyDictionary<string, float> parameters,
        int playToken,
        uint drawnSeed,
        out string failure)
    {
        VisualEffectRuntime effect = VisualEffectRuntime.Start(
            _world,
            asset,
            anchor,
            roles,
            parameters,
            IsManualClock ? StepsPerSecond : 0,
            playToken,
            string.IsNullOrEmpty(asset.Name) ? asset.Id.ToString() : asset.Name,
            _renderInterpolationClock,
            IsManualClock ? _drawnEndedElements : null,
            CutsceneActionCoroutineFactory.GetScreenEffectService(_world, this),
            drawnSeed,
            out failure);
        if (effect == null)
        {
            return null;
        }

        if (effect.RenderClockElementCount > 0)
        {
            // Every element that may wait for its last drawn step has its place, so ending one allocates nothing (ADR-0378).
            int capacity = _drawnEndedElements.Count + effect.RenderClockElementCount;
            for (int index = 0; index < _effects.Count; index++)
            {
                capacity += _effects[index].RenderClockElementCount;
            }

            _drawnEndedElements.EnsureCapacity(capacity);
        }

        effect.Id = ++_nextEffectId;
        effect.SkipNextAdvance = _manualCoroutines != null && _isStepping && !_effectPhaseDone;
        _effects.Add(effect);
        return effect;
    }

    // The effects of the play that ends: nothing of a play outlives it, except that the elements a completed play leaves
    // drawn on a render clock are released once their last step was drawn (ADR-0378). A stopped or failed play removes its own at
    // once; the ones an earlier completed play left waiting keep their release. Called while _playToken is still the ending play.
    private void StopPlayEffects(CutsceneRuntimeState state)
    {
        bool completed = state == CutsceneRuntimeState.Completed;
        if (!completed)
        {
            ReleaseDrawnEndedElementsOf(effectId: 0, _playToken);
        }

        for (int index = _effects.Count - 1; index >= 0; index--)
        {
            VisualEffectRuntime effect = _effects[index];
            if (effect.PlayToken != 0)
            {
                _effects.RemoveAt(index);
                if (completed)
                {
                    effect.StopWithCompletedPlay();
                }
                else
                {
                    effect.Stop();
                }
            }
        }
    }

    /// <summary>
    /// The tint the play <paramref name="playToken"/> gives to <paramref name="group"/>, added at its first action with
    /// <paramref name="firstColor"/> and an amount of 0. False when that first action has no colour, or when the play is over.
    /// </summary>
    internal bool TryGetGroupTint(string group, Vector3? firstColor, int playToken, out CutsceneGroupTint tint)
    {
        tint = null;
        if (IsPlayAborted(playToken))
        {
            return false;
        }

        for (int index = 0; index < _groupTints.Count; index++)
        {
            if (string.Equals(_groupTints[index].Group, group, StringComparison.Ordinal))
            {
                tint = _groupTints[index];
                return true;
            }
        }

        if (firstColor is not { } color)
        {
            return false;
        }

        RenderGroupSystem groups = _world.RuntimeSystems.RenderGroups;
        if (!groups.HasMembers(group))
        {
            Logs.WriteWarning($"Cutscene '{_currentAsset?.Name}', TintGroup: no entity of the world is in the render group '{group}'.");
        }

        tint = new CutsceneGroupTint(groups, group, groups.AddTint(group, color, 0f, _renderInterpolationClock), color);
        _groupTints.Add(tint);
        return true;
    }

    /// <summary>
    /// Hides <paramref name="group"/> for the play <paramref name="playToken"/>, or ends that hide (ADR-0463 D6). The play holds one
    /// hide per group until it ends, so that what it shows again is drawn with its step. Showing a group the play did not hide does nothing.
    /// </summary>
    internal void SetGroupVisible(string group, bool visible, int playToken)
    {
        if (IsPlayAborted(playToken))
        {
            return;
        }

        RenderGroupSystem groups = _world.RuntimeSystems.RenderGroups;
        for (int index = 0; index < _groupHides.Count; index++)
        {
            if (string.Equals(_groupHides[index].Group, group, StringComparison.Ordinal))
            {
                groups.SetHidden(_groupHides[index].Handle, !visible);
                return;
            }
        }

        if (visible)
        {
            return;
        }

        if (!groups.HasMembers(group))
        {
            Logs.WriteWarning($"Cutscene '{_currentAsset?.Name}', SetVisible: no entity of the world is in the render group '{group}'.");
        }

        _groupHides.Add((group, groups.Hide(group, _renderInterpolationClock)));
    }

    /// <summary>Keeps a screen fade until it is over, so that the end of the play can finish it (ADR-0434 D5).</summary>
    internal void AddSteppedScreenFade(CutsceneSteppedScreenFade fade) => _steppedScreenFades.Add(fade);

    /// <summary>Forgets a screen fade that is over, or that the end of its play already finished.</summary>
    internal void RemoveSteppedScreenFade(CutsceneSteppedScreenFade fade) => _steppedScreenFades.Remove(fade);

    // A screen fade the play did not finish shows its target at once, before a replacing play poses anything: the ramp of the
    // world's director goes on to it in the same way.
    private void FinishSteppedScreenFades()
    {
        for (int index = 0; index < _steppedScreenFades.Count; index++)
        {
            _steppedScreenFades[index].Finish();
        }

        _steppedScreenFades.Clear();
    }

    /// <summary>Takes a parameter from the change in progress on it, which writes nothing more.</summary>
    internal void ReleaseParticleParameter(ParticleSystemComponent component, string parameter)
    {
        for (int index = _particleRamps.Count - 1; index >= 0; index--)
        {
            CutsceneParticleRamp ramp = _particleRamps[index];
            if (ramp.IsDone)
            {
                _particleRamps.RemoveAt(index);
            }
            else if (ReferenceEquals(ramp.Component, component) && string.Equals(ramp.Parameter, parameter, StringComparison.Ordinal))
            {
                ramp.IsDone = true;
                _particleRamps.RemoveAt(index);
            }
        }
    }

    internal CutsceneParticleRamp AddParticleRamp(ParticleSystemComponent component, string parameter, float to)
    {
        var ramp = new CutsceneParticleRamp(component, parameter, to);
        _particleRamps.Add(ramp);
        return ramp;
    }

    // A play that ends before a change is over, which is how a game skips a cutscene, gives the final value (ADR-0657).
    private void FinishParticleRamps()
    {
        for (int index = 0; index < _particleRamps.Count; index++)
        {
            _particleRamps[index].Finish();
        }

        _particleRamps.Clear();
    }

    /// <summary>Remembers an AnimateTransform that gives its start pose back: the end of its play does it if the action did not.</summary>
    internal void AddRestoredAnimation(CutsceneTransformAnimation animation) => _restoredAnimations.Add(animation);

    /// <summary>Gives back the pose of an AnimateTransform that is over; nothing when the end of its play already did.</summary>
    internal void RestoreAnimatedTransform(CutsceneTransformAnimation animation)
    {
        int index = _restoredAnimations.IndexOf(animation);
        if (index >= 0)
        {
            RestoreAnimatedTransformAt(index);
        }
    }

    // Before a replacing play reads or poses anything. The first one started found the start pose: it goes last and writes it.
    private void RestoreAnimatedTransforms()
    {
        for (int index = _restoredAnimations.Count - 1; index >= 0; index--)
        {
            RestoreAnimatedTransformAt(index);
        }
    }

    private void RestoreAnimatedTransformAt(int index)
    {
        CutsceneTransformAnimation animation = _restoredAnimations[index];
        _restoredAnimations.RemoveAt(index);
        CutsceneActionCoroutineFactory.RestoreAnimatedTransform(this, animation, _restoredAnimations, index);
    }

    /// <summary>A camera shake of the play: the instant of the play it started at.</summary>
    private readonly record struct PlayedCameraShake(CameraShakeHandle Handle, float Seconds, double StartSeconds, long StartFrame);

    /// <summary>Starts a camera shake for an action of the play in progress, on the clock the play is drawn with.</summary>
    internal void StartCameraShake(PerspectiveCameraComponent camera, in CameraShakeSettings settings)
    {
        CameraShakeHandle handle = _world.RuntimeSystems.CameraShakes.StartDriven(camera, in settings, _renderInterpolationClock);
        _cameraShakes.Add(new PlayedCameraShake(handle, settings.Seconds, PlayElapsedSeconds, PlayElapsedFrames));
    }

    // Before the clock of the play moves on, so that a shake is at the instant the coroutines of this step posed the rest at.
    // On a game-driven clock the instant comes from the step count, and the last step is the exact end.
    private void AdvanceCameraShakes()
    {
        int kept = 0;
        for (int index = 0; index < _cameraShakes.Count; index++)
        {
            PlayedCameraShake shake = _cameraShakes[index];
            double seconds = PlayElapsedSeconds - shake.StartSeconds;
            if (IsManualClock)
            {
                long steps = PlayElapsedFrames - shake.StartFrame;
                seconds = steps >= StepsFor(shake.Seconds) ? shake.Seconds : (double)steps / StepsPerSecond;
            }

            if (_world.RuntimeSystems.CameraShakes.SetTime(shake.Handle, seconds) && seconds < shake.Seconds)
            {
                _cameraShakes[kept++] = shake;
            }
        }

        _cameraShakes.RemoveRange(kept, _cameraShakes.Count - kept);
    }

    // The last step of a completed play on a render clock is still to be drawn; a stopped or failed play gives the view back at once.
    private void EndCameraShakes(CutsceneRuntimeState state)
    {
        for (int index = 0; index < _cameraShakes.Count; index++)
        {
            if (state == CutsceneRuntimeState.Completed)
            {
                _world.RuntimeSystems.CameraShakes.End(_cameraShakes[index].Handle);
            }
            else
            {
                _world.RuntimeSystems.CameraShakes.Stop(_cameraShakes[index].Handle);
            }
        }

        _cameraShakes.Clear();
    }

    // The tints of the play that ends. The last step of a completed play on a render clock is still to be drawn: its tints wait
    // like the elements of its effects (ADR-0378). Those of a stopped or failed play leave at once.
    private void ReleaseGroupTints(CutsceneRuntimeState state)
    {
        for (int index = 0; index < _groupTints.Count; index++)
        {
            RenderGroupTintHandle handle = _groupTints[index].Handle;
            if (state == CutsceneRuntimeState.Completed && handle.Contribution.Clock is { } clock)
            {
                var waiting = new EffectElementRenderState(_world, clock, null, null, null, null) { GroupTint = handle };
                waiting.MarkEnded();
                _drawnEndedElements.Add(waiting);
            }
            else
            {
                _world.RuntimeSystems.RenderGroups.RemoveTint(handle);
            }
        }

        _groupTints.Clear();
    }

    // The hides of the play that ends, by the same rule: the groups come back once the last step of a completed play was drawn.
    private void ReleaseGroupHides(CutsceneRuntimeState state)
    {
        for (int index = 0; index < _groupHides.Count; index++)
        {
            RenderGroupHideHandle handle = _groupHides[index].Handle;
            if (state == CutsceneRuntimeState.Completed && handle.IsValid && handle.Hold.Clock is { } clock)
            {
                var waiting = new EffectElementRenderState(_world, clock, null, null, null, null) { GroupHide = handle };
                waiting.MarkEnded();
                _drawnEndedElements.Add(waiting);
            }
            else
            {
                _world.RuntimeSystems.RenderGroups.Show(handle);
            }
        }

        _groupHides.Clear();
    }

    /// <summary>
    /// Holds a voice a named <c>PlaySound</c> of the play identified by <paramref name="playToken"/> just started (ADR-0419): it
    /// ends with that play. The voice of a play that already ended is stopped at once.
    /// </summary>
    internal void HoldSound(AudioService audioService, AudioVoiceHandle voice, string name, Entity entity, int playToken)
    {
        if (playToken != _playToken || _endRaised)
        {
            audioService.Stop(voice);
            return;
        }

        _heldSounds.Add(audioService, voice, name, entity);

        // A sound that starts while the time of the play is stopped waits for it, at its first sample.
        audioService.SetHeldByOwner(voice, IsTimeStopped);
    }

    /// <summary>
    /// True while the held sounds are silent (ADR-0419): the world sleeps, or the play follows the time of the world and that
    /// time is stopped. A held game-driven clock looks like a slow one, so the game pauses the audio service itself.
    /// </summary>
    private bool IsTimeStopped => _world.IsAsleep || (!IsManualClock && _world.RuntimeSystems.IsTimeStopped);

    /// <summary>Gives the held sounds the pause of the moment, computed again and not deduced from a change.</summary>
    internal void RefreshHeldSoundPause()
    {
        if (_heldSounds.Count > 0)
        {
            _heldSounds.SetPaused(IsTimeStopped);
        }
    }

    /// <summary>Stops the held sounds of that name for a StopSound action of the play identified by <paramref name="playToken"/>.</summary>
    internal void StopHeldSounds(string name, float fadeOutSeconds, int playToken)
    {
        if (playToken == _playToken && !_endRaised)
        {
            _heldSounds.Stop(name, fadeOutSeconds);
        }
    }

    /// <summary>The dialogue boxes of the play in progress (ADR-0569).</summary>
    internal CutsceneDialogueBoxes DialogueBoxes => _dialogueBoxes;

    /// <summary>The number of voices the play in progress holds, the ones that fade out included.</summary>
    internal int HeldSoundCount => _heldSounds.Count;

    /// <summary>
    /// The phase that follows the held sounds (ADR-0419): at the end of <see cref="Step"/> on a game-driven clock, and for a
    /// director the world advances at the end of the update of the world, by <c>WorldRuntimeSystems.PoseCameraShots</c>.
    /// Allocates nothing.
    /// </summary>
    internal void RefreshHeldSounds()
    {
        _heldSounds.Refresh();
        RefreshHeldSoundPause();
    }

    private void EndCameraShots()
    {
        for (int index = 0; index < _cameraShots.Count; index++)
        {
            _cameraShots[index].Kill();
        }

        _cameraShots.Clear();
    }

    /// <summary>A camera track played by this director: the play it started, and the step of the play it started on.</summary>
    private readonly record struct DrivenCameraTrack(CameraTrackComponent Track, int Generation, int PlayToken, long StartFrame);

    /// <summary>
    /// Advances the play clock after a coroutine update, only when the play running now is the one that was running
    /// before the update (a play started during it, by an Ended handler or ExitOnInput, starts at 0) and is still playing.
    /// </summary>
    internal void AdvancePlayClock(int playTokenBeforeUpdate, float deltaTime)
    {
        if (playTokenBeforeUpdate != _playToken || _state != CutsceneRuntimeState.Playing || _endRaised)
        {
            return;
        }

        AdvanceCameraShakes();
        PlayElapsedFrames++;
        if (_manualCoroutines != null)
        {
            // Computed from the step count, never accumulated, so that the time of a step never drifts (ADR-0304 D2).
            PlayElapsedSeconds = (double)PlayElapsedFrames / StepsPerSecond;
        }
        else
        {
            PlayElapsedSeconds += deltaTime;
        }
    }

    internal void RaiseEvent(EventCutsceneActionData action, int playToken)
    {
        CutsceneEventHandler handler = EventRaised;
        if (handler == null || IsPlayAborted(playToken) || _state != CutsceneRuntimeState.Playing)
        {
            return;
        }

        var notification = new CutsceneEventNotification(action.Name, action.Payload, action, PlayElapsedSeconds, PlayElapsedFrames);
        try
        {
            handler(in notification);
        }
        catch (Exception exception)
        {
            Logs.WriteException(new Exception($"A handler of CutsceneDirector.EventRaised threw for event '{action.Name}' of cutscene '{_currentAsset?.Name}'.", exception));
            if (_world.RuntimeSystems.CoroutineManager.ThrowCoroutineExceptionsInDebug)
            {
                throw;
            }
        }
    }

    internal void RaiseActionStarted(CutsceneActionData action, int playToken)
        => RaiseActionNotification(ActionStarted, action, playToken);

    internal void RaiseActionEnded(CutsceneActionData action, int playToken)
        => RaiseActionNotification(ActionEnded, action, playToken);

    private void RaiseActionNotification(CutsceneActionNotificationHandler handler, CutsceneActionData action, int playToken)
    {
        if (handler == null || IsPlayAborted(playToken) || _state != CutsceneRuntimeState.Playing)
        {
            return;
        }

        var notification = new CutsceneActionNotification(action, PlayElapsedSeconds, PlayElapsedFrames);
        try
        {
            handler(in notification);
        }
        catch (Exception exception)
        {
            Logs.WriteException(new Exception($"A handler of a CutsceneDirector action notification threw for cutscene '{_currentAsset?.Name}'.", exception));
            if (_world.RuntimeSystems.CoroutineManager.ThrowCoroutineExceptionsInDebug)
            {
                throw;
            }
        }
    }

    /// <summary>True once the play identified by <paramref name="playToken"/> failed, was stopped or was superseded by a newer play.</summary>
    internal bool IsPlayAborted(int playToken) => playToken != _playToken || _state is CutsceneRuntimeState.Failed or CutsceneRuntimeState.Stopped;

    /// <summary>True while the play identified by <paramref name="playToken"/> is the one playing (not completed, failed, stopped or superseded).</summary>
    internal bool IsPlayingToken(int playToken) => playToken == _playToken && _state == CutsceneRuntimeState.Playing;

    internal void BeginNavigationAction(NavigateToCutsceneActionData action, NavigationAgentComponent navigationAgent)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(navigationAgent);

        AddUniqueNavigationAgent(navigationAgent);
        _activeActionType = action.Type;
        _activeActionEntityName = action.EntityName;
        _activeActionDestination = action.Destination;
        _activeActionState = "Moving";
        _activeActionStopReason = string.Empty;
    }

    internal void UpdateNavigationAction(NavigationAgentComponent navigationAgent, string state, string stopReason)
    {
        ArgumentNullException.ThrowIfNull(navigationAgent);

        _activeActionState = state;
        _activeActionStopReason = stopReason;
    }

    internal void EndNavigationAction(NavigationAgentComponent navigationAgent)
    {
        if (navigationAgent != null)
        {
            _activeNavigationAgents.Remove(navigationAgent);
        }
    }

    internal void MarkRuntimeFailure(string reason, int playToken)
    {
        if (playToken != _playToken)
        {
            // A superseded play must not fail the one that replaced it.
            return;
        }

        _state = CutsceneRuntimeState.Failed;
        _activeActionState = "Failed";
        _activeActionStopReason = reason;
        _activeHandle = CoroutineHandle.Invalid;
        CancelActiveNavigationAgents(reason);
    }

    private IReadOnlyList<CutsceneValidationMessage> CopyValidationMessages()
    {
        if (_lastValidation.Messages.Count == 0)
        {
            return Array.Empty<CutsceneValidationMessage>();
        }

        var messages = new CutsceneValidationMessage[_lastValidation.Messages.Count];
        for (int index = 0; index < _lastValidation.Messages.Count; index++)
        {
            messages[index] = _lastValidation.Messages[index];
        }

        return messages;
    }

    private IReadOnlyList<CoroutineDebugInfo> GetActiveCutsceneCoroutines()
    {
        IReadOnlyList<CoroutineDebugInfo> activeCoroutines = Coroutines.GetActiveCoroutines();
        var cutsceneCoroutines = new List<CoroutineDebugInfo>();
        string ownerName = ToString();

        for (int index = 0; index < activeCoroutines.Count; index++)
        {
            CoroutineDebugInfo debugInfo = activeCoroutines[index];
            if (string.Equals(debugInfo.OwnerName, ownerName, StringComparison.Ordinal))
            {
                cutsceneCoroutines.Add(debugInfo);
            }
        }

        return cutsceneCoroutines;
    }

    private void AddUniqueNavigationAgent(NavigationAgentComponent navigationAgent)
    {
        for (int index = 0; index < _activeNavigationAgents.Count; index++)
        {
            if (ReferenceEquals(_activeNavigationAgents[index], navigationAgent))
            {
                return;
            }
        }

        _activeNavigationAgents.Add(navigationAgent);
    }

    private void CancelActiveNavigationAgents(string reason)
    {
        for (int index = 0; index < _activeNavigationAgents.Count; index++)
        {
            _activeNavigationAgents[index].Cancel();
        }

        _activeNavigationAgents.Clear();
        if (!string.IsNullOrWhiteSpace(_activeActionType))
        {
            _activeActionState = string.Equals(reason, "Cancelled", StringComparison.Ordinal) ? "Cancelled" : "Failed";
            _activeActionStopReason = reason;
        }
    }

    private void ResetActiveActionDebug()
    {
        _activeNavigationAgents.Clear();
        _activeActionType = null;
        _activeActionEntityName = null;
        _activeActionDestination = null;
        _activeActionState = null;
        _activeActionStopReason = null;
        _activeActionSignalName = null;
    }
}