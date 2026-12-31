#nullable enable
using System;
using GizmoTools;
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
    private GizmoPrecision _precision;

    public GizmoTranslation(
        GizmoHandle handle,
        in GizmoCamera camera,
        Vector2 pointer,
        Vector3 pivot,
        Quaternion axes,
        ReadOnlySpan<GizmoPose> start)
        : base(handle, pivot, axes, start)
    {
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

        Delta = _plane.ToWorld(_precision.Apply(_raw, precise));
        for (int index = 0; index < Result.Length; index++)
        {
            GizmoPose start = Start[index];
            Result[index] = start with { Position = start.Position + Delta };
        }
    }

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
