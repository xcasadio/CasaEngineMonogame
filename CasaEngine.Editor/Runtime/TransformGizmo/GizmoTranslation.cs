#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>
/// A move along an axis, in a plane, or facing the camera from the centre handle. The plane the pointer is read on is chosen at
/// the press (ADR-0433).
/// </summary>
public sealed class GizmoTranslation : GizmoGesture
{
    private readonly GizmoDragPlane _plane;
    private Vector3 _pressOffset;
    private bool _hasPressOffset;
    private Vector3 _raw;
    private readonly GizmoSnap _snap;
    private readonly TransformSpace _space;
    private GizmoPrecision _precision;

    /// <param name="space">The space of the gizmo: in <see cref="TransformSpace.Local"/> the grid of the world has no effect.</param>
    public GizmoTranslation(
        GizmoHandle handle,
        in GizmoCamera camera,
        Vector2 pointer,
        Vector3 pivot,
        Quaternion axes,
        TransformSpace space,
        ReadOnlySpan<GizmoPose> start,
        GizmoSnap snap = default)
        : base(handle, pivot, axes, start)
    {
        _snap = snap;
        _space = space;
        // The plane that faces the camera is the XY plane of the camera.
        Matrix planeAxes = handle == GizmoHandle.Center ? camera.World : Axes;
        GizmoAxis axis = handle switch
        {
            GizmoHandle.X => GizmoAxis.X,
            GizmoHandle.Y => GizmoAxis.Y,
            GizmoHandle.Z => GizmoAxis.Z,
            GizmoHandle.XY or GizmoHandle.Center => GizmoAxis.XY,
            GizmoHandle.YZ => GizmoAxis.YZ,
            GizmoHandle.ZX => GizmoAxis.ZX,
            _ => throw new ArgumentException($"The handle {handle} does not move.", nameof(handle)),
        };
        _plane = new GizmoDragPlane(axis, planeAxes, pivot, camera.SightTo(pivot));
        _hasPressOffset = _plane.TryGetOffset(camera.PixelLine(pointer), camera.IsOrthographic, out _pressOffset);
    }

    internal GizmoSnap Snap => _snap;

    /// <summary>The value the steps are counted from: zero, or the value reached when Shift last changed.</summary>
    internal Vector3 StepBase => _precision.Base;

    internal TransformSpace Space => _space;

    /// <summary>The move of the gizmo, in the world.</summary>
    public Vector3 Delta { get; private set; }

    public override void Update(in GizmoCamera camera, Vector2 pointer, bool precise)
    {
        // A pixel that shows no point of the plane leaves the object where it is.
        if (_plane.TryGetOffset(camera.PixelLine(pointer), camera.IsOrthographic, out Vector3 offset))
        {
            if (!_hasPressOffset)
            {
                _pressOffset = offset;
                _hasPressOffset = true;
            }

            _raw = KeepHandleAxes(offset - _pressOffset);
        }

        Vector3 right = Axes.Right;
        Vector3 up = Axes.Up;
        Vector3 backward = Axes.Backward;

        // In the axes of the gizmo: the plane of the centre handle is that of the camera.
        Vector3 raw = _plane.ToWorld(_raw);
        Vector3 move = _precision.Move(new Vector3(Vector3.Dot(raw, right), Vector3.Dot(raw, up), Vector3.Dot(raw, backward)), precise);
        Vector3 reached = Reach(move, precise);
        _precision.Reached = reached;
        Delta = right * reached.X + up * reached.Y + backward * reached.Z;
        for (int index = 0; index < Result.Length; index++)
        {
            GizmoPose start = Start[index];
            Result[index] = start with { Position = start.Position + Delta };
        }
    }

    private Vector3 Reach(Vector3 move, bool precise)
    {
        Vector3 from = _precision.Base;
        if (!_snap.Enabled)
        {
            return from + move;
        }

        // The grid is that of the world: it has no meaning along the axes of an object.
        if (_snap.Grid && _space == TransformSpace.World)
        {
            return new Vector3(
                OnGrid(Pivot.X, from.X, move.X, precise),
                OnGrid(Pivot.Y, from.Y, move.Y, precise),
                OnGrid(Pivot.Z, from.Z, move.Z, precise));
        }

        return from + new Vector3(
            _snap.Distance(move.X, precise),
            _snap.Distance(move.Y, precise),
            _snap.Distance(move.Z, precise));
    }

    // An axis goes to the grid once the hand has moved it half a step, from the press or from the last change of Shift. Until
    // then it keeps its value: so the centre handle does not move an axis the hand did not, and the nearest line is never
    // behind the hand.
    private float OnGrid(float pivot, float from, float move, bool precise)
        => move == 0f || MathF.Abs(move) < _snap.GridReach(precise)
            ? from
            : _snap.GridLine(pivot + from + move, precise) - pivot;

    private Vector3 KeepHandleAxes(Vector3 step) => Handle switch
    {
        GizmoHandle.X => new Vector3(step.X, 0f, 0f),
        GizmoHandle.Y => new Vector3(0f, step.Y, 0f),
        GizmoHandle.Z => new Vector3(0f, 0f, step.Z),
        GizmoHandle.XY or GizmoHandle.Center => new Vector3(step.X, step.Y, 0f),
        GizmoHandle.YZ => new Vector3(0f, step.Y, step.Z),
        _ => new Vector3(step.X, 0f, step.Z),
    };
}
