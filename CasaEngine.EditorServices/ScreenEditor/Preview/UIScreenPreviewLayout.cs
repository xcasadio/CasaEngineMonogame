using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.ScreenEditor.Preview;

/// <summary>
/// Geometry of the screen preview of the editor (ADR-0277): a frame of the chosen window size times the zoom, and the screen
/// drawn in it as the game draws it in a window of that size, at the whole design scale of ADR-0079 when the project declares a
/// design resolution. Pure: no device, no state.
/// </summary>
/// <param name="PreviewWidth">The simulated window width, in screen pixels.</param>
/// <param name="PreviewHeight">The simulated window height, in screen pixels.</param>
/// <param name="Zoom">The zoom of the preview (1 = 100%).</param>
/// <param name="DesignScale">The whole factor the game applies to the screen in that window (1 without a design resolution).</param>
/// <param name="FrameWidth">Width of the frame, in editor pixels: <c>round(PreviewWidth * Zoom)</c>.</param>
/// <param name="FrameHeight">Height of the frame, in editor pixels: <c>round(PreviewHeight * Zoom)</c>.</param>
/// <param name="ScreenWidth">Width of the window in screen design pixels: <c>ceil(PreviewWidth / DesignScale)</c>.</param>
/// <param name="ScreenHeight">Height of the window in screen design pixels: <c>ceil(PreviewHeight / DesignScale)</c>.</param>
public readonly record struct UIScreenPreviewLayout(
    int PreviewWidth,
    int PreviewHeight,
    float Zoom,
    int DesignScale,
    int FrameWidth,
    int FrameHeight,
    int ScreenWidth,
    int ScreenHeight)
{
    /// <summary>The factor from screen design pixels to editor pixels: <see cref="DesignScale"/> times <see cref="Zoom"/>.</summary>
    public float DrawScale => DesignScale * Zoom;

    /// <summary>
    /// The layout of a <paramref name="previewWidth"/> by <paramref name="previewHeight"/> window at <paramref name="zoom"/>, for a
    /// project whose virtual resolution is <paramref name="virtualResolution"/> (null when it has none).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A preview dimension or the zoom is not positive.</exception>
    public static UIScreenPreviewLayout Compute(int previewWidth, int previewHeight, float zoom, VirtualResolutionSettings virtualResolution)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(previewWidth, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(previewHeight, 0);
        if (!(zoom > 0f) || float.IsInfinity(zoom))
        {
            throw new ArgumentOutOfRangeException(nameof(zoom), zoom, "The zoom must be a positive finite number.");
        }

        var design = DesignResolutionOf(virtualResolution);
        int scale = design is { } d
            ? VirtualResolutionLayout.Compute(previewWidth, previewHeight, d.X, d.Y).Scale
            : 1;

        return new UIScreenPreviewLayout(
            previewWidth,
            previewHeight,
            zoom,
            scale,
            Math.Max(1, (int)MathF.Round(previewWidth * zoom, MidpointRounding.AwayFromZero)),
            Math.Max(1, (int)MathF.Round(previewHeight * zoom, MidpointRounding.AwayFromZero)),
            (previewWidth + scale - 1) / scale,
            (previewHeight + scale - 1) / scale);
    }

    /// <summary>
    /// The resolution screens are written at, as the runtime reads it (ADR-0079): only a virtual resolution with <c>ScaleUI</c> and
    /// positive dimensions has one.
    /// </summary>
    public static Point? DesignResolutionOf(VirtualResolutionSettings virtualResolution)
        => virtualResolution is { ScaleUI: true, Width: > 0, Height: > 0 }
            ? new Point(virtualResolution.Width, virtualResolution.Height)
            : null;

    /// <summary>
    /// Where a rectangle laid out without the scale is drawn once scaled by <see cref="DrawScale"/> around <paramref name="pivot"/>
    /// (the top-left corner of the scaled container), both in the same screen space. The result covers every pixel the scaled
    /// rectangle touches.
    /// </summary>
    public Rectangle ToScreen(Rectangle unscaled, Point pivot)
    {
        float s = DrawScale;
        float left = pivot.X + (unscaled.Left - pivot.X) * s;
        float top = pivot.Y + (unscaled.Top - pivot.Y) * s;
        float right = pivot.X + (unscaled.Right - pivot.X) * s;
        float bottom = pivot.Y + (unscaled.Bottom - pivot.Y) * s;
        int x = (int)MathF.Floor(left);
        int y = (int)MathF.Floor(top);
        return new Rectangle(x, y, (int)MathF.Ceiling(right) - x, (int)MathF.Ceiling(bottom) - y);
    }

    /// <summary>A mouse movement in editor pixels, as a whole number of screen design pixels (rounded to nearest, halves away from zero).</summary>
    public int ToDesignDelta(int screenDelta)
        => (int)MathF.Round(screenDelta / DrawScale, MidpointRounding.AwayFromZero);
}
