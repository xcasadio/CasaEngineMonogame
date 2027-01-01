using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.DragDrop;
using MGUI.Core.UI.Text;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.Controls;

public sealed class EntitiesPanel
{
    private const float HiddenEntityNameOpacity = 0.5f;

    private readonly MGWindow _window;
    private readonly Func<World> _getCurrentWorld;
    private readonly Action<HashSet<Entity>> _fillViewSelection;
    private readonly Func<Action> _captureViewSelection;
    // What the view holds selected, read once per frame, and the rows highlighted for it; the collections are reused.
    private readonly HashSet<Entity> _viewSelection = [];
    private readonly List<MGTreeViewItem> _highlightedItems = [];
    private int _highlightedCount;

    private readonly Dictionary<MGTreeViewItem, Entity> _itemToEntity = new();
    private readonly Dictionary<Entity, MGTreeViewItem> _entityToItem = new();
    private readonly Dictionary<MGTreeViewItem, MGTextBlock> _nameBlocks = new();
    // The entities that entered or left the world since the last Update, applied once by it (ADR-0595). An entered entity that
    // entered again, or left, keeps only the place of its last entry: _enteredPositions gives it.
    private readonly List<Entity> _enteredEntities = [];
    private readonly Dictionary<Entity, int> _enteredPositions = new();
    private readonly List<Entity> _leftEntities = [];
    // The entities renamed since the last Update; an entity renamed twice is there twice, its row reads the name it has now.
    private readonly List<Entity> _renamedEntities = [];
    // With a filter, the rows that lost a child row: each may no longer lead to a matching entity.
    private readonly List<MGTreeViewItem> _rowsToPrune = [];
    private bool _isSelectionPending;
    private readonly HashSet<Guid> _expandedEntityIds = [];
    private readonly HashSet<Entity> _observedEntities = [];

    private MGDockPanel _root;
    private MGTreeView _treeView;
    private MGTreeViewItem _worldRootItem;
    private MGTreeViewItem _rightClickedItem;
    private MGTextBox _searchBox;
    private MGTextBlock _summaryText;
    private World _currentWorld;
    private World _selectedWorld;
    private Entity _selectedEntity;
    private int _selectedEntityCount;
    private string _filterText = string.Empty;
    private bool _suppressSelectionChanged;
    // Set by what the rows cannot follow one at a time (a cleared world); the next Update builds the tree again, once.
    private bool _isTreeDirty;

    /// <param name="fillViewSelection">Adds to the set, cleared by the caller, the entities the view holds selected.</param>
    /// <param name="captureViewSelection">Gives an action that selects again what the view holds selected now.</param>
    public EntitiesPanel(MGWindow window, Func<World> getCurrentWorld, Action<HashSet<Entity>> fillViewSelection = null,
        Func<Action> captureViewSelection = null)
    {
        _window = window;
        _getCurrentWorld = getCurrentWorld;
        _fillViewSelection = fillViewSelection;
        _captureViewSelection = captureViewSelection;
    }

    /// <summary>How many times the tree was built again, read by the tests.</summary>
    internal int TreeRebuildCount { get; private set; }

    /// <summary>How many entity rows were built, read by the tests.</summary>
    internal int RowBuildCount { get; private set; }

    private bool HasPendingChanges => _isTreeDirty || HasPendingRowChanges;

    private bool HasPendingRowChanges => _enteredEntities.Count > 0 || _leftEntities.Count > 0 || _renamedEntities.Count > 0;

    public event Action<Entity> SelectedEntityChanged;

    public event Action<World> SelectedWorldChanged;

    public event Action<Entity> EntityDoubleClicked;

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _treeView = new MGTreeView(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _treeView.SelectionChanged += OnTreeSelectionChanged;
        _treeView.ItemExpanded += OnTreeItemExpanded;
        _treeView.ItemCollapsed += OnTreeItemCollapsed;
        _treeView.ItemDoubleClicked += OnTreeItemDoubleClicked;
        _treeView.ItemRightClicked += OnTreeItemRightClicked;
        _treeView.MouseHandler.RMBReleasedInside += OnTreeRightClick;

        var toolbar = BuildToolbar();

        _summaryText = new MGTextBlock(_window, "No world loaded")
        {
            Margin = new Thickness(6, 4, 6, 4),
            VerticalAlignment = VerticalAlignment.Center,
        };

        _root = new MGDockPanel(_window);
        _root.TryAddChild(toolbar, Dock.Top);
        _root.TryAddChild(_summaryText, Dock.Bottom);
        _root.TryAddChild(_treeView, Dock.Top);

        EditorProjectAuthoringService.ProjectLoaded += OnProjectLoaded;

        Update();
        return _root;
    }

    /// <summary>The frame update: follows the current world and applies to the tree what changed since the last frame.</summary>
    public void Update()
    {
        AttachCurrentWorld();

        if (_isTreeDirty || (_root != null && _treeView != null && _treeView.Items.Count == 0 && _currentWorld != null))
        {
            RebuildTree();
        }
        else
        {
            ApplyPendingChanges();
        }

        ShowViewSelection();
    }

    /// <summary>
    /// Highlights and counts the other entities the view holds selected, when it holds the one the editor edits.
    /// </summary>
    private void ShowViewSelection()
    {
        if (_fillViewSelection == null || _treeView == null)
        {
            return;
        }

        _viewSelection.Clear();
        _fillViewSelection(_viewSelection);
        var holdsEdited = _selectedEntity != null && _viewSelection.Contains(_selectedEntity);
        var count = holdsEdited ? _viewSelection.Count : 0;

        for (var i = _highlightedItems.Count - 1; i >= 0; i--)
        {
            var item = _highlightedItems[i];
            if (!holdsEdited || !_itemToEntity.TryGetValue(item, out var entity) || ReferenceEquals(entity, _selectedEntity)
                || !_viewSelection.Contains(entity))
            {
                item.IsExtraSelected = false;
                _highlightedItems.RemoveAt(i);
            }
        }

        if (holdsEdited)
        {
            foreach (var entity in _viewSelection)
            {
                if (!ReferenceEquals(entity, _selectedEntity) && _entityToItem.TryGetValue(entity, out var item) && !item.IsExtraSelected)
                {
                    item.IsExtraSelected = true;
                    _highlightedItems.Add(item);
                }
            }
        }

        if (_highlightedCount != count)
        {
            _highlightedCount = count;
            UpdateSummary();
        }
    }

    /// <summary>Shows the current world at once when it is another one; changes within the same world wait for <see cref="Update"/>.</summary>
    internal void AttachCurrentWorld()
    {
        var world = _getCurrentWorld();
        if (!ReferenceEquals(_currentWorld, world))
        {
            AttachWorld(world);
            RebuildTree();
        }
    }

    /// <summary>Brings the tree up to date now when it is behind the world, for code that reads it before the next <see cref="Update"/>.</summary>
    internal void EnsureTreeUpToDate()
    {
        if (_isTreeDirty)
        {
            RebuildTree();
        }
        else
        {
            ApplyPendingChanges();
        }
    }

    public void Refresh()
    {
        AttachWorld(_getCurrentWorld());
        RebuildTree();
    }

    public void SetSelectedEntity(Entity entity)
    {
        SetSelectionState(null, entity, entity != null ? 1 : 0);
    }

    public void SetSelectedWorld(World world)
    {
        SetSelectionState(world, null, world != null ? 1 : 0);
    }

    public void SetSelectionState(World world, Entity entity, int selectedEntityCount)
    {
        _selectedWorld = world;
        _selectedEntity = entity;
        _selectedEntityCount = selectedEntityCount;

        // The tree is behind the world: the next update applies this selection, reveals it and writes the summary. Changing the
        // tree here would do it once per change of a gesture that selects what it adds.
        if (HasPendingChanges)
        {
            _isSelectionPending = true;
            return;
        }

        UpdateSummary();

        if (_treeView == null)
        {
            return;
        }

        _suppressSelectionChanged = true;
        try
        {
            if (entity == null)
            {
                if (world != null && _worldRootItem != null)
                {
                    _treeView.SelectItem(_worldRootItem);
                    _treeView.ScrollIntoView(_worldRootItem);
                }
                else
                {
                    _treeView.ClearSelection();
                }

                return;
            }

            // No row: the filter hides the entity, or it belongs to a world that is not shown (an edit-world entity while play
            // mode shows its copy). The tree is not built again for it.
            if (!_entityToItem.TryGetValue(entity, out var item))
            {
                _treeView.ClearSelection();
                return;
            }

            ExpandAncestors(item);
            _treeView.SelectItem(item);
            _treeView.ScrollIntoView(item);
        }
        finally
        {
            _suppressSelectionChanged = false;
        }
    }

    private MGElement BuildToolbar()
    {
        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Margin = new Thickness(4, 4, 4, 2),
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var addButton = CreateIconButton(EditorIcons.FilePlus, _ => AddEntity(_selectedEntity));
        var duplicateButton = CreateIconButton(EditorIcons.CopyPlus ?? EditorIcons.Copy, _ => DuplicateSelectedEntity());
        var deleteButton = CreateIconButton(EditorIcons.Trash, _ => DeleteSelectedEntity());
        var refreshButton = CreateIconButton(EditorIcons.RefreshCw, _ => Refresh());

        _searchBox = new MGTextBox(_window)
        {
            PreferredWidth = 160,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _searchBox.SetText(_filterText);
        _searchBox.TextChanged += OnSearchTextChanged;

        toolbar.TryAddChild(addButton);
        toolbar.TryAddChild(duplicateButton);
        toolbar.TryAddChild(deleteButton);
        toolbar.TryAddChild(refreshButton);
        toolbar.TryAddChild(new MGTextBlock(_window, "Search")
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        });
        toolbar.TryAddChild(_searchBox);

        return toolbar;
    }

    private MGButton CreateIconButton(Texture2D icon, Action<MGButton> onClick)
    {
        var button = new MGButton(_window, onClick)
        {
            PreferredWidth = 28,
            PreferredHeight = 28,
        };

        if (icon != null)
        {
            button.SetContent(new MGImage(_window, EditorIcons.AsImage(icon)!, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 16,
                PreferredHeight = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        return button;
    }

    private void OnProjectLoaded(object sender, EventArgs e)
    {
        Refresh();
    }

    private void OnSearchTextChanged(object sender, MGUI.Shared.Helpers.EventArgs<string> e)
    {
        _filterText = e.NewValue?.Trim() ?? string.Empty;
        RebuildTree();
    }

    private void OnTreeSelectionChanged(object sender, MGTreeViewItem item)
    {
        if (_suppressSelectionChanged)
        {
            return;
        }

        if (ReferenceEquals(item, _worldRootItem))
        {
            _selectedWorld = _currentWorld;
            _selectedEntity = null;
            _selectedEntityCount = _selectedWorld != null ? 1 : 0;
            UpdateSummary();
            SelectedWorldChanged?.Invoke(_selectedWorld);
            return;
        }

        _selectedWorld = null;
        _selectedEntity = _itemToEntity.TryGetValue(item, out var entity) ? entity : null;
        _selectedEntityCount = _selectedEntity != null ? 1 : 0;
        UpdateSummary();
        SelectedEntityChanged?.Invoke(_selectedEntity);
    }

    private void OnTreeItemExpanded(object sender, MGTreeViewItem item)
    {
        if (_itemToEntity.TryGetValue(item, out var entity))
        {
            _expandedEntityIds.Add(entity.Id);
        }
    }

    private void OnTreeItemCollapsed(object sender, MGTreeViewItem item)
    {
        if (_itemToEntity.TryGetValue(item, out var entity))
        {
            _expandedEntityIds.Remove(entity.Id);
        }
    }

    private void OnTreeItemDoubleClicked(object sender, MGTreeViewItem item)
    {
        if (_itemToEntity.TryGetValue(item, out var entity))
        {
            EntityDoubleClicked?.Invoke(entity);
        }
    }

    // Raised by the row before the tree handles the same release: a row outside the selection is selected before its menu
    // opens, one inside it keeps the selection whole.
    private void OnTreeItemRightClicked(object sender, MGTreeViewItem item)
    {
        _rightClickedItem = item;
        if (!ReferenceEquals(item, _treeView.SelectedItem) && !item.IsExtraSelected)
        {
            _treeView.SelectItem(item);
        }
    }

    private void OnTreeRightClick(object sender, BaseMouseReleasedEventArgs e)
    {
        EnsureTreeUpToDate();
        var menu = new MGContextMenu(_window, null);
        var selectedEntity = _treeView?.SelectedItem != null && _itemToEntity.TryGetValue(_treeView.SelectedItem, out var entity)
            ? entity
            : null;
        // Adding a child and renaming are about one entity: the one of the row clicked.
        if (_rightClickedItem != null && _itemToEntity.TryGetValue(_rightClickedItem, out var clicked))
        {
            selectedEntity = clicked;
        }

        _rightClickedItem = null;

        menu.AddButton("Add Entity", _ => AddEntity(selectedEntity));

        if (selectedEntity != null)
        {
            menu.AddButton("Rename", _ => RenameEntity(selectedEntity));
            menu.AddButton("Duplicate", _ => DuplicateSelectedEntity());
            menu.AddSeparator();
            menu.AddButton("Delete", _ => DeleteSelectedEntity());
        }

        menu.AddSeparator();
        menu.AddButton("Refresh", _ => Refresh());
        _treeView?.GetDesktop().TryOpenContextMenu(menu, e.Position);
    }

    private void AttachWorld(World world)
    {
        if (ReferenceEquals(_currentWorld, world))
        {
            return;
        }

        DetachWorld();
        _currentWorld = world;

        if (_currentWorld == null)
        {
            UpdateSummary();
            return;
        }

        _currentWorld.EntityAdded += OnWorldEntityAdded;
        _currentWorld.EntityRemoved += OnWorldEntityRemoved;
        _currentWorld.EntitiesClear += OnWorldEntitiesCleared;
        foreach (var entity in _currentWorld.Entities)
        {
            SubscribeEntityTree(entity);
        }

        UpdateSummary();
    }

    private void DetachWorld()
    {
        if (_currentWorld != null)
        {
            _currentWorld.EntityAdded -= OnWorldEntityAdded;
            _currentWorld.EntityRemoved -= OnWorldEntityRemoved;
            _currentWorld.EntitiesClear -= OnWorldEntitiesCleared;
        }

        foreach (var entity in _observedEntities.ToList())
        {
            UnsubscribeEntityTree(entity);
        }

        ClearPendingChanges();
        _currentWorld = null;
    }

    private void OnWorldEntityAdded(object sender, Entity entity)
    {
        SubscribeEntityTree(entity);
        _enteredPositions[entity] = _enteredEntities.Count;
        _enteredEntities.Add(entity);
    }

    private void OnWorldEntityRemoved(object sender, Entity entity)
    {
        UnsubscribeEntityTree(entity);
        _enteredPositions.Remove(entity);
        _leftEntities.Add(entity);
        if (ReferenceEquals(_selectedEntity, entity))
        {
            _selectedEntity = null;
            SelectedEntityChanged?.Invoke(null);
        }
    }

    private void OnWorldEntitiesCleared(object sender, EventArgs e)
    {
        foreach (var entity in _observedEntities.ToList())
        {
            UnsubscribeEntityTree(entity);
        }

        _isTreeDirty = true;
        _selectedEntity = null;
        SelectedEntityChanged?.Invoke(null);
    }

    private void SubscribeEntityTree(Entity entity)
    {
        if (!_observedEntities.Add(entity))
        {
            return;
        }

        entity.NameChanged += OnEntityNameChanged;

        foreach (var child in entity.Children)
        {
            SubscribeEntityTree(child);
        }
    }

    private void UnsubscribeEntityTree(Entity entity)
    {
        if (!_observedEntities.Remove(entity))
        {
            return;
        }

        entity.NameChanged -= OnEntityNameChanged;

        foreach (var child in entity.Children)
        {
            UnsubscribeEntityTree(child);
        }
    }

    private void OnEntityNameChanged(object sender, EntityNameChangedEventArgs e)
    {
        _renamedEntities.Add((Entity)sender);
    }

    // Rows leave first, then rows enter in the order of their entries: an entity that left and came back gets a new row at the end,
    // as it has a new place at the end in the world.
    private void ApplyPendingChanges()
    {
        if (!HasPendingRowChanges)
        {
            return;
        }

        if (_treeView == null || _worldRootItem == null)
        {
            ClearPendingChanges();
            return;
        }

        bool isSelectionPending = _isSelectionPending;
        _suppressSelectionChanged = true;
        try
        {
            for (var i = 0; i < _leftEntities.Count; i++)
            {
                RemoveRow(_leftEntities[i]);
            }

            PruneRows();

            for (var i = 0; i < _enteredEntities.Count; i++)
            {
                var entity = _enteredEntities[i];
                if (_enteredPositions.TryGetValue(entity, out var position) && position == i)
                {
                    AddRow(entity);
                }
            }

            for (var i = 0; i < _renamedEntities.Count; i++)
            {
                ApplyName(_renamedEntities[i]);
            }

            PruneRows();
        }
        finally
        {
            _suppressSelectionChanged = false;
        }

        ClearPendingChanges();
        RefreshRowOpacities();
        UpdateSummary();

        // The selection is applied, and scrolled to, only when it changes: a selection asked while the changes waited, or the
        // selected entity back under a new row.
        if (isSelectionPending
            || (_selectedEntity != null && _entityToItem.TryGetValue(_selectedEntity, out var selected) && _treeView.SelectedItem != selected))
        {
            SetSelectionState(_selectedWorld, _selectedEntity, _selectedEntityCount);
        }
    }

    private void ClearPendingChanges()
    {
        _enteredEntities.Clear();
        _enteredPositions.Clear();
        _leftEntities.Clear();
        _renamedEntities.Clear();
        _rowsToPrune.Clear();
        _isSelectionPending = false;
    }

    // With a filter, a name decides whether the entity shows: its row, and the parents that only lead to it, enter or leave.
    private void ApplyName(Entity entity)
    {
        if (IsFiltering && !ShouldIncludeEntity(entity))
        {
            RemoveRow(entity);
        }
        else if (_entityToItem.TryGetValue(entity, out var item))
        {
            _nameBlocks[item].SetText(FTTokenizer.EscapeMarkdown(entity.Name));
        }
        else if (IsFiltering)
        {
            AddRow(entity);
        }
    }

    private void RemoveRow(Entity entity)
    {
        if (!_entityToItem.TryGetValue(entity, out var item))
        {
            return;
        }

        var selected = _treeView.SelectedItem;
        if (selected != null && (ReferenceEquals(selected, item) || item.IsAncestorOf(selected)))
        {
            _treeView.ClearSelection();
        }

        var parentRow = item.ParentItem;
        ForgetRows(item);
        parentRow?.RemoveItem(item);
        if (IsFiltering && parentRow != null)
        {
            _rowsToPrune.Add(parentRow);
        }
    }

    // A parent that only showed for a matching descendant leaves with the last one; its own parent is then looked at again.
    private void PruneRows()
    {
        for (var i = 0; i < _rowsToPrune.Count; i++)
        {
            if (_itemToEntity.TryGetValue(_rowsToPrune[i], out var entity) && !ShouldIncludeEntity(entity))
            {
                RemoveRow(entity);
            }
        }
    }

    private void ForgetRows(MGTreeViewItem item)
    {
        if (_itemToEntity.Remove(item, out var entity))
        {
            _entityToItem.Remove(entity);
        }

        _nameBlocks.Remove(item);
        for (var i = 0; i < item.Items.Count; i++)
        {
            ForgetRows(item.Items[i]);
        }
    }

    // An entity that left again before this update has no row; each entity of a group has its own entry, parent first. With a
    // filter, a matching entity brings the parents that lead to it, which may not be shown yet.
    private MGTreeViewItem AddRow(Entity entity)
    {
        if (_entityToItem.TryGetValue(entity, out var existing))
        {
            return existing;
        }

        bool isFiltering = IsFiltering;
        if (!_observedEntities.Contains(entity) || (isFiltering && !ShouldIncludeEntity(entity)))
        {
            return null;
        }

        var parentRow = entity.Parent == null ? _worldRootItem
            : isFiltering ? AddRow(entity.Parent) : _entityToItem.GetValueOrDefault(entity.Parent);
        if (parentRow == null)
        {
            return null;
        }

        var row = BuildEntityRow(entity);
        // The place among the siblings that are shown is the one the world gives it: last for most entries, but the editor puts
        // an entity back where it was when it undoes a deletion.
        parentRow.InsertItem(parentRow.Items.Count - CountShownSiblingsAfter(entity), row);

        return row;
    }

    /// <summary>The siblings read to place the rows that entered: what an addition costs in a large world.</summary>
    internal int SiblingReadCount { get; private set; }

    // Counted from the end: almost every entity that enters is the last one, and the walk stops at it. One put back in its
    // place costs the walk down to that place.
    private int CountShownSiblingsAfter(Entity entity)
    {
        var count = 0;
        if (entity.Parent == null)
        {
            var roots = _currentWorld.Entities;
            for (var i = roots.Count - 1; i >= 0; i--)
            {
                SiblingReadCount++;
                if (ReferenceEquals(roots[i], entity))
                {
                    break;
                }

                if (_entityToItem.ContainsKey(roots[i]))
                {
                    count++;
                }
            }

            return count;
        }

        // The children are only given as a sequence; the entity keeps them in a list, read in place.
        var children = entity.Parent.Children as IReadOnlyList<Entity> ?? entity.Parent.Children.ToList();
        for (var i = children.Count - 1; i >= 0; i--)
        {
            SiblingReadCount++;
            if (ReferenceEquals(children[i], entity))
            {
                break;
            }

            if (_entityToItem.ContainsKey(children[i]))
            {
                count++;
            }
        }

        return count;
    }

    private bool IsFiltering => !string.IsNullOrWhiteSpace(_filterText);

    /// <summary>Dims the names of the entities the game does not draw, without building a row. The game code may show or hide an
    /// entity without an event: every change of the tree reads the visibility again too.</summary>
    internal void RefreshRowOpacities()
    {
        foreach (var (item, nameBlock) in _nameBlocks)
        {
            nameBlock.Opacity = GetNameOpacity(_itemToEntity[item]);
        }
    }

    private static float GetNameOpacity(Entity entity)
        => HiddenEntitiesViewRules.IsHiddenInGame(entity) ? HiddenEntityNameOpacity : 1f;

    private void RebuildTree()
    {
        _isTreeDirty = false;
        ClearPendingChanges();

        if (_treeView == null)
        {
            return;
        }

        TreeRebuildCount++;
        _itemToEntity.Clear();
        _entityToItem.Clear();
        _nameBlocks.Clear();
        _treeView.ClearItems();
        _worldRootItem = null;

        if (_currentWorld == null)
        {
            UpdateSummary();
            return;
        }

        _worldRootItem = new MGTreeViewItem(_window)
        {
            IsExpanded = true,
            Header = BuildWorldHeader(_currentWorld),
        };

        foreach (var entity in _currentWorld.Entities)
        {
            if (ShouldIncludeEntity(entity))
            {
                _worldRootItem.AddItem(BuildTreeItem(entity));
            }
        }

        _treeView.AddItem(_worldRootItem);

        UpdateSummary();
        SetSelectionState(_selectedWorld, _selectedEntity, _selectedEntityCount);
    }

    private MGElement BuildWorldHeader(World world)
    {
        var header = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var icon = EditorIcons.Layers ?? EditorIcons.ListTree ?? EditorIcons.Box;
        if (icon != null)
        {
            header.TryAddChild(new MGImage(_window, EditorIcons.AsImage(icon)!, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 16,
                PreferredHeight = 16,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        header.TryAddChild(new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(string.IsNullOrWhiteSpace(world.Name) ? "World" : world.Name))
        {
            VerticalAlignment = VerticalAlignment.Center,
        });

        return header;
    }

    private MGTreeViewItem BuildTreeItem(Entity entity)
    {
        var item = BuildEntityRow(entity);
        foreach (var child in entity.Children)
        {
            if (ShouldIncludeEntity(child))
            {
                item.AddItem(BuildTreeItem(child));
            }
        }

        return item;
    }

    private MGTreeViewItem BuildEntityRow(Entity entity)
    {
        RowBuildCount++;
        var item = new MGTreeViewItem(_window)
        {
            IsExpanded = !string.IsNullOrWhiteSpace(_filterText) || _expandedEntityIds.Contains(entity.Id),
        };
        item.Header = BuildEntityHeader(entity, out var nameBlock);
        _nameBlocks[item] = nameBlock;

        // MGTreeView.ItemDoubleClicked fires only for items that have children, so an item without children listens to
        // its own double click, as the demos main menu does. An item with children is left to the tree's event.
        item.MouseHandler.LMBDoubleClickedInside += (_, _) =>
        {
            if (!item.HasItems)
            {
                EntityDoubleClicked?.Invoke(entity);
            }
        };

        _itemToEntity[item] = entity;
        _entityToItem[entity] = item;

        return item;
    }

    private MGElement BuildEntityHeader(Entity entity, out MGTextBlock nameBlock)
    {
        var header = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            AllowDrop = true,
        };
        header.DragEnter += (_, e) => OnEntityHeaderDrag(e);
        header.DragOver += (_, e) => OnEntityHeaderDrag(e);
        header.Drop += (_, e) => DropParticleAssetOnEntity(entity, e.Data.GetData<List<ContentItem>>());

        var icon = EditorIcons.ListTree ?? EditorIcons.Box ?? EditorIcons.Layers;
        if (icon != null)
        {
            header.TryAddChild(new MGImage(_window, EditorIcons.AsImage(icon)!, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 16,
                PreferredHeight = 16,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        nameBlock = new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(entity.Name))
        {
            VerticalAlignment = VerticalAlignment.Center,
            // An entity the game does not draw (it or an ancestor has is_visible false) shows a dimmed name.
            Opacity = GetNameOpacity(entity),
        };

        header.TryAddChild(nameBlock);

        return header;
    }

    private void OnEntityHeaderDrag(DragDropEventArgs e)
    {
        e.Data.DropEffect = TryResolveFirstParticleAsset(e.Data.GetData<List<ContentItem>>(), out _)
            ? DragDropEffect.Copy
            : DragDropEffect.None;
    }

    private void DropParticleAssetOnEntity(Entity entity, IReadOnlyList<ContentItem> draggedItems)
    {
        if (!TryResolveFirstParticleAsset(draggedItems, out var assetInfo))
        {
            return;
        }

        var existingComponent = entity.GetComponent<ParticleSystemComponent>();
        var previousSelection = _selectedEntity;

        if (existingComponent != null)
        {
            Guid previousAssetId = existingComponent.ParticleEffectAssetId;
            ExecuteWorldCommand(
                "Update Particle System Component",
                () =>
                {
                    EditorParticleSystemComponentService.ApplyParticleAsset(entity, existingComponent, assetInfo.Id);
                    ApplySelectionAfterMutation(entity);
                },
                () =>
                {
                    EditorParticleSystemComponentService.ApplyParticleAsset(entity, existingComponent, previousAssetId);
                    ApplySelectionAfterMutation(previousSelection);
                });
            return;
        }

        var component = EditorParticleSystemComponentService.CreateParticleComponent(assetInfo.Id, Microsoft.Xna.Framework.Vector3.Zero);
        var attachment = EditorParticleSystemComponentService.CreateAttachment(entity);
        ExecuteWorldCommand(
            "Add Particle System Component",
            () =>
            {
                EditorParticleSystemComponentService.AttachComponent(entity, component, attachment);
                ApplySelectionAfterMutation(entity);
            },
            () =>
            {
                EditorParticleSystemComponentService.DetachComponent(entity, component, attachment);
                ApplySelectionAfterMutation(previousSelection);
            });
    }

    private bool TryResolveFirstParticleAsset(IReadOnlyList<ContentItem> draggedItems, out AssetInfo assetInfo)
    {
        assetInfo = null!;
        if (_currentWorld == null || !AssetCatalog.IsLoaded || draggedItems == null || draggedItems.Count == 0)
        {
            return false;
        }

        for (int index = 0; index < draggedItems.Count; index++)
        {
            ContentItem item = draggedItems[index];
            if (item.IsDirectory || !string.Equals(item.Extension, Constants.FileNameExtensions.Particle, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!TryGetProjectRelativePath(item.FullPath, out var relativePath))
            {
                continue;
            }

            assetInfo = AssetCatalog.GetByFileName(relativePath)
                ?? AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

            if (assetInfo == null)
            {
                string normalizedRelativePath = NormalizeAssetPath(relativePath);
                foreach (var candidate in AssetCatalog.AssetInfos)
                {
                    if (string.Equals(NormalizeAssetPath(candidate.FileName), normalizedRelativePath, StringComparison.OrdinalIgnoreCase))
                    {
                        assetInfo = candidate;
                        break;
                    }
                }
            }

            if (assetInfo != null)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetProjectRelativePath(string fullPath, out string relativePath)
    {
        relativePath = string.Empty;

        string projectPath = EngineEnvironment.ResolveProjectPath(EngineEnvironment.ProjectPath);
        if (string.IsNullOrWhiteSpace(projectPath))
        {
            return false;
        }

        string normalizedProjectPath = Path.GetFullPath(projectPath);
        string normalizedFullPath = Path.GetFullPath(fullPath);
        string projectRootWithSeparator = normalizedProjectPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        if (!normalizedFullPath.StartsWith(projectRootWithSeparator, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(normalizedFullPath, normalizedProjectPath, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        relativePath = Path.GetRelativePath(normalizedProjectPath, normalizedFullPath);
        return !string.IsNullOrWhiteSpace(relativePath);
    }

    private static string NormalizeAssetPath(string path)
    {
        return path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
            .TrimStart(Path.DirectorySeparatorChar);
    }

    private bool ShouldIncludeEntity(Entity entity)
    {
        if (string.IsNullOrWhiteSpace(_filterText))
        {
            return true;
        }

        if (entity.Name.Contains(_filterText, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return entity.Children.Any(ShouldIncludeEntity);
    }

    private void ExpandAncestors(MGTreeViewItem item)
    {
        var current = item.ParentItem;
        while (current != null)
        {
            current.IsExpanded = true;
            if (_itemToEntity.TryGetValue(current, out var entity))
            {
                _expandedEntityIds.Add(entity.Id);
            }

            current = current.ParentItem;
        }
    }

    private void UpdateSummary()
    {
        if (_summaryText == null)
        {
            return;
        }

        if (_currentWorld == null)
        {
            _summaryText.SetText("No world loaded");
            return;
        }

        // Every entity of the world is observed: no walk of the world.
        int entityCount = _observedEntities.Count;
        if (_selectedWorld != null && _selectedEntity == null)
        {
            _summaryText.SetText($"{entityCount} entit{(entityCount == 1 ? "y" : "ies")} - world selected");
            return;
        }

        // The view may hold more than the one entity the editor edits.
        var selectedCount = Math.Max(_selectedEntityCount, _highlightedCount);
        if (selectedCount > 0)
        {
            _summaryText.SetText($"{entityCount} entit{(entityCount == 1 ? "y" : "ies")} - {selectedCount} selected");
            return;
        }

        _summaryText.SetText($"{entityCount} entit{(entityCount == 1 ? "y" : "ies")}");
    }

    private void AddEntity(Entity parent)
    {
        if (_currentWorld == null)
        {
            return;
        }

        var entity = new Entity
        {
            Name = GenerateUniqueEntityName("Entity"),
        };

        if (!EditorWorldOperations.AddEntity(WorldHistoryContext, _currentWorld, entity, parent, _selectedEntity, ApplySelectionAfterMutation))
        {
            ShowHierarchyRefusal();
        }
    }

    // What the buttons and the menu act on, in the order of the world: every entity shown as selected, less those under another
    // of them, which goes where its parent goes. The edited one alone when the view does not hold it.
    private List<Entity> GetEntitiesToActOn()
    {
        var entities = new List<Entity>();
        if (_selectedEntity == null || _currentWorld == null)
        {
            return entities;
        }

        _viewSelection.Clear();
        _fillViewSelection?.Invoke(_viewSelection);
        if (!_viewSelection.Contains(_selectedEntity))
        {
            entities.Add(_selectedEntity);
            return entities;
        }

        foreach (var entity in EnumerateEntities(_currentWorld.Entities))
        {
            if (_viewSelection.Contains(entity) && !EditorViewportGizmoController.HasSelectedAncestor(entity, _viewSelection))
            {
                entities.Add(entity);
            }
        }

        return entities;
    }

    private void DuplicateSelectedEntity()
    {
        var entities = GetEntitiesToActOn();
        if (entities.Count == 0)
        {
            return;
        }

        var edited = _selectedEntity;
        var followed = entities.Contains(edited) ? edited : entities[0];
        try
        {
            if (entities.Count == 1)
            {
                if (!DuplicateEntity(followed, edited, ApplySelectionAfterMutation))
                {
                    ShowHierarchyRefusal();
                }

                return;
            }

            // One entry for all of them; leaving without the commit undoes the copies already made.
            using var transaction = EditorHistoryService.Current.OpenTransaction(WorldHistoryContext, $"Duplicate {entities.Count} Entities");
            // First in, so last undone: it gives the whole selection back once the copies have left.
            if (_captureViewSelection?.Invoke() is { } restoreSelection)
            {
                ExecuteWorldCommand("Restore selection", () => { }, restoreSelection);
            }

            foreach (var entity in entities)
            {
                // Only the copy of the edited entity takes the selection, and only its undo gives it back.
                if (!DuplicateEntity(entity, edited, ReferenceEquals(entity, followed) ? ApplySelectionAfterMutation : null))
                {
                    transaction.Cancel();
                    ShowHierarchyRefusal();
                    return;
                }
            }

            transaction.Commit();
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.IO.IOException or UnauthorizedAccessException or Newtonsoft.Json.JsonException)
        {
            Logs.WriteError($"Could not duplicate '{followed.Name}': {exception.Message}");
            new EditorMessageBoxes(_window.Desktop).ShowMessage("Duplicate Entity", exception.Message);
        }
    }

    private bool DuplicateEntity(Entity entity, Entity selectionAfterUndo, Action<Entity> select)
    {
        var duplicate = entity.Clone();
        duplicate.Name = GenerateUniqueEntityName($"{entity.Name} Copy");
        return EditorWorldOperations.DuplicateEntity(WorldHistoryContext, _currentWorld, duplicate, entity.Parent, selectionAfterUndo, select, entity);
    }

    // The same path as the Delete key of the view: one entry, and every entity back at its place by its undo.
    private void DeleteSelectedEntity()
    {
        var entities = GetEntitiesToActOn();
        if (entities.Count > 0
            && !WorldViewportPanel.DeleteEntities(WorldHistoryContext, _currentWorld, entities, ApplySelectionAfterMutation,
                _captureViewSelection?.Invoke()))
        {
            ShowHierarchyRefusal();
        }
    }

    private void ShowHierarchyRefusal()
    {
        new EditorMessageBoxes(_window.Desktop).ShowMessage("Entity hierarchy", "Cannot change a referenced hierarchy. Edit the source entity asset instead.");
    }

    private void RenameEntity(Entity entity)
    {
        ShowNameEditor(
            "Rename Entity",
            entity.Name,
            value => EditorWorldOperations.RenameEntity(WorldHistoryContext, entity, value, ApplySelectionAfterMutation));
    }

    private static readonly EditorHistoryContext WorldHistoryContext = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    private void ExecuteWorldCommand(string description, Action execute, Action undo)
    {
        EditorHistoryService.Current.Execute(WorldHistoryContext, new EditorDelegateCommand(description, execute, undo));
    }

    private void ApplySelectionAfterMutation(Entity entity)
    {
        _selectedWorld = null;
        _selectedEntity = entity;
        _selectedEntityCount = entity != null ? 1 : 0;
        SelectedEntityChanged?.Invoke(entity);
        SetSelectedEntity(entity);
    }

    internal void ShowNameEditor(string title, string initialValue, Action<string> onConfirm)
    {
        if (_window.Desktop == null)
        {
            return;
        }

        const int width = 360;
        const int height = 140;
        var editorDialog = new EditorDialog(_window, width, height, title);
        var dialog = editorDialog.Window;

        var stack = new MGStackPanel(dialog, Orientation.Vertical)
        {
            Spacing = 8,
            Padding = new Thickness(8),
        };

        var textBox = new MGTextBox(dialog);
        textBox.SetText(initialValue);

        var buttonRow = new MGStackPanel(dialog, Orientation.Horizontal)
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
        };

        var okButton = new MGButton(dialog, _ => editorDialog.Accept());
        okButton.SetContent(new MGTextBlock(dialog, "OK"));
        okButton.PreferredWidth = 80;

        var cancelButton = new MGButton(dialog, _ => editorDialog.Cancel());
        cancelButton.SetContent(new MGTextBlock(dialog, "Cancel"));
        cancelButton.PreferredWidth = 80;

        buttonRow.TryAddChild(okButton);
        buttonRow.TryAddChild(cancelButton);

        stack.TryAddChild(new MGTextBlock(dialog, "Name")
        {
            VerticalAlignment = VerticalAlignment.Center,
        });
        stack.TryAddChild(textBox);
        stack.TryAddChild(buttonRow);

        editorDialog.Open(stack, textBox, () =>
        {
            var value = textBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            onConfirm(value);
            return true;
        });
    }

    private IEnumerable<Entity> EnumerateEntities(IEnumerable<Entity> roots)
    {
        foreach (var root in roots)
        {
            yield return root;
            foreach (var child in EnumerateEntities(root.Children))
            {
                yield return child;
            }
        }
    }

    private string GenerateUniqueEntityName(string baseName)
    {
        if (_currentWorld == null)
        {
            return baseName;
        }

        var existingNames = EnumerateEntities(_currentWorld.Entities)
            .Select(x => x.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!existingNames.Contains(baseName))
        {
            return baseName;
        }

        for (int index = 2; index < 10000; index++)
        {
            var candidate = $"{baseName} ({index})";
            if (!existingNames.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{baseName} ({Guid.NewGuid():N})";
    }
}