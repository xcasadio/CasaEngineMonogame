#nullable enable

using System;
using System.Collections.Generic;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// Plays a cutscene in an isolated copy of a world of the project (ADR-0135). The world is rebuilt from its asset at each
/// play, because stopping a play does not restore the entities. The play runs a copy of the edited asset, so unsaved
/// changes are played and the edited asset is never touched. The play can be paused, advanced by frames and moved to a
/// time by replaying it from the start (ADR-0138); the decisions come from <see cref="CutscenePreviewTransport"/>, the
/// session only runs the steps that it asks for.
/// </summary>
internal sealed class CutscenePreviewSession : IDisposable, ICutscenePreviewStepper
{
    // The first step after a world was rebuilt carries its loading time: it is bounded so that the play does not skip ahead.
    private const float MaxFirstStepSeconds = 1f / 30f;

    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly PreviewWorldDriver _driver;
    private readonly CutscenePreviewEffectHost _host;

    // ADR-0569: the dialogue boxes of the preview world, in the view of the preview and on its time.
    private readonly CutscenePreviewDialogues _dialogues;

    // ADR-0383: the companion cutscenes of the binding, each on a director of its own in the preview world.
    private readonly CutscenePreviewCompanionSet _companions;
    private readonly Func<Guid, CutsceneAsset> _loadCompanion;
    private readonly List<string> _entityNames = [];
    private readonly CutscenePlayTimings _timings = new();
    private readonly CutscenePreviewTransport _transport = new();
    private readonly List<MoveTrack> _moveTracks = [];
    private IReadOnlyDictionary<CutsceneActionData, CutsceneActionData> _copyToOriginal = new Dictionary<CutsceneActionData, CutsceneActionData>();
    private CutsceneDirector? _director;
    private Guid? _selectedWorldId;
    private bool _clampNextStep;
    private bool _disposed;

    // True once the document changed after the play was launched: the play no longer is the one of the document.
    private bool _documentChanged;

    // False until a play was launched in the current world: the measured durations belong to another world before.
    private bool _timingsValid;
    private int _worldChanges;
    private readonly CutsceneClipDurationLookup _clipDurations;

    // The binding of the preview world for the edited cutscene, resolved at each load of the world (ADR-0314).
    private CutscenePreviewBinding _binding = CutscenePreviewBinding.None;
    private readonly CutsceneSpritePositionLookup _spritePositions;

    // Where each sprite of the preview world is when it has just been loaded from its asset: the state a play from the start
    // sees (ADR-0311). The live world moves its sprites during a play, so it is not read later.
    private readonly Dictionary<string, (double X, double Y)> _spriteStarts = new(StringComparer.Ordinal);

    // The asset of the last launch: an action that leaves the marked start state launches it again.
    private CutsceneAsset? _launchedAsset;
    private readonly List<string> _signalNames = [];

    // True while the world shows the first instant of the play (ADR-0139): a zero-duration update was done after the launch.
    // That state is display-only, a play continued from it would be one frame ahead of the play clock.
    private bool _startStateMarked;

    // What the zero-duration update added to the frame count of the director: it is not a frame of the play.
    private long _zeroUpdateFrames;

    public CutscenePreviewSession(HostedEditorGameAdapter editorRuntime)
    {
        ArgumentNullException.ThrowIfNull(editorRuntime);

        _editorRuntime = editorRuntime;
        _clipDurations = (entityName, clipName) => CutsceneClipDurations.Find(_driver.World, _binding.ResolveEntityName(entityName), clipName);
        _spritePositions = entityName => _spriteStarts.TryGetValue(entityName, out var position) ? position : null;
        _host = new CutscenePreviewEffectHost(editorRuntime.AudioSystemComponent?.Service);
        _dialogues = new CutscenePreviewDialogues(() => InterfaceView?.Invoke(), () => editorRuntime.RuntimeContext?.ProjectSettings?.VirtualResolution);
        _companions = new CutscenePreviewCompanionSet(_host);
        _loadCompanion = id => _editorRuntime.AssetContentManager.LoadCopy<CutsceneAsset>(id);
        _driver = new PreviewWorldDriver(
            editorRuntime,
            new PreviewWorldDriverOptions
            {
                WorldName = "Cutscene Preview",
                UpdateMode = PreviewWorldUpdateMode.Continuous,
                StepPhysics = true,
            });
    }

    /// <summary>
    /// How many times a play was launched in this session: each successful rebuild of the world followed by the launch of the
    /// cutscene, an invalid asset included. A stop and a world that fails to load are not counted. Read by the automation.
    /// </summary>
    public int LaunchCount { get; private set; }

    /// <summary>
    /// Raised in a launch, before the steps that a companion of negative start needs: the new world is loaded and nobody shows it yet. Who
    /// draws the preview gives its view this world, so that the images taken in those steps have a view (ADR-0568).
    /// </summary>
    public event Action? PrerollStarting;

    /// <summary>
    /// Gives the interface of the view that shows the preview, where the dialogue boxes of the cutscene open (ADR-0569). Read each time a box
    /// opens. Without it, or when it gives null, no box is drawn and the lines last as long.
    /// </summary>
    public Func<IUIViewRuntime?>? InterfaceView { get; set; }

    /// <summary>The preview world, or null when none is loaded.</summary>
    public World? World => _driver.World;

    /// <summary>True when the preview shows a transient world rather than a copy of an asset.</summary>
    public bool IsNeutralWorld => _selectedWorldId == Guid.Empty && World != null;

    /// <summary>Why the last <see cref="SetWorld"/> or <see cref="Play"/> could not run, or an empty string.</summary>
    public string Error { get; private set; } = string.Empty;

    /// <summary>
    /// The line about the binding of the last launch (ADR-0313): the entity of the world that binds the cutscene's roles and
    /// parameters, and that the first is used when there are several. Empty when the world does not bind the cutscene.
    /// </summary>
    public string BindingNote { get; private set; } = string.Empty;

    /// <summary>
    /// The line about the companion cutscenes of the last launch (ADR-0383): each one, its start, its state and why it does not
    /// play. Empty when the binding lists none. Rebuilt when a companion starts or ends, not every frame.
    /// </summary>
    public string CompanionNote => _companions.Note;

    /// <summary>The companion cutscenes of the last launch, playable or not. Read by the automation.</summary>
    public int CompanionCount => _companions.Count;

    /// <summary>State of the last play: Idle before the first one, Playing while it runs, then how it ended.</summary>
    public CutsceneRuntimeState State { get; private set; } = CutsceneRuntimeState.Idle;

    /// <summary>The reason the last play failed, or an empty string.</summary>
    public string FailureReason { get; private set; } = string.Empty;

    /// <summary>True when the last play was ended because the cutscene asked to change the world.</summary>
    public bool EndedByWorldChange { get; private set; }

    /// <summary>True when the last play was ended by <see cref="SimulateInput"/>: the game would have played another cutscene.</summary>
    public bool EndedByInput { get; private set; }

    /// <summary>The input that <see cref="SimulateInput"/> pressed in the last play, or an empty string.</summary>
    public string SimulatedInput { get; private set; } = string.Empty;

    /// <summary>The cutscene the game would have played after <see cref="SimulatedInput"/>, or an empty string.</summary>
    public string SimulatedNextCutscene { get; private set; } = string.Empty;

    /// <summary>The input names of the watch the play armed (its last <c>ExitOnInput</c>), or an empty list. The play drops it when it ends.</summary>
    public IReadOnlyList<string> ArmedInputNames => _host.ArmedInputNames;

    /// <summary>Changes only when the armed watch changes: a loop that arms the same action again keeps it.</summary>
    public int ArmedInputVersion => _host.ArmedVersion;

    /// <summary>The names the <c>WaitSignal</c> actions of the launched cutscene wait for (ADR-0344), in tree order.</summary>
    public IReadOnlyList<string> SignalNames => _signalNames;

    /// <summary>Changes each time <see cref="SignalNames"/> is rebuilt, at each launch.</summary>
    public int SignalNamesVersion { get; private set; }

    /// <summary>
    /// Sends a signal to the play, as the game would with <see cref="CutsceneDirector.Signal"/> (ADR-0344). False, and
    /// nothing sent, when no play runs or a seek is in progress. A seek replays the play from its start and does not send
    /// the signals again.
    /// </summary>
    public bool SendSignal(string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(name) || !IsPlaying || _transport.Mode == CutscenePreviewTransportMode.Seeking)
        {
            return false;
        }

        _director!.Signal(name);
        return true;
    }

    /// <summary>The cutscene the armed watch plays on a press, or an empty string.</summary>
    public string ArmedNextCutscene => _host.ArmedNextCutscene;

    /// <summary>True when the user turned the sound of the preview on (ADR-0142). It is off for a new session.</summary>
    public bool IsSoundOn => _host.IsSoundOn;

    /// <summary>True when the editor has an audio service the preview can lend. Read by the automation.</summary>
    public bool HasEditorAudio => _host.EditorAudio != null;

    /// <summary>
    /// True when the Master bus of the editor mixer is muted, as the project settings can make it (ADR-0040): the sound stays
    /// inaudible even when it is on. False without an editor audio service. Read by the automation.
    /// </summary>
    public bool IsEditorMasterMuted
        => _host.EditorAudio != null
           && _host.EditorAudio.Mixer.TryGetBus(AudioBusNames.Master, out var master)
           && master.IsMuted;

    /// <summary>True once the preview lent the editor audio service since the launch. Read by the automation.</summary>
    public bool EditorAudioLent => _host.EditorAudioLent;

    /// <summary>Steps of the launch that were normal play steps. Read by the automation.</summary>
    public int NormalPlayStepCount => _host.NormalPlayStepCount;

    /// <summary>Steps of the launch that were not normal play steps: seeks, frame steps, the first instant. Read by the automation.</summary>
    public int OtherStepCount => _host.OtherStepCount;

    /// <summary>True when the last step of the launch was a normal play step. Read by the automation.</summary>
    public bool LastStepWasNormalPlay => _host.LastStepWasNormalPlay;

    /// <summary>The requests to the game that the play made and the preview refused.</summary>
    public IReadOnlyList<CutscenePreviewRequest> Requests => _host.Requests;

    /// <summary>The screen effect of the play: its color is the current fade.</summary>
    public ScreenEffectService ScreenEffects => _host.ScreenEffects;

    public bool IsPlaying => _director?.IsPlaying ?? false;

    /// <summary>How the preview world advances. It only counts while <see cref="IsPlaying"/> is true.</summary>
    public CutscenePreviewTransportMode TransportMode => _transport.Mode;

    /// <summary>The playback speed of the transport (ADR-0280): <see cref="CutscenePreviewTransport.NormalSpeed"/> until it is set.</summary>
    public float Speed => _transport.Speed;

    /// <summary>The play time that the last <see cref="Seek"/> aimed at, in seconds.</summary>
    public double SeekTargetSeconds => _transport.TargetSeconds;

    /// <summary>Frame steps requested by <see cref="StepFrames"/> that the next <see cref="Tick"/> has still to do.</summary>
    public int PendingFrameSteps => _transport.PendingFrameSteps;

    /// <summary>What the transport row shows (ADR-0138): the play comes first, then the end state of the last play.</summary>
    public CutscenePreviewStatus Status => CutscenePreviewTransport.GetStatus(IsPlaying, _transport.Mode, State, EndedByWorldChange || EndedByInput);

    double ICutscenePreviewStepper.PlayElapsedSeconds => ElapsedSeconds;

    /// <summary>Seconds of the play clock of the last play (ADR-0137); 0 before the first play.</summary>
    public double ElapsedSeconds => _director?.PlayElapsedSeconds ?? 0d;

    /// <summary>Updates of the last play that advanced the clock.</summary>
    public long ElapsedFrames => _director == null ? 0 : Math.Max(0, _director.PlayElapsedFrames - _zeroUpdateFrames);

    /// <summary>The durations measured during the last play, by edited action.</summary>
    public CutscenePlayTimings Timings => _timings;

    /// <summary>
    /// Changes each time a measure arrives, the measures are cleared, or the preview world is set or cleared (the clip
    /// lengths the timeline reads come from it, <see cref="ClipDurations"/>), or the seed of the draws the timeline shows changes.
    /// </summary>
    public int TimingsVersion => _timings.Version + _worldChanges + RandomSeed;

    /// <summary>
    /// The seed of the random draws of the preview (ADR-0544): 0 until <see cref="Restart"/>, the only action that changes it, so
    /// that a seek, a step back, a resume or an edit plays the same branches and the same delays again.
    /// </summary>
    public int RandomSeed { get; private set; }

    /// <summary>
    /// The cutscene whose binding the preview world gives (ADR-0314, P3): the document sets it before it sets the world, so that
    /// the binding is resolved when the world is loaded, not only when a play is launched.
    /// </summary>
    public Guid BoundCutsceneId { get; set; }

    /// <summary>
    /// The binding of <see cref="BoundCutsceneId"/> in the preview world, resolved each time the world is loaded (ADR-0314, P3), or
    /// <see cref="CutscenePreviewBinding.None"/> when there is no world or it does not bind the cutscene.
    /// </summary>
    public CutscenePreviewBinding Binding => _binding;

    /// <summary>
    /// The clip lengths of the preview world for the timeline (ADR-0303, P7): the length of the clip of an entity of the preview
    /// world, or null when there is no world, or it has no such entity, skinned mesh or clip. A role reference reads the entity
    /// the binding of the world gives to the role (ADR-0314).
    /// </summary>
    public CutsceneClipDurationLookup ClipDurations => _clipDurations;

    /// <summary>
    /// The positions of the sprites of the preview world for the timeline (ADR-0311): x and y of the entity of that exact name
    /// whose root is a sprite, as the world asset places it, or null when there is no world or no such sprite.
    /// </summary>
    public CutsceneSpritePositionLookup SpritePositions => _spritePositions;

    /// <summary>Where the entities of the movement actions were when these started (ADR-0638).</summary>
    public CutsceneStartPoses StartPoses { get; } = new();

    /// <summary>Forgets the measured durations and poses: the edited cutscene no longer is the one that was played.</summary>
    public void ClearTimings()
    {
        _timings.Clear();
        StartPoses.Clear();
        _moveTracks.Clear();
        _documentChanged = true;
    }

    /// <summary>
    /// The names of the entities of the preview world, children included, in the order of the world; empty when no world is
    /// loaded. The returned list is reused by every call: read it before calling again. Call it when a list is built, not every frame.
    /// </summary>
    public IReadOnlyList<string> GetEntityNames()
    {
        _entityNames.Clear();
        var world = _driver.World;
        if (world != null)
        {
            AppendEntityNames(world.Entities);
        }

        return _entityNames;
    }

    private void AppendEntityNames(IEnumerable<Entity> entities)
    {
        foreach (var entity in entities)
        {
            if (!string.IsNullOrEmpty(entity.Name))
            {
                _entityNames.Add(entity.Name);
            }

            AppendEntityNames(entity.Children);
        }
    }

    /// <summary>Loads a copy of a world asset as the preview world. False, with <see cref="Error"/>, when it cannot be loaded.</summary>
    public bool SetWorld(Guid worldAssetId)
        => SetWorldSelection(worldAssetId == Guid.Empty ? null : worldAssetId);

    public bool SetNeutralWorld() => SetWorldSelection(Guid.Empty);

    private bool SetWorldSelection(Guid? worldSelection)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // Stop cleans the editor audio even when nothing plays: the voices belong to the world that is about to be replaced.
        Stop();
        DetachDirector();
        _selectedWorldId = worldSelection;
        _worldChanges++;
        StartPoses.Clear();
        Error = string.Empty;
        State = CutsceneRuntimeState.Idle;
        FailureReason = string.Empty;
        BindingNote = string.Empty;
        EndedByWorldChange = false;
        ClearSimulatedInput();
        _host.Reset();
        _timingsValid = false;

        if (!worldSelection.HasValue)
        {
            _driver.Clear();
            _spriteStarts.Clear();
            _binding = CutscenePreviewBinding.None;
            return false;
        }

        return TryLoadWorld(worldSelection.Value);
    }

    /// <summary>
    /// Rebuilds the world from its asset and plays a copy of <paramref name="asset"/> in it, from the start, with the
    /// measured durations forgotten. False, with <see cref="Error"/>, when no world is set or it cannot be rebuilt.
    /// </summary>
    public bool Play(CutsceneAsset asset)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(asset);

        return Launch(asset, keepTimings: false);
    }

    /// <summary>
    /// Plays as <see cref="Play"/> does, with the next seed: other branches and other delays are drawn (ADR-0544).
    /// </summary>
    public bool Restart(CutsceneAsset asset)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(asset);

        RandomSeed++;
        return Launch(asset, keepTimings: false);
    }

    /// <summary>Freezes the play. Does nothing when no play runs. A seek in progress is abandoned at the time it reached.</summary>
    public void Pause()
    {
        if (IsPlaying)
        {
            _transport.Pause();
            RestoreEditorAudio();
        }
    }

    /// <summary>
    /// Sets the playback speed (ADR-0280). A value that is not in <see cref="CutscenePreviewTransport.SupportedSpeeds"/> is
    /// refused and changes nothing. The sound is lent to the editor only at the normal speed: when the speed leaves it during
    /// a play, what the preview made heard stops and the editor mixer is put back, as a pause does.
    /// </summary>
    public bool TrySetSpeed(float speed)
    {
        float previous = _transport.Speed;
        if (!_transport.TrySetSpeed(speed))
        {
            return false;
        }

        if (previous == CutscenePreviewTransport.NormalSpeed && speed != CutscenePreviewTransport.NormalSpeed && IsPlaying)
        {
            RestoreEditorAudio();
        }

        return true;
    }

    /// <summary>
    /// Turns the sound of the preview on or off (ADR-0142). Turning it off stops what the preview made heard and puts the
    /// editor mixer back. The mixer is never captured here, only once per launch. Does nothing when the state is the same.
    /// </summary>
    public void SetSound(bool on)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_host.IsSoundOn == on)
        {
            return;
        }

        _host.IsSoundOn = on;
        if (!on)
        {
            RestoreEditorAudio();
        }
    }

    /// <summary>
    /// Simulates the press of an input of the armed watch (ADR-0142): the play ends, and <see cref="SimulatedInput"/> and
    /// <see cref="SimulatedNextCutscene"/> say what the game would have done. The next cutscene is not played. Acts only
    /// while a play runs or is paused, not while it seeks. False when it did nothing.
    /// </summary>
    public bool SimulateInput(string inputName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!IsPlaying || _transport.Mode == CutscenePreviewTransportMode.Seeking)
        {
            return false;
        }

        // The armed watch and the next cutscene are read before the stop: the end of the play drops the watch.
        if (!_host.TrySimulateInput(inputName, out string? nextCutscene))
        {
            return false;
        }

        SimulatedInput = inputName;
        SimulatedNextCutscene = nextCutscene ?? string.Empty;
        EndedByInput = true;
        _director!.Stop();
        return true;
    }

    /// <summary>
    /// Lets a paused play advance again. Does nothing when no play runs or the play is not paused. From the marked start
    /// state the play is launched again, without the zero-duration update (ADR-0139). True when the world was rebuilt.
    /// </summary>
    public bool Resume()
    {
        if (!IsPlaying || _transport.Mode != CutscenePreviewTransportMode.Paused)
        {
            return false;
        }

        bool rebuilt = LeaveStartState();
        if (!rebuilt || IsPlaying)
        {
            _transport.Resume();
        }

        return rebuilt;
    }

    /// <summary>
    /// Pauses the play and advances it by <paramref name="count"/> frames. Does nothing when no play runs. From the marked
    /// start state the play is launched again first, without the zero-duration update (ADR-0139). True when the world was rebuilt.
    /// </summary>
    public bool StepFrames(int count)
    {
        if (!IsPlaying)
        {
            return false;
        }

        RestoreEditorAudio();
        bool rebuilt = LeaveStartState();
        if (!rebuilt || IsPlaying)
        {
            _transport.StepFrames(count);
        }

        return rebuilt;
    }

    /// <summary>When the marked start state is in place, launches the last asset again, keeping the measured durations.</summary>
    private bool LeaveStartState()
    {
        return _startStateMarked && _launchedAsset != null && Launch(_launchedAsset, keepTimings: true);
    }

    /// <summary>
    /// Moves the preview to a play time and pauses it there (ADR-0138). When the time is ahead of the play, the play runs
    /// and the document did not change since it was launched, the play goes on from its current state. Otherwise the world
    /// is rebuilt and a copy of <paramref name="asset"/> is played again from the start, keeping the measured durations.
    /// The first instant (a time less than half a step) is shown by one zero-duration update after the launch, which is not
    /// counted in <see cref="ElapsedFrames"/>; that start state is marked and no play goes on from it (ADR-0139): the next
    /// action that leaves it launches the play again, without the zero-duration update. The steps are done by
    /// <see cref="Tick"/>, within a time budget per frame. False, with <see cref="Error"/>, when no
    /// world is set or it cannot be rebuilt.
    /// </summary>
    public bool Seek(CutsceneAsset asset, double seconds)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(asset);

        double target = Math.Max(0d, seconds);
        bool showsFirstInstant = target < CutscenePreviewTransport.StepSeconds / 2.0;
        if (IsPlaying && !_documentChanged)
        {
            bool inPlace = _startStateMarked
                ? showsFirstInstant
                : target >= ElapsedSeconds - CutscenePreviewTransport.StepSeconds / 2.0;
            if (inPlace)
            {
                RestoreEditorAudio();
                _dialogues.Settle();
                _transport.Seek(target, ElapsedSeconds);
                return true;
            }
        }

        if (!Launch(asset, keepTimings: true))
        {
            return false;
        }

        if (showsFirstInstant)
        {
            ShowFirstInstant();
        }

        _dialogues.Settle();
        _transport.Seek(target, ElapsedSeconds);
        return true;
    }

    /// <summary>
    /// Puts the preview back in its state before any play: stops the play, forgets what it requested, rebuilds the world
    /// from its asset and sets the state to Stopped, with the play time at 0. The measured durations are kept. False, with
    /// <see cref="Error"/>, when no world is set or it cannot be rebuilt.
    /// </summary>
    public bool Rewind()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        Stop();
        if (!_selectedWorldId.HasValue)
        {
            Error = "No preview world is selected.";
            return false;
        }

        _host.Reset();
        EndedByWorldChange = false;
        ClearSimulatedInput();
        FailureReason = string.Empty;
        BindingNote = string.Empty;
        State = CutsceneRuntimeState.Idle;
        if (!TryLoadWorld(_selectedWorldId.Value))
        {
            return false;
        }

        // A play that was already over raised no Ended when it was stopped: the state is set here.
        State = CutsceneRuntimeState.Stopped;
        _transport.Start();
        return true;
    }

    /// <summary>
    /// Does one zero-duration update, by the path of a normal step, so that the actions of time 0 play, and marks the start
    /// state. What the update added to the frame count of the director is taken off <see cref="ElapsedFrames"/>.
    /// </summary>
    private void ShowFirstInstant()
    {
        if (_director == null || !_director.IsPlaying)
        {
            return;
        }

        long before = _director.PlayElapsedFrames;
        ((ICutscenePreviewStepper)this).Step(0f);
        _zeroUpdateFrames = _director.PlayElapsedFrames - before;
        _startStateMarked = _director.IsPlaying;
    }

    private bool Launch(CutsceneAsset asset, bool keepTimings)
    {
        // Stop ends the previous play and cleans the editor audio, with the previous world as the owner of the voices; only
        // then is the mixer captured, once for this launch, whether the sound is on or not.
        Stop();
        if (!_selectedWorldId.HasValue)
        {
            Error = "No preview world is selected.";
            return false;
        }

        _host.TakeMixerSnapshot();
        _host.Reset();
        EndedByWorldChange = false;
        // The note describes the binding of this launch only: a world that fails to load shows none.
        BindingNote = string.Empty;
        ClearSimulatedInput();
        FailureReason = string.Empty;
        State = CutsceneRuntimeState.Idle;
        if (!TryLoadWorld(_selectedWorldId.Value))
        {
            return false;
        }

        var copy = CopyAsset(asset);
        _moveTracks.Clear();
        _copyToOriginal = copy.RootAction != null && asset.RootAction != null
            ? CutsceneActionTree.MapByShape(copy.RootAction, asset.RootAction) ?? _copyToOriginal
            : _copyToOriginal;
        if (keepTimings && _timingsValid)
        {
            _timings.Continue(_copyToOriginal);
        }
        else
        {
            _timings.Begin(_copyToOriginal);
            StartPoses.Clear();
        }

        _timingsValid = true;
        _documentChanged = false;
        _launchedAsset = asset;
        CutsceneSignalNames.Collect(asset.RootAction, _signalNames);
        SignalNamesVersion++;
        _transport.Start();

        // ADR-0313: a demo world that binds the cutscene gives its roles and play parameters.
        var binding = CutscenePreviewBindings.Resolve(_driver.World!.Entities, asset.AssetId);
        _binding = binding;
        BindingNote = binding.Note;
        if (binding.Error.Length > 0)
        {
            // An entity name the world lacks starts nothing, like a role nobody binds.
            LaunchCount++;
            State = CutsceneRuntimeState.Invalid;
            Error = binding.Error;
            return true;
        }

        // ADR-0383: the companions are prepared on directors of their own; those of a negative start play their steps before
        // the edited cutscene (O2), then those of start 0 are started before it, in their order (P6).
        _companions.Launch(_driver.World!, binding.Companions, _loadCompanion, RandomSeed);
        if (_companions.PrerollStepCount > 0)
        {
            PrerollStarting?.Invoke();
        }

        _companions.RunUntilEditedStart(this);
        _dialogues.Settle();

        _director!.RandomSeed = RandomSeed;

        if (binding.IsBound)
        {
            _director.Play(copy, binding.Roles, binding.Parameters);
        }
        else
        {
            _director.Play(copy);
        }

        LaunchCount++;
        if (!_director.IsPlaying)
        {
            // The companions end with the edited cutscene (P8), which raises no Ended when it starts nothing.
            _companions.Stop();
        }

        if (!_director.IsPlaying && State == CutsceneRuntimeState.Idle)
        {
            // An invalid asset starts nothing and raises no Ended.
            var snapshot = _director.GetDebugSnapshot();
            State = snapshot.State;

            // A role or a parameter is not given: the message that names it is shown instead of a bare "Invalid" (ADR-0302).
            Error = CutscenePreviewRoleReport.Describe(snapshot.ValidationMessages, binding.IsBound);
        }
        else if (_director.IsPlaying)
        {
            State = CutsceneRuntimeState.Playing;
        }

        return true;
    }

    /// <summary>Stops the play in progress, if any. The world keeps the state the play left.</summary>
    public void Stop()
    {
        _director?.Stop();
        _companions.Stop();
        _dialogues.Settle();
        RestoreEditorAudio();
    }

    /// <summary>
    /// Advances the world, so the play, and the fades of the play, as the transport decides: with the frame when it runs,
    /// by fixed steps within a time budget when it seeks, not at all when it is paused.
    /// </summary>
    public void Tick(GameTime gameTime)
    {
        ArgumentNullException.ThrowIfNull(gameTime);

        if (_disposed || _driver.World == null)
        {
            return;
        }

        float frameSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_clampNextStep && frameSeconds > MaxFirstStepSeconds)
        {
            frameSeconds = MaxFirstStepSeconds;
        }

        _clampNextStep = false;

        // Only a step that the transport makes while it runs at the normal speed may be heard: a seek, a frame step, a slower
        // or faster play and the zero-duration update of the first instant (done outside this method) would play every sound
        // of their path at once or out of the time of the preview.
        _host.IsNormalPlayStep = _transport.IsNormalPlayStep;
        bool isSeeking = _transport.Mode == CutscenePreviewTransportMode.Seeking;
        _transport.Advance(this, frameSeconds);
        if (isSeeking)
        {
            // The steps of a seek give no time to the interface: what is open is shown as it stands.
            _dialogues.Settle();
        }

        _host.IsNormalPlayStep = false;
    }

    void ICutscenePreviewStepper.Step(float seconds)
    {
        // ADR-0568: an image of an effect is the one of its own step, although the steps of a seek are not drawn.
        if (_driver.World != null)
        {
            PreviewSceneCaptures.TakeDue(_driver.World);
        }

        // ADR-0383, P5: a companion starts before the first step at which the clock of the edited cutscene reached its start.
        if (_director != null && _director.IsPlaying)
        {
            _companions.LaunchDue(_director.PlayElapsedSeconds);
        }

        if (_transport.Mode != CutscenePreviewTransportMode.Seeking)
        {
            _dialogues.Advance(seconds);
        }

        _driver.Tick(seconds);
        _host.Update(seconds);
        UpdateMoveTracks();

        if (_host.EndRequested && _director != null && _director.IsPlaying)
        {
            EndedByWorldChange = true;
            _director.Stop();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        RestoreEditorAudio();
        DetachDirector();
        _host.Dispose();
        _driver.Dispose();
    }

    private bool TryLoadWorld(Guid worldAssetId)
    {
        DetachDirector();

        // The new director counts its frames from 0.
        _startStateMarked = false;
        _zeroUpdateFrames = 0;

        try
        {
            _driver.Rebuild(() => CreatePreviewWorld(worldAssetId));
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            _driver.Clear();
            _spriteStarts.Clear();
            _binding = CutscenePreviewBinding.None;
            Error = $"Cannot load the preview world: {exception.Message}";
            return false;
        }

        RecordSpriteStarts(_driver.World!);
        _binding = CutscenePreviewBindings.Resolve(_driver.World!.Entities, BoundCutsceneId);
        _dialogues.Attach(_driver.World!);
        _director = _driver.World!.CutsceneDirector;
        _director.EffectHost = _host;
        _director.Ended += OnEnded;
        _director.ActionStarted += OnActionStarted;
        _director.ActionEnded += OnActionEnded;
        _clampNextStep = true;
        Error = string.Empty;
        return true;
    }

    // The copy runs under its own policy, set before its content is loaded (the load-time rules are read during that call):
    // sprite animations, particles and physics live, gameplay scripts stay stopped (ADR-0146).
    private World CreatePreviewWorld(Guid worldAssetId)
    {
        var world = worldAssetId == Guid.Empty
            ? new World { Name = "Neutral Cutscene Preview" }
            : _editorRuntime.AssetContentManager.LoadCopy<World>(worldAssetId);
        world.ExecutionPolicyOverride = GameplayExecutionPolicies.EditorLivePreview;
        return world;
    }

    private void DetachDirector()
    {
        // The directors of the companions are released from the world they were created in, before it is rebuilt or dropped.
        _companions.Release();
        _dialogues.Detach();
        if (_director != null)
        {
            _director.Ended -= OnEnded;
            _director.ActionStarted -= OnActionStarted;
            _director.ActionEnded -= OnActionEnded;
            _director = null;
            _moveTracks.Clear();
        }
    }

    private void OnEnded(object? sender, CutsceneEndedEventArgs e)
    {
        // P8: the companions do not outlive the edited cutscene; their entities keep the pose they have (O3).
        _companions.Stop();
        State = e.State;
        FailureReason = e.State == CutsceneRuntimeState.Failed
            ? _director?.GetDebugSnapshot().ActiveActionStopReason ?? string.Empty
            : string.Empty;

        // As in the game, the input watch does not outlive its play, and what the play made heard stops with it.
        _host.Disarm();
        RestoreEditorAudio();
    }

    /// <summary>Puts the editor audio back to the state captured at the launch, with the preview world as the owner of the voices.</summary>
    private void RestoreEditorAudio()
    {
        _host.RestoreEditorAudio(_driver.World);
    }

    private void ClearSimulatedInput()
    {
        EndedByInput = false;
        SimulatedInput = string.Empty;
        SimulatedNextCutscene = string.Empty;
    }

    private void OnActionStarted(in CutsceneActionNotification notification)
    {
        _timings.OnStarted(in notification);

        // Raised before the action runs: the pose read here is the one it starts from.
        if (_driver.World != null && _director != null && _copyToOriginal.TryGetValue(notification.Action, out var started))
        {
            StartPoses.Record(started, notification.Action, _driver.World, _director);
        }

        string? spriteName = notification.Action switch
        {
            MoveSpriteCutsceneActionData moveAction => moveAction.EntityName,
            ShowSpriteCutsceneActionData showAction => showAction.EntityName,
            HideSpriteCutsceneActionData hideAction => hideAction.EntityName,
            _ => null,
        };
        if (spriteName == null)
        {
            return;
        }

        var sprite = FindSprite(spriteName);
        if (sprite == null)
        {
            return;
        }

        // ADR-0311: the next ShowSprite, HideSprite or MoveSprite of a sprite stops its move. A new move keeps the sprite
        // moving, so the end of the track cannot wait for IsMoving: the move ends here.
        EndMoveTracks(sprite, notification.ElapsedSeconds);

        if (notification.Action is not MoveSpriteCutsceneActionData move
            || !_copyToOriginal.TryGetValue(move, out var original)
            || _timings.TryGetDuration(original, out _)
            || IsTracked(original))
        {
            return;
        }

        _moveTracks.Add(new MoveTrack(sprite, original, notification.ElapsedSeconds));
    }

    private void RecordSpriteStarts(World world)
    {
        _spriteStarts.Clear();
        for (int index = 0; index < world.Entities.Count; index++)
        {
            var entity = world.Entities[index];
            if (entity.RootComponent is StaticSpriteComponent sprite && !_spriteStarts.ContainsKey(entity.Name))
            {
                _spriteStarts.Add(entity.Name, (sprite.Position.X, sprite.Position.Y));
            }
        }
    }

    private StaticSpriteComponent? FindSprite(string entityName)
    {
        var world = _driver.World;
        if (world == null)
        {
            return null;
        }

        for (int index = 0; index < world.Entities.Count; index++)
        {
            var entity = world.Entities[index];
            if (string.Equals(entity.Name, entityName, StringComparison.Ordinal))
            {
                return entity.RootComponent as StaticSpriteComponent;
            }
        }

        return null;
    }

    private void EndMoveTracks(StaticSpriteComponent sprite, double elapsedSeconds)
    {
        for (int index = _moveTracks.Count - 1; index >= 0; index--)
        {
            var track = _moveTracks[index];
            if (!ReferenceEquals(track.Sprite, sprite))
            {
                continue;
            }

            _timings.SetEffectDuration(track.Action, Math.Max(0d, elapsedSeconds - track.StartSeconds));
            _moveTracks.RemoveAt(index);
        }
    }

    private void OnActionEnded(in CutsceneActionNotification notification)
    {
        _timings.OnEnded(in notification);
    }

    private bool IsTracked(CutsceneActionData original)
    {
        for (int index = 0; index < _moveTracks.Count; index++)
        {
            if (ReferenceEquals(_moveTracks[index].Action, original))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A move effect ends when its sprite stops moving. The check runs after the world update that started the move, in
    /// which StartMove was already called, so a sprite that is not moving has finished.
    /// </summary>
    private void UpdateMoveTracks()
    {
        if (_director == null)
        {
            return;
        }

        for (int index = _moveTracks.Count - 1; index >= 0; index--)
        {
            var track = _moveTracks[index];
            if (track.Sprite.IsMoving)
            {
                continue;
            }

            _timings.SetEffectDuration(track.Action, Math.Max(0d, _director.PlayElapsedSeconds - track.StartSeconds));
            _moveTracks.RemoveAt(index);
        }
    }

    private readonly record struct MoveTrack(StaticSpriteComponent Sprite, CutsceneActionData Action, double StartSeconds);

    private static CutsceneAsset CopyAsset(CutsceneAsset asset)
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(asset, node);

        var copy = new CutsceneAsset
        {
            Name = asset.Name,
            AssetId = asset.AssetId,
            FileName = asset.FileName,
        };
        CutsceneAssetJsonSerializer.Load(copy, node);
        return copy;
    }
}
