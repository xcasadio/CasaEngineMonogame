using CasaEngine.Engine.Input;
using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.UserSettings;

/// <summary>
/// The active buttons of one <see cref="UserSettingType.InputBindings"/> setting (ADR-0398): the declared actions, in their
/// order, bound to the copy of the player. The defaults are the buttons of the asset. The active buttons are always a
/// permutation of them, so no action ever loses its button and none shares one.
/// </summary>
internal sealed class PlayerButtonBindings
{
    private readonly UserSettingDefinition _setting;
    private readonly InputMapping[] _actions;
    private readonly Buttons[] _defaults;
    private readonly Buttons[] _buttons;

    /// <exception cref="InvalidDataException">The player has no copy, or an action cannot be rebound. The message names the setting
    /// and the action.</exception>
    public PlayerButtonBindings(UserSettingDefinition setting, PlayerInputMappings mappings)
    {
        _setting = setting;
        _actions = new InputMapping[setting.Actions.Count];
        _defaults = new Buttons[_actions.Length];

        if (mappings == null || mappings.IsEmpty)
        {
            throw Refused("it needs a project with a PlayerInputMapping: nothing else gives a player its own buttons.");
        }

        for (int i = 0; i < _actions.Length; i++)
        {
            string name = setting.Actions[i];
            if (!mappings.TryGet((PlayerIndex)(setting.Player - 1), name, out _actions[i]))
            {
                throw Refused($"the player input mapping has no action '{name}'.");
            }

            _defaults[i] = ReadButton(_actions[i]);

            int other = Array.IndexOf(_defaults, _defaults[i], 0, i);
            if (other >= 0)
            {
                throw Refused($"the actions '{setting.Actions[other]}' and '{name}' have the same button {_defaults[i]}.");
            }
        }

        _buttons = (Buttons[])_defaults.Clone();
    }

    /// <summary>The buttons of the asset, in the order of the declared actions.</summary>
    public IReadOnlyList<Buttons> Defaults => _defaults;

    /// <summary>The active buttons, in the order of the declared actions.</summary>
    public IReadOnlyList<Buttons> Buttons => _buttons;

    /// <exception cref="ArgumentException">The setting does not declare this action.</exception>
    public int IndexOf(string action)
    {
        ArgumentNullException.ThrowIfNull(action);

        for (int i = 0; i < _actions.Length; i++)
        {
            if (string.Equals(_setting.Actions[i], action, StringComparison.Ordinal))
            {
                return i;
            }
        }

        throw new ArgumentException($"The user setting '{_setting.Name}' does not declare the action '{action}'.", nameof(action));
    }

    /// <returns>False when both are the same action: nothing changed.</returns>
    public bool Swap(int first, int second)
    {
        if (first == second)
        {
            return false;
        }

        var button = _buttons[first];
        Bind(first, _buttons[second]);
        Bind(second, button);
        return true;
    }

    /// <summary>Gives the actions these buttons, which must be a permutation of the defaults.</summary>
    /// <returns>False when they already had them.</returns>
    public bool Apply(IReadOnlyList<Buttons> buttons)
    {
        bool isChanged = false;
        for (int i = 0; i < _buttons.Length; i++)
        {
            if (_buttons[i] != buttons[i])
            {
                Bind(i, buttons[i]);
                isChanged = true;
            }
        }

        return isChanged;
    }

    private void Bind(int action, Buttons button)
    {
        _buttons[action] = button;
        _actions[action].RebindGamePadButton(button);
    }

    private Buttons ReadButton(InputMapping action)
    {
        if (action.ButtonBehavior != ButtonBehaviors.DigitalInput)
        {
            throw Refused($"the action '{action.Name}' is an axis, not a button.");
        }

        bool isFirst = action.KeyButton?.InputDevice == InputDevices.GamePad;
        bool isSecond = action.AlternativeKeyButton?.InputDevice == InputDevices.GamePad;
        if (isFirst == isSecond)
        {
            throw Refused($"the action '{action.Name}' needs exactly one gamepad button among its first two inputs, but has {(isFirst ? "two" : "none")}.");
        }

        var button = (isFirst ? action.KeyButton : action.AlternativeKeyButton).GamePadButton;
        return button != 0 && Enum.IsDefined(button)
            ? button
            : throw Refused($"the action '{action.Name}' has '{button}' as its gamepad button, which is not one button.");
    }

    private InvalidDataException Refused(string problem) => new($"User setting '{_setting.Name}': {problem}");
}
