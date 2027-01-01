using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.ParallaxLayers;

/// <summary>
/// Where a view shows a parallax layer (ADR-0612 D2), and what it can show of the plane of the layer (D4). Everything is read in
/// the view and the projection, so that any camera works. The calculation is done in the space of the view, where the camera is
/// the origin, in double precision, and allocates nothing.
/// </summary>
internal static class LayerPlacement
{
    /// <summary>In perspective a repeated layer stops at this many times the distance from the camera to its plane.</summary>
    internal const double MaximumDepthRatio = 1000.0;

    // Below this the camera is in the plane, up to the rounding of the matrices: the plane is seen edge-on.
    private const double EdgeOnTolerance = 1e-6;

    // The error of 1 + M33 in single precision: a far plane this close to infinity reads as infinite.
    private const double FarPlaneError = 1.2e-7;

    private const int CornerCount = 4;

    /// <summary>
    /// The movement, in the world, from the place of the layer to where the view shows it: the distance from the place to the
    /// foot of the camera, without the share the layer keeps, plus <paramref name="displacement"/>.
    /// </summary>
    /// <param name="unshakenView">The view without the shakes of the camera (ADR-0417).</param>
    /// <param name="projection">The whole projection of the view, even for a capture of a part of it.</param>
    /// <returns>False when the view gives no finite place.</returns>
    public static bool TryGetShift(in LayerPlane plane, in Matrix unshakenView, in Matrix projection, Vector2 viewShare,
        Vector2 displacement, out Vector3 shift)
    {
        Vector2 moved = displacement;
        if (viewShare != Vector2.One)
        {
            var local = new ViewPlane(in plane, in unshakenView);

            // The ray of the middle of the picture leaves the axis of the camera by this much at the distance of the plane.
            double distance = Math.Abs(local.Distance);
            bool perspective = IsPerspective(in projection);
            double pictureX = perspective ? projection.M31 / (double)projection.M11 * distance : -projection.M41 / (double)projection.M11;
            double pictureY = perspective ? projection.M32 / (double)projection.M22 * distance : -projection.M42 / (double)projection.M22;
            Double3 foot = local.Foot;
            local.GetCoordinates(new Double3(foot.X + pictureX, foot.Y + pictureY, foot.Z), out double x, out double y);
            moved.X += (float)(x * (1.0 - viewShare.X));
            moved.Y += (float)(y * (1.0 - viewShare.Y));
        }

        shift = plane.ToWorld(moved);
        return float.IsFinite(shift.X) && float.IsFinite(shift.Y) && float.IsFinite(shift.Z);
    }

    /// <summary>
    /// Cuts the volume of the view by the plane. The volume goes from the near plane to the far plane, or to
    /// <see cref="MaximumDepthRatio"/> times the distance of the camera in perspective when that is nearer: the result is finite
    /// even with an infinite far plane.
    /// </summary>
    /// <returns>False when the view does not see the plane, sees it edge-on, or gives no finite rectangle.</returns>
    public static bool TryGetVisibleArea(in LayerPlane plane, in Matrix view, in Matrix projection, out LayerVisibleArea area)
    {
        area = default;
        var local = new ViewPlane(in plane, in view);
        bool perspective = IsPerspective(in projection);
        double distance = Math.Abs(local.Distance);
        double near = projection.M43 / (double)projection.M33;
        double far;
        if (perspective)
        {
            if (distance <= EdgeOnTolerance * (local.Origin.Length() + plane.Origin.Length()))
            {
                return false;
            }

            double farSlope = 1.0 + projection.M33 + FarPlaneError;
            far = MaximumDepthRatio * distance;
            if (farSlope < 0.0)
            {
                far = Math.Min(far, projection.M43 / farSlope);
            }
        }
        else
        {
            if (Math.Abs(local.Normal.Z) <= EdgeOnTolerance)
            {
                return false;
            }

            far = (projection.M43 - 1.0) / projection.M33;
        }

        if (!(far > near) || !double.IsFinite(far) || !double.IsFinite(near))
        {
            return false;
        }

        Span<Double3> points = stackalloc Double3[CornerCount * 2];
        for (int corner = 0; corner < CornerCount; corner++)
        {
            // In turn around the picture, so that two corners that follow each other share an edge.
            double x = corner is 0 or 3 ? -1.0 : 1.0;
            double y = corner < 2 ? -1.0 : 1.0;
            if (perspective)
            {
                x = (x + projection.M31) / projection.M11;
                y = (y + projection.M32) / projection.M22;
                points[corner] = new Double3(x * near, y * near, -near);
                points[corner + CornerCount] = new Double3(x * far, y * far, -far);
            }
            else
            {
                x = (x - projection.M41) / projection.M11;
                y = (y - projection.M42) / projection.M22;
                points[corner] = new Double3(x, y, -near);
                points[corner + CornerCount] = new Double3(x, y, -far);
            }
        }

        var bounds = Bounds.Empty;
        for (int corner = 0; corner < CornerCount; corner++)
        {
            int next = (corner + 1) % CornerCount;
            bounds.AddCut(in local, in points[corner], in points[corner + CornerCount]);
            bounds.AddCut(in local, in points[corner], in points[next]);
            bounds.AddCut(in local, in points[corner + CornerCount], in points[next + CornerCount]);
        }

        if (!bounds.IsFinite)
        {
            return false;
        }

        local.GetCoordinates(local.Foot, out double footX, out double footY);
        area = new LayerVisibleArea(
            new Vector2((float)bounds.MinX, (float)bounds.MinY),
            new Vector2((float)bounds.MaxX, (float)bounds.MaxY),
            new Vector2((float)Math.Clamp(footX, bounds.MinX, bounds.MaxX), (float)Math.Clamp(footY, bounds.MinY, bounds.MaxY)));
        return true;
    }

    /// <summary>
    /// True when a view cannot show the parallelogram of corner <paramref name="corner"/> and edges <paramref name="edgeX"/>
    /// and <paramref name="edgeY"/>: its four corners are all out of the same side of the volume of the view.
    /// </summary>
    public static bool IsOutOfView(Vector3 corner, Vector3 edgeX, Vector3 edgeY, in Matrix viewProjection)
    {
        Vector4 first = Vector4.Transform(new Vector4(corner, 1f), viewProjection);
        Vector4 alongX = Vector4.Transform(new Vector4(edgeX, 0f), viewProjection);
        Vector4 alongY = Vector4.Transform(new Vector4(edgeY, 0f), viewProjection);
        int sides = GetOutsideSides(first)
            & GetOutsideSides(first + alongX)
            & GetOutsideSides(first + alongY)
            & GetOutsideSides(first + alongX + alongY);
        return sides != 0;
    }

    private static int GetOutsideSides(Vector4 clip)
    {
        int sides = clip.X < -clip.W ? 1 : 0;
        sides |= clip.X > clip.W ? 2 : 0;
        sides |= clip.Y < -clip.W ? 4 : 0;
        sides |= clip.Y > clip.W ? 8 : 0;
        sides |= clip.Z < 0f ? 16 : 0;
        sides |= clip.Z > clip.W ? 32 : 0;
        return sides;
    }

    private static bool IsPerspective(in Matrix projection) => projection.M34 != 0f;

    private struct Bounds
    {
        public double MinX, MinY, MaxX, MaxY;

        public static Bounds Empty => new()
        {
            MinX = double.PositiveInfinity,
            MinY = double.PositiveInfinity,
            MaxX = double.NegativeInfinity,
            MaxY = double.NegativeInfinity,
        };

        // Written so that a value that is not a number gives false.
        public readonly bool IsFinite => MinX <= MaxX && MinY <= MaxY
            && double.IsFinite(MinX) && double.IsFinite(MinY) && double.IsFinite(MaxX) && double.IsFinite(MaxY);

        // Adds the point where an edge of the volume crosses the plane.
        public void AddCut(in ViewPlane plane, in Double3 from, in Double3 to)
        {
            double fromSide = plane.GetSide(in from);
            double toSide = plane.GetSide(in to);
            if (fromSide * toSide > 0.0)
            {
                return;
            }

            if (fromSide == toSide)
            {
                // Both are 0: the edge is in the plane.
                Add(in plane, in from);
                Add(in plane, in to);
                return;
            }

            double amount = fromSide / (fromSide - toSide);
            Add(in plane, new Double3(
                from.X + (to.X - from.X) * amount, from.Y + (to.Y - from.Y) * amount, from.Z + (to.Z - from.Z) * amount));
        }

        private void Add(in ViewPlane plane, in Double3 point)
        {
            plane.GetCoordinates(in point, out double x, out double y);
            MinX = Math.Min(MinX, x);
            MinY = Math.Min(MinY, y);
            MaxX = Math.Max(MaxX, x);
            MaxY = Math.Max(MaxY, y);
        }
    }

    // The plane in the space of a view: the camera is at 0 and looks towards -Z.
    private readonly struct ViewPlane
    {
        private readonly Double3 _axisX;
        private readonly Double3 _axisY;
        private readonly double _cosine;

        public ViewPlane(in LayerPlane plane, in Matrix view)
        {
            Origin = Double3.Transform(plane.Origin, in view, 1.0);
            _axisX = Double3.Transform(plane.AxisX, in view, 0.0);
            _axisY = Double3.Transform(plane.AxisY, in view, 0.0);
            Normal = Double3.Transform(plane.Normal, in view, 0.0);
            _cosine = Double3.Dot(in _axisX, in _axisY);
            Distance = Double3.Dot(in Origin, in Normal);
        }

        public readonly Double3 Origin;
        public readonly Double3 Normal;

        // From the camera to the plane, along the normal.
        public readonly double Distance;

        // The point of the plane straight below the camera.
        public Double3 Foot => new(Normal.X * Distance, Normal.Y * Distance, Normal.Z * Distance);

        public double GetSide(in Double3 point) => Double3.Dot(in point, in Normal) - Distance;

        // The coordinates along the two axes, which may not be at a right angle, of the point brought straight to the plane.
        public void GetCoordinates(in Double3 point, out double x, out double y)
        {
            var fromOrigin = new Double3(point.X - Origin.X, point.Y - Origin.Y, point.Z - Origin.Z);
            double alongX = Double3.Dot(in fromOrigin, in _axisX);
            double alongY = Double3.Dot(in fromOrigin, in _axisY);
            double scale = 1.0 / (1.0 - _cosine * _cosine);
            x = (alongX - _cosine * alongY) * scale;
            y = (alongY - _cosine * alongX) * scale;
        }
    }

    private readonly record struct Double3(double X, double Y, double Z)
    {
        public static double Dot(in Double3 a, in Double3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        public double Length() => Math.Sqrt(X * X + Y * Y + Z * Z);

        public static Double3 Transform(Vector3 value, in Matrix matrix, double w) => new(
            (double)value.X * matrix.M11 + (double)value.Y * matrix.M21 + (double)value.Z * matrix.M31 + w * matrix.M41,
            (double)value.X * matrix.M12 + (double)value.Y * matrix.M22 + (double)value.Z * matrix.M32 + w * matrix.M42,
            (double)value.X * matrix.M13 + (double)value.Y * matrix.M23 + (double)value.Z * matrix.M33 + w * matrix.M43);
    }
}
