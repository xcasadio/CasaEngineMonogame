using CasaEngine.Core.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.UI.MGUI;

/// <summary>What an envelope says about the settings of the player and the states of its screen (ADR-0397).</summary>
public sealed partial class UIScreenAsset
{
    /// <summary>The elements of a screen built from this envelope alone that pick one option among several.</summary>
    public List<UIScreenSelectorData> Selectors { get; } = new();

    /// <summary>
    /// True when a screen built from this envelope alone finds again, during the same run of the game, the element that
    /// held the focus and the states of its <see cref="Selectors"/> when it was last closed.
    /// </summary>
    public bool RemembersState { get; set; }

    private void LoadSettingsFields(JObject element)
    {
        RemembersState = ReadOptionalBoolean(element, "remember_state", "'remember_state'", false);
        Selectors.Clear();

        foreach (var (selector, location) in ReadObjects(element, "selectors", "selectors"))
        {
            var data = new UIScreenSelectorData
            {
                Element = ReadOptionalString(selector, "element", $"{location}.element"),
                Setting = ReadTextOrChoice(selector, "setting", $"{location}.setting", out var setting),
                SettingByParameter = setting,
                State = ReadOptionalString(selector, "state", $"{location}.state"),
                Wrap = ReadOptionalBoolean(selector, "wrap", $"{location}.wrap", true),
            };

            foreach (var (option, optionLocation) in ReadObjects(selector, "options", $"{location}.options"))
            {
                data.Options.Add(new UIScreenSelectorOptionData
                {
                    Value = ReadOptionalString(option, "value", $"{optionLocation}.value"),
                    Marker = ReadOptionalString(option, "marker", $"{optionLocation}.marker"),
                    Button = ReadOptionalString(option, "button", $"{optionLocation}.button"),
                    Command = ReadOptionalString(option, "command", $"{optionLocation}.command"),
                    RequiredGamePad = ReadRequiredGamePad(option, $"{optionLocation}.available_when"),
                });
            }

            Selectors.Add(data);
        }
    }

    // A condition that is not understood is an error: ignored, it would leave the option always available in silence.
    private int? ReadRequiredGamePad(JObject option, string location)
    {
        if (option["available_when"] is not { } condition)
        {
            return null;
        }

        if (condition is JObject { Count: 1 } node && node["gamepad_connected"] is JValue { Value: >= 1L and <= 4L } number)
        {
            return (int)(long)number.Value;
        }

        CommandFormatErrors.Add(
            $"{location} must be {{ \"gamepad_connected\": n }} with n from 1 to 4, but is {condition.ToString(Formatting.None)}.");
        return null;
    }

    private void ReadSettingsCommands(JObject element, UIScreenActionData action, string location)
    {
        action.SucceededCommand = ReadOptionalString(element, "succeeded_command", $"{location}.succeeded_command");
        action.FailedCommand = ReadOptionalString(element, "failed_command", $"{location}.failed_command");
        action.NotFoundCommand = ReadOptionalString(element, "not_found_command", $"{location}.not_found_command");
    }

    private bool ReadOptionalBoolean(JObject element, string key, string location, bool defaultValue)
    {
        if (element[key] is not { } value)
        {
            return defaultValue;
        }

        if (value.Type == JTokenType.Boolean)
        {
            return value.GetBoolean();
        }

        CommandFormatErrors.Add($"{location} must be a boolean, but is a {value.Type}.");
        return defaultValue;
    }

    /// <summary>The objects of an optional array, each with its place in the file. Anything else in it is reported.</summary>
    private List<(JObject Node, string Location)> ReadObjects(JObject element, string key, string location)
    {
        var objects = new List<(JObject, string)>();

        if (element[key] is not { } value)
        {
            return objects;
        }

        if (value is not JArray array)
        {
            CommandFormatErrors.Add($"{location} must be an array, but is a {value.Type}.");
            return objects;
        }

        for (int i = 0; i < array.Count; i++)
        {
            if (array[i] is JObject node)
            {
                objects.Add((node, $"{location}[{i}]"));
            }
            else
            {
                CommandFormatErrors.Add($"{location}[{i}] must be an object, but is a {array[i].Type}.");
            }
        }

        return objects;
    }
}
