using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The walk the overlay collectors share: the root component, the other components and the child entities.</summary>
public class EntityOverlayCollectorTests
{
    [Fact]
    public void TheLightCollector_FindsTheLightsOfChildEntitiesAndOfTheOtherComponents()
    {
        var world = new World();
        var root = new Entity { Name = "root", RootComponent = new LightComponent() };
        var added = new LightComponent();
        root.AddComponent(added);
        var onChild = new LightComponent();
        root.AddChild(new Entity { Name = "child", RootComponent = onChild });
        world.Entities.Add(root);

        var items = new EditorLightOverlayCollector().Collect(world, null, null);

        Assert.Equal(new[] { (LightComponent)root.RootComponent!, added, onChild }, items.Select(item => item.Light));
    }

    [Fact]
    public void TheParticleCollector_KeepsOnlyTheSelectedSystems()
    {
        var world = new World();
        var selected = new ParticleSystemComponent();
        selected.SetParticleEffectAsset(new ParticleEffectAsset());
        var other = new ParticleSystemComponent();
        other.SetParticleEffectAsset(new ParticleEffectAsset());
        var selectedEntity = new Entity { Name = "selected", RootComponent = selected };
        world.Entities.Add(selectedEntity);
        world.Entities.Add(new Entity { Name = "other", RootComponent = other });

        var items = new EditorParticleOverlayCollector().Collect(world, selectedEntity, null);

        Assert.Same(selected, Assert.Single(items).Component);
    }

    [Fact]
    public void CollectFrom_TakesTheRootOnly_AndNothingForNoRoot()
    {
        var root = new Entity { Name = "root", RootComponent = new LightComponent() };
        var collector = new EditorLightOverlayCollector();

        Assert.Single(collector.CollectFrom(root, null, null));
        Assert.Empty(collector.CollectFrom(null, null, null));
    }
}
