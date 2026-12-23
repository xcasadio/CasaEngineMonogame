using System.Linq;
using CasaEngine.Engine.Input;
using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.UserSettings;

/// <summary>
/// The active buttons of one <see cref="UserSettingType.InputBindings"/> setting (ADR-0408): the declared actions, in their
/// order, bound to the copy of the player. The defaults are the buttons of the asset. The active buttons are always a
/// permutation of them, so no action ever loses its button and none shares one.
/// </summary>
internal sealed class PlayerButtonBindings
{
    private const string ButtonsKey = "buttons";
    private const string DefaultsKey = "defaults";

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

    /// <summary>
    /// What the file of the player keeps: the button of each changed action, and the buttons of the asset at that time, which
    /// tell later whether the asset changed since. Null when nothing is changed.
    /// </summary>
    public JObject Write()
    {
        var changed = new JObject();
        var defaults = new JObject();
        for (int i = 0; i < _buttons.Length; i++)
        {
            defaults.Add(_setting.Actions[i], _defaults[i].ToString());
            if (_buttons[i] != _defaults[i])
            {
                changed.Add(_setting.Actions[i], _buttons[i].ToString());
            }
        }

        return changed.Count == 0 ? null : new JObject { { ButtonsKey, changed }, { DefaultsKey, defaults } };
    }

    /// <summary>
    /// Reads what <see cref="Write"/> wrote, as untrusted input, and applies nothing. The choice must be a permutation of the
    /// buttons the file gives as the defaults: anything else was written by hand or damaged, and is refused. A sound choice
    /// that no longer fits the buttons of the asset gives <paramref name="isOutdated"/> and the defaults.
    /// </summary>
    /// <param name="buttons">The button of each declared action, or null when refused.</param>
    public bool TryRead(JToken token, out Buttons[] buttons, out bool isOutdated)
    {
        buttons = null;
        isOutdated = false;

        if (token is not JObject { Count: 2 } node
            || !TryReadButtons(node[DefaultsKey], out var defaults)
            || !TryReadButtons(node[ButtonsKey], out var changed))
        {
            return false;
        }

        var chosen = new Dictionary<string, Buttons>(defaults, StringComparer.Ordinal);
        foreach (var (action, button) in changed)
        {
            if (!chosen.ContainsKey(action))
            {
                return false;
            }

            chosen[action] = button;
        }

        if (!IsPermutation(chosen.Values, defaults.Values))
        {
            return false;
        }

        // An action the player did not change takes its button of today.
        buttons = (Buttons[])_defaults.Clone();
        for (int i = 0; i < buttons.Length; i++)
        {
            if (changed.TryGetValue(_setting.Actions[i], out var button))
            {
                buttons[i] = button;
            }
        }

        if (!IsPermutation(buttons, _defaults))
        {
            isOutdated = true;
            buttons = (Buttons[])_defaults.Clone();
        }

        return true;
    }

    /// <summary>For the log: <c>(Attack B, Guard A)</c>.</summary>
    public override string ToString() => $"({string.Join(", ", _setting.Actions.Select((action, i) => $"{action} {_buttons[i]}"))})";

    private static bool TryReadButtons(JToken token, out Dictionary<string, Buttons> buttons)
    {
        buttons = new Dictionary<string, Buttons>(StringComparer.Ordinal);
        if (token is not JObject node)
        {
            return false;
        }

        foreach (var (action, value) in node)
        {
            // By name only: Enum.TryParse would also take a number or a list of names.
            if (value is not JValue { Type: JTokenType.String } text
                || !Enum.TryParse<Buttons>((string)text, out var button)
                || !IsOneButton(button)
                || button.ToString() != (string)text)
            {
                return false;
            }

            buttons.Add(action, button);
        }

        return true;
    }

    // The same buttons, each of them once.
    private static bool IsPermutation(IReadOnlyCollection<Buttons> buttons, IReadOnlyCollection<Buttons> of)
        => buttons.Count == of.Count && new HashSet<Buttons>(buttons).Count == buttons.Count && new HashSet<Buttons>(of).SetEquals(buttons);

    private static bool IsOneButton(Buttons button) => button != 0 && Enum.IsDefined(button);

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
        return IsOneButton(button)
            ? button
            : throw Refused($"the action '{action.Name}' has '{button}' as its gamepad button, which is not one button.");
    }

    private InvalidDataException Refused(string problem) => new($"User setting '{_setting.Name}': {problem}");
}
