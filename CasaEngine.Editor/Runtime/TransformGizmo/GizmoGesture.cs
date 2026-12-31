#nullable enable
using System;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Scene.Transform;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>A part of the gizmo that can be grabbed.</summary>
public enum GizmoHandle
{
    None,
    X,
    Y,
    Z,
    XY,
    YZ,
    ZX,

    /// <summary>The handle in the middle: a move in the plane that faces the camera, or a uniform scale.</summary>
    Center,

    /// <summary>The outer ring: a turn around the line from the camera to the gizmo.</summary>
    ViewRing,
}

/// <summary>The pose of one object, in the world.</summary>
public readonly record struct GizmoPose(Vector3 Position, Quaternion Orientation, Vector3 Scale)
{
    public static GizmoPose From(ITransformableObject transformable)
        => new(transformable.Position, transformable.Orientation, transformable.Scale);
}

/// <summary>The camera of a view and the rectangle it draws in, in pixels.</summary>
public readonly struct GizmoCamera
{
    public GizmoCamera(Matrix view, Matrix projection, Viewport viewport)
    {
        View = view;
        Projection = projection;
        Viewport = viewport;
        World = Matrix.Invert(view);
        _viewProjection = view * projection;
    }

    private readonly Matrix _viewProjection;

    public Matrix View { get; }

    public Matrix Projection { get; }

    public Viewport Viewport { get; }

    /// <summary>The inverse of the view matrix: where the camera is and how it is turned.</summary>
    public Matrix World { get; }

    public bool IsOrthographic => Projection.M44 != 0f;

    public Vector3 Eye => World.Translation;

    public Vector3 Forward => Vector3.Normalize(World.Forward);

    /// <summary>The direction from the camera to a point, normalized: the line the point is seen along.</summary>
    public Vector3 SightTo(Vector3 point)
    {
        Vector3 sight = IsOrthographic ? World.Forward : point - World.Translation;
        if (sight.LengthSquared() < 1e-12f)
        {
            sight = World.Forward;
        }

        return Vector3.Normalize(sight);
    }

    /// <summary>The pixel of the viewport a point of the world is seen at. False for a point behind the camera.</summary>
    public bool TryProject(Vector3 world, out Vector2 pixel)
    {
        Vector4 clip = Vector4.Transform(new Vector4(world, 1f), _viewProjection);
        if (clip.W <= 1e-6f)
        {
            pixel = Vector2.Zero;
            return false;
        }

        pixel = new Vector2(
            Viewport.X + (clip.X / clip.W + 1f) * 0.5f * Viewport.Width,
            Viewport.Y + (1f - clip.Y / clip.W) * 0.5f * Viewport.Height);
        return true;
    }

    /// <summary>
    /// The pixels of the two ends of a segment of the world, cut at the near plane: an end behind it is brought up to it. False when
    /// the whole segment is behind.
    /// </summary>
    public bool TryProjectSegment(Vector3 from, Vector3 to, out Vector2 fromPixel, out Vector2 toPixel)
    {
        // The depth of the clip space is below zero in front of the near plane, and varies evenly along the segment.
        float fromDepth = Vector4.Transform(new Vector4(from, 1f), _viewProjection).Z;
        float toDepth = Vector4.Transform(new Vector4(to, 1f), _viewProjection).Z;
        fromPixel = toPixel = Vector2.Zero;
        if (fromDepth < 0f && toDepth < 0f)
        {
            return false;
        }

        if (fromDepth < 0f)
        {
            from = Vector3.Lerp(from, to, fromDepth / (fromDepth - toDepth));
        }
        else if (toDepth < 0f)
        {
            to = Vector3.Lerp(to, from, toDepth / (toDepth - fromDepth));
        }

        return TryProject(from, out fromPixel) && TryProject(to, out toPixel);
    }

    /// <summary>The line seen under a pixel, from the eye in perspective: nothing between the eye and the near plane is lost.</summary>
    public Ray PixelLine(Vector2 pointer)
    {
        Ray line = RayHelper.CalculateRayFromScreenCoordinate(pointer, Projection, View, Viewport);
        if (!IsOrthographic)
        {
            line.Position = Eye;
        }

        return line;
    }
}

/// <summary>
/// Slows the hand down while Shift is held (<see cref="Factor"/>). Pressing or releasing it starts again from the value the
/// gesture applied, steps included, so that the object does not jump. It is the only state a gesture keeps between two frames
/// (ADR-0596).
/// </summary>
internal struct GizmoPrecision
{
    public const float Factor = 0.1f;

    private bool _isPrecise;
    private Vector3 _anchor;
    private Vector3 _lastRaw;

    /// <summary>The value applied when Shift was last pressed or released: the steps are counted from it. Zero before.</summary>
    public Vector3 Base { get; private set; }

    /// <summary>What the gesture applied last, set by it.</summary>
    public Vector3 Reached { get; set; }

    /// <summary>True once Shift has been pressed or released.</summary>
    public bool HasChanged { get; private set; }

    /// <param name="raw">What the pointer asks, from the press.</param>
    /// <returns>The move to add to <see cref="Base"/>, before any step.</returns>
    public Vector3 Move(Vector3 raw, bool precise)
    {
        if (precise != _isPrecise)
        {
            Base = Reached;
            _anchor = _lastRaw;
            _isPrecise = precise;
            HasChanged = true;
        }

        _lastRaw = raw;
        return (raw - _anchor) * (precise ? Factor : 1f);
    }
}

/// <summary>
/// A gesture on the gizmo, from the press to the release (ADR-0596). It keeps what was there at the press and computes the poses
/// from that and the current pointer: neither the time, nor the number of frames, nor the path of the pointer counts. No graphics
/// device; no allocation after the press.
/// </summary>
public abstract class GizmoGesture
{
    private readonly GizmoPose[] _start;
    private readonly GizmoPose[] _poses;

    /// <param name="handle">The grabbed handle.</param>
    /// <param name="pivot">The position of the gizmo.</param>
    /// <param name="axes">The rotation of the axes of the gizmo.</param>
    /// <param name="start">The poses of the objects to transform. One that follows a selected parent is not in the list.</param>
    protected GizmoGesture(GizmoHandle handle, Vector3 pivot, Quaternion axes, ReadOnlySpan<GizmoPose> start)
    {
        Handle = handle;
        Pivot = pivot;
        Axes = Matrix.CreateFromQuaternion(axes);
        _start = start.ToArray();
        _poses = start.ToArray();
    }

    public GizmoHandle Handle { get; }

    /// <summary>The position of the gizmo at the press.</summary>
    public Vector3 Pivot { get; }

    /// <summary>The axes of the gizmo at the press: X is <see cref="Matrix.Right"/>, Y is Up, Z is Backward.</summary>
    public Matrix Axes { get; }

    /// <summary>The poses at the press.</summary>
    public ReadOnlySpan<GizmoPose> Start => _start;

    /// <summary>The poses of the last <see cref="Update"/>, in the order of <see cref="Start"/>.</summary>
    public ReadOnlySpan<GizmoPose> Poses => _poses;

    private protected Span<GizmoPose> Result => _poses;

    /// <param name="camera">The camera of this frame.</param>
    /// <param name="pointer">The pointer, in pixels of the viewport of the camera.</param>
    /// <param name="precise">Shift is held.</param>
    public abstract void Update(in GizmoCamera camera, Vector2 pointer, bool precise);
}
