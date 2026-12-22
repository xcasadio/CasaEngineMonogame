namespace CasaEngine.Framework.Configuration.Project;

/// <summary>How a virtual resolution is scaled into the window (ADR-0048, ADR-0087).</summary>
public enum VirtualResolutionMode
{
    /// <summary>
    /// Drawn straight into the window at the largest whole factor that fits, the image centered, the rest of the
    /// window black (ADR-0048).
    /// </summary>
    IntegerFit,

    /// <summary>
    /// Rendered into a target of the virtual size, then shown at the largest whole factor that fits with point
    /// sampling, the image centered, the rest of the window black (ADR-0087).
    /// </summary>
    BufferedIntegerFit,

    /// <summary>
    /// Rendered into a target of the virtual size, then shown at the largest factor, whole or not, that fits while
    /// keeping the aspect ratio, with linear sampling, the image centered, the rest of the window black (ADR-0087).
    /// </summary>
    BufferedFit,

    /// <summary>
    /// Shown where <see cref="BufferedFit"/> shows its image (the aspect ratio of the virtual size, the largest factor
    /// that fits, black bands), but rendered into a target of the size of that image in window pixels, which follows the
    /// window, then copied 1:1: the scene is drawn at the native resolution (ADR-0300).
    /// </summary>
    NativeFit,

    /// <summary>
    /// Shown where <see cref="BufferedIntegerFit"/> shows its image (the largest whole factor that fits, black bands), but
    /// drawn in two resolutions (ADR-0333): the 2D layers into a target of the virtual size, enlarged with point sampling
    /// into a target of the presented size, which follows the window, and the 3D passes straight into that native target
    /// with the same projection. Accepted in a <c>.world</c> only, with a perspective camera and the legacy colour pipeline.
    /// </summary>
    LayeredIntegerFit,
}

/// <summary>Helpers on <see cref="VirtualResolutionMode"/>.</summary>
public static class VirtualResolutionModeExtensions
{
    /// <summary>
    /// True for the modes that render into a target before showing it (ADR-0087): of the virtual size, or of the
    /// presented size for <see cref="VirtualResolutionMode.NativeFit"/> (ADR-0300) and
    /// <see cref="VirtualResolutionMode.LayeredIntegerFit"/> (ADR-0333).
    /// </summary>
    public static bool IsBuffered(this VirtualResolutionMode mode)
        => mode is VirtualResolutionMode.BufferedIntegerFit or VirtualResolutionMode.BufferedFit or VirtualResolutionMode.NativeFit
            or VirtualResolutionMode.LayeredIntegerFit;
}

/// <summary>
/// A fixed logical resolution the runtime fits into the window (ADR-0048). Declared by
/// <see cref="ProjectSettings.VirtualResolution"/>; a project without it keeps the full-window view.
/// </summary>
public sealed class VirtualResolutionSettings
{
    public int Width { get; set; }

    public int Height { get; set; }

    public VirtualResolutionMode Mode { get; set; } = VirtualResolutionMode.IntegerFit;

    /// <summary>
    /// True when the data-driven screens are authored at this resolution and follow its integer factor (ADR-0079).
    /// Optional in the project file, and written back only when true.
    /// </summary>
    public bool ScaleUI { get; set; }
}
