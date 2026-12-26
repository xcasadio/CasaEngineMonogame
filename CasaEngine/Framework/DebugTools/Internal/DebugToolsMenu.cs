using CasaEngine.Framework.Application;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// The in-game menu of a game run alone: <see cref="DebugToolRegistry.MenuKey"/> opens and closes a window that shows the
/// <see cref="DebugToolsPanel"/>, drawn over everything. While open it takes the keyboard, and the mouse over it.
/// </summary>
internal sealed class DebugToolsMenu : IDisposable
{
    private const int Margin = 20;
    private const int Width = 420;
    private const int MaximumHeight = 560;
    // Room for every key of a keyboard: the state given to the game is rebuilt from these, with no allocation.
    private const int KeyRoom = 256;

    private readonly CasaEngineGame _game;
    private readonly Func<IDebugMenuHost> _createHost;

    // Created at the first opening, and kept.
    private IDebugMenuHost _host;
    private MGWindow _window;
    private DebugToolsTabs _panel;
    private bool _wasKeyDown;
    private bool _wasMousePressed;
    private bool _isGestureOnMenu;
    private bool _isHeld;
    private readonly Keys[] _heldKeys = new Keys[KeyRoom];
    private readonly Keys[] _downKeys = new Keys[KeyRoom];
    private readonly Keys[] _keptKeys = new Keys[KeyRoom];
    private int _heldKeyCount;
    private bool _wasPickDown;
    private bool _hasShownMouse;

    public DebugToolsMenu(CasaEngineGame game, Func<IDebugMenuHost> createHost)
    {
        _game = game;
        _createHost = createHost;
    }

    public bool IsOpen { get; private set; }

    /// <summary>
    /// The real devices of this frame: follows the menu key, and says what the menu takes. The frame that opens the menu still
    /// belongs to the game.
    /// </summary>
    public DebugInputCapture UpdateInput(in KeyboardState keyboard, in MouseState mouse)
    {
        var tools = _game.DebugTools;
        bool isEnabled = tools.IsEnabled && !_game.ExecutionPolicy.UseExternalViewManagement;

        // Closed by its own button.
        if (IsOpen && !_host.Desktop.Windows.Contains(_window))
        {
            IsOpen = false;
            _window = null;
            HideShownMouse();
        }

        var capture = IsOpen && isEnabled ? Capture(mouse) : DebugInputCapture.None;
        if (IsOpen && isEnabled)
        {
            capture |= Pick(mouse);
        }
        bool isKeyDown = isEnabled && keyboard.IsKeyDown(tools.MenuKey);
        if (!isEnabled)
        {
            Close();
        }
        else if (isKeyDown && !_wasKeyDown)
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        _wasKeyDown = isKeyDown;
        FollowHeldKeys(keyboard, (capture & DebugInputCapture.Keyboard) != 0, tools.MenuKey);
        if (!IsOpen)
        {
            _panel?.Entities.Follow();
        }

        // The game does not get a gesture the menu held before its buttons are all released, the menu closed or not.
        _isHeld = IsPressed(mouse) && (_isHeld || (capture & DebugInputCapture.Mouse) != 0);
        return _isHeld ? capture | DebugInputCapture.Mouse : capture;
    }

    /// <summary>
    /// The keyboard the game receives once the menu lets it go: a key the menu held when it closed stays away until it is
    /// released. The menu key, and a key pressed since, are the game's.
    /// </summary>
    public KeyboardState WithoutHeldKeys(in KeyboardState keyboard)
    {
        if (_heldKeyCount == 0)
        {
            return keyboard;
        }

        int count = keyboard.GetPressedKeyCount();
        keyboard.GetPressedKeys(_downKeys);
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            if (Array.IndexOf(_heldKeys, _downKeys[i], 0, _heldKeyCount) < 0)
            {
                _keptKeys[kept++] = _downKeys[i];
            }
        }

        if (kept == 0)
        {
            return default;
        }

        // The constructor reads the whole array: the same key again changes nothing.
        Array.Fill(_keptKeys, _keptKeys[0], kept, KeyRoom - kept);
        return new KeyboardState(_keptKeys, keyboard.CapsLock, keyboard.NumLock);
    }

    // While the menu takes the keyboard, what is down is its own; afterwards each of these keys leaves at its release.
    private void FollowHeldKeys(in KeyboardState keyboard, bool isTaken, Keys menuKey)
    {
        if (isTaken)
        {
            int count = keyboard.GetPressedKeyCount();
            keyboard.GetPressedKeys(_downKeys);
            _heldKeyCount = 0;
            for (int i = 0; i < count; i++)
            {
                if (_downKeys[i] != menuKey)
                {
                    _heldKeys[_heldKeyCount++] = _downKeys[i];
                }
            }

            return;
        }

        int still = 0;
        for (int i = 0; i < _heldKeyCount; i++)
        {
            if (keyboard.IsKeyDown(_heldKeys[i]))
            {
                _heldKeys[still++] = _heldKeys[i];
            }
        }

        _heldKeyCount = still;
    }

    /// <summary>True when the open menu covers a point of the window.</summary>
    public bool CoversPoint(Point position) => IsOpen && Covers(_window, position);

    /// <summary>In real time, paused or not.</summary>
    public void Update(GameTime gameTime)
    {
        if (IsOpen)
        {
            _panel.Update();
            _host.Update(gameTime);
        }
    }

    public void Draw()
    {
        if (IsOpen)
        {
            _host.Draw();
        }
    }

    public void Dispose()
    {
        Close();
        _host?.Dispose();
        _host = null;
    }

    private DebugInputCapture Capture(in MouseState mouse)
    {
        bool isOver = Covers(_window, mouse.Position);
        bool isPressed = IsPressed(mouse);

        // A gesture keeps the side it started on.
        if (isPressed && !_wasMousePressed)
        {
            _isGestureOnMenu = isOver;
        }

        _wasMousePressed = isPressed;
        return (isPressed ? _isGestureOnMenu : isOver)
            ? DebugInputCapture.Keyboard | DebugInputCapture.Mouse
            : DebugInputCapture.Keyboard;
    }

    private static bool IsPressed(in MouseState mouse)
        => mouse.LeftButton == ButtonState.Pressed || mouse.RightButton == ButtonState.Pressed
            || mouse.MiddleButton == ButtonState.Pressed;

    // While the entities are shown, a left click outside the menu chooses the entity under it; the game does not get it.
    private DebugInputCapture Pick(in MouseState mouse)
    {
        bool isDown = mouse.LeftButton == ButtonState.Pressed;
        bool isStart = isDown && !_wasPickDown;
        _wasPickDown = isDown;
        if (!_panel.IsEntitiesShown || !isDown || _isGestureOnMenu)
        {
            return DebugInputCapture.None;
        }

        if (isStart && _game.GameManager is { } manager)
        {
            _panel.Entities.Select(EntityPicker.At(manager.GameViews, mouse.Position)?.Id ?? Guid.Empty);
        }

        return DebugInputCapture.Mouse;
    }

    /// <summary>The tabs of the open menu; null before it was opened once.</summary>
    internal DebugToolsTabs Tabs => _panel;

    // The drop-down of a choice is a window nested in the menu, which may go beyond it.
    private static bool Covers(MGWindow window, Point position)
    {
        if (window.LayoutBounds.Contains(position))
        {
            return true;
        }

        var nested = window.NestedWindows;
        for (int i = 0; i < nested.Count; i++)
        {
            if (Covers(nested[i], position))
            {
                return true;
            }
        }

        return false;
    }

    private void Open()
    {
        _host ??= _createHost();
        if (_window == null)
        {
            int height = Math.Min(MaximumHeight, _game.ScreenSizeHeight - 2 * Margin);
            _window = new MGWindow(_host.Desktop, Margin, Margin, Width, Math.Max(height, 100)) { TitleText = "Debug tools" };
            _panel = new DebugToolsTabs(_window, _game.DebugTools, () => _game.GameManager?.CurrentWorld);
            _window.SetContent(_panel.Root);
        }

        _panel.Update();
        _host.Desktop.Windows.Add(_window);
        _wasMousePressed = false;
        IsOpen = true;

        // A game that hides the mouse gets it back while the menu is there to be clicked.
        if (!_host.IsMouseVisible)
        {
            _host.IsMouseVisible = true;
            _hasShownMouse = true;
        }
    }

    private void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
        _host.Desktop.Windows.Remove(_window);
        HideShownMouse();
    }

    private void HideShownMouse()
    {
        if (_hasShownMouse)
        {
            _hasShownMouse = false;
            _host.IsMouseVisible = false;
        }
    }
}
