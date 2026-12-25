using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>The drop-down of a <see cref="DebugChoice"/>: its value is the index of the option.</summary>
internal sealed class DebugChoiceEditor : InspectorValueEditor<int>
{
    private readonly MGComboBox<string> _comboBox;
    private bool _isSynchronizing;

    public DebugChoiceEditor(MGWindow window, IReadOnlyList<string> options)
        : base(window)
    {
        _comboBox = new MGComboBox<string>(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _comboBox.SetItemsSource([.. options]);
        _comboBox.SelectedItemChanged += (_, _) =>
        {
            if (!_isSynchronizing && _comboBox.SelectedIndex >= 0)
            {
                Commit(_comboBox.SelectedIndex);
            }
        };
    }

    public override MGElement Element => _comboBox;

    public override void SetReadOnly(bool isReadOnly) => _comboBox.IsEnabled = !isReadOnly;

    protected override void Show(int value) => Select(value);

    protected override void ShowMixed() => Select(-1);

    private void Select(int index)
    {
        _isSynchronizing = true;
        try
        {
            _comboBox.SelectedIndex = index;
        }
        finally
        {
            _isSynchronizing = false;
        }
    }
}
