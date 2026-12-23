using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Rendering;

/// <summary>The result of <see cref="VirtualResolutionLayout.Compute"/>.</summary>
public readonly struct VirtualResolutionFit
{
    public VirtualResolutionFit(int scale, Rectangle imageRect, bool coversWindow)
    {
        Scale = scale;
        ImageRect = imageRect;
        CoversWindow = coversWindow;
    }

    /// <summary>Integer factor applied to the virtual resolution.</summary>
    public int Scale { get; }

    /// <summary>Rectangle of the image in window pixels, already cropped by the window.</summary>
    public Rectangle ImageRect { get; }

    /// <summary>True when <see cref="ImageRect"/> is the whole window (no band to clear).</summary>
    public bool CoversWindow { get; }
}

/// <summary>The result of <see cref="VirtualResolutionLayout.ComputeFill"/>.</summary>
public readonly struct VirtualResolutionFill
{
    public VirtualResolutionFill(int scale, Point origin, Point designSize)
    {
        Scale = scale;
        Origin = origin;
        DesignSize = designSize;
    }

    /// <summary>Integer factor from design pixels to view pixels.</summary>
    public int Scale { get; }

    /// <summary>Top-left corner of the screen in view pixels.</summary>
    public Point Origin { get; }

    /// <summary>Size of the screen in design pixels; times <see cref="Scale"/>, it covers the view but for the shared remainder.</summary>
    public Point DesignSize { get; }
}

/// <summary>
/// Integer-fit layout of a virtual resolution inside a window (ADR-0048): the largest whole factor that fits, the scaled
/// image centered, the rest of the window left for black bands. Pure: no device, no state.
/// </summary>
public static class VirtualResolutionLayout
{
    /// <summary>
    /// <c>k = max(1, floor(min(window width / virtual width, window height / virtual height)))</c>; the image is
    /// <c>(virtual width * k) by (virtual height * k)</c>, centered with offsets floored, then cropped by the window (a window
    /// smaller than the image shows its center at factor 1).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A virtual dimension is not positive.</exception>
    public static VirtualResolutionFit Compute(int windowWidth, int windowHeight, int virtualWidth, int virtualHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(virtualWidth, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(virtualHeight, 0);

        int scale = Math.Max(1, Math.Min(windowWidth / virtualWidth, windowHeight / virtualHeight));
        int imageWidth = virtualWidth * scale;
        int imageHeight = virtualHeight * scale;
        var image = new Rectangle(
            FloorHalf(windowWidth - imageWidth),
            FloorHalf(windowHeight - imageHeight),
            imageWidth,
            imageHeight);

        var window = new Rectangle(0, 0, Math.Max(0, windowWidth), Math.Max(0, windowHeight));
        var cropped = Rectangle.Intersect(image, window);

        return new VirtualResolutionFit(scale, cropped, cropped == window);
    }

    /// <summary>
    /// Fits <paramref name="surface"/> and <paramref name="camera"/> to the virtual resolution: the surface takes the
    /// image rectangle; the camera gets a viewport of the size of that (cropped) rectangle and, when it is a
    /// <see cref="Camera2dComponent"/>, <c>Zoom = scale</c>, so it frames exactly the virtual resolution. Call it
    /// AFTER anything that sized the camera to the whole window (<c>World.OnScreenResized</c>).
    /// </summary>
    public static VirtualResolutionFit Apply(
        BackBufferSurface surface,
        CameraComponent camera,
        int windowWidth,
        int windowHeight,
        VirtualResolutionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(settings);

        var fit = Compute(windowWidth, windowHeight, settings.Width, settings.Height);
        surface.ViewportRect = fit.ImageRect;
        camera.OnScreenResized(fit.ImageRect.Width, fit.ImageRect.Height);

        if (camera is Camera2dComponent camera2d)
        {
            camera2d.Zoom = fit.Scale;
        }

        return fit;
    }

    /// <summary>
    /// Where a buffered mode shows its target in the window (ADR-0087), not cropped by the window:
    /// <list type="bullet">
    ///   <item><see cref="VirtualResolutionMode.BufferedIntegerFit"/>: the integer factor of <see cref="Compute"/>, image
    ///   <c>(virtual width * k) by (virtual height * k)</c>;</item>
    ///   <item><see cref="VirtualResolutionMode.BufferedFit"/>: the factor <c>s = min(window width / virtual width,
    ///   window height / virtual height)</c>, image <c>floor(virtual width * s) by floor(virtual height * s)</c>, at least 1
    ///   pixel each way;</item>
    ///   <item><see cref="VirtualResolutionMode.NativeFit"/>: the image of <see cref="VirtualResolutionMode.BufferedFit"/>
    ///   (ADR-0300);</item>
    ///   <item><see cref="VirtualResolutionMode.LayeredIntegerFit"/>: the image of
    ///   <see cref="VirtualResolutionMode.BufferedIntegerFit"/> (ADR-0333).</item>
    /// </list>
    /// In both cases the image is centered with offsets floored, as in <see cref="Compute"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A virtual dimension is not positive.</exception>
    /// <exception cref="ArgumentException"><paramref name="mode"/> is not a buffered mode.</exception>
    public static Rectangle ComputePresentation(
        int windowWidth, int windowHeight, int virtualWidth, int virtualHeight, VirtualResolutionMode mode)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(virtualWidth, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(virtualHeight, 0);

        int imageWidth;
        int imageHeight;
        switch (mode)
        {
            case VirtualResolutionMode.BufferedIntegerFit:
            case VirtualResolutionMode.LayeredIntegerFit:
            {
                int scale = Math.Max(1, Math.Min(windowWidth / virtualWidth, windowHeight / virtualHeight));
                imageWidth = virtualWidth * scale;
                imageHeight = virtualHeight * scale;
                break;
            }

            case VirtualResolutionMode.BufferedFit:
            case VirtualResolutionMode.NativeFit:
            {
                double scale = Math.Min((double)Math.Max(0, windowWidth) / virtualWidth, (double)Math.Max(0, windowHeight) / virtualHeight);
                imageWidth = Math.Max(1, (int)Math.Floor(virtualWidth * scale));
                imageHeight = Math.Max(1, (int)Math.Floor(virtualHeight * scale));
                break;
            }

            default:
                throw new ArgumentException($"'{mode}' is not a buffered virtual resolution mode.", nameof(mode));
        }

        return new Rectangle(FloorHalf(windowWidth - imageWidth), FloorHalf(windowHeight - imageHeight), imageWidth, imageHeight);
    }

    /// <summary>
    /// Where a screen that fills the view goes at the whole factor <paramref name="scale"/> (ADR-0278): its size in design
    /// pixels is <c>floor(view width / k) by floor(view height / k)</c>, and the at most <c>k - 1</c> view pixels left
    /// over on each axis are shared on both sides, the offsets floored as in <see cref="Compute"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not positive.</exception>
    public static VirtualResolutionFill ComputeFill(int viewWidth, int viewHeight, int scale)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(scale, 0);

        int width = Math.Max(0, viewWidth) / scale;
        int height = Math.Max(0, viewHeight) / scale;
        var origin = new Point(FloorHalf(Math.Max(0, viewWidth) - width * scale), FloorHalf(Math.Max(0, viewHeight) - height * scale));
        return new VirtualResolutionFill(scale, origin, new Point(width, height));
    }

    // Floor, not truncation: the offset of a window smaller than the image is negative.
    private static int FloorHalf(int value) => value >> 1;
}
