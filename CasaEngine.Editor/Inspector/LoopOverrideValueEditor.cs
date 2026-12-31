using System;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// The loop of a particle component as a drop-down: "From effect" (null), "Loop" (true) or "Once" (false) (ADR-0584).
/// </summary>
internal sealed class LoopOverrideValueEditor : InspectorValueEditor<bool?>
{
    internal const string FromEffect = "From effect";
    internal const string Loop = "Loop";
    internal const string Once = "Once";

    private static readonly string[] Choices = { FromEffect, Loop, Once };

    private readonly MGComboBox<string> _combo;
    private bool _isShowing;

    public LoopOverrideValueEditor(MGWindow window)
        : base(window)
    {
        _combo = new MGComboBox<string>(window)
        {
            MinWidth = 100,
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
        _combo.SetItemsSource(Choices);
        _combo.SelectedItemChanged += (_, e) =>
        {
            if (!_isShowing)
            {
                Commit(ToValue(e.NewValue));
            }
        };
    }

    public override MGElement Element => _combo;

    /// <summary>The drop-down, for tests.</summary>
    internal MGComboBox<string> Combo => _combo;

    protected override void Show(bool? value)
    {
        _isShowing = true;
        _combo.SelectedItem = value switch { true => Loop, false => Once, _ => FromEffect };
        _isShowing = false;
    }

    protected override void ShowMixed()
    {
    }

    public override void SetReadOnly(bool isReadOnly) => _combo.IsEnabled = !isReadOnly;

    private static bool? ToValue(string choice)
        => choice switch
        {
            Loop => true,
            Once => false,
            _ => null,
        };
}
