namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Named orders of <see cref="RenderView.RegisterPostUIOverlay"/>: lower draws first, then
/// registration order (E19.TR-4a, D-TR4A-4).
/// </summary>
public static class PostUIOverlayOrder
{
    /// <summary>The frozen frame is always below the screen effect veil.</summary>
    public const int FrozenFrame = -100;

    /// <summary>A screen transition made of the kept image draws over the frozen frame and under the screen effect veil.</summary>
    public const int ScreenTransition = -50;

    /// <summary>A screen transition that frames the live view draws over the veil, which belongs to that view.</summary>
    public const int ScreenTransitionFrame = 50;

    /// <summary>The order of every overlay registered without one.</summary>
    public const int Default = 0;
}
