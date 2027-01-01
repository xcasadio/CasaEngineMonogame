using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// Collects the cameras of the world (perspective and 2D) the editor marks with an icon (docs/tasks/editor-camera-gizmo-tasks.md,
/// P1). Same filters and same walk as <see cref="EditorLightOverlayCollector"/>: an entity that is removed, disabled or
/// hidden is skipped with what it carries. Reuses its list: nothing is allocated once the list has grown to the number of
/// cameras of the world.
/// </summary>
public sealed class EditorCameraOverlayCollector
{
    private readonly List<EditorCameraOverlayItem> _items = [];

    public IReadOnlyList<EditorCameraOverlayItem> Items => _items;

    /// <summary>
    /// A camera the collector leaves out: the one the view looks through (P6): its icon and its frustum are not drawn from
    /// its own point of view. Null (the default) leaves none out.
    /// </summary>
    public CameraComponent ExcludedCamera { get; set; }

    public IReadOnlyList<EditorCameraOverlayItem> Collect(
        World world,
        Entity selectedEntity,
        EntityComponent selectedComponent)
    {
        _items.Clear();
        selectedComponent = EditorCameraPreviewRules.CameraOf(selectedComponent);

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
    /// Collects the cameras of <paramref name="root"/> and its children only, for a preview that marks the object it shows and
    /// not the rest of its world. A null root gives an empty list.
    /// </summary>
    public IReadOnlyList<EditorCameraOverlayItem> CollectFrom(
        Entity root,
        Entity selectedEntity,
        EntityComponent selectedComponent)
    {
        _items.Clear();
        selectedComponent = EditorCameraPreviewRules.CameraOf(selectedComponent);

        if (root != null)
        {
            CollectEntity(root, selectedEntity, selectedComponent);
        }

        return _items;
    }

    private void CollectEntity(Entity entity, Entity selectedEntity, EntityComponent selectedComponent)
    {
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
        if (ReferenceEquals(component, entity.RootComponent))
        {
            return;
        }

        if (component is SceneComponent sceneComponent)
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

        if (sceneComponent is CameraComponent cameraComponent)
        {
            AddCamera(entity, cameraComponent, isSelectedEntity, selectedComponent);
        }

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

    private void AddCamera(
        Entity entity,
        CameraComponent cameraComponent,
        bool isSelectedEntity,
        EntityComponent selectedComponent)
    {
        if (ReferenceEquals(cameraComponent, ExcludedCamera))
        {
            return;
        }

        bool isSelectedCamera = ReferenceEquals(cameraComponent, selectedComponent);
        bool isSelected = isSelectedCamera || (selectedComponent == null && isSelectedEntity);

        _items.Add(new EditorCameraOverlayItem(
            entity,
            cameraComponent,
            cameraComponent.WorldMatrixNoScale.Translation,
            isSelected));
    }
}
