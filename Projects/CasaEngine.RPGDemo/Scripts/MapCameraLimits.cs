using System;
using Microsoft.Xna.Framework;

namespace CasaEngine.RPGDemo.Scripts;

/// <summary>Where the centre of a 2d camera may go so that its view does not pass the edges of the map.</summary>
public static class MapCameraLimits
{
    /// <summary>
    /// The limits, for <c>Follow2dCameraComponent.Limits</c>, of a camera whose view is <paramref name="viewWidth"/> by
    /// <paramref name="viewHeight"/> world units over <paramref name="map"/>. On an axis where the map is not larger than
    /// the view, the camera stays at the middle of the map.
    /// </summary>
    public static Rectangle Compute(BoundingBox map, float viewWidth, float viewHeight)
    {
        (int x, int width) = Axis(map.Min.X, map.Max.X, viewWidth);
        (int y, int height) = Axis(map.Min.Y, map.Max.Y, viewHeight);
        return new Rectangle(x, y, width, height);
    }

    // A length of 0 would leave the axis free: the shortest one, 1, holds the camera at the middle.
    private static (int Start, int Length) Axis(float min, float max, float view)
    {
        if (max - min <= view)
        {
            return ((int)MathF.Floor((min + max) * 0.5f), 1);
        }

        int start = (int)MathF.Ceiling(min + view * 0.5f);
        return (start, Math.Max(1, (int)MathF.Floor(max - view * 0.5f) - start));
    }
}
