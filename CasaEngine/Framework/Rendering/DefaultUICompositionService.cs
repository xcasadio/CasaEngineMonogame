using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Default UI composition service: draws the screen-space layers of the view in their order, its hosted UI runtime at
/// <see cref="RenderView.InterfaceOrder"/> among them, then any post-UI overlays registered on the view (ADR-0391; D2,
/// screen-effect-above-ui-tasks.md T1.1).
/// </summary>
public sealed class DefaultUICompositionService : IUICompositionService
{
    public static readonly DefaultUICompositionService Instance = new();

    public void Compose(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
    {
        ComposeScreen(graphicsDevice, view, in frame);
    }

    /// <summary>
    /// Draws the screen-space layers of <paramref name="view"/> below its <see cref="RenderView.InterfaceOrder"/>, then its
    /// interface (<see cref="RenderView.UIView"/>), then its other screen-space layers, then its post-interface overlays
    /// (ADR-0391). A composition service provided by the host calls this instead of drawing the interface itself, or the
    /// screen-space layers of the view are not drawn.
    /// </summary>
    public static void ComposeScreen(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
    {
        var layers = view.ScreenLayers;
        var interfaceOrder = view.InterfaceOrder;
        var index = 0;
        while (index < layers.Count && view.GetScreenLayerOrder(index) < interfaceOrder)
        {
            layers[index].Draw(graphicsDevice, view, in frame);
            index++;
        }

        // The debug tools hide the interface of the game (ADR-0508); their own menu is not drawn here.
        if (frame.DebugState is not { HideInterface: true })
        {
            view.UIView?.Draw(in frame);
        }

        for (; index < layers.Count; index++)
        {
            layers[index].Draw(graphicsDevice, view, in frame);
        }

        var overlays = view.PostUIOverlays;
        for (var i = 0; i < overlays.Count; i++)
        {
            overlays[i].Draw(graphicsDevice, view, in frame);
        }
    }
}