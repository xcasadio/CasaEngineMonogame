using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// A camera behaviour (ADR-0148) that poses the perspective camera of its entity from a <see cref="CameraTrackAsset"/>
/// (ADR-0266, keys in seconds since ADR-0393): the pose at a time, read at the time of the picture of a video of the world,
/// so the camera and the picture never drift apart. While it plays it owns the pose: the local position and orientation of the camera component, its
/// <see cref="PerspectiveCameraComponent.FieldOfView"/> and, when the track gives one, its depth range. The camera is
/// expected to have no parent. Without a depth range in the track the camera keeps the one it has.
/// <para/>
/// JSON: <c>track</c> (optional), the name or the id of a catalogued <c>cameratrack</c> asset, resolved by
/// <see cref="InitializeWithWorld"/>; <c>clock</c> (optional), the name of an entity of the world whose root component is a
/// <see cref="VideoSpriteComponent"/>. The clock is looked up by <see cref="Play"/>, not at initialisation: an entity is
/// listed by its world only once it is initialised, so a video declared after the camera is still found.
/// <para/>
/// With a clock, <see cref="Play"/> poses the camera at once for the picture the video shows, then the video poses it again
/// in each of its updates, with no delay: a step track at each change of picture, at the time of the picture, a linear or
/// Hermite track at the played time of the video between its pictures (<see cref="VideoSpriteComponent.PositionSeconds"/>,
/// ADR-0350 D7). The track ends when the video ends, at the time of its last picture. Without a clock the track counts its
/// own time, scaled like the time of a <see cref="VideoSpriteComponent"/>: a step track at each new key, a linear or Hermite
/// track at the exact time; it ends at <see cref="CameraTrackAsset.DurationSeconds"/>. A key is shown from
/// <see cref="CameraTrackAsset.TimeToleranceSeconds"/> before its time, and the track ends as close to its end (ADR-0393).
/// At its end the camera keeps the pose of the last key. Before the first key the track has no pose: the camera keeps the
/// one it has (<see cref="HasPose"/>).
/// <para/>
/// A clock that cannot be found, or an entity without a perspective camera, is reported once by <see cref="Play"/> with its
/// context; the track then does not play and <see cref="IsEnded"/> is true. Nothing is logged by the frames.
/// <para/>
/// The own track is optional (ADR-0353 P9): a blank <c>track</c> is accepted, and the component then plays only a track a
/// cutscene action gives it. A <c>track</c> that is given is still checked by <see cref="InitializeWithWorld"/>. A track
/// given to a play (ADR-0353 P8, the internal <c>Play</c> with a handle) is valid for that play alone: the component holds
/// it, and gives it back at the next play, at <see cref="Stop"/>, at <see cref="Detach"/> and at <see cref="Dispose"/>. A
/// play without a given track plays the own track again.
/// <para/>
/// A track played with a follow source (ADR-0347, started by the cutscene action PlayCameraTrack) keeps the orientation, the
/// field of view and the depth range of each key, and its position becomes an offset, in world axes, added to the current
/// position of the source. The source is read each time a pose is written and in every <see cref="Update"/> while the track
/// plays, so a step track or a track clocked by a video still follows a source that moves between two pictures. It stops
/// being read, with one warning, when it can no longer be read: the camera then keeps the last position it added. The source
/// ends with the track, <see cref="Stop"/> and a play without source. A track played without source behaves as before.
/// <para/>
/// A track played by a director on a clock the game advances (ADR-0352, started by the cutscene action PlayCameraTrack) is
/// driven: the component counts no time and reads no source in <see cref="Update"/>, and the director poses it at each of its
/// steps, after the other actions of the step, by <see cref="PoseDriven"/>. A driven track has no video clock.
/// </summary>
[DisplayName("Camera Track")]
public class CameraTrackComponent : EntityComponent, IDisposable, IPhysicsPoseFollower
{
    private static readonly string CameraTrackAssetType = Constants.FileNameExtensions.CameraTrack.TrimStart('.');

    private readonly Action<int> _onFrameChanged;
    private readonly Action _onAdvanced;
    private AssetHandle<CameraTrackAsset> _ownHandle;
    private CameraTrackAsset _ownAsset;
    private AssetHandle<CameraTrackAsset> _givenHandle;
    private CameraTrackAsset _asset; // the track of the current play: the given one, or else the own one
    private VideoSpriteComponent _clock;
    private PerspectiveCameraComponent _camera;
    private bool _isPlaying;
    private bool _isEnded;
    private bool _isDriven;
    private bool _hasPose;
    private double _time;
    private double _timeBeforeUpdate;
    private int? _lastAdvanceUpdate;
    private int? _naturalEndUpdate;
    private double _drivenStep;
    private int _drivenStepsPerSecond;
    private int _ownKey = -1;
    private ICameraTrackFollowSource _follow;
    private bool _hasFollow;
    private bool _followLost;
    private bool _followPoseWritten;
    private Vector3 _followPosition;
    private CameraTrackPose _lastPose;
    private Vector3 _followedCameraPosition;

    // The picture follow of the camera, held from the start of a play to its end (ADR-0609 D6); null when the camera has none.
    private PictureFollowCameraComponent _heldPicture;
    private bool _firstPoseIsACut;

    /// <summary>
    /// Name or id of the catalogued <c>cameratrack</c> asset. Resolved by <see cref="InitializeWithWorld"/>. Blank: the
    /// component has no track of its own and plays only a track a cutscene action gives it (ADR-0353 P9).
    /// </summary>
    [SerializedProperty("track")]
    public string Track { get; set; } = string.Empty;

    /// <summary>
    /// Name of the entity whose root component is the <see cref="VideoSpriteComponent"/> that clocks the track. Empty: the
    /// track counts its own time. Looked up by each <see cref="Play"/>.
    /// </summary>
    [SerializedProperty("clock")]
    public string Clock { get; set; } = string.Empty;

    /// <summary>True between <see cref="Play"/> and the end of the track or <see cref="Stop"/>.</summary>
    public bool IsPlaying => _isPlaying;

    /// <summary>
    /// True once the track ended: its clock ended, or its own time passed the last key. Also true when <see cref="Play"/>
    /// failed. False before a play, while it plays, and after <see cref="Stop"/>.
    /// </summary>
    public bool IsEnded => _isEnded;

    /// <summary>
    /// Counts the calls of <see cref="Play"/>. A cutscene action that waits for the track reads it to know that a later play
    /// took the track over.
    /// </summary>
    internal int PlayGeneration { get; private set; }

    /// <summary>
    /// True once <see cref="InitializeWithWorld"/> loaded the own track; false before it, after <see cref="Detach"/> and when
    /// <see cref="Track"/> is blank.
    /// </summary>
    internal bool IsLoaded => _ownAsset != null;

    /// <summary>True once the track gave a pose to the camera since the last <see cref="Play"/>.</summary>
    public bool HasPose => _hasPose;

    /// <summary>
    /// The position the camera interpolates between two captures at render time: the step of a driven play (ADR-0393), the
    /// time in seconds of a play on its own time.
    /// </summary>
    internal double RenderTrackPosition => _isDriven ? _drivenStep : _time;

    internal double StandaloneTimeSeconds => _time;

    internal bool StandaloneEndedBeforeCurrentUpdate =>
        _isEnded && _naturalEndUpdate != Owner.World.UpdateSequence;

    internal bool TryResolveStandalonePresentation(double requestedTime, double nominalStep,
        out double position, out bool ended, out bool snap)
    {
        int update = Owner.World.UpdateSequence;
        bool forceEnd = StandaloneEndedBeforeCurrentUpdate;
        double start = _lastAdvanceUpdate == update ? _timeBeforeUpdate : _time;
        snap = requestedTime >= 0d && requestedTime < Math.Max(0d, start - nominalStep);
        double resolvedTime = snap ? _time : Math.Min(requestedTime, _time);
        position = resolvedTime;
        if (forceEnd)
        {
            position = _asset.GetKey(_asset.KeyCount - 1).TimeSeconds;
        }

        ended = forceEnd || (_isEnded && position >= _asset.DurationSeconds - CameraTrackAsset.TimeToleranceSeconds);
        return forceEnd || (requestedTime >= 0d && position + CameraTrackAsset.TimeToleranceSeconds >= _asset.GetKey(0).TimeSeconds);
    }

    internal bool TrySampleRenderTrack(double position, RenderInterpolationClock clock,
        ICameraTrackFollowSource terminalFollow, out CameraTrackPose pose)
    {
        var sampled = _isDriven
            ? _asset.TrySampleAtStep(position, _drivenStepsPerSecond, out pose)
            : _asset.TrySampleAt(position, out pose);
        if (!sampled)
        {
            return false;
        }

        if (_hasFollow)
        {
            Vector3 followPosition = _followPosition;
            var follow = _followLost ? null : _follow ?? terminalFollow;
            if (follow != null && follow.TryGetDrawnWorldPosition(clock, out var drawn))
            {
                followPosition = drawn;
            }

            var worldPosition = pose.Position + followPosition;
            // A followed key is a world-space offset, even if the drawing camera has a parent.
            var parentWorld = _camera.ComposeWorldMatrixNoScale(Matrix.Identity);
            var localPosition = parentWorld == Matrix.Identity
                ? worldPosition
                : Vector3.Transform(worldPosition, Matrix.Invert(parentWorld));
            pose = new CameraTrackPose(localPosition, pose.Rotation, pose.FieldOfView,
                pose.HasDepthRange, pose.NearPlane, pose.FarPlane);
        }

        return true;
    }

    public CameraTrackComponent()
    {
        _onFrameChanged = OnFrameChanged;
        _onAdvanced = OnAdvanced;
    }

    public CameraTrackComponent(CameraTrackComponent other) : base(other)
    {
        _onFrameChanged = OnFrameChanged;
        _onAdvanced = OnAdvanced;
        Track = other.Track;
        Clock = other.Clock;
    }

    public override CameraTrackComponent Clone()
    {
        return new CameraTrackComponent(this);
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);

        ReleaseTrack();
        AcquireTrack(world.Game.AssetContentManager);
    }

    /// <summary>
    /// Starts the track from its start. The camera is posed at once for the picture the clock shows, or for the time 0 of the
    /// track without a clock. Playing again restarts it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The component has no track to play: its own track is not loaded
    /// (<see cref="Track"/> is blank, or <see cref="InitializeWithWorld"/> did not run).</exception>
    public void Play()
    {
        PlayCore(null, null, false);
    }

    /// <summary>
    /// Aligns a presentation clock date with a time in the current standalone play. One clock second equals one track second.
    /// Affects only captures for a camera that enables <see cref="PerspectiveCameraComponent.SampleCameraTrackAtRenderTime"/>.
    /// The alignment is runtime-only and ends when the play, camera source or clock is replaced, or the track is stopped.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no active standalone play in a world.</exception>
    /// <exception cref="ArgumentException">The clock is not the camera's attached presentation clock in that world.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Either date is not finite, or the track time is negative.</exception>
    public void AlignPresentationClock(RenderInterpolationClock clock, double clockSeconds, double trackSeconds)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (!double.IsFinite(clockSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(clockSeconds), "The alignment date must be finite.");
        }

        if (!double.IsFinite(trackSeconds) || trackSeconds < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(trackSeconds), "The track time must be finite and non-negative.");
        }

        if (!_isPlaying || _isDriven || _clock != null || Owner?.World is not { } world)
        {
            throw new InvalidOperationException("Aligning presentation requires an active standalone camera track in a world.");
        }

        var clocks = world.RuntimeSystems.RenderInterpolationClocks;
        if (ReferenceEquals(_camera.RenderInterpolationClock, clock))
        {
            for (int i = 0; i < clocks.Count; i++)
            {
                if (ReferenceEquals(clocks[i], clock))
                {
                    _camera.AlignStandaloneTrack(this, clockSeconds, trackSeconds);
                    return;
                }
            }
        }

        throw new ArgumentException("The clock must be attached to the camera and registered in its world.", nameof(clock));
    }

    /// <summary>
    /// <see cref="Play()"/> with a position to follow (ADR-0347): the source is set before the first pose, so the first picture
    /// already carries the follow. A later <see cref="Play()"/> or <see cref="Stop"/> clears it.
    /// </summary>
    internal void Play(ICameraTrackFollowSource follow)
    {
        PlayCore(null, follow, false);
    }

    /// <summary>
    /// <see cref="Play(ICameraTrackFollowSource)"/> of a track a cutscene action names (ADR-0353 P8). The component takes the
    /// hold: it gives it back at the next play, at <see cref="Stop"/>, at <see cref="Detach"/> and at <see cref="Dispose"/>,
    /// whatever happens to the play. A null <paramref name="track"/> plays the own track.
    /// </summary>
    internal void Play(AssetHandle<CameraTrackAsset> track, ICameraTrackFollowSource follow)
    {
        PlayCore(track, follow, false);
    }

    /// <summary>
    /// <see cref="Play(AssetHandle{CameraTrackAsset}, ICameraTrackFollowSource)"/> for a director on a clock the game advances
    /// (ADR-0352): the play is driven. Nothing is posed here, and <see cref="Update"/> does nothing for it; the director calls
    /// <see cref="PoseDriven"/> at each of its steps, the first one on the step of this call.
    /// </summary>
    /// <exception cref="InvalidOperationException">The component has no track to play, or has a video clock: a video plays on
    /// its own time, not on the steps of a director. Nothing is held then.</exception>
    internal void PlayDriven(AssetHandle<CameraTrackAsset> track, ICameraTrackFollowSource follow)
    {
        PlayCore(track, follow, true);
    }

    private void PlayCore(AssetHandle<CameraTrackAsset> given, ICameraTrackFollowSource follow, bool driven)
    {
        if (given == null && _ownAsset == null)
        {
            throw new InvalidOperationException(
                $"{nameof(CameraTrackComponent)}: no track to play. Its own track '{Track}' is "
                + (string.IsNullOrEmpty(Track) ? "blank" : "not loaded (the component is not initialized in a world)")
                + ", and none was given to this play.");
        }

        if (driven && !string.IsNullOrEmpty(Clock))
        {
            throw new InvalidOperationException(
                $"{nameof(CameraTrackComponent)}: a track clocked by the video '{Clock}' cannot be driven by the steps of a director.");
        }

        // The component holds the given track before anything else can fail: it is given back at the next play, at Stop, at
        // Detach and at Dispose.
        _camera?.ReleaseTrackRenderSource(this);
        ReleaseGiven();
        _givenHandle = given;
        _asset = given != null ? given.Asset : _ownAsset;
        PlayGeneration++;
        Unsubscribe();
        _isPlaying = false;
        _isEnded = false;
        _hasPose = false;
        _isDriven = driven;
        _time = 0.0;
        _lastAdvanceUpdate = null;
        _naturalEndUpdate = null;
        _drivenStep = 0.0;
        _ownKey = -1;
        SetFollow(follow);

        if (!ResolveCamera() || !ResolveClock())
        {
            _isEnded = true;
            ClearFollow();
            ReleasePicture(drawsToItsEnd: false);
            return;
        }

        HoldPicture();
        _camera.SetTrackRenderSource(null);
        _isPlaying = true;
        if (driven)
        {
            // The director poses the first picture on this step, after the actions that move what the camera follows.
            return;
        }

        if (_clock != null)
        {
            _clock.FrameChanged += _onFrameChanged;
            _clock.Advanced += _onAdvanced;
            ApplyClock(_clock.CurrentFrameIndex);
        }
        else
        {
            ApplyStandalone(0.0);
        }
    }

    /// <summary>Stops the track where it is. The camera keeps its pose. <see cref="IsEnded"/> is false afterwards.</summary>
    public void Stop()
    {
        ReleaseRenderSource();
        Unsubscribe();
        _isPlaying = false;
        _isEnded = false;
        _isDriven = false;
        ClearFollow();
        ReleaseGiven();
        ReleasePicture(drawsToItsEnd: false);
    }

    private void HoldPicture()
    {
        PictureFollowCameraComponent picture = PictureFollowCameraComponent.Of(_camera);
        if (!ReferenceEquals(picture, _heldPicture))
        {
            ReleasePicture(drawsToItsEnd: false);
            _heldPicture = picture;
        }

        _firstPoseIsACut = picture != null && picture.HoldPicture(this);
    }

    private void ReleasePicture(bool drawsToItsEnd)
    {
        PictureFollowCameraComponent picture = _heldPicture;
        _heldPicture = null;
        _firstPoseIsACut = false;
        picture?.ReleasePicture(this, drawsToItsEnd);
    }

    internal void ReleaseRenderSource() => _camera?.ReleaseTrackRenderSource(this);

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);

        if (!_isPlaying || _isDriven)
        {
            // A driven play (ADR-0352 P4) reads neither the time of the world nor the source: only its director poses it.
            return;
        }

        UpdatePlay(elapsedTime);
        if (!_isPlaying)
        {
            // Last, once nothing of the play poses the camera.
            ReleasePicture(drawsToItsEnd: true);
        }
    }

    private void UpdatePlay(float elapsedTime)
    {
        if (_follow == null)
        {
            UpdateTrack(elapsedTime);
            return;
        }

        // ADR-0347: the track may pose the camera or not in this update; the camera follows the source either way.
        _followPoseWritten = false;
        UpdateTrack(elapsedTime);
        if (!_followPoseWritten && _hasPose && !_followLost)
        {
            SetPose(_lastPose);
        }

        if (!_isPlaying)
        {
            ClearFollow();
        }
    }

    private void UpdateTrack(float elapsedTime)
    {
        if (_clock != null)
        {
            // The last picture may already be shown without any change of picture: the end is read from the clock.
            if (!_clock.HasPlayer || _clock.IsEnded)
            {
                End();
            }

            return;
        }

        if (!(elapsedTime > 0.0f))
        {
            return;
        }

        int update = Owner?.World?.UpdateSequence ?? 0;
        if (_lastAdvanceUpdate != update)
        {
            _lastAdvanceUpdate = update;
            _timeBeforeUpdate = _time;
        }

        _time += elapsedTime;
        if (_time >= _asset.DurationSeconds - CameraTrackAsset.TimeToleranceSeconds)
        {
            ApplyKey(_asset.KeyCount - 1);
            _naturalEndUpdate = update;
            End();
            return;
        }

        ApplyStandalone(_time);
    }

    // A linear or Hermite track follows the exact time between its keys; a step track poses each new key once.
    private void ApplyStandalone(double seconds)
    {
        if (_asset.Interpolation != CameraTrackInterpolation.Step)
        {
            ApplyTime(seconds);
            return;
        }

        var key = _asset.KeyIndexAt(seconds);
        if (key != _ownKey)
        {
            _ownKey = key;
            if (key >= 0)
            {
                ApplyKey(key);
            }
        }
    }

    /// <summary>
    /// Poses a driven play (<see cref="PlayDriven"/>) for the step <paramref name="step"/> of its director, 0 on the step of
    /// the play, at <paramref name="stepsPerSecond"/> steps per second (ADR-0352 P2, P3, in seconds since ADR-0393), computed
    /// from the count and never accumulated: step s shows the last key whose time t satisfies t × steps per second ≤ s +
    /// <see cref="CameraTrackAsset.StepTolerance"/>, a linear or Hermite track the exact value at the time s / steps per
    /// second. The track poses its last key and ends on the step s such that s + 1 = max(1, ⌈D × steps per second −
    /// <see cref="CameraTrackAsset.StepTolerance"/>⌉), D the <see cref="CameraTrackAsset.DurationSeconds"/>, so that a track
    /// keyed at the rate of its director shows each of its keys for one step, and a play that follows it poses its first key on
    /// the very next step.
    /// </summary>
    internal void PoseDriven(long step, int stepsPerSecond)
    {
        _drivenStepsPerSecond = stepsPerSecond;
        var endStep = Math.Max(1d, Math.Ceiling(_asset.DurationSeconds * stepsPerSecond - CameraTrackAsset.StepTolerance));
        if (step + 1 >= endStep)
        {
            var last = _asset.KeyCount - 1;
            _drivenStep = _asset.GetKey(last).TimeSeconds * stepsPerSecond;
            ApplyKey(last);
            End();
            if (_follow != null && !_followLost)
            {
                _camera.RetainTerminalTrackFollow(this, _follow);
            }

            ClearFollow();
            ReleasePicture(drawsToItsEnd: true);
            return;
        }

        _drivenStep = step;
        if (_asset.TrySampleAtStep(step, stepsPerSecond, out var pose))
        {
            SetPose(pose);
        }
    }

    /// <summary>
    /// Draws the camera at its current pose until the next step, when it is attached to <paramref name="clock"/> (ADR-0350):
    /// the start of a driven track is a cut, not a movement. Does nothing for a camera on another clock, or on none.
    /// </summary>
    internal void ResetRenderInterpolation(RenderInterpolationClock clock)
    {
        if (clock != null && _camera != null && ReferenceEquals(_camera.RenderInterpolationClock, clock))
        {
            _camera.ResetDrivenTrackInterpolation(this);
        }
    }

    /// <summary>
    /// The track stops where it is when the component becomes inactive (the entity or a parent is disabled, the entity leaves the
    /// world, the world sleeps; ADR-0257): it leaves the clock, <see cref="IsPlaying"/> is false and a cutscene action that waits
    /// for it ends. It does not start again by itself.
    /// </summary>
    protected override void OnDisable()
    {
        Stop();
        base.OnDisable();
    }

    public override void Detach()
    {
        ReleaseTrack();
        base.Detach();
    }

    /// <summary>Releases the track asset hold. Safe to call more than once.</summary>
    public void Dispose()
    {
        ReleaseTrack();
    }

    private void OnFrameChanged(int frame)
    {
        if (_isPlaying)
        {
            ApplyClock(frame);
        }
    }

    private void OnAdvanced()
    {
        if (_isPlaying && _asset.Interpolation != CameraTrackInterpolation.Step)
        {
            ApplyClock(_clock.CurrentFrameIndex);
        }
    }

    // A step track takes the time of the picture; a linear or Hermite track the played time of the video between its
    // pictures, never past its last picture (the pose it ends on), and the time of the picture once the video ended.
    private void ApplyClock(int frame)
    {
        if (_asset.Interpolation == CameraTrackInterpolation.Step || _clock.IsEnded)
        {
            ApplyTime(_clock.FrameTimeSeconds(frame));
        }
        else
        {
            ApplyTime(Math.Min(_clock.PositionSeconds, _clock.FrameTimeSeconds(_clock.FrameCount - 1)));
        }
    }

    private void End()
    {
        Unsubscribe();
        _isPlaying = false;
        _isEnded = true;
    }

    private void Unsubscribe()
    {
        if (_clock != null)
        {
            _clock.FrameChanged -= _onFrameChanged;
            _clock.Advanced -= _onAdvanced;
        }
    }

    private void ApplyKey(int index)
    {
        SetPose(_asset.GetKey(index).Pose);
    }

    private void ApplyTime(double seconds)
    {
        if (_asset.TrySampleAt(seconds, out var pose))
        {
            SetPose(pose);
        }
    }

    private void SetPose(in CameraTrackPose pose)
    {
        var camera = _camera;
        var position = pose.Position;
        if (_follow != null)
        {
            _lastPose = pose;
            _followPoseWritten = true;
            position += ReadFollowPosition();
        }

        camera.LocalPosition = position;
        camera.LocalOrientation = pose.Rotation;
        camera.ClearKeptTarget();
        camera.FieldOfView = pose.FieldOfView;
        if (pose.HasDepthRange)
        {
            camera.SetDepthRange(pose.NearPlane, pose.FarPlane);
        }

        _hasPose = true;
        camera.SetTrackRenderSource(_clock == null ? this : null);
        if (_firstPoseIsACut)
        {
            // The picture the follow was showing is gone: the camera is not drawn on its way from there.
            _firstPoseIsACut = false;
            camera.ResetTransformInterpolation();
        }

        if (_follow != null)
        {
            _followedCameraPosition = camera.LocalPosition;
            Owner?.World?.QueuePoseFollower(this);
        }
    }

    // ADR-0499: the same offset, added to the source where the physics left it. The time of the track does not move.
    void IPhysicsPoseFollower.FollowPhysicsPose()
    {
        if (_follow == null || _followLost || _camera == null || _camera.LocalPosition != _followedCameraPosition
            || !_follow.MovedByPhysicsStep())
        {
            return;
        }

        _camera.LocalPosition = _lastPose.Position + ReadFollowPosition();
        _followedCameraPosition = _camera.LocalPosition;
    }

    void IPhysicsPoseFollower.OnShifted(IReadOnlySet<Entity> translated, Vector3 offset)
    {
        if (translated.Contains(Owner))
        {
            _followedCameraPosition += offset;
        }
    }

    private void SetFollow(ICameraTrackFollowSource follow)
    {
        _follow = follow;
        _hasFollow = follow != null;
        _followLost = false;
        _followPoseWritten = false;
        _followPosition = Vector3.Zero;
    }

    private void ClearFollow()
    {
        // Keep the last logic offset as the presentation fallback.
        _follow = null;
        _followLost = false;
    }

    // The source gone: the camera keeps the last position it added, the track goes on, and the loss is reported once.
    private Vector3 ReadFollowPosition()
    {
        if (!_followLost)
        {
            if (_follow.TryGetWorldPosition(out var position))
            {
                _followPosition = position;
            }
            else
            {
                _followLost = true;
                Logs.WriteWarning(
                    $"{nameof(CameraTrackComponent)} '{Name}' of entity '{Owner?.Name}': the position to follow ({_follow.Description}) can no longer be read. The camera keeps the last offset it added for the rest of track '{PlayedTrackLabel}'.");
            }
        }

        return _followPosition;
    }

    // The own track is named by Track; a track given to the play only has its id.
    private string PlayedTrackLabel => _givenHandle != null ? _givenHandle.Id.ToString() : Track;

    private bool ResolveCamera()
    {
        _camera = Owner?.GetComponent<PerspectiveCameraComponent>();
        if (_camera != null)
        {
            return true;
        }

        Logs.WriteError(
            $"{nameof(CameraTrackComponent)} '{Name}' of entity '{Owner?.Name}': the entity has no perspective camera to pose with track '{PlayedTrackLabel}'. The track does not play.");
        return false;
    }

    private bool ResolveClock()
    {
        _clock = null;
        if (string.IsNullOrEmpty(Clock))
        {
            return true;
        }

        var world = Owner?.World;
        if (world == null)
        {
            Logs.WriteError(
                $"{nameof(CameraTrackComponent)} '{Name}' of entity '{Owner?.Name}': the entity is not in a world, so the clock '{Clock}' cannot be found. The track does not play.");
            return false;
        }

        var entities = world.Entities;
        for (var index = 0; index < entities.Count; index++)
        {
            var entity = entities[index];
            if (entity.ToBeRemoved || !string.Equals(entity.Name, Clock, StringComparison.Ordinal))
            {
                continue;
            }

            if (entity.RootComponent is VideoSpriteComponent video && video.HasPlayer)
            {
                _clock = video;
                return true;
            }

            Logs.WriteError(
                $"{nameof(CameraTrackComponent)} '{Name}' of entity '{Owner.Name}': the clock entity '{Clock}' has no loaded VideoSpriteComponent as its root component. The track does not play.");
            return false;
        }

        Logs.WriteError(
            $"{nameof(CameraTrackComponent)} '{Name}' of entity '{Owner.Name}': no entity named '{Clock}' in world '{world.Name}' to clock the track. The track does not play.");
        return false;
    }

    /// <summary>
    /// Acquires the asset. On a failure nothing stays held and an <see cref="InvalidDataException"/> naming the component, the
    /// field and the value is thrown, as the video component does.
    /// </summary>
    private void AcquireTrack(AssetContentManager assetContentManager)
    {
        if (string.IsNullOrEmpty(Track))
        {
            // ADR-0353 P9: the component may have no track of its own.
            return;
        }

        _ownHandle = TryAcquire(Track, assetContentManager, out var failure, out var cause);
        if (_ownHandle == null)
        {
            throw CreateFailure(failure, cause);
        }

        _ownAsset = _ownHandle.Asset;
        _asset = _ownAsset;
    }

    /// <summary>
    /// Resolves a catalogued <c>cameratrack</c> by id or by name, checks its type, and takes a hold on it (ADR-0353): the rule
    /// of <see cref="Track"/>, for the component and for the cutscene actions that name a track. Returns null and says why in
    /// <paramref name="failure"/> when it cannot; nothing is held then.
    /// </summary>
    internal static AssetHandle<CameraTrackAsset> TryAcquire(
        string track, AssetContentManager assetContentManager, out string failure, out Exception cause)
    {
        cause = null;
        if (string.IsNullOrEmpty(track))
        {
            failure = "no track is named.";
            return null;
        }

        var assetInfo = Guid.TryParse(track, out var assetId) ? AssetCatalog.Get(assetId) : AssetCatalog.Find(track);
        if (assetInfo == null)
        {
            failure = "it is not in the asset catalog.";
            return null;
        }

        if (!string.Equals(assetInfo.AssetType, CameraTrackAssetType, StringComparison.OrdinalIgnoreCase))
        {
            failure = $"asset '{assetInfo.Name}' ({assetInfo.Id}) is a '{assetInfo.AssetType}' asset, not a camera track.";
            return null;
        }

        try
        {
            var handle = assetContentManager.Acquire<CameraTrackAsset>(assetInfo.Id);
            failure = null;
            return handle;
        }
        catch (Exception exception)
        {
            cause = exception;
            failure = $"the asset '{assetInfo.Name}' ({assetInfo.Id}) cannot be loaded: {exception.Message}";
            return null;
        }
    }

    private InvalidDataException CreateFailure(string reason, Exception innerException)
    {
        return new InvalidDataException(
            $"{nameof(CameraTrackComponent)}: invalid 'track' '{Track}': {reason}", innerException);
    }

    private void ReleaseTrack()
    {
        _camera?.ReleaseTrackRenderSource(this);
        Unsubscribe();
        ClearFollow();
        ReleasePicture(drawsToItsEnd: false);
        _clock = null;
        _camera = null;
        _isPlaying = false;
        _isEnded = false;
        _isDriven = false;
        _hasPose = false;
        _asset = null;
        _ownAsset = null;
        _ownHandle?.Dispose();
        _ownHandle = null;
        _givenHandle?.Dispose();
        _givenHandle = null;
    }

    // Gives back the track of the last play, if it was given (ADR-0353 P8); the own track, if any, is the track again.
    private void ReleaseGiven()
    {
        if (_givenHandle == null)
        {
            return;
        }

        _givenHandle.Dispose();
        _givenHandle = null;
        _asset = _ownAsset;
    }
}

/// <summary>
/// A world position a <see cref="CameraTrackComponent"/> follows while a track plays (ADR-0347). Read at every pose, with
/// nothing allocated by a read.
/// </summary>
internal interface ICameraTrackFollowSource
{
    /// <summary>What is followed, for the warning logged once when the position cannot be read any more.</summary>
    string Description { get; }

    /// <summary>The current world position, or false when it can no longer be read (the entity left the world, the pose is gone).</summary>
    bool TryGetWorldPosition(out Vector3 position);

    /// <summary>True when the last step of the physics moved the source (ADR-0499).</summary>
    bool MovedByPhysicsStep() => false;

    /// <summary>Whether presentation can read the source, without sampling a joint or preparing its palette.</summary>
    bool CanReadDrawnWorldPosition(RenderInterpolationClock clock) => false;

    /// <summary>The presented world position, or false when the track must retain the last valid logic offset.</summary>
    bool TryGetDrawnWorldPosition(RenderInterpolationClock clock, out Vector3 position)
    {
        position = default;
        return false;
    }
}
