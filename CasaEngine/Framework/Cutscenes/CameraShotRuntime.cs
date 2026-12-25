using CasaEngine.Core.Logging;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The live state of one point (eye or focus) of a camera shot (ADR-0355): where it comes from, its transition law, and its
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
    private readonly bool _hasOrbit;
    private readonly float _orbitDegrees;
    private readonly float _orbitRadius;
    private readonly float _orbitHeight;
    private readonly float _orbitDegreesPerSecond;
    private readonly float _orbitRadiusPerSecond;
    private readonly float _orbitHeightPerSecond;
    private readonly bool _holdAtEnd;
    private readonly string _description;
    private readonly string _cutsceneName;
    private Vector3 _start;
    private bool _hasStart;
    private double _elapsed;
    private long _lastTick = long.MinValue;
    private Vector3 _lastAnchor;
    private bool _hasAnchor;
    private bool _lostWarned;
    private bool _held;
    private Mark _mark;

    // What the last Advance started from.
    private readonly record struct Mark(
        long LastTick, double Elapsed, bool Started, Vector3 Current, bool Finished, bool JustCut,
        Vector3 LastAnchor, bool HasAnchor, bool Held);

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
        CameraShotOrbitData orbit,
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
        _hasOrbit = !orbit.IsDefault;
        _orbitDegrees = orbit.Degrees;
        _orbitRadius = orbit.Radius;
        _orbitHeight = orbit.Height;
        _orbitDegreesPerSecond = orbit.DegreesPerSecond;
        _orbitRadiusPerSecond = orbit.RadiusPerSecond;
        _orbitHeightPerSecond = orbit.HeightPerSecond;
        OrbitSeconds = orbit.Seconds;
        _holdAtEnd = orbit.HoldAtEnd;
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

    /// <summary>Seconds of the clock the orbit offset moves (ADR-0387 P5); zero when it does not.</summary>
    public float OrbitSeconds { get; }

    /// <summary>True when the anchor of this point is the other point of the shot (ADR-0387): its centre is passed to <see cref="Advance"/>.</summary>
    public bool IsRelative => _relative;

    /// <summary>The pass at which this point starts: its first pose is at elapsed zero.</summary>
    public long StartTick { get; set; }

    /// <summary>True when the value of this point can move with an entity from one pass to the next.</summary>
    public bool FollowsEntity => _follow && !_fixed.HasValue;

    /// <summary>True when the last step of the physics moved an entity this point follows (ADR-0499).</summary>
    public bool MovedByPhysicsStep()
    {
        if (!FollowsEntity || _sources == null)
        {
            return false;
        }

        for (int index = 0; index < _sources.Length; index++)
        {
            if (CutsceneActionCoroutineFactory.IsMovedByStep(_world, _sources[index]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Takes back the pass <paramref name="tick"/>, so that it can be run again from the same state (ADR-0499): the law of the
    /// point then advances once for the pass, however many times it is run. Does nothing for a point not posed at that pass.
    /// </summary>
    public void Rewind(long tick)
    {
        if (_lastTick != tick)
        {
            return;
        }

        _lastTick = _mark.LastTick;
        _elapsed = _mark.Elapsed;
        Started = _mark.Started;
        Current = _mark.Current;
        Finished = _mark.Finished;
        JustCut = _mark.JustCut;
        _lastAnchor = _mark.LastAnchor;
        _hasAnchor = _mark.HasAnchor;
        _held = _mark.Held;
    }

    /// <summary>The world was shifted since the last pass: what a following point would be taken back to is shifted too.</summary>
    public void ShiftMark(Vector3 offset)
    {
        if (FollowsEntity)
        {
            _mark = _mark with { Current = _mark.Current + offset, LastAnchor = _mark.LastAnchor + offset };
            _start += offset;
        }
    }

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
    /// <paramref name="centre"/> is the anchor of a relative point (ADR-0387): the focus of this pass, else the kept target of
    /// the camera; null when there is none, which reads as a lost source. Ignored by the other points.
    /// </summary>
    public void Advance(CutsceneDirector director, PerspectiveCameraComponent camera, long tick, float dt, Vector3? centre = null)
    {
        if (tick <= _lastTick)
        {
            return;
        }

        _mark = new Mark(_lastTick, _elapsed, Started, Current, Finished, JustCut, _lastAnchor, _hasAnchor, _held);
        _lastTick = tick;
        bool first = !Started;
        JustCut = false;
        bool manual = director.IsManualClock;
        if (!first)
        {
            _elapsed = manual ? (double)(tick - StartTick) / director.StepsPerSecond : _elapsed + dt;
        }

        // ADR-0387 P5: the orbit runs on the time of the shot, bounded by its duration rounded to whole steps like a transition.
        double elapsed = first ? 0d : _elapsed;
        double orbitDuration = manual && OrbitSeconds > 0f ? (double)director.StepsFor(OrbitSeconds) / director.StepsPerSecond : OrbitSeconds;
        Vector3 orbitOffset = _hasOrbit ? OrbitOffsetAt(Math.Min(elapsed, orbitDuration)) : Vector3.Zero;

        Vector3 anchor;
        if (!first && (!_follow || _held) && _hasAnchor)
        {
            anchor = _lastAnchor;
        }
        else if (TryReadAnchor(centre, out anchor))
        {
            if (!_anchorHeight)
            {
                // ADR-0387 P4: the anchor gives no height; the offset gives a height of the world.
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
                // The kept anchor is taken as already locked (ADR-0387 P4) and without the orbit of this pass, so that the point
                // keeps its live value without a step.
                _lastAnchor = LiveValue(camera, null) - _offset - orbitOffset;
                _hasAnchor = true;
            }

            anchor = _lastAnchor;
        }

        // ADR-0387 P8: the anchor read at the pass where the orbit ends is the last one.
        if (_holdAtEnd && elapsed >= orbitDuration)
        {
            _held = true;
        }

        Vector3 target = anchor + _offset + orbitOffset;
        if (first)
        {
            if (!_hasStart)
            {
                _start = LiveValue(camera, target);
                _hasStart = true;
            }

            Current = _start;
            _elapsed = 0d;
            Started = true;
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

    private Vector3 OrbitOffsetAt(double seconds)
        => OrbitOffset(
            _up,
            _orbitDegrees + _orbitDegreesPerSecond * seconds,
            _orbitRadius + _orbitRadiusPerSecond * seconds,
            _orbitHeight + _orbitHeightPerSecond * seconds);

    /// <summary>
    /// The orbit offset of ADR-0387 P6: <paramref name="radius"/> along the world direction at <paramref name="degrees"/> about
    /// <paramref name="up"/>, plus <paramref name="height"/> along it. 0 degrees is the +Z side (the projection of +Z on the plane
    /// perpendicular to the up axis, +X when it is null), positive by the right-hand rule: with Y up, (r sin a, h, r cos a).
    /// </summary>
    internal static Vector3 OrbitOffset(Vector3 up, double degrees, double radius, double height)
    {
        Vector3 reference = Vector3.Backward - up * Vector3.Dot(Vector3.Backward, up);
        reference = reference.LengthSquared() > 1e-12f ? Vector3.Normalize(reference) : Vector3.Right;
        Vector3 side = Vector3.Cross(up, reference);
        double radians = degrees * (Math.PI / 180d);
        return reference * (float)(radius * Math.Cos(radians)) + side * (float)(radius * Math.Sin(radians)) + up * (float)height;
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
    /// What the camera shows now for this point, when nothing of a shot did before (ADR-0355 P5): the position of the camera for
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
/// The camera shot that lives on one camera (ADR-0355 P4): its eye point and its focus point, each replaced by the next shot
/// that gives one, from the value the point has at that step. The director poses it once per pass, after the actions.
/// </summary>
internal sealed class CameraShotRuntime : IPhysicsPoseFollower
{
    private readonly CameraTrackComponent _track;
    private readonly int _trackGeneration;
    private bool _lookWarned;

    // The last pass, and the pose it left on the camera (ADR-0499).
    private CutsceneDirector _director;
    private long _tick;
    private float _dt;
    private Vector3 _up;
    private string _cutsceneName;
    private Vector3 _posedPosition;
    private Quaternion _posedOrientation;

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
    /// The focus goes first (ADR-0387 P2): a replaced eye that is relative to the focus is advanced around the focus of that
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

    /// <summary>The centre of a relative eye (ADR-0387 P1): the focus once posed, else the target kept by the camera.</summary>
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

    // ADR-0499: the same pass, run again with the entities where the physics left them.
    void IPhysicsPoseFollower.FollowPhysicsPose()
    {
        // A shot that ended since, or a camera something else posed, is left as it is.
        if (Eye is { Dead: true } || Focus is { Dead: true } || !OwnsCamera
            || !(Eye?.MovedByPhysicsStep() == true || Focus?.MovedByPhysicsStep() == true)
            || Camera.LocalPosition != _posedPosition || Camera.LocalOrientation != _posedOrientation)
        {
            return;
        }

        Focus?.Rewind(_tick);
        Eye?.Rewind(_tick);
        if (Pose(_director, _tick, _dt, _up, _cutsceneName)
            && ReferenceEquals(Camera.RenderInterpolationClock, _director.RenderClock) && _director.RenderClock != null)
        {
            // The pass was a cut: the camera does not travel from the pose of the first run.
            Camera.ResetTransformInterpolation();
        }
    }

    void IPhysicsPoseFollower.OnShifted(IReadOnlySet<Entity> translated, Vector3 offset)
    {
        if (translated.Contains(Camera.Owner))
        {
            _posedPosition += offset;
            Eye?.ShiftMark(offset);
            Focus?.ShiftMark(offset);
        }
    }

    /// <summary>Poses the camera for the pass <paramref name="tick"/>. Returns true when a point took its value by a cut on this pass.</summary>
    public bool Pose(CutsceneDirector director, long tick, float dt, Vector3 up, string cutsceneName)
    {
        PerspectiveCameraComponent camera = Camera;

        // ADR-0387 P2: the focus first, so that an eye relative to it turns around the focus of this same pass.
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

        if ((Eye != null && Eye.FollowsEntity) || (Focus != null && Focus.FollowsEntity))
        {
            _director = director;
            _tick = tick;
            _dt = dt;
            _up = up;
            _cutsceneName = cutsceneName;
            _posedPosition = camera.LocalPosition;
            _posedOrientation = camera.LocalOrientation;
            camera.Owner?.World?.QueuePoseFollower(this);
        }

        return (Eye != null && Eye.JustCut) || (Focus != null && Focus.JustCut);
    }
}
