using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Brings a sprite nearer to the camera for the depth test only (ADR-0414). Every point comes nearer along its line of sight,
/// which changes one term of the projection, M43: the position on the screen and the perspective of the picture stay the same to
/// the last bit, wherever the sprite is in the world. The default value changes nothing.
/// </summary>
internal readonly struct SpriteDepthOffset : IEquatable<SpriteDepthOffset>
{
    //  The nearest point stays behind the near plane by this part of its distance, for the rounding of the depth.
    private const float NearPlaneMargin = 1.0001f;

    //  Perspective: the distances are divided by one plus this value. Orthographic: the distance to come nearer.
    private readonly float _amount;

    private SpriteDepthOffset(float amount)
    {
        _amount = amount;
    }

    public bool IsNone => _amount == 0f;

    /// <summary>
    /// The change that brings a sprite nearer by <paramref name="offset"/> units of the world, exact at the depth of its origin.
    /// It is reduced when it would take a point of the sprite, or the last of its parts, past the near plane of the camera.
    /// </summary>
    /// <param name="plane">The plane of the sprite: x to the right, y up, the scale included.</param>
    /// <param name="offset">Distance to come nearer, 0 or more.</param>
    /// <param name="localRadius">Distance from the origin of the sprite to its farthest corner, in the plane, before the scale.</param>
    /// <param name="partCount">Number of parts that <see cref="SpriteDepthStep"/> separates.</param>
    public static SpriteDepthOffset Create(in Matrix plane, float offset, float localRadius, int partCount, in ViewBasis view, in Matrix projection)
    {
        var depth = Vector3.Dot(view.Position - plane.Translation, view.Backward);
        var nearest = new SpriteDepthStep(in view, in projection, plane.Translation)
            .GetNearestDepth(depth - localRadius * GetDepthPerUnit(in plane, view.Backward), partCount);
        var nearPlane = GetNearPlane(in projection);
        if (projection.M44 != 0f)
        {
            return new SpriteDepthOffset(MathF.Max(MathF.Min(offset, nearest - nearPlane), 0f));
        }

        var largest = nearest / (nearPlane * NearPlaneMargin) - 1f;
        if (!(largest > 0f))
        {
            return default;
        }

        return new SpriteDepthOffset(offset < depth ? MathF.Min(offset / (depth - offset), largest) : largest);
    }

    /// <summary>The projection that draws the sprite: the one of the view, but for the depth it gives.</summary>
    public Matrix Apply(in Matrix projection)
    {
        var result = projection;
        result.M43 = projection.M44 != 0f
            ? projection.M43 + _amount * projection.M33
            : projection.M43 * (1f + _amount);
        return result;
    }

    //  The same in a perspective and in an orthographic projection.
    internal static float GetNearPlane(in Matrix projection) => projection.M43 / projection.M33;

    public bool Equals(SpriteDepthOffset other) => _amount == other._amount;

    public override bool Equals(object obj) => obj is SpriteDepthOffset other && Equals(other);

    public override int GetHashCode() => _amount.GetHashCode();

    //  How much nearer to the viewer a point of the plane can be than another one, one unit away in the plane.
    private static float GetDepthPerUnit(in Matrix plane, Vector3 backward)
    {
        var alongX = plane.M11 * backward.X + plane.M12 * backward.Y + plane.M13 * backward.Z;
        var alongY = plane.M21 * backward.X + plane.M22 * backward.Y + plane.M23 * backward.Z;
        return MathF.Sqrt(alongX * alongX + alongY * alongY);
    }
}
