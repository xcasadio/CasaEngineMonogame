using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

public sealed class CharacterControllerRagdollBridgeTests
{
    [Fact]
    public void EnterRagdoll_DisablesControllerAndTransfersVelocityToBodies()
    {
        Entity entity = CreateEntity(out CharacterControllerComponent controller, out CollisionComponent body, out CharacterControllerRagdollBridgeComponent bridge);
        controller.SetControlMode(CharacterControlMode.AI);
        controller.RestoreStateSnapshot(controller.CaptureStateSnapshot() with { Velocity = new Vector3(3f, 0f, 4f) });
        bridge.RegisterRagdollBody(body);

        bridge.EnterRagdoll();

        Assert.True(bridge.IsRagdollActive);
        Assert.Equal(CharacterControlMode.Disabled, controller.ControlMode);
        Assert.Equal(CharacterMovementState.Disabled, controller.MovementState);
        Assert.True(body.SimulatePhysics);
        Assert.Equal(new Vector3(3f, 0f, 4f), body.Velocity);
        Assert.Same(entity, bridge.Owner);
    }

    [Fact]
    public void ExitRagdoll_RestoresControlAndCopiesReferenceBodyTransform()
    {
        Entity entity = CreateEntity(out CharacterControllerComponent controller, out CollisionComponent body, out CharacterControllerRagdollBridgeComponent bridge);
        entity.RootComponent!.Position = new Vector3(1f, 0f, 2f);
        controller.SetControlMode(CharacterControlMode.AI);
        controller.RestoreStateSnapshot(controller.CaptureStateSnapshot() with { Velocity = new Vector3(2f, 0f, 0f) });
        bridge.RegisterRagdollBody(body);
        bridge.EnterRagdoll();
        body.Position = new Vector3(5f, 0f, 6f);
        body.Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, 0.25f);

        bridge.ExitRagdoll();

        Assert.False(bridge.IsRagdollActive);
        Assert.Equal(CharacterControlMode.AI, controller.ControlMode);
        Assert.Equal(new Vector3(5f, 0f, 6f), entity.RootComponent.Position);
        Assert.Equal(body.Orientation, entity.RootComponent.Orientation);
        Assert.Equal(new Vector3(2f, 0f, 0f), controller.Velocity);
    }

    [Fact]
    public void ExitRagdoll_CanRestoreVelocityFromReferenceBody()
    {
        Entity entity = CreateEntity(out CharacterControllerComponent controller, out CollisionComponent body, out CharacterControllerRagdollBridgeComponent bridge);
        bridge.RestoreVelocityFromReferenceBodyOnExit = true;
        bridge.RegisterRagdollBody(body);
        bridge.EnterRagdoll();
        body.Velocity = new Vector3(0f, 1f, 0f);

        bridge.ExitRagdoll();

        Assert.Equal(new Vector3(0f, 1f, 0f), controller.Velocity);
        Assert.Same(entity, bridge.Owner);
    }

    [Fact]
    public void RegisterRagdollBody_IgnoresDuplicates()
    {
        CreateEntity(out _, out CollisionComponent body, out CharacterControllerRagdollBridgeComponent bridge);

        bridge.RegisterRagdollBody(body);
        bridge.RegisterRagdollBody(body);

        Assert.Single(bridge.RagdollBodies);
    }

    [Fact]
    public void Detach_InRagdoll_GivesTheControllerItsControlModeBack()
    {
        Entity entity = CreateEntity(out CharacterControllerComponent controller, out CollisionComponent body, out CharacterControllerRagdollBridgeComponent bridge);
        controller.SetControlMode(CharacterControlMode.AI);
        bridge.RegisterRagdollBody(body);
        bridge.EnterRagdoll();
        Assert.Equal(CharacterControlMode.Disabled, controller.ControlMode);

        bridge.Detach();

        Assert.False(bridge.IsRagdollActive);
        Assert.Equal(CharacterControlMode.AI, controller.ControlMode);
        Assert.Null(bridge.Owner);
        Assert.Same(entity, controller.Owner);
    }

    [Fact]
    public void Detach_AfterTheControllerWasDetached_StillGivesTheControlModeBack()
    {
        // The entity detaches its components in order: the controller (added first) before the bridge.
        CreateEntity(out CharacterControllerComponent controller, out CollisionComponent body, out CharacterControllerRagdollBridgeComponent bridge);
        controller.SetControlMode(CharacterControlMode.AI);
        bridge.RegisterRagdollBody(body);
        bridge.EnterRagdoll();

        controller.Detach();
        bridge.Detach();

        Assert.False(bridge.IsRagdollActive);
        Assert.Equal(CharacterControlMode.AI, controller.ControlMode);
        Assert.Null(bridge.Owner);
    }

    [Fact]
    public void Detach_InRagdollWithoutAController_DoesNotThrowAndLeavesTheRagdollState()
    {
        Entity entity = CreateEntity(out CharacterControllerComponent controller, out _, out CharacterControllerRagdollBridgeComponent bridge);
        bridge.EnterRagdoll();
        entity.RemoveComponent(controller);

        Exception exception = Record.Exception(bridge.Detach);

        Assert.Null(exception);
        Assert.False(bridge.IsRagdollActive);
        Assert.Null(bridge.Owner);
    }

    [Fact]
    public void Detach_OutsideTheRagdoll_LeavesTheControllerAlone()
    {
        CreateEntity(out CharacterControllerComponent controller, out _, out CharacterControllerRagdollBridgeComponent bridge);
        controller.SetControlMode(CharacterControlMode.AI);

        bridge.Detach();

        Assert.Equal(CharacterControlMode.AI, controller.ControlMode);
        Assert.Null(bridge.Owner);
    }

    [Fact]
    public void ExitRagdoll_OnADetachedBridge_DoesNotThrow()
    {
        CreateEntity(out _, out _, out CharacterControllerRagdollBridgeComponent bridge);
        bridge.EnterRagdoll();
        bridge.Detach();

        Exception exception = Record.Exception(bridge.ExitRagdoll);

        Assert.Null(exception);
        Assert.False(bridge.IsRagdollActive);
    }

    [Fact]
    public void ReEntryAfterDetach_CanEnterAndExitTheRagdollAgain()
    {
        Entity entity = CreateEntity(out CharacterControllerComponent controller, out CollisionComponent body, out CharacterControllerRagdollBridgeComponent bridge);
        controller.SetControlMode(CharacterControlMode.AI);
        bridge.RegisterRagdollBody(body);
        bridge.EnterRagdoll();
        bridge.Detach();

        bridge.Attach(entity);
        bridge.EnterRagdoll();

        Assert.True(bridge.IsRagdollActive);
        Assert.Equal(CharacterControlMode.Disabled, controller.ControlMode);

        bridge.ExitRagdoll();

        Assert.False(bridge.IsRagdollActive);
        Assert.Equal(CharacterControlMode.AI, controller.ControlMode);
    }

    private static Entity CreateEntity(
        out CharacterControllerComponent controller,
        out CollisionComponent body,
        out CharacterControllerRagdollBridgeComponent bridge)
    {
        var entity = new Entity
        {
            RootComponent = new TestSceneComponent(),
        };

        controller = new CharacterControllerComponent();
        body = new CollisionComponent();
        body.Fixtures.Add(new ColliderFixture(new Box()));
        body.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        bridge = new CharacterControllerRagdollBridgeComponent();

        entity.AddComponent(controller);
        entity.AddComponent(body);
        entity.AddComponent(bridge);
        return entity;
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone()
        {
            return new TestSceneComponent();
        }
    }
}