#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

public enum GizmoShapeKind
{
    /// <summary>A disc at its one point.</summary>
    Disc,

    /// <summary>A thick open line through its points.</summary>
    Line,

    /// <summary>A filled convex polygon.</summary>
    Polygon,
}

/// <summary>One part of the picture of the gizmo, in pixels of the viewport. What is drawn is what is grabbed (ADR-0597).</summary>
public struct GizmoShape
{
    /// <summary>The handle the shape belongs to, <see cref="GizmoHandle.None"/> for a mark that cannot be grabbed.</summary>
    public GizmoHandle Handle;

    public GizmoShapeKind Kind;

    /// <summary>The first of its points in <see cref="GizmoLayout.Points"/>.</summary>
    public int First;

    public int Count;

    /// <summary>The radius of a disc, or the half width of a line.</summary>
    public float Radius;

    /// <summary>The distance to the camera along its forward: the farther shapes are drawn first.</summary>
    public float Depth;

    /// <summary>1, or less for an axis that points to the camera and for the back of a ring.</summary>
    public float Opacity;

    /// <summary>Light on the faces of a cube: 1 for a flat shape.</summary>
    public float Shade;

    /// <summary>A piece of a ring, grabbed within the margin of a ring.</summary>
    public bool IsRing;

    /// <summary>The back half of a ring: grabbed only where no front is near.</summary>
    public bool IsBack;

    /// <summary>A plane square seen from its edge: on its length it goes before an axis.</summary>
    public bool GoesFirst;
}

/// <summary>
/// Where the handles of the gizmo are on the screen, and which one is under the pointer (ADR-0597). One description, in pixels, for
/// the drawing and for the grab. No graphics device; no allocation after the constructor.
/// </summary>
public sealed class GizmoLayout
{
    /// <summary>The length of an axis on the screen, in pixels.</summary>
    public const float DefaultSize = 100f;

    public const float MinSize = 50f;
    public const float MaxSize = 200f;

    public const float CentreDrawnRadius = 6f;
    public const float CentreGrabRadius = 8f;
    private const float AxisGrabMargin = 6f;
    private const float RingGrabMargin = 6f;
    private const float PlaneGrabMargin = 4f;

    private const float LineHalfWidth = 1.75f;

    // In parts of the length of an axis.
    private const float AxisStart = 0.13f;
    private const float ArrowStart = 0.79f;
    private const float PlaneNear = 0.22f;
    private const float PlaneFar = 0.42f;
    internal const float ViewRingRadius = 1.18f;

    // In pixels, whatever the size setting, as are the line widths: they shrink only in a view too low for the gizmo.
    private const float ArrowHalfWidth = 7f;
    private const float CubeHalfSize = 7f;
    private const float EndOnDiscRadius = 8f;

    private const int RingSegments = 64;
    private const float FadeFromDegrees = 25f;
    private const float FadeToDegrees = 8f;
    private const float FadedOpacity = 0.35f;
    private const float BackOpacity = 0.3f;
    private const float EdgeOnSine = 0.17364818f;

    private readonly GizmoShape[] _shapes = new GizmoShape[64];
    private readonly Vector2[] _points = new Vector2[640];
    private int _shapeCount;
    private int _pointCount;

    private GizmoCamera _camera;
    private Vector3 _pivot;
    private Vector3 _sight;
    private float _shrink;

    /// <summary>False when the gizmo is behind the camera: nothing is drawn or grabbed.</summary>
    public bool IsVisible { get; private set; }

    /// <summary>The centre of the gizmo on the screen.</summary>
    public Vector2 Centre { get; private set; }

    /// <summary>The length of an axis in the world.</summary>
    public float AxisLength { get; private set; }

    /// <summary>The length of an axis on the screen: the size asked, less in a view too low for it.</summary>
    public float AxisPixels { get; private set; }

    public ReadOnlySpan<GizmoShape> Shapes => _shapes.AsSpan(0, _shapeCount);

    public ReadOnlySpan<Vector2> Points => _points.AsSpan(0, _pointCount);

    /// <param name="axes">The rotation of the axes of the gizmo.</param>
    /// <param name="is2d">The 2D view: X, Y and XY, and one ring around Z.</param>
    /// <param name="stretch">The factors of a scale in progress: the handles of the axes follow them. Null for none.</param>
    public void Build(
        in GizmoCamera camera, Vector3 pivot, Quaternion axes, GizmoMode mode, bool is2d, float size = DefaultSize, Vector3? stretch = null)
    {
        _shapeCount = 0;
        _pointCount = 0;
        _camera = camera;
        _pivot = pivot;
        IsVisible = false;
        if (camera.Viewport.Height <= 0 || camera.Viewport.Width <= 0)
        {
            return;
        }

        float depth = Vector3.Dot(pivot - camera.Eye, camera.Forward);
        float worldPerPixel = 2f / (camera.Projection.M22 * camera.Viewport.Height);
        if (!camera.IsOrthographic)
        {
            worldPerPixel *= depth;
        }

        // In orthographic a point behind the camera still has a pixel: the depth says it is behind.
        if (depth <= 1e-4f || !camera.TryProject(pivot, out Vector2 centre))
        {
            return;
        }

        IsVisible = true;
        Centre = centre;
        AxisPixels = MathF.Min(size, camera.Viewport.Height / 4f);
        _shrink = AxisPixels / size;
        AxisLength = AxisPixels * worldPerPixel;
        _sight = camera.SightTo(pivot);
        Matrix matrix = Matrix.CreateFromQuaternion(axes);

        if (mode == GizmoMode.Rotate)
        {
            BuildRotation(matrix, is2d);
            return;
        }

        bool isScale = mode != GizmoMode.Translate;
        Vector3 factors = stretch ?? Vector3.One;
        AddAxis(GizmoHandle.X, matrix.Right, matrix, isScale, factors.X);
        AddAxis(GizmoHandle.Y, matrix.Up, matrix, isScale, factors.Y);
        AddPlane(GizmoHandle.XY, matrix.Right, matrix.Up);
        if (!is2d)
        {
            AddAxis(GizmoHandle.Z, matrix.Backward, matrix, isScale, factors.Z);
            AddPlane(GizmoHandle.YZ, matrix.Up, matrix.Backward);
            AddPlane(GizmoHandle.ZX, matrix.Backward, matrix.Right);
        }

        // Always over the rest: the tip of an axis that points to the camera is under it.
        if (isScale)
        {
            AddCube(GizmoHandle.Center, pivot, matrix, CubeHalfSize * _shrink * worldPerPixel, 1f, float.NegativeInfinity);
        }
        else
        {
            AddDisc(GizmoHandle.Center, centre, CentreDrawnRadius * _shrink, float.NegativeInfinity, 1f);
        }
    }

    /// <summary>The handle under the pointer: the centre first, then the nearest, then the closest to the camera.</summary>
    public GizmoHandle Pick(Vector2 pointer)
    {
        if (!IsVisible)
        {
            return GizmoHandle.None;
        }

        GizmoHandle best = GizmoHandle.None;
        int bestRank = int.MaxValue;
        float bestDistance = float.MaxValue;
        float bestDepth = float.MaxValue;
        for (int index = 0; index < _shapeCount; index++)
        {
            ref readonly GizmoShape shape = ref _shapes[index];
            if (shape.Handle == GizmoHandle.None)
            {
                continue;
            }

            if (shape.Handle == GizmoHandle.Center)
            {
                // Its disc, and all of what is drawn: the corners of the cube go past the disc.
                if (Vector2.DistanceSquared(pointer, Centre) <= CentreGrabRadius * CentreGrabRadius || DistanceTo(in shape, pointer) <= 0f)
                {
                    return GizmoHandle.Center;
                }

                continue;
            }

            bool isPlane = shape.Handle is GizmoHandle.XY or GizmoHandle.YZ or GizmoHandle.ZX;
            float margin = isPlane ? PlaneGrabMargin
                : shape.IsRing || shape.Handle == GizmoHandle.ViewRing ? RingGrabMargin
                : AxisGrabMargin;
            float distance = DistanceTo(in shape, pointer);
            if (distance > margin)
            {
                continue;
            }

            int rank = shape.GoesFirst ? 0 : shape.IsBack ? 2 : 1;
            bool isBetter = rank < bestRank
                || rank == bestRank && (distance < bestDistance - 0.5f || distance <= bestDistance + 0.5f && shape.Depth < bestDepth);
            if (isBetter)
            {
                best = shape.Handle;
                bestRank = rank;
                bestDistance = distance;
                bestDepth = shape.Depth;
            }
        }

        return best;
    }

    /// <summary>The distance in pixels from a point to what a shape draws: zero on it.</summary>
    public float DistanceTo(in GizmoShape shape, Vector2 point)
    {
        ReadOnlySpan<Vector2> points = _points.AsSpan(shape.First, shape.Count);
        if (shape.Kind == GizmoShapeKind.Disc)
        {
            return MathF.Max(0f, Vector2.Distance(points[0], point) - shape.Radius);
        }

        float nearest = float.MaxValue;
        int edges = shape.Kind == GizmoShapeKind.Line ? points.Length - 1 : points.Length;
        bool isLeft = false;
        bool isRight = false;
        for (int index = 0; index < edges; index++)
        {
            Vector2 from = points[index];
            Vector2 edge = points[(index + 1) % points.Length] - from;
            Vector2 to = point - from;
            float length = edge.LengthSquared();
            float along = length > 1e-12f ? Math.Clamp(Vector2.Dot(to, edge) / length, 0f, 1f) : 0f;
            nearest = MathF.Min(nearest, (to - edge * along).Length());
            float side = edge.X * to.Y - edge.Y * to.X;
            isLeft |= side > 0f;
            isRight |= side < 0f;
        }

        if (shape.Kind == GizmoShapeKind.Line)
        {
            return MathF.Max(0f, nearest - shape.Radius);
        }

        // Inside a convex polygon, the point is on the same side of every edge.
        return isLeft != isRight ? 0f : nearest;
    }

    private void AddAxis(GizmoHandle handle, Vector3 direction, in Matrix axes, bool isScale, float factor)
    {
        float angle = MathHelper.ToDegrees(MathF.Acos(Math.Clamp(MathF.Abs(Vector3.Dot(direction, _sight)), 0f, 1f)));
        float opacity = MathHelper.Lerp(FadedOpacity, 1f, Math.Clamp((angle - FadeToDegrees) / (FadeFromDegrees - FadeToDegrees), 0f, 1f));

        Vector3 start = _pivot + direction * (AxisLength * AxisStart);
        Vector3 end = _pivot + direction * (AxisLength * (isScale ? factor : ArrowStart));
        Vector3 tip = _pivot + direction * (AxisLength * (isScale ? factor : 1f));
        if (!_camera.TryProject(start, out Vector2 from) || !_camera.TryProject(end, out Vector2 to) || !_camera.TryProject(tip, out Vector2 point))
        {
            return;
        }

        int first = _pointCount;
        _points[_pointCount++] = from;
        _points[_pointCount++] = to;
        AddShape(handle, GizmoShapeKind.Line, first, LineHalfWidth * _shrink, DepthOf((start + end) * 0.5f), opacity);

        // Seen from its end, the tip is a disc under the centre handle, grabbed around it.
        if (Vector2.Distance(point, Centre) < 2f * EndOnDiscRadius * _shrink)
        {
            AddDisc(handle, point, EndOnDiscRadius * _shrink, DepthOf(tip), opacity);
            return;
        }

        if (isScale)
        {
            AddCube(handle, tip, axes, CubeHalfSize * _shrink * (AxisLength / AxisPixels), opacity, DepthOf(tip));
            return;
        }

        Vector2 along = point - to;
        if (along.LengthSquared() < 1e-6f)
        {
            return;
        }

        along.Normalize();
        var across = new Vector2(-along.Y, along.X) * (ArrowHalfWidth * _shrink);
        first = _pointCount;
        _points[_pointCount++] = to + across;
        _points[_pointCount++] = point;
        _points[_pointCount++] = to - across;
        AddShape(handle, GizmoShapeKind.Polygon, first, 0f, DepthOf(tip), opacity);
    }

    private void AddPlane(GizmoHandle handle, Vector3 u, Vector3 v)
    {
        Span<Vector3> corners =
        [
            _pivot + (u * PlaneNear + v * PlaneNear) * AxisLength,
            _pivot + (u * PlaneFar + v * PlaneNear) * AxisLength,
            _pivot + (u * PlaneFar + v * PlaneFar) * AxisLength,
            _pivot + (u * PlaneNear + v * PlaneFar) * AxisLength,
        ];
        int first = _pointCount;
        foreach (Vector3 corner in corners)
        {
            if (!_camera.TryProject(corner, out Vector2 pixel))
            {
                _pointCount = first;
                return;
            }

            _points[_pointCount++] = pixel;
        }

        AddShape(handle, GizmoShapeKind.Polygon, first, 0f, DepthOf(_pivot + (u + v) * (AxisLength * (PlaneNear + PlaneFar) * 0.5f)), 1f);
        Vector3 normal = Vector3.Normalize(Vector3.Cross(u, v));
        _shapes[_shapeCount - 1].GoesFirst = MathF.Abs(Vector3.Dot(normal, _sight)) < EdgeOnSine;
    }

    private void AddCube(GizmoHandle handle, Vector3 centre, in Matrix axes, float half, float opacity, float depth)
    {
        Span<Vector3> normals = [axes.Right, axes.Left, axes.Up, axes.Down, axes.Backward, axes.Forward];
        for (int face = 0; face < normals.Length; face++)
        {
            Vector3 normal = normals[face];
            Vector3 faceCentre = centre + normal * half;
            Vector3 toEye = _camera.IsOrthographic ? -_camera.Forward : _camera.Eye - faceCentre;
            float facing = Vector3.Dot(normal, Vector3.Normalize(toEye));
            if (facing <= 0.01f)
            {
                continue;
            }

            Vector3 u = normals[(face / 2 * 2 + 2) % 6] * half;
            Vector3 v = normals[(face / 2 * 2 + 4) % 6] * half;
            Span<Vector3> corners = [faceCentre - u - v, faceCentre + u - v, faceCentre + u + v, faceCentre - u + v];
            int first = _pointCount;
            bool isSeen = true;
            foreach (Vector3 corner in corners)
            {
                isSeen &= _camera.TryProject(corner, out Vector2 pixel);
                _points[_pointCount++] = pixel;
            }

            if (!isSeen)
            {
                _pointCount = first;
                continue;
            }

            AddShape(handle, GizmoShapeKind.Polygon, first, 0f, depth, opacity);
            _shapes[_shapeCount - 1].Shade = 0.6f + 0.4f * facing;
        }
    }

    private void BuildRotation(in Matrix axes, bool is2d)
    {
        if (!is2d)
        {
            AddRing(GizmoHandle.X, axes.Up, axes.Backward);
            AddRing(GizmoHandle.Y, axes.Backward, axes.Right);
        }

        AddRing(GizmoHandle.Z, axes.Right, axes.Up);
        if (!is2d)
        {
            int first = _pointCount;
            float radius = AxisPixels * ViewRingRadius;
            for (int index = 0; index <= RingSegments; index++)
            {
                (float sin, float cos) = MathF.SinCos(index * MathHelper.TwoPi / RingSegments);
                _points[_pointCount++] = Centre + new Vector2(cos, sin) * radius;
            }

            AddShape(GizmoHandle.ViewRing, GizmoShapeKind.Line, first, LineHalfWidth * _shrink, DepthOf(_pivot), 1f);
        }

        AddDisc(GizmoHandle.None, Centre, 3f * _shrink, float.NegativeInfinity, 1f);
    }

    // The ring is cut where it goes from front to back: each run is one shape.
    private void AddRing(GizmoHandle handle, Vector3 u, Vector3 v)
    {
        Vector3 previous = _pivot + u * AxisLength;
        if (!_camera.TryProject(previous, out Vector2 previousPixel))
        {
            return;
        }

        int first = _pointCount;
        bool isBack = false;
        float depthSum = 0f;
        for (int index = 1; index <= RingSegments; index++)
        {
            (float sin, float cos) = MathF.SinCos(index * MathHelper.TwoPi / RingSegments);
            Vector3 next = _pivot + (u * cos + v * sin) * AxisLength;
            if (!_camera.TryProject(next, out Vector2 pixel))
            {
                return;
            }

            // A ring seen from the front is at the depth of the gizmo all around: it is all front.
            Vector3 middle = (previous + next) * 0.5f;
            bool back = Vector3.Dot(middle - _pivot, _sight) > AxisLength * 0.02f;
            if (index == 1)
            {
                isBack = back;
                _points[_pointCount++] = previousPixel;
            }
            else if (back != isBack)
            {
                EndRun(handle, first, isBack, depthSum);
                first = _pointCount;
                depthSum = 0f;
                isBack = back;
                _points[_pointCount++] = previousPixel;
            }

            _points[_pointCount++] = pixel;
            depthSum += DepthOf(middle);
            previous = next;
            previousPixel = pixel;
        }

        EndRun(handle, first, isBack, depthSum);
    }

    private void EndRun(GizmoHandle handle, int first, bool isBack, float depthSum)
    {
        int segments = _pointCount - first - 1;
        AddShape(handle, GizmoShapeKind.Line, first, LineHalfWidth * _shrink, depthSum / segments, isBack ? BackOpacity : 1f);
        _shapes[_shapeCount - 1].IsBack = isBack;
        _shapes[_shapeCount - 1].IsRing = true;
    }

    private float DepthOf(Vector3 world) => Vector3.Dot(world - _camera.Eye, _camera.Forward);

    private void AddDisc(GizmoHandle handle, Vector2 pixel, float radius, float depth, float opacity)
    {
        int first = _pointCount;
        _points[_pointCount++] = pixel;
        AddShape(handle, GizmoShapeKind.Disc, first, radius, depth, opacity);
    }

    private void AddShape(GizmoHandle handle, GizmoShapeKind kind, int first, float radius, float depth, float opacity)
    {
        _shapes[_shapeCount++] = new GizmoShape
        {
            Handle = handle,
            Kind = kind,
            First = first,
            Count = _pointCount - first,
            Radius = radius,
            Depth = depth,
            Opacity = opacity,
            Shade = 1f,
        };
    }
}
