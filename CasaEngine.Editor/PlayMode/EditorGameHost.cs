using System;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Editor.PlayMode;

/// <summary>
/// The editor as the host of the game during one play session (ADR-0399): the game is shown in the main view of the world
/// viewport. It binds that view to every world of the session and gives the view back as it found it.
/// </summary>
internal sealed class EditorGameHost : IGameHost
{
    /// <summary>The clear color the launcher gives its view (<see cref="DefaultRuntimeViewBootstrapper"/>).</summary>
    private static readonly Color LauncherClearColor = Color.CornflowerBlue;

    private readonly CasaEngineGame _game;
    private readonly Func<bool> _isActive;
    private readonly Func<Rectangle> _getScreenBounds;
    private readonly Action<World> _showWorld;
    private readonly ViewLook _editorLook;
    private readonly IPostUIOverlay[] _editorOverlays;

    /// <param name="game">The hosted game.</param>
    /// <param name="mainView">The view that shows the game, or null when the world viewport is not open.</param>
    /// <param name="mode">The look of the view: as the launcher in the full game, as the editor in the open world.</param>
    /// <param name="window">The window of the editor.</param>
    /// <param name="isActive">True when the window of the editor has the focus of the system.</param>
    /// <param name="getScreenBounds">The rectangle of the main view in the window.</param>
    /// <param name="showWorld">Makes the main view, and what the editor keeps about its world, follow a loaded world.</param>
    public EditorGameHost(
        CasaEngineGame game,
        RenderView mainView,
        GameStartMode mode,
        GameWindow window,
        Func<bool> isActive,
        Func<Rectangle> getScreenBounds,
        Action<World> showWorld)
    {
        _game = game ?? throw new ArgumentNullException(nameof(game));
        MainView = mainView;
        Mode = mode;
        Window = window;
        _isActive = isActive ?? throw new ArgumentNullException(nameof(isActive));
        _getScreenBounds = getScreenBounds ?? throw new ArgumentNullException(nameof(getScreenBounds));
        _showWorld = showWorld ?? throw new ArgumentNullException(nameof(showWorld));
        _editorLook = mainView != null ? new ViewLook(mainView) : default;
        _editorOverlays = mainView != null ? [.. mainView.PostUIOverlays] : [];
    }

    public GameStartMode Mode { get; }

    public GameWindow Window { get; }

    public bool IsActive => _isActive();

    public Rectangle ScreenBounds => _getScreenBounds();

    public RenderView MainView { get; }

    /// <summary>True once the game has asked for its end. The editor stops the session after the update of the game.</summary>
    public bool IsExitRequested { get; private set; }

    public void RequestExit() => IsExitRequested = true;

    public void BindWorld(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (MainView == null)
        {
            return;
        }

        _showWorld(world);
        EditorGameSessionService.RecreateViewUI(_game, MainView);
        RestoreOverlays();
        ApplyDefaultLook();
        BindCamera(world);
    }

    /// <summary>
    /// Gives the view back to the editor once the session is over: a new interface, which reads the input of the editor again, and
    /// the look the view had when the session began. The camera and the world of the view are up to the viewport.
    /// </summary>
    public void ReleaseView()
    {
        if (MainView == null)
        {
            return;
        }

        try
        {
            EditorGameSessionService.RecreateViewUI(_game, MainView);
        }
        finally
        {
            RestoreOverlays();
            _editorLook.ApplyTo(MainView);
            MainView.Invalidate();
        }
    }

    /// <summary>
    /// Only the overlays the view had when the session began stay: the launcher gives a new view to each world, without the overlays
    /// the game registered on the previous one. The effects of the engine register and leave by themselves.
    /// </summary>
    private void RestoreOverlays()
    {
        var overlays = MainView.PostUIOverlays;
        for (int i = overlays.Count - 1; i >= 0; i--)
        {
            var overlay = overlays[i];
            if (Array.IndexOf(_editorOverlays, overlay) < 0
                && !ReferenceEquals(overlay, _game.ScreenEffectComponent)
                && !ReferenceEquals(overlay, _game.FrozenFrameComponent))
            {
                MainView.UnregisterPostUIOverlay(overlay);
            }
        }

        foreach (var overlay in _editorOverlays)
        {
            MainView.RegisterPostUIOverlay(overlay);
        }
    }

    private void ApplyDefaultLook()
    {
        _editorLook.ApplyTo(MainView);
        if (Mode == GameStartMode.FullGame)
        {
            MainView.Pipeline = null;
            MainView.ClearColor = LauncherClearColor;
        }
    }

    /// <summary>The first camera of the root entities, as <see cref="DefaultRuntimeViewBootstrapper"/> does, or a default one.</summary>
    private void BindCamera(World world)
    {
        CameraComponent camera = null;
        var entities = world.Entities;
        for (int i = 0; i < entities.Count && camera == null; i++)
        {
            camera = entities[i].GetComponent<CameraComponent>();
        }

        camera ??= world.CreateDefaultCamera();

        // The world sized its cameras to the screen of the game: the view has its own size.
        Point size = GetViewSize();
        world.OnScreenResized(size.X, size.Y);
        camera.OnScreenResized(size.X, size.Y);

        MainView.Camera = camera;
        MainView.Invalidate();
    }

    private Point GetViewSize()
        => MainView.Host is { Width: > 0, Height: > 0 } host
            ? new Point(host.Width, host.Height)
            : new Point(Math.Max(1, MainView.Surface.ViewportRect.Width), Math.Max(1, MainView.Surface.ViewportRect.Height));

    /// <summary>
    /// What a game may change on its view, and that a new world, then the end of the session, puts back. Not the visibility: the
    /// view manager reads it from the panel at every frame.
    /// </summary>
    private readonly struct ViewLook
    {
        private readonly IViewRenderPipeline _pipeline;
        private readonly IUICompositionService _uiCompositionService;
        private readonly IViewPresenter _presenter;
        private readonly WorldEnvironmentSettings _environmentOverride;
        private readonly UIScaler _uiScaler;
        private readonly Color _clearColor;
        private readonly bool _clearColorBuffer;
        private readonly bool _clearDepthBuffer;
        private readonly bool _enabled;
        private readonly bool _showDebugOverlay;
        private readonly ViewUpdateMode _updateMode;
        private readonly float _targetFrameRate;
        private readonly float _resolutionScale;
        private readonly float _uiSafeAreaInset;

        public ViewLook(RenderView view)
        {
            _pipeline = view.Pipeline;
            _uiCompositionService = view.UICompositionService;
            _presenter = view.Presenter;
            _environmentOverride = view.EnvironmentOverride;
            _uiScaler = view.UIScaler;
            _clearColor = view.ClearColor;
            _clearColorBuffer = view.ClearColorBuffer;
            _clearDepthBuffer = view.ClearDepthBuffer;
            _enabled = view.Enabled;
            _showDebugOverlay = view.ShowDebugOverlay;
            _updateMode = view.UpdateMode;
            _targetFrameRate = view.TargetFrameRate;
            _resolutionScale = view.ResolutionScale;
            _uiSafeAreaInset = view.UISafeAreaInset;
        }

        public void ApplyTo(RenderView view)
        {
            view.Pipeline = _pipeline;
            view.UICompositionService = _uiCompositionService;
            view.Presenter = _presenter;
            view.EnvironmentOverride = _environmentOverride;
            view.UIScaler = _uiScaler;
            view.ClearColor = _clearColor;
            view.ClearColorBuffer = _clearColorBuffer;
            view.ClearDepthBuffer = _clearDepthBuffer;
            view.Enabled = _enabled;
            view.ShowDebugOverlay = _showDebugOverlay;
            view.UpdateMode = _updateMode;
            view.TargetFrameRate = _targetFrameRate;
            view.ResolutionScale = _resolutionScale;
            view.UISafeAreaInset = _uiSafeAreaInset;
        }
    }
}
