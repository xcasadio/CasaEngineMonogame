namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Named orders of the screen-space layers of a view (<see cref="RenderView.RegisterScreenLayer"/>, ADR-0391): a higher order
/// draws later, above. Spaced so that a game can put a layer between two of them. Two layers of the same view should not
/// share an order: the result at an equal order is not guaranteed.
/// </summary>
public static class ScreenLayerOrder
{
    /// <summary>The screen effect veil below the interface: above the scene, under the 2D layer and the interface.</summary>
    public const int Veil = 100;

    /// <summary>The screen-space 2D layer of <c>Renderer2DComponent</c>: above the veil, under the interface.</summary>
    public const int Screen2D = 200;

    /// <summary>The interface of the view (<see cref="RenderView.InterfaceOrder"/> by default).</summary>
    public const int Interface = 1000;
}
