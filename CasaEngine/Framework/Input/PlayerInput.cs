using CasaEngine.Engine.Input;
using CasaEngine.Framework.Gameplay;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.Input;

/// <summary>
/// Per-player input facade for gameplay code. Reads are filtered through three gates:
/// (1) <see cref="PlayerController.IsInputEnable"/>, (2) per-view routing via
/// <see cref="InputRouter"/> (the player's assigned view must be the one currently
/// receiving input), and (3) UI-first arbitration (MGUI capture wins over gameplay).
///
/// V1 limitation: <see cref="GetButtonState"/> treats keyboard and gamepad mappings as a
/// single button; it is only suppressed by keyboard/UI capture when no gamepad is connected
/// for this player, so a mixed keyboard+gamepad mapping may still read the gamepad side while
/// the keyboard side is captured by UI.
/// </summary>
public sealed class PlayerInput
{
    private readonly PlayerController _playerController;
    private readonly KeyboardManager _keyboardManager;
    private readonly MouseManager _mouseManager;
    private readonly GamePadManager _gamePadManager;
    private readonly InputMappingManager _inputMappingManager;
    private readonly Func<InputRouter> _inputRouterAccessor;
    private readonly PlayerInputMappings _playerInputMappings;

    public PlayerInput(PlayerController playerController, InputComponent inputComponent)
        : this(
            playerController,
            RequireInputComponent(inputComponent).KeyboardManager,
            inputComponent.MouseManager,
            inputComponent.GamePadManager,
            inputComponent.InputMappingManager,
            () => inputComponent.InputRouter,
            inputComponent.PlayerInputMappings)
    {
    }

    internal PlayerInput(
        PlayerController playerController,
        KeyboardManager keyboardManager,
        MouseManager mouseManager,
        GamePadManager gamePadManager,
        InputMappingManager inputMappingManager,
        Func<InputRouter> inputRouterAccessor,
        PlayerInputMappings playerInputMappings = null)
    {
        ArgumentNullException.ThrowIfNull(playerController);
        _playerController = playerController;
        _keyboardManager = keyboardManager;
        _mouseManager = mouseManager;
        _gamePadManager = gamePadManager;
        _inputMappingManager = inputMappingManager;
        _inputRouterAccessor = inputRouterAccessor;
        _playerInputMappings = playerInputMappings;
        TakeCharge();
    }

    /// <summary>Makes this facade the one that says when the input of its player is closed, for the input sequences (ADR-0400).</summary>
    internal void TakeCharge() => _playerInputMappings?.Register(this);

    private static InputComponent RequireInputComponent(InputComponent inputComponent)
    {
        ArgumentNullException.ThrowIfNull(inputComponent);
        return inputComponent;
    }

    public PlayerIndex PlayerIndex => _playerController.PlayerIndex;

    public bool IsInputEnabled => _playerController.IsInputEnable;

    /// <summary>
    /// True when this player is allowed to read keyboard input: input is enabled for the
    /// player, no UI has captured the keyboard for the player's view, and the current input
    /// snapshot is either a shared fallback (no per-view routing active) or routed to the
    /// player's own view.
    /// </summary>
    public bool IsKeyboardAvailable
    {
        get
        {
            if (!IsInputEnabled)
            {
                return false;
            }

            var router = _inputRouterAccessor();
            if (router == null)
            {
                return true;
            }

            var view = router.GetRenderViewForPlayer(PlayerIndex);
            if (view != null && router.IsKeyboardCapturedByUI(view))
            {
                return false;
            }

            var contextViewId = router.CurrentInputContext.ViewId;
            if (contextViewId.IsEmpty)
            {
                return true;
            }

            if (view == null)
            {
                return false;
            }

            return contextViewId == view.Id;
        }
    }

    /// <summary>
    /// True when this player is allowed to read mouse input. Same gating as
    /// <see cref="IsKeyboardAvailable"/>, except UI capture is tested with
    /// <see cref="InputRouter.IsMouseHandledByUI"/>.
    /// </summary>
    public bool IsMouseAvailable
    {
        get
        {
            if (!IsInputEnabled)
            {
                return false;
            }

            var router = _inputRouterAccessor();
            if (router == null)
            {
                return true;
            }

            var view = router.GetRenderViewForPlayer(PlayerIndex);
            if (view != null && router.IsMouseHandledByUI(view))
            {
                return false;
            }

            var contextViewId = router.CurrentInputContext.ViewId;
            if (contextViewId.IsEmpty)
            {
                return true;
            }

            if (view == null)
            {
                return false;
            }

            return contextViewId == view.Id;
        }
    }

    public bool IsGamePadAvailable => IsInputEnabled;

    public bool IsKeyPressed(Keys key) => IsKeyboardAvailable && _keyboardManager.IsKeyPressed(key);

    public bool IsKeyJustPressed(Keys key) => IsKeyboardAvailable && _keyboardManager.IsKeyJustPressed(key);

    public bool IsKeyReleased(Keys key) => IsKeyboardAvailable && _keyboardManager.IsKeyReleased(key);

    public Point MousePosition => IsMouseAvailable ? _mouseManager.Position : Point.Zero;

    public bool LeftButtonPressed => IsMouseAvailable && _mouseManager.LeftButtonPressed;

    public bool LeftButtonJustPressed => IsMouseAvailable && _mouseManager.LeftButtonJustPressed;

    public bool RightButtonPressed => IsMouseAvailable && _mouseManager.RightButtonPressed;

    public bool RightButtonJustPressed => IsMouseAvailable && _mouseManager.RightButtonJustPressed;

    public bool IsGamePadConnected => IsGamePadAvailable && _gamePadManager.IsGamePadConnected(PlayerIndex);

    public GamePadState GamePadState => IsGamePadAvailable ? _gamePadManager.GamePadState(PlayerIndex) : new GamePadState();

    public bool IsButtonJustPressed(Buttons button) => IsGamePadAvailable && IsGamePadConnected && _gamePadManager.GetGamePad(PlayerIndex).ButtonJustPressed(button);

    public Vector2 ThumbStickLeft => IsGamePadAvailable ? GamePadState.ThumbSticks.Left : Vector2.Zero;

    /// <summary>
    /// The state of an action: the one of this player when the project names a player input mapping that declares it
    /// (ADR-0398), else the one of the shared <see cref="InputMappingManager"/>. The name of an input sequence of that mapping
    /// (ADR-0400) reads the same way: just pressed on the update that completes it, then pressed while the action of its last
    /// press is held, with a value of 0.
    /// </summary>
    /// <exception cref="InvalidOperationException">Neither declares the action.</exception>
    /// <remarks>Returns a new object at each call. <see cref="IsActionPressed"/>, <see cref="IsActionJustPressed"/> and
    /// <see cref="GetActionValue"/> read the same state and allocate nothing.</remarks>
    public Engine.Input.ButtonState GetButtonState(string name)
    {
        var action = ReadAction(name);
        return new Engine.Input.ButtonState { IsKeyPressed = action.IsPressed, IsKeyJustPressed = action.IsJustPressed, Value = action.Value };
    }

    /// <summary>True while the action is pressed. Same rules as <see cref="GetButtonState"/>.</summary>
    /// <exception cref="InvalidOperationException">No action has this name.</exception>
    public bool IsActionPressed(string name) => ReadAction(name).IsPressed;

    /// <summary>True on the update the action becomes pressed. Same rules as <see cref="GetButtonState"/>.</summary>
    /// <exception cref="InvalidOperationException">No action has this name.</exception>
    public bool IsActionJustPressed(string name) => ReadAction(name).IsJustPressed;

    /// <summary>The value of an analog action, 0 for another. Same rules as <see cref="GetButtonState"/>.</summary>
    /// <exception cref="InvalidOperationException">No action has this name.</exception>
    public float GetActionValue(string name) => ReadAction(name).Value;

    /// <summary>
    /// Takes the last press of an action of this player, or the last completion of one of its input sequences (ADR-0400), when it
    /// is recent and nobody took it. The same press then cannot be taken again: neither by its action, nor by another sequence
    /// that it ended. Ask for the most important one first. The other reads do not see what was taken. Allocates nothing.
    /// </summary>
    /// <param name="withinSeconds">How old the press may be, in seconds of real time. 0 accepts the last input update only.</param>
    /// <returns>False when there is nothing to take, and while this player may not read input.</returns>
    /// <exception cref="InvalidOperationException">The input mapping of the players declares neither an action nor a sequence of
    /// this name. The presses of the shared <see cref="InputMappingManager"/> have no time.</exception>
    public bool TryConsumeAction(string name, float withinSeconds)
    {
        if (!(withinSeconds >= 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(withinSeconds), withinSeconds, "The time must be 0 or more.");
        }

        if (!CanReadActions)
        {
            return false;
        }

        bool isKnown = false;
        if (_playerInputMappings != null && _playerInputMappings.TryConsume(PlayerIndex, name, withinSeconds, out isKnown))
        {
            return true;
        }

        if (isKnown)
        {
            return false;
        }

        throw new InvalidOperationException(_inputMappingManager.TryGet(name, out _)
            ? $"Input: '{name}' is an action of the shared list, whose presses have no time. Declare it in the player input mapping to take it."
            : $"Input: the player input mapping has no action and no sequence named '{name}'.");
    }

    /// <summary>True when the gates of this player let it read actions now.</summary>
    internal bool CanReadActions => IsInputEnabled && (IsKeyboardAvailable || IsGamePadConnected);

    private readonly record struct ActionReading(bool IsPressed, bool IsJustPressed, float Value)
    {
        public ActionReading(InputMapping action)
            : this(action.Pressed, action.Pressed && !action.PressedPreviousFrame, action.Value)
        {
        }
    }

    // Nothing is pressed when the gates of this player are closed. The name is then not checked.
    private ActionReading ReadAction(string name)
    {
        if (!CanReadActions)
        {
            return default;
        }

        if (_playerInputMappings != null)
        {
            if (_playerInputMappings.TryGet(PlayerIndex, name, out var playerAction))
            {
                return new ActionReading(playerAction);
            }

            if (_playerInputMappings.TryReadSequence(PlayerIndex, name, out bool isPressed, out bool isJustPressed))
            {
                return new ActionReading(isPressed, isJustPressed, 0f);
            }
        }

        if (_inputMappingManager.TryGet(name, out var action))
        {
            return new ActionReading(action);
        }

        throw new InvalidOperationException("Input: the button named " + name + " does not exist.");
    }
}
