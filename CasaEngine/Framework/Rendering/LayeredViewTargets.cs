using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// The two targets of the virtual size a view of <see cref="Configuration.Project.VirtualResolutionMode.LayeredIntegerFit"/>
/// draws its 2D layers into (ADR-0333): <see cref="Color"/> receives their colour, <see cref="Depth"/> the window depth of
/// the entries that write depth, cleared to 1 (far). Each has its own <c>Depth24</c> buffer, so the nearest entry wins in both.
/// Their size is fixed; the <see cref="VirtualResolutionPresenter"/> of the view owns them and releases them.
/// </summary>
public sealed class LayeredViewTargets : IDisposable
{
    public LayeredViewTargets(GraphicsDevice graphicsDevice, int virtualWidth, int virtualHeight)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(virtualWidth, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(virtualHeight, 0);

        // The colour target is bound again after the depth pass, for the blended entries: it keeps its contents and its depth.
        Color = new RenderTarget2D(graphicsDevice, virtualWidth, virtualHeight, false, SurfaceFormat.Color, DepthFormat.Depth24, 0,
            RenderTargetUsage.PreserveContents);
        Depth = new RenderTarget2D(graphicsDevice, virtualWidth, virtualHeight, false, SurfaceFormat.Single, DepthFormat.Depth24);
    }

    /// <summary>Colour of the 2D layers, at the virtual size.</summary>
    public RenderTarget2D Color { get; }

    /// <summary>Window depth of the depth-writing 2D entries, at the virtual size, in the red channel; 1 where none is drawn.</summary>
    public RenderTarget2D Depth { get; }

    public int Width => Color.Width;

    public int Height => Color.Height;

    public bool IsDisposed { get; private set; }

    /// <summary>Releases both targets. Safe to call twice.</summary>
    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;
        Color.Dispose();
        Depth.Dispose();
    }
}
