using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;

namespace CasaEngine.Framework.UI;

/// <summary>
/// The values a <see cref="DataDrivenScreen"/> was opened with (ADR-0474), checked once at load and fixed until it closes.
/// They live here and not in the envelope, which two open screens can share.
/// </summary>
internal sealed class ScreenParameters
{
    private readonly List<UIScreenParameterData> _declared;

    // The value of each declared parameter, in the same order.
    private readonly string[] _values;

    // The elements shown for one value only: which parameter and value, and the element.
    private readonly List<(UIScreenParameterData Parameter, string Value, MGElement Element)> _markers = new();

    private ScreenParameters(List<UIScreenParameterData> declared, string[] values)
    {
        _declared = declared;
        _values = values;
        MemoryKey = string.Join('\u001F', values);
    }

    /// <summary>The values in the order of the declaration, as one text for <see cref="ScreenMemory"/>. Empty without parameters.</summary>
    public string MemoryKey { get; }

    /// <param name="asset">The envelope.</param>
    /// <param name="given">The values the caller gives, by the name of the parameter. Null gives none.</param>
    /// <exception cref="InvalidOperationException">A declaration or a given value is refused. The message does not name the envelope.</exception>
    public static ScreenParameters Read(UIScreenAsset asset, IReadOnlyDictionary<string, string> given)
    {
        var declared = asset.Parameters;
        for (int i = 0; i < declared.Count; i++)
        {
            CheckDeclaration(declared, i);
        }

        if (FindProblem(declared, given) is { } problem)
        {
            throw new InvalidOperationException($"This screen was opened with {problem}.");
        }

        var values = new string[declared.Count];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = given != null && given.TryGetValue(declared[i].Name, out string value) ? value : declared[i].Default;
        }

        return new ScreenParameters(declared, values);
    }

    /// <summary>What is wrong with the values a caller gives to a screen that declares these parameters, or null.</summary>
    public static string FindProblem(IReadOnlyList<UIScreenParameterData> declared, IReadOnlyDictionary<string, string> given)
    {
        if (given == null)
        {
            return null;
        }

        foreach (var (name, value) in given)
        {
            var parameter = declared.FirstOrDefault(candidate => candidate.Name == name);
            if (parameter == null)
            {
                return declared.Count == 0
                    ? $"the value '{value}' for the parameter '{name}', but it declares none"
                    : $"the value '{value}' for the parameter '{name}', which it does not declare (it declares: {string.Join(", ", declared.Select(candidate => candidate.Name))})";
            }

            if (!HasValue(parameter, value))
            {
                return $"the value '{value}' for the parameter '{name}', which does not take it (it takes: {ValuesOf(parameter)})";
            }
        }

        return null;
    }

    /// <summary>The value of the parameter of that name on this screen. Allocates nothing.</summary>
    /// <exception cref="InvalidOperationException">The screen does not declare it.</exception>
    public string ValueOf(string name)
    {
        int index = IndexOf(name);
        return index >= 0
            ? _values[index]
            : throw new InvalidOperationException(_declared.Count == 0
                ? $"The class of the screen reads the parameter '{name}', but the screen declares none."
                : $"The class of the screen reads the parameter '{name}', which it does not declare (it declares: {string.Join(", ", _declared.Select(candidate => candidate.Name))}).");
    }

    /// <summary>
    /// The text of a field on this screen. Allocates nothing. A <paramref name="choice"/> must have been through
    /// <see cref="TextsOf"/>.
    /// </summary>
    public string TextOf(string text, UIScreenParameterChoiceData choice)
        => choice == null ? text : choice.Values[_values[IndexOf(choice.Parameter)]];

    /// <summary>
    /// Every text a field can have, so that each one is checked at load whatever this screen was opened with. A field that
    /// depends on no parameter has one, under a null value.
    /// </summary>
    /// <param name="field">What to call the field in an error.</param>
    /// <param name="text">The plain text of the field.</param>
    /// <param name="choice">What replaces it, or null.</param>
    /// <exception cref="InvalidOperationException">The parameter is not declared, or its values and the texts do not match.</exception>
    public List<(string Value, string Text, bool IsCurrent)> TextsOf(string field, string text, UIScreenParameterChoiceData choice)
    {
        if (choice == null)
        {
            return new() { (null, text, true) };
        }

        int index = IndexOf(choice.Parameter);
        if (index < 0)
        {
            throw new InvalidOperationException($"{field} depends on the parameter '{choice.Parameter}', which 'parameters' does not declare.");
        }

        var parameter = _declared[index];
        foreach (string value in choice.Values.Keys)
        {
            if (!HasValue(parameter, value))
            {
                throw new InvalidOperationException(
                    $"{field} has a text for the value '{value}', which the parameter '{parameter.Name}' does not take (it takes: {ValuesOf(parameter)}).");
            }
        }

        var texts = new List<(string, string, bool)>();
        foreach (var option in parameter.Options)
        {
            if (!choice.Values.TryGetValue(option.Value, out string valueText) || string.IsNullOrWhiteSpace(valueText))
            {
                throw new InvalidOperationException($"{field} has no text for the value '{option.Value}' of the parameter '{parameter.Name}'.");
            }

            texts.Add((option.Value, valueText, option.Value == _values[index]));
        }

        return texts;
    }

    /// <summary>
    /// Finds the markers of every value, then shows those of the values of this screen and hides the others. Hidden and not
    /// Collapsed: a marker keeps its place in the layout, like those of <c>focus_markers</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">A marker is missing, or something else shows and hides it too.</exception>
    public void ShowMarkers(UIScreenAsset asset, MGWindow window)
    {
        var driven = DrivenElsewhere(asset);

        for (int i = 0; i < _declared.Count; i++)
        {
            foreach (var option in _declared[i].Options)
            {
                foreach (string name in option.Markers)
                {
                    string where = $"The parameter '{_declared[i].Name}', value '{option.Value}' names marker '{name}'";

                    if (!window.TryGetElementByName(name, out MGElement element))
                    {
                        throw new InvalidOperationException($"{where}, which the XAML does not declare.");
                    }

                    if (!driven.Add(name))
                    {
                        throw new InvalidOperationException(
                            $"{where}, which another value, 'focus_markers', a selector or a row of 'input_binding_rows' already shows and hides.");
                    }

                    _markers.Add((_declared[i], option.Value, element));
                    element.Visibility = option.Value == _values[i] ? Visibility.Visible : Visibility.Hidden;
                }
            }
        }
    }

    /// <summary>
    /// The marker that hides <paramref name="element"/> on some screen where a field names it, or null. The field names it for
    /// <paramref name="value"/> of the parameter of <paramref name="choice"/>, or always when that is null.
    /// </summary>
    public string FindHidingMarker(MGElement element, UIScreenParameterChoiceData choice, string value)
    {
        foreach (var marker in _markers)
        {
            bool isShownWithIt = choice != null && marker.Parameter.Name == choice.Parameter && marker.Value == value;
            if (!isShownWithIt && marker.Element.IsSelfOrAncestorOf(element))
            {
                return marker.Element.Name;
            }
        }

        return null;
    }

    private static HashSet<string> DrivenElsewhere(UIScreenAsset asset)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        names.UnionWith(asset.FocusMarkers.Select(pair => pair.Marker));
        names.UnionWith(asset.Selectors.SelectMany(selector => selector.Options).Select(option => option.Marker));

        if (asset.InputBindingRows is { } rows)
        {
            names.UnionWith(rows.Rows.Select(row => row.HeldMarker));
        }

        return names;
    }

    private static void CheckDeclaration(List<UIScreenParameterData> declared, int index)
    {
        var parameter = declared[index];
        if (string.IsNullOrWhiteSpace(parameter.Name))
        {
            throw new InvalidOperationException($"parameters[{index}] has no name.");
        }

        string where = $"The parameter '{parameter.Name}'";
        if (declared.FindIndex(other => other.Name == parameter.Name) != index)
        {
            throw new InvalidOperationException($"{where} is declared twice.");
        }

        if (parameter.Options.Count < 2)
        {
            throw new InvalidOperationException($"{where} needs at least two options, but has {parameter.Options.Count}.");
        }

        for (int i = 0; i < parameter.Options.Count; i++)
        {
            string value = parameter.Options[i].Value;
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException($"{where}: option {i} has no value.");
            }

            if (parameter.Options.FindIndex(other => other.Value == value) != i)
            {
                throw new InvalidOperationException($"{where} has the value '{value}' twice.");
            }
        }

        if (!HasValue(parameter, parameter.Default))
        {
            throw new InvalidOperationException($"{where} has the default '{parameter.Default}', which it does not take (it takes: {ValuesOf(parameter)}).");
        }
    }

    // A loop and not FindIndex, whose closure would allocate: TextOf runs in the middle of a command.
    private int IndexOf(string name)
    {
        for (int i = 0; i < _declared.Count; i++)
        {
            if (_declared[i].Name == name)
            {
                return i;
            }
        }

        return -1;
    }

    private static bool HasValue(UIScreenParameterData parameter, string value) => parameter.Options.Exists(option => option.Value == value);

    private static string ValuesOf(UIScreenParameterData parameter) => string.Join(", ", parameter.Options.Select(option => option.Value));
}
