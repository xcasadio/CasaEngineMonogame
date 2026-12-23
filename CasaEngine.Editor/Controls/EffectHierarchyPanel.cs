#nullable enable

using System;
using System.Collections.Generic;
using CasaEngine.Editor.Inspector;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls;

internal sealed class EffectHierarchyPanel
{
    private readonly MGTreeView _tree;
    private readonly MGDockPanel _root;
    private readonly MGTextBlock _empty;
    private readonly Dictionary<MGTreeViewItem, Guid> _ids = new();
    private EffectDocumentSelection? _selection;
    private bool _updatingTree;

    public EffectHierarchyPanel(MGWindow window, string emptyMessage)
    {
        _tree = new MGTreeView(window)
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        _tree.SelectionChanged += (_, _) =>
        {
            if (!_updatingTree)
            {
                var item = _tree.SelectedItem;
                _selection?.Select(item != null && _ids.TryGetValue(item, out Guid id) ? id : Guid.Empty);
            }
        };
        _tree.ItemDoubleClicked += (_, item) =>
        {
            if (!_updatingTree && _ids.TryGetValue(item, out Guid id))
            {
                _selection?.Select(id);
            }
        };
        _empty = new MGTextBlock(window, emptyMessage) { Margin = new Thickness(8, 6, 8, 4) };
        _root = new MGDockPanel(window);
        _root.TryAddChild(_empty, Dock.Top);
        _root.TryAddChild(_tree, Dock.Top);
    }

    public MGElement Content => _root;
    internal MGTreeView Tree => _tree;

    public void SetSelection(EffectDocumentSelection? selection)
    {
        if (ReferenceEquals(_selection, selection))
        {
            return;
        }

        if (_selection != null)
        {
            _selection.ProjectionChanged -= Rebuild;
            _selection.SelectionChanged -= SyncSelection;
        }

        _selection = selection;
        if (_selection != null)
        {
            _selection.ProjectionChanged += Rebuild;
            _selection.SelectionChanged += SyncSelection;
        }

        Rebuild();
    }

    private void Rebuild()
    {
        _updatingTree = true;
        try
        {
            _tree.ClearItems();
            _ids.Clear();
            if (_selection != null)
            {
                foreach (var entry in _selection.Entries)
                {
                    var item = new MGTreeViewItem(_tree.SelfOrParentWindow)
                    {
                        Header = new MGTextBlock(_tree.SelfOrParentWindow, FTTokenizer.EscapeMarkdown(entry.Label)),
                    };
                    _ids.Add(item, entry.Id);
                    _tree.AddItem(item);
                }
            }

            _empty.Visibility = _tree.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            SelectTreeItem();
        }
        finally
        {
            _updatingTree = false;
        }
    }

    private void SyncSelection()
    {
        _updatingTree = true;
        try
        {
            SelectTreeItem();
        }
        finally
        {
            _updatingTree = false;
        }
    }

    private void SelectTreeItem()
    {
        Guid selected = _selection?.SelectedEntryId ?? Guid.Empty;
        foreach (var (item, id) in _ids)
        {
            if (id == selected)
            {
                _tree.SelectItem(item);
                return;
            }
        }

        _tree.SelectItem(null);
    }
}
