#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>
/// A scale as a factor of the size at the press, on the axes of the first object (ADR-0596). On an axis or a plane, the factor is
/// 1 plus the distance of the pointer along it over the length of the axis; on the centre handle, the distance up and to the right
/// over the size of the gizmo on the screen. The factor stays above <see cref="MinFactor"/>, so a mirrored object stays mirrored.
/// </summary>
public sealed class GizmoScaling : GizmoGesture
{
    public const float MinFactor = 0.01f;

    private readonly bool _aroundEachOrigin;
    private readonly bool _isUniform;
    private readonly bool _isPlanar;
    private readonly float _axisLength;
    private readonly float _axisPixels;
    private readonly Vector2 _press;
    private readonly GizmoDragPlane _plane;
    private Vector3 _pressOffset;
    private bool _hasPressOffset;
    private readonly GizmoSnap _snap;
    private Vector3 _raw;
    private GizmoPrecision _precision;

    /// <param name="axisLength">The length of an axis in the world, at the press.</param>
    /// <param name="axisPixels">The length of an axis on the screen, in pixels.</param>
    /// <param name="aroundEachOrigin">Each object keeps its place instead of moving away from the pivot.</param>
    /// <param name="uniform">The uniform mode: every handle gives the same factor to all the axes.</param>
    /// <param name="planar">The 2D view: the same factor goes to X and Y only.</param>
    public GizmoScaling(
        GizmoHandle handle,
        in GizmoCamera camera,
        Vector2 pointer,
        Vector3 pivot,
        Quaternion axes,
        ReadOnlySpan<GizmoPose> start,
        float axisLength,
        float axisPixels,
        bool aroundEachOrigin,
        bool uniform,
        bool planar,
        GizmoSnap snap = default)
        : base(handle, pivot, axes, start)
    {
        _snap = snap;
        _axisLength = axisLength;
        _axisPixels = axisPixels;
        _aroundEachOrigin = aroundEachOrigin;
        _isUniform = uniform || handle == GizmoHandle.Center;
        _isPlanar = planar;
        _press = pointer;
        Factors = Vector3.One;
        if (handle == GizmoHandle.Center)
        {
            return;
        }

        GizmoAxis axis = handle switch
        {
            GizmoHandle.X => GizmoAxis.X,
            GizmoHandle.Y => GizmoAxis.Y,
            GizmoHandle.Z => GizmoAxis.Z,
            GizmoHandle.XY => GizmoAxis.XY,
            GizmoHandle.YZ => GizmoAxis.YZ,
            GizmoHandle.ZX => GizmoAxis.ZX,
            _ => throw new ArgumentException($"The handle {handle} does not scale.", nameof(handle)),
        };
        _plane = new GizmoDragPlane(axis, Axes, pivot, camera.SightTo(pivot));
        _hasPressOffset = _plane.TryGetOffset(camera.PixelLine(pointer), camera.IsOrthographic, out _pressOffset);
    }

    internal GizmoSnap Snap => _snap;

    /// <summary>The value the steps are counted from: zero, or the value reached when Shift last changed.</summary>
    internal Vector3 StepBase => _precision.Base;

    internal bool IsUniform => _isUniform;

    /// <summary>The factor of each axis of the objects.</summary>
    public Vector3 Factors { get; private set; }

    public override void Update(in GizmoCamera camera, Vector2 pointer, bool precise)
    {
        ReadPointer(camera, pointer);
        Vector3 move = _precision.Move(_raw, precise);
        Vector3 from = _precision.Base;
        var change = new Vector3(
            Change(from.X, move.X, precise),
            Change(from.Y, move.Y, precise),
            Change(from.Z, move.Z, precise));
        _precision.Reached = change;
        Factors = Vector3.Max(Vector3.One + change, new Vector3(MinFactor));
        Apply(Factors);
    }

    // The factor minus one. It stops at the smallest factor before the steps. The nearest step can still be past it, at zero or
    // below: the step above is then taken, so that rounding never closes the object.
    private float Change(float from, float move, bool precise)
    {
        const float Smallest = MinFactor - 1f;
        float change = from + _snap.ScaleChange(MathF.Max(move, Smallest - from), precise);
        return change < Smallest - 1e-5f ? change + _snap.ScaleStepTaken(precise) : change;
    }

    private void ReadPointer(in GizmoCamera camera, Vector2 pointer)
    {
        if (Handle == GizmoHandle.Center)
        {
            Vector2 move = pointer - _press;
            float distance = (move.X - move.Y) / MathF.Sqrt(2f) / _axisPixels;
            _raw = Spread(distance);
            return;
        }

        if (!_plane.TryGetOffset(camera.PixelLine(pointer), camera.IsOrthographic, out Vector3 offset))
        {
            return;
        }

        if (!_hasPressOffset)
        {
            _pressOffset = offset;
            _hasPressOffset = true;
        }

        Vector3 along = (offset - _pressOffset) / _axisLength;
        (float x, float y, float z, int count) = Handle switch
        {
            GizmoHandle.X => (along.X, 0f, 0f, 1),
            GizmoHandle.Y => (0f, along.Y, 0f, 1),
            GizmoHandle.Z => (0f, 0f, along.Z, 1),
            GizmoHandle.XY => (along.X, along.Y, 0f, 2),
            GizmoHandle.YZ => (0f, along.Y, along.Z, 2),
            _ => (along.X, 0f, along.Z, 2),
        };

        // In uniform mode a plane gives the mean of its two axes.
        _raw = _isUniform ? Spread((x + y + z) / count) : new Vector3(x, y, z);
    }

    private Vector3 Spread(float change) => new(change, change, _isPlanar ? 0f : change);

    private void Apply(Vector3 factors)
    {
        if (factors == Vector3.One)
        {
            Start.CopyTo(Result);
            return;
        }

        for (int index = 0; index < Result.Length; index++)
        {
            GizmoPose start = Start[index];
            Vector3 scale = new(
                Scale(start.Scale.X, factors.X),
                Scale(start.Scale.Y, factors.Y),
                Scale(start.Scale.Z, factors.Z));
            Result[index] = start with { Position = _aroundEachOrigin ? start.Position : Spaced(start.Position, factors), Scale = scale };
        }
    }

    // A size of zero has no ratio: it takes the factor minus one, never below zero, and the object opens again.
    private static float Scale(float start, float factor) => start == 0f ? MathF.Max(factor - 1f, 0f) : start * factor;

    private Vector3 Spaced(Vector3 position, Vector3 factors)
    {
        Vector3 offset = position - Pivot;
        Vector3 right = Axes.Right;
        Vector3 up = Axes.Up;
        Vector3 backward = Axes.Backward;
        return Pivot
            + right * (Vector3.Dot(offset, right) * factors.X)
            + up * (Vector3.Dot(offset, up) * factors.Y)
            + backward * (Vector3.Dot(offset, backward) * factors.Z);
    }
}
