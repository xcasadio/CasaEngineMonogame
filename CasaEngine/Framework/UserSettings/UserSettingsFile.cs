using System.Globalization;
using CasaEngine.Framework.SaveGames;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.UserSettings;

/// <summary>
/// The text of the player's settings file (ADR-0406): <c>{ "settings": { "audio.output": "mono", "game.hints": true } }</c>.
/// Input bindings are an object, <c>{ "buttons": { "Attack": "B", "Guard": "A" }, "defaults": { … } }</c>, absent at the defaults.
/// The player may edit it, so it is read as untrusted input: all of it is checked, or none of it is used.
/// </summary>
internal static class UserSettingsFile
{
    private const string SettingsProperty = "settings";
    private const int MaxDepth = 8;

    /// <param name="values">The active value of each setting, as an index in its values.</param>
    /// <param name="bindings">The input bindings of each setting, null for one of another type.</param>
    public static byte[] Write(IReadOnlyList<UserSettingDefinition> settings, IReadOnlyList<int> values, IReadOnlyList<PlayerButtonBindings> bindings)
    {
        var node = new JObject();
        for (int i = 0; i < settings.Count; i++)
        {
            if (bindings[i] != null)
            {
                if (bindings[i].Write() is { } chosen)
                {
                    node.Add(settings[i].Name, chosen);
                }

                continue;
            }

            node.Add(settings[i].Name, settings[i].Type == UserSettingType.Boolean ? new JValue(values[i] == 1) : new JValue(settings[i].Values[values[i]]));
        }

        using var stream = new MemoryStream();
        using (var textWriter = new StreamWriter(stream, SaveGameEnvelope.StrictUtf8, 1024, leaveOpen: true) { NewLine = "\n" })
        using (var jsonWriter = new JsonTextWriter(textWriter) { Formatting = Formatting.Indented, Culture = CultureInfo.InvariantCulture })
        {
            new JObject { { SettingsProperty, node } }.WriteTo(jsonWriter);
        }

        return stream.ToArray();
    }

    /// <summary>
    /// Reads the value of every declared setting. One the file does not name takes its default, and a name that is not
    /// declared is ignored: a new version of the game may add or remove a setting.
    /// </summary>
    /// <param name="values">Null when the file is refused.</param>
    /// <param name="buttons">For each setting of input bindings, the button of each action, or null for the defaults.</param>
    /// <param name="outdated">The input bindings that no longer fit the asset and take its buttons. The file is not refused for them.</param>
    /// <param name="error">Why the file is refused, or null.</param>
    public static bool TryRead(
        byte[] data, IReadOnlyList<UserSettingDefinition> settings, IReadOnlyList<PlayerButtonBindings> bindings,
        out int[] values, out Buttons[][] buttons, out List<string> outdated, out string error)
    {
        values = null;
        buttons = null;
        outdated = null;
        JToken root;

        try
        {
            root = Parse(data);
        }
        catch (Exception exception) when (SaveGameEnvelope.IsHostileInputException(exception))
        {
            error = exception.Message;
            return false;
        }

        if ((root as JObject)?[SettingsProperty] is not JObject node)
        {
            error = $"it has no '{SettingsProperty}' object.";
            return false;
        }

        var read = new int[settings.Count];
        var readButtons = new Buttons[settings.Count][];
        var readOutdated = new List<string>();
        for (int i = 0; i < read.Length; i++)
        {
            var setting = settings[i];
            if (!node.TryGetValue(setting.Name, StringComparison.Ordinal, out var token))
            {
                read[i] = setting.DefaultIndex;
                continue;
            }

            if (bindings[i] != null)
            {
                if (!bindings[i].TryRead(token, out readButtons[i], out bool isOutdated))
                {
                    error = $"the setting '{setting.Name}' does not permit the value {token.ToString(Formatting.None)}: it must exchange buttons.";
                    return false;
                }

                if (isOutdated)
                {
                    readOutdated.Add(setting.Name);
                }

                continue;
            }

            read[i] = IndexOf(setting, token);
            if (read[i] < 0)
            {
                error = $"the setting '{setting.Name}' does not permit the value {token.ToString(Formatting.None)}.";
                return false;
            }
        }

        values = read;
        buttons = readButtons;
        outdated = readOutdated;
        error = null;
        return true;
    }

    private static int IndexOf(UserSettingDefinition setting, JToken token)
        => setting.Type == UserSettingType.Boolean
            ? token.Type == JTokenType.Boolean ? ((bool)token ? 1 : 0) : -1
            : token.Type == JTokenType.String ? setting.IndexOf((string)token) : -1;

    private static JToken Parse(byte[] data)
    {
        // A text editor may put a byte order mark in front.
        ReadOnlySpan<byte> mark = [0xEF, 0xBB, 0xBF];
        int start = data.AsSpan().StartsWith(mark) ? mark.Length : 0;

        using var stream = new MemoryStream(data, start, data.Length - start, writable: false);
        using var textReader = new StreamReader(stream, SaveGameEnvelope.StrictUtf8, detectEncodingFromByteOrderMarks: false);
        using var reader = new JsonTextReader(textReader) { DateParseHandling = DateParseHandling.None, MaxDepth = MaxDepth };
        var root = JToken.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });

        while (reader.Read())
        {
            if (reader.TokenType != JsonToken.Comment)
            {
                throw new JsonReaderException("There is content after the document.");
            }
        }

        return root;
    }
}
