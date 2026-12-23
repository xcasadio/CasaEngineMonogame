using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.EditorServices;

/// <summary>
/// One entity and the place it enters (the world's list, or <see cref="Parent"/>), for an undoable editor command: the
/// command runs <see cref="Enter"/> and <see cref="Leave"/> in the direction its history asks, and the flags the entity
/// had when it last left are given back each time it enters again (ADR-0252). The first entry of an entity that has
/// never left keeps its own flags.
/// </summary>
public sealed class EntityWorldPlacement
{
    private EntityActivationFlags? _flagsAtLastExit;
    private EntityReference? _referenceAtLastExit;

    public EntityWorldPlacement(Entity entity, Entity? parent)
    {
        ArgumentNullException.ThrowIfNull(entity);
        Entity = entity;
        Parent = parent;
    }

    public Entity Entity { get; }

    public Entity? Parent { get; }

    public void Enter(World world)
    {
        if (Parent == null && _referenceAtLastExit != null)
        {
            Entity.ClearToBeRemoved();
            EditorWorldEditingService.AddEntityReference(world, _referenceAtLastExit);
            _flagsAtLastExit?.ApplyTo(Entity);
        }
        else
        {
            EditorWorldEditingService.EnterWorld(world, Entity, Parent, _flagsAtLastExit);
        }
    }

    public void Leave(World world)
    {
        _referenceAtLastExit = Parent == null
            ? EditorEntityJsonSerializer.GetEntityReferences(world).FirstOrDefault(reference => ReferenceEquals(reference.Entity, Entity))
            : null;
        _flagsAtLastExit = EditorWorldEditingService.LeaveWorld(world, Entity);
    }
}
