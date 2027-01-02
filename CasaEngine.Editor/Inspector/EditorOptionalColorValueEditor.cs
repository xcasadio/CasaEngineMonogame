using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// The value column of a colour that may have no value (ADR-0608): a check box, and the colour while it is ticked. Unticking it clears
/// the value; ticking it again gives back the last colour shown, black at first.
/// </summary>
internal sealed class EditorOptionalColorValueEditor : InspectorValueEditor<Color?>
{
    private readonly MGStackPanel _panel;
    private readonly MGCheckBox _checkBox;
    private readonly MGColorField _field;
    private Color _lastColor = Color.Black;
    private bool _isShowing;

    public EditorOptionalColorValueEditor(MGWindow window)
        : base(window)
    {
        _checkBox = new MGCheckBox(window) { IsThreeState = false, SpacingWidth = 0, VerticalAlignment = VerticalAlignment.Center };
        _checkBox.OnCheckStateChanged += (_, e) =>
        {
            if (!_isShowing && e.NewValue is { } hasColor)
            {
                Commit(hasColor ? _lastColor : null);
            }
        };
        _field = new MGColorField(window, null, new ColorPickerOptions
        {
            AllowNull = false,
            ShowTextInput = true,
            ShowAlpha = false,
            CommitMode = ColorEditCommitMode.ExplicitOkCancel,
        })
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        EditorColorPicks.Configure(_field);
        _field.ValueChanged += (_, e) =>
        {
            if (!_isShowing && e.NewValue is { } value)
            {
                Commit(value.ToXnaColor());
            }
        };
        _panel = new MGStackPanel(window, Orientation.Horizontal) { HorizontalAlignment = HorizontalAlignment.Stretch, Spacing = 6 };
        _panel.TryAddChild(_checkBox);
        _panel.TryAddChild(_field);
    }

    public override MGElement Element => _panel;

    /// <summary>The check box, for tests.</summary>
    internal MGCheckBox CheckBox => _checkBox;

    /// <summary>The colour, for tests.</summary>
    internal MGColorField Field => _field;

    public override bool IsEditing => _field.Popup.IsOpen;

    // The inspector gives the same editor to another object: the colour of the first one is not its business.
    protected override void OnUnbinding()
    {
        if (_field.Popup.IsOpen)
        {
            _ = _field.Popup.CommitAndClose();
        }

        _lastColor = Color.Black;
    }

    protected override void Show(Color? value)
    {
        _lastColor = value ?? _lastColor;
        Synchronize(value.HasValue, value, isMixed: false);
    }

    protected override void ShowMixed() => Synchronize(null, null, isMixed: true);

    public override void SetReadOnly(bool isReadOnly)
    {
        _checkBox.IsReadonly = isReadOnly;
        _field.IsReadOnly = isReadOnly;
    }

    private void Synchronize(bool? isChecked, Color? color, bool isMixed)
    {
        _isShowing = true;
        try
        {
            _checkBox.IsThreeState = !isChecked.HasValue;
            _checkBox.IsChecked = isChecked;
            _field.Visibility = color.HasValue || isMixed ? Visibility.Visible : Visibility.Collapsed;
            _field.IsMixed = isMixed;
            if (color is { } shown)
            {
                _field.Model.SetValueFromSource(ColorValue.FromXnaColor(shown));
            }
        }
        finally
        {
            _isShowing = false;
        }
    }
}
