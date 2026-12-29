using System;
using System.Collections.Generic;
using System.Linq;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Core.UI.Navigation;
using MGUI.Core.UI.Text;
using Microsoft.Xna.Framework.Input;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// An <see cref="EditorDialog"/> that asks for one item of a list, narrowed by a filter that keeps the focus: every word
/// typed, separated by spaces, must be in the name, whatever its case. Up and Down move the selection, Enter, a
/// double-click or the main button choose it.
/// </summary>
internal sealed class EditorListDialog<T> where T : class
{
    private readonly EditorDialog _dialog;
    private readonly IReadOnlyList<T> _items;
    private readonly Func<T, string> _nameOf;
    private readonly MGTextBox _filter;
    private readonly MGListBox<T> _list;
    private readonly MGTextBlock _noResult;
    private readonly MGButton _acceptButton;
    private List<T> _shown = new();
    private int _indexToShow = -1;

    /// <param name="items">The items, already in the order they are listed. The dialog keeps this list.</param>
    /// <param name="current">The item selected and visible at the opening, or null to select the first one.</param>
    /// <param name="choose">What to do with the chosen item: false keeps the window open.</param>
    public EditorListDialog(MGWindow owner, int width, int height, string title, string message, string acceptText,
        IReadOnlyList<T> items, Func<T, string> nameOf, T current, Func<T, bool> choose)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(nameOf);
        ArgumentNullException.ThrowIfNull(choose);

        _items = items;
        _nameOf = nameOf;
        _dialog = new EditorDialog(owner, width, height, title);
        var window = _dialog.Window;

        var content = new MGGrid(window)
        {
            Padding = new Thickness(8),
            RowSpacing = 8,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        content.AddColumn(GridLength.CreateWeightedLength(1));
        content.AddRow(GridLength.Auto);
        content.AddRow(GridLength.Auto);
        content.AddRow(GridLength.Auto);
        content.AddRow(GridLength.CreateWeightedLength(1));
        content.AddRow(GridLength.Auto);

        _filter = new MGTextBox(window)
        {
            PlaceholderText = "Filter",
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        _noResult = new MGTextBlock(window, "No result");
        _list = new MGListBox<T>(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            CanDeselectByClickingSelectedItem = false,
            ItemTemplate = item => new MGTextBlock(window, FTTokenizer.EscapeMarkdown(_nameOf(item)))
            {
                VerticalAlignment = VerticalAlignment.Center,
            },
        };

        var buttons = new MGStackPanel(window, Orientation.Horizontal)
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        _acceptButton = new MGButton(window, _ => _dialog.Accept());
        _acceptButton.SetContent(new MGTextBlock(window, acceptText));
        _acceptButton.PreferredWidth = 80;
        var cancelButton = new MGButton(window, _ => _dialog.Cancel());
        cancelButton.SetContent(new MGTextBlock(window, "Cancel"));
        cancelButton.PreferredWidth = 80;
        buttons.TryAddChild(_acceptButton);
        buttons.TryAddChild(cancelButton);

        if (message != null)
        {
            content.TryAddChild(0, 0, new MGTextBlock(window, message));
        }

        content.TryAddChild(1, 0, _filter);
        content.TryAddChild(2, 0, _noResult);
        content.TryAddChild(3, 0, _list);
        content.TryAddChild(4, 0, buttons);

        Show(current);

        _filter.TextChanged += (_, _) => Show(null);
        // A click leaves the typing where it was.
        _list.MouseHandler.LMBReleasedInside += (_, _) => _filter.Focus();
        _list.MouseHandler.LMBDoubleClickedInside += (_, e) =>
        {
            if (_list.TryGetItemAtPosition(e.Position, out var item))
            {
                _list.SelectItem(item, true);
                _dialog.Accept();
            }
        };
        _list.OnEndUpdate += (_, _) => ScrollToSelection();

        _dialog.OtherKey = MoveSelection;
        _dialog.Open(content, _filter, () =>
        {
            // SelectedValue is empty for an item out of view.
            var selected = _list.SelectedDataItems.FirstOrDefault();
            return selected != null && choose(selected);
        });
    }

    private void Show(T current)
    {
        var words = (_filter.Text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _shown = _items.Where(item => Matches(_nameOf(item), words)).ToList();

        _list.SelectedItems = null;
        _list.SetItemsSource(_shown);

        int index = current == null ? -1 : _shown.IndexOf(current);
        if (index < 0 && _shown.Count > 0)
        {
            index = 0;
        }

        if (index >= 0)
        {
            _list.SelectItem(_shown[index], true);
            _list.FocusedIndex = index;
        }

        _indexToShow = index;
        _noResult.Visibility = _shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _acceptButton.IsEnabled = _shown.Count > 0;
    }

    private static bool Matches(string name, string[] words)
    {
        foreach (var word in words)
        {
            if (!name.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private bool MoveSelection(Keys key)
    {
        if (key != Keys.Up && key != Keys.Down)
        {
            return false;
        }

        if (_list.TryHandleNavigationAction(key == Keys.Up ? UINavigationAction.MoveUp : UINavigationAction.MoveDown))
        {
            _indexToShow = _list.FocusedIndex;
        }

        return true;
    }

    // The list does not scroll to a selection made by code. Its items all have the same height.
    private void ScrollToSelection()
    {
        var scroll = _list.ScrollViewer;
        if (_indexToShow < 0 || scroll.ContentViewport.Height <= 0 || scroll.MaxVerticalOffset <= 0)
        {
            return;
        }

        float viewport = scroll.ContentViewport.Height;
        float itemHeight = (scroll.MaxVerticalOffset + viewport) / _shown.Count;
        float top = _indexToShow * itemHeight;
        _indexToShow = -1;

        if (top < scroll.VerticalOffset)
        {
            scroll.VerticalOffset = top;
        }
        else if (top + itemHeight > scroll.VerticalOffset + viewport)
        {
            scroll.VerticalOffset = top + itemHeight - viewport;
        }
    }
}
