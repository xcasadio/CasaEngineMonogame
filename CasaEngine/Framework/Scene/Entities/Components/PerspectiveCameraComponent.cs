using System.ComponentModel;
using CasaEngine.Core.Inspection;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Math;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// The 3d camera of the engine (ADR-0149): a perspective camera posed by the transform of its component (ADR-0147).
/// Its view is the inverse of <see cref="SceneComponent.WorldMatrixNoScale"/>, parents included. It looks down its
/// local -Z axis with +Y up. <see cref="PictureOffset"/> shifts the picture without moving the point of view;
/// <see cref="PictureScale"/> stretches it, for pixels that are not square.
/// </summary>
[DisplayName("Perspective Camera")]
public class PerspectiveCameraComponent : CameraComponent, IRenderInterpolated
{
    /// <summary>Vertical field of view of a camera that does not set one, in radians (45 degrees).</summary>
    public const float DefaultFieldOfView = MathHelper.PiOver4;

    //  The world matrix the view was last computed from.
    private Matrix _viewWorldMatrix;
    private Vector2 _pictureOffset;

    //  The whole offset the projection was last computed with.
    private Vector2 _projectionPictureOffset;
    private Vector2 _pictureScale = Vector2.One;
    private float _fieldOfView = DefaultFieldOfView;

    private bool _sampleCameraTrackAtRenderTime;
    private CameraTrackComponent _renderTrack;
    private double _previousTrackPosition;
    private double _currentTrackPosition;
    private bool _capturedTrackEnd;
    private ICameraTrackFollowSource _terminalTrackFollow;
    private CameraTrackComponent _alignedTrack;
    private double _alignmentClockSeconds;
    private double _alignmentTrackSeconds;
    private double _lastDatedPosition = double.NaN;
    private double _reachedTimeAtCapture = double.NaN;
    private int _drawnTrackVersion;
    private float _drawnTrackAlpha;
    private bool _hasDrawnTrackPose;
    private bool _samplingTrackPose;
    private CameraTrackPose _drawnTrackPose;

    // The camera has its own pose back (ADR-0609 D6): the presentation of the ended track stops with its last interval.
    private bool _isTrackGivenBack;

    /// <summary>What still draws the last interval of a cutscene or a track that gave this camera its pose back, or null.</summary>
    internal CameraPoseHold LastHeldInterval { get; set; }

    /// <summary>
    /// Sample the active standalone or director-driven track at the presented time while this camera's clock is drawing.
    /// Commits capture the last pose unless the standalone owner calls <see cref="CameraTrackComponent.AlignPresentationClock"/>
    /// to use their effective dates. A driven track keeps following the drawn source during its final presentation interval.
    /// Runtime only, off by default; video tracks are unaffected.
    /// </summary>
    public bool SampleCameraTrackAtRenderTime
    {
        get => _sampleCameraTrackAtRenderTime;
        set
        {
            if (value == _sampleCameraTrackAtRenderTime)
            {
                return;
            }

            _sampleCameraTrackAtRenderTime = value;
            if (value)
            {
                ResetTrackPresentation();
                RenderInterpolationClock?.Attach(this);
            }
            else
            {
                RenderInterpolationClock?.Detach(this);
                _terminalTrackFollow = null;
                _hasDrawnTrackPose = false;
            }
        }
    }

    /// <summary>
    /// The vertical field of view, in radians. It is kept whatever the shape of the viewport: a wider viewport shows more
    /// on the sides, never less above and below (ADR-0095).
    /// </summary>
    [InspectorRange(0.1, MathHelper.Pi - 0.1)]
    public float FieldOfView
    {
        get => TryGetPresentedTrackPose(out var pose) ? pose.FieldOfView : _fieldOfView;
        set
        {
            _fieldOfView = Math.Clamp(value, 0.1f, MathHelper.Pi - 0.1f);
            _needToComputeProjectionMatrix = true;
        }
    }

    /// <summary>
    /// Shift of the picture, in fractions of the whole width and height of the viewport: a point drawn at pixel p, y down,
    /// is drawn at p + (X * width, Y * height). A positive X moves the picture to the right, a positive Y moves it down.
    /// The point of view does not move: the projection is off-centre.
    /// </summary>
    [SerializedProperty("picture_offset")]
    [InspectorAdvanced]
    public Vector2 PictureOffset
    {
        get => _pictureOffset;
        set
        {
            _pictureOffset = value;
            _needToComputeProjectionMatrix = true;
        }
    }

    /// <summary>
    /// The offset the picture is drawn with: <see cref="PictureOffset"/>, moved by the component of the entity that shifts the
    /// picture, if it has one (ADR-0609). Inside a render scope, the offset to draw.
    /// Derived at each read, never saved; <see cref="PictureOffset"/> keeps the value of its author.
    /// </summary>
    public Vector2 ShownPictureOffset
    {
        get
        {
            //  A pose presented at the time of the picture is the one of a cutscene or of a track, which frames the picture alone.
            if (TryGetPresentedTrackPose(out _) || FindPictureShift() is not { } shift)
            {
                return _pictureOffset;
            }

            return shift.ShiftPicture(this, _pictureOffset);
        }
    }

    private IPictureShift FindPictureShift()
    {
        if (Owner is not { } owner)
        {
            return null;
        }

        var components = owner.ComponentList;
        for (int index = 0; index < components.Count; index++)
        {
            if (components[index] is IPictureShift shift)
            {
                return shift;
            }
        }

        return null;
    }

    /// <summary>
    /// Scale of the picture about the point where the camera axis is drawn, before <see cref="PictureOffset"/> (ADR-0169):
    /// a point drawn n pixels right of and m pixels below that point is drawn n * X pixels right of and m * Y pixels below
    /// it. (1, 1), the default, gives square pixels; a Y below 1 makes the vertical focal length that fraction of the
    /// horizontal one. <see cref="FieldOfView"/> applies before the scale. Each component must be positive and finite.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is zero, negative, infinite or not a number.</exception>
    [SerializedProperty("picture_scale")]
    [InspectorAdvanced]
    public Vector2 PictureScale
    {
        get => _pictureScale;
        set
        {
            if (!(value.X > 0f) || !(value.Y > 0f) || !float.IsFinite(value.X) || !float.IsFinite(value.Y))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Each component of the picture scale must be positive and finite.");
            }

            _pictureScale = value;
            _needToComputeProjectionMatrix = true;
        }
    }

    public PerspectiveCameraComponent()
    {
    }

    public PerspectiveCameraComponent(PerspectiveCameraComponent other) : base(other)
    {
        _fieldOfView = other._fieldOfView;
        _pictureOffset = other._pictureOffset;
        _pictureScale = other._pictureScale;
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);

        if (_fieldOfView <= 0f)
        {
            FieldOfView = DefaultFieldOfView;
        }

        _needToComputeProjectionMatrix = true;
    }

    public override PerspectiveCameraComponent Clone()
    {
        return new PerspectiveCameraComponent(this);
    }

    protected override bool IsViewOutOfDate()
    {
        return WorldMatrixNoScale != _viewWorldMatrix;
    }

    protected override void ComputeViewMatrix()
    {
        _viewWorldMatrix = WorldMatrixNoScale;
        _viewMatrix = Matrix.Invert(_viewWorldMatrix);
    }

    protected override bool IsProjectionOutOfDate()
    {
        return ShownPictureOffset != _projectionPictureOffset;
    }

    protected override void ComputeProjectionMatrix()
    {
        _projectionPictureOffset = ShownPictureOffset;
        _projectionMatrix = CreateProjection(_fieldOfView, _viewport.MinDepth, _viewport.MaxDepth, _projectionPictureOffset);
        _needToComputeProjectionMatrix = false;
    }

    private Matrix CreateProjection(float fieldOfView, float near, float far, Vector2 pictureOffset)
    {
        if (pictureOffset == Vector2.Zero && _pictureScale == Vector2.One)
        {
            return Matrix.CreatePerspectiveFieldOfView(fieldOfView, _viewport.AspectRatio, near, far);
        }

        //  The window on the near plane, moved against the offset in x (the picture goes right when the window goes left)
        //  and with it in y (the screen y axis points down, the view y axis up). The scale narrows the window about the
        //  camera axis; the centre is measured in the narrowed window, so the offset stays in fractions of the viewport.
        float tangent = MathF.Tan(fieldOfView * 0.5f);
        float halfHeight = near * tangent / _pictureScale.Y;
        float halfWidth = near * tangent * _viewport.AspectRatio / _pictureScale.X;
        float centreX = -pictureOffset.X * 2f * halfWidth;
        float centreY = pictureOffset.Y * 2f * halfHeight;

        return Matrix.CreatePerspectiveOffCenter(
            centreX - halfWidth,
            centreX + halfWidth,
            centreY - halfHeight,
            centreY + halfHeight,
            near,
            far);
    }

    internal override bool TryGetPresentedProjection(out Matrix projection)
    {
        if (TryGetPresentedTrackPose(out var pose))
        {
            projection = CreateProjection(pose.FieldOfView,
                pose.HasDepthRange ? pose.NearPlane : _viewport.MinDepth,
                pose.HasDepthRange ? pose.FarPlane : _viewport.MaxDepth,
                _pictureOffset);
            return true;
        }

        projection = default;
        return false;
    }

    internal override bool TryGetPresentedDepthRange(out float near, out float far)
    {
        if (TryGetPresentedTrackPose(out var pose) && pose.HasDepthRange)
        {
            near = pose.NearPlane;
            far = pose.FarPlane;
            return true;
        }

        near = far = default;
        return false;
    }

    internal override bool TryGetPresentedLocalMatrix(out Matrix matrix)
    {
        if (TryGetPresentedTrackPose(out var pose))
        {
            matrix = Matrix.CreateFromQuaternion(pose.Rotation);
            matrix.Translation = pose.Position;
            return true;
        }

        matrix = default;
        return false;
    }

    internal override void OnRenderInterpolationClockChanged(RenderInterpolationClock previousClock)
    {
        _alignedTrack = null;
        if (_sampleCameraTrackAtRenderTime)
        {
            previousClock?.Detach(this);
            ResetTrackPresentation();
            RenderInterpolationClock?.Attach(this);
        }
    }

    internal override void ResetTransformInterpolation()
    {
        base.ResetTransformInterpolation();
        if (_sampleCameraTrackAtRenderTime)
        {
            if (_alignedTrack != null && ReferenceEquals(_renderTrack, _alignedTrack) && !_capturedTrackEnd)
            {
                // Cut without replacing the dated endpoint with the (possibly later) logic pose.
                _previousTrackPosition = _currentTrackPosition;
                _hasDrawnTrackPose = false;
            }
            else
            {
                ResetTrackPresentation();
            }
        }
    }

    internal void AlignStandaloneTrack(CameraTrackComponent track, double clockSeconds, double trackSeconds)
    {
        if (!ReferenceEquals(_alignedTrack, track))
        {
            _lastDatedPosition = double.NaN;
        }

        _alignedTrack = track;
        _alignmentClockSeconds = clockSeconds;
        _alignmentTrackSeconds = trackSeconds;
        _reachedTimeAtCapture = double.NaN;
    }

    internal void SetTrackRenderSource(CameraTrackComponent track)
    {
        if (!ReferenceEquals(_alignedTrack, track))
        {
            _alignedTrack = null;
        }

        if (!ReferenceEquals(_renderTrack, track))
        {
            _isTrackGivenBack = false;
            _renderTrack = track;
            ResetTrackPresentation();
        }
    }

    /// <summary>
    /// The transform of this camera is no longer the one of the track it presents, if any: the track is presented up to its last
    /// pose, then the camera is drawn at its transform. With <paramref name="isLastPoseCommitted"/>, the interval that leads to the
    /// last pose is the one being drawn. False when no track is presented.
    /// </summary>
    internal bool GiveTrackPresentationBack(bool isLastPoseCommitted)
    {
        _isTrackGivenBack = _sampleCameraTrackAtRenderTime && _renderTrack != null;
        _capturedTrackEnd |= _isTrackGivenBack && isLastPoseCommitted;
        return _isTrackGivenBack;
    }

    /// <summary>The transform of this camera is again the one <see cref="GiveTrackPresentationBack"/> was called with.</summary>
    internal void TakeTrackPresentationBack() => _isTrackGivenBack = false;

    /// <summary>Writes the two planes, each setter being bounded by the other plane.</summary>
    internal void SetDepthRange(float near, float far)
    {
        if (near >= FarPlane)
        {
            FarPlane = far;
            NearPlane = near;
        }
        else
        {
            NearPlane = near;
            FarPlane = far;
        }
    }

    internal void ReleaseTrackRenderSource(CameraTrackComponent track)
    {
        if (ReferenceEquals(_alignedTrack, track))
        {
            _alignedTrack = null;
        }

        if (ReferenceEquals(_renderTrack, track))
        {
            SetTrackRenderSource(null);
        }
    }

    internal void RetainTerminalTrackFollow(CameraTrackComponent track, ICameraTrackFollowSource follow)
    {
        if (_sampleCameraTrackAtRenderTime && RenderInterpolationClock != null && ReferenceEquals(_renderTrack, track))
        {
            _terminalTrackFollow = follow;
            _hasDrawnTrackPose = false;
        }
    }

    internal void ResetDrivenTrackInterpolation(CameraTrackComponent track)
    {
        if (_terminalTrackFollow != null && !_capturedTrackEnd && ReferenceEquals(_renderTrack, track))
        {
            // A one-key piece can end on the same step that cuts to it. Keep this incoming source.
            base.ResetTransformInterpolation();
            SeedTrackPresentation();
        }
        else
        {
            ResetTransformInterpolation();
        }
    }

    private void ResetTrackPresentation()
    {
        _terminalTrackFollow = null;
        // A new play or clock starts at its first available pose, not at an outgoing track's position.
        if (_renderTrack?.IsEnded == true)
        {
            _renderTrack = null;
            _alignedTrack = null;
        }

        SeedTrackPresentation();
    }

    private void SeedTrackPresentation()
    {
        _previousTrackPosition = _currentTrackPosition = _renderTrack?.RenderTrackPosition ?? 0d;
        _capturedTrackEnd = false;
        _hasDrawnTrackPose = false;
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        if (_renderTrack == null)
        {
            return;
        }

        if (_capturedTrackEnd && !keepPrevious && (fromAlpha >= 1f || _isTrackGivenBack))
        {
            // The final interval has reached its last pose. Do not override later camera motion.
            if (_isTrackGivenBack)
            {
                // The pose given back is a cut, not the end of a way.
                LocalTransform.ResetRenderInterpolation();
            }

            SetTrackRenderSource(null);
            return;
        }

        if (ReferenceEquals(_renderTrack, _alignedTrack) && RenderInterpolationClock is { } clock)
        {
            CaptureDatedTrack(clock, keepPrevious, fromAlpha);
            return;
        }

        if (_terminalTrackFollow != null && !_terminalTrackFollow.CanReadDrawnWorldPosition(RenderInterpolationClock))
        {
            _terminalTrackFollow = null;
            _hasDrawnTrackPose = false;
        }

        if (!keepPrevious)
        {
            _previousTrackPosition = InterpolateTrackPosition(fromAlpha);
        }

        _currentTrackPosition = _renderTrack.RenderTrackPosition;
        _capturedTrackEnd = _renderTrack.IsEnded;
    }

    private void CaptureDatedTrack(RenderInterpolationClock clock, bool keepPrevious, float fromAlpha)
    {
        double reached = _renderTrack.StandaloneTimeSeconds;
        if (keepPrevious && _reachedTimeAtCapture == reached
            && (_capturedTrackEnd || !_renderTrack.StandaloneEndedBeforeCurrentUpdate))
        {
            return;
        }

        _reachedTimeAtCapture = reached;
        double requested = _alignmentTrackSeconds + (clock.CaptureStepSeconds - _alignmentClockSeconds);
        if (!_renderTrack.TryResolveStandalonePresentation(requested, clock.NominalStepSeconds,
                out double position, out bool ended, out bool snap))
        {
            // Until the track has a dated key, let the camera use its ordinary interpolated transform.
            _previousTrackPosition = _currentTrackPosition = double.NaN;
            _capturedTrackEnd = false;
            return;
        }

        if (!double.IsNaN(_lastDatedPosition))
        {
            position = Math.Max(position, _lastDatedPosition);
        }

        if (snap || double.IsNaN(_lastDatedPosition) || double.IsNaN(_currentTrackPosition))
        {
            _previousTrackPosition = position;
        }
        else if (!keepPrevious)
        {
            _previousTrackPosition = InterpolateTrackPosition(fromAlpha);
        }

        _lastDatedPosition = _currentTrackPosition = position;
        _capturedTrackEnd = ended;
    }

    private bool TryGetPresentedTrackPose(out CameraTrackPose pose)
    {
        if (TryGetDrawnTrackPose(out pose))
        {
            return true;
        }

        return LastHeldInterval is { } last && last.TryGetDrawnPose(out pose);
    }

    private bool TryGetDrawnTrackPose(out CameraTrackPose pose)
    {
        if (!_sampleCameraTrackAtRenderTime || _renderTrack == null || _samplingTrackPose
            || RenderInterpolationClock is not { IsEnabled: true, IsRenderScopeOpen: true } clock)
        {
            pose = default;
            return false;
        }

        float alpha = clock.Alpha;
        if (_isTrackGivenBack && _capturedTrackEnd && alpha >= 1f)
        {
            pose = default;
            return false;
        }

        int version = clock.RenderScopeVersion;
        if (!_hasDrawnTrackPose || _drawnTrackVersion != version || _drawnTrackAlpha != alpha)
        {
            _drawnTrackVersion = version;
            _drawnTrackAlpha = alpha;
            // A followed entity may itself be a camera. Re-entry reads its ordinary interpolated transform.
            _samplingTrackPose = true;
            try
            {
                _hasDrawnTrackPose = _renderTrack.TrySampleRenderTrack(InterpolateTrackPosition(alpha), clock,
                    _terminalTrackFollow, out _drawnTrackPose);
            }
            finally
            {
                _samplingTrackPose = false;
            }
        }

        pose = _drawnTrackPose;
        return _hasDrawnTrackPose;
    }

    private double InterpolateTrackPosition(float alpha)
    {
        return alpha >= 1f
            ? _currentTrackPosition
            : _previousTrackPosition + (_currentTrackPosition - _previousTrackPosition) * alpha;
    }

    /// <summary>
    /// Places the camera at <paramref name="position"/> and turns it towards <paramref name="target"/>, with
    /// <see cref="Vector3.Up"/> for up and no roll. Both are written to the local transform: they are world
    /// coordinates only for a camera with no parent.
    /// </summary>
    /// <exception cref="ArgumentException">The target is at the position, or straight above or below it.</exception>
    public override void SetPositionAndTarget(Vector3 position, Vector3 target)
    {
        var direction = target - position;
        if (direction.LengthSquared() < 1e-12f)
        {
            throw new ArgumentException("The target of a camera cannot be its position.", nameof(target));
        }

        direction.Normalize();
        if (MathF.Abs(Vector3.Dot(direction, Vector3.Up)) > 0.99999f)
        {
            throw new ArgumentException("A camera cannot be aimed straight up or down with Vector3.Up for up.", nameof(target));
        }

        var world = Matrix.Invert(Matrix.CreateLookAt(position, target, Vector3.Up));
        LocalPosition = position;
        LocalOrientation = Quaternion.CreateFromRotationMatrix(world);
        KeptTarget = target;
    }

    /// <summary>
    /// The last point this camera was aimed at by <see cref="SetPositionAndTarget"/> or by a cutscene camera shot, or null when
    /// there is none (ADR-0355 P5). A cutscene shot that starts on this camera starts its focus from it, so that a shot of a new
    /// play continues the aim of the previous play. A camera track pose clears it. It is not saved, and a direct write of
    /// <see cref="SceneComponent.LocalOrientation"/> by the game does not clear it: the game that turns the camera that way
    /// should expect the next shot to start from the old target.
    /// </summary>
    public Vector3? KeptTarget { get; private set; }

    internal void SetKeptTarget(Vector3 target) => KeptTarget = target;

    internal void ClearKeptTarget() => KeptTarget = null;

    public override void Load(JObject element)
    {
        base.Load(element);

        _fieldOfView = element.ReadOptional("fieldOfView", MessageOwner, JsonHelper.GetSingle, DefaultFieldOfView);
        if (_fieldOfView <= 0f)
        {
            // InitializeWithWorld replaces it.
            Logs.WriteWarning($"The {MessageOwner} has a 'fieldOfView' that is not above 0: {_fieldOfView}. The default is used.");
        }
        else if (_fieldOfView >= MathHelper.Pi)
        {
            // The projection cannot be built with half a turn or more.
            Logs.WriteWarning($"The {MessageOwner} has a 'fieldOfView' of half a turn or more: {_fieldOfView}. It is brought under it.");
            _fieldOfView = MathHelper.Pi - 0.1f;
        }
    }
}
