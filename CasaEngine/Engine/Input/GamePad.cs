using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Engine.Input;

public class GamePad
{
    private GamePadState _currentState, _previousState;

    private readonly PlayerIndex _playerIndex;

    // The state read with GamePadDeadZone.None (ADR-0342), read from the provider of the last Update the first time it is
    // asked for in an update, so that a game whose mappings never ask for it does not read the pad twice.
    private IGamePadStateProvider _stateProvider;
    private GamePadState _rawState;
    private bool _isRawStateRead;

    public GamePadState CurrentState => _currentState;

    public bool IsConnected => _currentState.IsConnected;

    public GamePadCapabilities Capabilities => Microsoft.Xna.Framework.Input.GamePad.GetCapabilities(_playerIndex);

    public bool Idle => _currentState.PacketNumber == _previousState.PacketNumber;

    public GamePadDeadZone DeadZoneMode { get; set; }

    public bool StartPressed => _currentState.Buttons.Start == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool BackPressed => _currentState.Buttons.Back == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool BigButtonPressed => _currentState.Buttons.BigButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool StartJustPressed => _currentState.Buttons.Start == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.Buttons.Start == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool BackJustPressed => _currentState.Buttons.Back == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.Buttons.Back == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool BigButtonJustPressed => _currentState.Buttons.BigButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.Buttons.BigButton == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool APressed => _currentState.Buttons.A == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool BPressed => _currentState.Buttons.B == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool XPressed => _currentState.Buttons.X == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool YPressed => _currentState.Buttons.Y == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool AJustPressed => _currentState.Buttons.A == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.Buttons.A == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool BJustPressed => _currentState.Buttons.B == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.Buttons.B == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool XJustPressed => _currentState.Buttons.X == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.Buttons.X == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool YJustPressed => _currentState.Buttons.Y == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.Buttons.Y == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool DPadLeftPressed => _currentState.DPad.Left == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool DPadRightPressed => _currentState.DPad.Right == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool DPadUpPressed => _currentState.DPad.Up == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool DPadDownPressed => _currentState.DPad.Down == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool DPadLeftJustPressed => _currentState.DPad.Left == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.DPad.Left == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool DPadRightJustPressed => _currentState.DPad.Right == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.DPad.Right == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool DPadUpJustPressed => _currentState.DPad.Up == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.DPad.Up == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool DPadDownJustPressed => _currentState.DPad.Down == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.DPad.Down == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public float LeftStickX => _currentState.ThumbSticks.Left.X;

    public float LeftStickY => _currentState.ThumbSticks.Left.Y;

    public float RightStickX => _currentState.ThumbSticks.Right.X;

    public float RightStickY => _currentState.ThumbSticks.Right.Y;

    public bool LeftStickPressed => _currentState.Buttons.LeftStick == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool LeftStickJustPressed => _currentState.Buttons.LeftStick == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.Buttons.LeftStick == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool RightStickPressed => _currentState.Buttons.RightStick == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool RightStickJustPressed => _currentState.Buttons.RightStick == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.Buttons.RightStick == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool LeftButtonPressed => _currentState.Buttons.LeftShoulder == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool LeftButtonJustPressed => _currentState.Buttons.LeftShoulder == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.Buttons.LeftShoulder == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public bool RightButtonPressed => _currentState.Buttons.RightShoulder == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public bool RightButtonJustPressed => _currentState.Buttons.RightShoulder == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.Buttons.RightShoulder == Microsoft.Xna.Framework.Input.ButtonState.Released;

    public float LeftTrigger => _currentState.Triggers.Left;

    public float RightTrigger => _currentState.Triggers.Right;

    /// <summary>
    /// The state of the pad read with <see cref="GamePadDeadZone.None"/>, whatever <see cref="DeadZoneMode"/> is: the
    /// values an axis dead zone of a mapping rescales (ADR-0342), so that MonoGame's dead zone does not add to it. It is
    /// read on the first access after an <see cref="Update"/>, from the same provider, and kept for the rest of the
    /// update; the default state before the first update.
    /// </summary>
    public GamePadState RawState
    {
        get
        {
            if (!_isRawStateRead)
            {
                _rawState = _stateProvider?.GetState(_playerIndex, GamePadDeadZone.None) ?? default;
                _isRawStateRead = true;
            }

            return _rawState;
        }
    }

    /// <summary>The left stick of <see cref="RawState"/>, with no dead zone.</summary>
    public Vector2 RawLeftStick => RawState.ThumbSticks.Left;

    /// <summary>The right stick of <see cref="RawState"/>, with no dead zone.</summary>
    public Vector2 RawRightStick => RawState.ThumbSticks.Right;

    /// <summary>The left trigger of <see cref="RawState"/>, with no dead zone.</summary>
    public float RawLeftTrigger => RawState.Triggers.Left;

    /// <summary>The right trigger of <see cref="RawState"/>, with no dead zone.</summary>
    public float RawRightTrigger => RawState.Triggers.Right;

    public GamePad(PlayerIndex playerIndex)
    {
        _playerIndex = playerIndex;
        DeadZoneMode = GamePadDeadZone.IndependentAxes;
    }

    public bool ButtonJustPressed(Buttons button) { return _currentState.IsButtonDown(button) && !_previousState.IsButtonDown(button); }

    public bool ButtonPressed(Buttons button) { return _currentState.IsButtonDown(button); }

    // What the game asked last, given back at the end of a suspension.
    private float _leftMotor;
    private float _rightMotor;
    private bool _isVibrationSuspended;

    /// <summary>What drives the motors: MonoGame, or what a test gives.</summary>
    internal Action<PlayerIndex, float, float> VibrationOutput { get; set; }
        = static (player, left, right) => Microsoft.Xna.Framework.Input.GamePad.SetVibration(player, left, right);

    public void SetVibration(float leftMotor, float rightMotor)
    {
        _leftMotor = leftMotor;
        _rightMotor = rightMotor;
        if (!_isVibrationSuspended)
        {
            VibrationOutput(_playerIndex, leftMotor, rightMotor);
        }
    }

    /// <summary>Stops the motors while the game is paused by a debug tool, then gives back what it asked.</summary>
    internal void SetVibrationSuspended(bool suspended)
    {
        if (_isVibrationSuspended == suspended)
        {
            return;
        }

        _isVibrationSuspended = suspended;
        if (_leftMotor != 0f || _rightMotor != 0f)
        {
            VibrationOutput(_playerIndex, suspended ? 0f : _leftMotor, suspended ? 0f : _rightMotor);
        }
    }

    /// <summary>The motors were stopped for good: nothing to give back.</summary>
    internal void ForgetVibration()
    {
        _leftMotor = 0f;
        _rightMotor = 0f;
    }

    /// <summary>An update that reads nothing: nothing is just pressed, what is held stays held.</summary>
    internal void Replay()
    {
        _previousState = _currentState;
        // The raw state keeps what was read, or the filtered state: the device is not read now.
        _isRawStateRead = true;
    }

    /// <summary>Takes the hidden buttons out of what was read already, as if they had never been pressed.</summary>
    internal void Hide(HiddenPresses hidden)
    {
        _previousState = hidden.Without(_playerIndex, _previousState);
        _currentState = hidden.Without(_playerIndex, _currentState);
        _rawState = hidden.Without(_playerIndex, _rawState);
    }

    internal void Update(IGamePadStateProvider gamePadStateProvider)
    {
        _previousState = _currentState;
        _currentState = gamePadStateProvider.GetState(_playerIndex, DeadZoneMode);
        _stateProvider = gamePadStateProvider;
        // A pad already read with no dead zone gives its raw state at once.
        _isRawStateRead = DeadZoneMode == GamePadDeadZone.None;
        _rawState = _currentState;
    }
}