using System.Linq;
using CasaEngine.Framework.Common;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.UserSettings;

/// <summary>
/// The settings a project offers its player (<c>.userSettings</c>, ADR-0396): name, type, permitted values and default of
/// each. Named by <see cref="Configuration.Project.ProjectSettings.UserSettings"/>. It holds the declaration only; the
/// values the player chose live in <see cref="UserSettingsService"/> and its file.
/// </summary>
public sealed class UserSettingsAsset : ObjectBase
{
    private static readonly string[] ChoiceKeys = { "name", "type", "values", "default", "engine_target" };
    private static readonly string[] BooleanKeys = { "name", "type", "default", "engine_target" };

    private static readonly string[] InputBindingsKeys = { "name", "type", "player", "actions" };

    private readonly List<UserSettingDefinition> _settings = new();

    /// <summary>The declared settings, in the order of the file. Their names are unique.</summary>
    public IReadOnlyList<UserSettingDefinition> Settings => _settings;

    /// <exception cref="ArgumentException">
    /// A setting of that name, of that engine target, or that rebinds one of the same actions of the same player, is already declared.
    /// </exception>
    public void Add(UserSettingDefinition setting)
    {
        ArgumentNullException.ThrowIfNull(setting);

        foreach (var declared in _settings)
        {
            if (string.Equals(declared.Name, setting.Name, StringComparison.Ordinal))
            {
                throw new ArgumentException($"the setting '{setting.Name}' is declared twice.");
            }

            if (setting.EngineTarget != null && declared.EngineTarget == setting.EngineTarget)
            {
                throw new ArgumentException($"the engine target '{setting.EngineTarget}' already follows the setting '{declared.Name}'.");
            }

            if (setting.Player == declared.Player)
            {
                foreach (string action in setting.Actions)
                {
                    if (declared.Actions.Contains(action))
                    {
                        throw new ArgumentException($"the action '{action}' of the player {setting.Player} already belongs to the setting '{declared.Name}'.");
                    }
                }
            }
        }

        _settings.Add(setting);
    }

    /// <exception cref="InvalidDataException">The declaration is refused. The message names the asset and the setting.</exception>
    public override void Load(JObject element)
    {
        base.Load(element);
        _settings.Clear();

        if (element["settings"] is not JArray settings)
        {
            throw new InvalidDataException($"User settings asset '{Name}': 'settings' must be an array.");
        }

        for (int i = 0; i < settings.Count; i++)
        {
            string settingName = (settings[i] as JObject)?["name"] is JValue { Type: JTokenType.String } name ? (string)name : null;

            try
            {
                Add(ReadSetting(settings[i]));
            }
            catch (ArgumentException exception)
            {
                string setting = string.IsNullOrWhiteSpace(settingName) ? $"settings[{i}]" : $"setting '{settingName}'";
                throw new InvalidDataException($"User settings asset '{Name}', {setting}: {exception.Message}", exception);
            }
        }
    }

    private static UserSettingDefinition ReadSetting(JToken token)
    {
        if (token is not JObject node)
        {
            throw new ArgumentException("must be an object.");
        }

        string name = ReadText(node, "name");
        string type = ReadText(node, "type");
        string engineTarget = node.ContainsKey("engine_target") ? ReadText(node, "engine_target") : null;

        switch (type)
        {
            case "choice":
                CheckKeys(node, ChoiceKeys);
                return UserSettingDefinition.Choice(name, ReadTexts(node, "values"), ReadText(node, "default"), engineTarget);

            case "boolean":
                CheckKeys(node, BooleanKeys);
                return node["default"] is JValue { Type: JTokenType.Boolean } defaultValue
                    ? UserSettingDefinition.Boolean(name, (bool)defaultValue, engineTarget)
                    : throw new ArgumentException("'default' must be true or false.");

            case "input_bindings":
                CheckKeys(node, InputBindingsKeys);
                return UserSettingDefinition.InputBindings(name, ReadPlayer(node), ReadTexts(node, "actions"));

            default:
                throw new ArgumentException($"unknown type '{type}' (expected 'choice', 'boolean' or 'input_bindings').");
        }
    }

    private static int ReadPlayer(JObject node)
        => node["player"] is JValue { Type: JTokenType.Integer, Value: long and >= 1 and <= UserSettingDefinition.MaxPlayer } player
            ? (int)player
            : throw new ArgumentException($"'player' must be a whole number from 1 to {UserSettingDefinition.MaxPlayer}.");

    private static List<string> ReadTexts(JObject node, string key)
    {
        if (node[key] is not JArray array)
        {
            throw new ArgumentException($"'{key}' must be an array of texts.");
        }

        var values = new List<string>(array.Count);
        foreach (var value in array)
        {
            values.Add(value.Type == JTokenType.String ? (string)value : throw new ArgumentException($"'{key}' must be an array of texts."));
        }

        return values;
    }

    private static string ReadText(JObject node, string key)
        => node[key] is JValue { Type: JTokenType.String } value
            ? (string)value
            : throw new ArgumentException($"'{key}' must be a text.");

    // A key that is not read is refused: a misspelt one would otherwise do nothing in silence, and an editor save would lose it.
    private static void CheckKeys(JObject node, string[] accepted)
    {
        foreach (var property in node.Properties())
        {
            if (Array.IndexOf(accepted, property.Name) < 0)
            {
                throw new ArgumentException($"unknown key '{property.Name}'.");
            }
        }
    }
}
