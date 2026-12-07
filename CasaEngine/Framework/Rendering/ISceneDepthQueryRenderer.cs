namespace CasaEngine.Framework.Rendering;

/// <summary>
/// A renderer that measures the depth buffer of the scene with GPU queries (the occlusion of a lens flare, ADR-0262). The
/// measure needs the depth of the scene, which in the linear HDR pipeline lives in the HDR target, bound only during the
/// scene phase, while an <see cref="IPostTonemapRenderer"/> is flushed after the tone curve, when it is no longer bound.
/// <see cref="DefaultViewPipeline.FlushRenderers"/> therefore calls <see cref="QuerySceneDepth"/>, at the slot the renderer
/// would have been flushed at, in place of the flush of such a renderer it skips. In the legacy pipeline the flush runs at
/// that slot with the scene depth bound, and the renderer measures there before it draws.
/// </summary>
public interface ISceneDepthQueryRenderer
{
    /// <summary>
    /// Issues the queries of the view, with the depth buffer of the scene bound and the viewport of the view set. It draws
    /// nothing visible and restores every device state it changes.
    /// </summary>
    void QuerySceneDepth(RenderView view, in RenderFrame frame);
}
