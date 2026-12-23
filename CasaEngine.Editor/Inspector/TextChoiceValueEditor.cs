using System;
using System.Collections.Generic;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// A text chosen in a list (the name of an action) as a drop-down in an <see cref="MGInspector"/>. The list is read each time the
/// editor is bound to a property, so it is the one of the document shown.
/// </summary>
internal sealed class TextChoiceValueEditor : InspectorValueEditor<string>
{
    private readonly MGComboBox<string> _combo;
    private readonly Func<IReadOnlyList<string>> _choices;
    private bool _isShowing;

    public TextChoiceValueEditor(MGWindow window, Func<IReadOnlyList<string>> choices)
        : base(window)
    {
        _choices = choices ?? throw new ArgumentNullException(nameof(choices));
        _combo = new MGComboBox<string>(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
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
            if (!_isShowing && e.NewValue != null)
            {
                Commit(e.NewValue);
            }
        };
    }

    public override MGElement Element => _combo;

    /// <summary>The drop-down, for tests.</summary>
    internal MGComboBox<string> Combo => _combo;

    protected override void OnBound(IInspectorProperty<string> property)
    {
        if (_combo.IsDropdownOpen)
        {
            _combo.IsDropdownOpen = false;
        }

        _isShowing = true;
        _combo.SetItemsSource(new List<string>(_choices()));
        _isShowing = false;
    }

    protected override void Show(string value)
    {
        _isShowing = true;
        _combo.SelectedItem = value;
        _isShowing = false;
    }

    protected override void ShowMixed()
    {
    }

    public override void SetReadOnly(bool isReadOnly) => _combo.IsEnabled = !isReadOnly;
}
