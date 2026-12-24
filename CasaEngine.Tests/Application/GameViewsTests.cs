using CasaEngine.Framework.Application;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>The views that show the game: which ones they are, who removes them and what uses them.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class GameViewsTests
{
    private static ViewDefinition Definition(string name)
        => new() { World = null!, Camera = null!, Name = name, Surface = new BackBufferSurface(new Rectangle(0, 0, 320, 180)) };

    [Fact]
    public void WithoutAHost_EveryViewIsAViewOfTheGame()
    {
        var manager = new GameManager(null);
        var first = HeadlessGameRig.NewView("First");
        var second = HeadlessGameRig.NewView("Second");

        manager.ViewManager.Add(first);
        manager.ViewManager.Add(second);
        Assert.Equal([first, second], manager.GameViews);

        manager.ViewManager.Remove(first);
        Assert.Equal([second], manager.GameViews);

        manager.ViewManager.Clear();
        Assert.Empty(manager.GameViews);
    }

    [Fact]
    public void UnderAHost_APreviewOfTheEditorIsNotAViewOfTheGame()
    {
        var manager = new GameManager(null);
        var openPreview = HeadlessGameRig.NewView("Preview");
        var main = HeadlessGameRig.NewView("Play");
        manager.ViewManager.Add(openPreview);
        manager.ViewManager.Add(main);

        manager.Host = new HeadlessGameRig.StandInHost(main);
        manager.ViewManager.Add(HeadlessGameRig.NewView("Later preview"));
        Assert.Equal([main], manager.GameViews);

        manager.Host = null;
        Assert.Equal(3, manager.GameViews.Count);
    }

    [Fact]
    public void ACreatedView_IsAViewOfTheGame_UntilTheNextWorld()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorSimulation);
        var main = HeadlessGameRig.NewView("Play");
        var preview = HeadlessGameRig.NewView("Preview");
        rig.Manager.ViewManager.Add(preview);
        rig.Manager.ViewManager.Add(main);
        rig.Manager.Host = new HeadlessGameRig.StandInHost(main);
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("A", "Camera"));
        rig.UpdateWorld();

        var created = rig.Manager.CreateGameView(Definition("Carousel"));
        Assert.Equal([main, created], rig.Manager.GameViews);
        rig.UpdateWorld();
        Assert.Equal([main, created], rig.Manager.GameViews);

        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("B", "Camera"));
        rig.UpdateWorld();

        Assert.Equal([main], rig.Manager.GameViews);
        Assert.Equal([preview, main], rig.Manager.ViewManager.Views);
    }

    [Fact]
    public void ACreatedView_IsAlsoRemovedAtTheNextWorld_WhenTheGameOwnsItsWindow()
    {
        var rig = new HeadlessGameRig();
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("A", "Camera"));
        rig.UpdateWorld();
        var created = rig.Manager.CreateGameView(Definition("Carousel"));

        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("B", "Camera"));
        rig.UpdateWorld();

        Assert.DoesNotContain(created, rig.Manager.GameViews);
        Assert.Single(rig.Manager.GameViews);
    }

    [Fact]
    public void ACreatedView_CanBeRemovedByTheGame()
    {
        var manager = new GameManager(null);
        var main = HeadlessGameRig.NewView("Play");
        manager.ViewManager.Add(main);
        manager.Host = new HeadlessGameRig.StandInHost(main);
        var created = manager.CreateGameView(Definition("Carousel"));

        manager.ViewManager.Remove(created);
        manager.RemoveCreatedGameViews();

        Assert.Equal([main], manager.GameViews);
    }

    [Fact]
    public void APlayer_NeverReceivesAPreviewOfTheEditor()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorSimulation);
        var preview = HeadlessGameRig.NewView("Preview");
        var main = HeadlessGameRig.NewView("Play");
        rig.Manager.ViewManager.Add(preview);
        rig.Manager.ViewManager.Add(main);
        rig.Manager.Host = new HeadlessGameRig.StandInHost(main);
        var world = HeadlessGameRig.NewWorld("A", "Camera");
        rig.Manager.SetWorldToLoad(world);
        rig.UpdateWorld();
        var controller = new PlayerController { Player = new LocalPlayer { ControllerId = PlayerIndex.One }, AssignedViewId = preview.Id };

        world.AddPlayerController(controller);

        Assert.Equal(main.Id, controller.AssignedViewId);
    }

    [Fact]
    public void UnderAHost_TheViewMovesToAnotherActiveCamera_AndAPreviewDoesNot()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorSimulation);
        var main = HeadlessGameRig.NewView("Play");
        rig.Manager.ViewManager.Add(main);
        rig.Manager.Host = new HeadlessGameRig.StandInHost(main);
        var world = HeadlessGameRig.NewWorld("A", "First", "Second");
        rig.Manager.SetWorldToLoad(world);
        rig.UpdateWorld();
        var first = (PerspectiveCameraComponent)world.Entities[0].RootComponent;
        var preview = HeadlessGameRig.NewView("Preview");
        preview.World = world;
        preview.Camera = first;
        rig.Manager.ViewManager.Add(preview);
        Assert.Same(first, main.Camera);

        world.Entities[0].IsEnabled = false;
        rig.UpdateWorld();

        Assert.Equal("Second", main.Camera.Name);
        Assert.Same(first, preview.Camera);
    }
}
