using CasaEngine.Core.Logging;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The live state of one point (eye or focus) of a camera shot (ADR-0328): where it comes from, its transition law, and its
/// value now. Built when the action starts; <see cref="Advance"/> runs once per pose pass of the director and allocates nothing.
/// </summary>
internal sealed class CameraShotPointState
{
    private readonly World _world;
    private readonly bool _isEye;
    private readonly Vector3? _fixed;
    private readonly CutsceneActionCoroutineFactory.SoundSource[] _sources;
    private readonly bool _follow;
    private readonly bool _relative;
    private readonly bool _anchorHeight;
    private readonly Vector3 _up;
    private readonly Vector3 _offset;
    private readonly string _description;
    private readonly string _cutsceneName;
    private Vector3 _start;
    private bool _hasStart;
    private double _elapsed;
    private long _lastTick = long.MinValue;
    private Vector3 _lastAnchor;
    private bool _hasAnchor;
    private bool _lostWarned;

    public CameraShotPointState(
        World world,
        bool isEye,
        Vector3? fixedPosition,
        CutsceneActionCoroutineFactory.SoundSource[] sources,
        bool follow,
        bool relative,
        bool anchorHeight,
        Vector3 up,
        Vector3 offset,
        CameraShotTransitionData transition,
        string description,
        string cutsceneName)
    {
        _world = world;
        _isEye = isEye;
        _fixed = fixedPosition;
        _sources = sources;
        _follow = follow;
        _relative = relative;
        _anchorHeight = anchorHeight;
        _up = up;
        _offset = offset;
        _description = description;
        _cutsceneName = cutsceneName;
        Curve = transition.Curve;
        Seconds = transition.Seconds;
        HalfLifeSeconds = transition.HalfLifeSeconds;
        Tolerance = transition.Tolerance;
    }

    public CameraShotCurve Curve { get; }

    public float Seconds { get; }

    public float HalfLifeSeconds { get; }

    public float Tolerance { get; }

    /// <summary>True when the anchor of this point is the other point of the shot (ADR-0360): its centre is passed to <see cref="Advance"/>.</summary>
    public bool IsRelative => _relative;

    /// <summary>The pass at which this point starts: its first pose is at elapsed zero.</summary>
    public long StartTick { get; set; }

    /// <summary>True once posed at least once.</summary>
    public bool Started { get; private set; }

    /// <summary>True when the point is on its value: the cut applied, the timed law ended, or the damped gap fell under the tolerance.</summary>
    public bool Finished { get; private set; }

    /// <summary>True once another shot replaced this point, or its shot ended: it is not posed any more.</summary>
    public bool Dead { get; set; }

    /// <summary>True when the last <see cref="Advance"/> was the first pose of a cut.</summary>
    public bool JustCut { get; private set; }

    /// <summary>The value of the point at the last pass.</summary>
    public Vector3 Current { get; private set; }

    /// <summary>Starts this point from the live value of the point it replaces.</summary>
    public void StartFrom(Vector3 value)
    {
        _start = value;
        _hasStart = true;
    }

    /// <summary>
    /// Poses the point for the pass <paramref name="tick"/>; a second call at the same pass does nothing.
    /// <paramref name="centre"/> is the anchor of a relative point (ADR-0360): the focus of this pass, else the kept target of
    /// the camera; null when there is none, which reads as a lost source. Ignored by the other points.
    /// </summary>
    public void Advance(CutsceneDirector director, PerspectiveCameraComponent camera, long tick, float dt, Vector3? centre = null)
    {
        if (tick <= _lastTick)
        {
            return;
        }

        _lastTick = tick;
        bool first = !Started;
        JustCut = false;

        Vector3 anchor;
        if (!first && !_follow && _hasAnchor)
        {
            anchor = _lastAnchor;
        }
        else if (TryReadAnchor(centre, out anchor))
        {
            if (!_anchorHeight)
            {
                // ADR-0360 P4: the anchor gives no height; the offset gives a height of the world.
                anchor -= _up * Vector3.Dot(anchor, _up);
            }

            _lastAnchor = anchor;
            _hasAnchor = true;
        }
        else
        {
            if (!_lostWarned)
            {
                _lostWarned = true;
                Logs.WriteWarning($"CameraShot of cutscene '{_cutsceneName}': {_description} cannot be read any more; the point keeps its last value.");
            }

            if (!_hasAnchor)
            {
                // The kept anchor is taken as already locked (ADR-0360 P4), so that the point keeps its live value without a step.
                _lastAnchor = LiveValue(camera, null) - _offset;
                _hasAnchor = true;
            }

            anchor = _lastAnchor;
        }

        Vector3 target = anchor + _offset;
        bool manual = director.IsManualClock;
        if (first)
        {
            if (!_hasStart)
            {
                _start = LiveValue(camera, target);
            }

            Current = _start;
            _elapsed = 0d;
            Started = true;
        }
        else
        {
            _elapsed = manual ? (double)(tick - StartTick) / director.StepsPerSecond : _elapsed + dt;
        }

        switch (Curve)
        {
            case CameraShotCurve.Cut:
                Current = target;
                Finished = true;
                JustCut = first;
                break;

            case CameraShotCurve.Damp:
                Current = CameraShotBlend.Damp(Current, target, first ? 0f : dt, HalfLifeSeconds, Tolerance, out bool dampFinished);
                Finished = dampFinished;
                break;

            default:
                float duration = manual && Seconds > 0f ? (float)((double)director.StepsFor(Seconds) / director.StepsPerSecond) : Seconds;
                Current = CameraShotBlend.Timed(Curve, _start, target, (float)_elapsed, duration, out bool timedFinished);
                Finished = timedFinished;
                break;
        }
    }

    private bool TryReadAnchor(Vector3? centre, out Vector3 anchor)
    {
        if (_relative)
        {
            anchor = centre.GetValueOrDefault();
            return centre.HasValue;
        }

        if (_fixed.HasValue)
        {
            anchor = _fixed.Value;
            return true;
        }

        Vector3 sum = Vector3.Zero;
        for (int index = 0; index < _sources.Length; index++)
        {
            CutsceneActionCoroutineFactory.SoundSource source = _sources[index];
            if (!CutsceneActionCoroutineFactory.IsEntityInWorld(_world, source.Entity))
            {
                anchor = default;
                return false;
            }

            System.Numerics.Vector3 position;
            if (source.Mesh != null)
            {
                var pose = source.Mesh.CameraAnchorPose;
                if (pose == null || !ReferenceEquals(pose.Skeleton, source.Skeleton))
                {
                    anchor = default;
                    return false;
                }

                Vector3 world = Vector3.Transform(pose.GetTransform(source.Joint).Translation, source.Mesh.WorldMatrixWithScale);
                position = new System.Numerics.Vector3(world.X, world.Y, world.Z);
            }
            else if (!CutsceneActionCoroutineFactory.TryGetSoundSourcePosition(source, out position))
            {
                anchor = default;
                return false;
            }

            sum += new Vector3(position.X, position.Y, position.Z);
        }

        anchor = sum / _sources.Length;
        return true;
    }

    /// <summary>
    /// What the camera shows now for this point, when nothing of a shot did before (ADR-0328 P5): the position of the camera for
    /// the eye; for the focus the target kept on the camera, else a point in front of the camera at the distance of
    /// <paramref name="toward"/> (one unit when null).
    /// </summary>
    private Vector3 LiveValue(PerspectiveCameraComponent camera, Vector3? toward)
    {
        if (_isEye)
        {
            return camera.LocalPosition;
        }

        if (camera.KeptTarget.HasValue)
        {
            return camera.KeptTarget.Value;
        }

        float distance = toward.HasValue ? Vector3.Distance(camera.LocalPosition, toward.Value) : 1f;
        if (!(distance > 1e-6f))
        {
            distance = 1f;
        }

        return camera.LocalPosition + Vector3.Transform(Vector3.Forward, camera.LocalOrientation) * distance;
    }
}

/// <summary>
/// The camera shot that lives on one camera (ADR-0328 P4): its eye point and its focus point, each replaced by the next shot
/// that gives one, from the value the point has at that step. The director poses it once per pass, after the actions.
/// </summary>
internal sealed class CameraShotRuntime
{
    private readonly CameraTrackComponent _track;
    private readonly int _trackGeneration;
    private bool _lookWarned;

    public CameraShotRuntime(PerspectiveCameraComponent camera, CameraTrackComponent track, int playToken)
    {
        Camera = camera;
        _track = track;
        _trackGeneration = track?.PlayGeneration ?? 0;
        PlayToken = playToken;
    }

    public PerspectiveCameraComponent Camera { get; }

    public int PlayToken { get; }

    public CameraShotPointState Eye { get; private set; }

    public CameraShotPointState Focus { get; private set; }

    /// <summary>False once a track of the camera was played after this shot started (P8): the track owns the camera.</summary>
    public bool OwnsCamera => _track == null || _track.PlayGeneration == _trackGeneration;

    /// <summary>
    /// Puts the points of a new shot in place of the live ones. A replaced point is first advanced to <paramref name="tick"/>,
    /// the pass of the step the new shot starts on, so that the new point continues from the value the old one has at that step.
    /// The focus goes first (ADR-0360 P2): a replaced eye that is relative to the focus is advanced around the focus of that
    /// same pass, the old focus advanced to it (a replaced focus starts from that value and is not read before its first pose).
    /// </summary>
    public void Install(CameraShotPointState eye, CameraShotPointState focus, PerspectiveCameraComponent camera, CutsceneDirector director, long tick, float dt)
    {
        Vector3? centre = null;
        if (eye != null && Eye != null && Eye.IsRelative)
        {
            Focus?.Advance(director, camera, tick, dt);
            centre = CentreOf(Focus, camera);
        }

        Focus = Replace(Focus, focus, camera, director, tick, dt, null);
        Eye = Replace(Eye, eye, camera, director, tick, dt, centre);
    }

    /// <summary>The centre of a relative eye (ADR-0360 P1): the focus once posed, else the target kept by the camera.</summary>
    private static Vector3? CentreOf(CameraShotPointState focus, PerspectiveCameraComponent camera)
        => focus != null && focus.Started ? focus.Current : camera.KeptTarget;

    private static CameraShotPointState Replace(CameraShotPointState old, CameraShotPointState replacement, PerspectiveCameraComponent camera, CutsceneDirector director, long tick, float dt, Vector3? centre)
    {
        if (replacement == null)
        {
            return old;
        }

        replacement.StartTick = tick;
        if (old != null)
        {
            old.Advance(director, camera, tick, dt, centre);
            replacement.StartFrom(old.Current);
            old.Dead = true;
        }

        return replacement;
    }

    /// <summary>Marks the points dead, so that the actions that wait for them end.</summary>
    public void Kill()
    {
        if (Eye != null)
        {
            Eye.Dead = true;
        }

        if (Focus != null)
        {
            Focus.Dead = true;
        }
    }

    /// <summary>Poses the camera for the pass <paramref name="tick"/>. Returns true when a point took its value by a cut on this pass.</summary>
    public bool Pose(CutsceneDirector director, long tick, float dt, Vector3 up, string cutsceneName)
    {
        PerspectiveCameraComponent camera = Camera;

        // ADR-0360 P2: the focus first, so that an eye relative to it turns around the focus of this same pass.
        Focus?.Advance(director, camera, tick, dt);
        Eye?.Advance(director, camera, tick, dt, CentreOf(Focus, camera));

        Vector3 eye = Eye != null ? Eye.Current : camera.LocalPosition;
        camera.LocalPosition = eye;
        Vector3? focus = Focus != null ? Focus.Current : camera.KeptTarget;
        if (focus.HasValue)
        {
            if (CameraShotBlend.TryLookAt(eye, focus.Value, up, out Quaternion orientation))
            {
                camera.LocalOrientation = orientation;
            }
            else if (!_lookWarned)
            {
                _lookWarned = true;
                Logs.WriteWarning($"CameraShot of cutscene '{cutsceneName}': the focus is at the eye or straight above or below it; the camera keeps its orientation.");
            }

            camera.SetKeptTarget(focus.Value);
        }

        return (Eye != null && Eye.JustCut) || (Focus != null && Focus.JustCut);
    }
}
