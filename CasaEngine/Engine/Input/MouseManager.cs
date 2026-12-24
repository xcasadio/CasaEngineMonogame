using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Engine.Input;

public class MouseManager
{
    private MouseState _currentState, _previousState;
    private int _deltaX, _deltaY;
    private int _positionX, _positionY;
    private int _wheelDelta, _wheelValue;

    public MouseState State => _currentState;

    /// <summary>True on the update where the inputs return: every button down is held, none is newly pressed (ADR-0430).</summary>
    internal bool IsReturning { get; private set; }

    public Point Position => new(_currentState.X, _currentState.Y);
    public float DeltaX => _deltaX;
    public float DeltaY => _deltaY;
    public bool HasMoved => Math.Abs(_deltaX) > 1 || Math.Abs(_deltaY) > 1;

    public bool LeftButtonPressed => _currentState.LeftButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
    public bool RightButtonPressed => _currentState.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
    public bool MiddleButtonPressed => _currentState.MiddleButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
    public bool XButton1Pressed => _currentState.XButton1 == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
    public bool XButton2Pressed => _currentState.XButton2 == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
    public bool LeftButtonJustPressed => _currentState.LeftButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.LeftButton == Microsoft.Xna.Framework.Input.ButtonState.Released;
    public bool RightButtonJustPressed => _currentState.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Released;
    public bool MiddleButtonJustPressed => _currentState.MiddleButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.MiddleButton == Microsoft.Xna.Framework.Input.ButtonState.Released;
    public bool XButton1JustPressed => _currentState.XButton1 == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.XButton1 == Microsoft.Xna.Framework.Input.ButtonState.Released;
    public bool XButton2JustPressed => _currentState.XButton2 == Microsoft.Xna.Framework.Input.ButtonState.Pressed && _previousState.XButton2 == Microsoft.Xna.Framework.Input.ButtonState.Released;
    public bool LeftButtonJustReleased => _currentState.LeftButton == Microsoft.Xna.Framework.Input.ButtonState.Released && _previousState.LeftButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
    public bool RightButtonJustReleased => _currentState.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Released && _previousState.RightButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
    public bool MiddleButtonJustReleased => _currentState.MiddleButton == Microsoft.Xna.Framework.Input.ButtonState.Released && _previousState.MiddleButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
    public bool XButton1JustReleased => _currentState.XButton1 == Microsoft.Xna.Framework.Input.ButtonState.Released && _previousState.XButton1 == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
    public bool XButton2JustReleased => _currentState.XButton2 == Microsoft.Xna.Framework.Input.ButtonState.Released && _previousState.XButton2 == Microsoft.Xna.Framework.Input.ButtonState.Pressed;

    public int WheelDelta => _wheelDelta;
    public int WheelValue => _wheelValue;

    public bool MouseInsideRectangle(Rectangle rectangle)
    {
        return _positionX >= rectangle.X &&
               _positionY >= rectangle.Y &&
               _positionX < rectangle.Right &&
               _positionY < rectangle.Bottom;
    }

    public bool ButtonJustPressed(MouseButtons mouseButton)
    {
        return mouseButton switch
        {
            MouseButtons.LeftButton => LeftButtonJustPressed,
            MouseButtons.MiddleButton => MiddleButtonJustPressed,
            MouseButtons.RightButton => RightButtonJustPressed,
            MouseButtons.XButton1 => XButton1JustPressed,
            MouseButtons.XButton2 => XButton2JustPressed,
            _ => throw new ArgumentOutOfRangeException(nameof(mouseButton))
        };
    }

    public bool ButtonPressed(MouseButtons button)
    {
        return button switch
        {
            MouseButtons.LeftButton => LeftButtonPressed,
            MouseButtons.MiddleButton => MiddleButtonPressed,
            MouseButtons.RightButton => RightButtonPressed,
            MouseButtons.XButton1 => XButton1Pressed,
            _ => XButton2Pressed
        };
    }

    /// <param name="isReturning">True when this state is the first one after a time without inputs (ADR-0430).</param>
    internal void Update(MouseState mouseState, bool isReturning = false)
    {
        IsReturning = isReturning;
        _previousState = isReturning ? mouseState : _currentState;
        _currentState = mouseState;

        // The position before a return is not one of the mouse: there is no move to measure.
        _deltaX = isReturning ? 0 : _currentState.X - _positionX;
        _deltaY = isReturning ? 0 : _currentState.Y - _positionY;
        _positionX = _currentState.X;
        _positionY = _currentState.Y;

        _wheelDelta = isReturning ? 0 : _currentState.ScrollWheelValue - _wheelValue;
        _wheelValue = _currentState.ScrollWheelValue;
    }

    /// <summary>Takes the empty state of an update without inputs: the buttons are released, and the mouse does not move.</summary>
    internal void UpdateWithoutInputs()
    {
        Update(default);
        _deltaX = 0;
        _deltaY = 0;
        _wheelDelta = 0;
    }
}
