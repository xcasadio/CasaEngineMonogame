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

    /// <summary>
    /// Attaches <paramref name="entity"/> as <see cref="AttachEntity(World, Entity, Entity?)"/> does, then hides it again when
    /// <paramref name="wasVisible"/> is false. The reactivation shows the entity and detaching hides it, so an entity that
    /// starts hidden (<c>is_visible</c> false, ADR-0129) would come back visible: the caller reads
    /// <see cref="Entity.IsVisible"/> before the entity is detached or first added and gives it here.
    /// </summary>
    public static void AttachEntity(World world, Entity entity, Entity parent, bool wasVisible)
    {
        AttachEntity(world, entity, parent);

        if (!wasVisible)
        {
            entity.IsVisible = false;
        }
    }

    public static void DetachEntity(World world, Entity entity)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        if (entity.Parent != null)
        {
            entity.Parent.RemoveChild(entity);
            entity.Destroy();
            return;
        }

        RemoveEntity(world, entity);
    }
}