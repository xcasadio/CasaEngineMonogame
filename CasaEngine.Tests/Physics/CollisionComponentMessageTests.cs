using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.ContentBrowser;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CollisionComponentMessageTests : IDisposable
{
    private readonly PhysicsWorld _physics = new(useExternalViewManagement: false);
    private readonly World _world = new();
    private readonly WarningRecorder _log = new();

    public CollisionComponentMessageTests()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
        Set(nameof(World.Game), game);
        Set(nameof(World.PhysicsWorld), _physics);
        Logs.AddLogger(_log);
    }

    public void Dispose()
    {
        _physics.Dispose();
    }

    [Fact]
    public void ADynamicBodyWithoutMassIsReportedOnce()
    {
        var collision = Collision(PhysicsType.Dynamic, "Sensor");

        Enter(collision, "Crate");
        collision.Owner!.IsEnabled = false;
        collision.Owner!.IsEnabled = true;

        var warning = Assert.Single(_log.Warnings);
        Assert.Contains("'Crate'", warning);
        Assert.Contains("'Sensor'", warning);
        Assert.Single(collision.Bodies);
    }

    [Fact]
    public void ADynamicBodyWithAMassIsNotReported()
    {
        var collision = Collision(PhysicsType.Dynamic, "Sensor");
        collision.PhysicsDefinition.Mass = 1f;

        Enter(collision, "Crate");

        Assert.Empty(_log.Warnings);
    }

    private static CollisionComponent Collision(PhysicsType type, string name)
    {
        var collision = new CollisionComponent { Name = name };
        collision.PhysicsDefinition.PhysicsType = type;
        collision.Fixtures.Add(new ColliderFixture(new Box()));
        return collision;
    }

    private void Enter(CollisionComponent collision, string entityName)
    {
        var entity = new Entity { Name = entityName, RootComponent = collision };
        ManualEntityEntry.Enter(entity, _world);
    }

    private void Set(string property, object value)
        => typeof(World).GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(_world, value);
}
