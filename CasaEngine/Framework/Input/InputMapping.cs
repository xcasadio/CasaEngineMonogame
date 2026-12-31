using CasaEngine.Core.Serialization;
using CasaEngine.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using GamePad = CasaEngine.Engine.Input.GamePad;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Input;

public class InputMapping : ObjectBase
{
    // The press threshold of a mouse axis is a movement over one sixtieth of a second (ADR-0589).
    private const float ReferenceUpdatesPerSecond = 60f;

    // Game elapsed times are whole ticks, so one sixtieth of a second is read as slightly longer.
    private const float SpeedTolerance = 0.001f;

    public bool PressedPreviousFrame { get; private set; }
    public bool Pressed { get; private set; }

    public PlayerIndex GamePadNumber { get; set; }
    public ButtonBehaviors ButtonBehavior { get; set; }
    public AnalogAxis AnalogAxis { get; set; }
    public KeyButton KeyButton { get; set; }
    public KeyButton AlternativeKeyButton { get; set; }
    public bool Invert { get; set; }
    /// <summary>
    /// The press threshold of an analog entry: <see cref="Pressed"/> is true while <see cref="Value"/> reaches it. On the
    /// mouse X and Y axes it is the movement over one sixtieth of a second, so it is reached at the same speed of the hand
    /// whatever the frame rate (ADR-0589). It does not change <see cref="Value"/>; <see cref="AxisDeadZone"/> does (ADR-0342).
    /// </summary>
    public float DeadZone { get; set; }

    /// <summary>
    /// The continuous dead zone of an analog gamepad entry (key <c>axis_dead_zone</c>, ADR-0342), null when the file has none.
    /// With one, the axis is read with no dead zone of MonoGame, rescaled through it, then inverted, then compared with
    /// <see cref="DeadZone"/>. Without one, the entry reads as it always did.
    /// </summary>
    public AxisDeadZone AxisDeadZone { get; set; }

    public float Value { get; private set; }

    // The devices that held the entry on the last update and on the one before: a player ignores the ones the UI has taken.
    private InputSources _heldSources;
    private InputSources _previousHeldSources;

    // Seconds covered by the last update, for the speed of a mouse axis (ADR-0589).
    private float _elapsedTime;

    private readonly List<InputBinding> _additionalBindings = new();

    // Whether each additional binding was held on the last update, for the release threshold of a half axis (ADR-0338).
    private readonly List<bool> _isAdditionalBindingHeld = new();

    /// <summary>
    /// The inputs bound after <see cref="KeyButton"/> and <see cref="AlternativeKeyButton"/>, in order (ADR-0336). Empty
    /// when the file has no <c>additional_bindings</c>. The entry is pressed when any of them is held.
    /// </summary>
    public IReadOnlyList<InputBinding> AdditionalBindings => _additionalBindings;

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

    internal void Update(KeyboardManager keyboardManager, MouseManager mouseManager, GamePadManager gamePadManager, float elapsedTime)
    {
        _elapsedTime = elapsedTime;
        PressedPreviousFrame = Pressed;
        _previousHeldSources = _heldSources;
        ReadDevices(keyboardManager, mouseManager, gamePadManager);
    }

    /// <summary>Reads the devices, and leaves what was held on the update before as it is.</summary>
    internal void ReadDevices(KeyboardManager keyboardManager, MouseManager mouseManager, GamePadManager gamePadManager)
    {
        _heldSources = InputSources.None;

        if (ButtonBehavior == ButtonBehaviors.DigitalInput)
        {
            var gamePad = gamePadManager.GetGamePad(GamePadNumber);
            if (KeyButton.IsPressed(keyboardManager, mouseManager, gamePad))
            {
                _heldSources |= SourceOf(KeyButton);
            }

            if (AlternativeKeyButton.IsPressed(keyboardManager, mouseManager, gamePad))
            {
                _heldSources |= SourceOf(AlternativeKeyButton);
            }

            Pressed = _heldSources != InputSources.None;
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
            Pressed = AnalogAxis is AnalogAxis.MouseX or AnalogAxis.MouseY
                ? IsMouseSpeedReached(valueRaw)
                : valueRaw >= DeadZone;
            if (Pressed)
            {
                _heldSources |= AxisSource;
            }
        }

        // Every binding is read, even once the entry is pressed: a half axis needs its own state for its release threshold.
        if (_additionalBindings.Count > 0
            && UpdateAdditionalBindings(keyboardManager, mouseManager, gamePadManager.GetGamePad(GamePadNumber)))
        {
            Pressed = true;
        }
    }

    // A movement of the mouse grows with the duration of the update, so the speed is compared, not the distance.
    private bool IsMouseSpeedReached(float movement)
        => _elapsedTime > 0f && movement / (_elapsedTime * ReferenceUpdatesPerSecond) >= DeadZone - SpeedTolerance;

    private bool UpdateAdditionalBindings(KeyboardManager keyboardManager, MouseManager mouseManager, GamePad gamePad)
    {
        bool isAnyHeld = false;
        for (int i = 0; i < _additionalBindings.Count; i++)
        {
            bool isHeld = _additionalBindings[i].IsPressed(keyboardManager, mouseManager, gamePad, _isAdditionalBindingHeld[i]);
            _isAdditionalBindingHeld[i] = isHeld;
            isAnyHeld |= isHeld;
            if (isHeld)
            {
                _heldSources |= _additionalBindings[i].IsHalfAxis ? InputSources.GamePad : SourceOf(_additionalBindings[i].KeyButton);
            }
        }

        return isAnyHeld;
    }

    /// <summary>The entry as read with only the <paramref name="allowed"/> devices.</summary>
    internal void Read(InputSources allowed, out bool isPressed, out bool isJustPressed, out float value)
    {
        isPressed = (_heldSources & allowed) != InputSources.None;
        // A device still held when it is allowed again was already held before: it is not a new press.
        isJustPressed = isPressed && (_previousHeldSources & allowed) == InputSources.None;
        value = ButtonBehavior == ButtonBehaviors.AnalogInput && (AxisSource & allowed) == InputSources.None ? 0f : Value;
    }

    private InputSources AxisSource => AnalogAxis is AnalogAxis.MouseX or AnalogAxis.MouseY or AnalogAxis.MouseWheel
        ? InputSources.Mouse
        : InputSources.GamePad;

    private static InputSources SourceOf(KeyButton keyButton)
        => keyButton.InputDevice switch
        {
            InputDevices.Keyboard or InputDevices.AnyKey => InputSources.Keyboard,
            InputDevices.Mouse => InputSources.Mouse,
            InputDevices.GamePad => InputSources.GamePad,
            _ => InputSources.None,
        };

    public override void Load(JObject element)
    {
        base.Load(element);

        GamePadNumber = ReadField(element, "game_pad_number", JsonHelper.GetEnum<PlayerIndex>);
        ButtonBehavior = ReadField(element, "button_behavior", JsonHelper.GetEnum<ButtonBehaviors>);
        AnalogAxis = ReadField(element, "analog_axis", JsonHelper.GetEnum<AnalogAxis>);
        Invert = ReadField(element, "invert", JsonHelper.GetBoolean);
        DeadZone = ReadField(element, "dead_zone", JsonHelper.GetSingle);

        KeyButton = ReadStoredKeyButton(element, "key_button");
        AlternativeKeyButton = ReadStoredKeyButton(element, "alternative_key_button");

        AxisDeadZone = ReadAxisDeadZone(element, "axis_dead_zone", AnalogAxis);
        if (AxisDeadZone != null && ButtonBehavior != ButtonBehaviors.AnalogInput)
        {
            throw Invalid($"axis_dead_zone applies to an analog entry, but button_behavior is '{ButtonBehavior}'.");
        }

        LoadAdditionalBindings(element);
    }

    private KeyButton ReadStoredKeyButton(JObject element, string name)
    {
        var button = ReadField(element, name, token => (JObject)token);
        string location = name + ".";
        return new KeyButton
        {
            Key = ReadField(button, "key", JsonHelper.GetEnum<Keys>, location),
            GamePadButton = ReadField(button, "game_pad_button", JsonHelper.GetEnum<Buttons>, location),
            MouseButton = ReadField(button, "mouse_button", JsonHelper.GetEnum<MouseButtons>, location),
            InputDevice = ReadField(button, "input_device", JsonHelper.GetEnum<InputDevices>, location),
        };
    }

    // A required field of the entry: an absent or unreadable one is reported with the action, the key and the value.
    private T ReadField<T>(JObject container, string key, Func<JToken, T> read, string location = "")
    {
        if (container[key] is not { } token)
        {
            throw Invalid($"'{location}{key}' is missing.");
        }

        try
        {
            return read(token);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidCastException or OverflowException)
        {
            throw Invalid($"'{location}{key}' is {token.ToString(Newtonsoft.Json.Formatting.None)}, which cannot be read.");
        }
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