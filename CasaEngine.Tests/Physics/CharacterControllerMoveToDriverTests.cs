using System.Reflection;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

public sealed class CharacterControllerMoveToDriverTests
{
    [Fact]
    public void MoveTo_TakesCutsceneAuthorityAndRestoresPreviousModeOnArrival()
    {
        Entity entity = CreateControlledEntity(out CharacterControllerComponent controller, out CharacterControllerMoveToDriverComponent driver);
        controller.SetControlMode(CharacterControlMode.Script);

        driver.MoveTo(new Vector3(1f, 0f, 0f), stoppingDistance: 0.05f);

        Assert.True(driver.IsMoving);
        Assert.Equal(CharacterControlMode.Cutscene, controller.ControlMode);

        AdvanceMoveTo(controller, driver, 8);

        Assert.False(driver.IsMoving);
        Assert.True(driver.HasReachedDestination);
        Assert.False(driver.HasTimedOut);
        Assert.Equal(CharacterControlMode.Script, controller.ControlMode);
        Assert.Equal(Vector2.Zero, controller.MoveIntent);
        Assert.InRange(entity.RootComponent!.Position.X, 0.95f, 1.05f);
    }

    [Fact]
    public void MoveTo_RestoresPreviousModeWhenItTimesOut()
    {
        CreateControlledEntity(out CharacterControllerComponent controller, out CharacterControllerMoveToDriverComponent driver);

        driver.MoveTo(new Vector3(10f, 0f, 0f), stoppingDistance: 0.05f, timeoutSeconds: 0.05f);
        driver.Update(0.1f);

        Assert.False(driver.IsMoving);
        Assert.False(driver.HasReachedDestination);
        Assert.True(driver.HasTimedOut);
        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
        Assert.Equal(Vector2.Zero, controller.MoveIntent);
    }

    [Fact]
    public void MoveTo_InAWorldWhoseUpAxisIsZ_DrivesAlongXAndY_AndIgnoresTheHeight()
    {
        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new Identity3dZUpSimulationSpacePolicy());
        Entity entity = CreateControlledEntity(out CharacterControllerComponent controller, out CharacterControllerMoveToDriverComponent driver);
        SetZUpWorld(entity, physicsWorld);
        entity.RootComponent!.Position = new Vector3(0f, 0f, 2f);

        driver.MoveTo(new Vector3(3f, 4f, 9f), stoppingDistance: 0.05f);
        Assert.True(driver.TryBuildMotionCommand(0.1f, out var command));
        command.Apply();

        Assert.Equal(0.6f, controller.MoveIntent.X, 5);
        Assert.Equal(-0.8f, controller.MoveIntent.Y, 5);
    }

    [Fact]
    public void Dash_WithoutADirection_InAWorldWhoseUpAxisIsZ_FollowsTheVelocityAlongY()
    {
        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new Identity3dZUpSimulationSpacePolicy());
        Entity entity = CreateControlledEntity(out CharacterControllerComponent controller, out _);
        SetZUpWorld(entity, physicsWorld);
        controller.Settings.DashSpeed = 20f;
        controller.Settings.DashDurationSeconds = 1f;
        controller.SetMoveIntent(new Vector2(0f, -1f));
        controller.Update(0.1f);
        controller.SetMoveIntent(Vector2.Zero);

        Assert.True(controller.RequestDash(Vector2.Zero));
        Vector3 before = entity.RootComponent!.Position;
        controller.Update(0.1f);

        //  Intent (0, -1) walks toward +Y when Z is up: the dash goes on that way, 20 units a second for 0.1 second.
        Assert.Equal(before.X, entity.RootComponent.Position.X, precision: 4);
        Assert.Equal(before.Y + 2f, entity.RootComponent.Position.Y, precision: 4);
    }

    private static void SetZUpWorld(Entity entity, PhysicsWorld physicsWorld)
    {
        var world = new CasaEngine.Framework.Scene.World.World();
        typeof(CasaEngine.Framework.Scene.World.World)
            .GetProperty("PhysicsWorld", BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(world, physicsWorld);
        typeof(Entity).GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!.SetValue(entity, world);
    }

    private static Entity CreateControlledEntity(out CharacterControllerComponent controller, out CharacterControllerMoveToDriverComponent driver)
    {
        var entity = new Entity
        {
            RootComponent = new TestSceneComponent(),
        };

        controller = new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings
            {
                MaxHorizontalSpeed = 10f,
                Acceleration = 100f,
                Deceleration = 100f,
                Gravity = 0f,
            }
        };
        driver = new CharacterControllerMoveToDriverComponent();
        entity.AddComponent(controller);
        entity.AddComponent(driver);
        return entity;
    }

    private static void AdvanceMoveTo(CharacterControllerComponent controller, CharacterControllerMoveToDriverComponent driver, int frameCount)
    {
        for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
        {
            driver.Update(0.1f);
            controller.Update(0.1f);
            if (!driver.IsMoving)
            {
                return;
            }
        }
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone()
        {
            return new TestSceneComponent();
        }
    }
}