using System;
using System.Collections.Generic;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// An <see cref="int"/> chosen in a short fixed list (a shadow map resolution, a filter tap count) as a drop-down in an
/// <see cref="MGInspector"/>. A stored value that the list does not offer is shown too, in its place in the order, for as long as the
/// property holds it.
/// </summary>
internal sealed class IntChoiceValueEditor : InspectorValueEditor<int>
{
    private readonly MGComboBox<int> _combo;
    private readonly int[] _choices;
    private List<int> _shownChoices;
    private bool _isShowing;

    public IntChoiceValueEditor(MGWindow window, int[] choices)
        : base(window)
    {
        _choices = choices ?? throw new ArgumentNullException(nameof(choices));
        _combo = new MGComboBox<int>(window)
        {
            MinWidth = 100,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _combo.DropdownItemTemplate = item =>
        {
            var button = _combo.CreateDefaultDropdownButton();
            button.SetContent(item.ToString());
            return button;
        };
        _combo.SelectedItemTemplate = item => new MGTextBlock(window, item.ToString())
        {
            Padding = new Thickness(4, 1, 4, 1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _combo.SelectedItemChanged += (_, e) =>
        {
            if (!_isShowing)
            {
                Commit(e.NewValue);
            }
        };
        SetChoices(new List<int>(_choices));
    }

    public override MGElement Element => _combo;

    /// <summary>The drop-down, for tests.</summary>
    internal MGComboBox<int> Combo => _combo;

    /// <summary>The entries of the drop-down now, in order.</summary>
    internal IReadOnlyList<int> ShownChoices => _shownChoices;

    protected override void Show(int value)
    {
        bool isListed = Array.IndexOf(_choices, value) >= 0;
        int wanted = _choices.Length + (isListed ? 0 : 1);
        if (_shownChoices.Count != wanted || (!isListed && !_shownChoices.Contains(value)))
        {
            var choices = new List<int>(_choices);
            if (!isListed)
            {
                choices.Add(value);
                choices.Sort();
            }

            SetChoices(choices);
        }

        _isShowing = true;
        _combo.SelectedItem = value;
        _isShowing = false;
    }

    protected override void ShowMixed()
    {
    }

    public override void SetReadOnly(bool isReadOnly) => _combo.IsEnabled = !isReadOnly;

    private void SetChoices(List<int> choices)
    {
        if (_combo.IsDropdownOpen)
        {
            _combo.IsDropdownOpen = false;
        }

        _isShowing = true;
        _shownChoices = choices;
        _combo.SetItemsSource(choices);
        _isShowing = false;
    }
}
