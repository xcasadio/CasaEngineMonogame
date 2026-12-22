using CasaEngine.Engine.Input;
using Microsoft.Xna.Framework.Input;
using GamePad = CasaEngine.Engine.Input.GamePad;

namespace CasaEngine.Framework.Input;

/// <summary>
/// One input an <see cref="InputMapping"/> entry binds in its <see cref="InputMapping.AdditionalBindings"/> (ADR-0336):
/// a key or a button, as <see cref="InputMapping.KeyButton"/> is, or one half of a gamepad axis, held while the value of
/// the axis, negated when <see cref="Invert"/> is true, reaches <see cref="DeadZone"/>.
/// </summary>
public sealed class InputBinding
{
    /// <summary>The threshold of a half axis when the file does not say, the default of <see cref="InputMapping.DeadZone"/>.</summary>
    public const float DefaultDeadZone = 0.75f;

    private InputBinding(KeyButton keyButton, AnalogAxis analogAxis, bool invert, float deadZone)
    {
        KeyButton = keyButton;
        AnalogAxis = analogAxis;
        Invert = invert;
        DeadZone = deadZone;
    }

    /// <summary>The key or the button, null for a half axis.</summary>
    public KeyButton KeyButton { get; }

    /// <summary>True when this binding is one half of an axis.</summary>
    public bool IsHalfAxis => KeyButton == null;

    /// <summary>The axis of a half axis. Meaningless for a key or a button.</summary>
    public AnalogAxis AnalogAxis { get; }

    /// <summary>True when a half axis is held on the negative side of its axis.</summary>
    public bool Invert { get; }

    /// <summary>The value a half axis must reach to be held, greater than 0 and at most 1.</summary>
    public float DeadZone { get; }

    /// <summary>A binding of a key or a button.</summary>
    public static InputBinding ForKeyButton(KeyButton keyButton)
    {
        ArgumentNullException.ThrowIfNull(keyButton);
        return new InputBinding(keyButton, default, false, DefaultDeadZone);
    }

    /// <summary>A binding of one half of a gamepad axis.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="analogAxis"/> is not a gamepad axis, or <paramref name="deadZone"/> is not greater than 0 and at most 1.
    /// </exception>
    public static InputBinding ForHalfAxis(AnalogAxis analogAxis, bool invert, float deadZone = DefaultDeadZone)
    {
        if (!IsGamePadAxis(analogAxis))
        {
            throw new ArgumentOutOfRangeException(nameof(analogAxis), analogAxis, "A half axis binds a gamepad axis: a mouse axis has no fixed range.");
        }

        if (!(deadZone > 0f && deadZone <= 1f))
        {
            throw new ArgumentOutOfRangeException(nameof(deadZone), deadZone, "The threshold of a half axis must be greater than 0 and at most 1.");
        }

        return new InputBinding(null, analogAxis, invert, deadZone);
    }

    /// <summary>True for the axes a half axis may bind: the two sticks and the triggers.</summary>
    public static bool IsGamePadAxis(AnalogAxis analogAxis)
        => analogAxis is AnalogAxis.LeftStickX or AnalogAxis.LeftStickY or AnalogAxis.RightStickX or AnalogAxis.RightStickY or AnalogAxis.Triggers;

    /// <summary>
    /// The value of a gamepad axis in <paramref name="state"/>, from -1 to 1. <see cref="AnalogAxis.Triggers"/> is the
    /// right trigger minus the left one, as an analog <see cref="InputMapping"/> reads it. 0 for a mouse axis.
    /// </summary>
    public static float ReadGamePadAxis(AnalogAxis analogAxis, GamePadState state)
        => analogAxis switch
        {
            AnalogAxis.LeftStickX => state.ThumbSticks.Left.X,
            AnalogAxis.LeftStickY => state.ThumbSticks.Left.Y,
            AnalogAxis.RightStickX => state.ThumbSticks.Right.X,
            AnalogAxis.RightStickY => state.ThumbSticks.Right.Y,
            AnalogAxis.Triggers => state.Triggers.Right - state.Triggers.Left,
            _ => 0f,
        };

    /// <summary>True when a half axis is held at <paramref name="axisValue"/>, the raw value of its axis.</summary>
    public bool IsHeldAt(float axisValue)
        => (Invert ? -axisValue : axisValue) >= DeadZone;

    /// <summary>True when the binding is held on the devices.</summary>
    public bool IsPressed(KeyboardManager keyboardManager, MouseManager mouseManager, GamePad gamePad)
        => IsHalfAxis
            ? IsHeldAt(ReadGamePadAxis(AnalogAxis, gamePad.CurrentState))
            : KeyButton.IsPressed(keyboardManager, mouseManager, gamePad);
}
