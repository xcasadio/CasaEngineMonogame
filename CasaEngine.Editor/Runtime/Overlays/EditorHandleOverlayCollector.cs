#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// The handles and lines of the selection (ADR-0398): those of every component of the selected entity, or those of the selected
/// component only. Owns the targets. The lists are filled again only when the version of a target, the matrix of its component,
/// the selection or the registered providers change; a stable selection allocates nothing.
/// </summary>
internal sealed class EditorHandleOverlayCollector : IDisposable
{
    private sealed class Entry(EntityComponent component, IViewportHandleTarget target)
    {
        public EntityComponent Component { get; } = component;

        public IViewportHandleTarget Target { get; } = target;

        public long Version { get; set; }

        public Matrix World { get; set; }
    }

    private readonly ViewportHandleProviderRegistry _registry;
    private readonly List<Entry> _entries = [];
    private readonly List<ViewportHandleItem> _items = [];
    private readonly List<ViewportHandleLine> _lines = [];
    private readonly List<ViewportHandle> _handleBuffer = [];
    private readonly List<ViewportHandleLine> _lineBuffer = [];
    private readonly HashSet<EntityComponent> _failedComponents = [];
    private List<EntityComponent> _components = [];
    private List<EntityComponent> _componentBuffer = [];
    private Entity? _entity;
    private EntityComponent? _component;
    private EntityComponent? _handleComponent;
    private ViewportHandleId? _handle;
    private bool _targetsAreStale;
    private bool _listsAreStale;

    public EditorHandleOverlayCollector(ViewportHandleProviderRegistry registry)
    {
        _registry = registry;
    }

    public IReadOnlyList<ViewportHandleItem> Items => _items;

    public IReadOnlyList<ViewportHandleLine> Lines => _lines;

    /// <summary>How many times the lists were filled.</summary>
    public int CollectionCount { get; private set; }

    /// <summary>
    /// Follows the selection. A null <paramref name="entity"/> empties the lists. <paramref name="selection"/> gives the selected
    /// handle, which the provider may use to add others, such as tangents.
    /// </summary>
    public void Update(Entity? entity, EntityComponent? component, ViewportHandleSelection selection)
    {
        if (entity == null)
        {
            Clear();
            return;
        }

        bool selectionChanged = !ReferenceEquals(entity, _entity) || !ReferenceEquals(component, _component);
        if (selectionChanged)
        {
            // Clicking a handle selects its component: a target already there is kept, a failed one gets another chance.
            _failedComponents.Clear();
        }

        _entity = entity;
        _component = component;

        _componentBuffer.Clear();
        if (component != null)
        {
            _componentBuffer.Add(component);
        }
        else
        {
            AddComponents(entity, _componentBuffer);
        }

        if (_targetsAreStale || selectionChanged || !AreSame(_components, _componentBuffer))
        {
            (_components, _componentBuffer) = (_componentBuffer, _components);
            RebuildTargets();
        }

        if (_handle != selection.Handle || !ReferenceEquals(_handleComponent, selection.Component))
        {
            _handle = selection.Handle;
            _handleComponent = selection.Component;
            _listsAreStale = true;
        }

        for (int index = _entries.Count - 1; index >= 0; index--)
        {
            CheckEntry(_entries[index]);
        }

        if (_listsAreStale)
        {
            Collect();
        }
    }

    /// <summary>The target of a component shown now, or null.</summary>
    public IViewportHandleTarget? GetTarget(EntityComponent? component)
    {
        for (int index = 0; index < _entries.Count; index++)
        {
            if (ReferenceEquals(_entries[index].Component, component))
            {
                return _entries[index].Target;
            }
        }

        return null;
    }

    /// <summary>Asks again, at the next update, the providers that had nothing to edit: a component may have received its asset.</summary>
    public void RetryMissingTargets() => _targetsAreStale = true;

    /// <summary>Forgets every target at once, after a provider was registered or unregistered.</summary>
    public void InvalidateProviders()
    {
        ReleaseTargets();
        _targetsAreStale = true;
    }

    /// <summary>Removes the handles of a target whose provider threw, until the selection changes.</summary>
    public void MarkFailed(IViewportHandleContent target)
    {
        for (int index = 0; index < _entries.Count; index++)
        {
            if (ReferenceEquals(_entries[index].Target, target))
            {
                RemoveFailed(_entries[index]);
                Collect();
                return;
            }
        }
    }

    /// <summary>Releases the targets and empties the lists.</summary>
    public void Clear()
    {
        if (_entity == null)
        {
            return;
        }

        ReleaseTargets();
        _failedComponents.Clear();
        _components.Clear();
        _componentBuffer.Clear();
        _entity = null;
        _component = null;
        _handleComponent = null;
        _handle = null;
        _targetsAreStale = false;
        _listsAreStale = false;
    }

    public void Dispose() => Clear();

    private void RebuildTargets()
    {
        _targetsAreStale = false;

        for (int index = _entries.Count - 1; index >= 0; index--)
        {
            if (!_components.Contains(_entries[index].Component))
            {
                Release(_entries[index]);
                _entries.RemoveAt(index);
                _listsAreStale = true;
            }
        }

        for (int index = 0; index < _components.Count; index++)
        {
            EntityComponent component = _components[index];
            if (GetTarget(component) != null
                || _failedComponents.Contains(component)
                || !_registry.TryGetProvider(component.GetType(), out var provider))
            {
                continue;
            }

            try
            {
                var target = provider.CreateTarget(component);
                if (target != null)
                {
                    _entries.Add(new Entry(component, target));
                    _listsAreStale = true;
                }
            }
            catch (Exception exception)
            {
                _failedComponents.Add(component);
                ViewportHandleEditSession.LogFailure(component, exception);
            }
        }
    }

    private void CheckEntry(Entry entry)
    {
        long version;
        try
        {
            version = entry.Target.Version;
        }
        catch (Exception exception)
        {
            ViewportHandleEditSession.LogFailure(entry.Component, exception);
            RemoveFailed(entry);
            return;
        }

        Matrix world = entry.Component is SceneComponent sceneComponent ? sceneComponent.WorldMatrixWithScale : Matrix.Identity;
        if (version != entry.Version || world != entry.World)
        {
            _listsAreStale = true;
        }

        entry.Version = version;
        entry.World = world;
    }

    private void Collect()
    {
        _items.Clear();
        _lines.Clear();
        CollectionCount++;

        for (int index = 0; index < _entries.Count; index++)
        {
            Entry entry = _entries[index];
            _handleBuffer.Clear();
            _lineBuffer.Clear();
            try
            {
                ViewportHandleId? selected = ReferenceEquals(entry.Component, _handleComponent) ? _handle : null;
                entry.Target.CollectHandles(selected, _handleBuffer);
                entry.Target.CollectLines(selected, _lineBuffer);
            }
            catch (Exception exception)
            {
                ViewportHandleEditSession.LogFailure(entry.Component, exception);
                RemoveFailed(entry);
                index--;
                continue;
            }

            for (int handleIndex = 0; handleIndex < _handleBuffer.Count; handleIndex++)
            {
                _items.Add(new ViewportHandleItem(entry.Target, _handleBuffer[handleIndex]));
            }

            _lines.AddRange(_lineBuffer);
        }

        _listsAreStale = false;
    }

    private void RemoveFailed(Entry entry)
    {
        _entries.Remove(entry);
        _failedComponents.Add(entry.Component);
        _listsAreStale = true;
        Release(entry);
    }

    private void ReleaseTargets()
    {
        for (int index = 0; index < _entries.Count; index++)
        {
            Release(_entries[index]);
        }

        _entries.Clear();
        _items.Clear();
        _lines.Clear();
        _handleBuffer.Clear();
        _listsAreStale = true;
    }

    private static void Release(Entry entry)
    {
        try
        {
            entry.Target.Dispose();
        }
        catch (Exception exception)
        {
            ViewportHandleEditSession.LogFailure(entry.Component, exception);
        }
    }

    private static bool AreSame(List<EntityComponent> left, List<EntityComponent> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (int index = 0; index < left.Count; index++)
        {
            if (!ReferenceEquals(left[index], right[index]))
            {
                return false;
            }
        }

        return true;
    }

    internal static void AddComponents(Entity entity, List<EntityComponent> components)
    {
        if (entity.RootComponent != null)
        {
            AddTree(entity.RootComponent, components);
        }

        if (entity.Components is IReadOnlyList<EntityComponent> attached)
        {
            for (int index = 0; index < attached.Count; index++)
            {
                AddTree(attached[index], components);
            }
        }
    }

    private static void AddTree(EntityComponent component, List<EntityComponent> components)
    {
        // A component may be both in the list of the entity and in the tree of its root.
        if (components.Contains(component))
        {
            return;
        }

        components.Add(component);
        if (component is SceneComponent sceneComponent)
        {
            for (int index = 0; index < sceneComponent.Children.Count; index++)
            {
                AddTree(sceneComponent.Children[index], components);
            }
        }
    }
}
