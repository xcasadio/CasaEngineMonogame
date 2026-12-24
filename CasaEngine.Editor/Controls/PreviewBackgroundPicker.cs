using System;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.Styling;
using CasaEngine.Framework.Rendering.Environment;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls;

internal enum PreviewBackground
{
    Dark,
    Medium,
    Light,
}

/// <summary>
/// The background of an effect preview: dark, medium or light. A blend that darkens the target cannot be seen on the dark
/// one (ADR-0406). It is a state of the view: it never changes the asset nor the history.
/// </summary>
internal sealed class PreviewBackgroundPicker
{
    private readonly WorldEnvironmentSettings[] _environments =
    {
        PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewClearColor),
        PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewMediumBackground),
        PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewLightBackground),
    };

    private PreviewBackground _selected;

    /// <summary>The viewport must take <see cref="Environment"/> again.</summary>
    public event Action Changed;

    public WorldEnvironmentSettings Environment => _environments[(int)_selected];

    public PreviewBackground Selected
    {
        get => _selected;
        set
        {
            if (_selected != value)
            {
                _selected = value;
                Changed?.Invoke();
            }
        }
    }

    public MGComboBox<PreviewBackground> CreateComboBox(MGWindow window)
    {
        var combo = new MGComboBox<PreviewBackground>(window) { MinWidth = 90 };
        combo.DropdownItemTemplate = item =>
        {
            var button = combo.CreateDefaultDropdownButton();
            button.SetContent(item.ToString());
            return button;
        };
        combo.SelectedItemTemplate = item => new MGTextBlock(window, "Background: " + item)
        {
            Padding = new Thickness(4, 1, 4, 1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        combo.SetItemsSource(Enum.GetValues<PreviewBackground>());
        combo.SelectedItem = _selected;
        combo.SelectedItemChanged += (_, args) => Selected = args.NewValue;
        return combo;
    }
}
