using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>
/// Manages an ordered stack of <see cref="IUIScreen"/> instances within a single
/// <see cref="UIRoot"/>. Screens are ordered bottom-to-top; the last element is
/// the topmost (drawn last, updated first).
///
/// <b>Modal-blocking rule:</b> when any screen has <see cref="IUIScreen.IsModal"/>
/// set to true, only that screen and any screens pushed on top of it receive
/// <see cref="IUIScreen.Update"/> calls. Lower screens are still drawn but frozen.
/// </summary>
public sealed class ScreenStack
{
    private readonly UIRoot         _root;
    private readonly MGDesktop       _desktop;
    private readonly List<IUIScreen> _screens = new();

    // What had the keyboard focus when a screen was pushed: it gets it back when that screen goes away with the focus.
    private readonly Dictionary<IUIScreen, FocusToRestore> _focusBefore = new();

    // The focus asked for by the last removal. MGUI gives it at its next update; a screen pushed before that has to know it.
    private FocusToRestore? _focusBeingRestored;

    // An element, and whether it showed that it had the focus: a player who only uses the mouse sees no mark come back.
    private readonly record struct FocusToRestore(MGElement Element, bool WasShown);

    // Never shown: see TakeOffDesktop. Created at the first removal.
    private MGWindow _closingOwner;

    // Index of the screen Update is updating, -1 outside its loop. A removal at or below it steps it back one, so that
    // the loop reaches the screen that followed the removed one instead of skipping it (ADR-0453).
    private int _updateIndex = -1;

    // The screen that shows the focused element, kept until the focus or the stack changes: GetWindows() may allocate.
    private MGElement _ownedFocus;
    private IUIScreen _focusOwner;

    public ScreenStack(UIRoot root)
        : this(root, root?.Desktop)
    {
    }

    /// <summary>For tests: a <see cref="UIRoot"/> needs a graphics device, a desktop does not.</summary>
    internal ScreenStack(UIRoot root, MGDesktop desktop)
    {
        _root = root;
        _desktop = desktop;
    }

    /// <summary>
    /// The resolution the screens of this view are written at (ADR-0079, ADR-0447), null when the project does not set
    /// <c>ScaleUI</c>. <see cref="UIRoot"/> sets it from the game; every <see cref="XamlUIScreenBase"/> gets it before its
    /// window is built and with <see cref="NotifyScreenBounds"/>, and computes its <see cref="XamlUIScreenBase.DesignScale"/> from it.
    /// </summary>
    public Point? DesignResolution { get; set; }

    /// <summary>Read-only ordered view of the stack (bottom = first, top = last).</summary>
    public IReadOnlyList<IUIScreen> Screens => _screens;

    /// <summary>The topmost screen, or null if the stack is empty.</summary>
    public IUIScreen Top => _screens.Count > 0 ? _screens[^1] : null;

    /// <summary>True if any screen on the stack blocks lower-priority engine consumers.</summary>
    public bool HasModalInput => _screens.Exists(static s => s.BlocksViewsBelow);

    /// <summary>
    /// The screen that takes the keys (ADR-0569): the topmost one that waits for them
    /// (<see cref="IUIScreenInputPolicy.AcceptsInput"/>) and is not frozen by a modal screen above it. It is
    /// <see cref="Top"/> unless a screen above it declares that it waits for no key. Null when no screen takes the keys.
    /// </summary>
    public IUIScreen InputScreen
    {
        get
        {
            for (int i = _screens.Count - 1; i >= 0; i--)
            {
                if (AcceptsInput(_screens[i]))
                {
                    return _screens[i];
                }

                if (_screens[i].BlocksViewsBelow)
                {
                    break;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// The screen that gets <c>Submit</c> (ADR-0569). A modal <see cref="IUIScreenSubmitHandler"/> at the top of the highest layer
    /// gets it whatever is pushed after it (ADR-0446). Otherwise, the topmost of the screens that wait for keys and are not
    /// frozen, among the one that has the focus and those that act on <c>Submit</c> without it: a screen that has neither, such
    /// as a HUD, leaves the press to the one below. Null when there is none. Allocation-free while the focus and the stack stay.
    /// </summary>
    internal IUIScreen SubmitScreen
    {
        get
        {
            if (UIRoot.TopOfHighestLayer(this) is IUIScreenSubmitHandler and IUIScreen { BlocksViewsBelow: true } modal)
            {
                return modal;
            }

            IUIScreen focusOwner = FocusOwner();
            for (int i = _screens.Count - 1; i >= 0; i--)
            {
                IUIScreen screen = _screens[i];
                if (AcceptsInput(screen)
                    && (ReferenceEquals(screen, focusOwner) || (screen is IUIScreenSubmitHandler && !screen.BlocksViewsBelow)))
                {
                    return screen;
                }

                if (screen.BlocksViewsBelow)
                {
                    break;
                }
            }

            return null;
        }
    }

    /// <summary>The screen whose visible element has the focus, or null.</summary>
    private IUIScreen FocusOwner()
    {
        MGElement focused = _desktop?.FocusedKeyboardHandler;
        if (!ReferenceEquals(focused, _ownedFocus))
        {
            _ownedFocus = focused;
            _focusOwner = null;
            for (int i = _screens.Count - 1; i >= 0 && focused != null && _focusOwner == null; i--)
            {
                if (IsInWindowsOf(_screens[i], focused))
                {
                    _focusOwner = _screens[i];
                }
            }
        }

        return focused is { Visibility: Visibility.Visible } ? _focusOwner : null;
    }

    /// <summary>
    /// True while a non-modal screen keeps the player from reading the devices (<see cref="IUIScreenInputPolicy.BlocksPlayer"/>,
    /// ADR-0569), frozen or not. A modal screen has its own rule (<see cref="HasModalInput"/>). Allocation-free: every read.
    /// </summary>
    public bool BlocksPlayer
    {
        get
        {
            for (int i = 0; i < _screens.Count; i++)
            {
                if (_screens[i] is IUIScreenInputPolicy { BlocksPlayer: true } && !_screens[i].BlocksViewsBelow)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>True for a screen that waits for keys, as every screen that declares nothing.</summary>
    internal static bool AcceptsInput(IUIScreen screen) => screen is not IUIScreenInputPolicy { AcceptsInput: false };

    /// <summary>
    /// True while <see cref="InputScreen"/> declares a suspension through <see cref="IUIScreenInputPolicy"/> -- a data-driven
    /// screen that waits for a fade or its animations (ADR-0081), or a screen written in code (ADR-0449) -- which stops the
    /// keyboard, the gamepad and the mouse. Only that screen counts: a suspended screen with another one above it has no say
    /// over that one's navigation. Read every frame rather than told, so nothing has to give the navigation back when a
    /// suspended screen is frozen or goes away.
    /// </summary>
    public bool IsNavigationSuspended => InputScreen is IUIScreenInputPolicy { IsNavigationSuspended: true };

    /// <summary>
    /// The same for <c>Submit</c> alone, which follows <see cref="SubmitScreen"/> (ADR-0569): a dialogue box that opens or closes gets
    /// no press under a HUD, and a HUD without the focus that suspends the navigation leaves the press to the box under it. A
    /// screen that does not act on <c>Submit</c> itself still waits for <see cref="IsNavigationSuspended"/> too (ADR-0081).
    /// </summary>
    internal bool IsSubmitSuspended
    {
        get
        {
            IUIScreen screen = SubmitScreen;
            return screen is IUIScreenInputPolicy { IsNavigationSuspended: true }
                   || (screen is not IUIScreenSubmitHandler && IsNavigationSuspended);
        }
    }

    /// <summary>
    /// The directions that move the focus, those <see cref="InputScreen"/> declares through <see cref="IUIScreenInputPolicy"/>,
    /// all of them when it declares nothing (ADR-0337, ADR-0449). Read every frame, as <see cref="IsNavigationSuspended"/> is.
    /// </summary>
    public UIScreenNavigationDirections NavigationDirections
        => InputScreen is IUIScreenInputPolicy policy ? policy.NavigationDirections : UIScreenNavigationDirections.All;

    /// <summary>
    /// The highest-priority screen that blocks lower-priority consumers, or null when the stack is non-modal.
    /// Mirrors the same modal rule used by <see cref="Update(GameTime)"/>.
    /// </summary>
    public IUIScreen TopBlockingScreen
    {
        get
        {
            for (int i = _screens.Count - 1; i >= 0; i--)
            {
                if (_screens[i].BlocksViewsBelow)
                {
                    return _screens[i];
                }
            }

            return null;
        }
    }

    // ---- Push / Pop ----

    /// <summary>
    /// Pushes <paramref name="screen"/> onto the stack. If this is its first push,
    /// <see cref="IUIScreen.Initialize"/> is called before <see cref="IUIScreen.Show"/>.
    /// All windows returned by <see cref="IUIScreen.GetWindows"/> are registered with
    /// the desktop automatically.
    /// </summary>
    public void Push(IUIScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);

        if (_desktop?.FocusedKeyboardHandler is { } focused)
        {
            _focusBefore[screen] = new FocusToRestore(focused, _desktop.IsFocusShown);
        }
        else if (_focusBeingRestored is { } restored)
        {
            _focusBefore[screen] = restored;
        }

        // Initialize once.
        if (!_screens.Contains(screen))
        {
            if (screen is XamlUIScreenBase xamlScreen)
            {
                xamlScreen.DesignResolution = DesignResolution;
            }

            screen.Initialize(_root);
            foreach (var w in screen.GetWindows())
                _desktop.Windows.Add(w);
        }

        _screens.Add(screen);
        TellScreens();
        screen.Show();
    }

    /// <summary>
    /// Puts a screen the caller built on the stack, with its window already on a desktop. For tests: <see cref="Push"/>
    /// needs a <see cref="UIRoot"/>, and that needs a graphics device.
    /// </summary>
    internal void PushBuilt(IUIScreen screen)
    {
        _screens.Add(screen);
        TellScreens();
    }

    /// <summary>Takes a screen off the stack and nothing else. The other half of <see cref="PushBuilt"/>.</summary>
    internal void RemoveBuilt(IUIScreen screen) => RemoveFromList(screen);

    /// <summary>
    /// Pops the topmost screen, calls <see cref="IUIScreen.Hide"/>, and removes
    /// its windows from the desktop.
    /// </summary>
    /// <returns>The popped screen, or null if the stack was empty.</returns>
    public IUIScreen Pop()
    {
        if (_screens.Count == 0)
        {
            return null;
        }

        var screen = _screens[^1];
        RemoveAt(_screens.Count - 1);
        TakeOffDesktop(screen);
        return screen;
    }

    /// <summary>Removes a specific screen regardless of its stack position.</summary>
    public void Remove(IUIScreen screen)
    {
        if (!RemoveFromList(screen))
        {
            return;
        }

        TakeOffDesktop(screen);
    }

    /// <summary>
    /// Hides a screen that left the stack and removes its windows from the desktop, and from MGUI's keyboard focus: an element of
    /// a window that is only taken off <see cref="MGDesktop.Windows"/> keeps the focus for ever, which captures the keyboard of
    /// the view. The focus goes back to what had it when the screen was pushed.
    /// <para/>
    /// <see cref="MGWindow.TryCloseWindow"/> would release the focus too, but it raises <see cref="MGWindow.WindowClosed"/>,
    /// which tells a screen that the player closed it, and a handler commonly answers by popping the screen. Leaving the modal
    /// windows of another window is the public way to make MGUI forget a window without that event.
    /// </summary>
    private void TakeOffDesktop(IUIScreen screen)
    {
        // Before Hide: a screen may close its window there, which already releases the focus.
        bool hadFocus = IsInWindowsOf(screen, _desktop?.FocusedKeyboardHandler);
        FocusToRestore? focusBefore = _focusBefore.Remove(screen, out var before) ? before : null;

        screen.Hide();
        EndWorldAttachments(screen);

        foreach (var window in screen.GetWindows())
        {
            // First: MGUI may look for another element to focus, and must not find this window.
            _desktop.Windows.Remove(window);

            _closingOwner ??= new MGWindow(_desktop, 0, 0, 1, 1);
            _closingOwner.PushModalWindow(window);
            _closingOwner.RemoveModalWindow(window);
        }

        // The screens pushed above this one must not give the focus back to it.
        for (int i = 0; i < _screens.Count; i++)
        {
            if (_focusBefore.TryGetValue(_screens[i], out var focus) && IsInWindowsOf(screen, focus.Element))
            {
                if (focusBefore is { } older)
                {
                    _focusBefore[_screens[i]] = older;
                }
                else
                {
                    _focusBefore.Remove(_screens[i]);
                }
            }
        }

        if (hadFocus && focusBefore is { } focusBack)
        {
            focusBack.Element.RestoreFocus(focusBack.WasShown);
            _focusBeingRestored = focusBack;
        }
    }

    private static bool IsInWindowsOf(IUIScreen screen, MGElement element)
    {
        for (var window = element?.SelfOrParentWindow; window != null; window = window.ParentWindow)
        {
            foreach (var screenWindow in screen.GetWindows())
            {
                if (ReferenceEquals(screenWindow, window))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Takes the first occurrence of <paramref name="screen"/> off the list, as <see cref="List{T}.Remove"/> does.</summary>
    /// <returns>False when the screen was not on the stack.</returns>
    private bool RemoveFromList(IUIScreen screen)
    {
        int index = _screens.IndexOf(screen);
        if (index < 0)
        {
            return false;
        }

        RemoveAt(index);
        return true;
    }

    /// <summary>The one place a screen leaves the list, so that a removal during <see cref="Update"/> skips no screen.</summary>
    private void RemoveAt(int index)
    {
        _screens.RemoveAt(index);

        if (index <= _updateIndex)
        {
            _updateIndex--;
        }

        TellScreens();
    }

    /// <summary>The list changed: tells the screens who gets the keys now.</summary>
    private void TellScreens()
    {
        _ownedFocus = null;
        _focusOwner = null;
        TellSubmitScreen();
    }

    /// <summary>Tells the screens that ask for it whether they get <c>Submit</c>. Allocation-free: every update.</summary>
    private void TellSubmitScreen()
    {
        IUIScreen submitScreen = SubmitScreen;
        for (int i = 0; i < _screens.Count; i++)
        {
            if (_screens[i] is IScreenStackObserver observer)
            {
                observer.OnSubmitScreenChanged(ReferenceEquals(_screens[i], submitScreen));
            }
        }
    }

    /// <summary>Pops every screen from the stack.</summary>
    public void Clear()
    {
        while (_screens.Count > 0)
            Pop();
    }

    /// <summary>Pops every screen because the view goes away, and tells those that ask for it.</summary>
    internal void CloseView()
    {
        while (_screens.Count > 0)
        {
            (Pop() as IScreenStackObserver)?.OnViewClosed();
        }
    }

    /// <summary>Not left to <see cref="IUIScreen.Hide"/>, which a screen can override without calling its base (ADR-0435).</summary>
    internal static void EndWorldAttachments(IUIScreen screen) => (screen as XamlUIScreenBase)?.EndWorldAttachments();

    /// <summary>
    /// Puts the elements attached to the world by every <see cref="XamlUIScreenBase"/> on the stack at their place, frozen or not:
    /// the camera can move under a modal screen (ADR-0435).
    /// </summary>
    /// <param name="viewProjection">The camera the view is drawn with.</param>
    /// <param name="surface">The bounds of the desktop.</param>
    internal void PlaceWorldAttachments(in Matrix viewProjection, Rectangle surface)
    {
        for (int i = 0; i < _screens.Count; i++)
        {
            if (_screens[i] is XamlUIScreenBase xamlScreen)
            {
                xamlScreen.PlaceWorldAttachments(in viewProjection, surface);
            }
        }
    }

    /// <summary>What <see cref="PlaceWorldAttachments"/> is for an interface drawn without a camera: the elements stay hidden.</summary>
    internal void HideWorldAttachments()
    {
        for (int i = 0; i < _screens.Count; i++)
        {
            if (_screens[i] is XamlUIScreenBase xamlScreen)
            {
                xamlScreen.HideWorldAttachments();
            }
        }
    }

    /// <summary>
    /// Tells every <see cref="XamlUIScreenBase"/> on the stack the bounds of the desktop, frozen or not: a screen
    /// under a modal one still has to follow the window.
    /// </summary>
    public void NotifyScreenBounds(Rectangle bounds)
    {
        for (int i = 0; i < _screens.Count; i++)
        {
            if (_screens[i] is XamlUIScreenBase xamlScreen)
            {
                xamlScreen.NotifyScreenBounds(bounds, DesignResolution);
            }
        }
    }

    // ---- Update ----

    /// <summary>
    /// Updates the stack according to the modal-blocking rule.
    /// If a modal screen exists, only screens at or above its index are updated.
    /// A screen may change the stack during its update (ADR-0453): a screen pushed is updated on this frame, a screen
    /// removed before the loop reaches it is not, and a removal skips none of the screens that stay.
    /// </summary>
    public void Update(GameTime gameTime)
    {
        // The desktop was updated just before.
        _focusBeingRestored = null;

        if (_screens.Count == 0)
        {
            return;
        }

        TellSubmitScreen();

        // Find the topmost blocking screen (freezes everything below it).
        int startIndex = TopBlockingScreen != null ? _screens.IndexOf(TopBlockingScreen) : 0;

        for (int i = 0; i < startIndex; i++)
        {
            if (_screens[i] is DataDrivenScreen frozen)
            {
                frozen.FollowFocusWhileFrozen();
            }
        }

        try
        {
            for (_updateIndex = startIndex; _updateIndex < _screens.Count; _updateIndex++)
            {
                _screens[_updateIndex].Update(gameTime);
            }
        }
        finally
        {
            _updateIndex = -1;
        }
    }
}
