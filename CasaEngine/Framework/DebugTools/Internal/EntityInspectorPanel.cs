using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using CasaEngine.Framework.Scene.Entities;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using GameWorld = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// The entities of the running world and the values of the one chosen, read only. It keeps identifiers and weak references,
/// never the world or an entity, and walks the world only while it is updated, at most twice a second for the tree.
/// </summary>
internal sealed class EntityInspectorPanel
{
    private const double RebuildSeconds = 0.5;

    private readonly MGWindow _window;
    private readonly Func<GameWorld> _world;
    private readonly Func<double> _seconds;
    private readonly MGTreeView _tree;
    private readonly Dictionary<MGTreeViewItem, Guid> _ids = new();
    private readonly Dictionary<Guid, MGTreeViewItem> _items = new();
    private readonly HashSet<Guid> _expanded = new();
    private readonly WeakReference<GameWorld> _shownWorld = new(null);
    private readonly WeakReference<Entity> _selected = new(null);
    private Guid _selectedId;
    private double _nextWalk;
    private int _signature;
    private string _searchText = string.Empty;
    private bool _isRebuildNeeded = true;
    private bool _isFillingTree;

    public EntityInspectorPanel(MGWindow window, Func<GameWorld> world, Func<double> seconds = null)
    {
        _window = window;
        _world = world;
        _seconds = seconds ?? (() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);

        var search = new MGTextBox(window, 256)
        {
            AcceptsReturn = false,
            AcceptsTab = false,
            MinLines = 1,
            MaxLines = 1,
            WrapText = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            PlaceholderText = "Search",
        };
        search.TextChanged += (_, e) => SearchText = e.NewValue;

        _tree = new MGTreeView(window) { HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 120, MaxHeight = 220 };
        _tree.SelectionChanged += (_, item) =>
        {
            if (!_isFillingTree)
            {
                Select(item != null && _ids.TryGetValue(item, out var id) ? id : Guid.Empty);
            }
        };

        Inspector = new MGInspector(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        var root = new MGDockPanel(window);
        root.TryAddChild(search, Dock.Top);
        root.TryAddChild(_tree, Dock.Top);
        root.TryAddChild(Inspector, Dock.Top);
        Root = root;
    }

    public MGElement Root { get; }

    public MGInspector Inspector { get; }

    public MGTreeView Tree => _tree;

    public Guid SelectedId => _selectedId;

    /// <summary>Keeps the entities whose name contains this text, case ignored, and their parents.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            value ??= string.Empty;
            if (!string.Equals(_searchText, value, StringComparison.Ordinal))
            {
                _searchText = value;
                _isRebuildNeeded = true;
            }
        }
    }

    /// <summary>Chooses the entity of this identifier, or none.</summary>
    public void Select(Guid id)
    {
        var world = _world();
        var entity = id == Guid.Empty || world == null ? null : Find(world.Entities, id);
        _selectedId = entity?.Id ?? Guid.Empty;
        _selected.SetTarget(entity);
        Show(entity);

        _isFillingTree = true;
        _tree.SelectedItem = entity != null && _items.TryGetValue(entity.Id, out var item) ? item : null;
        _isFillingTree = false;
    }

    /// <summary>Each frame while the panel is shown, and only then.</summary>
    public void Update()
    {
        var world = _world();
        bool isNewWorld = !_shownWorld.TryGetTarget(out var shown) ? world != null : !ReferenceEquals(shown, world);
        if (_selectedId != Guid.Empty
            && (isNewWorld || !_selected.TryGetTarget(out var entity) || entity.ToBeRemoved || !ReferenceEquals(entity.World, world)))
        {
            Select(Guid.Empty);
        }

        double now = _seconds();
        if (isNewWorld || _isRebuildNeeded || now >= _nextWalk)
        {
            _nextWalk = now + RebuildSeconds;
            int signature = world == null ? 0 : Signature(world.Entities, 17);
            if (isNewWorld || _isRebuildNeeded || signature != _signature)
            {
                _signature = signature;
                _isRebuildNeeded = false;
                _shownWorld.SetTarget(world);
                Fill(world);
            }
        }

        Inspector.RefreshValues();
    }

    private static int Signature(IList<Entity> entities, int seed)
    {
        for (int i = 0; i < entities.Count; i++)
        {
            seed = Signature(entities[i], seed);
        }

        return seed;
    }

    private static int Signature(Entity entity, int seed)
    {
        seed = HashCode.Combine(seed, entity.Id, entity.Name, entity.ToBeRemoved);
        var children = entity.ChildList;
        for (int i = 0; i < children.Count; i++)
        {
            seed = Signature(children[i], HashCode.Combine(seed, 1));
        }

        return seed;
    }

    private static Entity Find(IList<Entity> entities, Guid id)
    {
        for (int i = 0; i < entities.Count; i++)
        {
            if (Find(entities[i], id) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static Entity Find(Entity entity, Guid id)
    {
        if (entity.Id == id)
        {
            return entity.ToBeRemoved ? null : entity;
        }

        var children = entity.ChildList;
        for (int i = 0; i < children.Count; i++)
        {
            if (Find(children[i], id) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private void Fill(GameWorld world)
    {
        foreach (var (item, id) in _ids)
        {
            if (item.IsExpanded)
            {
                _expanded.Add(id);
            }
            else
            {
                _expanded.Remove(id);
            }
        }

        _isFillingTree = true;
        _tree.ClearItems();
        _ids.Clear();
        _items.Clear();
        if (world != null)
        {
            for (int i = 0; i < world.Entities.Count; i++)
            {
                if (ItemOf(world.Entities[i]) is { } item)
                {
                    _tree.AddItem(item);
                }
            }
        }

        _tree.SelectedItem = _items.TryGetValue(_selectedId, out var selected) ? selected : null;
        _isFillingTree = false;
    }

    // Null when neither the entity nor one of its children passes the search.
    private MGTreeViewItem ItemOf(Entity entity)
    {
        if (entity.ToBeRemoved)
        {
            return null;
        }

        List<MGTreeViewItem> children = null;
        var list = entity.ChildList;
        for (int i = 0; i < list.Count; i++)
        {
            if (ItemOf(list[i]) is { } child)
            {
                (children ??= []).Add(child);
            }
        }

        if (children == null && _searchText.Length > 0
            && (entity.Name == null || !entity.Name.Contains(_searchText, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var item = new MGTreeViewItem(_window) { Header = string.IsNullOrEmpty(entity.Name) ? entity.Id.ToString() : entity.Name };
        if (children != null)
        {
            foreach (var child in children)
            {
                item.AddItem(child);
            }
        }

        item.IsExpanded = _searchText.Length > 0 || _expanded.Contains(entity.Id);
        _ids.Add(item, entity.Id);
        _items.Add(entity.Id, item);
        return item;
    }

    // The rows hold the components of the chosen entity: choosing none lets them go.
    private void Show(Entity entity)
    {
        var builder = new InspectorBuilder();
        if (entity != null)
        {
            var components = entity.ComponentList;
            int index = 0;
            if (entity.RootComponent is { } root)
            {
                Add(builder, root, ref index);
            }

            for (int i = 0; i < components.Count; i++)
            {
                Add(builder, components[i], ref index);
            }
        }

        Inspector.Tree = builder.Build();
    }

    private static void Add(InspectorBuilder builder, object component, ref int index)
    {
        string key = index++.ToString(CultureInfo.InvariantCulture);
        var category = builder.Category(key, component.GetType().Name);
        var properties = InspectableProperties.GetEditableProperties(component);
        for (int i = 0; i < properties.Count; i++)
        {
            var property = properties[i];
            category.Property(property.Name, new InspectorProperty<string>(() => Text(property, component)), property.DisplayName,
                property.Description);
        }

        if (component is Scene.Entities.Components.SceneComponent scene)
        {
            for (int i = 0; i < scene.Children.Count; i++)
            {
                Add(builder, scene.Children[i], ref index);
            }
        }
    }

    // A getter of a game may throw: the row says it instead of the value.
    private static string Text(PropertyDescriptor property, object component)
    {
        try
        {
            return Convert.ToString(property.GetValue(component), CultureInfo.InvariantCulture) ?? string.Empty;
        }
        catch (Exception exception)
        {
            return $"{exception.GetType().Name}: {exception.Message}";
        }
    }
}
