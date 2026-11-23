using CasaEngine.EditorServices;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.AI.Navigation;

/// <summary>
/// ADR-0162 (L50): <c>World.ClearEntities</c> empties the world's list before it raises <c>EntitiesClear</c>, so an index
/// that unsubscribed by walking <c>World.Entities</c> kept its component subscriptions on the old entities and registered
/// an obstacle added to one of them after the clear.
/// </summary>
public sealed class SteeringSpatialIndexClearTests
{
    private static readonly BoundingBox Everything = new(new Vector3(-1000f, -1000f, -1000f), new Vector3(1000f, 1000f, 1000f));

    private static (World World, Entity Entity) BuildWorldWithOneEntity()
    {
        var world = new World { Name = "SteeringIndexWorld" };
        var entity = new Entity { Name = "Rock", RootComponent = new LightComponent() };
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return (world, entity);
    }

    private static int CountObstacles(World world)
    {
        var results = new List<SteeringObstacleSnapshot>();
        world.SpatialServices.SteeringIndex.QueryObstacles(Everything, results, []);
        return results.Count;
    }

    [Fact]
    public void ObstacleAddedToAnEntityOfTheWorld_IsRegistered()
    {
        var (world, entity) = BuildWorldWithOneEntity();

        entity.AddComponent(new SteeringObstacleComponent { Radius = 10f });

        Assert.Equal(1, CountObstacles(world));
    }

    [Fact]
    public void ObstacleAddedToAnOldEntityAfterClear_IsNotRegistered()
    {
        var (world, entity) = BuildWorldWithOneEntity();

        world.Clear();
        entity.AddComponent(new SteeringObstacleComponent { Radius = 10f });

        Assert.Equal(0, CountObstacles(world));
    }

    [Fact]
    public void ObstacleAddedToAnOldEntityAfterClearEntities_IsNotRegistered()
    {
        var (world, entity) = BuildWorldWithOneEntity();

        world.ClearEntities();
        entity.AddComponent(new SteeringObstacleComponent { Radius = 10f });

        Assert.Equal(0, CountObstacles(world));
    }

    [Fact]
    public void ObstacleOfAnEntityRegisteredBeforeClear_IsGoneAfterClear()
    {
        var (world, entity) = BuildWorldWithOneEntity();
        entity.AddComponent(new SteeringObstacleComponent { Radius = 10f });
        Assert.Equal(1, CountObstacles(world));

        world.Clear();

        Assert.Equal(0, CountObstacles(world));
    }

    [Fact]
    public void AnEntityAddedAfterClear_IsRegisteredAgain()
    {
        var (world, _) = BuildWorldWithOneEntity();
        world.Clear();

        var newEntity = new Entity { Name = "NewRock", RootComponent = new LightComponent() };
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = newEntity });
        newEntity.AddComponent(new SteeringObstacleComponent { Radius = 10f });

        Assert.Equal(1, CountObstacles(world));
    }
}
