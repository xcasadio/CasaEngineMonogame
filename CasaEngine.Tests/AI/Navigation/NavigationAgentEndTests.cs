using CasaEngine.Core.Time;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.AI.Navigation;

/// <summary>Audit S25-D19: a navigation that was cancelled or found no path is over, so nothing waits for it for ever.</summary>
public sealed class NavigationAgentEndTests
{
    private static readonly Vector3 Destination = new(2.5f, 0f, 0.5f);

    [Fact]
    public void ACancelledDriver_LeavesTheAgentWithoutPathNorDestination()
    {
        var (world, agent, driver) = CreateNavigator(blockedCell: false);
        agent.MoveTo(Destination);
        Tick(world, 1);
        Assert.True(driver.IsMoving);

        driver.Cancel();
        Tick(world, 2);

        Assert.False(agent.HasPath);
        Assert.False(agent.HasDestination);
        Assert.False(agent.ReachedDestination);
        Assert.Null(agent.CurrentPath);
    }

    [Fact]
    public void AnOrderGivenInTheUpdateOfTheCancel_IsKept()
    {
        var (world, agent, driver) = CreateNavigator(blockedCell: false);
        agent.MoveTo(Destination);
        Tick(world, 1);

        driver.Cancel();
        agent.MoveTo(new Vector3(1.5f, 0f, 0.5f));
        Tick(world, 2);

        Assert.True(agent.HasDestination);
        Assert.True(agent.HasPath);
        Assert.True(driver.IsMoving);
    }

    [Fact]
    public void ADestinationWithoutPath_IsDropped_AndNotAskedAgain()
    {
        var (world, agent, _) = CreateNavigator(blockedCell: true);
        agent.MoveTo(Destination);
        Tick(world, 1);

        Assert.False(agent.HasPath);
        Assert.False(agent.HasDestination);
        Assert.False(agent.ReachedDestination);

        ((NavigationGrid2D)agent.NavigationMap).SetCell(2, 0, new NavigationGridCell(true, 1f, NavigationLayerMask.Ground));
        Tick(world, 2);

        Assert.False(agent.HasPath);
        Assert.False(agent.IsPathRequestPending);
    }

    [Fact]
    public void ACutsceneWithoutTimeout_GoesOn_WhenTheNavigationIsCancelled()
    {
        var (world, _, driver) = CreateNavigator(blockedCell: false);
        world.CutsceneDirector.Play(new CutsceneAsset
        {
            Name = "NavigateWithoutTimeout",
            RootAction = new NavigateToCutsceneActionData { EntityName = "Hero", Destination = Destination, StoppingDistance = 0.05f },
        });
        Tick(world, 1);

        driver.Cancel();
        for (int frame = 2; frame <= 6 && world.CutsceneDirector.IsPlaying; frame++)
        {
            Tick(world, frame);
        }

        Assert.False(world.CutsceneDirector.IsPlaying);
        Assert.Equal("Cancelled", world.CutsceneDirector.GetDebugSnapshot().ActiveActionStopReason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACutsceneWithoutTimeout_GoesOn_WhenTheEntityLeavesTheWorld(bool disabledFirst)
    {
        var (world, agent, _) = CreateNavigator(blockedCell: false);
        var entity = agent.Owner;
        PlayNavigation(world);
        if (disabledFirst)
        {
            entity.IsEnabled = false;
            Tick(world, 2);
        }

        world.RemoveEntity(entity);
        TickUntilTheCutsceneEnds(world, 3);

        Assert.False(world.CutsceneDirector.IsPlaying);
        Assert.Equal("Cancelled", world.CutsceneDirector.GetDebugSnapshot().ActiveActionStopReason);
    }

    [Fact]
    public void ACutsceneWithoutTimeout_GoesOn_WhenTheDriverIsRemoved_AndTheCharacterStops()
    {
        var (world, agent, driver) = CreateNavigator(blockedCell: false);
        var entity = agent.Owner;
        PlayNavigation(world);

        entity.RemoveComponent(driver);
        TickUntilTheCutsceneEnds(world, 2);
        var position = entity.RootComponent.Position;
        Tick(world, 8);

        Assert.False(world.CutsceneDirector.IsPlaying);
        Assert.Equal("Cancelled", world.CutsceneDirector.GetDebugSnapshot().ActiveActionStopReason);
        Assert.False(agent.HasPath);
        Assert.Equal(position, entity.RootComponent.Position);
    }

    [Fact]
    public void ADisabledCharacter_MakesTheCutsceneWait_AndWalksAgainWhenEnabled()
    {
        var (world, agent, _) = CreateNavigator(blockedCell: false);
        var entity = agent.Owner;
        PlayNavigation(world);

        entity.IsEnabled = false;
        var position = entity.RootComponent.Position;
        for (int frame = 2; frame <= 50; frame++)
        {
            Tick(world, frame);
        }

        Assert.True(world.CutsceneDirector.IsPlaying);
        Assert.True(agent.HasPath);
        Assert.Equal(position, entity.RootComponent.Position);

        entity.IsEnabled = true;
        TickUntilTheCutsceneEnds(world, 51);

        Assert.False(world.CutsceneDirector.IsPlaying);
        Assert.True(agent.ReachedDestination);
    }

    [Fact]
    public void ACutsceneWithoutTimeout_GoesOn_WhenTheAgentAloneIsRemoved_AndTheCharacterStops()
    {
        var (world, agent, driver) = CreateNavigator(blockedCell: false);
        var entity = agent.Owner;
        PlayNavigation(world);

        entity.RemoveComponent(agent);
        TickUntilTheCutsceneEnds(world, 2);
        var position = entity.RootComponent.Position;
        Tick(world, 8);

        Assert.False(world.CutsceneDirector.IsPlaying);
        Assert.False(driver.IsMoving);
        Assert.Equal(position, entity.RootComponent.Position);
    }

    [Fact]
    public void AnAgentWithoutDriver_KeepsItsPath()
    {
        var (world, agent, driver) = CreateNavigator(blockedCell: false);
        agent.Owner.RemoveComponent(driver);

        agent.MoveTo(Destination);
        Tick(world, 1);
        Tick(world, 2);

        Assert.True(agent.HasPath);
        Assert.True(agent.HasDestination);
    }

    [Fact]
    public void ADestinationWithoutPath_StopsTheWalkTowardTheFormerOne()
    {
        var (world, agent, driver) = CreateNavigator(blockedCell: false);
        agent.MoveTo(Destination);
        Tick(world, 1);

        agent.MoveTo(new Vector3(10f, 0f, 0.5f));
        Tick(world, 2);
        var position = agent.Owner.RootComponent.Position;
        Tick(world, 3);

        Assert.False(driver.IsMoving);
        Assert.False(agent.HasDestination);
        Assert.Equal(position, agent.Owner.RootComponent.Position);
    }

    private static void PlayNavigation(World world)
    {
        world.CutsceneDirector.Play(new CutsceneAsset
        {
            Name = "NavigateWithoutTimeout",
            RootAction = new NavigateToCutsceneActionData { EntityName = "Hero", Destination = Destination, StoppingDistance = 0.05f },
        });
        Tick(world, 1);
    }

    private static void TickUntilTheCutsceneEnds(World world, int firstFrame)
    {
        for (int frame = firstFrame; frame < firstFrame + 100 && world.CutsceneDirector.IsPlaying; frame++)
        {
            Tick(world, frame);
        }
    }

    private static (World World, NavigationAgentComponent Agent, CharacterControllerNavigationDriverComponent Driver) CreateNavigator(bool blockedCell)
    {
        var grid = new NavigationGrid2D(3, 1, 1f);
        for (int x = 0; x < 3; x++)
        {
            grid.SetCell(x, 0, new NavigationGridCell(!(blockedCell && x == 2), 1f, NavigationLayerMask.Ground));
        }

        var entity = new Entity { Name = "Hero", RootComponent = new TestSceneComponent() };
        entity.RootComponent.Position = new Vector3(0.5f, 0f, 0.5f);
        var controller = new CharacterControllerComponent { Settings = new CharacterControllerSettings { Gravity = 0f } };
        var driver = new CharacterControllerNavigationDriverComponent();
        var agent = new NavigationAgentComponent { NavigationMap = grid, Query = new NavigationQuery { LayerMask = NavigationLayerMask.Ground } };
        entity.AddComponent(controller);
        entity.AddComponent(driver);
        entity.AddComponent(agent);

        var world = new World();
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        return (world, agent, driver);
    }

    private static void Tick(World world, int frame) => world.Update(FrameTime.FromElapsedTime(0.1f, frame));

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
