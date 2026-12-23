using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.UI.MGUI;

/// <summary>What an envelope says about the values its screen receives when it opens (ADR-0413).</summary>
public sealed partial class UIScreenAsset
{
    /// <summary>The parameters of a screen built from this envelope alone.</summary>
    public List<UIScreenParameterData> Parameters { get; } = new();

    /// <summary>
    /// The <see cref="DefaultFocus"/> of each value of a parameter, which then only holds the one of the default value. Null
    /// when the file writes a plain name.
    /// </summary>
    public UIScreenParameterChoiceData DefaultFocusByParameter { get; set; }

    /// <summary>The same for <see cref="OnOpenCommand"/>.</summary>
    public UIScreenParameterChoiceData OnOpenCommandByParameter { get; set; }

    private void LoadParameters(JObject element)
    {
        Parameters.Clear();

        foreach (var (parameter, location) in ReadObjects(element, "parameters", "parameters"))
        {
            var data = new UIScreenParameterData
            {
                Name = ReadOptionalString(parameter, "name", $"{location}.name"),
                Default = ReadOptionalString(parameter, "default", $"{location}.default"),
            };

            foreach (var (option, optionLocation) in ReadObjects(parameter, "options", $"{location}.options"))
            {
                var optionData = new UIScreenParameterOptionData { Value = ReadOptionalString(option, "value", $"{optionLocation}.value") };
                ReadStrings(option, "markers", $"{optionLocation}.markers", optionData.Markers);
                data.Options.Add(optionData);
            }

            Parameters.Add(data);
        }
    }

    /// <summary>
    /// Reads a text, or the object that gives one text per value of a parameter. Needs <see cref="Parameters"/> to be read.
    /// Whether the parameter exists and has all its values is checked by <see cref="DataDrivenScreen"/>.
    /// </summary>
    /// <returns>The text, or the one of the default value of the parameter, empty when there is none.</returns>
    private string ReadTextOrChoice(JObject element, string key, string location, out UIScreenParameterChoiceData choice)
    {
        choice = null;

        if (element[key] is not JObject node)
        {
            return ReadOptionalString(element, key, location);
        }

        if (node.Count != 2 || node["parameter"] is not { Type: JTokenType.String } parameter || node["values"] is not JObject)
        {
            CommandFormatErrors.Add(
                $"{location} must be a string or {{ \"parameter\": \"name\", \"values\": {{ \"value\": \"text\" }} }}, but is {node.ToString(Newtonsoft.Json.Formatting.None)}.");
            return string.Empty;
        }

        choice = new UIScreenParameterChoiceData { Parameter = parameter.GetString() };
        ReadTexts(node, "values", $"{location}.values", choice.Values);

        string name = choice.Parameter;
        string defaultValue = Parameters.Find(candidate => candidate.Name == name)?.Default;
        return defaultValue != null && choice.Values.TryGetValue(defaultValue, out string text) ? text : string.Empty;
    }

    /// <summary>The texts of an optional object, by the name of their property. Anything else in it is reported.</summary>
    private void ReadTexts(JObject element, string key, string location, OrderedDictionary<string, string> texts)
    {
        if (element[key] is not { } value)
        {
            return;
        }

        if (value is not JObject node)
        {
            CommandFormatErrors.Add($"{location} must be an object, but is a {value.Type}.");
            return;
        }

        foreach (var property in node.Properties())
        {
            texts[property.Name] = ReadOptionalString(node, property.Name, $"{location}.{property.Name}");
        }
    }

    private void ReadStrings(JObject element, string key, string location, List<string> strings)
    {
        if (element[key] is not { } value)
        {
            return;
        }

        if (value is not JArray array)
        {
            CommandFormatErrors.Add($"{location} must be an array, but is a {value.Type}.");
            return;
        }

        for (int i = 0; i < array.Count; i++)
        {
            if (array[i].Type == JTokenType.String)
            {
                strings.Add(array[i].GetString());
            }
            else
            {
                CommandFormatErrors.Add($"{location}[{i}] must be a string, but is a {array[i].Type}.");
            }
        }
    }
}
