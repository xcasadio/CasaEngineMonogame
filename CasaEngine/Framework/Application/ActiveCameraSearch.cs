using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Application;

/// <summary>
/// Finds the camera a view moves to when its own camera stops being active (ADR-0169). Walks the entities of the world
/// depth first: each root entity in the order of the world's list, its own cameras first (its root component and the scene
/// components under it, then its entity components), then its child entities in the order of their list. Reads
/// <see cref="EntityComponent.IsActiveInWorld"/> only and allocates nothing.
/// </summary>
internal static class ActiveCameraSearch
{
    /// <summary>The first active camera of <paramref name="world"/>, or null when no camera is active.</summary>
    internal static CameraComponent FindFirstActiveCamera(Scene.World.World world)
    {
        var entities = world.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            var camera = FindInEntity(entities[i]);
            if (camera != null)
            {
                return camera;
            }
        }

        return null;
    }

    private static CameraComponent FindInEntity(Entity entity)
    {
        // An entity that is not active has no active component, and its children, which inherit its enabled state, are not
        // active either.
        if (entity == null || !entity.IsActiveInWorld)
        {
            return null;
        }

        var camera = FindInSceneTree(entity.RootComponent);
        if (camera != null)
        {
            return camera;
        }

        var components = entity.ComponentList;
        for (int i = 0; i < components.Count; i++)
        {
            if (components[i] is SceneComponent sceneComponent)
            {
                camera = FindInSceneTree(sceneComponent);
                if (camera != null)
                {
                    return camera;
                }
            }
        }

        var children = entity.ChildList;
        for (int i = 0; i < children.Count; i++)
        {
            camera = FindInEntity(children[i]);
            if (camera != null)
            {
                return camera;
            }
        }

        return null;
    }

    private static CameraComponent FindInSceneTree(SceneComponent component)
    {
        if (component == null)
        {
            return null;
        }

        if (component is CameraComponent camera && camera.IsActiveInWorld)
        {
            return camera;
        }

        var children = component.Children;
        for (int i = 0; i < children.Count; i++)
        {
            var found = FindInSceneTree(children[i]);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }
}
