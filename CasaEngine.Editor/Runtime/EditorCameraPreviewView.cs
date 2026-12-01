using System;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// The second render view of the main world viewport: it renders the edited world from the selected camera, into the
/// corner preview (ai-agent/tasks/editor-camera-gizmo-tasks.md, P4). It uses the default runtime pipeline, so it shows what
/// the game shows: no grid, no overlay, no hidden entity. It never receives the pointer and never resizes the camera it
/// shows. Free of any GPU object: the surface is given.
/// </summary>
internal sealed class EditorCameraPreviewView : IDisposable
{
    /// <summary>The host of the preview view: it reports no screen area, so the view manager never routes the pointer to it.</summary>
    internal sealed class PreviewHost : IViewHost, IViewScreenBoundsHost
    {
        private readonly Func<bool> _isVisible;
        private bool _disposed;

        public PreviewHost(Func<bool> isVisible)
        {
            _isVisible = isVisible ?? throw new ArgumentNullException(nameof(isVisible));
        }

        public ViewId ViewId { get; internal set; }

        public int Width { get; private set; } = 1;

        public int Height { get; private set; } = 1;

        /// <summary>True while the main view is shown: a preview of a view that is not shown renders nothing.</summary>
        public bool IsVisible => _isVisible();

        /// <summary>Always empty: the view is never a pointer target, the main view under it takes the pointer.</summary>
        public Rectangle ScreenBounds => Rectangle.Empty;

        public event Action<IViewHost, int, int> Resized;

        public event Action<IViewHost> Closed;

        public void NotifyResized(int newWidth, int newHeight)
        {
            Width = Math.Max(1, newWidth);
            Height = Math.Max(1, newHeight);
            Resized?.Invoke(this, Width, Height);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Closed?.Invoke(this);
        }
    }

    private readonly ViewManager _viewManager;
    private readonly Action<int, int> _requestSurfaceResize;
    private readonly PreviewHost _host;
    private RenderView _view;

    /// <param name="viewManager">The manager the view is registered in.</param>
    /// <param name="surface">The surface the view renders into, owned by the caller.</param>
    /// <param name="requestSurfaceResize">Asks the surface for a new size.</param>
    /// <param name="world">The world to render.</param>
    /// <param name="camera">The camera to render from.</param>
    /// <param name="isHostVisible">True while the view the preview belongs to is shown.</param>
    public EditorCameraPreviewView(
        ViewManager viewManager,
        IRenderSurface surface,
        Action<int, int> requestSurfaceResize,
        World world,
        CameraComponent camera,
        Func<bool> isHostVisible)
    {
        _viewManager = viewManager ?? throw new ArgumentNullException(nameof(viewManager));
        _requestSurfaceResize = requestSurfaceResize ?? throw new ArgumentNullException(nameof(requestSurfaceResize));
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(camera);

        // No pipeline: the view uses the default runtime pipeline of the engine.
        ViewId id = viewManager.CreateView(new ViewDefinition
        {
            Name = "Camera Preview",
            World = world,
            Camera = camera,
            Surface = surface,
            ClearColor = Color.CornflowerBlue,
            UpdateMode = ViewUpdateMode.RealTime,
        });

        if (!viewManager.TryGetView(id, out _view))
        {
            throw new InvalidOperationException("The camera preview could not create its render view.");
        }

        _view.Enabled = false;
        _host = new PreviewHost(isHostVisible) { ViewId = id };
        _view.Host = _host;
        viewManager.HookViewHost(_view);
    }

    /// <summary>The render view, null once disposed.</summary>
    public RenderView View => _view;

    /// <summary>The host of the view.</summary>
    internal PreviewHost Host => _host;

    /// <summary>True while the view renders.</summary>
    public bool IsActive => _view is { Enabled: true };

    /// <summary>The width of the preview in pixels.</summary>
    public int Width => _host.Width;

    /// <summary>The height of the preview in pixels.</summary>
    public int Height => _host.Height;

    /// <summary>
    /// Renders <paramref name="world"/> from <paramref name="camera"/>. The camera is only read: its viewport, its field of
    /// view and its pose stay as they are.
    /// </summary>
    public void Show(World world, CameraComponent camera)
    {
        if (_view == null)
        {
            return;
        }

        bool changed = !_view.Enabled;
        if (!ReferenceEquals(_view.World, world))
        {
            _view.World = world;
            changed = true;
        }

        if (!ReferenceEquals(_view.Camera, camera))
        {
            _view.Camera = camera;
            changed = true;
        }

        _view.Enabled = true;
        if (changed)
        {
            _view.Invalidate();
        }
    }

    /// <summary>Stops rendering: the view stays registered but is skipped.</summary>
    public void Hide()
    {
        if (_view != null)
        {
            _view.Enabled = false;
        }
    }

    /// <summary>Gives the preview a size. Returns true when it changed.</summary>
    public bool Resize(int width, int height)
    {
        if (_view == null || (width == _host.Width && height == _host.Height))
        {
            return false;
        }

        _requestSurfaceResize(width, height);
        _host.NotifyResized(width, height);
        return true;
    }

    /// <summary>Removes the view from its manager. The surface stays the caller's.</summary>
    public void Dispose()
    {
        if (_view == null)
        {
            return;
        }

        RenderView view = _view;
        _view = null;
        _viewManager.UnhookViewHost(view);
        view.Host = null;
        _viewManager.Remove(view);
    }
}
