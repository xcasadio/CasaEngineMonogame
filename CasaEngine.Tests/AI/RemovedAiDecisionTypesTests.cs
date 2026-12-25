using CasaEngine.Framework.AI.Messaging;
using Xunit;

namespace CasaEngine.Tests.AI;

public class RemovedAiDecisionTypesTests
{
    private const string RemovedNamespace = "CasaEngine.Framework.AI.Algorithms";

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
}
