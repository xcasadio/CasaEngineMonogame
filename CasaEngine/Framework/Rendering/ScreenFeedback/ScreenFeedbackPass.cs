namespace CasaEngine.Framework.Rendering.ScreenFeedback;

/// <summary>
/// Side of the screen feedback pass that <see cref="RenderPipeline"/> reads (ADR-0284): the state of the game and the
/// view the pass targets.
/// </summary>
internal sealed class ScreenFeedbackPass
{
    internal ScreenFeedbackPass(ScreenFeedbackService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        Service = service;
    }

    internal ScreenFeedbackService Service { get; }

    /// <summary>The view the pass targets (the active view), set by the host component.</summary>
    internal RenderView TargetView { get; set; }
}
