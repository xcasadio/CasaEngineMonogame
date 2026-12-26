using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// <c>World.HoldSpatialBounds</c>: the box an owner gives an entity in the spatial index stays there, whatever moves the entity,
/// until the owner gives another one or lets the entity go back to the box of its logic state.
/// </summary>
public sealed class WorldHeldSpatialBoundsTests
{
    private static readonly Vector3 Held = new(300f, 0f, 0f);
    private static readonly Vector3 Start = new(10f, 0f, 0f);

    private static BoundingBox Around(Vector3 point) => new(point - Vector3.One, point + Vector3.One);

    private static bool IsInIndex(World world, Entity entity, Vector3 point)
    {
        var found = new List<Entity>();
        world.QueryEntities(Around(point), found);
        return found.Contains(entity);
    }

    private static (World World, Entity Entity) CreateHeld()
    {
        World world = EntityLeavesWorldDetachTests.CreateWorld();
        var entity = new Entity { Name = "Held", RootComponent = new TransformComponent { LocalPosition = Start } };
        world.AddEntity(entity);
        world.Update(1f / 60f);
        world.HoldSpatialBounds(entity, Around(Held));
        return (world, entity);
    }

    private static void AssertOnlyAt(World world, Entity entity, Vector3 place, params Vector3[] others)
    {
        Assert.True(IsInIndex(world, entity, place), $"not found at {place}");
        Assert.All(others, other => Assert.False(IsInIndex(world, entity, other), $"found at {other}"));
    }

    [Fact]
    public void TheUpdatesOfTheWorld_LeaveTheHeldBox()
    {
        (World world, Entity entity) = CreateHeld();
        for (int update = 1; update <= 3; update++)
        {
            Vector3 place = Start + new Vector3(0f, 0f, 20f * update);
            entity.RootComponent!.LocalPosition = place;
            world.Update(1f / 60f);
            AssertOnlyAt(world, entity, Held, Start, place);
        }

        // Another box from the owner replaces the first one.
        world.HoldSpatialBounds(entity, Around(-Held));
        AssertOnlyAt(world, entity, -Held, Held);
    }

    [Fact]
    public void AChangeOfOrigin_LeavesTheHeldBox()
    {
        (World world, Entity entity) = CreateHeld();
        var offset = new Vector3(0f, 0f, 500f);
        world.ShiftEntities([entity], offset);
        Assert.Equal(Start + offset, entity.RootComponent!.Position);
        AssertOnlyAt(world, entity, Held, Start, Start + offset, Held + offset);
    }

    [Fact]
    public void ARefresh_EndsTheHold_EvenOfAnEntityThatDidNotMove()
    {
        (World world, Entity entity) = CreateHeld();
        world.RefreshSpatialBounds(entity);
        AssertOnlyAt(world, entity, Start, Held);

        // The world follows the entity again.
        Vector3 place = Start + new Vector3(0f, 0f, 50f);
        entity.RootComponent!.LocalPosition = place;
        world.Update(1f / 60f);
        AssertOnlyAt(world, entity, place, Start, Held);
    }

    [Fact]
    public void AnEntityThatEntersAgain_IsNotHeldAnyMore()
    {
        (World world, Entity entity) = CreateHeld();
        entity.Destroy();
        world.Update(1f / 60f);
        entity.ReActivate();
        world.AddEntity(entity);
        world.Update(1f / 60f);
        Vector3 place = Start + new Vector3(0f, 0f, 50f);
        entity.RootComponent!.LocalPosition = place;
        world.Update(1f / 60f);
        AssertOnlyAt(world, entity, place, Start, Held);
    }
}
