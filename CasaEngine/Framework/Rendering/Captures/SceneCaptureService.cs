using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Captures;

/// <summary>
/// Takes the requested images of a scene before the views are drawn, once each, and owns the life of their targets (ADR-0413).
/// Held and served by <see cref="RenderPipeline"/>. The targets come from <see cref="RenderTargetPool.Shared"/>; a target given
/// back and left unused is freed by the rule of the HDR targets (<see cref="HdrTargetEviction"/>), on counters of its own.
/// </summary>
internal sealed class SceneCaptureService : IDisposable
{
    private readonly SceneCapturePass _pass;
    private readonly List<SceneCapture> _captures = new();

    // Render index of the last use of each target key given back to the pool.
    private readonly Dictionary<(int, int, SurfaceFormat, DepthFormat), long> _lastUsedRender = new();
    private readonly List<(int, int, SurfaceFormat, DepthFormat)> _staleKeys = new();
    private readonly List<((int, int, SurfaceFormat, DepthFormat) Key, int Disposed)> _releasedTargets = new();

    // Format of the images in linear light; falls back like the HDR scene target, down to an image in display colours.
    private SurfaceFormat _linearFormat = SurfaceFormat.HalfVector4;
    private long _renderIndex;

    /// <summary>Test seam: the content of a target is never lost on this back end.</summary>
    internal Func<RenderTarget2D, bool> ContentLostProbe;

    public SceneCaptureService(SceneCapturePass pass)
    {
        _pass = pass;
    }

    /// <summary>Number of images taken since the start, retaken ones included.</summary>
    internal int TakenCount { get; private set; }

    /// <summary>Number of unused targets disposed since the start.</summary>
    internal int TargetDisposalCount { get; private set; }

    /// <summary>
    /// Asks for an image. It is taken by the next render that draws the world of <paramref name="description"/>; an image of the
    /// camera of the view waits until its source view is drawn itself, so that both show the same instant.
    /// </summary>
    /// <param name="isDue">
    /// Asked at every render while the image waits, inside the render scope: false makes it wait more. The requester uses it to have
    /// the image taken in the render that first draws the step it belongs to. Null: due at once.
    /// </param>
    public SceneCapture Request(SceneCaptureDescription description, Func<bool> isDue = null)
    {
        ArgumentNullException.ThrowIfNull(description);
        var capture = new SceneCapture(description, isDue);
        _captures.Add(capture);
        return capture;
    }

    /// <summary>Gives an image back, or cancels it when it was not taken yet. Does nothing the second time.</summary>
    public void Release(SceneCapture capture)
    {
        ArgumentNullException.ThrowIfNull(capture);
        if (_captures.Remove(capture))
        {
            ReleaseTarget(capture);
        }

        capture.State = SceneCaptureState.Released;
    }

    /// <summary>
    /// Takes the images that wait and frees the targets no longer used. Called once per render, outside any view. Allocates
    /// nothing when no image waits.
    /// </summary>
    /// <param name="views">The views of this render.</param>
    /// <param name="redrawnViews">Those among them that this render draws: a throttled view or a view on demand can skip it.</param>
    /// <param name="linearViews">False when no view can be drawn in linear light, whatever its environment asks for.</param>
    public void Serve(IReadOnlyList<RenderView> views, List<RenderView> redrawnViews, bool linearViews, IblCache ibl)
    {
        _renderIndex++;
        for (int i = 0; i < _captures.Count; i++)
        {
            SceneCapture capture = _captures[i];
            if (capture.State == SceneCaptureState.Taken && IsContentLost(capture.Target))
            {
                OnContentLost(capture);
            }

            if (capture.State == SceneCaptureState.Waiting
                && FindSourceView(views, capture.Description.World) is { } source
                && (!capture.Description.Camera.UsesView || redrawnViews.Contains(source))
                && capture.IsDue)
            {
                Take(capture, source, linearViews, ibl);
            }
        }

        FreeUnusedTargets();
    }

    public void Dispose()
    {
        for (int i = _captures.Count - 1; i >= 0; i--)
        {
            Release(_captures[i]);
        }
    }

    /// <summary>
    /// The view whose environment and colour pipeline an image of <paramref name="world"/> follows: the active view when it shows
    /// that world, else the first one drawn, render target views first like in <see cref="RenderPipeline.Render"/>. Null when no
    /// view shows the world.
    /// </summary>
    private static RenderView FindSourceView(IReadOnlyList<RenderView> views, Scene.World.World world)
    {
        RenderView first = null;
        for (int i = 0; i < views.Count; i++)
        {
            RenderView view = views[i];
            if (!ReferenceEquals(view.World, world) || !view.Enabled || !RenderPipeline.IsViewPresented(view))
            {
                continue;
            }

            if (view.IsActive)
            {
                return view;
            }

            if (first == null || (first.Surface.IsBackBuffer && !view.Surface.IsBackBuffer))
            {
                first = view;
            }
        }

        return first;
    }

    // An image that cannot be drawn is given up with one error: the other images and the views of this render do not depend on it.
    private void Take(SceneCapture capture, RenderView source, bool linearViews, IblCache ibl)
    {
        SceneCaptureDescription description = capture.Description;
        bool linear = linearViews && RenderPipeline.ResolveColorPipelineMode(source) == ColorPipelineMode.LinearHdr;
        try
        {
            // The frame of the view as it is drawn next, not the position of its camera component: what moves the picture of the
            // view alone moves the image with it.
            ResolvedEnvironmentSettings environment = EnvironmentResolver.Resolve(source);
            if (capture.Shot == null)
            {
                RenderFrame frame = RenderFrameFactory.From(source.Camera, source.Surface.ViewportRect, in environment);
                if (!description.Camera.TryCreateShot(in frame, out SceneCaptureShot created))
                {
                    capture.State = SceneCaptureState.Failed;
                    Logs.WriteWarning($"[SceneCapture] The image '{description.Name}' is not taken nor shown: its anchor is not between the near and far planes of the view.");
                    return;
                }

                capture.Shot = created;
            }

            if (description.Background == null)
            {
                TakeTransparent(capture, environment, ref linear, ibl);
            }
            else
            {
                capture.Target = AcquireTarget(description, DepthFormat.Depth24, ref linear);
                _pass.Render(description, capture.Shot.Value, environment, capture.Target, linear, ibl);
            }
        }
        catch (Exception exception)
        {
            ReleaseTarget(capture);
            capture.State = SceneCaptureState.Failed;
            Logs.WriteError($"[SceneCapture] The image '{description.Name}' could not be taken and is not shown: {exception}");
            return;
        }

        capture.IsLinear = linear;
        capture.State = SceneCaptureState.Taken;
        TakenCount++;
    }

    // The two working targets go back to the pool at once, whatever happens.
    private void TakeTransparent(SceneCapture capture, ResolvedEnvironmentSettings environment, ref bool linear, IblCache ibl)
    {
        SceneCaptureDescription description = capture.Description;
        RenderTarget2D onBlack = null;
        RenderTarget2D onWhite = null;
        try
        {
            onBlack = AcquireTarget(description, DepthFormat.Depth24, ref linear);
            onWhite = AcquireTarget(description, DepthFormat.Depth24, ref linear);
            capture.Target = AcquireTarget(description, DepthFormat.None, ref linear);
            _pass.RenderTransparent(description, capture.Shot.Value, environment, onBlack, onWhite, capture.Target, linear, ibl);
        }
        finally
        {
            ReleaseTarget(onBlack);
            ReleaseTarget(onWhite);
        }
    }

    private RenderTarget2D AcquireTarget(SceneCaptureDescription description, DepthFormat depth, ref bool linear)
    {
        int width = description.PixelWidth;
        int height = description.PixelHeight;
        while (linear && _linearFormat != SurfaceFormat.Color)
        {
            try
            {
                return RenderTargetPool.Shared.Acquire(width, height, _linearFormat, depth);
            }
            catch (Exception exception)
            {
                var fallback = _linearFormat == SurfaceFormat.HalfVector4 ? SurfaceFormat.HdrBlendable : SurfaceFormat.Color;
                Logs.WriteWarning($"[SceneCapture] target format {_linearFormat} refused ({exception.Message}); falling back to {fallback}.");
                _linearFormat = fallback;
            }
        }

        linear = false;
        return RenderTargetPool.Shared.Acquire(width, height, SurfaceFormat.Color, depth);
    }

    private bool IsContentLost(RenderTarget2D target)
        => target.IsDisposed || target.IsContentLost || (ContentLostProbe?.Invoke(target) ?? false);

    // Taken again once, in the state of the moment; one warning per image.
    private void OnContentLost(SceneCapture capture)
    {
        ReleaseTarget(capture);
        if (capture.WasLost)
        {
            capture.State = SceneCaptureState.Lost;
            return;
        }

        capture.WasLost = true;
        capture.State = SceneCaptureState.Waiting;
        Logs.WriteWarning($"[SceneCapture] The device lost the image '{capture.Description.Name}': it is taken again once, as the scene is now.");
    }

    private void ReleaseTarget(SceneCapture capture)
    {
        RenderTarget2D target = capture.Target;
        capture.Target = null;
        ReleaseTarget(target);
    }

    private void ReleaseTarget(RenderTarget2D target)
    {
        if (target is { IsDisposed: false })
        {
            RenderTargetPool.Shared.Release(target);
            _lastUsedRender[(target.Width, target.Height, target.Format, target.DepthStencilFormat)] = _renderIndex;
        }
    }

    private void FreeUnusedTargets()
    {
        if (_lastUsedRender.Count == 0)
        {
            return;
        }

        _releasedTargets.Clear();
        HdrTargetEviction.Sweep(_lastUsedRender, _renderIndex, _staleKeys, _releasedTargets, RenderTargetPool.Shared);
        for (int i = 0; i < _releasedTargets.Count; i++)
        {
            TargetDisposalCount += _releasedTargets[i].Disposed;
        }
    }
}
