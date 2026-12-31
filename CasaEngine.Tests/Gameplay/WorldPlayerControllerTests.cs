using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Gameplay;

/// <summary>Player controllers that game code adds to a world and removes from it.</summary>
public class WorldPlayerControllerTests
{
    [Fact]
    public void AControllerAddedToTheCurrentWorld_GetsItsInputAndAView()
    {
        var (world, manager, router) = NewCurrentWorld();
        var controller = NewController(PlayerIndex.One);

        world.AddPlayerController(controller);

        Assert.Same(controller, Assert.Single(world.PlayerControllers));
        Assert.NotNull(controller.Input);
        Assert.Equal(manager.ViewManager.Views[0].Id, controller.AssignedViewId);
        Assert.Equal(controller.AssignedViewId, router.GetViewForPlayer(PlayerIndex.One));
    }

    [Fact]
    public void AControllerAddedToAnotherWorld_GetsNoView()
    {
        var (current, _, router) = NewCurrentWorld();
        var other = new World();
        SetProperty(other, nameof(World.Game), current.Game);
        var controller = NewController(PlayerIndex.One);

        other.AddPlayerController(controller);

        Assert.NotNull(controller.Input);
        Assert.True(controller.AssignedViewId.IsEmpty);
        Assert.True(router.GetViewForPlayer(PlayerIndex.One).IsEmpty);
    }

    [Fact]
    public void AControllerAddedBeforeTheWorldLoads_GetsItsInputWhenItLoads()
    {
        var world = new World();
        var controller = NewController(PlayerIndex.Two);
        world.AddPlayerController(controller);
        Assert.Null(controller.Input);

        // What World.LoadContent does once the world has its game.
        SetProperty(world, nameof(World.Game), NewCurrentWorld().World.Game);
        world.ConnectPlayerControllerInputs();
        var input = controller.Input;
        Assert.NotNull(input);

        world.ConnectPlayerControllerInputs();
        Assert.Same(input, controller.Input);
    }

    [Fact]
    public void ANullOrDuplicateController_IsRefused()
    {
        var world = new World();
        var controller = NewController(PlayerIndex.One);
        world.AddPlayerController(controller);

        Assert.Throws<ArgumentNullException>(() => world.AddPlayerController(null!));
        Assert.Throws<InvalidOperationException>(() => world.AddPlayerController(controller));
        Assert.Single(world.PlayerControllers);
    }

    [Fact]
    public void ARemovedController_LeavesItsPawnItsInputAndItsView()
    {
        var (world, _, router) = NewCurrentWorld();
        var characterController = new CharacterControllerComponent();
        characterController.SetControlMode(CharacterControlMode.AI);
        var pawn = new Entity();
        pawn.AddComponent(characterController);
        var controller = NewController(PlayerIndex.One);
        world.AddPlayerController(controller);
        controller.Possess(pawn);
        Assert.Equal(CharacterControlMode.Player, characterController.ControlMode);

        Assert.True(world.RemovePlayerController(controller));

        Assert.Empty(world.PlayerControllers);
        Assert.Null(controller.Pawn);
        Assert.Equal(CharacterControlMode.AI, characterController.ControlMode);
        Assert.Null(controller.Input);
        Assert.True(controller.AssignedViewId.IsEmpty);
        Assert.True(router.GetViewForPlayer(PlayerIndex.One).IsEmpty);
        Assert.False(world.RemovePlayerController(controller));
        Assert.False(world.RemovePlayerController(null!));
    }

    [Fact]
    public void ARemovedController_CanBeReplacedForTheSamePlayer()
    {
        var (world, manager, _) = NewCurrentWorld();
        var first = NewController(PlayerIndex.One);
        var second = NewController(PlayerIndex.One);
        world.AddPlayerController(first);

        world.RemovePlayerController(first);
        world.AddPlayerController(second);

        Assert.Equal(manager.ViewManager.Views[0].Id, second.AssignedViewId);
        Assert.NotNull(second.Input);
    }

    [Fact]
    public void ClearPlayerControllers_ReleasesEveryPawn()
    {
        var world = new World();
        var first = NewController(PlayerIndex.One);
        var second = NewController(PlayerIndex.Two);
        first.Possess(new Entity());
        second.Possess(new Entity());
        world.AddPlayerController(first);
        world.AddPlayerController(second);

        world.ClearPlayerControllers();

        Assert.Empty(world.PlayerControllers);
        Assert.Null(first.Pawn);
        Assert.Null(second.Pawn);
    }

    [Fact]
    public void Clear_RemovesThePlayerControllers_AndReleasesTheirPawns()
    {
        var world = new World();
        var controller = NewController(PlayerIndex.One);
        controller.Possess(new Entity());
        world.AddPlayerController(controller);

        world.Clear();

        Assert.Empty(world.PlayerControllers);
        Assert.Null(controller.Pawn);
    }

    [Fact]
    public void AReload_RemovesTheControllersOfTheContentOnly()
    {
        var world = new World();
        var pawn = new Entity { Name = "pawn" };
        world.AddEntity(pawn);
        var ofTheContent = NewController(PlayerIndex.One);
        ofTheContent.Possess(pawn);
        var addedByCode = NewController(PlayerIndex.Two);
        world.AddPlayerController(ofTheContent);
        world.AddPlayerController(addedByCode);

        world.Load(new JObject { ["id"] = Guid.NewGuid(), ["name"] = "other", ["entity_references"] = new JArray() });

        Assert.Same(addedByCode, Assert.Single(world.PlayerControllers));
    }

    private static PlayerController NewController(PlayerIndex playerIndex)
        => new() { Player = new LocalPlayer { ControllerId = playerIndex } };

    /// <summary>A game that never ran, with a manager whose current world is the returned one, one view and an input router.</summary>
    private static (World World, GameManager Manager, InputRouter Router) NewCurrentWorld()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var input = (InputComponent)RuntimeHelpers.GetUninitializedObject(typeof(InputComponent));
        var manager = new GameManager(game);
        var router = new InputRouter(manager.ViewManager);
        input.InputRouter = router;
        game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
        SetProperty(game, nameof(CasaEngineGame.InputComponent), input);
        SetProperty(game, nameof(CasaEngineGame.GameManager), manager);

        var world = new World();
        SetProperty(world, nameof(World.Game), game);
        manager.ViewManager.Add(new RenderView(world, new PerspectiveCameraComponent(), new BackBufferSurface(new Rectangle(0, 0, 320, 200))));
        manager.RestoreWorld(world);
        return (world, manager, router);
    }

    private static void SetProperty(object target, string name, object value)
        => target.GetType().GetField($"<{name}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);
}
