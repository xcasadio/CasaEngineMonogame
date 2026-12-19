#nullable enable

using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices.Effects;

/// <summary>
/// Plays a <see cref="VisualEffectAsset"/> in a world for an editor preview (ADR-0324): lecture, pause, one step at a time,
/// restart and loop, on the clock a game would give it. With <see cref="StepsPerSecond"/> above zero the effect is played by a
/// cutscene director on a game-driven clock, one whole step at a time (the way a game with a fixed logic rate plays it); with
/// zero it follows the time of the world. The playback owns the director and the effect it started, not the world.
/// </summary>
/// <remarks>
/// The elements that name a <c>$role</c> are bound to <see cref="Target"/>, and the elements that have no anchor are placed on
/// it (at the origin when there is no target). An effect that cannot start (an entity that is not there, a model that cannot be
/// loaded) leaves its reason in <see cref="Failure"/> and shows nothing.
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

    private readonly World _world;
    private CutsceneDirector? _director;
    private int _directorRate = -1;
    private VisualEffectAsset? _asset;
    private int _effectId;
    private int _stepIndex;
    private double _elapsedSeconds;
    private float _accumulator;
    private double? _replayTargetSeconds;
    private bool _paused;
    private bool _disposed;

    public VisualEffectPreviewPlayback(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
    }

    /// <summary>Steps per second of the clock the effect is played on, or 0 for the time of the world. Takes effect at the next <see cref="Start"/>.</summary>
    public int StepsPerSecond { get; set; } = DefaultStepsPerSecond;

    /// <summary>True restarts the effect when it ends.</summary>
    public bool Loop { get; set; } = true;

    /// <summary>The entity the roles of the effect are bound to, and that places the elements without anchor; null for none.</summary>
    public Entity? Target { get; set; }

    /// <summary>Why the last <see cref="Start"/> did not start the effect, or an empty string.</summary>
    public string Failure { get; private set; } = string.Empty;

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

        _effectId = _director!.PlayEffect(asset, anchor, roles);
        if (_effectId == 0)
        {
            Failure = _director.LastEffectFailure ?? "The effect did not start.";
            return false;
        }

        _world.Update(0f);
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
        _disposed = true;
    }

    private void AdvanceStep()
    {
        _director!.Step();
        _stepIndex++;
        // The stand-in's pose must depend on the step, not on how host frames group steps.
        _world.Update(1f / _directorRate);
    }

    private void AdvanceWorldTime(float seconds)
    {
        _elapsedSeconds += seconds;
        _world.Update(seconds);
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

        _director = null;
        _directorRate = -1;
    }
}
