using System.Reflection;
using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

public class CharacterControllerAnimationBridgeTests
{
    [Fact]
    public void From_MapsHorizontalVelocityToLocomotionData()
    {
        var snapshot = CreateSnapshot(
            CharacterMovementState.Grounded,
            new Vector3(3f, 0f, 4f),
            Vector2.Zero,
            isGrounded: true);

        var data = CharacterControllerLocomotionAnimationData.From(snapshot, maxHorizontalSpeed: 5f, Vector3.UnitX, Vector3.UnitZ);

        Assert.Equal(5f, data.HorizontalSpeed, precision: 5);
        Assert.Equal(1f, data.NormalizedSpeed, precision: 5);
        Assert.Equal(new Vector3(0.6f, 0f, 0.8f), data.MoveDirection);
        Assert.True(data.IsMoving);
        Assert.True(data.IsStopping);
        Assert.True(data.IsGrounded);
    }

    [Fact]
    public void From_UsesMoveIntentWhenVelocityIsZero()
    {
        var snapshot = CreateSnapshot(
            CharacterMovementState.Grounded,
            Vector3.Zero,
            new Vector2(0f, 1f),
            isGrounded: true);

        var data = CharacterControllerLocomotionAnimationData.From(snapshot, maxHorizontalSpeed: 5f, Vector3.UnitX, Vector3.UnitZ);

        Assert.Equal(0f, data.HorizontalSpeed, precision: 5);
        Assert.Equal(0f, data.NormalizedSpeed, precision: 5);
        Assert.Equal(new Vector3(0f, 0f, -1f), data.MoveDirection);
        Assert.True(data.IsMoving);
        Assert.False(data.IsStopping);
    }

    [Fact]
    public void From_MapsJumpAndGroundVelocity()
    {
        var snapshot = CreateSnapshot(
            CharacterMovementState.Jumping,
            new Vector3(0f, 3f, 0f),
            Vector2.Zero,
            isGrounded: false,
            groundVelocity: new Vector3(2f, 0f, 0f));

        var data = CharacterControllerLocomotionAnimationData.From(snapshot, maxHorizontalSpeed: 5f, Vector3.UnitX, Vector3.UnitZ);

        Assert.True(data.IsJumping);
        Assert.False(data.IsFalling);
        Assert.False(data.IsGrounded);
        Assert.Equal(new Vector3(2f, 0f, 0f), data.GroundVelocity);
    }

    [Fact]
    public void BridgeComponent_UpdatePublishesControllerLocomotionData()
    {
        var entity = new Entity();
        var controller = new CharacterControllerComponent();
        var bridge = new CharacterControllerAnimationBridgeComponent();
        entity.AddComponent(controller);
        entity.AddComponent(bridge);
        controller.SetMoveIntent(new Vector2(1f, 0f));

        bridge.Update(0.1f);

        Assert.Same(controller, bridge.Controller);
        Assert.True(bridge.LocomotionData.IsMoving);
        Assert.Equal(Vector3.Right, bridge.LocomotionData.MoveDirection);
    }

    [Fact]
    public void WorldSystem_PublishesAnimationDataAfterControllerRegardlessOfComponentInsertionOrder()
    {
        var world = new World();
        var entity = new Entity
        {
            RootComponent = new TestSceneComponent(),
        };
        var bridge = new CharacterControllerAnimationBridgeComponent();
        var controller = new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings
            {
                MaxHorizontalSpeed = 10f,
                Acceleration = 100f,
                Deceleration = 100f,
                Gravity = 0f,
            }
        };
        entity.AddComponent(bridge);
        entity.AddComponent(controller);
        controller.SetMoveIntent(new Vector2(1f, 0f));
        AddEntityToWorld(world, entity);

        world.Update(FrameTime.FromElapsedTime(0.1f, 1));

        Assert.Same(controller, bridge.Controller);
        Assert.True(bridge.LocomotionData.IsMoving);
        Assert.Equal(Vector3.Right, bridge.LocomotionData.MoveDirection);
    }

    [Fact]
    public void From_InAWorldWhoseUpAxisIsZ_MeasuresTheSpeedOnXAndY_AndNotTheHeight()
    {
        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new Identity3dZUpSimulationSpacePolicy());
        var world = new World();
        typeof(World).GetProperty("PhysicsWorld", BindingFlags.Instance | BindingFlags.Public)!.SetValue(world, physicsWorld);
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        typeof(Entity).GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!.SetValue(entity, world);
        var controller = new CharacterControllerComponent();
        controller.Settings.MaxHorizontalSpeed = 10f;
        controller.Settings.Acceleration = 1000f;
        controller.Settings.Gravity = 0f;
        entity.AddComponent(controller);

        controller.SetMoveIntent(new Vector2(0f, -1f));
        controller.Update(0.1f);
        controller.SetVerticalVelocity(5f);

        var data = CharacterControllerLocomotionAnimationData.From(controller);

        Assert.Equal(10f, data.HorizontalSpeed, precision: 4);
        Assert.Equal(1f, data.NormalizedSpeed, precision: 4);
        Assert.Equal(Vector3.UnitY, data.MoveDirection);

        controller.Stop();
        controller.SetMoveIntent(new Vector2(0f, -1f));

        Assert.Equal(Vector3.UnitY, CharacterControllerLocomotionAnimationData.From(controller).MoveDirection);
    }

    private static CharacterControllerDebugSnapshot CreateSnapshot(
        CharacterMovementState movementState,
        Vector3 velocity,
        Vector2 moveIntent,
        bool isGrounded,
        Vector3? groundVelocity = null)
    {
        return new CharacterControllerDebugSnapshot(
            CharacterControlMode.Player,
            movementState,
            velocity,
            moveIntent,
            isGrounded,
            Vector3.Up,
            null,
            groundVelocity ?? Vector3.Zero,
            0f,
            default(HitResult),
            Vector3.Zero,
            Vector3.Zero);
    }

    private static void AddEntityToWorld(World world, Entity entity)
    {
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone()
        {
            return new TestSceneComponent();
        }
    }
}