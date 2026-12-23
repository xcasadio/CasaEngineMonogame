using CasaEngine.Engine.Input;
using Microsoft.Xna.Framework.Input;
using GamePad = CasaEngine.Engine.Input.GamePad;

namespace CasaEngine.Framework.Input;

/// <summary>
/// One input an <see cref="InputMapping"/> entry binds in its <see cref="InputMapping.AdditionalBindings"/> (ADR-0336):
/// a key or a button, as <see cref="InputMapping.KeyButton"/> is, or one half of a gamepad axis, held while the value of
/// the axis, negated when <see cref="Invert"/> is true, reaches <see cref="DeadZone"/>. Once held, a half axis is released
/// only below <see cref="ReleasePoint"/>, a fraction <see cref="ReleaseThreshold"/> of <see cref="DeadZone"/>, so a stick
/// that rests on the threshold does not flicker (ADR-0338). A half axis with an <see cref="AxisDeadZone"/> reads the raw
/// axis through it first (ADR-0342): raw value, dead zone, <see cref="Invert"/>, then the press and release thresholds.
/// </summary>
public sealed class InputBinding
{
    /// <summary>The threshold of a half axis when the file does not say, the default of <see cref="InputMapping.DeadZone"/>.</summary>
    public const float DefaultDeadZone = 0.75f;

    /// <summary>
    /// The fraction of <see cref="DeadZone"/> below which a held half axis is released, when the file does not say. The same
    /// value as the source default of Unity's <c>InputSettings.buttonReleaseThreshold</c>, which plays the same part.
    /// </summary>
    public const float DefaultReleaseThreshold = 0.75f;

    private InputBinding(KeyButton keyButton, AnalogAxis analogAxis, bool invert, float deadZone, float releaseThreshold, AxisDeadZone axisDeadZone = null)
    {
        AxisDeadZone = axisDeadZone;
        KeyButton = keyButton;
        AnalogAxis = analogAxis;
        Invert = invert;
        DeadZone = deadZone;
        ReleaseThreshold = releaseThreshold;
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

    /// <summary>
    /// The fraction of <see cref="DeadZone"/> below which a held half axis is released, greater than 0 and at most 1. 1 releases
    /// it below the threshold it was pressed at, with no hysteresis.
    /// </summary>
    public float ReleaseThreshold { get; }

    /// <summary>The value below which a held half axis is released: <see cref="DeadZone"/> times <see cref="ReleaseThreshold"/>.</summary>
    public float ReleasePoint => DeadZone * ReleaseThreshold;

    /// <summary>
    /// The continuous dead zone of a half axis (key <c>axis_dead_zone</c>, ADR-0342), null when it has none. With one, the axis
    /// is read raw and rescaled through it before <see cref="Invert"/>, <see cref="DeadZone"/> and <see cref="ReleasePoint"/>
    /// apply to the rescaled value. Without one, the axis is read as MonoGame filters it.
    /// </summary>
    public AxisDeadZone AxisDeadZone { get; }

    /// <summary>A binding of a key or a button.</summary>
    public static InputBinding ForKeyButton(KeyButton keyButton)
    {
        ArgumentNullException.ThrowIfNull(keyButton);
        return new InputBinding(keyButton, default, false, DefaultDeadZone, DefaultReleaseThreshold);
    }

    /// <summary>A binding of one half of a gamepad axis.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="analogAxis"/> is not a gamepad axis, or <paramref name="deadZone"/> or <paramref name="releaseThreshold"/>
    /// is not greater than 0 and at most 1.
    /// </exception>
    public static InputBinding ForHalfAxis(AnalogAxis analogAxis, bool invert, float deadZone = DefaultDeadZone)
        => ForHalfAxis(analogAxis, invert, deadZone, DefaultReleaseThreshold);

    /// <summary>A binding of one half of a gamepad axis, released below <paramref name="releaseThreshold"/> times <paramref name="deadZone"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="analogAxis"/> is not a gamepad axis, or <paramref name="deadZone"/> or <paramref name="releaseThreshold"/>
    /// is not greater than 0 and at most 1.
    /// </exception>
    public static InputBinding ForHalfAxis(AnalogAxis analogAxis, bool invert, float deadZone, float releaseThreshold)
        => ForHalfAxis(analogAxis, invert, deadZone, releaseThreshold, null);

    /// <summary>
    /// A binding of one half of a gamepad axis, read raw through <paramref name="axisDeadZone"/> when it is not null, then
    /// pressed at <paramref name="deadZone"/> and released below <paramref name="releaseThreshold"/> times it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="analogAxis"/> is not a gamepad axis, <paramref name="deadZone"/> or <paramref name="releaseThreshold"/>
    /// is not greater than 0 and at most 1, or <paramref name="axisDeadZone"/> has a shape the axis does not accept.
    /// </exception>
    public static InputBinding ForHalfAxis(AnalogAxis analogAxis, bool invert, float deadZone, float releaseThreshold, AxisDeadZone axisDeadZone)
    {
        if (!IsGamePadAxis(analogAxis))
        {
            throw new ArgumentOutOfRangeException(nameof(analogAxis), analogAxis, "A half axis binds a gamepad axis: a mouse axis has no fixed range.");
        }

        if (!(deadZone > 0f && deadZone <= 1f))
        {
            throw new ArgumentOutOfRangeException(nameof(deadZone), deadZone, "The threshold of a half axis must be greater than 0 and at most 1.");
        }

        if (!(releaseThreshold > 0f && releaseThreshold <= 1f))
        {
            throw new ArgumentOutOfRangeException(nameof(releaseThreshold), releaseThreshold, "The release threshold of a half axis must be greater than 0 and at most 1.");
        }

        if (axisDeadZone != null && !AxisDeadZone.Accepts(analogAxis, axisDeadZone.Shape))
        {
            throw new ArgumentOutOfRangeException(nameof(axisDeadZone), axisDeadZone.Shape, "Triggers accept an Axial dead zone only.");
        }

        return new InputBinding(null, analogAxis, invert, deadZone, releaseThreshold, axisDeadZone);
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

    /// <summary>True when a released half axis is pressed at <paramref name="axisValue"/>, the raw value of its axis.</summary>
    public bool IsHeldAt(float axisValue) => IsHeldAt(axisValue, false);

    /// <summary>
    /// True when a half axis is held at <paramref name="axisValue"/>, the raw value of its axis: at or above <see cref="DeadZone"/>
    /// when it was released, at or above <see cref="ReleasePoint"/> when <paramref name="wasHeld"/>.
    /// </summary>
    public bool IsHeldAt(float axisValue, bool wasHeld)
        => (Invert ? -axisValue : axisValue) >= (wasHeld ? ReleasePoint : DeadZone);

    /// <summary>True when the binding is pressed on the devices, from released.</summary>
    public bool IsPressed(KeyboardManager keyboardManager, MouseManager mouseManager, GamePad gamePad)
        => IsPressed(keyboardManager, mouseManager, gamePad, false);

    /// <summary>True when the binding is held on the devices. <paramref name="wasHeld"/> only matters to a half axis.</summary>
    public bool IsPressed(KeyboardManager keyboardManager, MouseManager mouseManager, GamePad gamePad, bool wasHeld)
        => IsHalfAxis
            ? IsHeldAt(AxisDeadZone != null ? AxisDeadZone.Apply(AnalogAxis, gamePad.RawState) : ReadGamePadAxis(AnalogAxis, gamePad.CurrentState), wasHeld)
            : KeyButton.IsPressed(keyboardManager, mouseManager, gamePad);
}
