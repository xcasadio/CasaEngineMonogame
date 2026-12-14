namespace CasaEngine.Framework.Rendering.ScreenFeedback;

/// <summary>
/// The image the screen feedback pass reads and rewrites (ADR-0294).
/// </summary>
public enum ScreenFeedbackScope
{
    /// <summary>
    /// The image of the target view, at the size of its rectangle (ADR-0288, ADR-0289). The default: for a buffered
    /// virtual resolution view the pass works at the virtual size and the presenter's black bands stay black.
    /// </summary>
    View,

    /// <summary>
    /// The whole window, as the presenter produces it (the scaled image and the bands around it), at the size of the back
    /// buffer. Applies to a view drawn into its own target and shown by a <see cref="VirtualResolutionPresenter"/>; on any
    /// other view it behaves as <see cref="View"/>.
    /// </summary>
    Window,
}
