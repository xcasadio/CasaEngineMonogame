using CasaEngine.Core.Time;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Gameplay;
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

    public enum Orders
    {
        MoveTo,
        Navigation,
        Both,
    }

    [Theory]
    [InlineData(Orders.MoveTo, CharacterControlMode.Disabled)]
    [InlineData(Orders.MoveTo, CharacterControlMode.AI)]
    [InlineData(Orders.Navigation, CharacterControlMode.Disabled)]
    [InlineData(Orders.Navigation, CharacterControlMode.AI)]
    [InlineData(Orders.Both, CharacterControlMode.Disabled)]
    [InlineData(Orders.Both, CharacterControlMode.AI)]
    public void AModeTheGameSetsDuringOrders_IsTheOneGivenBack(Orders orders, CharacterControlMode gameMode)
    {
        var (world, entity, controller) = CreateCharacter();
        var driver = new CharacterControllerNavigationDriverComponent();
        entity.AddComponent(driver);
        if (orders != Orders.MoveTo)
        {
            driver.MoveTo(new Vector3(100f, 0f, 0f));
        }

        ICharacterMotionHandle request = orders == Orders.Navigation
            ? null
            : world.CharacterMotion.MoveTo(entity, new Vector3(0f, 0f, 100f), CharacterMoveToOptions.Default);
        Tick(world, 1);

        controller.SetControlMode(gameMode);
        Tick(world, 2);
        driver.Cancel();
        if (request != null)
        {
            world.CharacterMotion.Cancel(request);
        }

        Assert.Equal(gameMode, controller.ControlMode);
    }

    [Fact]
    public void AModeTheGameSetsBetweenTwoOrdersThatOverlap_IsTheOneGivenBack()
    {
        var (world, entity, controller) = CreateCharacter();
        var driver = new CharacterControllerNavigationDriverComponent();
        entity.AddComponent(driver);
        driver.MoveTo(new Vector3(100f, 0f, 0f));
        controller.SetControlMode(CharacterControlMode.AI);
        var request = world.CharacterMotion.MoveTo(entity, new Vector3(0f, 0f, 100f), CharacterMoveToOptions.Default);

        driver.Cancel();
        world.CharacterMotion.Cancel(request);

        Assert.Equal(CharacterControlMode.AI, controller.ControlMode);
    }

    [Fact]
    public void PossessThenUnPossess_DuringAMoveTo_FollowThePossession()
    {
        var (world, entity, controller) = CreateCharacter();
        var ai = new AIController();
        var request = world.CharacterMotion.MoveTo(entity, new Vector3(100f, 0f, 0f), CharacterMoveToOptions.Default);

        ai.Possess(entity);
        world.CharacterMotion.Cancel(request);
        Assert.Equal(CharacterControlMode.AI, controller.ControlMode);

        ai.UnPossess();
        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
    }

    [Fact]
    public void PossessAndUnPossess_BothDuringAMoveTo_GiveBackTheModeOfBefore()
    {
        var (world, entity, controller) = CreateCharacter();
        var ai = new AIController();
        var request = world.CharacterMotion.MoveTo(entity, new Vector3(100f, 0f, 0f), CharacterMoveToOptions.Default);

        ai.Possess(entity);
        ai.UnPossess();
        world.CharacterMotion.Cancel(request);

        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
    }

    [Fact]
    public void UnPossess_DuringAMoveTo_GivesBackTheModeOfBeforeThePossession()
    {
        var (world, entity, controller) = CreateCharacter();
        controller.SetControlMode(CharacterControlMode.AI);
        var player = new PlayerController();
        player.Possess(entity);
        var request = world.CharacterMotion.MoveTo(entity, new Vector3(100f, 0f, 0f), CharacterMoveToOptions.Default);

        player.UnPossess();
        world.CharacterMotion.Cancel(request);

        Assert.Equal(CharacterControlMode.AI, controller.ControlMode);
    }

    [Fact]
    public void AModeTheGameSetsDuringACutsceneMoveTo_StaysAfterTheCutscene()
    {
        var (world, entity, controller) = CreateCharacter();
        entity.Name = "Hero";
        world.CutsceneDirector.Play(new CutsceneAsset
        {
            Name = "Walk",
            RootAction = new MoveToCutsceneActionData { EntityName = "Hero", Destination = new Vector3(100f, 0f, 0f) },
        });
        Tick(world, 1);

        controller.SetControlMode(CharacterControlMode.AI);
        world.CutsceneDirector.Stop();
        Tick(world, 2);

        Assert.Equal(CharacterControlMode.AI, controller.ControlMode);
    }

    [Fact]
    public void ARagdollDuringAMoveTo_DoesNotChangeTheModeGivenBack()
    {
        var (world, entity, controller) = CreateCharacter();
        var ragdoll = new CharacterControllerRagdollBridgeComponent();
        entity.AddComponent(ragdoll);
        var request = world.CharacterMotion.MoveTo(entity, new Vector3(100f, 0f, 0f), CharacterMoveToOptions.Default);

        ragdoll.EnterRagdoll();
        ragdoll.ExitRagdoll();
        world.CharacterMotion.Cancel(request);

        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
    }

    [Theory]
    [InlineData(0, 1, 2)]
    [InlineData(0, 2, 1)]
    [InlineData(1, 0, 2)]
    [InlineData(1, 2, 0)]
    [InlineData(2, 0, 1)]
    [InlineData(2, 1, 0)]
    public void ThreeOrders_GiveBackTheModeOfThePlayer_InAnyOrderOfTheEnds(int first, int second, int third)
    {
        var (world, entity, controller) = CreateCharacter();
        var navigation = new CharacterControllerNavigationDriverComponent();
        var legacy = new CharacterControllerMoveToDriverComponent();
        entity.AddComponent(navigation);
        entity.AddComponent(legacy);
        navigation.MoveTo(new Vector3(100f, 0f, 0f));
        legacy.MoveTo(new Vector3(0f, 0f, 100f));
        var request = world.CharacterMotion.MoveTo(entity, new Vector3(50f, 0f, 50f), CharacterMoveToOptions.Default);
        Action[] ends = [navigation.Cancel, legacy.Cancel, () => world.CharacterMotion.Cancel(request)];

        ends[first]();
        ends[second]();
        ends[third]();

        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
    }

    [Theory]
    [InlineData(true, CharacterControlMode.Player)]
    [InlineData(false, CharacterControlMode.AI)]
    public void ADriverThatDoesNotRestore_LeavesTheModeWhenItEndsLast(bool requestEndsLast, CharacterControlMode expected)
    {
        var (world, entity, controller) = CreateCharacter();
        var driver = new CharacterControllerNavigationDriverComponent { RestoreControlModeOnComplete = false };
        entity.AddComponent(driver);
        driver.MoveTo(new Vector3(100f, 0f, 0f));
        var request = world.CharacterMotion.MoveTo(entity, new Vector3(0f, 0f, 100f), CharacterMoveToOptions.Default);
        Tick(world, 1);

        if (requestEndsLast)
        {
            driver.Cancel();
            world.CharacterMotion.Cancel(request);
        }
        else
        {
            world.CharacterMotion.Cancel(request);
            Tick(world, 2);
            driver.Cancel();
        }

        Assert.Equal(expected, controller.ControlMode);
    }

    [Fact]
    public void ADriverThatDoesNotRestore_StillGivesBackAModeTheGameSet()
    {
        var (world, entity, controller) = CreateCharacter();
        var driver = new CharacterControllerNavigationDriverComponent { RestoreControlModeOnComplete = false };
        entity.AddComponent(driver);
        driver.MoveTo(new Vector3(100f, 0f, 0f));

        controller.SetControlMode(CharacterControlMode.Script);
        Tick(world, 1);
        driver.Cancel();

        Assert.Equal(CharacterControlMode.Script, controller.ControlMode);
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
