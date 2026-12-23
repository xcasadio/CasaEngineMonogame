namespace CasaEngine.Framework.UI.MGUI;

/// <summary>
/// The rows of a screen that show and exchange the gamepad buttons of a player (ADR-0398). A row is a button; its image
/// shows the action the button carries.
/// </summary>
public sealed class UIScreenInputBindingRowsData
{
    /// <summary>Name of a declared setting of the type <c>input_bindings</c>.</summary>
    public string Setting { get; set; } = string.Empty;

    /// <summary>
    /// The <see cref="Setting"/> of each value of a parameter of the screen (ADR-0405), which then only holds the one of the
    /// default value. Null when the file writes a plain name.
    /// </summary>
    public UIScreenParameterChoiceData SettingByParameter { get; set; }

    /// <summary>The image of each action of the setting.</summary>
    public List<UIScreenActionImageData> ActionImages { get; } = new();

    /// <summary>The rows, in the order the focus goes to the next one when a row is taken.</summary>
    public List<UIScreenInputBindingRowData> Rows { get; } = new();
}

/// <summary>The image that stands for an action in <see cref="UIScreenInputBindingRowsData"/>.</summary>
public sealed class UIScreenActionImageData
{
    /// <summary>Name of an action of the setting.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>What the <c>SourceName</c> of an image takes: the name of a texture or of a sprite.</summary>
    public string Image { get; set; } = string.Empty;
}

/// <summary>One row of <see cref="UIScreenInputBindingRowsData"/>.</summary>
public sealed class UIScreenInputBindingRowData
{
    /// <summary>Name of the XAML button that is confirmed to take the row, or to exchange it with the taken one.</summary>
    public string Element { get; set; } = string.Empty;

    /// <summary>Name of the gamepad button the row stands for, such as <c>A</c>.</summary>
    public string Button { get; set; } = string.Empty;

    /// <summary>Name of the XAML image that shows the action of the button.</summary>
    public string Image { get; set; } = string.Empty;

    /// <summary>Name of the XAML element visible only while the row is taken. Empty shows nothing.</summary>
    public string HeldMarker { get; set; } = string.Empty;

    /// <summary>
    /// Name of the entry of <see cref="UIScreenAsset.UIAnimations"/> the row plays when its button is exchanged, before its
    /// image changes. Empty plays nothing.
    /// </summary>
    public string LeaveAnimation { get; set; } = string.Empty;

    /// <summary>The same, played once the image has changed. Empty plays nothing.</summary>
    public string EnterAnimation { get; set; } = string.Empty;
}
