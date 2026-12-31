using CasaEngine.Framework.Application;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI.Backend.MonoGame;
using MGUI.Backend.MonoGame;
using MGUI.FontStashSharp;
using MGUI.Core.UI;
using MGUI.Shared.Input.Semantic;
using MGUI.Shared.Rendering;
using MGUI.Shared.Text;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>
/// Per-view UI root that owns a <see cref="MGDesktop"/> (MGUI surface) and a
/// <see cref="ScreenStack"/> (layered screen management).
///
/// One <see cref="UIRoot"/> is automatically created for each <see cref="RenderView"/>
/// by <see cref="CasaEngineGame"/> when a view is registered with <see cref="ViewManager"/>.
///
/// <b>Render order:</b> call <see cref="Draw"/> AFTER all world renderers have flushed
/// so the UI is composited on top of the 3D scene (handled by <c>DefaultViewPipeline</c>).
///
/// <b>Update order:</b> call <see cref="Update"/> BEFORE gameplay logic each frame
/// so the UI has first-chance to consume input events (handled by <see cref="CasaEngineGame"/>).
/// </summary>
public sealed class UIRoot : IUIViewRuntime
{
    private bool _disposed;
    private readonly ViewRenderHost _host;
    private readonly UIFontRegistry _fonts;
    private readonly FontStashSharpTextEngine _textEngine;

    // Read every frame for the design resolution of the screens (ADR-0447): the virtual resolution in force may change.
    private readonly CasaEngineGame _game;

    // Null when the project names no UI input mapping: MGUI then reads the keyboard and the gamepad itself.
    private readonly UINavigationInput _navigationInput;

    // The time given to the screens under a driver, kept so that a frame allocates nothing.
    private readonly GameTime _driverTime = new();
    private IUIRootDriver _driver;

    /// <summary>What gives the design resolution and the time of the screens in place of the game, or null, the default: a preview of
    /// the editor sets it (ADR-0569). The design resolution applies at once, for a screen pushed before the next update.</summary>
    internal IUIRootDriver Driver
    {
        get => _driver;
        set
        {
            _driver = value;
            if (value != null)
            {
                ScreenStack.DesignResolution = value.DesignResolution;
            }
        }
    }

    /// <summary>The backend runtime that powers this MGUI desktop.</summary>
    public IUIDesktopRuntime Runtime { get; }

    /// <summary>The MGUI desktop surface for this view.</summary>
    public MGDesktop Desktop { get; }

    /// <summary>Layered screen stack (HUD / Menu / Modal / Tooltip / Debug).</summary>
    public ScreenStack ScreenStack { get; }

    /// <summary>
    /// The render view this root is the UI of, set by the game when it creates the root of a view; null for a root built
    /// elsewhere. Its <see cref="RenderView.Camera"/> is the camera a screen projects world points with by default
    /// (<see cref="UIWorldProjection"/>, ADR-0422); read it when needed, the view may change camera.
    /// </summary>
    public RenderView View { get; internal set; }

    /// <summary>
    /// Uniform UI scale factor for this view.
    /// 1.0 = no scaling; updated from per-view UI metrics.
    /// </summary>
    public float UIScale { get; set; } = 1.0f;

    public UIViewMetrics Metrics { get; private set; } = new(new Point(1, 1), new Point(1920, 1080), 1.0f, new Rectangle(0, 0, 1, 1));

    public bool IsPointerOverUI => Desktop.Windows.Any(w => w.HoveredElement != null);

    public bool IsPointerCaptured => Desktop.Windows.Any(w => w.PressedElement != null)
        || Desktop.ActiveContextMenu?.PressedElement != null;

    public bool IsKeyboardCaptured => IsKeyboardCapturedBy(Desktop);

    /// <summary>A focus the scrolling took out of view leaves the keyboard to the game (MGUI ADR-0056). Apart so that a test reads this
    /// very rule without a <see cref="UIRoot"/>.</summary>
    internal static bool IsKeyboardCapturedBy(MGDesktop desktop) => desktop.IsKeyboardFocusCapturingInput;

    public UIViewInputState InputState => new(IsPointerOverUI, IsPointerCaptured, IsKeyboardCaptured, HasModalInput);

    public bool HasModalInput => ScreenStack.HasModalInput;

    /// <inheritdoc/>
    public bool BlocksPlayer => ScreenStack.BlocksPlayer;

    public void UpdateMetrics(UIViewMetrics metrics)
    {
        bool metricsChanged = Metrics != metrics;
        Metrics = metrics;
        UIScale = metrics.Scale;

        if (metricsChanged)
        {
            Desktop.InvalidateAllLayouts();
        }
    }

    /// <summary>
    /// Initializes the UIRoot for the given view.
    /// Creates a <see cref="ViewRenderHost"/> from the view's surface so that
    /// MGUI bounds and mouse input are viewport-local.
    /// </summary>
    public UIRoot(CasaEngineGame game, IRenderSurface surface, EngineRuntimeContext runtimeContext = null)
    {
        _host       = new ViewRenderHost(game, surface, runtimeContext?.WindowInputSource);
        var backend = CasaMonoGameBackendBootstrap.Create(_host, surface: new CasaRenderSurfaceAdapter(surface),
            options: new CasaMonoGameBackendOptions { AssetContentManager = game.AssetContentManager, AudioService = game.AudioSystemComponent?.Service });
        Runtime     = backend.Runtime;
        Desktop     = new MGDesktop(Runtime);
        _textEngine = CreateFontStashSharpTextEngine(game);
        Desktop.TextEngine = _textEngine;
        BlockPointerWhileSuspended(Desktop);
        ScreenStack = new ScreenStack(this);
        _game = game;
        ScreenStack.DesignResolution = GameManager.DesignResolutionOf(game.ActiveVirtualResolution);

        // ADR-0036: the bitmap fonts the game holds reach this text engine by reference, now and while it lives.
        _fonts = game.UIFonts;
        _fonts?.Attach(_textEngine);

        // ADR-0080: throws on a mapping it refuses, which stops the game when its first view is created.
        if (game.UIInputMapping != null)
        {
            _navigationInput = new UINavigationInput(Desktop, game.UIInputMapping) { CancelNotHandled = ReportCancelToTopScreen };
            _navigationInput.SubmitOrCancelActionPressed = HandleSubmitOrCancel;
        }
    }

    /// <summary>True when the UI input mapping has an entry of that name. False without a mapping.</summary>
    internal bool InputExists(string name) => _navigationInput?.HasEntry(name) == true;

    /// <summary>True on the frame the named entry of the UI input mapping was pressed. False without a mapping.</summary>
    internal bool WasInputPressed(string name) => _navigationInput?.WasEntryPressed(name) == true;

    private void ReportCancelToTopScreen() => ReportCancelToTopScreen(ScreenStack);

    /// <summary>
    /// What <see cref="UINavigationInput.CancelNotHandled"/> does here, once the focused element did not consume a press of
    /// <c>Cancel</c>: when the screen that takes the keys (<see cref="ScreenStack.InputScreen"/>) is a <see cref="DataDrivenScreen"/>, it is told (<see cref="DataDrivenScreen.ReportCancel"/>,
    /// its <c>cancel_command</c>) and nothing else is; otherwise the screen at the top of the highest layer acts on it when it is an
    /// <see cref="IUIScreenCancelHandler"/> (ADR-0420). One screen at most per press. Allocation-free. Apart from the instance so
    /// that a test runs this very code.
    /// </summary>
    internal static void ReportCancelToTopScreen(ScreenStack screenStack)
    {
        if (screenStack.InputScreen is DataDrivenScreen screen)
        {
            screen.ReportCancel();
            return;
        }

        if (TopOfHighestLayer(screenStack) is IUIScreenCancelHandler handler)
        {
            handler.HandleCancel();
        }
    }

    private bool HandleSubmitOrCancel(InputAction action)
        => HandleSubmitOrCancel(ScreenStack, action, _navigationInput, _game.InputComponent);

    /// <summary>
    /// What <see cref="UINavigationInput.SubmitOrCancelActionPressed"/> does here: the screen at the top skips its videos
    /// (<see cref="SkipVideosOfTopScreen(ScreenStack)"/>), then, for <see cref="InputAction.Submit"/>, the screen that gets it
    /// (<see cref="ScreenStack.SubmitScreen"/>) acts on it when it is an <see cref="IUIScreenSubmitHandler"/> (ADR-0446). Apart from
    /// the instance so that a test runs this very code. With a <paramref name="navigation"/> and the <paramref name="devices"/> of
    /// the game, a press the screen or its elements used up (<see cref="IUIScreenSubmitHandler.HidesSubmitFromGame"/>) is hidden
    /// from the game.
    /// </summary>
    /// <returns>True when the press is consumed.</returns>
    internal static bool HandleSubmitOrCancel(
        ScreenStack screenStack, InputAction action, UINavigationInput navigation = null, InputComponent devices = null)
    {
        // Submit may come through while the top screen waits, for a screen below: its videos then go on.
        if (!screenStack.IsNavigationSuspended && SkipVideosOfTopScreen(screenStack))
        {
            return true;
        }

        if (action != InputAction.Submit || screenStack.SubmitScreen is not IUIScreenSubmitHandler handler)
        {
            return false;
        }

        bool isConsumed = handler.HandleSubmit();
        if (handler.HidesSubmitFromGame && devices != null && navigation?.PressedInput is { } input)
        {
            if (isConsumed)
            {
                devices.HideUntilReleased(input, navigation.GamePad);
            }
            else
            {
                navigation.HideFromWhenHandled = devices;
            }
        }

        return isConsumed;
    }

    /// <summary>
    /// The screen of the highest <see cref="UILayer"/>, the last pushed among those of that layer; null for an empty stack. A
    /// modal dialogue box stays the one that gets <c>Submit</c> when a screen of a lower layer, such as a HUD, is pushed after
    /// it. A screen frozen by a modal one above it, or that waits for no key, does not count (ADR-0569): a modal menu gets
    /// <c>Submit</c> over a dialogue box of a higher layer. Allocation-free.
    /// </summary>
    internal static IUIScreen TopOfHighestLayer(ScreenStack screenStack)
    {
        IReadOnlyList<IUIScreen> screens = screenStack.Screens;
        IUIScreen top = null;
        for (int i = screens.Count - 1; i >= 0; i--)
        {
            if (ScreenStack.AcceptsInput(screens[i]) && (top == null || screens[i].Layer > top.Layer))
            {
                top = screens[i];
            }

            if (screens[i].BlocksViewsBelow)
            {
                break;
            }
        }

        return top;
    }

    /// <summary>
    /// The first thing a press of <c>Submit</c> or <c>Cancel</c> does here (<see cref="HandleSubmitOrCancel"/>): the screen at the top, when it is a
    /// <see cref="DataDrivenScreen"/>, skips its playing videos that can be skipped. Apart from the instance so that a
    /// test runs this very code.
    /// </summary>
    /// <returns>True when a video was skipped, so that the press is consumed.</returns>
    internal static bool SkipVideosOfTopScreen(ScreenStack screenStack)
        => screenStack.InputScreen is DataDrivenScreen screen && screen.SkipVideos();

    private FontStashSharpTextEngine CreateFontStashSharpTextEngine(CasaEngineGame game)
    {
        if (Runtime is not IMonoGameDesktopBackend monoGameBackend)
        {
            throw new InvalidOperationException("UIRoot requires a MonoGame-backed MGUI runtime.");
        }

        var textEngine = new FontStashSharpTextEngine();
        string familyName = monoGameBackend.DefaultFontFamily;

        if (game.DefaultFontSystemTtfData.Length > 0)
        {
            textEngine.AddFontSystem(familyName, CustomFontStyles.Normal, game.FontSystem, game.DefaultFontSystemTtfData);
        }
        else
        {
            textEngine.AddFontSystem(familyName, CustomFontStyles.Normal, game.FontSystem);
        }

        textEngine.MatchSpriteFontSizing(monoGameBackend.FontManager);
        return textEngine;
    }

    // ---- Frame lifecycle ----

    /// <summary>
    /// Updates the MGUI desktop input state and all active screens.
    /// Must be called every frame before gameplay logic.
    /// </summary>
    public void Update(GameTime gameTime)
    {
        if (_disposed)
        {
            return;
        }

        if (_driver is { } driver)
        {
            ScreenStack.DesignResolution = driver.DesignResolution;
            _driverTime.TotalGameTime = gameTime.TotalGameTime;
            _driverTime.ElapsedGameTime = driver.TakeElapsedTime();
            gameTime = _driverTime;
        }
        else
        {
            ScreenStack.DesignResolution = GameManager.DesignResolutionOf(_game.ActiveVirtualResolution);
        }

        RunFrame(Desktop, _navigationInput, ScreenStack, gameTime);
    }

    /// <summary>
    /// One frame of a view's UI. Apart from <see cref="Update"/> so that a test runs this very order: it has a desktop
    /// and a stack, but no <see cref="UIRoot"/>, which needs a graphics device.
    /// </summary>
    /// <param name="desktop">The view's desktop.</param>
    /// <param name="navigationInput">The navigation read from a mapping, or null when MGUI reads its own tables.</param>
    /// <param name="screenStack">The view's screens.</param>
    /// <param name="gameTime">The time of the frame.</param>
    internal static void RunFrame(MGDesktop desktop, UINavigationInput navigationInput, ScreenStack screenStack, GameTime gameTime)
    {
        // Desktop.Update() reads the current input snapshot that was refreshed
        // when PreviewUpdate fired on the UI host/runtime bridge.
        desktop.Update();

        // After the desktop, which has the new input state, and before the screens, so that a command this input
        // leaves runs on the same frame.
        if (navigationInput != null)
        {
            navigationInput.IsSuspended = screenStack.IsNavigationSuspended;
            navigationInput.IsSubmitSuspended = screenStack.IsSubmitSuspended;
            navigationInput.NavigationDirections = screenStack.NavigationDirections;
            navigationInput.Update(gameTime.TotalGameTime);
        }

        // The view's rectangle follows the window (virtual resolution, ADR-0048): screens that placed their
        // window from the bounds at load time place it again.
        screenStack.NotifyScreenBounds(desktop.ValidScreenBounds);
        screenStack.Update(gameTime);

        // After the screens and between two desktop updates, as MGUI asks: the next Desktop.Update acts on what they
        // left, a button held through the wait being forgotten before the tracker can repeat it (ADR-0081).
        desktop.IsNavigationInputSuspended = screenStack.IsNavigationSuspended;
    }

    /// <summary>
    /// Makes the mouse reach nothing while the top screen waits, as the keyboard and the gamepad already do (ADR-0335): a press
    /// or a wheel turn is marked as handled by the desktop before any window sees it, so it gives no focus, presses no button and
    /// scrolls nothing. Hovering is left alone. It reads <see cref="MGDesktop.IsNavigationInputSuspended"/>, which
    /// <see cref="RunFrame"/> sets between two desktop updates, so the mouse stops and starts again on the same frames as the keys.
    /// Called once per desktop; apart from the constructor so that a test runs it on a headless desktop.
    /// </summary>
    /// <param name="desktop">The view's desktop.</param>
    internal static void BlockPointerWhileSuspended(MGDesktop desktop)
    {
        desktop.HighPriorityMouseHandler.PressedInside += (_, e) =>
        {
            if (desktop.IsNavigationInputSuspended)
            {
                e.SetHandledBy(desktop, false);
            }
        };
        desktop.HighPriorityMouseHandler.Scrolled += (_, e) =>
        {
            if (desktop.IsNavigationInputSuspended)
            {
                e.SetHandledBy(desktop, false);
            }
        };
    }

    /// <summary>
    /// Lays out what changed since the desktop's update, just before the UI is drawn (ADR-0312). MGUI lays a window out in
    /// <c>Desktop.Update</c>, before the screens, and draws at that layout; the screens change elements in their update, and the worlds,
    /// updated after the views' UI, change them from the game's logic. Laying them out here, after every update of the frame, draws them at
    /// their place on this frame, not one frame at their former place. Windows with nothing invalid are not laid out again.
    /// Apart from <see cref="Draw"/> so that a test runs it without a graphics device.
    /// </summary>
    /// <param name="desktop">The view's desktop.</param>
    internal static void LayOutBeforeDraw(MGDesktop desktop)
    {
        desktop.ValidateLayout();
    }

    /// <summary>
    /// Draws the UI overlay onto the current render target.
    /// Must be called while the view's render target and viewport are active,
    /// i.e., from inside <c>IViewRenderPipeline.RenderView</c> after renderer flushes.
    /// </summary>
    public void Draw()
    {
        if (_disposed)
        {
            return;
        }

        LayOutBeforeDraw(Desktop);
        ScreenStack.HideWorldAttachments();
        Desktop.Draw();
    }

    /// <summary>
    /// Draws the UI overlay as <see cref="Draw()"/> does, with the elements attached to the world at their place, seen by the
    /// camera of <paramref name="frame"/> (ADR-0435). <see cref="Draw()"/> has no camera and hides them.
    /// </summary>
    public void Draw(in RenderFrame frame)
    {
        if (_disposed)
        {
            return;
        }

        PrepareDraw(Desktop, ScreenStack, in frame);
        Desktop.Draw();
    }

    /// <summary>
    /// What precedes the draw of a view: the layout, then the elements attached to the world, which need it. Apart from
    /// <see cref="Draw(in RenderFrame)"/> so that a test runs it without a graphics device.
    /// </summary>
    /// <param name="desktop">The view's desktop.</param>
    /// <param name="screenStack">The view's screens.</param>
    /// <param name="frame">The camera the view is drawn with, inside the render scopes of the frame (ADR-0350).</param>
    internal static void PrepareDraw(MGDesktop desktop, ScreenStack screenStack, in RenderFrame frame)
    {
        LayOutBeforeDraw(desktop);
        screenStack.PlaceWorldAttachments(frame.ViewProjection, desktop.ValidScreenBounds);
    }

    // ---- Screen convenience helpers ----

    /// <summary>
    /// Pushes <paramref name="screen"/> onto the <see cref="ScreenStack"/> at its declared layer.
    /// </summary>
    public void PushScreen(IUIScreen screen) => ScreenStack.Push(screen);

    /// <summary>Pops the topmost screen from the <see cref="ScreenStack"/>.</summary>
    public IUIScreen PopScreen() => ScreenStack.Pop();

    /// <summary>Removes a specific screen from the <see cref="ScreenStack"/>.</summary>
    public void RemoveScreen(IUIScreen screen) => ScreenStack.Remove(screen);

    // ---- IDisposable ----

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ScreenStack.CloseView();
        _fonts?.Detach(_textEngine);

        // The default CasaUIAssetProvider (ADR-0038, ADR-0016) holds sprite asset handles it resolved for
        // MGUI images; give them back here so a later CollectUnreferenced can free them.
        if (Runtime.AssetProvider is IDisposable disposableAssetProvider)
        {
            disposableAssetProvider.Dispose();
        }

        _host.Dispose();
    }
}
