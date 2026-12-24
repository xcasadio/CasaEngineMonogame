using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// A screen-space layer of a <see cref="RenderView"/>, drawn by the composition of the view in the order it was registered
/// with (<see cref="RenderView.RegisterScreenLayer"/>, ADR-0391): a higher order draws later, above. The interface of the view
/// is an entry of that order, at <see cref="RenderView.InterfaceOrder"/>; the post-interface overlays
/// (<see cref="IPostUIOverlay"/>) are drawn after every screen-space layer.
/// </summary>
/// <remarks>
/// Implementations draw in the view's current render target and viewport, and leave nothing queued from one frame to the
/// next, like <see cref="IPostUIOverlay"/>.
/// </remarks>
public interface IScreenLayer
{
    /// <summary>
    /// Draws this layer. Called by <see cref="DefaultUICompositionService.ComposeScreen"/> at its order, with the view's render
    /// target and viewport active.
    /// </summary>
    void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame);
}
