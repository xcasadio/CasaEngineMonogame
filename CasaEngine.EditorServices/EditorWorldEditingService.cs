using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.EditorServices;

public static class EditorWorldEditingService
{
    public static IEnumerable<ITransformableObject> GetSelectableComponents(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.GetTransformableObjects();
    }

    public static void AddEntity(World world, Entity entity)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        entity.ReActivate();

        var entityReference = new EntityReference
        {
            Name = entity.Name,
            Entity = entity,
        };

        world.AddEntityReferenceImmediate(entityReference, entityReference.Entity);
    }

    public static void AddEntityReference(World world, EntityReference entityReference)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entityReference);
        ArgumentNullException.ThrowIfNull(entityReference.Entity);

        world.AddEntityReferenceImmediate(entityReference, entityReference.Entity);
    }

    public static void RemoveEntity(World world, Entity entity)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        world.RemoveEntityImmediate(entity);
    }

    public static void AttachEntity(World world, Entity entity, Entity? parent)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        entity.ReActivate();

        if (parent != null)
        {
            parent.AddChild(entity);
            return;
        }

        AddEntity(world, entity);
    }

    public static void DetachEntity(World world, Entity entity)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        if (entity.Parent != null)
        {
            // Destroy first (ADR-0157): the components are told about the deactivation while they are still
            // attached to the entity, then RemoveChild makes the world detach them.
            entity.Destroy();
            entity.Parent.RemoveChild(entity);
            return;
        }

        RemoveEntity(world, entity);
    }
}