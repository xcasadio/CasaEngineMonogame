using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Scene.Cameras;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// A camera behaviour (ADR-0148) that poses the perspective camera of its entity from a <see cref="CameraTrackAsset"/>
/// (ADR-0266): one pose per key frame, read on the frame of a video of the world, so the camera and the picture never drift
/// apart. While it plays it owns the pose: the local position and orientation of the camera component, its
/// <see cref="PerspectiveCameraComponent.FieldOfView"/> and, when the track gives one, its depth range. The camera is
/// expected to have no parent. Without a depth range in the track the camera keeps the one it has.
/// <para/>
/// JSON: <c>track</c>, the name or the id of a catalogued <c>cameratrack</c> asset, resolved by
/// <see cref="InitializeWithWorld"/>; <c>clock</c> (optional), the name of an entity of the world whose root component is a
/// <see cref="VideoSpriteComponent"/>. The clock is looked up by <see cref="Play"/>, not at initialisation: an entity is
/// listed by its world only once it is initialised, so a video declared after the camera is still found.
/// <para/>
/// With a clock, <see cref="Play"/> poses the camera at once for the picture the video shows, then the video poses it again
/// in each of its updates, with no delay: a step track at each change of picture, a linear or Hermite track at the played time of the
/// video between its pictures (<see cref="VideoSpriteComponent.PositionSeconds"/>, ADR-0318 D7). The track ends when the
/// video ends, on the key of its last picture. Without a clock the track counts its own time, scaled like the time of a
/// <see cref="VideoSpriteComponent"/>, at the frame rate of the track: a step track at each whole frame, a linear or Hermite track at
/// the exact time; it ends once the last key has been shown for a whole frame. At its end the camera keeps the pose of the
/// last key. Before the first key the track has no pose: the camera keeps the one it has (<see cref="HasPose"/>).
/// <para/>
/// A clock that cannot be found, or an entity without a perspective camera, is reported once by <see cref="Play"/> with its
/// context; the track then does not play and <see cref="IsEnded"/> is true. Nothing is logged by the frames.
/// </summary>
[DisplayName("Camera Track")]
public class CameraTrackComponent : EntityComponent, IDisposable
{
    private static readonly string CameraTrackAssetType = Constants.FileNameExtensions.CameraTrack.TrimStart('.');

    private readonly Action<int> _onFrameChanged;
    private readonly Action _onAdvanced;
    private AssetHandle<CameraTrackAsset> _assetHandle;
    private CameraTrackAsset _asset;
    private VideoSpriteComponent _clock;
    private PerspectiveCameraComponent _camera;
    private bool _isPlaying;
    private bool _isEnded;
    private bool _hasPose;
    private double _time;
    private int _ownFrame = -1;

    /// <summary>Name or id of the catalogued <c>cameratrack</c> asset. Resolved by <see cref="InitializeWithWorld"/>.</summary>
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

    /// <summary>True once <see cref="InitializeWithWorld"/> loaded the track; false before it and after <see cref="Detach"/>.</summary>
    internal bool IsLoaded => _asset != null;

    /// <summary>True once the track gave a pose to the camera since the last <see cref="Play"/>.</summary>
    public bool HasPose => _hasPose;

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
    /// Starts the track from its first picture. The camera is posed at once for the picture the clock shows, or for the first
    /// frame of the track without a clock. Playing again restarts it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The track is not loaded: <see cref="InitializeWithWorld"/> did not run.</exception>
    public void Play()
    {
        if (_asset == null)
        {
            throw new InvalidOperationException(
                $"{nameof(CameraTrackComponent)}: the track '{Track}' is not loaded; the component is not initialized in a world.");
        }

        PlayGeneration++;
        Unsubscribe();
        _isPlaying = false;
        _isEnded = false;
        _hasPose = false;
        _time = 0.0;
        _ownFrame = 0;

        if (!ResolveCamera() || !ResolveClock())
        {
            _isEnded = true;
            return;
        }

        _isPlaying = true;
        if (_clock != null)
        {
            _clock.FrameChanged += _onFrameChanged;
            _clock.Advanced += _onAdvanced;
            ApplyClock(_clock.CurrentFrameIndex);
        }
        else
        {
            ApplyFrame(0);
        }
    }

    /// <summary>Stops the track where it is. The camera keeps its pose. <see cref="IsEnded"/> is false afterwards.</summary>
    public void Stop()
    {
        Unsubscribe();
        _isPlaying = false;
        _isEnded = false;
    }

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);

        if (!_isPlaying)
        {
            return;
        }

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

        _time += elapsedTime;
        var position = _time * _asset.FrameRateNumerator / _asset.FrameRateDenominator;
        var frame = (long)position;
        if (frame > _asset.LastFrame)
        {
            ApplyFrame(_asset.LastFrame);
            End();
            return;
        }

        if (_asset.Interpolation != CameraTrackInterpolation.Step)
        {
            // A linear or Hermite track follows the exact time between its frames.
            _ownFrame = (int)frame;
            ApplyPose(position);
        }
        else if (frame != _ownFrame)
        {
            _ownFrame = (int)frame;
            ApplyFrame(_ownFrame);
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

    // A step track takes the key of the picture; a linear or Hermite track the played time of the video between its
    // pictures, never past its last picture (the pose it ends on), and the key of the picture once the video ended.
    private void ApplyClock(int frame)
    {
        if (_asset.Interpolation == CameraTrackInterpolation.Step || _clock.IsEnded)
        {
            ApplyFrame(frame);
        }
        else
        {
            ApplyPose(Math.Min(_clock.PositionFrames, _clock.FrameCount - 1));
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

    private void ApplyFrame(int frame)
    {
        if (_asset.TrySample(frame, out var pose))
        {
            SetPose(pose);
        }
    }

    private void ApplyPose(double frame)
    {
        if (_asset.TrySample(frame, out var pose))
        {
            SetPose(pose);
        }
    }

    private void SetPose(in CameraTrackPose pose)
    {
        var camera = _camera;
        camera.LocalPosition = pose.Position;
        camera.LocalOrientation = pose.Rotation;
        camera.FieldOfView = pose.FieldOfView;
        if (pose.HasDepthRange)
        {
            // Each setter clamps against the other plane: the one that must not cross the other goes first.
            if (pose.NearPlane >= camera.FarPlane)
            {
                camera.FarPlane = pose.FarPlane;
                camera.NearPlane = pose.NearPlane;
            }
            else
            {
                camera.NearPlane = pose.NearPlane;
                camera.FarPlane = pose.FarPlane;
            }
        }

        _hasPose = true;
    }

    private bool ResolveCamera()
    {
        _camera = Owner?.GetComponent<PerspectiveCameraComponent>();
        if (_camera != null)
        {
            return true;
        }

        Logs.WriteError(
            $"{nameof(CameraTrackComponent)} '{Name}' of entity '{Owner?.Name}': the entity has no perspective camera to pose with track '{Track}'. The track does not play.");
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
            throw CreateFailure("no track is named.", null);
        }

        var assetInfo = Guid.TryParse(Track, out var assetId) ? AssetCatalog.Get(assetId) : AssetCatalog.Get(Track);
        if (assetInfo == null)
        {
            throw CreateFailure("it is not in the asset catalog.", null);
        }

        if (!string.Equals(assetInfo.AssetType, CameraTrackAssetType, StringComparison.OrdinalIgnoreCase))
        {
            throw CreateFailure($"asset '{assetInfo.Name}' ({assetInfo.Id}) is a '{assetInfo.AssetType}' asset, not a camera track.", null);
        }

        try
        {
            _assetHandle = assetContentManager.Acquire<CameraTrackAsset>(assetInfo.Id);
        }
        catch (Exception exception)
        {
            throw CreateFailure($"the asset '{assetInfo.Name}' ({assetInfo.Id}) cannot be loaded: {exception.Message}", exception);
        }

        _asset = _assetHandle.Asset;
    }

    private InvalidDataException CreateFailure(string reason, Exception innerException)
    {
        return new InvalidDataException(
            $"{nameof(CameraTrackComponent)}: invalid 'track' '{Track}': {reason}", innerException);
    }

    private void ReleaseTrack()
    {
        Unsubscribe();
        _clock = null;
        _camera = null;
        _isPlaying = false;
        _isEnded = false;
        _hasPose = false;
        _asset = null;
        _assetHandle?.Dispose();
        _assetHandle = null;
    }
}
