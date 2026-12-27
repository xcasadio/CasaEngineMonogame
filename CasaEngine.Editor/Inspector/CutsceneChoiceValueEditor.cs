using System;
using System.Collections.Generic;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Inspector;

/// <summary>One entry of a reference drop-down of a cutscene action: what the list shows (<see cref="Label"/>) and the text the property
/// holds when the entry is picked (<see cref="Value"/>).</summary>
internal readonly record struct CutsceneChoice(string Label, string Value);

/// <summary>The entries a <see cref="CutsceneChoiceValueEditor"/> offers for the property it shows.</summary>
internal interface ICutsceneChoiceSource
{
    /// <summary>"(none)", then the entities of the preview world or the assets of the catalogue; the stored value that is none of them
    /// is not in the list (the editor adds it, marked missing, while the property holds it).</summary>
    IReadOnlyList<CutsceneChoice> Choices { get; }
}

/// <summary>
/// A reference of a cutscene action (an entity of the preview world, an asset of the catalogue) as a drop-down in an <see cref="MGInspector"/>
/// (ADR-0136). The entries come from the property (<see cref="ICutsceneChoiceSource"/>), read when the editor is bound; a stored value that
/// designates none of them is shown last, marked "(missing)": it is kept, never dropped.
/// </summary>
internal sealed class CutsceneChoiceValueEditor : InspectorValueEditor<CutsceneChoice>
{
    /// <summary>Editor key the properties of this kind carry.</summary>
    internal const string EditorKey = "cutscene-choice";

    private readonly MGComboBox<CutsceneChoice> _combo;
    private IReadOnlyList<CutsceneChoice> _baseChoices = Array.Empty<CutsceneChoice>();
    private List<CutsceneChoice> _shownChoices;
    private bool _isShowing;

    public CutsceneChoiceValueEditor(MGWindow window)
        : base(window)
    {
        _combo = new MGComboBox<CutsceneChoice>(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _combo.DropdownItemTemplate = choice =>
        {
            var button = _combo.CreateDefaultDropdownButton();
            button.SetContent(FTTokenizer.EscapeMarkdown(choice.Label));
            return button;
        };
        _combo.SelectedItemTemplate = choice => new MGTextBlock(window, choice.Label, null, null, false)
        {
            Padding = new Thickness(4, 1, 4, 1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _combo.SelectedItemChanged += (_, args) =>
        {
            if (!_isShowing && !string.IsNullOrEmpty(args.NewValue.Label))
            {
                Commit(args.NewValue);
            }
        };
    }

    public override MGElement Element => _combo;

    /// <summary>The drop-down, for tests.</summary>
    internal MGComboBox<CutsceneChoice> Combo => _combo;

    /// <summary>The entries of the drop-down now, in order, the missing value included.</summary>
    internal IReadOnlyList<CutsceneChoice> ShownChoices => _shownChoices;

    protected override void OnBound(IInspectorProperty<CutsceneChoice> property)
    {
        _baseChoices = (property as ICutsceneChoiceSource)?.Choices ?? Array.Empty<CutsceneChoice>();
        SetChoices(new List<CutsceneChoice>(_baseChoices));
    }

    protected override void Show(CutsceneChoice value)
    {
        bool isListed = false;
        for (int index = 0; index < _baseChoices.Count && !isListed; index++)
        {
            isListed = _baseChoices[index] == value;
        }

        // The value of the asset that the list does not offer: one more entry for as long as the property holds it.
        int wanted = _baseChoices.Count + (isListed ? 0 : 1);
        if (_shownChoices.Count != wanted || (!isListed && _shownChoices[^1] != value))
        {
            var choices = new List<CutsceneChoice>(_baseChoices);
            if (!isListed)
            {
                choices.Add(value);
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

    private void SetChoices(List<CutsceneChoice> choices)
    {
        if (_combo.IsDropdownOpen)
        {
            // The entries are about to be replaced under the open list.
            _combo.IsDropdownOpen = false;
        }

        _isShowing = true;
        _shownChoices = choices;
        _combo.SetItemsSource(choices);
        _isShowing = false;
    }
}
