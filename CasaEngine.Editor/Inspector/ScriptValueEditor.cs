using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Editor.Controls;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// The script of a world or an entity (the full name of a <c>GameplayProxy</c> class) as a drop-down of the script classes of the
/// registered assemblies, with a warning element next to it when a non-empty name does not resolve. The list and the warning are
/// computed again each time the value is shown, so a script reload is taken into account when the tree is rebuilt. An empty name
/// selects nothing: the first class is never picked in its place.
/// </summary>
internal sealed class ScriptValueEditor : InspectorValueEditor<string>
{
    /// <summary>Editor key of the script property.</summary>
    internal const string EditorKey = "script";

    private readonly MGStackPanel _host;
    private readonly MGComboBox<string> _combo;
    // Null until the items source has been set once: an empty list must still be bound, or the template items stay null.
    private List<string> _shownChoices;
    private MGElement _warning;
    private bool _isShowing;

    public ScriptValueEditor(MGWindow window)
        : base(window)
    {
        _host = new MGStackPanel(window, Orientation.Horizontal)
        {
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _combo = new MGComboBox<string>(window)
        {
            MinWidth = 140,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _combo.DropdownItemTemplate = item =>
        {
            var button = _combo.CreateDefaultDropdownButton();
            button.SetContent(item);
            return button;
        };
        _combo.SelectedItemTemplate = item => new MGTextBlock(window, item)
        {
            Padding = new Thickness(4, 1, 4, 1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _combo.SelectedItemChanged += (_, e) =>
        {
            if (!_isShowing && !string.IsNullOrWhiteSpace(e.NewValue))
            {
                Commit(e.NewValue);
            }
        };
        _host.TryAddChild(_combo);
    }

    public override MGElement Element => _host;

    /// <summary>The drop-down, for tests.</summary>
    internal MGComboBox<string> Combo => _combo;

    /// <summary>The warning element next to the list (the alert icon, or a "!" text without a texture); null when the name resolves or is empty.</summary>
    internal MGElement WarningElement => _warning;

    protected override void Show(string value)
    {
        string current = value ?? string.Empty;
        List<string> choices = EntityDetailsPanel.GetScriptChoices(current);

        _isShowing = true;
        if (_shownChoices == null || !choices.SequenceEqual(_shownChoices))
        {
            if (_combo.IsDropdownOpen)
            {
                // The entries are about to be replaced under the open list.
                _combo.IsDropdownOpen = false;
            }

            _shownChoices = choices;
            _combo.SetItemsSource(choices);
        }

        _combo.SelectedItem = string.IsNullOrWhiteSpace(current) ? null : current;
        _isShowing = false;

        SetWarningShown(EntityDetailsPanel.TryGetScriptProblem(current, out _));
    }

    protected override void ShowMixed()
    {
        _isShowing = true;
        if (_shownChoices == null)
        {
            _shownChoices = new List<string>();
            _combo.SetItemsSource(_shownChoices);
        }

        _combo.SelectedItem = null;
        _isShowing = false;
        SetWarningShown(false);
    }

    public override void SetReadOnly(bool isReadOnly) => _combo.IsEnabled = !isReadOnly;

    private void SetWarningShown(bool isShown)
    {
        if (isShown == (_warning != null))
        {
            return;
        }

        if (isShown)
        {
            _warning = CreateWarningElement();
            _host.TryAddChild(_warning);
        }
        else
        {
            _host.TryRemoveChild(_warning);
            _warning = null;
        }
    }

    private MGElement CreateWarningElement()
    {
        if (EditorIcons.TriAlert != null)
        {
            return new MGImage(Window, EditorIcons.AsImage(EditorIcons.TriAlert)!, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 16,
                PreferredHeight = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        return new MGTextBlock(Window, "!")
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }
}
