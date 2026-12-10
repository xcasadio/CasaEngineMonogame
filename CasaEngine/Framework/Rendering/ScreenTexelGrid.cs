using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// The grid on which a sprite drawn with the screen texel snap (ADR-0301) picks its texels: the screen position, in pixels of
/// the viewport from its top-left corner, of the top-left corner of the first texel of the source rectangle, and the size of
/// one texel on the screen. The values are rounded to a fixed grid (<see cref="OriginStep"/>, <see cref="TexelSizeStep"/>), so
/// that two sprites whose exact grids are equal but are computed through different matrices get the same values, and so
/// pick the same texel at every pixel.
/// The steps are coarse on purpose: the world matrices of the scene are single precision, so two layers that should share a
/// grid get origins that differ by a few hundredths of a pixel when the camera stands far from the origin of the world (0.04
/// pixel at 5000 units, measured by <c>ScreenTexelSnapGpuTests</c>). An origin rounded to a quarter of a pixel moves the picture
/// by at most an eighth of a pixel. Limit: two layers whose exact origin lies within that error of the middle of a step
/// may still round apart.
/// </summary>
internal static class ScreenTexelGrid
{
    /// <summary>The origin is rounded to this fraction of a pixel.</summary>
    internal const double OriginStep = 1.0 / 4.0;

    /// <summary>
    /// The size of a texel is rounded to this fraction of a pixel. The size is a difference of two projections of the same
    /// matrix, so the error of its translation cancels out; what remains is far below this step.
    /// </summary>
    internal const double TexelSizeStep = 1.0 / 1024.0;

    /// <summary>
    /// Largest distance, in pixels, between a projected corner and the place an axis-aligned, evenly scaled grid gives it.
    /// Beyond it the sprite is rotated about the view axis, tilted or bent by the perspective, and has no screen grid.
    /// </summary>
    internal const double Tolerance = 1.0 / 64.0;

    /// <summary>
    /// Computes the grid of a sprite entry. <paramref name="world"/> is the world matrix of the entry, whose unit quad,
    /// from (-0.5, -0.5) to (0.5, 0.5) with y up, holds the source rectangle of <paramref name="sourceWidth"/> by
    /// <paramref name="sourceHeight"/> texels, its top-left texel at the local corner (-0.5, 0.5).
    /// </summary>
    /// <returns>False when the projected quad is not an axis-aligned rectangle with a constant texel size, when a corner
    /// lies behind the camera, or when the sizes are not positive: the entry then has no screen grid.</returns>
    internal static bool TryCompute(in Matrix world, in Matrix viewProjection, int viewportWidth, int viewportHeight,
        int sourceWidth, int sourceHeight, out Vector2 origin, out Vector2 texelSize)
    {
        origin = default;
        texelSize = default;
        if (viewportWidth <= 0 || viewportHeight <= 0 || sourceWidth <= 0 || sourceHeight <= 0)
        {
            return false;
        }

        var transform = world * viewProjection;
        if (!TryProject(in transform, -0.5, 0.5, viewportWidth, viewportHeight, out var x0, out var y0)
            || !TryProject(in transform, -0.5 + 1.0 / sourceWidth, 0.5, viewportWidth, viewportHeight, out var xu, out var yu)
            || !TryProject(in transform, -0.5, 0.5 - 1.0 / sourceHeight, viewportWidth, viewportHeight, out var xv, out var yv)
            || !TryProject(in transform, 0.5, -0.5, viewportWidth, viewportHeight, out var x1, out var y1))
        {
            return false;
        }

        var sizeX = xu - x0;
        var sizeY = yv - y0;
        if (Math.Abs(sizeX) < TexelSizeStep || Math.Abs(sizeY) < TexelSizeStep)
        {
            return false;
        }

        // One texel along u moves only x, one along v only y, and the far corner is where a constant texel size puts it.
        if (Math.Abs(yu - y0) > Tolerance || Math.Abs(xv - x0) > Tolerance
            || Math.Abs(x0 + sizeX * sourceWidth - x1) > Tolerance || Math.Abs(y0 + sizeY * sourceHeight - y1) > Tolerance)
        {
            return false;
        }

        origin = new Vector2((float)RoundTo(x0, OriginStep), (float)RoundTo(y0, OriginStep));
        texelSize = new Vector2((float)RoundTo(sizeX, TexelSizeStep), (float)RoundTo(sizeY, TexelSizeStep));
        return true;
    }

    private static bool TryProject(in Matrix m, double x, double y, int viewportWidth, int viewportHeight,
        out double screenX, out double screenY)
    {
        // Row vector (x, y, 0, 1) times the matrix, in double precision.
        var clipX = x * m.M11 + y * m.M21 + m.M41;
        var clipY = x * m.M12 + y * m.M22 + m.M42;
        var clipW = x * m.M14 + y * m.M24 + m.M44;
        if (clipW <= 1e-9)
        {
            screenX = 0;
            screenY = 0;
            return false;
        }

        screenX = (clipX / clipW + 1.0) * 0.5 * viewportWidth;
        screenY = (1.0 - clipY / clipW) * 0.5 * viewportHeight;
        return true;
    }

    private static double RoundTo(double value, double step)
    {
        return Math.Round(value / step, MidpointRounding.AwayFromZero) * step;
    }
}
