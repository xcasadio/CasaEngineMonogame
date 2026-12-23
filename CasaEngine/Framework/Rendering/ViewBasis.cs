using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>The axes and the position of a camera in the world, read from its view matrix (a rotation and a translation).</summary>
internal readonly struct ViewBasis
{
    /// <summary>The right of the screen.</summary>
    public readonly Vector3 Right;

    /// <summary>The top of the screen.</summary>
    public readonly Vector3 Up;

    /// <summary>The reverse of the direction the camera looks in: from the scene to the viewer.</summary>
    public readonly Vector3 Backward;

    public readonly Vector3 Position;

    public ViewBasis(in Matrix view)
    {
        Right = new Vector3(view.M11, view.M21, view.M31);
        Up = new Vector3(view.M12, view.M22, view.M32);
        Backward = new Vector3(view.M13, view.M23, view.M33);
        Position = -(Right * view.M41 + Up * view.M42 + Backward * view.M43);
    }

    /// <summary>
    /// The horizontal direction, unit length, from the scene to the viewer: <paramref name="toViewer"/> without its part along
    /// <paramref name="verticalAxis"/>. When the camera is exactly above or below, the top of the screen decides: it is the
    /// limit of the direction of a camera that tips to the vertical.
    /// </summary>
    public Vector3 GetHorizontalDirection(Vector3 toViewer, Vector3 verticalAxis)
    {
        var length = toViewer.Length();
        var vertical = Vector3.Dot(toViewer, verticalAxis);
        var horizontal = toViewer - verticalAxis * vertical;
        if (horizontal.LengthSquared() > length * length * VerticalEpsilonSquared)
        {
            return Vector3.Normalize(horizontal);
        }

        // Seen from above, the top of the screen points away from the viewer; seen from below, toward the viewer.
        horizontal = Up - verticalAxis * Vector3.Dot(Up, verticalAxis);
        if (vertical > 0f)
        {
            horizontal = -horizontal;
        }

        if (horizontal.LengthSquared() > VerticalEpsilonSquared)
        {
            return Vector3.Normalize(horizontal);
        }

        // Only a point on the camera itself, or a view without a horizontal axis at all, comes here.
        horizontal = Vector3.Cross(Right, verticalAxis);
        return horizontal.LengthSquared() > VerticalEpsilonSquared ? Vector3.Normalize(horizontal) : Vector3.Cross(verticalAxis, OtherAxis(verticalAxis));
    }

    // The sine, squared, under which a direction is taken as vertical: single-precision noise is below it.
    private const float VerticalEpsilonSquared = 1e-10f;

    private static Vector3 OtherAxis(Vector3 verticalAxis)
    {
        return MathF.Abs(verticalAxis.X) > 0.5f ? Vector3.UnitY : Vector3.UnitX;
    }
}
