using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.EditorServices;

/// <summary>
/// One entity and the place it enters (the world's list, or <see cref="Parent"/>), for an undoable editor command: the
/// command runs <see cref="Enter"/> and <see cref="Leave"/> in the direction its history asks, and the flags the entity
/// had when it last left are given back each time it enters again (ADR-0252), and so is the place it had among its
/// siblings and in the saved file (ADR-0605). The first entry of an entity that has never left keeps its own flags and
/// goes last. Several placements of one command enter in the reverse of the order they left.
/// </summary>
public sealed class EntityWorldPlacement
{
    private EntityActivationFlags? _flagsAtLastExit;
    private EntityReference? _referenceAtLastExit;
    // Where the entity was among its siblings, and its reference among the references; -1 before it has ever left.
    private int _indexAtLastExit = -1;
    private int _referenceIndexAtLastExit = -1;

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

        if (Parent == null)
        {
            world.MoveListedEntity(Entity, _indexAtLastExit, _referenceIndexAtLastExit);
        }
        else
        {
            Parent.MoveChild(Entity, _indexAtLastExit);
        }
    }

    public void Leave(World world)
    {
        _referenceAtLastExit = null;
        _referenceIndexAtLastExit = -1;
        if (Parent == null)
        {
            _indexAtLastExit = world.Entities.IndexOf(Entity);
            var references = EditorEntityJsonSerializer.GetEntityReferences(world);
            for (var i = 0; i < references.Count; i++)
            {
                if (ReferenceEquals(references[i].Entity, Entity))
                {
                    _referenceAtLastExit = references[i];
                    _referenceIndexAtLastExit = i;
                    break;
                }
            }
        }
        else
        {
            _indexAtLastExit = -1;
            for (var i = 0; i < Parent.ChildList.Count; i++)
            {
                if (ReferenceEquals(Parent.ChildList[i], Entity))
                {
                    _indexAtLastExit = i;
                    break;
                }
            }
        }
        _flagsAtLastExit = EditorWorldEditingService.LeaveWorld(world, Entity);
    }
}
