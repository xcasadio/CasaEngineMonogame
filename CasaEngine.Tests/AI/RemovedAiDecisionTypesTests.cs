using CasaEngine.Framework.AI.Messaging;
using Xunit;

namespace CasaEngine.Tests.AI;

public class RemovedAiDecisionTypesTests
{
    private const string RemovedNamespace = "CasaEngine.Framework.AI.Algorithms";

    private static readonly string[] RemovedMessageTypes =
    {
        "CasaEngine.Framework.AI.Messaging.IMessageManager",
        "CasaEngine.Framework.AI.Messaging.MessageHandlerDelegate",
        "CasaEngine.Framework.AI.Messaging.MessageManagerHandler"
    };

    [Fact]
    public void EngineAssembly_DoesNotContainTheDecisionAlgorithms()
    {
        var remaining = typeof(WorldMessageBus).Assembly.GetTypes()
            .Where(type => type.Namespace != null
                           && (type.Namespace == RemovedNamespace || type.Namespace.StartsWith(RemovedNamespace + ".", StringComparison.Ordinal)))
            .Select(type => type.FullName)
            .ToArray();

        Assert.Empty(remaining);
    }

    [Fact]
    public void EngineAssembly_DoesNotContainTheGlobalMessageManager()
    {
        var remaining = typeof(WorldMessageBus).Assembly.GetTypes()
            .Select(type => type.FullName!.Split('`')[0])
            .Intersect(RemovedMessageTypes)
            .ToArray();

        Assert.Empty(remaining);
    }
}
