namespace CasaEngine.Framework.Rendering.FrozenFrames;

/// <summary>
/// Pure drawing decision of the frozen frame, provable without a GPU (E19.TR-4a, D-TR4A-7).
/// </summary>
internal static class FrameCapturePlanner
{
    internal static FrameCapturePlan Plan(in FrameCaptureInputs inputs)
    {
        // The rule of RenderPipeline.Render before the frozen frame: shadows on a cleared back-buffer view.
        var oldRule = inputs.ShadowsEnabled
            && inputs.ClearColorBuffer
            && inputs.InitialTargetIsBackBuffer
            && inputs.SurfaceIsBackBuffer;

        // The retention: the target view, a cleared back-buffer view of non-empty rectangle, option on.
        var retain = inputs.RetentionEnabled
            && inputs.IsTargetView
            && inputs.ClearColorBuffer
            && inputs.InitialTargetIsBackBuffer
            && inputs.SurfaceIsBackBuffer
            && !inputs.ViewRectangleIsEmpty;

        // The screen feedback pass (ADR-0288) needs the scene target, under the same conditions as the retention:
        // anywhere else, forcing it would clear a view that keeps its colour or take a path no surface ever took.
        var feedback = inputs.ScreenFeedbackActive
            && inputs.IsTargetView
            && inputs.ClearColorBuffer
            && inputs.InitialTargetIsBackBuffer
            && inputs.SurfaceIsBackBuffer
            && !inputs.ViewRectangleIsEmpty;

        // The second case (ADR-0289): a view drawn into the render target of its own surface (a buffered virtual resolution view)
        // takes the pass on that target. The initial target does not matter, the view sets its own, and the scene target is not
        // forced. The retention never applies here, it needs the back buffer.
        var onSurface = inputs.ScreenFeedbackActive
            && inputs.IsTargetView
            && inputs.ClearColorBuffer
            && !inputs.SurfaceIsBackBuffer
            && inputs.SurfaceHasRenderTarget
            && !inputs.ViewRectangleIsEmpty;

        var copy = false;
        var unavailable = false;
        if (inputs.CaptureRequested && inputs.IsTargetView)
        {
            if (retain && inputs.RetainedFrameValid)
            {
                copy = true;
            }
            else
            {
                unavailable = true;
            }
        }

        return new FrameCapturePlan(oldRule || retain || feedback, copy, unavailable, retain, feedback || onSurface, onSurface);
    }
}
