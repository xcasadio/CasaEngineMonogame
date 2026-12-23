using System.ComponentModel;
using System.Runtime.InteropServices;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// A camera behaviour (ADR-0148) that keeps a group of entities at a chosen size and place in the picture. It sits on the
/// entity of a <see cref="PerspectiveCameraComponent"/>, next to an <see cref="OrbitCameraComponent"/>: it computes the target
/// and the distance of the orbit, whose <see cref="OrbitCameraComponent.Yaw"/> and <see cref="OrbitCameraComponent.Pitch"/> stay
/// free for the game.
/// <para/>
/// The camera stands at the smallest distance at which the sphere of every target is inside a window of the picture
/// (<see cref="FramingSize"/>, <see cref="ScreenPosition"/>), between <see cref="MinDistance"/> and <see cref="MaxDistance"/>. The
/// field of view is never changed to frame. The target and the distance are damped, each with its half-life in seconds. An
/// entity that joins or leaves the group starts a blend of <see cref="MemberBlendSeconds"/>; <see cref="BlendFrom"/> starts one
/// from another camera.
/// <para/>
/// The world poses it after all its entities. It stands still while the time scale is zero, while the group is empty, and while
/// a <see cref="CameraTrackComponent"/> of its entity plays. A destroyed or disabled target is ignored; a hidden one is framed.
/// The camera is expected to have no parent.
/// </summary>
[DisplayName("Target Group Camera")]
public class TargetGroupCameraComponent : EntityComponent
{
    /// <summary>Radius of a target that does not give one.</summary>
    public const float DefaultRadius = 1f;

    private readonly List<CameraGroupTarget> _targets = [];
    private readonly List<FramedSphere> _spheres = [];
    private readonly List<Entity> _framed = [];
    private Vector3 _targetOffset;
    private Vector2 _framingSize = new(0.8f, 0.8f);
    private Vector2 _screenPosition;
    private float _minDistance = 1f;
    private float _maxDistance = CameraComponent.DefaultFarPlane;
    private float _targetHalfLifeSeconds = 0.1f;
    private float _distanceHalfLifeSeconds = 0.2f;
    private float _memberBlendSeconds = 0.5f;

    private WorldRuntimeSystems _registeredSystems;
    private bool _setupReported;

    //  The damped framing, and the framing asked for at the last pose. Without a pose, the next one lands on the framing.
    private bool _hasPose;
    private Vector3 _target;
    private float _distance;
    private Vector3 _goalTarget;
    private float _goalDistance;
    private OrbitPose _shown;

    //  The blend that plays, from a pose that no longer moves.
    private bool _isBlending;
    private OrbitPose _blendStart;
    private float _blendYawTurn;
    private double _blendElapsed;
    private float _blendDuration;

    //  The field of view of the camera, kept while a blend writes another one on it.
    private bool _ownsFieldOfView;
    private float _settledFieldOfView;

    //  The blend asked for by BlendFrom: it starts at the next pose, which knows the depth of the group.
    private bool _isBlendRequested;
    private bool _isRequestedFromItself;
    private Matrix _requestedView;
    private float? _requestedFieldOfView;
    private float _requestedDuration;

    //  The angles the game wanted when the group emptied during a blend, given back with the next target.
    private bool _hasWantedAngles;
    private Vector2 _wantedAngles;
    private Vector2 _lentAngles;

    public TargetGroupCameraComponent()
    {
    }

    /// <summary>Copies the settings and the named targets, not the entities found nor those given by code.</summary>
    public TargetGroupCameraComponent(TargetGroupCameraComponent other) : base(other)
    {
        _targetOffset = other._targetOffset;
        _framingSize = other._framingSize;
        _screenPosition = other._screenPosition;
        _minDistance = other._minDistance;
        _maxDistance = other._maxDistance;
        _targetHalfLifeSeconds = other._targetHalfLifeSeconds;
        _distanceHalfLifeSeconds = other._distanceHalfLifeSeconds;
        _memberBlendSeconds = other._memberBlendSeconds;
        SetNamedTargets(other.GetNamedTargets());

        //  The camera copied with this one may have the field of view of a blend: the first pose gives it back its own.
        _ownsFieldOfView = other._ownsFieldOfView;
        _settledFieldOfView = other._settledFieldOfView;
    }

    /// <summary>The targets, named and given by code, in the order they were added.</summary>
    [Browsable(false)]
    public IReadOnlyList<CameraGroupTarget> Targets => _targets;

    /// <summary>Added to the position of every target, in world axes: to aim at the chest of a character whose origin is at its feet.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    public Vector3 TargetOffset
    {
        get => _targetOffset;
        set => _targetOffset = Check(value, IsFinite(value), "must be finite");
    }

    /// <summary>Width and height of the window the group must fit in, in fractions of the picture, above 0 and up to 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is out of ]0, 1].</exception>
    public Vector2 FramingSize
    {
        get => _framingSize;
        set => _framingSize = Check(value, IsFramingSize(value), FramingSizeRule);
    }

    /// <summary>
    /// Centre of the window from the centre of the picture, in fractions of the picture: 0 is the centre, -0.5 and 0.5 are the
    /// edges, y points down.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is out of [-0.5, 0.5].</exception>
    public Vector2 ScreenPosition
    {
        get => _screenPosition;
        set => _screenPosition = Check(value, IsScreenPosition(value), ScreenPositionRule);
    }

    /// <summary>
    /// The smallest distance from the camera to the plane of the centre of the group. Use <see cref="SetDistanceRange"/> to
    /// change both limits.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not above 0, or is above <see cref="MaxDistance"/>.</exception>
    public float MinDistance
    {
        get => _minDistance;
        set => SetDistanceRange(value, _maxDistance);
    }

    /// <summary>The greatest distance from the camera to the plane of the centre of the group.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not finite, or is below <see cref="MinDistance"/>.</exception>
    public float MaxDistance
    {
        get => _maxDistance;
        set => SetDistanceRange(_minDistance, value);
    }

    /// <summary>
    /// Time after which half of the gap between what the camera looks at and what it should look at remains. 0: no damping.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or not finite.</exception>
    public float TargetHalfLifeSeconds
    {
        get => _targetHalfLifeSeconds;
        set => _targetHalfLifeSeconds = Check(value, IsDuration(value), DurationRule);
    }

    /// <summary>Time after which half of the gap between the distance and the one that frames the group remains. 0: no damping.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or not finite.</exception>
    public float DistanceHalfLifeSeconds
    {
        get => _distanceHalfLifeSeconds;
        set => _distanceHalfLifeSeconds = Check(value, IsDuration(value), DurationRule);
    }

    /// <summary>
    /// Duration of the blend to the new framing when an entity joins or leaves the group. 0: no blend, the damping alone acts.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or not finite.</exception>
    public float MemberBlendSeconds
    {
        get => _memberBlendSeconds;
        set => _memberBlendSeconds = Check(value, IsDuration(value), DurationRule);
    }

    /// <summary>Sets both limits of the distance.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The minimum is not above 0, or the maximum is below it or not finite.</exception>
    public void SetDistanceRange(float minDistance, float maxDistance)
    {
        if (!IsDistanceRange(minDistance, maxDistance))
        {
            throw new ArgumentOutOfRangeException(
                nameof(minDistance),
                $"The distance range {minDistance}..{maxDistance} is not valid: {DistanceRangeRule}. Use SetDistanceRange to change both limits.");
        }

        _minDistance = minDistance;
        _maxDistance = maxDistance;
    }

    public override TargetGroupCameraComponent Clone()
    {
        return new TargetGroupCameraComponent(this);
    }

    /// <summary>
    /// Goes smoothly from the present pose of <paramref name="source"/> to the framing of the group, in
    /// <paramref name="seconds"/>. The pose of the source is read now and does not move any more; the framing follows the group.
    /// The next pose of this camera is the one of the source, then its target, distance, angles and field of view are blended,
    /// slowly at the start and at the end. The source can be the camera of this component. Does not change the camera of a view.
    /// <para/>
    /// A roll of the source is lost at once. Its picture offset, picture scale and depth range are not blended. A field of view
    /// the game writes on this camera during the blend is overwritten.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The duration is negative or not finite.</exception>
    public void BlendFrom(CameraComponent source, float seconds)
    {
        ArgumentNullException.ThrowIfNull(source);
        Check(seconds, IsDuration(seconds), DurationRule);
        if (seconds == 0f)
        {
            SnapToTargets();
            return;
        }

        _isBlendRequested = true;
        _isRequestedFromItself = ReferenceEquals(source.Owner, Owner);
        _requestedView = source.WorldMatrixNoScale;
        _requestedFieldOfView = (source as PerspectiveCameraComponent)?.FieldOfView;
        _requestedDuration = seconds;
    }

    /// <summary>Lands on the framing of the group at the next pose, without damping nor blend: a cut.</summary>
    public void SnapToTargets()
    {
        _hasPose = false;
        _isBlendRequested = false;
    }

    /// <summary>
    /// Adds an entity to the group. When it is already there only its radius changes. An entity added this way is not saved; it
    /// leaves the group for good once destroyed.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The radius is negative or not finite.</exception>
    public void AddTarget(Entity entity, float radius = DefaultRadius)
    {
        ArgumentNullException.ThrowIfNull(entity);
        Check(radius, IsRadius(radius), RadiusRule);
        int index = IndexOf(entity);
        if (index >= 0)
        {
            _targets[index].Radius = radius;
            return;
        }

        _targets.Add(new CameraGroupTarget(string.Empty, entity, radius));
    }

    /// <summary>Removes an entity from the group, with its name when it was a named target. False when it is not in the group.</summary>
    public bool RemoveTarget(Entity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        //  Until the next pose, an entity can be there twice: given by code, and by a name not looked up yet.
        bool isRemoved = false;
        for (int index = FindTarget(entity); index >= 0; index = FindTarget(entity))
        {
            _targets.RemoveAt(index);
            isRemoved = true;
        }

        return isRemoved;
    }

    /// <summary>Changes the radius of a target. False when the entity is not in the group.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The radius is negative or not finite.</exception>
    public bool SetTargetRadius(Entity entity, float radius)
    {
        ArgumentNullException.ThrowIfNull(entity);
        Check(radius, IsRadius(radius), RadiusRule);
        int index = FindTarget(entity);
        if (index < 0)
        {
            return false;
        }

        _targets[index].Radius = radius;
        return true;
    }

    /// <summary>Empties the group, names included. The camera keeps its pose.</summary>
    public void ClearTargets()
    {
        _targets.Clear();
    }

    /// <summary>A copy of the named targets, in their order: what is saved.</summary>
    public CameraGroupTargetData[] GetNamedTargets()
    {
        var named = new List<CameraGroupTargetData>(_targets.Count);
        foreach (CameraGroupTarget target in _targets)
        {
            if (target.IsNamed)
            {
                named.Add(new CameraGroupTargetData(target.EntityName, target.Radius));
            }
        }

        return named.ToArray();
    }

    /// <summary>
    /// Replaces the named targets. The entities given by code stay in the group. A name is looked up in the world of the camera
    /// until an entity bears it, and again when that entity is destroyed.
    /// </summary>
    /// <exception cref="ArgumentException">A name is blank or given twice, or a radius is negative or not finite.</exception>
    public void SetNamedTargets(IReadOnlyList<CameraGroupTargetData> targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        for (int index = 0; index < targets.Count; index++)
        {
            string error = GetTargetError(targets, index);
            if (error != null)
            {
                throw new ArgumentException($"Target {index}: {error}.", nameof(targets));
            }
        }

        var named = new List<CameraGroupTarget>(targets.Count);
        foreach (CameraGroupTargetData data in targets)
        {
            //  A name already reported missing is not reported again because the list was edited.
            bool isReported = _targets.Exists(target => target.IsReported && string.Equals(target.EntityName, data.EntityName, StringComparison.Ordinal));
            named.Add(new CameraGroupTarget(data.EntityName, null, data.Radius) { IsReported = isReported });
        }

        _targets.RemoveAll(target => target.IsNamed);
        _targets.InsertRange(0, named);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        _hasPose = false;
        _registeredSystems = Owner?.World?.RuntimeSystems;
        _registeredSystems?.RegisterTargetGroupCamera(this);
    }

    protected override void OnDisable()
    {
        _registeredSystems?.UnregisterTargetGroupCamera(this);
        _registeredSystems = null;
        _isBlendRequested = false;
        _framed.Clear();
        EndBlend(Owner?.GetComponent<PerspectiveCameraComponent>(), Owner?.GetComponent<OrbitCameraComponent>());

        base.OnDisable();
    }

    internal override void OnEntityShifted(Vector3 offset)
    {
        base.OnEntityShifted(offset);
        _target += offset;
        _goalTarget += offset;
        _shown = _shown with { Target = _shown.Target + offset };
        _blendStart = _blendStart with { Target = _blendStart.Target + offset };
        _requestedView.Translation += offset;
        Owner.GetComponent<OrbitCameraComponent>()?.ShiftTarget(offset);
    }

    /// <summary>
    /// Poses the camera for the time that passed. Called by the world after all its entities (<see cref="WorldRuntimeSystems"/>).
    /// Allocates nothing.
    /// </summary>
    internal void PoseCamera(float elapsedTime)
    {
        //  The edited world shows the framing itself: nothing plays there.
        bool isEdited = Owner.World.ExecutionPolicy?.IsEditorPreview == true;
        bool isPaused = !(elapsedTime > 0f);
        if (isPaused && _hasPose && !_isBlendRequested && !isEdited)
        {
            return;
        }

        if (!TryGetSetup(out PerspectiveCameraComponent camera, out OrbitCameraComponent orbit))
        {
            return;
        }

        if (Owner.GetComponent<CameraTrackComponent>() is { IsPlaying: true })
        {
            //  The track owns the pose and the field of view. The framing comes back by a cut.
            _hasPose = false;
            _isBlending = false;
            orbit.IsPoseHeld = false;
            _ownsFieldOfView = false;
            return;
        }

        if (Owner.World.RuntimeSystems.IsHeldByManualCameraShot(camera))
        {
            //  The shot owns the pose, not the field of view. The framing comes back by a cut.
            _hasPose = false;
            EndBlend(camera, orbit);
            return;
        }

        if (camera.Viewport.Width <= 0 || camera.Viewport.Height <= 0)
        {
            return;
        }

        bool isGroupChanged = UpdateTargets();
        if (_spheres.Count == 0)
        {
            if (_hasPose)
            {
                WaitForTarget(orbit);
            }
            else
            {
                EndBlend(camera, orbit);
            }

            return;
        }

        if (_hasWantedAngles)
        {
            //  Angles the game wrote meanwhile are the ones it wants now.
            _hasWantedAngles = false;
            if (new Vector2(orbit.Yaw, orbit.Pitch) == _lentAngles)
            {
                orbit.IsPoseHeld = _isBlending;
                orbit.Yaw = _wantedAngles.X;
                orbit.Pitch = _wantedAngles.Y;
            }
        }

        float fieldOfView = _ownsFieldOfView ? _settledFieldOfView : camera.FieldOfView;
        ComputeGoal(camera, orbit, fieldOfView, out Vector3 goalTarget, out float goalDistance);

        bool isCut = false;
        if (isEdited || (!_hasPose && !_isBlendRequested))
        {
            isCut = !_hasPose;
            EndBlend(camera, orbit);
            LandOn(goalTarget, goalDistance);
        }
        else if (_isBlendRequested)
        {
            isCut = !_isRequestedFromItself;
            LandOn(goalTarget, goalDistance);
            StartBlend(ConvertRequestedView(orbit, fieldOfView), 0d, _requestedDuration, fieldOfView);
        }
        else if (isGroupChanged && _memberBlendSeconds > 0f)
        {
            //  The damping starts again from the new framing: the blend alone smooths the change.
            LandOn(goalTarget, goalDistance);
            OrbitPose start = _isBlending ? _shown : new OrbitPose(_shown.Target, _shown.Distance, orbit.Yaw, orbit.Pitch, fieldOfView);
            StartBlend(start, elapsedTime, _memberBlendSeconds, fieldOfView);
        }
        else
        {
            //  A change of the group moves the framing at once, not in a straight line during the update.
            Vector3 previousTarget = isGroupChanged ? goalTarget : _goalTarget;
            float previousDistance = isGroupChanged ? goalDistance : _goalDistance;
            _target = TargetGroupMotion.Damp(_target, previousTarget, goalTarget, elapsedTime, _targetHalfLifeSeconds);
            _distance = TargetGroupMotion.Damp(_distance, previousDistance, goalDistance, elapsedTime, _distanceHalfLifeSeconds);
            _blendElapsed += elapsedTime;
        }

        _goalTarget = goalTarget;
        _goalDistance = goalDistance;
        _hasPose = true;
        _isBlendRequested = false;
        ShowPose(camera, orbit, fieldOfView);
        if (isCut)
        {
            camera.ResetInterpolation();
        }
    }

    /// <summary>
    /// The group is empty: the camera keeps its pose and joins the next target from there. The orbit is free meanwhile. When a
    /// blend was playing, the orbit takes the angles shown, so that a write of the game does not jump to the final ones.
    /// </summary>
    private void WaitForTarget(OrbitCameraComponent orbit)
    {
        _isBlendRequested = false;
        if (orbit.IsPoseHeld)
        {
            orbit.IsPoseHeld = false;
            _hasWantedAngles = true;
            _wantedAngles = new Vector2(orbit.Yaw, orbit.Pitch);
            _lentAngles = new Vector2(_shown.Yaw, _shown.Pitch);
            orbit.Yaw = _shown.Yaw;
            orbit.Pitch = _shown.Pitch;
        }

        _shown = new OrbitPose(orbit.Target, orbit.Distance, orbit.Yaw, orbit.Pitch, _shown.FieldOfView);
        if (_isBlending)
        {
            //  What is left of the blend starts from here.
            _blendStart = _shown;
            _blendYawTurn = 0f;
            _blendDuration -= (float)_blendElapsed;
            _blendElapsed = 0d;
        }
        else
        {
            LandOn(orbit.Target, orbit.Distance);
        }
    }

    private void ComputeGoal(PerspectiveCameraComponent camera, OrbitCameraComponent orbit, float fieldOfView, out Vector3 target, out float distance)
    {
        FramingWindow window = FramingWindow.Create(
            fieldOfView,
            (float)camera.Viewport.Width / camera.Viewport.Height,
            camera.PictureOffset,
            camera.PictureScale,
            _framingSize,
            _screenPosition);
        TargetGroupFraming.Solve(
            CollectionsMarshal.AsSpan(_spheres),
            orbit.ComputeOrientation(),
            window,
            _minDistance,
            _maxDistance,
            out target,
            out distance);
    }

    private void LandOn(Vector3 target, float distance)
    {
        _target = target;
        _distance = distance;
    }

    private void StartBlend(in OrbitPose start, double elapsed, float duration, float fieldOfView)
    {
        _isBlending = true;
        _blendStart = start;
        _blendYawTurn = 0f;
        _blendElapsed = elapsed;
        _blendDuration = duration;
        if (!_ownsFieldOfView && start.FieldOfView != fieldOfView)
        {
            _ownsFieldOfView = true;
            _settledFieldOfView = fieldOfView;
        }
    }

    private void EndBlend(PerspectiveCameraComponent camera, OrbitCameraComponent orbit)
    {
        _isBlending = false;
        if (orbit != null)
        {
            orbit.IsPoseHeld = false;
        }

        if (_ownsFieldOfView)
        {
            _ownsFieldOfView = false;
            if (camera != null)
            {
                camera.FieldOfView = _settledFieldOfView;
            }
        }
    }

    /// <summary>
    /// The requested view as a pose around a point: the one ahead of the source at the depth of the group, or at the distance of
    /// the framing when the group is behind the source.
    /// </summary>
    private OrbitPose ConvertRequestedView(OrbitCameraComponent orbit, float fieldOfView)
    {
        Vector3 position = _requestedView.Translation;
        Vector3 direction = Vector3.Normalize(_requestedView.Forward);
        float depth = Vector3.Dot(_target - position, direction);
        if (!(depth > 0f))
        {
            depth = _distance;
        }

        orbit.ComputeAngles(direction, Vector3.Normalize(_requestedView.Up), out float yaw, out float pitch);
        return new OrbitPose(position + direction * depth, depth, yaw, pitch, _requestedFieldOfView ?? fieldOfView);
    }

    private void ShowPose(PerspectiveCameraComponent camera, OrbitCameraComponent orbit, float fieldOfView)
    {
        if (_isBlending && _blendElapsed >= _blendDuration)
        {
            EndBlend(camera, orbit);
        }

        _shown = new OrbitPose(_target, _distance, orbit.Yaw, orbit.Pitch, fieldOfView);
        if (_isBlending)
        {
            _blendYawTurn = TargetGroupMotion.FollowTurn(_blendYawTurn, _blendStart.Yaw, orbit.Yaw);
            _shown = TargetGroupMotion.Blend(_blendStart, _shown, _blendYawTurn, _blendElapsed, _blendDuration);
            orbit.IsPoseHeld = true;
            orbit.SetTargetAndDistance(_shown.Target, _shown.Distance, _shown.Yaw, _shown.Pitch);
            if (_ownsFieldOfView)
            {
                camera.FieldOfView = _shown.FieldOfView;
            }
        }
        else
        {
            orbit.SetTargetAndDistance(_shown.Target, _shown.Distance);
        }

        camera.SetKeptTarget(_shown.Target);
    }

    private bool TryGetSetup(out PerspectiveCameraComponent camera, out OrbitCameraComponent orbit)
    {
        camera = Owner.GetComponent<PerspectiveCameraComponent>();
        orbit = Owner.GetComponent<OrbitCameraComponent>();
        if (camera != null && orbit != null)
        {
            return true;
        }

        if (!_setupReported)
        {
            _setupReported = true;
            string missing = camera == null ? nameof(PerspectiveCameraComponent) : nameof(OrbitCameraComponent);
            Logs.WriteWarning($"TargetGroupCameraComponent '{Name}' of entity '{Owner.Name}': the entity has no {missing}. The camera does not frame its group.");
        }

        return false;
    }

    /// <summary>
    /// Drops the destroyed targets, looks up the names still missing and lists the spheres to frame. Returns true when the
    /// framed entities are not those of the last pose, whatever their order.
    /// </summary>
    private bool UpdateTargets()
    {
        World.World world = Owner.World;
        for (int index = _targets.Count - 1; index >= 0; index--)
        {
            CameraGroupTarget target = _targets[index];
            if (target.Entity == null)
            {
                continue;
            }

            if (!target.IsNamed)
            {
                if (target.Entity.ToBeRemoved)
                {
                    _targets.RemoveAt(index);
                }
            }
            else if (target.Entity.ToBeRemoved || !string.Equals(target.Entity.Name, target.EntityName, StringComparison.Ordinal))
            {
                target.Entity = null;
            }
        }

        for (int index = 0; index < _targets.Count; index++)
        {
            CameraGroupTarget target = _targets[index];
            if (target.Entity == null)
            {
                index -= Resolve(world, target);
            }
        }

        _spheres.Clear();
        bool isChanged = false;
        for (int index = 0; index < _targets.Count; index++)
        {
            CameraGroupTarget target = _targets[index];
            Entity entity = target.Entity;
            if (IsFramed(entity, world))
            {
                _spheres.Add(new FramedSphere(entity.RootComponent.WorldMatrixNoScale.Translation + _targetOffset, target.Radius));
                isChanged |= !_framed.Contains(entity);
            }
        }

        isChanged |= _framed.Count != _spheres.Count;
        if (isChanged)
        {
            _framed.Clear();
            for (int index = 0; index < _targets.Count; index++)
            {
                if (IsFramed(_targets[index].Entity, world))
                {
                    _framed.Add(_targets[index].Entity);
                }
            }
        }

        return isChanged;
    }

    private static bool IsFramed(Entity entity, World.World world)
        => entity is { IsActiveInWorld: true, RootComponent: not null } && ReferenceEquals(entity.World, world);

    /// <summary>
    /// Looks a named target up in the world. When code gave the same entity to the group, the named target takes its place with
    /// its radius. Returns how many targets before this one were removed.
    /// </summary>
    private int Resolve(World.World world, CameraGroupTarget target)
    {
        Entity entity = FindByName(world, target.EntityName);
        if (entity != null)
        {
            int removedBefore = 0;
            int given = IndexOf(entity);
            if (given >= 0)
            {
                target.Radius = _targets[given].Radius;
                removedBefore = given < _targets.IndexOf(target) ? 1 : 0;
                _targets.RemoveAt(given);
            }

            target.Entity = entity;
            target.IsReported = true;
            return removedBefore;
        }

        if (!target.IsReported)
        {
            target.IsReported = true;
            Logs.WriteWarning($"TargetGroupCameraComponent '{Name}' of entity '{Owner.Name}': no entity named '{target.EntityName}' in world '{world.Name}'. The camera frames the other targets.");
        }

        return 0;
    }

    private static Entity FindByName(World.World world, string name)
    {
        IList<Entity> entities = world.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            Entity entity = entities[index];
            if (!entity.ToBeRemoved && string.Equals(entity.Name, name, StringComparison.Ordinal))
            {
                return entity;
            }
        }

        return null;
    }

    /// <summary>
    /// The target of <paramref name="entity"/>, or the named one that will find it at the next pose: the game can change the
    /// group before the camera has looked its names up. -1 when there is none.
    /// </summary>
    private int FindTarget(Entity entity)
    {
        int found = IndexOf(entity);
        if (found >= 0 || Owner?.World is not { } world)
        {
            return found;
        }

        for (int index = 0; index < _targets.Count; index++)
        {
            CameraGroupTarget target = _targets[index];
            if (target.IsNamed && target.Entity is null or { ToBeRemoved: true }
                && string.Equals(target.EntityName, entity.Name, StringComparison.Ordinal)
                && ReferenceEquals(FindByName(world, target.EntityName), entity))
            {
                return index;
            }
        }

        return -1;
    }

    private int IndexOf(Entity entity)
    {
        for (int index = 0; index < _targets.Count; index++)
        {
            if (ReferenceEquals(_targets[index].Entity, entity))
            {
                return index;
            }
        }

        return -1;
    }

    // ---- data

    private const string FramingSizeRule = "must have both values above 0 and at most 1";
    private const string ScreenPositionRule = "must have both values between -0.5 and 0.5";
    private const string DurationRule = "must be a number of seconds, zero or more";
    private const string RadiusRule = "must be zero or more";
    private const string DistanceRangeRule = "'min_distance' must be above 0 and 'max_distance' must not be below 'min_distance'";

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    private static bool IsFramingSize(Vector2 value) => value.X > 0f && value.X <= 1f && value.Y > 0f && value.Y <= 1f;

    private static bool IsScreenPosition(Vector2 value) => MathF.Abs(value.X) <= 0.5f && MathF.Abs(value.Y) <= 0.5f;

    private static bool IsDuration(float value) => value >= 0f && float.IsFinite(value);

    private static bool IsRadius(float value) => value >= 0f && float.IsFinite(value);

    /// <summary>True when the camera accepts these limits: the minimum above 0, the maximum finite and not below it.</summary>
    public static bool IsDistanceRange(float minDistance, float maxDistance)
        => minDistance > 0f && maxDistance >= minDistance && float.IsFinite(maxDistance);

    /// <summary>What is wrong with the target at <paramref name="index"/>, or null.</summary>
    private static string GetTargetError(IReadOnlyList<CameraGroupTargetData> targets, int index)
    {
        CameraGroupTargetData target = targets[index];
        if (string.IsNullOrWhiteSpace(target.EntityName))
        {
            return "'entity' must be the name of an entity";
        }

        if (!IsRadius(target.Radius))
        {
            return $"'radius' {RadiusRule}";
        }

        for (int other = 0; other < index; other++)
        {
            if (string.Equals(targets[other].EntityName, target.EntityName, StringComparison.Ordinal))
            {
                return $"'entity' gives '{target.EntityName}' twice";
            }
        }

        return null;
    }

    private static T Check<T>(T value, bool isValid, string rule, [System.Runtime.CompilerServices.CallerMemberName] string name = null)
        => isValid ? value : throw new ArgumentOutOfRangeException(name, value, $"The value {rule}.");

    public override void Load(JObject element)
    {
        base.Load(element);

        _targetOffset = ReadVector3(element, "target_offset", _targetOffset);
        _framingSize = ReadVector2(element, "framing_size", _framingSize, IsFramingSize, FramingSizeRule);
        _screenPosition = ReadVector2(element, "screen_position", _screenPosition, IsScreenPosition, ScreenPositionRule);
        float minDistance = ReadNumber(element, "min_distance", _minDistance);
        float maxDistance = ReadNumber(element, "max_distance", _maxDistance);
        if (!IsDistanceRange(minDistance, maxDistance))
        {
            throw Invalid($"the distance range {minDistance}..{maxDistance} is not valid: {DistanceRangeRule}");
        }

        _minDistance = minDistance;
        _maxDistance = maxDistance;
        _targetHalfLifeSeconds = ReadDuration(element, "target_half_life_seconds", _targetHalfLifeSeconds);
        _distanceHalfLifeSeconds = ReadDuration(element, "distance_half_life_seconds", _distanceHalfLifeSeconds);
        _memberBlendSeconds = ReadDuration(element, "member_blend_seconds", _memberBlendSeconds);
        LoadTargets(element);
    }

    private void LoadTargets(JObject element)
    {
        if (!element.TryGetValue("targets", out JToken token))
        {
            return;
        }

        if (token is not JArray nodes)
        {
            throw Invalid("'targets' must be an array");
        }

        var targets = new List<CameraGroupTargetData>(nodes.Count);
        for (int index = 0; index < nodes.Count; index++)
        {
            if (nodes[index] is not JObject node)
            {
                throw Invalid($"'targets[{index}]' must be an object");
            }

            string entityName = node["entity"] is { Type: JTokenType.String } name ? name.Value<string>() : null;
            targets.Add(new CameraGroupTargetData(entityName, ReadNumber(node, "radius", DefaultRadius)));
            string error = GetTargetError(targets, index);
            if (error != null)
            {
                throw Invalid($"'targets[{index}]': {error}");
            }
        }

        SetNamedTargets(targets);
    }

    private InvalidDataException Invalid(string message) => new($"TargetGroupCameraComponent '{Name}': {message}.");

    private float ReadNumber(JObject node, string key, float defaultValue)
    {
        if (!node.TryGetValue(key, out JToken token))
        {
            return defaultValue;
        }

        float value = token.Type is JTokenType.Float or JTokenType.Integer ? token.Value<float>() : float.NaN;
        return float.IsFinite(value) ? value : throw Invalid($"'{key}' must be a finite number");
    }

    private float ReadDuration(JObject node, string key, float defaultValue)
    {
        float value = ReadNumber(node, key, defaultValue);
        return IsDuration(value) ? value : throw Invalid($"'{key}' {DurationRule}");
    }

    private JObject ReadObject(JObject element, string key)
    {
        if (!element.TryGetValue(key, out JToken token))
        {
            return null;
        }

        return token as JObject ?? throw Invalid($"'{key}' must be an object");
    }

    private Vector2 ReadVector2(JObject element, string key, Vector2 defaultValue, Func<Vector2, bool> isValid, string rule)
    {
        JObject node = ReadObject(element, key);
        if (node == null)
        {
            return defaultValue;
        }

        var value = new Vector2(ReadNumber(node, "x", defaultValue.X), ReadNumber(node, "y", defaultValue.Y));
        return isValid(value) ? value : throw Invalid($"'{key}' {rule}");
    }

    private Vector3 ReadVector3(JObject element, string key, Vector3 defaultValue)
    {
        JObject node = ReadObject(element, key);
        return node == null
            ? defaultValue
            : new Vector3(ReadNumber(node, "x", defaultValue.X), ReadNumber(node, "y", defaultValue.Y), ReadNumber(node, "z", defaultValue.Z));
    }
}
