using CasaEngine.Core.Serialization;
using CasaEngine.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using GamePad = CasaEngine.Engine.Input.GamePad;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Input;

public class InputMapping : ObjectBase
{
    public bool PressedPreviousFrame { get; private set; }
    public bool Pressed { get; private set; }

    /// <summary>True on the update where a modal view gives the inputs back while the gamepad holds this entry (ADR-0430).</summary>
    internal bool IsHeldOnGamePadAtReturn { get; private set; }

    public PlayerIndex GamePadNumber { get; set; }
    public ButtonBehaviors ButtonBehavior { get; set; }
    public AnalogAxis AnalogAxis { get; set; }
    public KeyButton KeyButton { get; set; }
    public KeyButton AlternativeKeyButton { get; set; }
    public bool Invert { get; set; }
    /// <summary>
    /// The press threshold of an analog entry: <see cref="Pressed"/> is true while <see cref="Value"/> reaches it. It does
    /// not change <see cref="Value"/>; <see cref="AxisDeadZone"/> does (ADR-0342).
    /// </summary>
    public float DeadZone { get; set; }

    /// <summary>
    /// The continuous dead zone of an analog gamepad entry (key <c>axis_dead_zone</c>, ADR-0342), null when the file has none.
    /// With one, the axis is read with no dead zone of MonoGame, rescaled through it, then inverted, then compared with
    /// <see cref="DeadZone"/>. Without one, the entry reads as it always did.
    /// </summary>
    public AxisDeadZone AxisDeadZone { get; set; }

    public float Value { get; private set; }

    private readonly List<InputBinding> _additionalBindings = new();

    // Whether each additional binding was held on the last update, for the release threshold of a half axis (ADR-0338).
    private readonly List<bool> _isAdditionalBindingHeld = new();

    /// <summary>
    /// The inputs bound after <see cref="KeyButton"/> and <see cref="AlternativeKeyButton"/>, in order (ADR-0336). Empty
    /// when the file has no <c>additional_bindings</c>. The entry is pressed when any of them is held.
    /// </summary>
    public IReadOnlyList<InputBinding> AdditionalBindings => _additionalBindings;

    // Set when the gamepad button changed: it counts as released until it really is, so that a button still held from its
    // previous action does not press this one.
    private bool _waitsForButtonRelease;

    public InputMapping()
    {
        DeadZone = 0.75f;
    }

    /// <summary>Appends a binding to <see cref="AdditionalBindings"/>.</summary>
    public void AddBinding(InputBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        _additionalBindings.Add(binding);
        _isAdditionalBindingHeld.Add(false);
    }

    /// <summary>
    /// Changes the gamepad button among <see cref="KeyButton"/> and <see cref="AlternativeKeyButton"/> (ADR-0408). The new
    /// button counts only once it was seen released.
    /// </summary>
    internal void RebindGamePadButton(Buttons button)
    {
        GamePadInput.GamePadButton = button;
        _waitsForButtonRelease = true;
    }

    private KeyButton GamePadInput => KeyButton.InputDevice == InputDevices.GamePad ? KeyButton : AlternativeKeyButton;

    // The wait hides the gamepad button only: a key of the same action still presses it.
    private bool IsHeld(KeyButton input, KeyboardManager keyboardManager, MouseManager mouseManager, GamePad gamePad)
        => !(_waitsForButtonRelease && input.InputDevice == InputDevices.GamePad)
           && input.IsPressed(keyboardManager, mouseManager, gamePad);

    internal void Update(KeyboardManager keyboardManager, MouseManager mouseManager, GamePadManager gamePadManager)
    {
        PressedPreviousFrame = Pressed;

        if (ButtonBehavior == ButtonBehaviors.DigitalInput)
        {
            var gamePad = gamePadManager.GetGamePad(GamePadNumber);
            if (_waitsForButtonRelease && !gamePad.ButtonPressed(GamePadInput.GamePadButton))
            {
                _waitsForButtonRelease = false;
            }

            Pressed = IsHeld(KeyButton, keyboardManager, mouseManager, gamePad)
                      || IsHeld(AlternativeKeyButton, keyboardManager, mouseManager, gamePad);
        }
        else if (ButtonBehavior == ButtonBehaviors.AnalogInput)
        {
            float valueRaw = AxisDeadZone != null && AxisDeadZone.Accepts(AnalogAxis, AxisDeadZone.Shape)
                ? AxisDeadZone.Apply(AnalogAxis, gamePadManager.GetGamePad(GamePadNumber).RawState)
                : AnalogAxis switch
            {
                AnalogAxis.MouseX => mouseManager.DeltaX,
                AnalogAxis.MouseY => mouseManager.DeltaY,
                AnalogAxis.MouseWheel => mouseManager.WheelDelta,
                AnalogAxis.LeftStickX => gamePadManager.GetGamePad(GamePadNumber).LeftStickX,
                AnalogAxis.LeftStickY => gamePadManager.GetGamePad(GamePadNumber).LeftStickY,
                AnalogAxis.RightStickX => gamePadManager.GetGamePad(GamePadNumber).RightStickX,
                AnalogAxis.RightStickY => gamePadManager.GetGamePad(GamePadNumber).RightStickY,
                AnalogAxis.Triggers => -gamePadManager.GetGamePad(GamePadNumber).LeftTrigger +
                                       gamePadManager.GetGamePad(GamePadNumber).RightTrigger,
                _ => 0
            };

            if (Invert)
            {
                valueRaw *= -1;
            }

            Value = valueRaw;
            Pressed = valueRaw >= DeadZone;
        }

        // Every binding is read, even once the entry is pressed: a half axis needs its own state for its release threshold.
        if (_additionalBindings.Count > 0
            && UpdateAdditionalBindings(keyboardManager, mouseManager, gamePadManager.GetGamePad(GamePadNumber)))
        {
            Pressed = true;
        }

        // ADR-0430: held when the inputs return is held, not a new press.
        var returningPad = gamePadManager.GetGamePad(GamePadNumber);
        IsHeldOnGamePadAtReturn = Pressed && returningPad.IsReturning && IsHeldOnGamePad(returningPad);
        if (Pressed && !PressedPreviousFrame)
        {
            PressedPreviousFrame = IsHeldOnGamePadAtReturn
                                   || ((keyboardManager.IsReturning || mouseManager.IsReturning) && IsHeldAtReturn(keyboardManager, mouseManager));
        }
    }

    // Read at the end of an update: the value and the state of the half axes are those of this update.
    private bool IsHeldOnGamePad(GamePad gamePad)
    {
        if (ButtonBehavior == ButtonBehaviors.AnalogInput)
        {
            if (InputBinding.IsGamePadAxis(AnalogAxis) && Value >= DeadZone)
            {
                return true;
            }
        }
        else if (!_waitsForButtonRelease && (IsButtonDown(KeyButton, gamePad) || IsButtonDown(AlternativeKeyButton, gamePad)))
        {
            return true;
        }

        for (int i = 0; i < _additionalBindings.Count; i++)
        {
            if (_isAdditionalBindingHeld[i]
                && (_additionalBindings[i].IsHalfAxis || _additionalBindings[i].KeyButton.InputDevice == InputDevices.GamePad))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsButtonDown(KeyButton input, GamePad gamePad)
        => input.InputDevice == InputDevices.GamePad && gamePad.ButtonPressed(input.GamePadButton);

    private bool IsHeldAtReturn(KeyboardManager keyboardManager, MouseManager mouseManager)
    {
        if (ButtonBehavior == ButtonBehaviors.DigitalInput
            && (KeyButton.IsHeldAtReturn(keyboardManager, mouseManager) || AlternativeKeyButton.IsHeldAtReturn(keyboardManager, mouseManager)))
        {
            return true;
        }

        for (int i = 0; i < _additionalBindings.Count; i++)
        {
            if (!_additionalBindings[i].IsHalfAxis && _additionalBindings[i].KeyButton.IsHeldAtReturn(keyboardManager, mouseManager))
            {
                return true;
            }
        }

        return false;
    }

    private bool UpdateAdditionalBindings(KeyboardManager keyboardManager, MouseManager mouseManager, GamePad gamePad)
    {
        bool isAnyHeld = false;
        for (int i = 0; i < _additionalBindings.Count; i++)
        {
            bool isHeld = _additionalBindings[i].IsPressed(keyboardManager, mouseManager, gamePad, _isAdditionalBindingHeld[i]);
            _isAdditionalBindingHeld[i] = isHeld;
            isAnyHeld |= isHeld;
        }

        return isAnyHeld;
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        GamePadNumber = element["game_pad_number"].GetEnum<PlayerIndex>();
        ButtonBehavior = element["button_behavior"].GetEnum<ButtonBehaviors>();
        AnalogAxis = element["analog_axis"].GetEnum<AnalogAxis>();
        Invert = element["invert"].GetBoolean();
        DeadZone = element["dead_zone"].GetSingle();

        KeyButton = new();
        KeyButton.Load((JObject)element["key_button"]);

        AlternativeKeyButton = new();
        AlternativeKeyButton.Load((JObject)element["alternative_key_button"]);

        AxisDeadZone = ReadAxisDeadZone(element, "axis_dead_zone", AnalogAxis);
        if (AxisDeadZone != null && ButtonBehavior != ButtonBehaviors.AnalogInput)
        {
            throw Invalid($"axis_dead_zone applies to an analog entry, but button_behavior is '{ButtonBehavior}'.");
        }

        LoadAdditionalBindings(element);
    }

    /// <summary>
    /// The optional <c>axis_dead_zone</c> object of <paramref name="container"/> (ADR-0342): <c>shape</c> (<c>Axial</c> or
    /// <c>Radial</c>), <c>lower</c> and <c>upper</c>, all required, with <c>0 &lt;= lower &lt; upper &lt;= 1</c>, on an axis that
    /// accepts the shape. Null when the key is absent.
    /// </summary>
    private AxisDeadZone ReadAxisDeadZone(JObject container, string location, AnalogAxis axis)
    {
        if (container["axis_dead_zone"] is not { } token)
        {
            return null;
        }

        if (token is not JObject zone)
        {
            throw Invalid($"{location} must be an object, but is a {token.Type}.");
        }

        var shape = ReadExactEnum<AxisDeadZoneShape>(zone, "shape", location, required: true);
        float lower = ReadThreshold(zone, "lower", location);
        float upper = ReadThreshold(zone, "upper", location);
        if (!AxisDeadZone.AreValidThresholds(lower, upper))
        {
            throw Invalid(string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{location} has lower {lower} and upper {upper}: it needs 0 <= lower < upper <= 1."));
        }

        if (!AxisDeadZone.Accepts(axis, shape))
        {
            throw Invalid(axis == AnalogAxis.Triggers
                ? $"{location}.shape is '{shape}' on Triggers, which accepts Axial only."
                : $"{location} is set on the axis '{axis}': a dead zone applies to a gamepad axis, not to a mouse axis.");
        }

        return new AxisDeadZone(shape, lower, upper);
    }

    private float ReadThreshold(JObject zone, string key, string location)
    {
        if (zone[key] is not { } token)
        {
            throw Invalid($"{location} has no '{key}'.");
        }

        if (token.Type is not (JTokenType.Float or JTokenType.Integer))
        {
            throw Invalid($"{location}.{key} must be a number, but is a {token.Type}.");
        }

        return token.GetSingle();
    }

    private void LoadAdditionalBindings(JObject element)
    {
        _additionalBindings.Clear();
        _isAdditionalBindingHeld.Clear();

        if (element["additional_bindings"] is not { } bindings)
        {
            return;
        }

        if (bindings is not JArray bindingArray)
        {
            throw Invalid($"'additional_bindings' must be an array, but is a {bindings.Type}.");
        }

        for (int i = 0; i < bindingArray.Count; i++)
        {
            string location = $"additional_bindings[{i}]";

            if (bindingArray[i] is not JObject binding)
            {
                throw Invalid($"{location} must be an object, but is a {bindingArray[i].Type}.");
            }

            AddBinding(binding.ContainsKey("analog_axis") ? ReadHalfAxis(binding, location) : ReadKeyButton(binding, location));
        }
    }

    private InputBinding ReadHalfAxis(JObject binding, string location)
    {
        if (binding.ContainsKey("input_device"))
        {
            throw Invalid($"{location} has both 'analog_axis' and 'input_device': a binding is a half axis or a key button, not both.");
        }

        var axis = ReadExactEnum<AnalogAxis>(binding, "analog_axis", location, required: true);
        if (!InputBinding.IsGamePadAxis(axis))
        {
            throw Invalid($"{location}.analog_axis is '{axis}': a half axis binds LeftStickX, LeftStickY, RightStickX, RightStickY or Triggers.");
        }

        bool invert = false;
        if (binding["invert"] is { } invertToken)
        {
            if (invertToken.Type != JTokenType.Boolean)
            {
                throw Invalid($"{location}.invert must be a boolean, but is a {invertToken.Type}.");
            }

            invert = invertToken.GetBoolean();
        }

        float deadZone = InputBinding.DefaultDeadZone;
        if (binding["dead_zone"] is { } deadZoneToken)
        {
            if (deadZoneToken.Type is not (JTokenType.Float or JTokenType.Integer))
            {
                throw Invalid($"{location}.dead_zone must be a number, but is a {deadZoneToken.Type}.");
            }

            deadZone = deadZoneToken.GetSingle();
            if (!(deadZone > 0f && deadZone <= 1f))
            {
                throw Invalid($"{location}.dead_zone is {deadZone}: it must be greater than 0 and at most 1.");
            }
        }

        float releaseThreshold = InputBinding.DefaultReleaseThreshold;
        if (binding["release_threshold"] is { } releaseToken)
        {
            if (releaseToken.Type is not (JTokenType.Float or JTokenType.Integer))
            {
                throw Invalid($"{location}.release_threshold must be a number, but is a {releaseToken.Type}.");
            }

            releaseThreshold = releaseToken.GetSingle();
            if (!(releaseThreshold > 0f && releaseThreshold <= 1f))
            {
                throw Invalid(
                    $"{location}.release_threshold is {releaseThreshold.ToString(System.Globalization.CultureInfo.InvariantCulture)}: it must be greater than 0 and at most 1, a fraction of dead_zone.");
            }
        }

        var axisDeadZone = ReadAxisDeadZone(binding, $"{location}.axis_dead_zone", axis);
        return InputBinding.ForHalfAxis(axis, invert, deadZone, releaseThreshold, axisDeadZone);
    }

    /// <summary>The form of <c>key_button</c>. Only <c>input_device</c> and the field of that device are required.</summary>
    private InputBinding ReadKeyButton(JObject binding, string location)
    {
        if (binding.ContainsKey("axis_dead_zone"))
        {
            throw Invalid($"{location} has 'axis_dead_zone' but no 'analog_axis': an axis dead zone applies to a half axis, not to a key or a button.");
        }

        var device = ReadExactEnum<InputDevices>(binding, "input_device", location, required: true);

        var keyButton = new KeyButton
        {
            InputDevice = device,
            Key = ReadExactEnum<Keys>(binding, "key", location, required: device == InputDevices.Keyboard),
            GamePadButton = ReadExactEnum<Buttons>(binding, "game_pad_button", location, required: device == InputDevices.GamePad),
            MouseButton = ReadExactEnum<MouseButtons>(binding, "mouse_button", location, required: device == InputDevices.Mouse),
        };

        return InputBinding.ForKeyButton(keyButton);
    }

    /// <summary>An exact name of the enum, as the rest of the entry writes it. A number parses as an enum too, so it is refused.</summary>
    private TEnum ReadExactEnum<TEnum>(JObject binding, string key, string location, bool required)
        where TEnum : struct, Enum
    {
        if (binding[key] is not { } value)
        {
            if (required)
            {
                throw Invalid($"{location} has no '{key}'.");
            }

            return default;
        }

        if (value.Type == JTokenType.String)
        {
            string name = value.GetString();
            foreach (string known in Enum.GetNames<TEnum>())
            {
                if (string.Equals(known, name, StringComparison.OrdinalIgnoreCase))
                {
                    return Enum.Parse<TEnum>(known);
                }
            }
        }

        throw Invalid($"{location}.{key} is {value.ToString(Newtonsoft.Json.Formatting.None)}, which is not a name of {typeof(TEnum).Name}.");
    }

    private InvalidDataException Invalid(string problem)
        => new($"Input mapping entry '{Name}': {problem}");

}