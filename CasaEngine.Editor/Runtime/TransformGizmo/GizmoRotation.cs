#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>
/// A turn around one ring (ADR-0596). Seen from 20 degrees or more of its edge, the angle is that of the pointer around the centre,
/// on the plane of the ring; closer to the edge, it is the distance of the pointer along the ring on the screen, divided by its
/// radius. The choice is made at the press. Positive follows the right hand around <see cref="Axis"/>.
/// </summary>
public sealed class GizmoRotation : GizmoGesture
{
    /// <summary>Below this angle between the view and the ring, its plane is not used: sine of 20 degrees.</summary>
    private const float MinRingViewSine = 0.34202015f;

    /// <summary>Around the centre of the gizmo, in pixels, the angle of the pointer is unstable and is not read.</summary>
    private const float CentreRadius = 10f;

    /// <summary>A front half that shows less than this, in pixels, is not told apart from the back half.</summary>
    private const float MinHalfWidth = 4f;

    private readonly bool _aroundEachOrigin;
    private readonly bool _isAlongRing;
    private readonly Vector2 _press;

    // Along the ring.
    private readonly Vector2 _alongDirection;
    private readonly float _radius;

    // Around the centre.
    private Vector3 _pressArm;
    private bool _hasPressArm;
    private float _lastAngle;
    private int _turns;

    private readonly GizmoSnap _snap;
    private float _raw;
    private GizmoPrecision _precision;

    /// <param name="radius">The radius of the ring in the world.</param>
    /// <param name="aroundEachOrigin">Each object turns around its own place instead of around the pivot.</param>
    public GizmoRotation(
        GizmoHandle handle,
        in GizmoCamera camera,
        Vector2 pointer,
        Vector3 pivot,
        Quaternion axes,
        ReadOnlySpan<GizmoPose> start,
        float radius,
        bool aroundEachOrigin,
        GizmoSnap snap = default)
        : base(handle, pivot, axes, start)
    {
        _snap = snap;
        _aroundEachOrigin = aroundEachOrigin;
        _press = pointer;
        Vector3 sight = camera.SightTo(pivot);
        Axis = handle switch
        {
            GizmoHandle.X => Vector3.Normalize(Axes.Right),
            GizmoHandle.Y => Vector3.Normalize(Axes.Up),
            GizmoHandle.Z => Vector3.Normalize(Axes.Backward),
            GizmoHandle.ViewRing => -sight,
            _ => throw new ArgumentException($"The handle {handle} does not turn.", nameof(handle)),
        };

        _isAlongRing = MathF.Abs(Vector3.Dot(Axis, sight)) < MinRingViewSine;
        if (!_isAlongRing)
        {
            _hasPressArm = TryGetArm(camera, pointer, out _pressArm);
            return;
        }

        // The point of the ring nearest to the camera, and the way a positive turn takes it.
        Vector3 front = Vector3.Normalize(Axis * Vector3.Dot(sight, Axis) - sight);
        Vector3 tangent = Vector3.Cross(Axis, front);
        camera.TryProject(pivot, out Vector2 centre);
        camera.TryProject(pivot + front * radius, out Vector2 frontPoint);
        camera.TryProject(pivot + front * radius + tangent * (radius * 0.01f), out Vector2 ahead);
        camera.TryProject(pivot + tangent * radius, out Vector2 side);
        _alongDirection = Vector2.Normalize(ahead - frontPoint);
        _radius = Vector2.Distance(centre, side);

        // A press on the back half of a ring that shows its two halves: that half goes the other way.
        Vector2 halfWidth = frontPoint - centre;
        halfWidth -= _alongDirection * Vector2.Dot(halfWidth, _alongDirection);
        if (halfWidth.Length() >= MinHalfWidth && Vector2.Dot(pointer - centre, Vector2.Normalize(halfWidth)) < -MinHalfWidth * 0.5f)
        {
            _alongDirection = -_alongDirection;
        }
    }

    internal GizmoSnap Snap => _snap;

    /// <summary>The value the steps are counted from: zero, or the value reached when Shift last changed.</summary>
    internal Vector3 StepBase => _precision.Base;

    /// <summary>The pointer of the press, in pixels of the viewport.</summary>
    internal Vector2 PressPixel => _press;

    /// <summary>The axis of the turn, in the world.</summary>
    public Vector3 Axis { get; }

    /// <summary>The angle of the turn from the press, in radians, the whole turns counted.</summary>
    public float Angle { get; private set; }

    public override void Update(in GizmoCamera camera, Vector2 pointer, bool precise)
    {
        if (_isAlongRing)
        {
            _raw = Vector2.Dot(pointer - _press, _alongDirection) / _radius;
        }
        else
        {
            ReadAroundCentre(camera, pointer);
        }

        float move = _precision.Move(new Vector3(_raw, 0f, 0f), precise).X;
        Angle = _precision.Base.X + _snap.Angle(move, precise);
        _precision.Reached = new Vector3(Angle, 0f, 0f);
        Apply(Angle);
    }

    private void ReadAroundCentre(in GizmoCamera camera, Vector2 pointer)
    {
        if (!TryGetArm(camera, pointer, out Vector3 arm))
        {
            return;
        }

        if (!_hasPressArm)
        {
            _pressArm = arm;
            _hasPressArm = true;
        }

        float angle = MathF.Atan2(Vector3.Dot(Vector3.Cross(_pressArm, arm), Axis), Vector3.Dot(_pressArm, arm));

        // The shortest way from the last angle: past half a turn, one more turn or one less.
        if (angle - _lastAngle > MathF.PI)
        {
            _turns--;
        }
        else if (angle - _lastAngle < -MathF.PI)
        {
            _turns++;
        }

        _lastAngle = angle;
        _raw = angle + _turns * MathHelper.TwoPi;
    }

    /// <summary>From the centre of the ring to the point of its plane under the pointer.</summary>
    private bool TryGetArm(in GizmoCamera camera, Vector2 pointer, out Vector3 arm)
    {
        arm = Vector3.Zero;
        if (camera.TryProject(Pivot, out Vector2 centre) && Vector2.DistanceSquared(centre, pointer) < CentreRadius * CentreRadius)
        {
            return false;
        }

        Ray line = camera.PixelLine(pointer);
        float across = Vector3.Dot(line.Direction, Axis);
        if (MathF.Abs(across) < 1e-6f)
        {
            return false;
        }

        float distance = Vector3.Dot(Pivot - line.Position, Axis) / across;
        if (distance <= 0f && !camera.IsOrthographic)
        {
            return false;
        }

        arm = line.Position + line.Direction * distance - Pivot;
        return true;
    }

    private void Apply(float angle)
    {
        if (angle == 0f)
        {
            // Exactly the start, not the start after a round trip through the pivot.
            Start.CopyTo(Result);
            return;
        }

        Quaternion turn = Quaternion.CreateFromAxisAngle(Axis, angle);
        for (int index = 0; index < Result.Length; index++)
        {
            GizmoPose start = Start[index];
            Result[index] = start with
            {
                Position = _aroundEachOrigin ? start.Position : Pivot + Vector3.Transform(start.Position - Pivot, turn),
                Orientation = Quaternion.Normalize(turn * start.Orientation),
            };
        }
    }
}
