using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.ParallaxLayers;

/// <summary>
/// The one quad that shows every copy of a repeated layer a view can see (ADR-0612 D4). Places are in texels of the image, x to
/// its right and y to its bottom, from the top-left corner of the copy nearest to the camera, so that they stay small there.
/// </summary>
/// <param name="World">Brings the unit quad of a sprite onto the quad.</param>
/// <param name="From">The place at the top-left corner of the quad.</param>
/// <param name="To">The place at its bottom-right corner.</param>
/// <param name="Cell">The distance between two copies; 0 on an axis without repetition.</param>
/// <param name="CopyShift">The movement, in the world, from the placed copy to the one the places are measured from.</param>
internal readonly record struct LayerRepeat(Matrix World, Vector2 From, Vector2 To, Vector2 Cell, Vector3 CopyShift)
{
    // The quad ends outside the picture, whatever the rounding of its corners.
    private const double Margin = 1e-4;

    /// <param name="area">What the view sees of the plane of the image, from <paramref name="placedOrigin"/> along its two edges.</param>
    /// <param name="placedOrigin">The place of the origin of the image, in the world.</param>
    /// <param name="texelX">The movement, in the world, for one texel to the right of the image.</param>
    /// <param name="texelY">The movement, in the world, for one texel to its top.</param>
    /// <param name="origin">The origin of the image, in texels.</param>
    /// <param name="size">The size of the image, in texels.</param>
    /// <param name="repeatSize">The distance between two copies, in world units; 0 or less on an axis without repetition.</param>
    /// <param name="keepsPlacedCopy">Measures the places from the placed copy while the view shows it, so that its screen grid
    /// (ADR-0301) is the one of the same sprite without repetition.</param>
    /// <returns>False when the view shows no copy.</returns>
    public static bool TryCreate(in LayerVisibleArea area, Vector3 placedOrigin, Vector3 texelX, Vector3 texelY, Point origin, Point size,
        Vector2 repeatSize, bool keepsPlacedCopy, out LayerRepeat repeat)
    {
        double texelWidth = texelX.Length();
        double texelHeight = texelY.Length();
        double cellX = repeatSize.X > 0f ? repeatSize.X / texelWidth : 0.0;
        double cellY = repeatSize.Y > 0f ? repeatSize.Y / texelHeight : 0.0;

        // The places go down when the axis of the plane goes up.
        if (!TryGetSpan(area.Min.X / texelWidth + origin.X, area.Max.X / texelWidth + origin.X, area.Nearest.X / texelWidth + origin.X,
                size.X, cellX, keepsPlacedCopy, out double left, out double right, out double copyX)
            || !TryGetSpan(origin.Y - area.Max.Y / texelHeight, origin.Y - area.Min.Y / texelHeight, origin.Y - area.Nearest.Y / texelHeight,
                size.Y, cellY, keepsPlacedCopy, out double top, out double bottom, out double copyY))
        {
            repeat = default;
            return false;
        }

        Vector3 centre = placedOrigin
            + texelX * (float)((left + right) * 0.5 - origin.X)
            - texelY * (float)((top + bottom) * 0.5 - origin.Y);
        Vector3 edgeX = texelX * (float)(right - left);
        Vector3 edgeY = texelY * (float)(bottom - top);
        Vector3 normal = Vector3.Cross(texelX, texelY);
        repeat = new LayerRepeat(
            new Matrix(
                edgeX.X, edgeX.Y, edgeX.Z, 0f,
                edgeY.X, edgeY.Y, edgeY.Z, 0f,
                normal.X, normal.Y, normal.Z, 0f,
                centre.X, centre.Y, centre.Z, 1f),
            new Vector2((float)(left - copyX * cellX), (float)(top - copyY * cellY)),
            new Vector2((float)(right - copyX * cellX), (float)(bottom - copyY * cellY)),
            new Vector2((float)cellX, (float)cellY),
            texelX * (float)(copyX * cellX) - texelY * (float)(copyY * cellY));
        return float.IsFinite(centre.X + centre.Y + centre.Z) && float.IsFinite(edgeX.LengthSquared()) && float.IsFinite(edgeY.LengthSquared());
    }

    // The places the quad covers on one axis, and the number of the copy nearest to the camera.
    private static bool TryGetSpan(double visibleFrom, double visibleTo, double nearest, int size, double cell, bool keepsPlacedCopy,
        out double from, out double to, out double copy)
    {
        copy = 0.0;
        if (cell <= 0.0)
        {
            from = 0.0;
            to = size;
            return visibleTo > 0.0 && visibleFrom < size;
        }

        double margin = (visibleTo - visibleFrom) * Margin;
        from = visibleFrom - margin;
        to = visibleTo + margin;
        bool showsPlacedCopy = from < size && to > 0.0;
        copy = keepsPlacedCopy && showsPlacedCopy ? 0.0 : Math.Round((nearest - size * 0.5) / cell);

        // The whole view may be between two copies.
        double first = Math.Floor(from / cell);
        return from - first * cell < size || (first + 1.0) * cell < to;
    }
}
