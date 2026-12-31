using CasaEngine.Core.Time;
using CasaEngine.EditorServices;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.AI.Navigation;

/// <summary>Audit S25-D16: a steering obstacle or wall that moves is avoided where it is from the next world update on.</summary>
public sealed class SteeringMovedObstacleTests
{
    private const float CellSize = UniformGridSteeringSpatialIndex.DefaultCellSize;
    private const float FarX = 20f + 5f * CellSize;

    [Fact]
    public void AMovedObstacle_IsFoundAtItsNewPlaceAfterTheNextUpdate()
    {
        var world = new World { Name = "SteeringMovedObstacleWorld" };
        Entity box = Add(world, "box", 20f, new SteeringObstacleComponent { Radius = 5f });
        Assert.Single(Obstacles(world, 20f));

        box.RootComponent.Position = new Vector3(FarX, 0f, 0f);
        Tick(world, 1);

        Assert.Empty(Obstacles(world, 20f));
        Assert.Equal(new Vector2(FarX, 0f), Assert.Single(Obstacles(world, FarX)).Position);
    }

    [Fact]
    public void AnObstacleWhoseRadiusGrows_IsReadAgain()
    {
        var world = new World { Name = "SteeringMovedObstacleWorld" };
        var obstacle = new SteeringObstacleComponent { Radius = 5f };
        Add(world, "box", 20f, obstacle);
        Assert.Single(Obstacles(world, 20f));

        obstacle.Radius = 9f;
        Tick(world, 1);

        Assert.Equal(9f, Assert.Single(Obstacles(world, 20f)).Radius);
    }

    [Fact]
    public void AMovedWall_IsFoundAtItsNewPlaceAfterTheNextUpdate()
    {
        var world = new World { Name = "SteeringMovedObstacleWorld" };
        Entity wall = Add(world, "wall", 20f, new SteeringWallComponent { LocalStart = new Vector2(-5f, 0f), LocalEnd = new Vector2(5f, 0f) });
        Assert.Single(Walls(world, 20f));

        wall.RootComponent.Position = new Vector3(FarX, 0f, 0f);
        Tick(world, 1);

        Assert.Empty(Walls(world, 20f));
        Assert.Single(Walls(world, FarX));
    }

    [Fact]
    public void NothingMoved_TheQueryOfANewUpdate_DoesNotAllocate()
    {
        var world = new World { Name = "SteeringMovedObstacleWorld" };
        Add(world, "box", 20f, new SteeringObstacleComponent { Radius = 5f });
        Add(world, "wall", 30f, new SteeringWallComponent { LocalStart = new Vector2(-5f, 0f), LocalEnd = new Vector2(5f, 0f) });
        var index = world.SpatialServices.SteeringIndex;
        var obstacles = new List<SteeringObstacleSnapshot>(4);
        var walls = new List<SteeringWallSnapshot>(4);
        var seen = new HashSet<Entity>(4);
        BoundingBox bounds = Bounds(20f);
        for (int frame = 1; frame <= 3; frame++)
        {
            Tick(world, frame);
            index.QueryObstacles(bounds, obstacles, seen);
            index.QueryWalls(bounds, walls, seen);
        }

        Tick(world, 4);
        long before = AllocationWindow.Start();
        index.QueryObstacles(bounds, obstacles, seen);
        index.QueryWalls(bounds, walls, seen);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0L, allocated);
        Assert.Single(walls);
    }

    private static Entity Add(World world, string name, float x, EntityComponent provider)
    {
        var entity = new Entity { Name = name, RootComponent = new LightComponent() };
        entity.RootComponent.Position = new Vector3(x, 0f, 0f);
        entity.AddComponent(provider);
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return entity;
    }

    private static BoundingBox Bounds(float x) => new(new Vector3(x - 10f, -10f, -10f), new Vector3(x + 10f, 10f, 10f));

    private static List<SteeringObstacleSnapshot> Obstacles(World world, float x)
    {
        var results = new List<SteeringObstacleSnapshot>();
        world.SpatialServices.SteeringIndex.QueryObstacles(Bounds(x), results, []);
        return results;
    }

    private static List<SteeringWallSnapshot> Walls(World world, float x)
    {
        var results = new List<SteeringWallSnapshot>();
        world.SpatialServices.SteeringIndex.QueryWalls(Bounds(x), results, []);
        return results;
    }

    private static void Tick(World world, int frame) => world.Update(FrameTime.FromElapsedTime(0.016f, frame));
}
