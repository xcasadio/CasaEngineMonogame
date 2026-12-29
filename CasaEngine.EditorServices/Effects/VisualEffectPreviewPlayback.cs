#nullable enable

using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices.Effects;

/// <summary>
/// Plays a <see cref="VisualEffectAsset"/> in a world for an editor preview (ADR-0351): lecture, pause, one step at a time,
/// restart and loop, on the clock a game would give it. With <see cref="StepsPerSecond"/> above zero the effect is played by a
/// cutscene director on a game-driven clock, one whole step at a time (the way a game with a fixed logic rate plays it); with
/// zero it follows the time of the world. The playback owns the director and the effect it started, not the world.
/// </summary>
/// <remarks>
/// The elements that name a <c>$role</c> are bound to <see cref="Target"/>, and the elements that have no anchor are placed on
/// it (at the origin when there is no target). The roles that only an end anchor names (ADR-0411) are bound to
/// <see cref="EndTarget"/> when there is one, so that a path has a length. An effect that cannot start (an entity that is not there, a model that cannot be
/// loaded) leaves its reason in <see cref="Failure"/> and shows nothing.
/// <para>
/// With <see cref="ClipName"/> set, the clip of that name is played on <see cref="Target"/> by a <c>PlayClip</c> action of an
/// in-memory cutscene, on a clip director of the preview's own (ADR-0377). On a stepped clock that director samples the clip
/// anchor poses (ADR-0360) and is stepped before the effect's at every step, the host order of ADR-0376, so that a
/// <c>step_start</c> anchor reads the pose at the start of the same step. On the clock of the world it is a continuous director
/// the world advances. A clip that cannot play leaves its reason in <see cref="ClipFailure"/>; the effect plays on.
/// </para>
/// </remarks>
public sealed class VisualEffectPreviewPlayback : IDisposable
{
    /// <summary>The cadences a preview offers: 0 follows the time of the world, the others are steps per second.</summary>
    public static readonly int[] CadenceChoices = [0, 10, 12, 15, 20, 24, 30, 60];

    /// <summary>The cadence a preview starts with.</summary>
    public const int DefaultStepsPerSecond = 15;

    /// <summary>The role the preview binds <see cref="Target"/> to for the action anchor of the effect.</summary>
    public const string TargetRole = "preview_target";

    // Both live playback and replay spend at most this many steps per update.
    private const int MaxStepsPerUpdate = 8;
    private const float SmoothStepSeconds = 1f / 60f;

    // The clip director lives at most until the effect and the clip it plays are stopped; this long after the end of the
    // effect, the cutscene that holds the clip ends.
    private const float ClipHoldMarginSeconds = 1f;

    private readonly World _world;
    private readonly EventHandler<CutsceneEndedEventArgs> _clipEndedHandler;
    private readonly PreviewHost _host = new();
    private CutsceneDirector? _director;
    private int _directorRate = -1;
    private CutsceneDirector? _clipDirector;
    private int _clipDirectorRate = -1;
    private bool _clipPlaying;
    private bool _clipPlayFailed;
    private VisualEffectAsset? _asset;
    private int _effectId;
    private int _stepIndex;
    private double _elapsedSeconds;
    private float _accumulator;
    private double? _replayTargetSeconds;
    private bool _paused;
    private bool _disposed;
    private Entity? _hiddenOriginal;

    public VisualEffectPreviewPlayback(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
        _clipEndedHandler = OnClipEnded;
    }

    /// <summary>Steps per second of the clock the effect is played on, or 0 for the time of the world. Takes effect at the next <see cref="Start"/>.</summary>
    public int StepsPerSecond { get; set; } = DefaultStepsPerSecond;

    /// <summary>
    /// The screen veils of the effect (ADR-0434): a service of this preview, never the one of the game, for the preview to draw over
    /// its own image.
    /// </summary>
    public ScreenEffectService ScreenEffects => _host.ScreenEffects;

    /// <summary>True restarts the effect when it ends.</summary>
    public bool Loop { get; set; } = true;

    /// <summary>The entity the roles of the effect are bound to, and that places the elements without anchor; null for none.</summary>
    public Entity? Target { get; set; }

    /// <summary>The entity the roles that only an end anchor names are bound to (ADR-0411); null binds them to <see cref="Target"/>.</summary>
    public Entity? EndTarget { get; set; }

    /// <summary>
    /// The entity the roles named by the targets of an image are bound to (ADR-0568), with every anchor that names the same roles; null
    /// binds them to <see cref="Target"/>. Takes effect at the next <see cref="Start"/>.
    /// </summary>
    public Entity? CapturedTarget { get; set; }

    /// <summary>
    /// True hides the captured entity from the step of the first image that shows it, as the cutscene that plays the effect would, until
    /// the effect is stopped or started again: otherwise it stands before its own image. Takes effect at the next <see cref="Start"/>.
    /// </summary>
    public bool HidesCapturedTarget { get; set; }

    /// <summary>Why the last <see cref="Start"/> did not start the effect, or an empty string.</summary>
    public string Failure { get; private set; } = string.Empty;

    /// <summary>
    /// The clip played on <see cref="Target"/> with the effect (ADR-0377), found the way PlayClip finds it; null or empty plays none.
    /// Takes effect at the next <see cref="Start"/>.
    /// </summary>
    public string? ClipName { get; set; }

    /// <summary>The playback speed of <see cref="ClipName"/>, as PlayClip's <c>speed</c> (strictly positive). Takes effect at the next <see cref="Start"/>.</summary>
    public float ClipSpeed { get; set; } = 1f;

    /// <summary>True repeats <see cref="ClipName"/>, as PlayClip's <c>loop</c>. Takes effect at the next <see cref="Start"/>.</summary>
    public bool ClipLoop { get; set; }

    /// <summary>Why the clip of the last <see cref="Start"/> could not play, or stopped playing, or an empty string. Never blocks the effect.</summary>
    public string ClipFailure { get; private set; } = string.Empty;

    /// <summary>True while the clip plays on a stepped clock, so that a <c>step_start</c> anchor can read the pose of the step.</summary>
    public bool HasDrivenClip => _clipPlaying && _clipDirectorRate > 0 && ClipFailure.Length == 0;

    /// <summary>True while an effect plays (paused or not): its elements are in the world.</summary>
    public bool HasEffect => _effectId > 0 && _director != null && _director.IsEffectPlaying(_effectId);

    /// <summary>True when the effect was started and has since reached its end (and does not loop).</summary>
    public bool HasEnded { get; private set; }

    /// <summary>True while the preview runs on its own with <see cref="Update"/>; false when paused.</summary>
    public bool IsRunning => HasEffect && !_paused && !_replayTargetSeconds.HasValue;

    public bool IsPaused => _paused;

    /// <summary>The step the effect shows, counted from 0 (a stepped clock only).</summary>
    public int StepIndex => _stepIndex;

    /// <summary>The number of steps the effect shows, or 0 when the clock follows the time of the world or nothing was started.</summary>
    public int TotalSteps
        => _asset == null || _directorRate <= 0
            ? 0
            : (int)Math.Max(1.0, Math.Ceiling(_asset.DurationSeconds * _directorRate - EffectTrack.StepSnapSeconds * _directorRate));

    /// <summary>The time the effect shows, in seconds.</summary>
    public double ElapsedSeconds => _directorRate > 0 ? _stepIndex / (double)_directorRate : _elapsedSeconds;

    /// <summary>The identifier of the playing effect on its director, or 0.</summary>
    public int EffectId => _effectId;

    /// <summary>
    /// The joint the element at <paramref name="elementIndex"/> drew from its bone walk in the effect the preview plays (ADR-0385),
    /// or false when it names no walk, has not been activated yet or no effect plays.
    /// </summary>
    public bool TryGetDrawnBone(int elementIndex, out string jointName)
    {
        jointName = string.Empty;
        if (_director?.FindEffect(_effectId) is not { } effect || !effect.TryGetDrawnBone(elementIndex, out string? joint, out _))
        {
            return false;
        }

        jointName = joint ?? string.Empty;
        return true;
    }

    /// <summary>
    /// The place of the path of the element at <paramref name="elementIndex"/> at a progress (ADR-0411): the line and the arc, between its
    /// anchors at the step the preview shows. False without a path, before the element is on it or when no effect plays.
    /// </summary>
    public bool TryGetPathPoint(int elementIndex, float progress, out Vector3 point)
    {
        if (_director?.FindEffect(_effectId) is { } effect)
        {
            return effect.TryGetPathPoint(elementIndex, progress, out point);
        }

        point = default;
        return false;
    }

    /// <summary>
    /// The picture of the image <paramref name="name"/> of the effect the preview plays (ADR-0568), or null while it is not taken. It
    /// belongs to the effect: it is read again at each frame, and never kept.
    /// </summary>
    public Texture2D? GetCaptureTexture(string name) => _director?.FindEffect(_effectId)?.FindCapture(name)?.Texture;

    /// <summary>True when the image shows the entity that stands for the captured ones: by a role, or by the render group it is in.</summary>
    public bool ShowsCapturedTarget(VisualEffectCapture capture)
    {
        ArgumentNullException.ThrowIfNull(capture);

        return (CapturedTarget ?? Target) is { } entity
            && (capture.Group == null
                ? capture.Targets.Exists(static target => CutsceneRoles.IsRoleReference(target))
                : string.Equals(_world.RuntimeSystems.RenderGroups.GetGroup(entity), capture.Group, StringComparison.Ordinal));
    }

    internal double? ReplayTargetSeconds => _replayTargetSeconds;

    internal double GetReplayTarget(double seconds)
    {
        double duration = _asset?.DurationSeconds ?? 0;
        double target = Math.Clamp(seconds, 0, duration);
        if (_directorRate <= 0)
        {
            return target;
        }

        int step = target == duration
            ? TotalSteps
            : (int)Math.Round(target * _directorRate, MidpointRounding.AwayFromZero);
        return step / (double)_directorRate;
    }

    // The viewport starts from a fresh stand-in before replaying or retargets an in-flight replay forwards.
    internal void ReplayTo(double targetSeconds)
    {
        if (targetSeconds < ElapsedSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(targetSeconds));
        }

        _accumulator = 0f;
        _replayTargetSeconds = HasEffect && targetSeconds > ElapsedSeconds ? targetSeconds : null;
    }

    internal void CancelReplay() => _replayTargetSeconds = null;

    /// <summary>
    /// Plays <paramref name="asset"/> from its start, or from step <paramref name="startStep"/> (the steps before it are run at once,
    /// for a stepped clock; a clock that follows the world starts at 0). The effect that was playing is stopped first. Returns
    /// false, with <see cref="Failure"/>, when the effect cannot start. The pause state is kept.
    /// </summary>
    public bool Start(VisualEffectAsset asset, int startStep = 0)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ObjectDisposedException.ThrowIf(_disposed, this);

        StopEffect();
        EnsureDirector();
        _asset = asset;
        _stepIndex = 0;
        _elapsedSeconds = 0.0;
        _accumulator = 0f;
        HasEnded = false;
        Failure = string.Empty;
        ClipFailure = string.Empty;

        Dictionary<string, Entity>? roles = null;
        EffectAnchorData anchor;
        Entity? target = Target;
        if (target != null && !target.ToBeRemoved)
        {
            roles = new Dictionary<string, Entity>(StringComparer.Ordinal) { [TargetRole] = target };
            foreach (string role in VisualEffectAssetEditing.CollectRoles(asset))
            {
                roles[role] = target;
            }

            anchor = new EffectAnchorData { Target = "$" + TargetRole };
        }
        else
        {
            anchor = new EffectAnchorData { Position = Vector3.Zero };
        }

        if (CapturedTarget is { ToBeRemoved: false } capturedTarget)
        {
            roles ??= new Dictionary<string, Entity>(StringComparer.Ordinal);
            foreach (string role in VisualEffectAssetEditing.CollectCapturedRoles(asset))
            {
                roles[role] = capturedTarget;
            }
        }

        if (EndTarget is { ToBeRemoved: false } endTarget)
        {
            roles ??= new Dictionary<string, Entity>(StringComparer.Ordinal);
            foreach (string role in VisualEffectAssetEditing.CollectEndRoles(asset))
            {
                roles[role] = endTarget;
            }
        }

        // The clip is posed for step 0 before the effect reads its anchors (ADR-0376).
        StartClip(target != null && !target.ToBeRemoved ? target : null, asset);

        // An effect that draws a new seed at each play (ADR-0416) draws it from the seed of its file here: a replay or a seek shows it again.
        _director!.RandomSeed = unchecked((int)asset.Seed);
        _effectId = _director.PlayEffect(asset, anchor, roles);
        if (_effectId == 0)
        {
            Failure = _director.LastEffectFailure ?? "The effect did not start.";
            StopClip();
            return false;
        }

        HideOriginal();
        _world.Update(0f);
        NoteClipFailure();
        if (_directorRate > 0)
        {
            for (int step = 0; step < startStep && HasEffect; step++)
            {
                AdvanceStep();
            }
        }

        return true;
    }

    /// <summary>Stops the effect now and empties the world of its elements.</summary>
    public void Stop()
    {
        StopEffect();
        HasEnded = false;
        Failure = string.Empty;
        ClipFailure = string.Empty;
        _stepIndex = 0;
        _elapsedSeconds = 0.0;
        _accumulator = 0f;
        _world.Update(0f);
    }

    public void Pause()
    {
        _paused = true;
    }

    public void Resume()
    {
        _paused = false;
    }

    /// <summary>
    /// Runs the preview by <paramref name="seconds"/> of real time: the world is updated, and a stepped clock shows as many whole
    /// steps as the time holds (at most a few: a long frame does not catch up). Does nothing while paused or without an effect,
    /// except that replay advances towards its destination in bounded batches. A looping effect that ended starts again.
    /// </summary>
    public void Update(float seconds)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_replayTargetSeconds is { } targetSeconds)
        {
            for (int step = 0; step < MaxStepsPerUpdate && HasEffect && ElapsedSeconds < targetSeconds; step++)
            {
                if (_directorRate > 0)
                {
                    AdvanceStep();
                }
                else
                {
                    double remaining = targetSeconds - _elapsedSeconds;
                    AdvanceWorldTime((float)Math.Min(remaining, SmoothStepSeconds));
                    if (remaining <= SmoothStepSeconds)
                    {
                        _elapsedSeconds = targetSeconds;
                    }
                }
            }

            NoteEnd();
            if (HasEnded && _directorRate == 0)
            {
                // World-clock effects end after the world's removal pass.
                _world.Update(0f);
            }

            if (!HasEffect || ElapsedSeconds >= targetSeconds)
            {
                CancelReplay();
            }

            return;
        }

        if (_paused || _asset == null)
        {
            return;
        }

        if (!HasEffect)
        {
            if (HasEnded && Loop)
            {
                Start(_asset);
            }

            return;
        }

        if (_directorRate > 0)
        {
            float stepSeconds = 1f / _directorRate;
            _accumulator += seconds;
            int steps = 0;
            while (_accumulator >= stepSeconds && steps < MaxStepsPerUpdate && HasEffect)
            {
                AdvanceStep();
                _accumulator -= stepSeconds;
                steps++;
            }

            if (steps == MaxStepsPerUpdate)
            {
                _accumulator = 0f;
            }
        }
        else
        {
            AdvanceWorldTime(seconds);
        }

        NoteEnd();
    }

    /// <summary>Shows the next step (or, on the clock of the world, a sixtieth of a second later), whether the preview is paused or not.</summary>
    public void StepOnce()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_asset == null || !HasEffect || _replayTargetSeconds.HasValue)
        {
            return;
        }

        if (_directorRate > 0)
        {
            AdvanceStep();
        }
        else
        {
            AdvanceWorldTime(SmoothStepSeconds);
        }

        NoteEnd();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        StopEffect();
        ReleaseDirector();
        ReleaseClipDirector();
        _disposed = true;
    }

    /// <summary>
    /// True for the entity of an element anchored in the frame of the camera (ADR-0412): it has no place in the world, so the
    /// viewport does not frame it.
    /// </summary>
    public static bool IsAnchoredToCamera(Entity entity)
        => entity?.RootComponent is StaticModelComponent { EffectDraw.ViewPlacement.Camera: not null }
            or ParticleSystemComponent { ViewPlacement.Camera: not null };

    /// <summary>
    /// True for the entity of an element on the frame of an image (ADR-0568): its pose is in that frame, which has its place in the world
    /// once the image is taken.
    /// </summary>
    public static bool IsOnImage(Entity entity)
        => entity?.RootComponent is StaticModelComponent { EffectDraw.ViewPlacement.IsOnImage: true };

    /// <summary>
    /// The box of the living segments of a trail element whose entity is <paramref name="entity"/>, in world coordinates
    /// (ADR-0380); false for another entity or a trail without a segment. The viewport frames an effect with it.
    /// </summary>
    public static bool TryGetTrailBounds(Entity entity, out BoundingBox bounds)
    {
        if (entity?.RootComponent is EffectTrailComponent trail)
        {
            return trail.TryGetLivingBounds(out bounds);
        }

        bounds = default;
        return false;
    }

    /// <summary>
    /// The box of every shape the beam element whose entity is <paramref name="entity"/> can have between its two ends, in world coordinates
    /// (ADR-0416); false for another entity or a beam that draws nothing at this step. The viewport frames an effect with it.
    /// </summary>
    public static bool TryGetBeamBounds(Entity entity, out BoundingBox bounds)
    {
        if (entity?.RootComponent is EffectBeamComponent { VisibleLength: > 0f, Opacity: > 0f } beam)
        {
            bounds = beam.GetBoundingBox();
            return true;
        }

        bounds = default;
        return false;
    }

    /// <summary>
    /// Says why <paramref name="clipName"/> cannot be played on <paramref name="target"/>, the way PlayClip finds it, or null when
    /// it can. Null for no clip. The viewport asks it before the effect starts, to report a missing clip (ADR-0377).
    /// </summary>
    public static string? CheckClip(Entity? target, string? clipName)
    {
        if (string.IsNullOrEmpty(clipName))
        {
            return null;
        }

        if (target == null)
        {
            return $"Preview clip '{clipName}' needs a Preview entity; the effect plays without it.";
        }

        if (PreviewClipLookup.FindSkinnedMesh(target) == null)
        {
            return $"Preview clip '{clipName}': preview entity '{target.Name}' has no skinned mesh; the effect plays without the clip.";
        }

        return PreviewClipLookup.FindClip(target, clipName) == null
            ? $"Preview clip '{clipName}' is not a clip of preview entity '{target.Name}'; the stand-in keeps its pose."
            : null;
    }

    private void AdvanceStep()
    {
        PreviewSceneCaptures.TakeDue(_world);
        if (_clipPlaying)
        {
            // The clip of this step is posed before the effect reads it (ADR-0376).
            _clipDirector!.Step();
        }

        _director!.Step();
        _stepIndex++;
        HideOriginal();
        // The stand-in's pose must depend on the step, not on how host frames group steps.
        _world.Update(1f / _directorRate);
        NoteClipFailure();
    }

    private void AdvanceWorldTime(float seconds)
    {
        PreviewSceneCaptures.TakeDue(_world);
        _elapsedSeconds += seconds;
        _world.Update(seconds);
        HideOriginal();
        NoteClipFailure();
    }

    private void HideOriginal()
    {
        if (!HidesCapturedTarget || _hiddenOriginal != null || _asset == null || (CapturedTarget ?? Target) is not { IsVisible: true } entity)
        {
            return;
        }

        foreach (VisualEffectCapture capture in _asset.Captures)
        {
            if (ElapsedSeconds >= capture.StartSeconds - EffectTrack.StepSnapSeconds && ShowsCapturedTarget(capture))
            {
                entity.IsVisible = false;
                _hiddenOriginal = entity;
                return;
            }
        }
    }

    private void StartClip(Entity? target, VisualEffectAsset asset)
    {
        StopClip();
        if (string.IsNullOrEmpty(ClipName))
        {
            ReleaseClipDirector();
            return;
        }

        string? problem = CheckClip(target, ClipName);
        if (problem != null)
        {
            ClipFailure = problem;
            return;
        }

        EnsureClipDirector();
        var playClip = new PlayClipCutsceneActionData
        {
            EntityName = "$" + TargetRole,
            Clip = ClipName,
            Speed = ClipSpeed,
            Loop = ClipLoop,
            Wait = PlayClipWait.None,
        };

        // A driven clip is posed only while its play runs: the play waits beyond the end of the effect.
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(playClip);
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = (float)asset.DurationSeconds + ClipHoldMarginSeconds });
        var cutscene = new CutsceneAsset { Name = "Preview clip", RootAction = sequence };
        cutscene.Roles.Add(TargetRole);

        _clipPlayFailed = false;
        _clipDirector!.Play(cutscene, new Dictionary<string, Entity>(StringComparer.Ordinal) { [TargetRole] = target! });
        var snapshot = _clipDirector.GetDebugSnapshot();
        if (snapshot.State == CutsceneRuntimeState.Invalid)
        {
            ClipFailure = DescribeInvalidClip(snapshot);
            return;
        }

        _clipPlaying = true;
        if (_directorRate > 0)
        {
            _clipDirector.Step();
        }

        NoteClipFailure();
    }

    private string DescribeInvalidClip(CutsceneDebugSnapshot snapshot)
    {
        var errors = new List<string>(snapshot.ValidationMessages.Count);
        for (int index = 0; index < snapshot.ValidationMessages.Count; index++)
        {
            errors.Add(snapshot.ValidationMessages[index].Message);
        }

        return errors.Count == 0
            ? $"Preview clip '{ClipName}' cannot play."
            : $"Preview clip '{ClipName}' cannot play: {string.Join("; ", errors)}";
    }

    // Read once the play has failed: the reason is in the debug state of the director, which is built only then.
    private void NoteClipFailure()
    {
        if (!_clipPlayFailed || ClipFailure.Length > 0 || _clipDirector == null)
        {
            return;
        }

        string reason = _clipDirector.GetDebugSnapshot().ActiveActionStopReason;
        ClipFailure = string.IsNullOrEmpty(reason)
            ? $"Preview clip '{ClipName}' stopped playing."
            : $"Preview clip '{ClipName}' stopped playing: {reason}";
        _clipPlaying = false;
    }

    private void OnClipEnded(object? sender, CutsceneEndedEventArgs args)
    {
        if (args.State == CutsceneRuntimeState.Failed)
        {
            _clipPlayFailed = true;
        }
    }

    private void StopClip()
    {
        _clipPlaying = false;
        _clipPlayFailed = false;
        if (_clipDirector != null && !_clipDirector.IsReleased)
        {
            _clipDirector.Stop();
        }
    }

    private void EnsureClipDirector()
    {
        int rate = Math.Max(0, _directorRate);
        if (_clipDirector != null && rate == _clipDirectorRate && !_clipDirector.IsReleased)
        {
            return;
        }

        ReleaseClipDirector();
        _clipDirectorRate = rate;
        _clipDirector = rate > 0
            ? _world.RuntimeSystems.CreateCutsceneDirector(rate, sampleClipAnchorPoses: true)
            : _world.RuntimeSystems.CreateCutsceneDirector();
        _clipDirector.Ended += _clipEndedHandler;
    }

    private void ReleaseClipDirector()
    {
        _clipPlaying = false;
        _clipPlayFailed = false;
        if (_clipDirector != null)
        {
            _clipDirector.Ended -= _clipEndedHandler;
            if (!_clipDirector.IsReleased)
            {
                _world.RuntimeSystems.ReleaseCutsceneDirector(_clipDirector);
            }
        }

        _clipDirector = null;
        _clipDirectorRate = -1;
    }

    // An effect that ended by itself: a loop starts it again at the next update, so that its last picture is seen.
    private void NoteEnd()
    {
        if (_asset != null && _effectId > 0 && !HasEffect)
        {
            HasEnded = true;
        }
    }

    private void StopEffect()
    {
        CancelReplay();
        if (_director != null && _effectId > 0)
        {
            _director.StopEffect(_effectId);
        }

        _effectId = 0;
        if (_hiddenOriginal != null)
        {
            _hiddenOriginal.IsVisible = true;
            _hiddenOriginal = null;
        }

        StopClip();
    }

    private void EnsureDirector()
    {
        int rate = Math.Max(0, StepsPerSecond);
        if (_director != null && rate == _directorRate)
        {
            return;
        }

        ReleaseDirector();
        _directorRate = rate;
        _director = rate > 0 ? _world.RuntimeSystems.CreateCutsceneDirector(rate) : _world.RuntimeSystems.CutsceneDirector;
        _director.EffectHost = _host;
    }

    private void ReleaseDirector()
    {
        if (_director != null && _directorRate > 0 && !_director.IsReleased)
        {
            _director.StopEffects();
            _world.RuntimeSystems.ReleaseCutsceneDirector(_director);
        }
        else
        {
            _director?.StopEffects();
        }

        if (_director != null)
        {
            _director.EffectHost = null;
            _director.RandomSeed = null;
        }

        _director = null;
        _directorRate = -1;
    }

    // An effect uses the screen effects of its host and nothing else.
    private sealed class PreviewHost : ICutsceneEffectHost
    {
        public AudioService Audio => null!;

        public ScreenEffectService ScreenEffects { get; } = new();

        public bool AllowGameRequest(CutsceneActionData action) => false;
    }
}
