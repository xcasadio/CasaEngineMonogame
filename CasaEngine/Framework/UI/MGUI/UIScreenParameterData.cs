namespace CasaEngine.Framework.UI.MGUI;

/// <summary>
/// A value a screen receives when it opens, chosen from a list it declares (ADR-0405). The caller names the value; a
/// caller that names none gets <see cref="Default"/>.
/// </summary>
public sealed class UIScreenParameterData
{
    public string Name { get; set; } = string.Empty;

    /// <summary>The value of the screen when its caller gives none, one of <see cref="Options"/>.</summary>
    public string Default { get; set; } = string.Empty;

    /// <summary>The values the parameter takes, two or more.</summary>
    public List<UIScreenParameterOptionData> Options { get; } = new();
}

/// <summary>One value of a <see cref="UIScreenParameterData"/>.</summary>
public sealed class UIScreenParameterOptionData
{
    public string Value { get; set; } = string.Empty;

    /// <summary>Names of the XAML elements visible only on a screen opened with this value. They keep their place when hidden.</summary>
    public List<string> Markers { get; } = new();
}

/// <summary>
/// The text of a field that depends on a parameter of its screen: <c>{ "parameter": "player", "values": { "one": "a", "two": "b" } }</c>
/// in the file, in place of the text (ADR-0405).
/// </summary>
public sealed class UIScreenParameterChoiceData
{
    /// <summary>Name of an entry of <see cref="UIScreenAsset.Parameters"/>.</summary>
    public string Parameter { get; set; } = string.Empty;

    /// <summary>The text of the field for each value of the parameter.</summary>
    public OrderedDictionary<string, string> Values { get; } = new(StringComparer.Ordinal);
}
