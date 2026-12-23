using System.ComponentModel;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.Cameras;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Makes the camera of its entity orbit a target (ADR-0148): from a target, a distance, a yaw and a pitch it writes the
/// local transform of the camera component, at <c>Target - Direction * Distance</c>, looking at the target, without roll.
/// A negative distance is accepted: the camera then stands beyond the target along <see cref="Direction"/> and still
/// looks at the target.
/// <para/>
/// The angles are taken around <see cref="UpAxis"/>: with <see cref="ViewportUpAxis.Z"/> the horizon is the XY plane. The
/// up axis is not serialized, the editor viewport sets it from the space policy of its world (ADR-0273).
/// <para/>
/// It writes at each change of one of its values, when its entity is initialised and when it joins a world, never per
/// frame. It owns the pose: a pose written directly on the camera is overwritten at its next write.
/// </summary>
[DisplayName("Orbit Camera")]
public class OrbitCameraComponent : EntityComponent
{
    private Vector3 _target;
    private float _distance = 5.0f;
    private float _yaw = MathHelper.Pi;
    private static readonly Quaternion QuarterTurnToZUp = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2);

    private float _pitch;
    private ViewportUpAxis _upAxis;

    /// <summary>The world axis the yaw and the pitch are taken around; <see cref="ViewportUpAxis.Y"/> by default. Not serialized.</summary>
    public ViewportUpAxis UpAxis
    {
        get => _upAxis;
        set
        {
            _upAxis = value;
            ApplyToCamera();
        }
    }

    /// <summary>
    /// True while a behaviour blends the pose of the camera: a write of the orbit is kept but does not pose the camera, which
    /// that behaviour does at its next pose. Not copied nor saved.
    /// </summary>
    internal bool IsPoseHeld { get; set; }

    /// <summary>The point the camera looks at and turns around.</summary>
    public Vector3 Target
    {
        get => _target;
        set
        {
            _target = value;
            ApplyToCamera();
        }
    }

    /// <summary>Distance from the camera to the target.</summary>
    public float Distance
    {
        get => _distance;
        set
        {
            _distance = value;
            ApplyToCamera();
        }
    }

    /// <summary>Angle around the vertical axis, in radians.</summary>
    public float Yaw
    {
        get => _yaw;
        set
        {
            _yaw = value;
            ApplyToCamera();
        }
    }

    /// <summary>Angle above or below the horizon, in radians: negative when the camera looks down at the target.</summary>
    public float Pitch
    {
        get => _pitch;
        set
        {
            _pitch = value;
            ApplyToCamera();
        }
    }

    /// <summary>
    /// Unit vector from the camera to the target: (sin Yaw cos Pitch, sin Pitch, -cos Yaw cos Pitch) for Y up,
    /// (sin Yaw cos Pitch, cos Yaw cos Pitch, sin Pitch) for Z up.
    /// </summary>
    public Vector3 Direction => Vector3.Transform(Vector3.Forward, ComputeOrientation());

    /// <summary>Unit vector to the right of the camera.</summary>
    public Vector3 Right => Vector3.Transform(Vector3.Right, ComputeOrientation());

    public OrbitCameraComponent()
    {
    }

    public OrbitCameraComponent(OrbitCameraComponent other) : base(other)
    {
        _target = other._target;
        _distance = other._distance;
        _yaw = other._yaw;
        _pitch = other._pitch;
        _upAxis = other._upAxis;
    }

    public override OrbitCameraComponent Clone()
    {
        return new OrbitCameraComponent(this);
    }

    protected override void InitializePrivate()
    {
        base.InitializePrivate();
        ApplyToCamera();
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        ApplyToCamera();
    }

    /// <summary>
    /// Places the camera at <paramref name="position"/> looking at <paramref name="target"/>: the distance, the yaw and
    /// the pitch are deduced from the two points. A position equal to the target only moves the target.
    /// </summary>
    public void SetCamera(Vector3 position, Vector3 target)
    {
        Vector3 fromTarget = position - target;
        _target = target;
        _distance = fromTarget.Length();

        if (_distance > float.Epsilon)
        {
            Vector3 zAxis = ToYUp(fromTarget / _distance);

            //  Direction(Yaw, Pitch) must equal -zAxis (camera towards target). Atan2 keeps the whole turn.
            _yaw = MathF.Atan2(-zAxis.X, zAxis.Z);
            _pitch = -MathF.Asin(MathHelper.Clamp(zAxis.Y, -1f, 1f));
        }

        ApplyToCamera();
    }

    //  The inverse of the quarter turn about X that takes the Y up basis to the Z up one: (x, y, z) to (x, z, -y).
    private Vector3 ToYUp(Vector3 value) => _upAxis == ViewportUpAxis.Z ? new Vector3(value.X, value.Z, -value.Y) : value;

    /// <summary>
    /// The yaw and the pitch of a view that looks along <paramref name="direction"/>, both vectors of unit length. A view
    /// straight up or down has no heading of its own: <paramref name="up"/> gives it.
    /// </summary>
    internal void ComputeAngles(Vector3 direction, Vector3 up, out float yaw, out float pitch)
    {
        direction = ToYUp(direction);
        up = ToYUp(up);
        pitch = MathF.Asin(MathHelper.Clamp(direction.Y, -1f, 1f));
        Vector3 heading = direction;
        if (direction.X * direction.X + direction.Z * direction.Z < 1e-6f)
        {
            heading = direction.Y > 0f ? -up : up;
        }

        yaw = MathF.Atan2(heading.X, -heading.Z);
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        _target = element["target"].GetVector3();
        _distance = element["distance"].GetSingle();
        _yaw = element["yaw"].GetSingle();
        _pitch = element["pitch"].GetSingle();
    }

    /// <summary>
    /// Writes the target and the distance together, so that the camera is posed once. For a behaviour that drives the orbit.
    /// </summary>
    internal void SetTargetAndDistance(Vector3 target, float distance)
    {
        _target = target;
        _distance = distance;
        ApplyToCamera();
    }

    /// <summary>
    /// As <see cref="SetTargetAndDistance"/>, but the camera is posed with the given angles. <see cref="Yaw"/> and
    /// <see cref="Pitch"/> do not change: they stay the angles the next write returns to.
    /// </summary>
    internal void SetTargetAndDistance(Vector3 target, float distance, float shownYaw, float shownPitch)
    {
        _target = target;
        _distance = distance;
        ApplyToCamera(ComputeOrientation(shownYaw, shownPitch));
    }

    /// <summary>Moves the target with its world (a change of origin). The transform of the camera is moved by the world.</summary>
    internal void ShiftTarget(Vector3 offset) => _target += offset;

    internal Quaternion ComputeOrientation() => ComputeOrientation(_yaw, _pitch);

    private Quaternion ComputeOrientation(float yaw, float pitch)
    {
        Quaternion orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, -yaw) * Quaternion.CreateFromAxisAngle(Vector3.Right, pitch);

        //  The Z up basis is the Y up one turned a quarter of a turn about X: (x, y, z) to (x, -z, y).
        return _upAxis == ViewportUpAxis.Z
            ? QuarterTurnToZUp * orientation
            : orientation;
    }

    //  The camera is looked up at each write: a clone must pose the camera of its own entity. A camera added to an
    //  initialised entity after the orbit is posed at the next write.
    private void ApplyToCamera()
    {
        if (!IsPoseHeld)
        {
            ApplyToCamera(ComputeOrientation());
        }
    }

    private void ApplyToCamera(Quaternion orientation)
    {
        CameraComponent camera = Owner?.GetComponent<CameraComponent>();
        if (camera == null)
        {
            return;
        }

        Vector3 direction = Vector3.Transform(Vector3.Forward, orientation);

        //  The camera always looks at the target. With a negative distance it stands on the other side of the target,
        //  along Direction, and so looks back along -Direction: the orientation turned half a turn about its own up axis.
        camera.LocalOrientation = _distance < 0f
            ? orientation * Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.Pi)
            : orientation;
        camera.LocalPosition = _target - direction * _distance;
    }
}
