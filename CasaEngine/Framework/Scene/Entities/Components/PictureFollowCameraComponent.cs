using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Math;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Keeps an entity at a place of the picture of the perspective camera of its entity by shifting the picture, so the camera does not
/// move (ADR-0609): for a 3D scene set on a large painted backdrop, whose picture scrolls. <see cref="PerspectiveCameraComponent.PictureOffset"/>
/// says where the target is kept, (0, 0) being the middle, and is never written. To move the camera itself in 2D, use
/// <see cref="Follow2dCameraComponent"/>.
/// <para/>
/// The shift is derived each time the projection is read, from the view of the camera and the place of the target, drawn places
/// inside a render scope; the shakes of the camera are left out. When the followed point cannot be computed (no target, or a target
/// behind the camera), the picture stays on the last point <see cref="Update"/> kept.
/// <para/>
/// A game changes the target at once with <see cref="Target"/>, or over a duration with <see cref="Follow"/>. To scroll the picture
/// itself, it reads <see cref="CurrentOffset"/>, clears <see cref="IsFollowing"/> and writes that value to
/// <see cref="PerspectiveCameraComponent.PictureOffset"/>, then moves it.
/// <para/>
/// A cutscene that plays a track or a shot on the camera frames the picture alone, up to its own end; so does a track played outside
/// a cutscene, up to the end of the track. The camera then takes back the pose it had before, and the follow goes on from there. For
/// another pose, the game writes it in the <c>Ended</c> event of the cutscene.
/// </summary>
/// <remarks>
/// Nothing is allocated by an update or a read. With a render clock on the camera, or else on the target, a blend is drawn between
/// its two last committed steps (ADR-0350); a cut never is.
/// </remarks>
[DisplayName("Follow Camera (picture)")]
public class PictureFollowCameraComponent : EntityComponent, IPictureShift, IRenderInterpolated
{
    // Under this depth a point is at the camera or behind it.
    private const float MinimumDepth = 1e-6f;

    private string _targetEntityName = string.Empty;
    private Vector3 _targetOffset;
    private Vector2 _boundsMin = new(-2f, -0.5f);
    private Vector2 _boundsMax = new(2f, 0.5f);

    private Entity _givenTarget;
    private Entity _namedTarget;

    // The last update of the world this component had its search in: a read does not search again before the next one.
    private int _searchedUpdate = -1;
    private bool _missingTargetReported;

    // The last followed point, in picture heights from the axis of the camera, before the bounds.
    private Vector2 _lastPoint;
    private bool _hasLastPoint;

    // The blend of the logic. It leaves from a point of the picture, in heights from the axis of the camera: the one that was in the
    // middle of the window, with the offset of the author in it. Its number tells it from the ones it replaced.
    private int _blend;
    private Vector2 _blendFrom;
    private Vector2 _blendOverrun;
    private double _blendSeconds;
    private double _blendElapsed;
    private CameraShotCurve _blendCurve;

    // The last update of the world the blend was advanced in, and its time before: what starts later in that update counts it too.
    private int _advancedUpdate = -1;
    private double _elapsedBeforeUpdate;

    // The update the picture was given back to the follow in: a blend asked for in it leaves from the picture shown without the follow.
    private bool _isFollowing = true;
    private int _givenBackUpdate = -1;

    private readonly CameraPoseHold _hold = new();

    // The framings of the two last steps of the clock, while a blend is drawn between them.
    private RenderInterpolationClock _clock;
    private Framing _previous;
    private Framing _current;

    /// <summary>
    /// Name of the entity of the world to follow. Used when no <see cref="Target"/> is given by code. Another name frames its entity
    /// at once.
    /// </summary>
    [SerializedProperty("target_entity_name")]
    public string TargetEntityName
    {
        get => _targetEntityName;
        set
        {
            if (!string.Equals(_targetEntityName, value ?? string.Empty, StringComparison.Ordinal))
            {
                Cut();
            }

            _targetEntityName = value ?? string.Empty;
            _searchedUpdate = -1;
            _missingTargetReported = false;
        }
    }

    /// <summary>Added to the position of the target, in world units and axes: a target that turns does not turn it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    [SerializedProperty("target_offset")]
    public Vector3 TargetOffset
    {
        get => _targetOffset;
        set
        {
            if (!IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The offset of the target must be finite.");
            }

            _targetOffset = value;
        }
    }

    /// <summary>True to keep the picture inside <see cref="BoundsMin"/> and <see cref="BoundsMax"/>.</summary>
    [SerializedProperty("has_bounds")]
    public bool HasBounds { get; set; }

    /// <summary>
    /// The top left corner of the backdrop, measured from the axis of the camera in heights of the picture, y down, so that it holds
    /// for every size and shape of window: a backdrop two screens high goes from -1 to 1. A height is the one of the field of view
    /// of the camera, before <see cref="PerspectiveCameraComponent.PictureScale"/>.
    /// </summary>
    /// <remarks>
    /// On an axis where the window shows more than the bounds, or where the maximum is not above the minimum, the picture is centred
    /// between them.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    [SerializedProperty("bounds_min")]
    public Vector2 BoundsMin
    {
        get => _boundsMin;
        set => _boundsMin = CheckBound(value);
    }

    /// <summary>The bottom right corner of the backdrop, as <see cref="BoundsMin"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    [SerializedProperty("bounds_max")]
    public Vector2 BoundsMax
    {
        get => _boundsMax;
        set => _boundsMax = CheckBound(value);
    }

    /// <summary>
    /// The followed entity: the one given by code while it lives, else the one named <see cref="TargetEntityName"/>, else null.
    /// Setting it frames the new entity at once; null gives the hand back to the name. Not saved, not cloned.
    /// </summary>
    [Browsable(false)]
    public Entity Target
    {
        get => ResolveTarget(isUpdate: false);
        set
        {
            _givenTarget = value;
            Cut();
        }
    }

    /// <summary>
    /// False to let the game place the picture with <see cref="PerspectiveCameraComponent.PictureOffset"/> alone: the picture is then
    /// not shifted. True by default, not saved, not cloned. Back to true, the picture frames the target at once; to come back softly,
    /// call <see cref="Follow"/> in the same update, then give <see cref="PerspectiveCameraComponent.PictureOffset"/> its value back.
    /// </summary>
    [Browsable(false)]
    public bool IsFollowing
    {
        get => _isFollowing;
        set
        {
            if (_isFollowing == value)
            {
                return;
            }

            _isFollowing = value;
            Cut();
            _givenBackUpdate = value ? CurrentUpdate : -1;
        }
    }

    /// <summary>True while the picture is on its way to the target of the last <see cref="Follow"/>.</summary>
    [Browsable(false)]
    public bool IsBlending => _blendElapsed < _blendSeconds;

    /// <summary>
    /// The whole offset the picture is shown with, <see cref="PerspectiveCameraComponent.PictureOffset"/> included; zero without a
    /// perspective camera.
    /// </summary>
    [Browsable(false)]
    public Vector2 CurrentOffset => FindCamera()?.ShownPictureOffset ?? Vector2.Zero;

    public PictureFollowCameraComponent()
    {
    }

    // A clone finds its own target: the entity found or given belongs to the world of the original.
    public PictureFollowCameraComponent(PictureFollowCameraComponent other) : base(other)
    {
        _targetEntityName = other._targetEntityName;
        _targetOffset = other._targetOffset;
        HasBounds = other.HasBounds;
        _boundsMin = other._boundsMin;
        _boundsMax = other._boundsMax;
    }

    public override PictureFollowCameraComponent Clone()
    {
        return new PictureFollowCameraComponent(this);
    }

    /// <summary>
    /// Goes from the picture shown now to the one of <paramref name="target"/>, in <paramref name="seconds"/> of the time of the world.
    /// The arrival is read again at each picture, so a target that walks is reached without a jump. Another call leaves from the
    /// picture shown at that moment. While <see cref="IsFollowing"/> is false, only the target changes.
    /// <para/>
    /// A call made during an update of the world counts the whole time of that update, wherever its caller is in the order of the
    /// updates: the picture leaves with the entities that start to move in the same update. A call made between two updates counts from
    /// the next one.
    /// </summary>
    /// <remarks>
    /// With <see cref="HasBounds"/>, the picture stays inside the bounds all the way, whatever the window becomes. When it leaves from
    /// outside them, where a game scrolled it, it comes back in on the way.
    /// </remarks>
    /// <param name="target">The entity to follow; null for the one named <see cref="TargetEntityName"/>.</param>
    /// <param name="targetOffset">The new <see cref="TargetOffset"/>.</param>
    /// <param name="seconds">How long the picture takes; 0 to frame the target at once.</param>
    /// <param name="curve">The law of the way: <see cref="CameraShotCurve.Damp"/> has no duration and is refused.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The offset is not finite, the duration is negative or not finite, or the curve is not one with a duration.
    /// </exception>
    public void Follow(Entity target, Vector3 targetOffset, float seconds, CameraShotCurve curve = CameraShotCurve.Ease)
    {
        if (!float.IsFinite(seconds) || seconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The duration of a blend must be finite and not negative.");
        }

        if (curve is not (CameraShotCurve.Cut or CameraShotCurve.Linear or CameraShotCurve.Ease))
        {
            throw new ArgumentOutOfRangeException(nameof(curve), curve, "The curve of a blend must have a duration.");
        }

        if (!IsFinite(targetOffset))
        {
            throw new ArgumentOutOfRangeException(nameof(targetOffset), targetOffset, "The offset of the target must be finite.");
        }

        PerspectiveCameraComponent camera = FindCamera();
        if (seconds == 0f || curve == CameraShotCurve.Cut || !_isFollowing || camera == null || !TryGetWindow(camera, out Vector2 window))
        {
            _givenTarget = target;
            _targetOffset = targetOffset;
            Cut();
            return;
        }

        // A blend already advanced in this update leaves its place to the new one, which counts the same time.
        float counted = _advancedUpdate == CurrentUpdate ? Owner?.World?.UpdatingSeconds ?? 0f : 0f;
        if (counted > 0f)
        {
            _blendElapsed = _elapsedBeforeUpdate;
        }

        // What is shown now keeps its own target in the steps already drawn.
        bool isGivenBack = _givenBackUpdate >= 0 && _givenBackUpdate == CurrentUpdate;
        Vector2 from = -(isGivenBack ? camera.PictureOffset : camera.ShownPictureOffset) / window;
        if (isGivenBack)
        {
            StopInterpolating();
        }

        Framing shown = Live with { Target = ResolveTarget(isUpdate: false) };
        _previous = Bake(_previous, shown);
        _current = Bake(_current, shown);

        _givenTarget = target;
        _targetOffset = targetOffset;
        _blend++;
        _blendFrom = from;
        _blendOverrun = HasBounds ? from - KeepInside(from, window) : Vector2.Zero;
        _blendSeconds = seconds;
        _blendElapsed = counted;
        _elapsedBeforeUpdate = 0d;
        _blendCurve = curve;
        _givenBackUpdate = -1;

        if (_clock == null)
        {
            StartInterpolating(FindClock(camera), isGivenBack ? Live : shown);
        }
    }

    public override void Detach()
    {
        StopInterpolating();
        _hold.Clear();
        base.Detach();
    }

    internal override void OnEntityShifted(Vector3 offset)
    {
        base.OnEntityShifted(offset);
        _hold.Shift(offset);
    }

    /// <summary>The picture follow that shifts the picture of <paramref name="camera"/>, or null.</summary>
    internal static PictureFollowCameraComponent Of(PerspectiveCameraComponent camera)
        => camera?.Owner?.GetComponent<PictureFollowCameraComponent>() is { } follow && ReferenceEquals(follow.FindCamera(), camera)
            ? follow
            : null;

    /// <summary>
    /// A cutscene or a track takes the camera: until the last of them gives it back, the picture is not shifted. Returns true for the
    /// first one, which must call this before it moves the camera.
    /// </summary>
    internal bool HoldPicture(object holder) => FindCamera() is { } camera && _hold.Take(holder, camera);

    /// <summary>
    /// Gives the camera back. The last one gives it its pose of before, and the picture to the follow. With
    /// <paramref name="drawsToItsEnd"/>, the last pose is still drawn up to its place when the camera is on a render clock. Returns
    /// true for the last one.
    /// </summary>
    internal bool ReleasePicture(object holder, bool drawsToItsEnd)
    {
        if (!_hold.Release(holder, drawsToItsEnd))
        {
            return false;
        }

        _givenBackUpdate = _isFollowing ? CurrentUpdate : -1;
        return true;
    }

    /// <summary>
    /// A cutscene started when another one gave the camera back goes on from its last picture: see <see cref="CameraPoseHold.TakeBack"/>.
    /// </summary>
    internal void TakePictureBack(object holder)
    {
        _givenBackUpdate = -1;
        _hold.TakeBack(holder);
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);

        if (FindCamera() == null)
        {
            Logs.WriteWarning($"{MessageOwner}: the entity has no perspective camera whose picture could follow.");
        }

        if (HasBounds)
        {
            ReportEmptyAxis("x", _boundsMin.X, _boundsMax.X);
            ReportEmptyAxis("y", _boundsMin.Y, _boundsMax.Y);
        }
    }

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);

        if (_givenTarget is { ToBeRemoved: true })
        {
            _givenTarget = null;
        }

        Entity target = ResolveTarget(isUpdate: true);
        _searchedUpdate = Owner?.World?.UpdateSequence ?? -1;
        if (!_hold.IsHeld && FindCamera() is { } camera && TryProject(camera, target, _targetOffset, out Vector2 point))
        {
            _lastPoint = point;
            _hasLastPoint = true;
        }

        AdvanceBlend(elapsedTime);
        _hold.Update();
    }

    Vector2 IPictureShift.ShiftPicture(PerspectiveCameraComponent camera, Vector2 pictureOffset)
    {
        if (!_isFollowing || _hold.IsHeld || !TryGetWindow(camera, out Vector2 window) || !ReferenceEquals(camera, FindCamera()))
        {
            return pictureOffset;
        }

        Vector2 centre;
        if (_clock is { IsRenderScopeOpen: true } clock && !(clock.Alpha >= 1f && !IsBlending))
        {
            centre = Mix(camera, pictureOffset, window, clock.Alpha);
        }
        else if (!TryGetCentre(Live, camera, pictureOffset, window, out centre))
        {
            return pictureOffset;
        }

        return -centre * window;
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        if (!keepPrevious)
        {
            if (fromAlpha >= 1f)
            {
                _previous = _current;
            }
            else if (_previous.Blend == _current.Blend)
            {
                _previous = _current with { Weight = MathHelper.Lerp(_previous.Weight, _current.Weight, fromAlpha) };
            }
            else if (FindCamera() is { } camera && TryGetWindow(camera, out Vector2 window))
            {
                // Between two blends, the drawing is at a point of neither: it goes on from there.
                Vector2 drawn = Mix(camera, camera.PictureOffset, window, fromAlpha);
                Vector2 overrun = HasBounds ? drawn - KeepInside(drawn, window) : Vector2.Zero;
                _previous = new Framing(-1, null, default, default, false, drawn, overrun, 0f);
            }
        }

        _current = Live with { Weight = StepWeight };
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        // The marked properties are read after this method: a value that is not finite is refused here, with what it belongs to.
        RefuseNotFinite(element, "target_offset");
        RefuseNotFinite(element, "bounds_min");
        RefuseNotFinite(element, "bounds_max");
    }

    /// <summary>
    /// What the picture is framed on: a target, and how far the picture is on its way to it (<paramref name="Weight"/>, 1 once there)
    /// from a point of the picture, which was out of the bounds by <paramref name="Overrun"/>. The one of the running blend reads the
    /// settings of the component, which may change on the way.
    /// </summary>
    private readonly record struct Framing(
        int Blend, Entity Target, Vector3 TargetOffset, Vector2 LastPoint, bool HasLastPoint, Vector2 From, Vector2 Overrun, float Weight);

    private Framing Live => new(_blend, _givenTarget, _targetOffset, _lastPoint, _hasLastPoint, _blendFrom, _blendOverrun, WeightAt(_blendElapsed));

    /// <summary>
    /// The weight of the blend at the instant of the step being committed: the clock has the time of the update that runs, which this
    /// component may not have counted yet, and the step may be earlier. So the drawn speed does not depend on the rate of the pictures.
    /// </summary>
    private float StepWeight
    {
        get
        {
            if (!IsBlending || _clock == null)
            {
                return WeightAt(_blendElapsed);
            }

            double notCounted = _advancedUpdate == CurrentUpdate ? 0d : Owner?.World?.UpdatingSeconds ?? 0d;
            return WeightAt(_blendElapsed + notCounted - (_clock.TimeSeconds - _clock.CaptureStepSeconds));
        }
    }

    private float WeightAt(double elapsed)
    {
        if (elapsed >= _blendSeconds)
        {
            return 1f;
        }

        float progress = (float)(Math.Max(0d, elapsed) / _blendSeconds);
        return _blendCurve == CameraShotCurve.Ease ? CameraShotBlend.EaseWeight(progress) : progress;
    }

    private int CurrentUpdate => Owner?.World?.UpdateSequence ?? -1;

    /// <summary>Ends the blend and forgets the step before, so that the next picture is the one of the target.</summary>
    private void Cut()
    {
        _blend++;
        _blendSeconds = 0d;
        _blendElapsed = 0d;
        _givenBackUpdate = -1;
        StopInterpolating();
    }

    private void AdvanceBlend(float elapsedTime)
    {
        _advancedUpdate = CurrentUpdate;
        _elapsedBeforeUpdate = _blendElapsed;
        if (IsBlending && elapsedTime > 0f)
        {
            _blendElapsed += elapsedTime;
        }

        bool isDrawn = IsBlending || (_clock != null && (_previous.Blend != _blend || _previous.Weight < 1f));
        RenderInterpolationClock clock = isDrawn ? FindClock(FindCamera()) : null;
        if (!ReferenceEquals(clock, _clock))
        {
            StopInterpolating();
            StartInterpolating(clock, Live);
        }
    }

    private void StartInterpolating(RenderInterpolationClock clock, in Framing shown)
    {
        _clock = clock;
        _previous = shown;
        _current = shown;
        _clock?.Attach(this);
    }

    private void StopInterpolating()
    {
        _clock?.Detach(this);
        _clock = null;
        _previous = default;
        _current = default;
    }

    /// <summary>The clock the camera is drawn on, else the one of the target.</summary>
    private RenderInterpolationClock FindClock(PerspectiveCameraComponent camera)
        => FindClock((SceneComponent)camera) ?? FindClock(ResolveTarget(isUpdate: false)?.RootComponent);

    private static RenderInterpolationClock FindClock(SceneComponent component)
    {
        for (; component != null; component = component.SpatialParent)
        {
            if (component.RenderInterpolationClock is { } clock)
            {
                return clock;
            }
        }

        return null;
    }

    /// <summary>A framing of the blend that ends, with the target it had; one of an earlier blend already has its own.</summary>
    private Framing Bake(in Framing framing, in Framing shown)
        => framing.Blend == _blend ? shown with { Weight = framing.Weight } : framing;

    /// <summary>What a height of the picture is worth, in fractions of the width and of the height of the window; false without a window.</summary>
    private static bool TryGetWindow(PerspectiveCameraComponent camera, out Vector2 window)
    {
        Viewport viewport = camera.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0)
        {
            window = default;
            return false;
        }

        window = new Vector2(camera.PictureScale.X / viewport.AspectRatio, camera.PictureScale.Y);
        return true;
    }

    /// <summary>The point of the picture in the middle of the window between the two last steps, in heights from the axis of the camera.</summary>
    private Vector2 Mix(PerspectiveCameraComponent camera, Vector2 pictureOffset, Vector2 window, float alpha)
    {
        // The step of the running blend moves with its settings; the others keep theirs.
        Framing live = Live;
        Framing previous = _previous.Blend == _blend ? live with { Weight = _previous.Weight } : _previous;
        Framing current = _current.Blend == _blend ? live with { Weight = _current.Weight } : _current;
        if (!TryGetCentre(previous, camera, pictureOffset, window, out Vector2 from))
        {
            from = -pictureOffset / window;
        }

        if (!TryGetCentre(current, camera, pictureOffset, window, out Vector2 to))
        {
            to = -pictureOffset / window;
        }

        return Vector2.Lerp(from, to, alpha);
    }

    /// <summary>
    /// The point of the picture a framing puts in the middle of the window, in heights from the axis of the camera. False when it is on
    /// a target no point of which was ever followed: the picture is then the one of the author.
    /// </summary>
    private bool TryGetCentre(
        in Framing framing, PerspectiveCameraComponent camera, Vector2 pictureOffset, Vector2 window, out Vector2 centre)
    {
        // The window or the bounds may have changed since the start: what was inside stays inside.
        Vector2 start = HasBounds ? KeepInside(framing.From - framing.Overrun, window) + framing.Overrun : framing.From;
        centre = start;
        if (framing.Weight <= 0f)
        {
            return true;
        }

        Entity target = framing.Blend == _blend
            ? ResolveTarget(isUpdate: false)
            : framing.Target is { } kept && IsInWorld(kept, Owner?.World) ? kept : null;
        Vector2 arrival = -pictureOffset / window;
        bool isFollowed = TryProject(camera, target, framing.TargetOffset, out Vector2 point);
        if (!isFollowed && framing.HasLastPoint)
        {
            point = framing.LastPoint;
            isFollowed = true;
        }

        if (isFollowed)
        {
            arrival += point;
            if (HasBounds)
            {
                arrival = KeepInside(arrival, window);
            }
        }

        if (framing.Weight >= 1f)
        {
            centre = arrival;
            return isFollowed;
        }

        centre = Vector2.Lerp(start, arrival, framing.Weight);
        return true;
    }

    /// <summary>The nearest point of the picture that leaves the whole window inside the bounds.</summary>
    private Vector2 KeepInside(Vector2 centre, Vector2 window) => new(
        KeepInside(centre.X, 0.5f / window.X, _boundsMin.X, _boundsMax.X),
        KeepInside(centre.Y, 0.5f / window.Y, _boundsMin.Y, _boundsMax.Y));

    private static float KeepInside(float centre, float halfWindow, float minimum, float maximum)
    {
        float lowest = minimum + halfWindow;
        float highest = maximum - halfWindow;
        return lowest < highest ? Math.Clamp(centre, lowest, highest) : (minimum + maximum) * 0.5f;
    }

    /// <summary>
    /// The place of a target in the picture of the camera without its shakes, in heights of the picture from its axis, y down. False
    /// for no target, or a target that is not in front of the camera.
    /// </summary>
    private static bool TryProject(PerspectiveCameraComponent camera, Entity target, Vector3 offset, out Vector2 point)
    {
        point = default;
        if (target?.RootComponent is not { } root)
        {
            return false;
        }

        Vector3 seen = Vector3.Transform(root.Position + offset, camera.UnshakenViewMatrix);
        float depth = -seen.Z;
        if (!(depth > MinimumDepth))
        {
            return false;
        }

        float height = 2f * depth * MathF.Tan(camera.FieldOfView * 0.5f);
        point = new Vector2(seen.X / height, -seen.Y / height);
        return float.IsFinite(point.X) && float.IsFinite(point.Y);
    }

    private PerspectiveCameraComponent FindCamera() => Owner?.GetComponent<PerspectiveCameraComponent>();

    /// <summary>
    /// The entity to follow. The update searches the world for the name once at most; a read searches only in a world whose update did
    /// not, such as the one open in the editor, which is not updated.
    /// </summary>
    private Entity ResolveTarget(bool isUpdate)
    {
        var world = Owner?.World;
        if (_givenTarget != null && IsInWorld(_givenTarget, world))
        {
            return _givenTarget;
        }

        if (_targetEntityName.Length == 0)
        {
            return null;
        }

        if (_namedTarget != null && IsInWorld(_namedTarget, world) && BearsTheName(_namedTarget))
        {
            return _namedTarget;
        }

        if (world == null || (!isUpdate && _searchedUpdate == world.UpdateSequence))
        {
            return null;
        }

        _namedTarget = null;
        IList<Entity> entities = world.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            if (IsInWorld(entities[index], world) && BearsTheName(entities[index]))
            {
                _namedTarget = entities[index];
                _missingTargetReported = false;
                return _namedTarget;
            }
        }

        if (isUpdate && !_missingTargetReported)
        {
            _missingTargetReported = true;
            Logs.WriteWarning($"{MessageOwner}: no entity named '{_targetEntityName}' in world '{world.Name}'. The picture does not follow anything.");
        }

        return null;
    }

    private bool BearsTheName(Entity entity) => string.Equals(entity.Name, _targetEntityName, StringComparison.Ordinal);

    private static bool IsInWorld(Entity entity, CasaEngine.Framework.Scene.World.World world)
        => !entity.ToBeRemoved
           && (world == null
               || (ReferenceEquals(entity.World, world) && entity.WorldPhase is EntityWorldPhase.Entering or EntityWorldPhase.Entered));

    private string MessageOwner => $"{nameof(PictureFollowCameraComponent)} '{Name}' of entity '{Owner?.Name}'";

    private void ReportEmptyAxis(string axis, float minimum, float maximum)
    {
        if (!(maximum > minimum))
        {
            Logs.WriteWarning($"{MessageOwner}: 'bounds_max' ({axis} {maximum}) is not above 'bounds_min' ({axis} {minimum}). The picture is centred between them on this axis.");
        }
    }

    private static void RefuseNotFinite(JObject element, string key)
    {
        if (element[key] is not JObject node)
        {
            return;
        }

        foreach (KeyValuePair<string, JToken> component in node)
        {
            if (component.Value is { Type: JTokenType.Float } value && !float.IsFinite(value.Value<float>()))
            {
                throw new InvalidDataException(
                    $"The {nameof(PictureFollowCameraComponent)} '{element["name"]}' of entity '{Entity.LoadingEntity}' has a '{key}' whose {component.Key} is not finite: {value}.");
            }
        }
    }

    private static Vector2 CheckBound(Vector2 value)
        => float.IsFinite(value.X) && float.IsFinite(value.Y)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "A bound of the picture must be finite.");

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
