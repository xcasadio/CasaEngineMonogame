using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Render surface that targets a RenderTarget2D (e.g. for MGUI editor panels).
///
/// v2 improvements:
/// <list type="bullet">
///   <item>
///     Integrates with <see cref="RenderTargetPool.Shared"/> when available —
///     old RTs are returned to the pool instead of being disposed.
///   </item>
///   <item>
///     Debounced resize: if the requested size changes more than once per frame
///     (common during docking operations) the RT is only recreated once per Draw call.
///     Call <see cref="RequestResize"/> from a UI resize handler and
///     <see cref="EnsureSize"/> will apply the pending size on the next render.
///   </item>
/// </list>
/// </summary>
public sealed class RenderTargetSurface : IRenderSurface, IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly SurfaceFormat  _surfaceFormat;
    private readonly DepthFormat    _depthFormat;
    private readonly RenderTargetPool _renderTargetPool;
    private RenderTarget2D         _renderTarget;
    private bool                    _disposed;

    // The size asked for by the owner of the surface. The target may be smaller or larger: the render pipeline holds it
    // at this size times the resolution scale of its view.
    private int  _requestedWidth;
    private int  _requestedHeight;

    // Debounce state
    private int  _pendingWidth;
    private int  _pendingHeight;
    private bool _resizeDirty;

    public bool IsBackBuffer => false;

    public Rectangle ViewportRect => _renderTarget != null
        ? new Rectangle(0, 0, _renderTarget.Width, _renderTarget.Height)
        : Rectangle.Empty;

    public RenderTarget2D RenderTarget => _renderTarget;

    /// <summary>The size last asked for, without the resolution scale of the view that draws into the surface.</summary>
    internal int RequestedWidth => _requestedWidth;

    /// <inheritdoc cref="RequestedWidth"/>
    internal int RequestedHeight => _requestedHeight;

    /// <summary>Direct access to the produced texture (alias of <see cref="RenderTarget"/>).</summary>
    public Texture2D Texture => _renderTarget;

    public RenderTargetSurface(
        GraphicsDevice graphicsDevice,
        int            width,
        int            height,
        SurfaceFormat  surfaceFormat = SurfaceFormat.Color,
        DepthFormat    depthFormat   = DepthFormat.Depth24Stencil8,
        RenderTargetPool renderTargetPool = null)
    {
        _graphicsDevice = graphicsDevice;
        _surfaceFormat  = surfaceFormat;
        _depthFormat    = depthFormat;
        _renderTargetPool = renderTargetPool;
        _requestedWidth = Math.Max(1, width);
        _requestedHeight = Math.Max(1, height);
        CreateTarget(width, height);
    }

    // ---- Resize API ----

    /// <summary>
    /// Schedules a resize to be applied on the next call to <see cref="EnsureSize"/>.
    /// Safe to call many times per frame (e.g. from a WPF SizeChanged handler) —
    /// the RT is only recreated once when <see cref="EnsureSize"/> is invoked.
    /// Asking again for the size already asked for does nothing, so a target the render pipeline holds at a resolution
    /// scale is left as it is.
    /// </summary>
    public void RequestResize(int width, int height)
    {
        int w = Math.Max(1, width);
        int h = Math.Max(1, height);

        if (w == _requestedWidth && h == _requestedHeight && _renderTarget != null)
        {
            return;
        }

        _requestedWidth  = w;
        _requestedHeight = h;
        SetPendingSize(w, h);
    }

    /// <summary>
    /// Gives the target the size of the requested size times the resolution scale of a view; the requested size stays.
    /// </summary>
    internal void ResizeTargetForScale(int width, int height)
    {
        SetPendingSize(Math.Max(1, width), Math.Max(1, height));
        ApplyPendingResize();
    }

    /// <summary>
    /// Gives the target the size passed, which becomes the requested size, even when it was already the requested size and a
    /// view with a resolution scale had left the target smaller or larger. Recreates the texture only if dimensions
    /// actually change.
    /// </summary>
    public void EnsureSize(int width, int height)
    {
        // Merge an explicit call with any pending debounced resize
        RequestResize(width, height);
        SetPendingSize(_requestedWidth, _requestedHeight);
        ApplyPendingResize();
    }

    /// <summary>
    /// Applies a pending debounced resize if one is queued.
    /// Called automatically at the start of <see cref="Apply"/> so the RT is always
    /// up-to-date before a new render pass begins.
    /// </summary>
    public void ApplyPendingResize()
    {
        if (!_resizeDirty)
        {
            return;
        }

        _resizeDirty = false;
        ReplaceTarget(_pendingWidth, _pendingHeight);
    }

    // ---- IRenderSurface ----

    /// <inheritdoc/>
    public void Apply(GraphicsDevice graphicsDevice)
    {
        // Consume any pending debounced resize before rendering into the RT
        ApplyPendingResize();

        graphicsDevice.SetRenderTarget(_renderTarget);
        graphicsDevice.Viewport = new Viewport(0, 0, _renderTarget!.Width, _renderTarget.Height);
    }

    /// <inheritdoc/>
    public void Restore(GraphicsDevice graphicsDevice)
    {
        // Restore the backbuffer and full-screen viewport
        graphicsDevice.SetRenderTarget(null);
        var pp = graphicsDevice.PresentationParameters;
        graphicsDevice.Viewport = new Viewport(0, 0, pp.BackBufferWidth, pp.BackBufferHeight);
    }

    // ---- Private helpers ----

    private void SetPendingSize(int width, int height)
    {
        _pendingWidth  = width;
        _pendingHeight = height;
        _resizeDirty   = _renderTarget == null || _renderTarget.Width != width || _renderTarget.Height != height;
    }

    private void CreateTarget(int width, int height)
    {
        var pool = RenderTargetPool.Resolve(_renderTargetPool);
        if (pool != null)
        {
            _renderTarget = pool.Acquire(
                Math.Max(1, width), Math.Max(1, height),
                _surfaceFormat, _depthFormat);
        }
        else
        {
            _renderTarget = new RenderTarget2D(
                _graphicsDevice,
                Math.Max(1, width),
                Math.Max(1, height),
                false,
                _surfaceFormat,
                _depthFormat,
                0,
                RenderTargetUsage.PreserveContents);
        }
    }

    private void ReplaceTarget(int width, int height)
    {
        var pool = RenderTargetPool.Resolve(_renderTargetPool);
        if (_renderTarget != null)
        {
            if (pool != null)
            {
                pool.Release(_renderTarget);
            }
            else
            {
                _renderTarget.Dispose();
            }

            _renderTarget = null;
        }

        CreateTarget(width, height);
    }

    // ---- IDisposable ----

    public void Dispose()
    {
        if (!_disposed)
        {
            var pool = RenderTargetPool.Resolve(_renderTargetPool);
            if (_renderTarget != null)
            {
                if (pool != null)
                {
                    pool.Release(_renderTarget);
                }
                else
                {
                    _renderTarget.Dispose();
                }

                _renderTarget = null;
            }

            _disposed = true;
        }
    }
}
