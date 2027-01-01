using System;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>
/// The plane a drag is measured on, fixed from the press to the release (ADR-0433). Seen at an ordinary angle it is the plane of
/// the handle. When the camera sees that plane from its edge, or an axis from its end, a pixel covers an unbounded distance on it:
/// the drag is then measured on a plane tilted towards the camera, and carried over to the axis or the plane of the handle.
/// </summary>
internal readonly struct GizmoDragPlane
{
    /// <summary>The smallest angle between the view and the plane: 10 degrees. A small move at the centre of the gizmo is then multiplied by 1 / sin(10 degrees), 5.8, at most.</summary>
    private const float MinViewSine = 0.17364818f;

    /// <summary>
    /// The smallest angle between the view and the usual plane of an axis, 20 degrees. Closer to the edge, the other direction of the
    /// plane is nearly over the axis on the screen: a hand slightly beside the axis would send the object the other way.
    /// </summary>
    private const float MinAxisViewSine = 0.34202015f;

    /// <summary>The smallest angle between the line of a pixel and the plane, 5 degrees: near the horizon and past it, the point stops there.</summary>
    private const float MinPointerSine = 0.08715574f;
    private const float MinPointerCosine = 0.9961947f;

    private readonly Vector3 _origin;
    private readonly Vector3 _sight;

    // The axes of the gizmo at the press.
    private readonly Vector3 _right;
    private readonly Vector3 _up;
    private readonly Vector3 _backward;

    // The normal goes away from the camera. _measuredDepth is in the measured plane, _depth is the direction of the handle it stands for.
    private readonly Vector3 _normal;
    private readonly bool _isTilted;
    private readonly Vector3 _side;
    private readonly Vector3 _measuredDepth;
    private readonly Vector3 _depth;

    /// <param name="axis">The dragged axis or plane.</param>
    /// <param name="axes">The rotation of the axes of the gizmo.</param>
    /// <param name="origin">The position of the gizmo.</param>
    /// <param name="sight">The direction from the camera to the gizmo, normalized.</param>
    public GizmoDragPlane(GizmoAxis axis, in Matrix axes, Vector3 origin, Vector3 sight)
    {
        _origin = origin;
        _sight = sight;
        _right = axes.Right;
        _up = axes.Up;
        _backward = axes.Backward;
        _isTilted = false;
        _side = _measuredDepth = _depth = Vector3.Zero;

        Vector3 normal = axis switch
        {
            GizmoAxis.X or GizmoAxis.XY => _backward,
            GizmoAxis.ZX => _up,
            _ => _right,
        };
        float facing = Vector3.Dot(normal, sight);
        if (MathF.Abs(facing) < MinAxisViewSine && axis is GizmoAxis.X or GizmoAxis.Y or GizmoAxis.Z)
        {
            // An axis belongs to many planes: the one that faces the camera the most.
            Vector3 direction = axis == GizmoAxis.X ? _right : axis == GizmoAxis.Y ? _up : _backward;
            Vector3 across = sight - direction * Vector3.Dot(sight, direction);
            float length = across.Length();
            if (length > 1e-4f)
            {
                normal = across / length;
                facing = length;
            }
        }

        if (facing < 0f)
        {
            normal = -normal;
            facing = -facing;
        }

        if (facing < MinViewSine)
        {
            _isTilted = true;
            _depth = Vector3.Normalize(sight - normal * facing);
            _side = Vector3.Cross(normal, _depth);
            (float sin, float cos) = MathF.SinCos(MathF.Asin(MinViewSine) - MathF.Asin(facing));
            _measuredDepth = _depth * cos - normal * sin;
            normal = normal * cos + _depth * sin;
        }

        _normal = normal;
    }

    /// <summary>
    /// The point under a pixel, from the position of the gizmo at the press, in the axes of the gizmo. False when the line of the
    /// pixel shows no point of the plane: the camera has turned away, or has gone through the plane, since the press.
    /// </summary>
    /// <param name="pixelLine">The line of the pixel: from the eye in perspective, from any of its points in orthographic.</param>
    /// <param name="isOrthographic">True when the line has no eye, so that the points behind its start count.</param>
    public bool TryGetOffset(in Ray pixelLine, bool isOrthographic, out Vector3 offset)
    {
        offset = Vector3.Zero;
        Vector3 toOrigin = _origin - pixelLine.Position;
        float height = Vector3.Dot(toOrigin, _normal);
        if (Vector3.Dot(pixelLine.Direction, _sight) <= 0f || (!isOrthographic && height <= 0f))
        {
            return false;
        }

        Vector3 direction = pixelLine.Direction;
        float sine = Vector3.Dot(direction, _normal);
        if (sine < MinPointerSine)
        {
            direction = Vector3.Normalize(direction - _normal * sine) * MinPointerCosine + _normal * MinPointerSine;
            sine = MinPointerSine;
        }

        Vector3 point = direction * (height / sine) - toOrigin;
        if (_isTilted)
        {
            point = _depth * Vector3.Dot(point, _measuredDepth) + _side * Vector3.Dot(point, _side);
        }

        offset = new Vector3(Vector3.Dot(point, _right), Vector3.Dot(point, _up), Vector3.Dot(point, _backward));
        return float.IsFinite(offset.X + offset.Y + offset.Z);
    }

    /// <summary>A move along the axes of the gizmo, in the world.</summary>
    public Vector3 ToWorld(Vector3 offset) => _right * offset.X + _up * offset.Y + _backward * offset.Z;
}
