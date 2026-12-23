using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;

namespace CasaEngine.EditorServices.ScreenEditor.Preview;

/// <summary>
/// The parameters a previewed screen declares (ADR-0413), on one built preview window: each has a chosen value, and the
/// elements of its <c>markers</c> show for their value only, as the game shows them when the screen opens. A choice changes
/// neither the document nor the asset, and runs no command. A new preview window takes a new instance.
/// </summary>
public sealed class UIScreenPreviewParameters
{
    private readonly List<UIScreenParameterData> _declared;
    private readonly string[] _values;
    private readonly List<(int Parameter, string Value, MGElement Element)> _markers = new();
    private readonly List<string> _errors = new();

    private UIScreenPreviewParameters(List<UIScreenParameterData> declared)
    {
        _declared = declared;
        _values = new string[declared.Count];
    }

    /// <summary>An instance with no parameter.</summary>
    public static UIScreenPreviewParameters None { get; } = new(new List<UIScreenParameterData>());

    /// <summary>The parameters that have a name and an option, in the declared order.</summary>
    public IReadOnlyList<UIScreenParameterData> Declared => _declared;

    /// <summary>The markers the document does not have, each named.</summary>
    public IReadOnlyList<string> Errors => _errors;

    /// <summary>
    /// Finds the markers of <paramref name="asset"/> on the window built from <paramref name="document"/> with
    /// <paramref name="nodeMap"/>, and shows those of the chosen values.
    /// </summary>
    /// <param name="chosen">The values chosen before, by the name of the parameter. One the screen does not have gives the default.</param>
    public static UIScreenPreviewParameters Read(
        UIScreenAsset asset, UIScreenDocument document, IReadOnlyDictionary<DocumentNodeId, MGElement> nodeMap, IReadOnlyDictionary<string, string> chosen)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(nodeMap);
        ArgumentNullException.ThrowIfNull(chosen);

        var parameters = new UIScreenPreviewParameters(
            asset.Parameters.Where(parameter => !string.IsNullOrWhiteSpace(parameter.Name) && parameter.Options.Count > 0).ToList());

        for (int i = 0; i < parameters._declared.Count; i++)
        {
            var declared = parameters._declared[i];
            foreach (var option in declared.Options)
            {
                foreach (string name in option.Markers)
                {
                    if (FindElement(document.Root, name, nodeMap) is { } element)
                    {
                        parameters._markers.Add((i, option.Value, element));
                    }
                    else
                    {
                        parameters._errors.Add($"Parameter '{declared.Name}', value '{option.Value}': the screen has no element '{name}'.");
                    }
                }
            }

            parameters.Choose(i, chosen.GetValueOrDefault(declared.Name) is { } value && Has(declared, value) ? value : declared.Default);
        }

        return parameters;
    }

    /// <summary>The chosen value of the parameter at <paramref name="index"/>.</summary>
    public string ValueOf(int index) => _values[index];

    /// <summary>Chooses the option after the chosen one, or the first after the last, and shows its elements.</summary>
    /// <returns>The new value.</returns>
    public string ChooseNext(int index)
    {
        var options = _declared[index].Options;
        int current = options.FindIndex(option => option.Value == _values[index]);
        Choose(index, options[(current + 1) % options.Count].Value);
        return _values[index];
    }

    private void Choose(int index, string value)
    {
        _values[index] = value;
        foreach (var (parameter, markerValue, element) in _markers)
        {
            if (parameter == index)
            {
                // Hidden and not Collapsed, as in the game: a marker keeps its place.
                element.Visibility = markerValue == value ? Visibility.Visible : Visibility.Hidden;
            }
        }
    }

    private static bool Has(UIScreenParameterData parameter, string value) => parameter.Options.Exists(option => option.Value == value);

    private static MGElement FindElement(UIScreenNode node, string name, IReadOnlyDictionary<DocumentNodeId, MGElement> nodeMap)
    {
        if (node == null)
        {
            return null;
        }

        if (node.Name == name && nodeMap.TryGetValue(node.Id, out var element))
        {
            return element;
        }

        foreach (var child in node.Children)
        {
            if (FindElement(child, name, nodeMap) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
