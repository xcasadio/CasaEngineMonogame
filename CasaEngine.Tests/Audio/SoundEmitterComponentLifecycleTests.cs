using CasaEngine.EditorServices;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Spatial;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Audio.Spatial;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// ADR-0257, task B5 (first group): the voice of a <see cref="SoundEmitterComponent"/> follows the activity of the
/// component. It stops in <c>OnDisable</c> (entity or parent disabled, every exit path), and a <c>PlayOnStart</c> emitter
/// starts again from the beginning in <c>OnEnable</c>; <c>InitializeWithWorld</c> loads the asset and plays nothing.
/// Fallback backend: a new voice is a new play on the backend (<c>PlayCount</c>).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class SoundEmitterComponentLifecycleTests
{
    private static SoundEmitterComponent CreateEmitter(SpatialRig rig, bool playOnStart)
    {
        var emitter = new SoundEmitterComponent { PlayOnStart = playOnStart, IsLoopedOverride = true };
        emitter.BindServicesForTests(rig.Service, rig.CreateAsset(AudioSpatialMode.None));
        return emitter;
    }

    private static void Enter(World world, Entity entity)
    {
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
    }

    [Fact]
    public void InitializeWithWorldAlone_PlaysNothing_TheActivationOfTheEntityDoes()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var emitter = CreateEmitter(rig, playOnStart: true);
        var entity = new Entity { RootComponent = emitter };

        var world = EntityLeavesWorldDetachTests.CreateWorld();
        entity.InitializeWithWorld(world);
        rig.Tick(2);

        Assert.False(emitter.IsPlaying);
        Assert.Equal(0, rig.Fake.PlayCount);

        Enter(world, entity);
        rig.Tick(2);

        Assert.True(emitter.IsPlaying);
        Assert.Equal(1, rig.Fake.PlayCount);
    }

    [Fact]
    public void ALoopingPlayOnStartVoice_StopsWhenTheEntityIsDisabled_AndStartsAgainFromTheBeginningWhenItIsEnabled()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var emitter = CreateEmitter(rig, playOnStart: true);
        var entity = new Entity { RootComponent = emitter };
        Enter(world, entity);
        rig.Tick(2);
        var first = emitter.VoiceForTests;
        Assert.True(rig.Service.IsAlive(first));

        entity.IsEnabled = false;
        rig.Tick(2);

        Assert.False(rig.Service.IsAlive(first));
        Assert.False(emitter.IsPlaying);

        entity.IsEnabled = true;
        rig.Tick(2);

        Assert.True(emitter.IsPlaying);
        Assert.NotEqual(first, emitter.VoiceForTests);
        Assert.True(rig.Service.IsAlive(emitter.VoiceForTests));
        Assert.Equal(2, rig.Fake.PlayCount);
    }

    [Fact]
    public void TheVoiceOfAChildEntity_StopsWhenAParentIsDisabled_AndStartsAgainWhenItIsEnabled()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var emitter = CreateEmitter(rig, playOnStart: true);
        var grandparent = new Entity { Name = "Grandparent" };
        var parent = new Entity { Name = "Parent" };
        var child = new Entity { Name = "Speaker", RootComponent = emitter };
        parent.AddChild(child);
        grandparent.AddChild(parent);
        Enter(world, grandparent);
        rig.Tick(2);
        var first = emitter.VoiceForTests;
        Assert.True(rig.Service.IsAlive(first));

        parent.IsEnabled = false;
        rig.Tick(2);

        Assert.False(rig.Service.IsAlive(first));
        Assert.True(child.IsEnabled);

        parent.IsEnabled = true;
        rig.Tick(2);

        Assert.True(emitter.IsPlaying);
        Assert.Equal(2, rig.Fake.PlayCount);

        grandparent.IsEnabled = false;
        rig.Tick(2);
        Assert.False(emitter.IsPlaying);

        grandparent.IsEnabled = true;
        rig.Tick(2);
        Assert.True(emitter.IsPlaying);
        Assert.Equal(3, rig.Fake.PlayCount);
    }

    [Fact]
    public void ASoundThatIsNotPlayOnStart_StopsWhenDisabled_AndIsNotRestarted()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var emitter = CreateEmitter(rig, playOnStart: false);
        var entity = new Entity { RootComponent = emitter };
        Enter(world, entity);
        rig.Tick(2);
        Assert.False(emitter.IsPlaying);
        Assert.Equal(0, rig.Fake.PlayCount);

        emitter.Play();
        rig.Tick(2);
        Assert.True(emitter.IsPlaying);
        Assert.Equal(1, rig.Fake.PlayCount);

        entity.IsEnabled = false;
        rig.Tick(2);
        Assert.False(emitter.IsPlaying);

        entity.IsEnabled = true;
        rig.Tick(2);

        Assert.False(emitter.IsPlaying);
        Assert.Equal(1, rig.Fake.PlayCount);
    }

    [Fact]
    public void AnEntityDisabledBeforeItEnters_PlaysNothing_UntilItIsEnabled()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var emitter = CreateEmitter(rig, playOnStart: true);
        var entity = new Entity { RootComponent = emitter, IsEnabled = false };

        Enter(world, entity);
        rig.Tick(2);

        Assert.False(emitter.IsPlaying);
        Assert.Equal(0, rig.Fake.PlayCount);

        entity.IsEnabled = true;
        rig.Tick(2);

        Assert.True(emitter.IsPlaying);
        Assert.Equal(1, rig.Fake.PlayCount);
    }

    [Fact]
    public void DisablingTwice_OrEnablingTwice_StartsASingleVoice()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var emitter = CreateEmitter(rig, playOnStart: true);
        var parent = new Entity { Name = "Parent" };
        var child = new Entity { Name = "Speaker", RootComponent = emitter };
        parent.AddChild(child);
        Enter(world, parent);

        // The child is disabled by itself and by its parent: one stop, then one start once everything is enabled.
        child.IsEnabled = false;
        parent.IsEnabled = false;
        child.IsEnabled = true;
        Assert.False(emitter.IsPlaying);

        parent.IsEnabled = true;
        rig.Tick(2);

        Assert.True(emitter.IsPlaying);
        Assert.Equal(2, rig.Fake.PlayCount);
        Assert.Equal(1, rig.Fake.ActiveVoiceCount);
    }

    public enum EmitterExit
    {
        RemoveEntityImmediate,
        RemoveEntityThenUpdate,
        ClearEntities,
        RemoveChildEntity,
        RemoveComponent,
        RootReplaced,
    }

    [Theory]
    [InlineData(EmitterExit.RemoveEntityImmediate)]
    [InlineData(EmitterExit.RemoveEntityThenUpdate)]
    [InlineData(EmitterExit.ClearEntities)]
    [InlineData(EmitterExit.RemoveChildEntity)]
    [InlineData(EmitterExit.RemoveComponent)]
    [InlineData(EmitterExit.RootReplaced)]
    public void EveryExitPath_StopsTheVoice(EmitterExit exit)
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var emitter = CreateEmitter(rig, playOnStart: true);
        Action leave;

        switch (exit)
        {
            case EmitterExit.RemoveChildEntity:
            {
                var parent = new Entity { Name = "Parent", RootComponent = new LightComponent() };
                Enter(world, parent);
                var child = new Entity { Name = "Speaker", RootComponent = emitter };
                parent.AddChild(child);
                leave = () => parent.RemoveChild(child);
                break;
            }

            case EmitterExit.RemoveComponent:
            {
                var entity = new Entity { Name = "Speaker", RootComponent = new LightComponent() };
                entity.AddComponent(emitter);
                Enter(world, entity);
                leave = () => entity.RemoveComponent(emitter);
                break;
            }

            case EmitterExit.RootReplaced:
            {
                var entity = new Entity { Name = "Speaker", RootComponent = emitter };
                Enter(world, entity);
                leave = () => entity.RootComponent = new LightComponent();
                break;
            }

            default:
            {
                var entity = new Entity { Name = "Speaker", RootComponent = emitter };
                Enter(world, entity);
                leave = exit switch
                {
                    EmitterExit.RemoveEntityImmediate => () => EditorWorldEditingService.RemoveEntity(world, entity),
                    EmitterExit.RemoveEntityThenUpdate => () =>
                    {
                        world.RemoveEntity(entity);
                        world.Update(1f / 60f);
                    },
                    _ => () => world.ClearEntities(),
                };
                break;
            }
        }

        rig.Tick(2);
        var voice = emitter.VoiceForTests;
        Assert.True(rig.Service.IsAlive(voice));

        leave();
        rig.Tick(2);

        Assert.False(rig.Service.IsAlive(voice));
        Assert.False(emitter.IsPlaying);
        Assert.Equal(1, rig.Fake.PlayCount);
    }
}
