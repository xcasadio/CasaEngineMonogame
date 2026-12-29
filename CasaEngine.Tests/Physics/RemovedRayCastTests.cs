using System.Reflection;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics.Bepu;
using Xunit;

namespace CasaEngine.Tests.Physics;

public class RemovedRayCastTests
{
    [Theory]
    [InlineData(typeof(IPhysicsWorld))]
    [InlineData(typeof(PhysicsWorld))]
    [InlineData(typeof(BepuPhysicsEngine))]
    public void PhysicsType_DoesNotDeclareTheRayCastsThatOnlyThrew(Type type)
    {
        var remaining = type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Select(method => method.Name)
            .Where(name => name is "WorldRayCast" or "NearBodyWorldRayCast")
            .ToArray();

        Assert.Empty(remaining);
    }
}
