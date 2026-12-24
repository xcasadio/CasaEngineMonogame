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
    private readonly Dictionary<IUIScreen, MGElement> _focusBefore = new();

    // The focus asked for by the last removal. MGUI gives it at its next update; a screen pushed before that has to know it.
    private MGElement _focusBeingRestored;

    // Never shown: see TakeOffDesktop. Created at the first removal.
    private MGWindow _closingOwner;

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

    /// <summary>Read-only ordered view of the stack (bottom = first, top = last).</summary>
    public IReadOnlyList<IUIScreen> Screens => _screens;

    /// <summary>The topmost screen, or null if the stack is empty.</summary>
    public IUIScreen Top => _screens.Count > 0 ? _screens[^1] : null;

    /// <summary>True if any screen on the stack blocks lower-priority engine consumers.</summary>
    public bool HasModalInput => _screens.Exists(static s => s.BlocksViewsBelow);

    /// <summary>
    /// True while the screen at the top waits for a fade, which stops the keyboard and the gamepad (ADR-0081). Only the
    /// top counts: a waiting screen with another one above it has no say over that one's navigation. Read every frame
    /// rather than told, so nothing has to give the navigation back when a waiting screen is frozen or goes away.
    /// </summary>
    public bool IsNavigationSuspended => Top is DataDrivenScreen { IsCommandSuspended: true };

    /// <summary>
    /// The directions that move the focus, those of the screen at the top when it is a <see cref="DataDrivenScreen"/>,
    /// all of them otherwise (ADR-0337). Read every frame, as <see cref="IsNavigationSuspended"/> is.
    /// </summary>
    public UIScreenNavigationDirections NavigationDirections
        => Top is DataDrivenScreen screen ? screen.NavigationDirections : UIScreenNavigationDirections.All;

    /// <summary>
    /// True while a selector of the screen at the top holds the focus: left and right then change its option (ADR-0463).
    /// Read every frame, as <see cref="IsNavigationSuspended"/> is.
    /// </summary>
    public bool IsHorizontalCaptured => Top is DataDrivenScreen { IsSelectorFocused: true };

    /// <summary>Moves the option of the focused selector of the screen at the top, by -1 for left or 1 for right.</summary>
    internal void StepFocusedSelector(int direction) => (Top as DataDrivenScreen)?.StepFocusedSelector(direction);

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

        if ((_desktop?.FocusedKeyboardHandler ?? _focusBeingRestored) is { } focused)
        {
            _focusBefore[screen] = focused;
        }

        // Initialize once.
        if (!_screens.Contains(screen))
        {
            screen.Initialize(_root);
            foreach (var w in screen.GetWindows())
                _desktop.Windows.Add(w);
        }

        _screens.Add(screen);
        screen.Show();
    }

    /// <summary>
    /// Puts a screen the caller built on the stack, with its window already on a desktop. For tests: <see cref="Push"/>
    /// needs a <see cref="UIRoot"/>, and that needs a graphics device.
    /// </summary>
    internal void PushBuilt(IUIScreen screen) => _screens.Add(screen);

    /// <summary>Takes a screen off the stack and nothing else. The other half of <see cref="PushBuilt"/>.</summary>
    internal void RemoveBuilt(IUIScreen screen) => _screens.Remove(screen);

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
        _screens.RemoveAt(_screens.Count - 1);
        TakeOffDesktop(screen);
        return screen;
    }

    /// <summary>Removes a specific screen regardless of its stack position.</summary>
    public void Remove(IUIScreen screen)
    {
        if (!_screens.Remove(screen))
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
        _focusBefore.Remove(screen, out var focusBefore);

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
            if (_focusBefore.TryGetValue(_screens[i], out var element) && IsInWindowsOf(screen, element))
            {
                if (focusBefore != null)
                {
                    _focusBefore[_screens[i]] = focusBefore;
                }
                else
                {
                    _focusBefore.Remove(_screens[i]);
                }
            }
        }

        if (hadFocus && focusBefore != null)
        {
            focusBefore.Focus();
            _focusBeingRestored = focusBefore;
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

    /// <summary>Pops every screen from the stack.</summary>
    public void Clear()
    {
        while (_screens.Count > 0)
            Pop();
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
                xamlScreen.NotifyScreenBounds(bounds);
            }
        }
    }

    // ---- Update ----

    /// <summary>
    /// Updates the stack according to the modal-blocking rule.
    /// If a modal screen exists, only screens at or above its index are updated.
    /// </summary>
    public void Update(GameTime gameTime)
    {
        // The desktop was updated just before.
        _focusBeingRestored = null;

        if (_screens.Count == 0)
        {
            return;
        }

        // Find the lowest blocking screen (blocks everything below it).
        int startIndex = TopBlockingScreen != null ? _screens.IndexOf(TopBlockingScreen) : 0;

        for (int i = 0; i < startIndex; i++)
        {
            if (_screens[i] is DataDrivenScreen frozen)
            {
                frozen.FollowFocusWhileFrozen();
            }
        }

        for (int i = startIndex; i < _screens.Count; i++)
            _screens[i].Update(gameTime);
    }
}
