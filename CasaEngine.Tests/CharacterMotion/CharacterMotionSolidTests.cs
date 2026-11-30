using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.CharacterMotion;

/// <summary>
/// The arrival radius of a <c>MoveTo</c> that follows an entity grows by the radius of the solid of that entity (P7, P9).
/// The walk mesh is a Z-up square of side 10; the follower has a speed of 2 and a step of 0.5 s, so it walks 1 unit per step.
/// </summary>
public sealed class CharacterMotionSolidTests
{
    private const float Step = 0.5f;

    private static (World World, Entity Pawn) CreateRig(Vector3 position)
    {
        var json =
            "{\"up_axis\":\"z\",\"vertices\":[[0,0,0],[10,0,0],[10,10,0],[0,10,0]]," +
            "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
            "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]}";
        var world = new World { CollisionField = new WalkMeshCollisionField(WalkMeshAsset.Parse(json, "meshes/square.walkmesh")) };
        var pawn = new Entity { RootComponent = new TestSceneComponent() };
        var controller = new CharacterControllerComponent();
        controller.Settings.MaxHorizontalSpeed = 2f;
        controller.Settings.Acceleration = float.PositiveInfinity;
        controller.Settings.Deceleration = float.PositiveInfinity;
        controller.Settings.Gravity = 0f;
        pawn.AddComponent(controller);
        world.AddEntity(pawn);
        world.Update(FrameTime.FromElapsedTime(0f));
        controller.Teleport(position, 10);
        return (world, pawn);
    }

    private static Entity CreateTarget(World world, Vector3 position, float? solidRadius)
    {
        var target = new Entity { RootComponent = new TestSceneComponent() };
        target.RootComponent.Position = position;
        if (solidRadius.HasValue)
        {
            target.AddComponent(new SolidCylinderComponent { Radius = solidRadius.Value });
        }

        world.AddEntity(target);
        world.Update(FrameTime.FromElapsedTime(0f));
        return target;
    }

    private static void RunSteps(World world, int count)
    {
        for (var frame = 1; frame <= count; frame++)
        {
            world.Update(FrameTime.FromElapsedTime(Step, frame));
        }
    }

    [Theory]
    [InlineData(null, 7f)]
    [InlineData(1.5f, 6f)]
    public void MoveTo_FollowingAnEntity_ArrivesAtTheArrivalRadiusPlusTheRadiusOfItsSolid(float? solidRadius, float expectedX)
    {
        //  Target at (9, 5), arrival radius 2.4. Steps of 1 unit: without a solid the follower arrives when it is 2.4 away, at
        //  x = 7 (2 away; x = 6 is 3 away). With a solid of radius 1.5 the reach is 3.9: x = 6 (3 away; x = 5 is 4 away).
        var (world, pawn) = CreateRig(new Vector3(1f, 5f, 0f));
        var target = CreateTarget(world, new Vector3(9f, 5f, 0f), solidRadius);

        var handle = world.CharacterMotion.MoveTo(
            pawn, target, new CharacterMoveToOptions { ArrivalRadius = 2.4f, ControlMode = CharacterControlMode.Cutscene });
        RunSteps(world, 20);

        Assert.True(handle.HasReachedDestination);
        Assert.Equal(expectedX, pawn.RootComponent!.Position.X, 0.1f);
    }

    [Fact]
    public void MoveTo_ToAPoint_IgnoresAnySolid()
    {
        var (world, pawn) = CreateRig(new Vector3(1f, 5f, 0f));
        CreateTarget(world, new Vector3(9f, 5f, 0f), 1.5f);

        var handle = world.CharacterMotion.MoveTo(
            pawn, new Vector3(9f, 5f, 0f), new CharacterMoveToOptions { ArrivalRadius = 2.4f, ControlMode = CharacterControlMode.Cutscene });
        RunSteps(world, 20);

        Assert.True(handle.HasReachedDestination);
        Assert.Equal(7f, pawn.RootComponent!.Position.X, 0.1f);
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
