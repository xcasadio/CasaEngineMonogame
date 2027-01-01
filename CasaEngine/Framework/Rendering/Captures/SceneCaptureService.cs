using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Captures;

/// <summary>
/// Takes the requested images of a scene before the views are drawn, once each or at every render, and owns the life of their targets (ADR-0568).
/// Held and served by <see cref="RenderPipeline"/>. The targets come from <see cref="RenderTargetPool.Shared"/>; a target given
/// back and left unused is freed by the rule of the HDR targets (<see cref="HdrTargetEviction"/>), on counters of its own.
/// </summary>
internal sealed class SceneCaptureService : IDisposable
{
    private readonly SceneCapturePass _pass;
    private readonly List<SceneCapture> _captures = new();

    // Render index of the last use of each target key given back to the pool: those of the images, that have mipmaps, and the
    // working ones of the transparent images.
    private readonly Dictionary<(int, int, SurfaceFormat, DepthFormat), long> _lastUsedImages = new();
    private readonly Dictionary<(int, int, SurfaceFormat, DepthFormat), long> _lastUsedWorkingTargets = new();
    private readonly List<(int, int, SurfaceFormat, DepthFormat)> _staleKeys = new();
    private readonly List<((int, int, SurfaceFormat, DepthFormat) Key, int Disposed)> _releasedTargets = new();

    // Format of the images in linear light; falls back like the HDR scene target, down to an image in display colours.
    private SurfaceFormat _linearFormat = SurfaceFormat.HalfVector4;
    private long _renderIndex;

    // An image given back while the images are served keeps its place and its target until the end: the list is being read, and
    // the target may be the one being drawn.
    private bool _isServing;
    private bool _hasReleasedWhileServing;

    /// <summary>Test seam: the content of a target is never lost on this back end.</summary>
    internal Func<RenderTarget2D, bool> ContentLostProbe;

    public SceneCaptureService(SceneCapturePass pass)
    {
        _pass = pass;
    }

    /// <summary>Number of images drawn since the start, the ones drawn again included.</summary>
    internal int TakenCount { get; private set; }

    /// <summary>Number of unused targets disposed since the start.</summary>
    internal int TargetDisposalCount { get; private set; }

    /// <summary>
    /// Asks for an image. It is taken by the next render that draws the world of <paramref name="description"/>; an image of the
    /// camera of the view waits until its source view is drawn itself, so that both show the same instant.
    /// </summary>
    /// <param name="isDue">
    /// Asked at every render while the image waits, inside the render scope: false makes it wait more. The requester uses it to have
    /// the image taken in the render that first draws the step it belongs to, and to move <see cref="SceneCapture.Camera"/>. An image
    /// drawn at every render goes on asking: false then leaves it as it is, for this render. Null: always due.
    /// </param>
    public SceneCapture Request(SceneCaptureDescription description, Func<bool> isDue = null)
    {
        ArgumentNullException.ThrowIfNull(description);
        var capture = new SceneCapture(description, isDue);
        _captures.Add(capture);
        return capture;
    }

    /// <summary>
    /// Gives an image back, or cancels it when it was not taken yet. Does nothing the second time. May be called while the images are
    /// taken, by a requester that is asked or by an entity that is drawn.
    /// </summary>
    public void Release(SceneCapture capture)
    {
        ArgumentNullException.ThrowIfNull(capture);
        capture.State = SceneCaptureState.Released;
        if (_isServing)
        {
            _hasReleasedWhileServing = true;
        }
        else if (_captures.Remove(capture))
        {
            ReleaseTarget(capture);
        }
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
        _isServing = true;
        try
        {
            for (int i = 0; i < _captures.Count; i++)
            {
                Serve(_captures[i], views, redrawnViews, linearViews, ibl);
            }
        }
        finally
        {
            _isServing = false;
            RemoveReleasedWhileServing();
        }

        FreeUnusedTargets();
    }

    /// <summary>
    /// True when an image drawn once waits for the state <paramref name="world"/> is in now, and a view can decide its environment.
    /// <see cref="TakeDue"/> then takes it. Allocates nothing.
    /// </summary>
    public bool HasDue(Scene.World.World world, IReadOnlyList<RenderView> views)
    {
        _isServing = true;
        try
        {
            for (int i = 0; i < _captures.Count; i++)
            {
                SceneCapture capture = _captures[i];
                if (IsWaitingOnceFor(capture, world) && FindSourceViewOutsideRender(views, capture.Description) != null && IsDue(capture))
                {
                    return true;
                }
            }

            return false;
        }
        finally
        {
            _isServing = false;
            RemoveReleasedWhileServing();
        }
    }

    /// <summary>
    /// Takes the images drawn once that wait for the state <paramref name="world"/> is in now, without waiting for the render of a view:
    /// for a caller that is about to move the world on before anything is drawn, or to draw a view it did not count in this render. An image
    /// drawn at every render is left to the renders.
    /// </summary>
    public void TakeDue(Scene.World.World world, IReadOnlyList<RenderView> views, bool linearViews, IblCache ibl)
    {
        _isServing = true;
        try
        {
            for (int i = 0; i < _captures.Count; i++)
            {
                SceneCapture capture = _captures[i];
                if (IsWaitingOnceFor(capture, world) && FindSourceViewOutsideRender(views, capture.Description) is { } source && IsDue(capture))
                {
                    Take(capture, source, linearViews, ibl);
                }
            }
        }
        finally
        {
            _isServing = false;
            RemoveReleasedWhileServing();
        }
    }

    private static bool IsWaitingOnceFor(SceneCapture capture, Scene.World.World world)
        => capture.State == SceneCaptureState.Waiting && !capture.Description.UpdatesEveryRender
            && ReferenceEquals(capture.Description.World, world) && !world.IsAsleep;

    // A view that is not shown yet still has the environment of the world, which is all a declared camera asks of it.
    private static RenderView FindSourceViewOutsideRender(IReadOnlyList<RenderView> views, SceneCaptureDescription description)
        => FindSourceView(views, description.World, shownOnly: true)
            ?? (description.Camera.UsesView ? null : FindSourceView(views, description.World, shownOnly: false));

    private void Serve(SceneCapture capture, IReadOnlyList<RenderView> views, List<RenderView> redrawnViews, bool linearViews, IblCache ibl)
    {
        if (capture.State == SceneCaptureState.Taken && IsContentLost(capture.Target))
        {
            OnContentLost(capture);
        }

        // A world that sleeps has no active entity (ADR-0259): its image waits for it to wake, and an image already taken stays.
        bool isUpdate = capture.State == SceneCaptureState.Taken && capture.Description.UpdatesEveryRender;
        if ((capture.State == SceneCaptureState.Waiting || isUpdate)
            && !capture.Description.World.IsAsleep
            && FindSourceView(views, capture.Description.World, shownOnly: true) is { } source
            && IsShownNow(capture.Description, source, redrawnViews)
            && IsDue(capture))
        {
            Take(capture, source, linearViews, ibl);
        }
    }

    // An image drawn at every render is not drawn for a world that no view draws now.
    private static bool IsShownNow(SceneCaptureDescription description, RenderView source, List<RenderView> redrawnViews)
    {
        if (description.Camera.UsesView)
        {
            return redrawnViews.Contains(source);
        }

        if (!description.UpdatesEveryRender)
        {
            return true;
        }

        for (int i = 0; i < redrawnViews.Count; i++)
        {
            if (ReferenceEquals(redrawnViews[i].World, description.World))
            {
                return true;
            }
        }

        return false;
    }

    // The requester is code of its own: its failure gives up its image and nothing else. It may also give the image back.
    private bool IsDue(SceneCapture capture)
    {
        try
        {
            return capture.IsDue && capture.State != SceneCaptureState.Released;
        }
        catch (Exception exception)
        {
            ReleaseTarget(capture);
            Fail(capture);
            Logs.WriteError($"[SceneCapture] The image '{capture.Description.Name}' is not taken nor shown: whoever requested it failed. {exception}");
            return false;
        }
    }

    private static void Fail(SceneCapture capture)
    {
        if (capture.State != SceneCaptureState.Released)
        {
            capture.State = SceneCaptureState.Failed;
        }
    }

    private void RemoveReleasedWhileServing()
    {
        if (!_hasReleasedWhileServing)
        {
            return;
        }

        _hasReleasedWhileServing = false;
        for (int i = _captures.Count - 1; i >= 0; i--)
        {
            SceneCapture capture = _captures[i];
            if (capture.State == SceneCaptureState.Released)
            {
                _captures.RemoveAt(i);
                ReleaseTarget(capture);
            }
        }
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
    /// <param name="shownOnly">False accepts a view that is not presented.</param>
    private static RenderView FindSourceView(IReadOnlyList<RenderView> views, Scene.World.World world, bool shownOnly)
    {
        RenderView first = null;
        for (int i = 0; i < views.Count; i++)
        {
            RenderView view = views[i];
            if (!ReferenceEquals(view.World, world) || !view.Enabled || (shownOnly && !RenderPipeline.IsViewPresented(view)))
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
        if (description.Group != null)
        {
            if (!capture.WarnedEmptyGroup && !description.World.RuntimeSystems.RenderGroups.HasMembers(description.Group))
            {
                capture.WarnedEmptyGroup = true;
                Logs.WriteWarning($"[SceneCapture] The image '{description.Name}' is empty: no entity is in the render group '{description.Group}'.");
            }
        }
        else if (!HasTargetInWorld(description))
        {
            ReleaseTarget(capture);
            Fail(capture);
            Logs.WriteWarning($"[SceneCapture] The image '{description.Name}' is not taken nor shown: none of its entities is in the world any more.");
            return;
        }

        bool linear = linearViews && RenderPipeline.ResolveDrawnColorPipelineMode(source) == ColorPipelineMode.LinearHdr;
        try
        {
            // The frame of the view as it is drawn next, not the position of its camera component: what moves the picture of the
            // view alone moves the image with it.
            ResolvedEnvironmentSettings environment = EnvironmentResolver.Resolve(source);
            if (source.DebugState is { } debug)
            {
                environment = debug.Apply(in environment);
            }

            if (capture.Shot == null || description.UpdatesEveryRender)
            {
                RenderFrame frame = RenderFrameFactory.From(source.Camera, source.Surface.ViewportRect, in environment) with
                {
                    ShowsParallaxLayersInPlace = source.ShowsParallaxLayersInPlace,
                };
                if (source.ViewpointOverride is { } viewpoint)
                {
                    // The lights of a view under the free camera are sorted from its eye, which has no shake (RenderView.RenderEye).
                    frame = viewpoint.ApplyTo(in frame) with { UnshakenCameraPosition = viewpoint.Eye };
                }

                if (!capture.Camera.TryCreateShot(in frame, out SceneCaptureShot created))
                {
                    if (description.UpdatesEveryRender)
                    {
                        Suspend(capture);
                        return;
                    }

                    Fail(capture);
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
                KeepOrAcquireTarget(capture, DepthFormat.Depth24, ref linear);
                _pass.Render(description, capture.Shot.Value, environment, capture.Target, linear, ibl);
            }
        }
        catch (Exception exception)
        {
            ReleaseTarget(capture);
            Fail(capture);
            Logs.WriteError($"[SceneCapture] The image '{description.Name}' could not be taken and is not shown: {exception}");
            return;
        }

        if (capture.State == SceneCaptureState.Released)
        {
            return;
        }

        capture.IsLinear = linear;
        capture.State = SceneCaptureState.Taken;
        TakenCount++;
    }

    // Its rectangle left the depths of the view: it is not shown until it comes back. The target waits for it.
    private static void Suspend(SceneCapture capture)
    {
        capture.State = SceneCaptureState.Waiting;
        if (!capture.WarnedOutOfView)
        {
            capture.WarnedOutOfView = true;
            Logs.WriteWarning($"[SceneCapture] The image '{capture.Description.Name}' is not shown while its anchor is not between the near and far planes of the view.");
        }
    }

    // An entity that is only disabled is still there: it gives an empty image, as in the views.
    private static bool HasTargetInWorld(SceneCaptureDescription description)
    {
        for (int i = 0; i < description.Targets.Count; i++)
        {
            Entity target = description.Targets[i];
            if (ReferenceEquals(target.World, description.World) && !target.ToBeRemoved)
            {
                return true;
            }
        }

        return false;
    }

    // The two working targets go back to the pool at once, whatever happens.
    private void TakeTransparent(SceneCapture capture, ResolvedEnvironmentSettings environment, ref bool linear, IblCache ibl)
    {
        SceneCaptureDescription description = capture.Description;
        RenderTarget2D onBlack = null;
        RenderTarget2D onWhite = null;
        try
        {
            onBlack = AcquireTarget(description, DepthFormat.Depth24, isImage: false, ref linear);
            onWhite = AcquireTarget(description, DepthFormat.Depth24, isImage: false, ref linear);
            KeepOrAcquireTarget(capture, DepthFormat.None, ref linear);
            _pass.RenderTransparent(description, capture.Shot.Value, environment, onBlack, onWhite, capture.Target, linear, ibl);
        }
        finally
        {
            ReleaseTarget(onBlack);
            ReleaseTarget(onWhite);
        }
    }

    // An image drawn at every render keeps its target from one to the next, as long as the format of the image is the same.
    private void KeepOrAcquireTarget(SceneCapture capture, DepthFormat depth, ref bool linear)
    {
        SurfaceFormat format = linear ? _linearFormat : SurfaceFormat.Color;
        if (capture.Target is { IsDisposed: false } target && target.Format == format)
        {
            linear = format != SurfaceFormat.Color;
            return;
        }

        ReleaseTarget(capture);
        capture.Target = AcquireTarget(capture.Description, depth, isImage: true, ref linear);
    }

    // An image has mipmaps: seen from afar or aslant while the camera moves, it would flicker more than what it shows.
    private RenderTarget2D AcquireTarget(SceneCaptureDescription description, DepthFormat depth, bool isImage, ref bool linear)
    {
        int width = description.PixelWidth;
        int height = description.PixelHeight;
        while (linear && _linearFormat != SurfaceFormat.Color)
        {
            try
            {
                return RenderTargetPool.Shared.Acquire(width, height, _linearFormat, depth, mipMap: isImage);
            }
            catch (Exception exception)
            {
                var fallback = _linearFormat == SurfaceFormat.HalfVector4 ? SurfaceFormat.HdrBlendable : SurfaceFormat.Color;
                Logs.WriteWarning($"[SceneCapture] target format {_linearFormat} refused ({exception.Message}); falling back to {fallback}.");
                _linearFormat = fallback;
            }
        }

        linear = false;
        return RenderTargetPool.Shared.Acquire(width, height, SurfaceFormat.Color, depth, mipMap: isImage);
    }

    private bool IsContentLost(RenderTarget2D target)
        => target.IsDisposed || target.IsContentLost || (ContentLostProbe?.Invoke(target) ?? false);

    // Taken again once, in the state of the moment; one warning per image. An image drawn at every render is simply drawn again.
    private void OnContentLost(SceneCapture capture)
    {
        ReleaseTarget(capture);
        if (capture.Description.UpdatesEveryRender)
        {
            capture.State = SceneCaptureState.Waiting;
            return;
        }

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
            var lastUsed = target.LevelCount > 1 ? _lastUsedImages : _lastUsedWorkingTargets;
            lastUsed[(target.Width, target.Height, target.Format, target.DepthStencilFormat)] = _renderIndex;
        }
    }

    private void FreeUnusedTargets()
    {
        if (_lastUsedImages.Count == 0 && _lastUsedWorkingTargets.Count == 0)
        {
            return;
        }

        _releasedTargets.Clear();
        HdrTargetEviction.Sweep(_lastUsedImages, _renderIndex, _staleKeys, _releasedTargets, RenderTargetPool.Shared, mipMap: true);
        HdrTargetEviction.Sweep(_lastUsedWorkingTargets, _renderIndex, _staleKeys, _releasedTargets, RenderTargetPool.Shared);
        for (int i = 0; i < _releasedTargets.Count; i++)
        {
            TargetDisposalCount += _releasedTargets[i].Disposed;
        }
    }
}
