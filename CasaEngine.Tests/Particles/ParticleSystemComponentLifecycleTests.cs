using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Physics;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// ADR-0257, task B5 (third group): the effect of a <see cref="ParticleSystemComponent"/> follows the activity of the
/// component. <c>OnDisable</c> stops it and clears its particles (entity or parent disabled, exit); <c>OnEnable</c> starts
/// it again from the beginning when <c>PlayOnStart</c>, and leaves it stopped otherwise; <c>InitializeWithWorld</c> builds
/// the runtime and plays nothing, so an entity that enters disabled plays nothing. The asset emits one particle per second
/// and keeps it ten seconds, so a count of alive particles tells what was played.
/// </summary>
public class ParticleSystemComponentLifecycleTests
{
    private static ParticleEffectAsset CreateAsset()
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Duration = 10.0f,
            MaxParticles = 8,
        };

        emitter.GetOrAddModule<RateModule>().Rate = 1.0f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(10.0f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        emitter.FindModule<ParticleModule>().Rotation = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.White);
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Constant(Color.White);
        asset.Emitters.Add(emitter);
        return asset;
    }

    private static ParticleSystemComponent CreateComponent(bool playOnStart = true)
    {
        var component = new ParticleSystemComponent { PlayOnStart = playOnStart };
        component.SetParticleEffectAsset(CreateAsset());
        return component;
    }

    /// <summary>One game step of the component, the way the world gives it one (a new update sequence each time).</summary>
    private static void Step(World world, ParticleSystemComponent component, float seconds = 1.0f)
    {
        typeof(World).GetField("<UpdateSequence>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(world, world.UpdateSequence + 1);
        component.Update(seconds);
    }

    [Fact]
    public void InitializeWithWorldAlone_PlaysNothing_TheEntryOfTheEntityStartsTheEffect()
    {
        var world = new World();
        var component = CreateComponent();
        var entity = new Entity { RootComponent = component };

        // The asset was given before the entity entered: the runtime is built, stopped.
        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance!.PlaybackState);

        entity.InitializeWithWorld(world);
        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance!.PlaybackState);

        entity.CompleteEntry();
        Assert.Equal(ParticlePlaybackState.Playing, component.RuntimeInstance.PlaybackState);
    }

    [Fact]
    public void ARuntimeRebuiltByInitializeWithWorld_DoesNotPlayBeforeTheEntityIsActive()
    {
        // The asset is acquired through the id in the real game; here the rebuild goes through the same protected path.
        var world = new World();
        var component = new ProbeParticleComponent();
        var entity = new Entity { RootComponent = component };

        entity.InitializeWithWorld(world);
        component.Rebuild(CreateAsset());

        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance!.PlaybackState);

        entity.CompleteEntry();

        Assert.Equal(ParticlePlaybackState.Playing, component.RuntimeInstance.PlaybackState);
    }

    private sealed class ProbeParticleComponent : ParticleSystemComponent
    {
        public void Rebuild(ParticleEffectAsset asset) => RebuildRuntime(asset);
    }

    [Fact]
    public void AnEntityThatEntersDisabled_PlaysNothing_AndEnablingItStartsTheEffect()
    {
        var world = new World();
        var component = CreateComponent();
        var entity = new Entity { RootComponent = component, IsEnabled = false };

        ManualEntityEntry.Enter(entity, world);

        Assert.False(component.IsActiveInWorld);
        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance!.PlaybackState);
        Step(world, component);
        Assert.Equal(0, component.LastEmittedCount);
        Assert.Equal(0, component.RuntimeInstance.AliveCount);

        entity.IsEnabled = true;

        Assert.Equal(ParticlePlaybackState.Playing, component.RuntimeInstance.PlaybackState);
        Step(world, component);
        Assert.Equal(1, component.RuntimeInstance.AliveCount);
    }

    [Fact]
    public void ADisabledEntity_StopsTheEffectAndClearsTheParticles_NothingIsLeft()
    {
        var world = new World();
        var component = CreateComponent();
        var entity = new Entity { RootComponent = component };
        ManualEntityEntry.Enter(entity, world);
        Step(world, component);
        Step(world, component);
        Assert.Equal(2, component.RuntimeInstance!.AliveCount);
        Assert.Equal(1, component.LastEmittedCount);

        entity.IsEnabled = false;

        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance.PlaybackState);
        Assert.Equal(0, component.RuntimeInstance.AliveCount);
        Assert.Equal(0, component.LastEmittedCount);
        Assert.Equal(0, component.LastExtractedPacketCount);
        Assert.False(component.RuntimeInstance.HasBounds && component.RuntimeInstance.AliveCount > 0);

        // An update given to the inactive component emits nothing, even when the update sequence is new.
        Step(world, component);
        Assert.Equal(0, component.RuntimeInstance.AliveCount);
    }

    [Fact]
    public void AParentThatIsDisabled_StopsTheEffectOfItsChild_WhoseOwnFlagStaysEnabled()
    {
        var world = new World();
        var component = CreateComponent();
        var parent = new Entity { Name = "Parent" };
        var child = new Entity { Name = "Child", RootComponent = component };
        parent.AddChild(child);
        ManualEntityEntry.Enter(parent, world);
        Step(world, component);
        Assert.Equal(1, component.RuntimeInstance!.AliveCount);

        parent.IsEnabled = false;

        Assert.True(child.IsEnabled);
        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance.PlaybackState);
        Assert.Equal(0, component.RuntimeInstance.AliveCount);

        // The component's own check follows the inherited state, not only the flag of its entity: even a game that starts the
        // effect by hand gets no update while a parent is disabled.
        component.Play();
        Step(world, component);
        Assert.Equal(0, component.LastEmittedCount);
        Assert.Equal(0, component.RuntimeInstance.AliveCount);
    }

    [Fact]
    public void TheEffectOfAPlayOnStartComponent_StartsAgainFromTheBeginningOnce_WhenTheEntityIsEnabled()
    {
        var world = new World();
        var component = CreateComponent();
        var entity = new Entity { RootComponent = component };
        ManualEntityEntry.Enter(entity, world);
        Step(world, component);
        Step(world, component);
        Step(world, component);
        var emitter = component.RuntimeInstance!.Emitters[0];
        Assert.True(emitter.PlaybackTime > 0.0f);

        entity.IsEnabled = false;
        entity.IsEnabled = true;

        // From the beginning: the playback time is back to zero, no particle survived, and one update gives one particle.
        Assert.Equal(ParticlePlaybackState.Playing, component.RuntimeInstance.PlaybackState);
        Assert.Equal(0.0f, emitter.PlaybackTime);
        Assert.Equal(0, component.RuntimeInstance.AliveCount);
        Step(world, component);
        Assert.Equal(1, component.RuntimeInstance.AliveCount);
    }

    [Fact]
    public void TheEffectOfAChild_StartsAgainWhenTheParentIsEnabledAgain()
    {
        var world = new World();
        var component = CreateComponent();
        var parent = new Entity { Name = "Parent" };
        var child = new Entity { Name = "Child", RootComponent = component };
        parent.AddChild(child);
        ManualEntityEntry.Enter(parent, world);
        parent.IsEnabled = false;
        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance!.PlaybackState);

        // The child's own flag is still true, but the parent keeps it inactive: nothing starts yet.
        child.IsEnabled = true;
        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance.PlaybackState);

        parent.IsEnabled = true;

        Assert.Equal(ParticlePlaybackState.Playing, component.RuntimeInstance.PlaybackState);
        Step(world, component);
        Assert.Equal(1, component.RuntimeInstance.AliveCount);
    }

    [Fact]
    public void AComponentWithoutPlayOnStart_StaysStopped_AfterADisableAndAnEnable()
    {
        var world = new World();
        var component = CreateComponent(playOnStart: false);
        var entity = new Entity { RootComponent = component };
        ManualEntityEntry.Enter(entity, world);
        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance!.PlaybackState);

        // The game starts it by hand; a disable stops it for good.
        component.Play();
        Step(world, component);
        Assert.Equal(1, component.RuntimeInstance.AliveCount);

        entity.IsEnabled = false;
        Assert.Equal(0, component.RuntimeInstance.AliveCount);

        entity.IsEnabled = true;

        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance.PlaybackState);
        Step(world, component);
        Assert.Equal(0, component.RuntimeInstance.AliveCount);
    }

    [Fact]
    public void AnAssetGivenToAnInactiveComponent_DoesNotPlay_ButTheActivationStartsIt()
    {
        var world = new World();
        var component = new ParticleSystemComponent();
        var entity = new Entity { RootComponent = component, IsEnabled = false };
        ManualEntityEntry.Enter(entity, world);

        component.SetParticleEffectAsset(CreateAsset());

        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance!.PlaybackState);

        entity.IsEnabled = true;

        Assert.Equal(ParticlePlaybackState.Playing, component.RuntimeInstance.PlaybackState);
    }

    [Fact]
    public void AnAssetGivenToAnActiveComponent_PlaysAtOnce()
    {
        var world = new World();
        var component = new ParticleSystemComponent();
        ManualEntityEntry.Enter(new Entity { RootComponent = component }, world);

        component.SetParticleEffectAsset(CreateAsset());

        Assert.Equal(ParticlePlaybackState.Playing, component.RuntimeInstance!.PlaybackState);
    }

    [Fact]
    public void LeavingTheWorld_StopsTheEffect_AndEnteringAgainStartsItFromTheBeginning()
    {
        var world = new World();
        var component = CreateComponent();
        var entity = new Entity { RootComponent = component };
        ManualEntityEntry.Enter(entity, world);
        Step(world, component);
        Assert.Equal(1, component.RuntimeInstance!.AliveCount);

        ManualEntityEntry.Leave(entity);

        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance.PlaybackState);
        Assert.Equal(0, component.RuntimeInstance.AliveCount);

        // Entering again: the runtime stays stopped until the entity is active.
        var world2 = new World();
        entity.AttachDetachedComponents();
        entity.InitializeWithWorld(world2);
        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance.PlaybackState);
        entity.CompleteEntry();
        Assert.Equal(ParticlePlaybackState.Playing, component.RuntimeInstance.PlaybackState);
    }

    [Fact]
    public void ADisabledComponent_HasNoBoundsOfParticles_AndTheAuthoringFallbackStaysUsable()
    {
        var world = new World();
        var component = CreateComponent();
        var entity = new Entity { RootComponent = component };
        ManualEntityEntry.Enter(entity, world);
        Step(world, component);
        var bounds = component.GetBoundingBox();
        Assert.True(bounds.Valid());

        entity.IsEnabled = false;

        Assert.False(component.RuntimeInstance!.HasBounds && component.RuntimeInstance.AliveCount > 0);
        bounds = component.GetBoundingBox();
        Assert.True(bounds.Valid());
    }
}
