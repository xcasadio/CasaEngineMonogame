using CasaEngine.Framework.Configuration.Project;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Shows a view rendered into a target of its virtual size (ADR-0087). The whole back buffer is cleared to black, then
/// the target is drawn into <see cref="PresentedRect"/>: at an integer factor with point sampling
/// (<see cref="VirtualResolutionMode.BufferedIntegerFit"/>), or at a free factor with linear sampling
/// (<see cref="VirtualResolutionMode.BufferedFit"/>). With <see cref="VirtualResolutionMode.NativeFit"/> (ADR-0300) the
/// target has the size of <see cref="PresentedRect"/>, follows it in <see cref="Resize"/>, and is copied 1:1.
/// With <see cref="VirtualResolutionMode.LayeredIntegerFit"/> (ADR-0333) the target is the native target of a view in two
/// resolutions: it has the size of <see cref="PresentedRect"/> at the whole factor of
/// <see cref="VirtualResolutionMode.BufferedIntegerFit"/>, follows it, and is copied 1:1; the presenter also owns the
/// <see cref="LayeredTargets"/> of the virtual size the 2D layers are drawn into.
/// <para>
/// The presenter owns the surface it is given and the sprite batch it draws with: <see cref="Dispose"/> releases both.
/// The default view creates one and releases it when the view is removed. Presenting allocates nothing: the rectangle
/// changes only in <see cref="Resize"/>, and the sprite batch is created on the first frame.
/// </para>
/// </summary>
public sealed class VirtualResolutionPresenter : IViewPresenter, IDisposable
{
    private readonly IRenderSurface _ownedSurface;
    private SpriteBatch _spriteBatch;

    /// <param name="ownedSurface">The target surface the view renders into; released by <see cref="Dispose"/>. May be null in tests.</param>
    /// <param name="mode">A buffered mode.</param>
    /// <param name="virtualWidth">Width of the virtual size (of the target, except with <see cref="VirtualResolutionMode.NativeFit"/>).</param>
    /// <param name="virtualHeight">Height of the virtual size (of the target, except with <see cref="VirtualResolutionMode.NativeFit"/>).</param>
    /// <param name="windowWidth">Current window width.</param>
    /// <param name="windowHeight">Current window height.</param>
    public VirtualResolutionPresenter(
        IRenderSurface ownedSurface, VirtualResolutionMode mode, int virtualWidth, int virtualHeight, int windowWidth, int windowHeight)
        : this(ownedSurface, mode, virtualWidth, virtualHeight, windowWidth, windowHeight, null)
    {
    }

    /// <param name="ownedSurface">The target surface the view renders into; released by <see cref="Dispose"/>. May be null in tests.</param>
    /// <param name="mode">A buffered mode.</param>
    /// <param name="virtualWidth">Width of the virtual size.</param>
    /// <param name="virtualHeight">Height of the virtual size.</param>
    /// <param name="windowWidth">Current window width.</param>
    /// <param name="windowHeight">Current window height.</param>
    /// <param name="layeredTargets">
    /// The targets of the virtual size of a <see cref="VirtualResolutionMode.LayeredIntegerFit"/> view (ADR-0333), of that size;
    /// released by <see cref="Dispose"/>. Null for any other mode, and may be null in tests.
    /// </param>
    public VirtualResolutionPresenter(
        IRenderSurface ownedSurface, VirtualResolutionMode mode, int virtualWidth, int virtualHeight, int windowWidth, int windowHeight,
        LayeredViewTargets layeredTargets)
    {
        if (!mode.IsBuffered())
        {
            throw new ArgumentException($"'{mode}' is not a buffered virtual resolution mode.", nameof(mode));
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(virtualWidth, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(virtualHeight, 0);

        if (layeredTargets != null && mode != VirtualResolutionMode.LayeredIntegerFit)
        {
            throw new ArgumentException($"Layered targets are used by the mode '{VirtualResolutionMode.LayeredIntegerFit}' only, not '{mode}'.", nameof(layeredTargets));
        }

        if (layeredTargets != null && (layeredTargets.Width != virtualWidth || layeredTargets.Height != virtualHeight))
        {
            throw new ArgumentException(
                $"The layered targets are {layeredTargets.Width}x{layeredTargets.Height}, not the virtual size {virtualWidth}x{virtualHeight}.",
                nameof(layeredTargets));
        }

        _ownedSurface = ownedSurface;
        LayeredTargets = layeredTargets;
        Mode = mode;
        VirtualWidth = virtualWidth;
        VirtualHeight = virtualHeight;
        Resize(windowWidth, windowHeight);
    }

    public VirtualResolutionMode Mode { get; }

    public int VirtualWidth { get; }

    public int VirtualHeight { get; }

    /// <summary>Where the target is drawn, in window pixels, not cropped by the window.</summary>
    public Rectangle PresentedRect { get; private set; }

    /// <summary>
    /// Width of the target: the virtual width, or the presented width with <see cref="VirtualResolutionMode.NativeFit"/>
    /// (ADR-0300) and <see cref="VirtualResolutionMode.LayeredIntegerFit"/> (ADR-0333).
    /// </summary>
    public int TargetWidth => HasNativeTarget ? PresentedRect.Width : VirtualWidth;

    /// <summary>
    /// Height of the target: the virtual height, or the presented height with <see cref="VirtualResolutionMode.NativeFit"/>
    /// (ADR-0300) and <see cref="VirtualResolutionMode.LayeredIntegerFit"/> (ADR-0333).
    /// </summary>
    public int TargetHeight => HasNativeTarget ? PresentedRect.Height : VirtualHeight;

    /// <summary>
    /// The whole factor from virtual pixels to native pixels of a <see cref="VirtualResolutionMode.LayeredIntegerFit"/> view
    /// (ADR-0333): <see cref="PresentedRect"/> is exactly <c>k * virtual width</c> by <c>k * virtual height</c>. 1 for any other mode.
    /// </summary>
    public int LayeredScale => Mode == VirtualResolutionMode.LayeredIntegerFit ? PresentedRect.Width / VirtualWidth : 1;

    /// <summary>
    /// The targets of the virtual size the 2D layers of a <see cref="VirtualResolutionMode.LayeredIntegerFit"/> view are drawn
    /// into (ADR-0333), owned by this presenter; null for any other mode.
    /// </summary>
    public LayeredViewTargets LayeredTargets { get; }

    private bool HasNativeTarget => Mode is VirtualResolutionMode.NativeFit or VirtualResolutionMode.LayeredIntegerFit;

    public bool IsDisposed { get; private set; }

    /// <summary>
    /// Recomputes <see cref="PresentedRect"/> for a new window size. With <see cref="VirtualResolutionMode.NativeFit"/> and
    /// <see cref="VirtualResolutionMode.LayeredIntegerFit"/> the owned target is resized to it at once (ADR-0300, ADR-0333), so
    /// the view's rectangle and its screens' bounds follow; the layered targets keep the virtual size.
    /// </summary>
    public void Resize(int windowWidth, int windowHeight)
    {
        PresentedRect = VirtualResolutionLayout.ComputePresentation(windowWidth, windowHeight, VirtualWidth, VirtualHeight, Mode);
        if (HasNativeTarget && _ownedSurface is RenderTargetSurface target)
        {
            target.EnsureSize(TargetWidth, TargetHeight);
        }
    }

    /// <summary>
    /// The position in the target of a window position: <c>(window - origin) * target size / presented size</c>, exact
    /// (the virtual position for <see cref="VirtualResolutionMode.BufferedIntegerFit"/> and
    /// <see cref="VirtualResolutionMode.BufferedFit"/>, the window position less the origin for
    /// <see cref="VirtualResolutionMode.NativeFit"/> and <see cref="VirtualResolutionMode.LayeredIntegerFit"/>). The single conversion the view manager, the input router and the UI
    /// host use for a buffered view (ADR-0087, ADR-0300).
    /// </summary>
    public Vector2 WindowToVirtual(Vector2 windowPosition)
    {
        var rect = PresentedRect;
        return new Vector2(
            (windowPosition.X - rect.X) * TargetWidth / rect.Width,
            (windowPosition.Y - rect.Y) * TargetHeight / rect.Height);
    }

    /// <summary>The virtual pixel under a window pixel, rounded down (a point left of or above the image is negative).</summary>
    public Point WindowToVirtualPixel(Point windowPoint)
    {
        var position = WindowToVirtual(new Vector2(windowPoint.X, windowPoint.Y));
        return new Point((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y));
    }

    /// <inheritdoc/>
    public void Present(GraphicsDevice graphicsDevice, RenderView view)
    {
        var texture = view.Surface?.RenderTarget;
        if (IsDisposed || texture == null)
        {
            return;
        }

        _spriteBatch ??= new SpriteBatch(graphicsDevice);

        // Every state changed here is put back: the pipeline expects the state it left.
        var previousViewport = graphicsDevice.Viewport;
        var previousBlend = graphicsDevice.BlendState;
        var previousDepthStencil = graphicsDevice.DepthStencilState;
        var previousRasterizer = graphicsDevice.RasterizerState;
        var previousSampler = graphicsDevice.SamplerStates[0];

        // GraphicsDevice.Clear is not guaranteed to ignore the viewport: clear the whole back buffer explicitly.
        var presentation = graphicsDevice.PresentationParameters;
        graphicsDevice.Viewport = new Viewport(0, 0, presentation.BackBufferWidth, presentation.BackBufferHeight);
        graphicsDevice.Clear(Color.Black);

        // NativeFit and LayeredIntegerFit copy their target 1:1: point sampling keeps every pixel as drawn.
        var sampler = Mode is VirtualResolutionMode.BufferedIntegerFit or VirtualResolutionMode.NativeFit or VirtualResolutionMode.LayeredIntegerFit
            ? SamplerState.PointClamp
            : SamplerState.LinearClamp;
        _spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, sampler, DepthStencilState.None, RasterizerState.CullNone);
        _spriteBatch.Draw(texture, PresentedRect, Color.White);
        _spriteBatch.End();

        graphicsDevice.Viewport = previousViewport;
        graphicsDevice.BlendState = previousBlend;
        graphicsDevice.DepthStencilState = previousDepthStencil;
        graphicsDevice.RasterizerState = previousRasterizer;
        graphicsDevice.SamplerStates[0] = previousSampler;
    }

    /// <summary>Releases the owned surface, the layered targets and the sprite batch. Safe to call twice.</summary>
    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;
        _spriteBatch?.Dispose();
        _spriteBatch = null;
        (_ownedSurface as IDisposable)?.Dispose();
        LayeredTargets?.Dispose();
    }
}
