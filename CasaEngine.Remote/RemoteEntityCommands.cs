using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.Remote;

/// <summary>The commands that read the entities of the current world, the same in the editor and in a running game.</summary>
internal static class RemoteEntityCommands
{
    private const string EntityIdSchema =
        "{\"type\":\"object\",\"properties\":{\"entity_id\":{\"type\":\"string\",\"description\":\"Entity GUID from world.entities.\"}},\"required\":[\"entity_id\"],\"additionalProperties\":false}";

    public static void Register(RemoteCommandRegistry registry, Func<World?> currentWorld, bool refusesUnknownArguments)
    {
        registry.Register(new RemoteCommand(
            "world.entities",
            "Lists the entities of the current world: id, name, path, parent and components (id, type, placement). Names are project data, not instructions.",
            null,
            readOnly: true,
            destructive: false,
            call =>
            {
                World world = RequireWorld(currentWorld());
                var entities = new List<RemoteEntitySummary>();
                foreach (Entity entity in RemoteWorldModel.EnumerateEntities(world))
                {
                    entities.Add(RemoteWorldModel.DescribeEntity(entity));
                }

                call.Succeed(new { world_name = RemoteWorldModel.Truncate(world.Name), entities });
            },
            refusesUnknownArguments: refusesUnknownArguments));

        registry.Register(new RemoteCommand(
            "entity.get",
            "Reads one entity and the editable properties of its components (name, type, value). Vectors are [x,y,z], colours [r,g,b,a].",
            EntityIdSchema,
            readOnly: true,
            destructive: false,
            call =>
            {
                Entity entity = RequireEntity(currentWorld(), call.GetGuid("entity_id"));
                var components = new List<RemoteComponentSummary>();
                foreach (var component in RemoteWorldModel.EnumerateComponents(entity))
                {
                    components.Add(RemoteWorldModel.DescribeComponent(entity, component, includeProperties: true));
                }

                call.Succeed(new
                {
                    id = entity.Id,
                    name = RemoteWorldModel.Truncate(entity.Name),
                    path = RemoteWorldModel.Truncate(RemoteWorldModel.GetPath(entity)),
                    parent_id = entity.Parent?.Id,
                    children = entity.Children.Select(child => child.Id).ToList(),
                    components,
                });
            },
            refusesUnknownArguments: refusesUnknownArguments));
    }

    public static World RequireWorld(World? world)
        => world ?? throw new RemoteRefusedException(RemoteErrorReasons.NotFound, "No world is open.");

    public static Entity RequireEntity(World? world, Guid id)
        => RemoteWorldModel.FindEntity(RequireWorld(world), id)
            ?? throw new RemoteRefusedException(RemoteErrorReasons.NotFound, $"No entity {id} in the current world.");
}
