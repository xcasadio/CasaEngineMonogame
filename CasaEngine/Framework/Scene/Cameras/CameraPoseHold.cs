using CasaEngine.Core.Math;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Cameras;

/// <summary>
/// The pose of a perspective camera while cutscenes and camera tracks use it (ADR-0609 D6): kept when the first of them takes the
/// camera, written back when the last one gives it back. When the reading ran to its end and the camera is drawn on a clock, what it
/// posed last is still drawn up to its place, as the last interval of a camera track is (ADR-0370): the logic has its pose back at once.
/// </summary>
internal sealed class CameraPoseHold : IRenderInterpolated
{
    private enum LastInterval
    {
        None,

        // The step the camera was given back at is not committed: the interval before it is still drawn.
        BeforeStep,

        // The step is committed: the way to the last pose is drawn.
        ToLastPose,
    }

    private readonly List<object> _holders = new(2);
    private PerspectiveCameraComponent _camera;
    private CameraTrackPose _keptPose;
    private Vector3? _keptTarget;

    private LastInterval _stage;
    private RenderInterpolationClock _clock;
    private RenderTransformSample _previous;
    private RenderTransformSample _current;
    private RenderTransformSample _last;
    private CameraTrackPose _lastPose;
    private Vector3? _lastTarget;
    private bool _isLastDrawn;

    public bool IsHeld => _holders.Count > 0;

    /// <summary>Adds a reader of the camera. Returns true for the first one, which keeps the pose the camera has now.</summary>
    public bool Take(object holder, PerspectiveCameraComponent camera)
    {
        if (_holders.Contains(holder))
        {
            return false;
        }

        _holders.Add(holder);
        if (_holders.Count > 1)
        {
            return false;
        }

        EndLastInterval();
        _camera = camera;
        _keptPose = PoseOf(camera);
        _keptTarget = camera.KeptTarget;
        return true;
    }

    /// <summary>
    /// Removes a reader. Returns true for the last one: the camera then has the pose it was taken with. With
    /// <paramref name="drawsToItsEnd"/>, the last pose of the reader is still drawn first, when the camera is on a clock.
    /// </summary>
    public bool Release(object holder, bool drawsToItsEnd)
    {
        if (!_holders.Remove(holder) || _holders.Count > 0)
        {
            return false;
        }

        PerspectiveCameraComponent camera = _camera;
        _lastPose = PoseOf(camera);
        _lastTarget = camera.KeptTarget;
        _isLastDrawn = drawsToItsEnd && StartLastInterval(camera);
        Write(camera, _keptPose, _keptTarget);
        camera.NoteCut();
        if (_isLastDrawn)
        {
            camera.LocalTransform.ResetRenderInterpolation();
        }
        else
        {
            camera.SetTrackRenderSource(null);
            camera.ResetTransformInterpolation();
        }

        return true;
    }

    /// <summary>
    /// Takes the camera again for a reader that goes on from the one that just gave it back, before any picture of it: the camera is
    /// where that one left it, drawn as if it had not been given back. The pose it has now, which the game may have chosen since, is
    /// the one it gets in the end. Does nothing for a camera that was never taken.
    /// </summary>
    public void TakeBack(object holder)
    {
        if (_camera is not { } camera || _holders.Contains(holder))
        {
            return;
        }

        _holders.Add(holder);
        if (_holders.Count > 1)
        {
            return;
        }

        EndLastInterval();
        _keptPose = PoseOf(camera);
        _keptTarget = camera.KeptTarget;
        Write(camera, _lastPose, _lastTarget);
        camera.ForgetCut();
        if (_isLastDrawn)
        {
            camera.TakeTrackPresentationBack();
            camera.LocalTransform.RestoreRenderStates(_previous, _current);
        }
        else
        {
            camera.ResetTransformInterpolation();
        }
    }

    /// <summary>The pose to draw while the last interval of the reader is; false once the camera is drawn at its own pose.</summary>
    public bool TryGetDrawnPose(out CameraTrackPose pose)
    {
        pose = default;
        if (_stage == LastInterval.None || !ReferenceEquals(_camera.RenderInterpolationClock, _clock)
            || _clock is not { IsEnabled: true, IsRenderScopeOpen: true })
        {
            return false;
        }

        float alpha = _clock.Alpha;
        if (_stage == LastInterval.ToLastPose && alpha >= 1f)
        {
            return false;
        }

        RenderTransformSample drawn = _stage == LastInterval.BeforeStep
            ? RenderTransformSample.Blend(_previous, _current, alpha)
            : RenderTransformSample.Blend(_previous, _last, alpha);
        pose = new CameraTrackPose(
            drawn.Position, drawn.Orientation, _lastPose.FieldOfView, true, _lastPose.NearPlane, _lastPose.FarPlane);
        return true;
    }

    /// <summary>Leaves the clock once the last interval is drawn. Not done by the step itself: the clock is then going through its states.</summary>
    public void Update()
    {
        if (_clock != null && _stage == LastInterval.None)
        {
            EndLastInterval();
        }
    }

    /// <summary>The entity of the camera was moved with its world.</summary>
    public void Shift(Vector3 offset)
    {
        if (_camera == null || _camera.SpatialParent != null)
        {
            return;
        }

        _keptPose = Shifted(_keptPose, offset);
        _lastPose = Shifted(_lastPose, offset);
        _previous = _previous with { Position = _previous.Position + offset };
        _current = _current with { Position = _current.Position + offset };
        _last = _last with { Position = _last.Position + offset };
    }

    /// <summary>Forgets the readers and the pose, and leaves the camera as it is.</summary>
    public void Clear()
    {
        _holders.Clear();
        EndLastInterval();
        _camera = null;
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        switch (_stage)
        {
            case LastInterval.BeforeStep when _last == _current:
                // The last pose was committed before the camera was given back: its interval was just drawn.
                _stage = LastInterval.None;
                break;

            case LastInterval.BeforeStep:
                _previous = keepPrevious ? _previous : RenderTransformSample.Blend(_previous, _current, fromAlpha);
                _stage = LastInterval.ToLastPose;
                break;

            case LastInterval.ToLastPose when !keepPrevious:
                _stage = LastInterval.None;
                break;

            default:
                return;
        }

        // The pose given back, or the one the game chose since, is a cut: it is not on the way from the previous one.
        _camera.LocalTransform.ResetRenderInterpolation();
    }

    private bool StartLastInterval(PerspectiveCameraComponent camera)
    {
        if (camera.RenderInterpolationClock is not { IsEnabled: true } clock
            || !camera.LocalTransform.TryGetRenderStates(out _previous, out _current))
        {
            return false;
        }

        _last = camera.LocalTransform.LogicSample;
        if (camera.GiveTrackPresentationBack(isLastPoseCommitted: _last == _current))
        {
            // The camera presents the track itself, at the time of the picture.
            return true;
        }

        _stage = LastInterval.BeforeStep;
        _clock = clock;
        clock.Attach(this);
        camera.LastHeldInterval = this;
        return true;
    }

    private void EndLastInterval()
    {
        _stage = LastInterval.None;
        _clock?.Detach(this);
        _clock = null;
        if (_camera != null && ReferenceEquals(_camera.LastHeldInterval, this))
        {
            _camera.LastHeldInterval = null;
        }
    }

    private static CameraTrackPose PoseOf(PerspectiveCameraComponent camera)
        => new(camera.LocalPosition, camera.LocalOrientation, camera.FieldOfView, true, camera.NearPlane, camera.FarPlane);

    private static CameraTrackPose Shifted(in CameraTrackPose pose, Vector3 offset)
        => new(pose.Position + offset, pose.Rotation, pose.FieldOfView, true, pose.NearPlane, pose.FarPlane);

    private static void Write(PerspectiveCameraComponent camera, in CameraTrackPose pose, Vector3? target)
    {
        camera.LocalPosition = pose.Position;
        camera.LocalOrientation = pose.Rotation;
        camera.FieldOfView = pose.FieldOfView;
        camera.SetDepthRange(pose.NearPlane, pose.FarPlane);
        if (target is { } point)
        {
            camera.SetKeptTarget(point);
        }
        else
        {
            camera.ClearKeptTarget();
        }
    }
}
