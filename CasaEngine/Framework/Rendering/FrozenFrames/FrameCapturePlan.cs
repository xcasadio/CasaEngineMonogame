namespace CasaEngine.Framework.Rendering.FrozenFrames;

/// <summary>Decision of <see cref="FrameCapturePlanner.Plan"/> (E19.TR-4a, D-TR4A-7).</summary>
/// <param name="UseSceneRt">Draw the view through the scene render target.</param>
/// <param name="CopyRetainedFrameToCapture">Copy the retained frame to the captured image before clearing.</param>
/// <param name="CaptureUnavailable">The waiting request fails (once).</param>
/// <param name="RetainThisFrame">The frame of this view is drawn into the retained target (and kept).</param>
/// <param name="ScreenFeedbackEligible">The view can take the screen feedback pass: it is drawn through the scene target (ADR-0284), or it is drawn into the render target of its own surface (<paramref name="ScreenFeedbackOnSurface"/>).</param>
/// <param name="ScreenFeedbackOnSurface">The pass runs on the render target of the surface of the view, which is not forced to the scene target (ADR-0285).</param>
internal readonly record struct FrameCapturePlan(
    bool UseSceneRt,
    bool CopyRetainedFrameToCapture,
    bool CaptureUnavailable,
    bool RetainThisFrame,
    bool ScreenFeedbackEligible = false,
    bool ScreenFeedbackOnSurface = false);
