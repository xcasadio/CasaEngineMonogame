using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.EditorServices;

/// <summary>
/// The world edits that make an entity leave a world or come back to it. Every editor command that does so goes through
/// <see cref="LeaveWorld"/> and <see cref="EnterWorld(World, Entity, Entity?, EntityActivationFlags?)"/> (ADR-0252): the
/// enabled and visible flags the entity had are given back after it has entered, so its components are initialized
/// with the world before any activation reaches them and a hidden or disabled entity stays so.
/// </summary>
public static class EditorWorldEditingService
{
    /// <summary>Returns the backing asset ID of a referenced branch, or null for an inline entity.</summary>
    public static Guid? GetReferencedBranchAssetId(World world, Entity? entity)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (entity == null)
        {
            return null;
        }

        while (entity.Parent != null)
        {
            entity = entity.Parent;
        }

        return EditorEntityJsonSerializer.GetEntityReferences(world)
            .FirstOrDefault(reference => reference.AssetId != Guid.Empty && ReferenceEquals(reference.Entity, entity))?.AssetId;
    }

    public static IEnumerable<ITransformableObject> GetSelectableComponents(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.GetTransformableObjects();
    }

    /// <summary>
    /// Puts <paramref name="entity"/> in the world's list, enabled and visible once it has entered. To keep the flags the
    /// entity has, use <see cref="EnterWorld(World, Entity, Entity?, EntityActivationFlags?)"/>.
    /// </summary>
    public static void AddEntity(World world, Entity entity)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        EnterWorld(world, entity, null, EntityActivationFlags.Active);
    }

    public static void AddEntityReference(World world, EntityReference entityReference)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entityReference);
        ArgumentNullException.ThrowIfNull(entityReference.Entity);

        world.AddEntityReferenceImmediate(entityReference, entityReference.Entity);
        EditorEntityJsonSerializer.CaptureLoadedReference(entityReference);
    }

    public static void RemoveEntity(World world, Entity entity)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        world.RemoveEntityImmediate(entity);
    }

    /// <summary>
    /// Puts <paramref name="entity"/> in the world's list, or under <paramref name="parent"/>, enabled and visible once
    /// it has entered. To keep the flags the entity has, or to give back the ones <see cref="LeaveWorld"/> returned, use
    /// <see cref="EnterWorld(World, Entity, Entity?, EntityActivationFlags?)"/>.
    /// </summary>
    public static void AttachEntity(World world, Entity entity, Entity? parent)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        EnterWorld(world, entity, parent, EntityActivationFlags.Active);
    }

    /// <summary>
    /// Removes <paramref name="entity"/> from the world or from its parent, destroyed. The flags it had are lost: use
    /// <see cref="LeaveWorld"/> when it may come back.
    /// </summary>
    public static void DetachEntity(World world, Entity entity)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        if (entity.Parent != null)
        {
            // Destroy first (ADR-0248): the components are told about the deactivation while they are still
            // attached to the entity, then RemoveChild makes the world detach them.
            entity.Destroy();
            entity.Parent.RemoveChild(entity);
            return;
        }

        RemoveEntity(world, entity);
    }

    /// <summary>
    /// Removes <paramref name="entity"/> as <see cref="DetachEntity"/> does and returns the flags it had before its
    /// destruction, to give back to <see cref="EnterWorld(World, Entity, Entity?, EntityActivationFlags?)"/>.
    /// </summary>
    public static EntityActivationFlags LeaveWorld(World world, Entity entity)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        var flags = EntityActivationFlags.Of(entity);
        DetachEntity(world, entity);
        return flags;
    }

    /// <summary>
    /// Puts <paramref name="entity"/> in the world's list, or under <paramref name="parent"/>. The destroyed mark is
    /// cleared before the entry, without touching the flags (the next world update would remove the entity again
    /// otherwise). The entity is initialized with the world with the flags it has; then, when <paramref name="flags"/>
    /// is given, they are set, so an enabled entity is enabled after its components have entered. Without
    /// <paramref name="flags"/> the entity keeps its own (a fresh entity or asset).
    /// </summary>
    public static void EnterWorld(World world, Entity entity, Entity? parent, EntityActivationFlags? flags = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(entity);

        entity.ClearToBeRemoved();

        if (parent != null)
        {
            parent.AddChild(entity);
        }
        else
        {
            world.AddEntityReferenceImmediate(new EntityReference { Name = entity.Name, Entity = entity }, entity);
        }

        flags?.ApplyTo(entity);
    }
}
