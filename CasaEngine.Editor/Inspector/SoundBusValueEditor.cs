using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.Audio;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using Microsoft.Xna.Framework;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// The bus of a sound (plan P57) as a drop-down of <see cref="SoundBusChoice"/> in an <see cref="MGInspector"/>. The list is the one
/// the panel resolved when it built its tree (the engine buses plus the ones of the project mixer asset), read when the editor is
/// bound. The bus of the sound that neither list has is shown last, in a warning colour, as unknown: picking it is refused by the
/// property, so the row shows the real bus again.
/// </summary>
internal sealed class SoundBusValueEditor : InspectorValueEditor<SoundBusChoice>
{
    /// <summary>The colour of the entry of a bus that neither the engine nor the project mixer asset has.</summary>
    internal static readonly Color UnknownBusColor = Color.Orange;

    private readonly MGComboBox<SoundBusChoice> _combo;
    private readonly Func<List<SoundBusChoice>> _choices;
    private bool _isShowing;

    public SoundBusValueEditor(MGWindow window, Func<List<SoundBusChoice>> choices)
        : base(window)
    {
        _choices = choices ?? throw new ArgumentNullException(nameof(choices));
        _combo = new MGComboBox<SoundBusChoice>(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _combo.DropdownItemTemplate = choice =>
        {
            var button = _combo.CreateDefaultDropdownButton();
            if (choice.IsUnknown)
            {
                button.SetContent(FTTokenizer.EscapeMarkdown(Describe(choice)), UnknownBusColor);
            }
            else
            {
                button.SetContent(FTTokenizer.EscapeMarkdown(choice.Name));
            }

            return button;
        };
        _combo.SelectedItemTemplate = choice => new MGTextBlock(window, FTTokenizer.EscapeMarkdown(Describe(choice)), choice.IsUnknown ? UnknownBusColor : null)
        {
            Padding = new Thickness(4, 1, 4, 1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _combo.SelectedItemChanged += (_, args) =>
        {
            if (!_isShowing && args.NewValue != null)
            {
                Commit(args.NewValue);
            }
        };
    }

    public override MGElement Element => _combo;

    /// <summary>The drop-down, for tests.</summary>
    internal MGComboBox<SoundBusChoice> Combo => _combo;

    /// <summary>The text of an entry: the bus name, with a note when no list has it.</summary>
    internal static string Describe(SoundBusChoice choice) => choice.IsUnknown ? $"{choice.Name} (unknown bus)" : choice.Name;

    protected override void OnBound(IInspectorProperty<SoundBusChoice> property) => LoadChoices();

    private void LoadChoices()
    {
        if (_combo.IsDropdownOpen)
        {
            // The entries are about to be replaced under the open list.
            _combo.IsDropdownOpen = false;
        }

        _isShowing = true;
        _combo.SetItemsSource(_choices());
        _isShowing = false;
    }

    /// <summary>Lists the choices again (the project mixer was saved) and shows the bus of the property among them, without the
    /// inspector rebuilding its tree: the focus stays where it is (ADR-0318, D6). Does nothing while unbound.</summary>
    internal void ReloadChoices()
    {
        if (Property == null)
        {
            return;
        }

        LoadChoices();
        Refresh(true);
    }

    protected override void Show(SoundBusChoice value)
    {
        _isShowing = true;
        _combo.SelectedItem = value;
        _isShowing = false;
    }

    protected override void ShowMixed()
    {
        _isShowing = true;
        _combo.SelectedItem = null;
        _isShowing = false;
    }

    public override void SetReadOnly(bool isReadOnly) => _combo.IsEnabled = !isReadOnly;
}
