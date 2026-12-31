using CasaEngine.Core.Time;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.CharacterMotion;

/// <summary>Orders that overlap on one character give back the control mode it had before the first of them.</summary>
public sealed class ControlModeRestoreTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoMoveToRequests_GiveBackTheModeOfThePlayer_WhateverEndsLast(bool cancelTheFirstFirst)
    {
        var (world, entity, controller) = CreateCharacter();
        var first = world.CharacterMotion.MoveTo(entity, new Vector3(100f, 0f, 0f), CharacterMoveToOptions.Default);
        var second = world.CharacterMotion.MoveTo(entity, new Vector3(0f, 0f, 100f), CharacterMoveToOptions.Default);

        world.CharacterMotion.Cancel(cancelTheFirstFirst ? first : second);
        Tick(world, 1);
        world.CharacterMotion.Cancel(cancelTheFirstFirst ? second : first);

        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
    }

    [Fact]
    public void AMoveToRequestAfterAFinishedOne_GivesBackTheModeTheGameSetInBetween()
    {
        var (world, entity, controller) = CreateCharacter();
        world.CharacterMotion.Cancel(world.CharacterMotion.MoveTo(entity, new Vector3(100f, 0f, 0f), CharacterMoveToOptions.Default));
        controller.SetControlMode(CharacterControlMode.Script);

        world.CharacterMotion.Cancel(world.CharacterMotion.MoveTo(entity, new Vector3(100f, 0f, 0f), CharacterMoveToOptions.Default));

        Assert.Equal(CharacterControlMode.Script, controller.ControlMode);
    }

    [Fact]
    public void MoveToDriver_OrderedTwice_GivesBackTheModeOfThePlayer()
    {
        var (_, entity, controller) = CreateCharacter();
        var driver = new CharacterControllerMoveToDriverComponent();
        entity.AddComponent(driver);

        driver.MoveTo(new Vector3(100f, 0f, 0f));
        driver.MoveTo(new Vector3(0f, 0f, 100f));
        driver.Cancel();

        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ANavigationAndAMoveTo_GiveBackTheModeOfThePlayer_WhateverEndsLast(bool navigationEndsFirst)
    {
        var (world, entity, controller) = CreateCharacter();
        var driver = new CharacterControllerNavigationDriverComponent();
        entity.AddComponent(driver);
        driver.MoveTo(new Vector3(100f, 0f, 0f));
        var request = world.CharacterMotion.MoveTo(entity, new Vector3(0f, 0f, 100f), CharacterMoveToOptions.Default);

        if (navigationEndsFirst)
        {
            driver.Cancel();
            world.CharacterMotion.Cancel(request);
        }
        else
        {
            world.CharacterMotion.Cancel(request);
            driver.Cancel();
        }

        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
    }

    [Fact]
    public void ARemovedMoveToDriver_StopsItsOrder_AndGivesBackTheModeOfThePlayer()
    {
        var (_, entity, controller) = CreateCharacter();
        var driver = new CharacterControllerMoveToDriverComponent();
        entity.AddComponent(driver);
        driver.MoveTo(new Vector3(100f, 0f, 0f));

        entity.RemoveComponent(driver);

        Assert.False(driver.IsMoving);
        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
    }

    private static (World World, Entity Entity, CharacterControllerComponent Controller) CreateCharacter()
    {
        var world = new World();
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        var controller = new CharacterControllerComponent { Settings = new CharacterControllerSettings { Gravity = 0f } };
        entity.AddComponent(controller);
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        return (world, entity, controller);
    }

    private static void Tick(World world, int frame) => world.Update(FrameTime.FromElapsedTime(0.1f, frame));

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
