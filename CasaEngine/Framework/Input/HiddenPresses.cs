using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using XnaButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Framework.Input;

/// <summary>
/// The keys and pad buttons the UI used and the game must not read before their release (ADR-0569). It follows the devices only:
/// closing the screen, the view or the world that used a press does not show it again. Allocation-free once built.
/// </summary>
internal sealed class HiddenPresses : IGamePadStateProvider
{
    private const int KeyRoom = 256;

    // The directions of the sticks are left out: they are axes for the game, and no press of Submit binds one.
    private static readonly Buttons[] PadButtons =
    [
        Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.Back, Buttons.Start, Buttons.BigButton,
        Buttons.LeftShoulder, Buttons.RightShoulder, Buttons.LeftStick, Buttons.RightStick,
        Buttons.DPadUp, Buttons.DPadDown, Buttons.DPadLeft, Buttons.DPadRight, Buttons.LeftTrigger, Buttons.RightTrigger,
    ];

    private readonly Keys[] _keys = new Keys[KeyRoom];
    private readonly Keys[] _downKeys = new Keys[KeyRoom];
    private readonly Keys[] _keptKeys = new Keys[KeyRoom];
    private readonly Buttons[] _buttons = new Buttons[4];
    private int _keyCount;

    /// <summary>The provider <see cref="GetState"/> reads and takes the hidden buttons out of.</summary>
    public IGamePadStateProvider GamePads { get; set; }

    public bool HasKeys => _keyCount > 0;

    public void Hide(KeyButton input, PlayerIndex gamePad)
    {
        if (input.InputDevice == InputDevices.GamePad)
        {
            _buttons[(int)gamePad] |= input.GamePadButton;
        }
        else if (input.InputDevice == InputDevices.Keyboard && Array.IndexOf(_keys, input.KeyOnLayout(), 0, _keyCount) < 0)
        {
            _keys[_keyCount++] = input.KeyOnLayout();
        }
    }

    /// <summary>Forgets the keys released both on the keyboard and in what the game is given: a view may be given no keyboard at
    /// all, and a source may give keys the keyboard does not hold.</summary>
    public void FollowKeys(in KeyboardState keyboard, in KeyboardState given)
    {
        int kept = 0;
        for (int i = 0; i < _keyCount; i++)
        {
            if (keyboard.IsKeyDown(_keys[i]) || given.IsKeyDown(_keys[i]))
            {
                _keys[kept++] = _keys[i];
            }
        }

        _keyCount = kept;
    }

    /// <summary>Forgets the buttons released on the pads. Reads only a pad that has a hidden button.</summary>
    public void FollowGamePads()
    {
        for (int pad = 0; pad < _buttons.Length; pad++)
        {
            if (_buttons[pad] == 0)
            {
                continue;
            }

            GamePadState state = GamePads.GetState((PlayerIndex)pad, GamePadDeadZone.None);
            for (int i = 0; i < PadButtons.Length; i++)
            {
                if (!state.IsButtonDown(PadButtons[i]))
                {
                    _buttons[pad] &= ~PadButtons[i];
                }
            }
        }
    }

    public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone)
        => Without(playerIndex, GamePads.GetState(playerIndex, gamePadDeadZone));

    public KeyboardState Without(in KeyboardState keyboard)
    {
        if (_keyCount == 0)
        {
            return keyboard;
        }

        int count = keyboard.GetPressedKeyCount();
        keyboard.GetPressedKeys(_downKeys);
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            if (Array.IndexOf(_keys, _downKeys[i], 0, _keyCount) < 0)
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

    public GamePadState Without(PlayerIndex playerIndex, in GamePadState state)
    {
        Buttons hidden = _buttons[(int)playerIndex];
        if (hidden == 0 || !state.IsConnected)
        {
            return state;
        }

        Buttons down = 0;
        for (int i = 0; i < PadButtons.Length; i++)
        {
            if ((hidden & PadButtons[i]) == 0 && state.IsButtonDown(PadButtons[i]))
            {
                down |= PadButtons[i];
            }
        }

        return new GamePadState(
            state.ThumbSticks,
            new GamePadTriggers(
                (hidden & Buttons.LeftTrigger) != 0 ? 0f : state.Triggers.Left,
                (hidden & Buttons.RightTrigger) != 0 ? 0f : state.Triggers.Right),
            new GamePadButtons(down),
            new GamePadDPad(
                StateOf(down, Buttons.DPadUp),
                StateOf(down, Buttons.DPadDown),
                StateOf(down, Buttons.DPadLeft),
                StateOf(down, Buttons.DPadRight)));
    }

    private static XnaButtonState StateOf(Buttons down, Buttons button)
        => (down & button) != 0 ? XnaButtonState.Pressed : XnaButtonState.Released;
}
