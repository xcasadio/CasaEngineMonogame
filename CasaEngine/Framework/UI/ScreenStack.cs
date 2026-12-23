using CasaEngine.Framework.UI.MGUI;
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
    private readonly List<IUIScreen> _screens = new();

    // Index of the screen Update is updating, -1 outside its loop. A removal at or below it steps it back one, so that
    // the loop reaches the screen that followed the removed one instead of skipping it (ADR-0405).
    private int _updateIndex = -1;

    public ScreenStack(UIRoot root) => _root = root;

    /// <summary>
    /// The resolution the screens of this view are written at (ADR-0079, ADR-0411), null when the project does not set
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
    /// True while the screen at the top declares a suspension through <see cref="IUIScreenInputPolicy"/> -- a data-driven
    /// screen that waits for a fade or its animations (ADR-0081), or a screen written in code (ADR-0414) -- which stops the
    /// keyboard, the gamepad and the mouse. Only the top counts: a suspended screen with another one above it has no say
    /// over that one's navigation. Read every frame rather than told, so nothing has to give the navigation back when a
    /// suspended screen is frozen or goes away.
    /// </summary>
    public bool IsNavigationSuspended => Top is IUIScreenInputPolicy { IsNavigationSuspended: true };

    /// <summary>
    /// The directions that move the focus, those the screen at the top declares through <see cref="IUIScreenInputPolicy"/>,
    /// all of them when it declares nothing (ADR-0337, ADR-0414). Read every frame, as <see cref="IsNavigationSuspended"/> is.
    /// </summary>
    public UIScreenNavigationDirections NavigationDirections
        => Top is IUIScreenInputPolicy policy ? policy.NavigationDirections : UIScreenNavigationDirections.All;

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

        // Initialize once.
        if (!_screens.Contains(screen))
        {
            if (screen is XamlUIScreenBase xamlScreen)
            {
                xamlScreen.DesignResolution = DesignResolution;
            }

            screen.Initialize(_root);
            foreach (var w in screen.GetWindows())
                _root.Desktop.Windows.Add(w);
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
        screen.Hide();

        foreach (var w in screen.GetWindows())
            _root.Desktop.Windows.Remove(w);

        return screen;
    }

    /// <summary>Removes a specific screen regardless of its stack position.</summary>
    public void Remove(IUIScreen screen)
    {
        if (!RemoveFromList(screen))
        {
            return;
        }

        screen.Hide();
        foreach (var w in screen.GetWindows())
            _root.Desktop.Windows.Remove(w);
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
    }

    /// <summary>Pops every screen from the stack.</summary>
    public void Clear()
    {
        while (_screens.Count > 0)
            Pop();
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
    /// A screen may change the stack during its update (ADR-0405): a screen pushed is updated on this frame, a screen
    /// removed before the loop reaches it is not, and a removal skips none of the screens that stay.
    /// </summary>
    public void Update(GameTime gameTime)
    {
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
