
using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.Input;

public class InputComponent : GameComponent
{
    private IKeyboardStateProvider _keyboardStateProvider;
    private IMouseStateProvider _mouseStateProvider;

    private readonly AxisManager _axisManager = new();

    // The presses the UI used, hidden from the game until their release (ADR-0547).
    private readonly HiddenPresses _hiddenPresses = new();

    // True while the game did not see the mouse move: paused, or taken by a tool.
    private bool _isMouseStill;
    public InputMappingManager InputMappingManager { get; } = new();

    public MouseManager MouseManager { get; } = new();
    public KeyboardManager KeyboardManager { get; } = new();
    public GamePadManager GamePadManager { get; } = new();
    public ViewInputContext CurrentViewInputContext { get; private set; } = ViewInputContext.Empty;

    /// <summary>
    /// Per-view input router. Set by <see cref="CasaEngineGame"/> after initialization.
    /// Provides player → view mapping and UI-first arbitration helpers.
    /// </summary>
    public InputRouter InputRouter { get; set; }

    public InputComponent(Game game)
        : base(game)
    {
        if (game == null)
        {
            throw new ArgumentNullException(nameof(game));
        }

        Game.Components.Add(this);

        UpdateOrder = (int)ComponentUpdateOrder.Input;

        SetProviders(new KeyboardStateProvider(), new MouseStateProvider(), new GamePadStateProvider());
    }

    public void SetProviders(IKeyboardStateProvider keyboardStateProvider, IMouseStateProvider mouseStateProvider, IGamePadStateProvider gamePadStateProvider)
    {
        _keyboardStateProvider = keyboardStateProvider;
        _mouseStateProvider = mouseStateProvider;
        _hiddenPresses.GamePads = gamePadStateProvider;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            lock (this)
            {
                Game.RemoveGameComponent<InputComponent>();
            }
        }

        base.Dispose(disposing);
    }

    public override void Update(GameTime gameTime)
    {
        var elapsedTime = GameTimeHelper.ConvertElapsedTimeToSeconds(gameTime);
        KeyboardState keyboardState;
        MouseState mouseState;

        if (InputRouter != null)
        {
            if (InputRouter.TryDispatchContext(out var routedContext))
            {
                CurrentViewInputContext = routedContext;
                keyboardState = routedContext.KeyboardState;
                mouseState = routedContext.MouseState;
            }
            else if (InputRouter.HasAnyRegisteredInputSources)
            {
                CurrentViewInputContext = ViewInputContext.Empty;
                keyboardState = new KeyboardState();
                mouseState = new MouseState();
            }
            else
            {
                CurrentViewInputContext = ViewInputContext.Empty;
                keyboardState = _keyboardStateProvider.GetState();
                mouseState = _mouseStateProvider.GetState();
            }
        }
        else
        {
            CurrentViewInputContext = ViewInputContext.Empty;
            keyboardState = _keyboardStateProvider.GetState();
            mouseState = _mouseStateProvider.GetState();
        }

        (Game as CasaEngineGame)?.UpdateDebugTools(keyboardState, mouseState);
        UpdateManagers(keyboardState, mouseState, elapsedTime);

        _axisManager.Update(KeyboardManager, MouseManager, GamePadManager, elapsedTime);
        InputMappingManager.Update(KeyboardManager, MouseManager, GamePadManager);

        base.Update(gameTime);
    }

    /// <summary>
    /// What the game receives. Paused, the managers get their own last state again: nothing is pressed and what is held stays
    /// held, so a step compares the devices with the last simulated frame. A tool that takes the keyboard or the mouse leaves
    /// them at rest for the game; the gamepad stays with the game (ADR-0486).
    /// </summary>
    private void UpdateManagers(KeyboardState keyboardState, MouseState mouseState, float elapsedTime)
    {
        // Paused too: a key released meanwhile is a new press afterwards.
        if (_hiddenPresses.HasKeys)
        {
            _hiddenPresses.FollowKeys(_keyboardStateProvider.GetState(), keyboardState);
        }

        _hiddenPresses.FollowGamePads();

        var game = Game as CasaEngineGame;
        if (game?.SimulationClock.IsFrameHalted == true)
        {
            GamePadManager.Replay();
            KeyboardManager.Update(KeyboardManager.State);
            MouseManager.Update(MouseManager.State);
            _isMouseStill = true;
            return;
        }

        var capture = game?.DebugInputCapture ?? DebugInputCapture.None;
        if ((capture & DebugInputCapture.Keyboard) != 0)
        {
            keyboardState = default;
        }
        else if (game != null)
        {
            keyboardState = game.WithoutHeldDebugKeys(keyboardState);
        }

        bool isMouseTaken = (capture & DebugInputCapture.Mouse) != 0;
        if (isMouseTaken)
        {
            mouseState = MouseAtRest(MouseManager.State);
        }
        else if (_isMouseStill)
        {
            // The mouse moved while the game could not see it: it starts from where it is now.
            MouseManager.Rebase(mouseState);
        }

        _isMouseStill = isMouseTaken;
        GamePadManager.Update(_hiddenPresses, elapsedTime);
        KeyboardManager.Update(_hiddenPresses.Without(keyboardState));
        MouseManager.Update(mouseState);
    }

    /// <summary>
    /// Hides a press the UI used from the game until its release on the device (ADR-0547): from the managers, the mappings and
    /// everything that reads them. The UI polls the gamepad apart, so the managers may have read the press just before: it is
    /// taken back.
    /// </summary>
    internal void HideUntilReleased(KeyButton input, PlayerIndex gamePad)
    {
        _hiddenPresses.Hide(input, gamePad);
        KeyboardManager.Hide(_hiddenPresses);
        GamePadManager.GetGamePad(gamePad).Hide(_hiddenPresses);
        InputMappingManager.ReadAgain(KeyboardManager, MouseManager, GamePadManager);
    }

    /// <summary><paramref name="last"/> with its position and wheels, and every button released.</summary>
    internal static MouseState MouseAtRest(MouseState last)
        => new(last.X, last.Y, last.ScrollWheelValue, ButtonState.Released, ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, last.HorizontalScrollWheelValue);

    public KeyboardState Keyboard => KeyboardManager.State;
    public MouseState MouseState => MouseManager.State;

    public void SetFallbackInputSource(IWindowInputSource windowInputSource)
    {
        if (InputRouter != null)
        {
            InputRouter.RegisterFallbackInput(windowInputSource);
            return;
        }

        if (windowInputSource is not IKeyboardStateProvider keyboardStateProvider
            || windowInputSource is not IMouseStateProvider mouseStateProvider)
        {
            throw new InvalidOperationException("Fallback input source must implement keyboard and mouse state providers.");
        }

        SetProviders(keyboardStateProvider, mouseStateProvider, new GamePadStateProvider());
    }
}