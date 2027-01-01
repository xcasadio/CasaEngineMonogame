using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.ParallaxLayers;

/// <summary>
/// The plane a parallax layer lies in (ADR-0612): a point of the world and the two unit axes the settings of the layer are
/// measured along. The axes need not be at a right angle: the scale of a parent may shear the sprite.
/// </summary>
internal readonly struct LayerPlane
{
    private LayerPlane(Vector3 origin, Vector3 axisX, Vector3 axisY, Vector3 normal)
    {
        Origin = origin;
        AxisX = axisX;
        AxisY = axisY;
        Normal = normal;
    }

    public Vector3 Origin { get; }

    public Vector3 AxisX { get; }

    public Vector3 AxisY { get; }

    public Vector3 Normal { get; }

    /// <summary>False when the axes do not span a plane, or when a value is not finite.</summary>
    public static bool TryCreate(Vector3 origin, Vector3 axisX, Vector3 axisY, out LayerPlane plane)
    {
        axisX.Normalize();
        axisY.Normalize();
        Vector3 normal = Vector3.Cross(axisX, axisY);
        float sine = normal.Length();
        float originLength = origin.Length();
        if (!(sine > 1e-4f) || !float.IsFinite(originLength))
        {
            plane = default;
            return false;
        }

        plane = new LayerPlane(origin, axisX, axisY, normal / sine);
        return true;
    }

    /// <summary>The parallel plane whose origin is moved by <paramref name="shift"/>.</summary>
    public LayerPlane Move(Vector3 shift) => new(Origin + shift, AxisX, AxisY, Normal);

    /// <summary>The vector of the world that <paramref name="coordinates"/>, measured along the axes, stand for.</summary>
    public Vector3 ToWorld(Vector2 coordinates) => AxisX * coordinates.X + AxisY * coordinates.Y;
}
