using CasaEngine.Framework.Application;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>The default view takes an active camera, children included.</summary>
public sealed class DefaultViewCameraTests
{
    // The world is played by the rig, so that its entities have entered it and their cameras can be active.
    private static CameraComponent Bootstrap(params Entity[] entities)
    {
        var rig = new HeadlessGameRig();
        var world = new World { Name = "cameras" };
        foreach (var entity in entities)
        {
            world.AddEntity(entity);
        }

        rig.Manager.SetWorldToLoad(world);
        rig.UpdateWorld();
        var views = new GameManager(null).ViewManager;
        DefaultRuntimeViewBootstrapper.Instance.BootstrapViews(world, views, 800, 600, null);
        return Assert.Single(views.Views).Camera;
    }

    [Fact]
    public void TheOnlyActiveCamera_OnAChildEntity_IsTaken()
    {
        var camera = new PerspectiveCameraComponent();
        var hero = new Entity { Name = "hero", RootComponent = new TransformComponent() };
        hero.AddChild(new Entity { Name = "eye", RootComponent = camera });
        var off = new Entity { Name = "off", RootComponent = new PerspectiveCameraComponent(), IsEnabled = false };

        Assert.Same(camera, Bootstrap(off, hero));
    }

    [Fact]
    public void ACameraOfARootEntity_ComesBeforeTheCameraOfAChild()
    {
        var hero = new Entity { Name = "hero", RootComponent = new TransformComponent() };
        hero.AddChild(new Entity { Name = "eye", RootComponent = new PerspectiveCameraComponent() });
        var camera = new PerspectiveCameraComponent();

        Assert.Same(camera, Bootstrap(hero, new Entity { Name = "main", RootComponent = camera }));
    }
}
