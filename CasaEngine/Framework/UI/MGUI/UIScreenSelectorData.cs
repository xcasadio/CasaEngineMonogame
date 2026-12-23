namespace CasaEngine.Framework.UI.MGUI;

/// <summary>
/// An element of a screen that picks one option among several with left and right (ADR-0397). It is bound either to a
/// setting of the player or to a state of the screen, never to both.
/// </summary>
public sealed class UIScreenSelectorData
{
    /// <summary>Name of the XAML element: left and right change the option while it holds the focus.</summary>
    public string Element { get; set; } = string.Empty;

    /// <summary>Name of a declared setting of the player (<c>UserSettingsService</c>). Empty for a state of the screen.</summary>
    public string Setting { get; set; } = string.Empty;

    /// <summary>
    /// The <see cref="Setting"/> of each value of a parameter of the screen (ADR-0405), which then only holds the one of the
    /// default value. Null when the file writes a plain name.
    /// </summary>
    public UIScreenParameterChoiceData SettingByParameter { get; set; }

    /// <summary>Name of a state only this screen knows. Its first option is the one it starts with. Empty for a setting.</summary>
    public string State { get; set; } = string.Empty;

    /// <summary>True when right from the last option reaches the first, and left from the first reaches the last.</summary>
    public bool Wrap { get; set; } = true;

    /// <summary>The options, in the order right goes through them.</summary>
    public List<UIScreenSelectorOptionData> Options { get; } = new();
}

/// <summary>One option of a <see cref="UIScreenSelectorData"/>.</summary>
public sealed class UIScreenSelectorOptionData
{
    /// <summary>The value the setting or the state takes: <c>true</c> or <c>false</c> for a boolean setting.</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>Name of the XAML element visible only while the option is chosen. Empty shows nothing.</summary>
    public string Marker { get; set; } = string.Empty;

    /// <summary>Name of the XAML button whose click chooses the option. Empty for none.</summary>
    public string Button { get; set; } = string.Empty;

    /// <summary>
    /// Name of the entry of <see cref="UIScreenAsset.UICommands"/> the element of the selector runs when it is confirmed
    /// while the option is chosen. Empty runs nothing.
    /// </summary>
    public string Command { get; set; } = string.Empty;

    /// <summary>The gamepad, from 1 to 4, that must be connected for the option to be available. Null asks for nothing.</summary>
    public int? RequiredGamePad { get; set; }
}
