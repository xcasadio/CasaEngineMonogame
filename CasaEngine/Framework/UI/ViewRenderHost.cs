using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MGUI.Shared.Input;
using MGUI.Shared.Rendering;

namespace CasaEngine.Framework.UI;

/// <summary>
/// Per-view implementation of <see cref="IRenderHost"/> that clips MGUI bounds
/// and mouse input to a specific <see cref="CasaEngine.Framework.Rendering.RenderView"/>'s
/// viewport rectangle.
///
/// Returns 0-based bounds (width × height, no X/Y offset) so that MGUI lays out
/// UI elements in viewport-local space where (0,0) is the top-left of the view.
/// Mouse coordinates are translated from screen-space to viewport-local space by
/// subtracting the viewport's screen-space origin.
/// </summary>
internal sealed class ViewRenderHost : IRenderHost, IRawInputSource, IDisposable
{
    private readonly CasaEngineGame _game;
    private readonly IRenderSurface      _surface;
    private readonly IWindowInputSource _windowInputSource;

    // What the interface of the game last saw of the mouse: it stays there while a tool takes it.
    private MouseState _lastMouseState;

    // MGUI reads a wheel turn as the difference of two totals: what is turned while the interface could not see the mouse is
    // taken off the totals it is given afterwards.
    private bool _isMouseStill;
    private int _realWheel;
    private int _realHorizontalWheel;
    private int _hiddenWheel;
    private int _hiddenHorizontalWheel;

    public ViewRenderHost(CasaEngineGame game, IRenderSurface surface, IWindowInputSource windowInputSource = null)
    {
        _game    = game;
        _surface = surface;
        _windowInputSource = windowInputSource ?? game.RuntimeContext.WindowInputSource ?? new MonoGameWindowInputSource(
            () => game.IsActive,
            () => game.Window);

        // Forward lifecycle events from the host game so the desktop runtime
        // can refresh its input cache and other per-frame state.
        _game.PreviewUpdate += OnGamePreviewUpdate;
        _game.EndUpdate     += OnGameEndUpdate;
    }

    /// <summary>Leaves the events of the game, which outlives the views: a released host must not be kept nor called by it.</summary>
    public void Dispose()
    {
        _game.PreviewUpdate -= OnGamePreviewUpdate;
        _game.EndUpdate     -= OnGameEndUpdate;
    }

    private void OnGamePreviewUpdate(object sender, TimeSpan totalTime)
    {
        if (IsHalted)
        {
            _isMouseStill = true;
            return;
        }

        // A view of the editor follows the real time: the delays of its interface go on while the game is paused or slowed.
        PreviewUpdate?.Invoke(sender, _game.IsGameSurface(_surface) ? totalTime : _game.RealTotalTime);
    }

    private void OnGameEndUpdate(object sender, EventArgs e)
    {
        if (!IsHalted)
        {
            EndUpdate?.Invoke(sender, e);
        }
    }

    /// <summary>The interface of a paused game is still; the one of a view of the editor goes on.</summary>
    private bool IsHalted => _game.SimulationClock.IsFrameHalted && _game.IsGameSurface(_surface);

    private bool IsTaken(DebugInputCapture capture)
        => (_game.DebugInputCapture & capture) != 0 && _game.IsGameSurface(_surface);

    // ---- IRenderViewport ----

    /// <summary>
    /// Returns 0-based viewport bounds (0, 0, width, height) so that MGUI
    /// treats the view as its own full-screen area.
    /// </summary>
    public Rectangle GetBounds()
    {
        var vp = _surface.ViewportRect;
        return new Rectangle(0, 0, vp.Width, vp.Height);
    }

    // ---- IRenderHost ----

    public GraphicsDevice GraphicsDevice => _game.GraphicsDevice;

    /// <summary>
    /// Returns mouse state with the position translated to viewport-local
    /// coordinates by subtracting the viewport's screen-space origin.
    /// </summary>
    public MouseState GetMouseState()
    {
        if (IsHalted || IsTaken(DebugInputCapture.Mouse))
        {
            _isMouseStill = true;
            return InputComponent.MouseAtRest(_lastMouseState);
        }

        var state = _windowInputSource.GetSnapshot().MouseState;
        var vp = _surface.ViewportRect;
        var view = FindView(_game.GameManager.ViewManager.Views, _surface);

        if (view is { Host: IViewScreenBoundsHost screenBoundsHost })
        {
            vp = screenBoundsHost.ScreenBounds;
        }

        // ADR-0087: a buffered view takes the mouse in virtual pixels, through the presenter that shows it.
        var local = view is { Host: null, Presenter: VirtualResolutionPresenter presenter }
            ? presenter.WindowToVirtualPixel(state.Position)
            : new Point(state.X - vp.X, state.Y - vp.Y);

        if (_isMouseStill)
        {
            _isMouseStill = false;
            _hiddenWheel += state.ScrollWheelValue - _realWheel;
            _hiddenHorizontalWheel += state.HorizontalScrollWheelValue - _realHorizontalWheel;
        }

        _realWheel = state.ScrollWheelValue;
        _realHorizontalWheel = state.HorizontalScrollWheelValue;

        return _lastMouseState = new MouseState(
            local.X,
            local.Y,
            state.ScrollWheelValue - _hiddenWheel,
            state.LeftButton,
            state.MiddleButton,
            state.RightButton,
            state.XButton1,
            state.XButton2,
            state.HorizontalScrollWheelValue - _hiddenHorizontalWheel);
    }

    // A loop, not a query with a closure: the mouse is read each frame.
    internal static RenderView FindView(IReadOnlyList<RenderView> views, IRenderSurface surface)
    {
        for (int i = 0; i < views.Count; i++)
        {
            if (ReferenceEquals(views[i].Surface, surface))
            {
                return views[i];
            }
        }

        return null;
    }

    public KeyboardState GetKeyboardState()
    {
        if (IsTaken(DebugInputCapture.Keyboard))
        {
            return default;
        }

        var keyboard = _windowInputSource.GetSnapshot().KeyboardState;
        return _game.IsGameSurface(_surface) ? _game.WithoutHeldDebugKeys(keyboard) : keyboard;
    }

    public object GetService(Type serviceType) => _game.Services.GetService(serviceType);

    // ---- IObservableUpdate ----

    public event EventHandler<TimeSpan>  PreviewUpdate;
    public event EventHandler<EventArgs> EndUpdate;
}
