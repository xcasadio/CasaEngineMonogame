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

    public PlayerIndex GamePadNumber { get; set; }
    public ButtonBehaviors ButtonBehavior { get; set; }
    public AnalogAxis AnalogAxis { get; set; }
    public KeyButton KeyButton { get; set; }
    public KeyButton AlternativeKeyButton { get; set; }
    public bool Invert { get; set; }
    public float DeadZone { get; set; }
    public float Value { get; private set; }

    private readonly List<InputBinding> _additionalBindings = new();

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
    }

    internal void Update(KeyboardManager keyboardManager, MouseManager mouseManager, GamePadManager gamePadManager)
    {
        PressedPreviousFrame = Pressed;

        if (ButtonBehavior == ButtonBehaviors.DigitalInput)
        {
            Pressed = KeyButton.IsPressed(keyboardManager, mouseManager, gamePadManager.GetGamePad(GamePadNumber))
                      || AlternativeKeyButton.IsPressed(keyboardManager, mouseManager, gamePadManager.GetGamePad(GamePadNumber));
        }
        else if (ButtonBehavior == ButtonBehaviors.AnalogInput)
        {
            float valueRaw = AnalogAxis switch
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

        if (!Pressed && _additionalBindings.Count > 0)
        {
            Pressed = IsAnyAdditionalBindingPressed(keyboardManager, mouseManager, gamePadManager.GetGamePad(GamePadNumber));
        }
    }

    private bool IsAnyAdditionalBindingPressed(KeyboardManager keyboardManager, MouseManager mouseManager, GamePad gamePad)
    {
        for (int i = 0; i < _additionalBindings.Count; i++)
        {
            if (_additionalBindings[i].IsPressed(keyboardManager, mouseManager, gamePad))
            {
                return true;
            }
        }

        return false;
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

        LoadAdditionalBindings(element);
    }

    private void LoadAdditionalBindings(JObject element)
    {
        _additionalBindings.Clear();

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

            _additionalBindings.Add(binding.ContainsKey("analog_axis") ? ReadHalfAxis(binding, location) : ReadKeyButton(binding, location));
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

        return InputBinding.ForHalfAxis(axis, invert, deadZone);
    }

    /// <summary>The form of <c>key_button</c>. Only <c>input_device</c> and the field of that device are required.</summary>
    private InputBinding ReadKeyButton(JObject binding, string location)
    {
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