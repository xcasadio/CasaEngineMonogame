using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// The walk the overlay collectors share: an entity that is removed, disabled or hidden is skipped with what it carries.
/// Reuses its list: nothing is allocated once the list has grown.
/// </summary>
public abstract class EditorEntityOverlayCollector<TItem>
{
    private readonly List<TItem> _items = [];

    private protected EditorEntityOverlayCollector()
    {
    }

    public IReadOnlyList<TItem> Items => _items;

    public IReadOnlyList<TItem> Collect(
        World world,
        Entity selectedEntity,
        EntityComponent selectedComponent)
    {
        selectedComponent = SelectionOf(selectedComponent);
        _items.Clear();

        if (world == null)
        {
            return _items;
        }

        var entities = world.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            CollectEntity(entities[index], selectedEntity, selectedComponent);
        }

        return _items;
    }

    /// <summary>
    /// Collects from <paramref name="root"/> and its children only, for a preview that marks the object it shows and not the
    /// rest of its world. A null root gives an empty list.
    /// </summary>
    public IReadOnlyList<TItem> CollectFrom(
        Entity root,
        Entity selectedEntity,
        EntityComponent selectedComponent)
    {
        selectedComponent = SelectionOf(selectedComponent);
        _items.Clear();

        if (root != null)
        {
            CollectEntity(root, selectedEntity, selectedComponent);
        }

        return _items;
    }

    /// <summary>The selected component as this collector compares it.</summary>
    private protected virtual EntityComponent SelectionOf(EntityComponent selectedComponent) => selectedComponent;

    /// <summary>Adds the item of <paramref name="component"/> when it is one this collector marks.</summary>
    private protected abstract void CollectComponent(
        Entity entity,
        SceneComponent component,
        bool isSelectedEntity,
        EntityComponent selectedComponent);

    private protected void Add(in TItem item) => _items.Add(item);

    private void CollectEntity(Entity entity, Entity selectedEntity, EntityComponent selectedComponent)
    {
        // The inherited flags, as the engine reads them (ADR-0256): the children of a disabled or hidden entity are skipped
        // with it. IsActiveInWorld is not read: an entity of the edit world need not be active to be shown.
        if (entity.ToBeRemoved || !entity.IsEnabledInHierarchy || !entity.IsVisibleInHierarchy)
        {
            return;
        }

        bool isSelectedEntity = selectedComponent == null && ReferenceEquals(entity, selectedEntity);

        CollectSceneComponent(entity.RootComponent, entity, isSelectedEntity, selectedComponent);
        CollectStandaloneComponents(entity, isSelectedEntity, selectedComponent);
        CollectChildEntities(entity, selectedEntity, selectedComponent);
    }

    private void CollectStandaloneComponents(Entity entity, bool isSelectedEntity, EntityComponent selectedComponent)
    {
        if (entity.Components is IReadOnlyList<EntityComponent> components)
        {
            for (int index = 0; index < components.Count; index++)
            {
                CollectEntityComponent(components[index], entity, isSelectedEntity, selectedComponent);
            }

            return;
        }

        foreach (var component in entity.Components)
        {
            CollectEntityComponent(component, entity, isSelectedEntity, selectedComponent);
        }
    }

    private void CollectEntityComponent(
        EntityComponent component,
        Entity entity,
        bool isSelectedEntity,
        EntityComponent selectedComponent)
    {
        if (!ReferenceEquals(component, entity.RootComponent) && component is SceneComponent sceneComponent)
        {
            CollectSceneComponent(sceneComponent, entity, isSelectedEntity, selectedComponent);
        }
    }

    private void CollectSceneComponent(
        SceneComponent sceneComponent,
        Entity entity,
        bool isSelectedEntity,
        EntityComponent selectedComponent)
    {
        if (sceneComponent == null)
        {
            return;
        }

        CollectComponent(entity, sceneComponent, isSelectedEntity, selectedComponent);

        var children = sceneComponent.Children;
        for (int index = 0; index < children.Count; index++)
        {
            CollectSceneComponent(children[index], entity, isSelectedEntity, selectedComponent);
        }
    }

    private void CollectChildEntities(Entity entity, Entity selectedEntity, EntityComponent selectedComponent)
    {
        if (entity.Children is IReadOnlyList<Entity> children)
        {
            for (int index = 0; index < children.Count; index++)
            {
                CollectEntity(children[index], selectedEntity, selectedComponent);
            }

            return;
        }

        foreach (var child in entity.Children)
        {
            CollectEntity(child, selectedEntity, selectedComponent);
        }
    }
}
