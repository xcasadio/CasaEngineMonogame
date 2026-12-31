using System.Reflection;
using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

public sealed class CharacterControllerRootMotionBridgeTests
{
    [Fact]
    public void Update_ConsumesRootMotionAndMovesThroughController()
    {
        Entity entity = CreateEntity(out CharacterControllerComponent controller, out FakeRootMotionSourceComponent source, out CharacterControllerRootMotionBridgeComponent bridge);
        source.NextDelta = new RootMotionDelta(new Vector3(1.5f, 0f, 0f), Quaternion.Identity);

        bridge.Update(0.1f);

        Assert.Equal(1, source.ConsumeCount);
        Assert.Equal(RootMotionMode.Apply, source.RootMotionMode);
        Assert.Equal(new Vector3(1.5f, 0f, 0f), bridge.LastConsumedRootMotionDelta.Translation);
        Assert.Equal(new Vector3(1.5f, 0f, 0f), bridge.LastAppliedDisplacement);
        Assert.Equal(new Vector3(1.5f, 0f, 0f), controller.LastActualDisplacement);
        Assert.Equal(1.5f, entity.RootComponent!.Position.X, precision: 5);
    }

    [Fact]
    public void ApplyRootMotionDelta_CanApplyRotationWhenEnabled()
    {
        Entity entity = CreateEntity(out _, out _, out CharacterControllerRootMotionBridgeComponent bridge);
        bridge.ApplyRotation = true;
        Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);

        bridge.ApplyRootMotionDelta(new RootMotionDelta(Vector3.Zero, rotation));

        Assert.Equal(rotation.X, entity.RootComponent!.Orientation.X, precision: 5);
        Assert.Equal(rotation.Y, entity.RootComponent.Orientation.Y, precision: 5);
        Assert.Equal(rotation.Z, entity.RootComponent.Orientation.Z, precision: 5);
        Assert.Equal(rotation.W, entity.RootComponent.Orientation.W, precision: 5);
    }

    [Fact]
    public void WorldSystem_ConsumesRootMotionRegardlessOfComponentInsertionOrder()
    {
        var world = new World();
        var entity = new Entity
        {
            RootComponent = new TestSceneComponent(),
        };
        var bridge = new CharacterControllerRootMotionBridgeComponent();
        var source = new FakeRootMotionSourceComponent();
        var controller = new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings
            {
                Gravity = 0f,
            }
        };
        entity.AddComponent(bridge);
        entity.AddComponent(source);
        entity.AddComponent(controller);
        AddEntityToWorld(world, entity);
        source.NextDelta = new RootMotionDelta(new Vector3(1.5f, 0f, 0f), Quaternion.Identity);

        world.Update(FrameTime.FromElapsedTime(0.1f, 1));

        Assert.Equal(1, source.ConsumeCount);
        Assert.Equal(new Vector3(1.5f, 0f, 0f), bridge.LastAppliedDisplacement);
        Assert.Equal(1.5f, entity.RootComponent!.Position.X, precision: 5);
    }

    [Fact]
    public void WalkMesh_AClipThatPushesTowardsAWall_StaysOnTheMesh_WithTheTriangleUnderTheCharacter()
    {
        var field = new TriangleMeshCollisionField(TriangleMeshTestData.RectangleZUp(0f, 0f, 6.5f, 10f));
        Entity entity = CreateWalkMeshEntity(field, new Vector3(5f, 5f, 0f), out var controller, out var bridge);

        bridge.ApplyRootMotionDelta(new RootMotionDelta(new Vector3(5f, 0f, 0f), Quaternion.Identity));

        Vector3 position = entity.RootComponent!.Position;
        Assert.InRange(position.X, 5f, 6.5f);
        Assert.InRange(position.Y, 0f, 10f);
        Assert.True(field.TrySampleGround(position + Vector3.UnitZ * 0.001f, float.MaxValue, out var sample));
        Assert.Equal(sample.TriangleId, controller.CurrentTriangleId);
        Assert.Equal(position - new Vector3(5f, 5f, 0f), bridge.LastAppliedDisplacement);
    }

    [Fact]
    public void WalkMesh_AClipAtAnAngleToAWall_SlidesAlongIt()
    {
        var field = new TriangleMeshCollisionField(TriangleMeshTestData.RectangleZUp(0f, 0f, 6.5f, 10f));
        Entity entity = CreateWalkMeshEntity(field, new Vector3(5f, 3f, 0f), out _, out var bridge);

        bridge.ApplyRootMotionDelta(new RootMotionDelta(new Vector3(5f, 2f, 0f), Quaternion.Identity));

        //  The first step of the clip already reaches the wall: a character that stopped dead there would keep Y = 3.
        Assert.InRange(entity.RootComponent!.Position.X, 5f, 6.5f);
        Assert.True(entity.RootComponent.Position.Y > 3.5f, $"Y = {entity.RootComponent.Position.Y}");
    }

    [Fact]
    public void WalkMesh_Move_DoesNotAllocate()
    {
        var field = new TriangleMeshCollisionField(TriangleMeshTestData.RectangleZUp(0f, 0f, 6.5f, 10f));
        CreateWalkMeshEntity(field, new Vector3(3f, 5f, 0f), out var controller, out _);
        for (int step = 0; step < 20; step++)
        {
            controller.Move(new Vector3(step % 2 == 0 ? 5f : -5f, 1f, 0f));
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int step = 0; step < 100; step++)
        {
            controller.Move(new Vector3(step % 2 == 0 ? 5f : -5f, step % 4 < 2 ? 1f : -1f, 0f));
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void WalkMesh_ALockedTriangle_IsNotEntered()
    {
        var field = new TriangleMeshCollisionField(TriangleMeshTestData.RectangleZUp(0f, 0f, 10f, 10f));
        field.Locator.SetEntryLocked(1, true);
        Entity entity = CreateWalkMeshEntity(field, new Vector3(8f, 2f, 0f), out var controller, out var bridge);

        bridge.ApplyRootMotionDelta(new RootMotionDelta(new Vector3(0f, 8f, 0f), Quaternion.Identity));

        Assert.Equal(0, controller.CurrentTriangleId);
        Assert.True(entity.RootComponent!.Position.Y < entity.RootComponent.Position.X);
    }

    [Fact]
    public void WalkMesh_ALargeMove_IsTheSameAsSeveralMovesOfOneRadius()
    {
        var mesh = TriangleMeshTestData.RectangleZUp(0f, 0f, 6.5f, 10f);
        Entity once = CreateWalkMeshEntity(new TriangleMeshCollisionField(mesh), new Vector3(3f, 5f, 0f), out var onceController, out _);
        Entity several = CreateWalkMeshEntity(new TriangleMeshCollisionField(mesh), new Vector3(3f, 5f, 0f), out var severalController, out _);

        onceController.Move(new Vector3(5f, 0f, 0f));
        for (int step = 0; step < 5; step++)
        {
            severalController.Move(new Vector3(1f, 0f, 0f));
        }

        Assert.Equal(several.RootComponent!.Position, once.RootComponent!.Position);
        Assert.Equal(severalController.CurrentTriangleId, onceController.CurrentTriangleId);
    }

    [Fact]
    public void WalkMesh_ALargeMove_DoesNotJumpOverAnObstacle()
    {
        var field = new TriangleMeshCollisionField(TriangleMeshTestData.RectangleZUp(0f, 0f, 20f, 10f));
        Entity entity = CreateWalkMeshEntity(field, new Vector3(2f, 5f, 0f), out var controller, out _);
        controller.Settings.ObstacleContactStops = true;
        entity.World.MovementObstacleProbe = new WallProbe(8f, 9f);

        controller.Move(new Vector3(14f, 0f, 0f));

        Assert.InRange(entity.RootComponent!.Position.X, 2f, 8f);
    }

    [Fact]
    public void WalkMesh_TheVerticalPartOfTheClip_IsIgnored_AndTheHeadingIsKept()
    {
        var field = new TriangleMeshCollisionField(TriangleMeshTestData.RectangleZUp(0f, 0f, 10f, 10f));
        Entity entity = CreateWalkMeshEntity(field, new Vector3(5f, 5f, 0f), out var controller, out _);

        controller.Move(new Vector3(0f, 1f, 3f));

        Assert.Equal(new Vector3(5f, 6f, 0f), entity.RootComponent!.Position);
        Assert.Equal(0f, controller.CurrentHeading);
        Assert.Equal(Quaternion.Identity, entity.RootComponent.Orientation);
    }

    private static Entity CreateWalkMeshEntity(
        TriangleMeshCollisionField field,
        Vector3 position,
        out CharacterControllerComponent controller,
        out CharacterControllerRootMotionBridgeComponent bridge)
    {
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        typeof(Entity).GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(entity, new World { CollisionField = field });

        controller = new CharacterControllerComponent();
        controller.Settings.Radius = 1f;
        controller.Settings.Height = 2f;
        controller.Settings.FieldMoveMode = CharacterFieldMoveMode.HeadingDeflect;
        bridge = new CharacterControllerRootMotionBridgeComponent();
        entity.AddComponent(controller);
        entity.AddComponent(bridge);
        entity.RootComponent!.Position = position;
        return entity;
    }

    //  An obstacle that is a slab between two values of X: a move longer than the slab is wide must not jump it.
    private sealed class WallProbe(float minX, float maxX) : IMovementObstacleProbe
    {
        public bool TryFindObstacle(Entity mover, in Vector3 position, out Entity obstacle)
        {
            obstacle = null;
            return position.X >= minX && position.X <= maxX;
        }
    }

    private static Entity CreateEntity(
        out CharacterControllerComponent controller,
        out FakeRootMotionSourceComponent source,
        out CharacterControllerRootMotionBridgeComponent bridge)
    {
        var entity = new Entity
        {
            RootComponent = new TestSceneComponent(),
        };

        controller = new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings
            {
                Gravity = 0f,
            }
        };
        source = new FakeRootMotionSourceComponent();
        bridge = new CharacterControllerRootMotionBridgeComponent();
        entity.AddComponent(controller);
        entity.AddComponent(source);
        entity.AddComponent(bridge);
        return entity;
    }

    private sealed class FakeRootMotionSourceComponent : EntityComponent, IRootMotionDeltaSource
    {
        public RootMotionMode RootMotionMode { get; set; } = RootMotionMode.Observe;

        public RootMotionDelta NextDelta { get; set; } = RootMotionDelta.Identity;

        public int ConsumeCount { get; private set; }

        public RootMotionDelta ConsumeRootMotionDelta()
        {
            ConsumeCount++;
            RootMotionDelta delta = NextDelta;
            NextDelta = RootMotionDelta.Identity;
            return delta;
        }

        public override EntityComponent Clone()
        {
            return new FakeRootMotionSourceComponent
            {
                RootMotionMode = RootMotionMode,
                NextDelta = NextDelta,
            };
        }
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone()
        {
            return new TestSceneComponent();
        }
    }

    private static void AddEntityToWorld(World world, Entity entity)
    {
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
    }
}