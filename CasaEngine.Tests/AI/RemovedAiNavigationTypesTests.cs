using CasaEngine.Framework.AI.Messaging;
using Xunit;

namespace CasaEngine.Tests.AI;

public class RemovedAiNavigationTypesTests
{
    private static readonly string[] RemovedGraphSearchNamespaces =
    {
        "CasaEngine.Framework.AI.Graphs",
        "CasaEngine.Framework.AI.Pathfinding"
    };

    [Fact]
    public void EngineAssembly_DoesNotContainTheGraphSearch()
    {
        var remaining = typeof(WorldMessageBus).Assembly.GetTypes()
            .Where(type => RemovedGraphSearchNamespaces.Contains(type.Namespace)
                           || type.FullName!.Split('`')[0] == "CasaEngine.Framework.AI.Navigation.NavigationEdge")
            .Select(type => type.FullName)
            .ToArray();

        Assert.Empty(remaining);
    }

    [Fact]
    public void EngineAssembly_DoesNotContainTheOlderSteeringBehaviours()
    {
        var remaining = typeof(WorldMessageBus).Assembly.GetTypes()
            .Where(type => type.Namespace == "CasaEngine.Framework.AI.Navigation.SteeringsBehaviors"
                           || type.FullName!.Split('`')[0] == "CasaEngine.Framework.AI.Navigation.MovingObject")
            .Select(type => type.FullName)
            .ToArray();

        Assert.Empty(remaining);
    }
}
