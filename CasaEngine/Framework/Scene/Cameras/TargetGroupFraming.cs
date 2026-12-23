using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Cameras;

/// <summary>A target of a camera that frames a group: a sphere of the world.</summary>
internal readonly record struct FramedSphere(Vector3 Center, float Radius);

/// <summary>
/// The part of the picture a group must fit in, as the slopes of its four edges in the axes of the camera: a point at
/// (x, y) and at the depth z is on the right edge when x = Right * z. The slopes already hold the field of view, the shape of
/// the view, the picture offset and the picture scale of the camera.
/// </summary>
internal readonly record struct FramingWindow(float Left, float Right, float Bottom, float Top)
{
    /// <param name="fieldOfView">Vertical field of view, in radians.</param>
    /// <param name="aspectRatio">Width of the view divided by its height.</param>
    /// <param name="pictureOffset">See <c>PerspectiveCameraComponent.PictureOffset</c>.</param>
    /// <param name="pictureScale">See <c>PerspectiveCameraComponent.PictureScale</c>.</param>
    /// <param name="size">Width and height of the window, in fractions of the picture.</param>
    /// <param name="position">Centre of the window from the centre of the picture, in fractions of the picture, y down.</param>
    public static FramingWindow Create(
        float fieldOfView,
        float aspectRatio,
        Vector2 pictureOffset,
        Vector2 pictureScale,
        Vector2 size,
        Vector2 position)
    {
        //  The size of the whole picture at a depth of one, as PerspectiveCameraComponent.CreateProjection builds it.
        float tangent = MathF.Tan(fieldOfView * 0.5f);
        float width = 2f * tangent * aspectRatio / pictureScale.X;
        float height = 2f * tangent / pictureScale.Y;
        float centreX = (position.X - pictureOffset.X) * width;
        float centreY = (pictureOffset.Y - position.Y) * height;
        float halfWidth = size.X * width * 0.5f;
        float halfHeight = size.Y * height * 0.5f;
        return new FramingWindow(centreX - halfWidth, centreX + halfWidth, centreY - halfHeight, centreY + halfHeight);
    }
}

/// <summary>
/// Frames a group of spheres by its size on screen: for a camera whose orientation is known, the smallest distance at which
/// every sphere is inside a <see cref="FramingWindow"/>, and the place that centres the group in it. A direct computation, with
/// no iteration and no allocation.
/// </summary>
internal static class TargetGroupFraming
{
    /// <summary>
    /// Computes where the camera looks and how far it stands: the camera is at <c>target - forward * distance</c>. The distance
    /// is measured to the plane halfway between the nearest and the farthest centre, and is kept between the two limits; at a
    /// limit the group stays centred in the window.
    /// </summary>
    /// <param name="spheres">The group; at least one sphere.</param>
    public static void Solve(
        ReadOnlySpan<FramedSphere> spheres,
        Quaternion orientation,
        in FramingWindow window,
        float minDistance,
        float maxDistance,
        out Vector3 target,
        out float distance)
    {
        Vector3 right = Vector3.Transform(Vector3.Right, orientation);
        Vector3 up = Vector3.Transform(Vector3.Up, orientation);
        Vector3 forward = Vector3.Transform(Vector3.Forward, orientation);

        //  Everything is measured from the first sphere, to keep the precision of a group far from the origin of the world.
        Vector3 origin = spheres[0].Center;
        float nearest = float.MaxValue;
        float farthest = float.MinValue;
        for (int index = 0; index < spheres.Length; index++)
        {
            float depth = Vector3.Dot(spheres[index].Center - origin, forward);
            nearest = MathF.Min(nearest, depth);
            farthest = MathF.Max(farthest, depth);
        }

        float planeDepth = (nearest + farthest) * 0.5f;

        //  The distance between a plane of the window and a parallel plane that touches a sphere of radius one, measured
        //  across the view axis.
        float leftMargin = MathF.Sqrt(1f + window.Left * window.Left);
        float rightMargin = MathF.Sqrt(1f + window.Right * window.Right);
        float bottomMargin = MathF.Sqrt(1f + window.Bottom * window.Bottom);
        float topMargin = MathF.Sqrt(1f + window.Top * window.Top);

        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minY = float.MaxValue;
        float maxY = float.MinValue;
        for (int index = 0; index < spheres.Length; index++)
        {
            Vector3 offset = spheres[index].Center - origin;
            float radius = spheres[index].Radius;
            float x = Vector3.Dot(offset, right);
            float y = Vector3.Dot(offset, up);
            float z = Vector3.Dot(offset, forward) - planeDepth;
            minX = MathF.Min(minX, x - window.Left * z - radius * leftMargin);
            maxX = MathF.Max(maxX, x - window.Right * z + radius * rightMargin);
            minY = MathF.Min(minY, y - window.Bottom * z - radius * bottomMargin);
            maxY = MathF.Max(maxY, y - window.Top * z + radius * topMargin);
        }

        float forWidth = (maxX - minX) / (window.Right - window.Left);
        float forHeight = (maxY - minY) / (window.Top - window.Bottom);
        distance = Math.Clamp(MathF.Max(forWidth, forHeight), minDistance, maxDistance);

        float cameraX = (minX + maxX - (window.Left + window.Right) * distance) * 0.5f;
        float cameraY = (minY + maxY - (window.Bottom + window.Top) * distance) * 0.5f;
        target = origin + right * cameraX + up * cameraY + forward * planeDepth;
    }
}
