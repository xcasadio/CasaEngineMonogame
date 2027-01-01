using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// A shift of the entity that plays an effect (ADR-0323) moves the live particles of its world-space emitters by the same
/// vector, because those particles keep their absolute position. A local-space emitter follows the transform and is not
/// touched. The particles keep their age and velocity, and the bounds of the effect follow.
/// </summary>
public class ParticleEntityShiftTests
{
    private static readonly Vector3 Offset = new(100.0f, 0.0f, -40.0f);

    private static ParticleEffectAsset CreateAsset(ParticleSimulationSpace space)
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Duration = 10.0f,
            MaxParticles = 16,
        };

        emitter.GetOrAddModule<RateModule>().Rate = 1.0f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(30.0f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        emitter.FindModule<ParticleModule>().Rotation = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.White);
        emitter.SimulationSpace = space;
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Constant(Color.White);
        asset.Emitters.Add(emitter);
        return asset;
    }

    /// <summary>An entity at <paramref name="position"/> that plays the effect, entered in a world and updated until particles are alive.</summary>
    private static (World World, Entity Entity, ParticleSystemComponent Component) CreatePlayingEffect(ParticleSimulationSpace space, Vector3 position)
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var component = new ParticleSystemComponent { PlayOnStart = true, LocalPosition = position };
        component.SetParticleEffectAsset(CreateAsset(space));
        var entity = new Entity { Name = "Effect", RootComponent = component };
        world.AddEntity(entity);

        for (int step = 0; step < 4; step++)
        {
            world.Update(1.0f);
        }

        Assert.True(component.RuntimeInstance!.AliveCount >= 2);
        return (world, entity, component);
    }

    private static List<Particle> AliveParticles(ParticleSystemComponent component)
    {
        var alive = new List<Particle>();
        ParticleEmitterRuntime emitter = component.RuntimeInstance!.Emitters[0];
        for (int aliveIndex = 0; aliveIndex < emitter.AliveCount; aliveIndex++)
        {
            alive.Add(emitter.Particles[emitter.AliveParticleIndices[aliveIndex]]);
        }

        return alive;
    }

    [Fact]
    public void AShift_MovesTheLiveParticlesOfAWorldSpaceEmitter_AndKeepsTheirState()
    {
        var (world, entity, component) = CreatePlayingEffect(ParticleSimulationSpace.World, new Vector3(5.0f, 2.0f, 3.0f));
        List<Particle> before = AliveParticles(component);
        BoundingBox boundsBefore = component.GetBoundingBox();

        world.ShiftEntities([entity], Offset);

        List<Particle> after = AliveParticles(component);
        Assert.Equal(before.Count, after.Count);
        for (int index = 0; index < before.Count; index++)
        {
            Assert.Equal(before[index].Position + Offset, after[index].Position);
            Assert.Equal(before[index].Age, after[index].Age);
            Assert.Equal(before[index].Velocity, after[index].Velocity);
            Assert.Equal(before[index].Lifetime, after[index].Lifetime);
        }

        BoundingBox boundsAfter = component.GetBoundingBox();
        Assert.Equal(boundsBefore.Min + Offset, boundsAfter.Min);
        Assert.Equal(boundsBefore.Max + Offset, boundsAfter.Max);
    }

    [Fact]
    public void TheParticlesBornAfterAShift_AreBornAtTheShiftedEmitter()
    {
        var (world, entity, component) = CreatePlayingEffect(ParticleSimulationSpace.World, new Vector3(5.0f, 2.0f, 3.0f));
        int aliveBefore = component.RuntimeInstance!.AliveCount;

        world.ShiftEntities([entity], Offset);
        world.Update(1.0f);

        List<Particle> alive = AliveParticles(component);
        Assert.True(alive.Count > aliveBefore);
        Vector3 shiftedEmitter = new Vector3(5.0f, 2.0f, 3.0f) + Offset;
        for (int index = 0; index < alive.Count; index++)
        {
            Assert.Equal(shiftedEmitter, alive[index].Position);
        }
    }

    [Fact]
    public void ALocalSpaceEmitter_IsNotTouchedByTheShift()
    {
        var (world, entity, component) = CreatePlayingEffect(ParticleSimulationSpace.Local, new Vector3(5.0f, 2.0f, 3.0f));
        List<Particle> before = AliveParticles(component);

        world.ShiftEntities([entity], Offset);

        List<Particle> after = AliveParticles(component);
        Assert.Equal(before.Count, after.Count);
        for (int index = 0; index < before.Count; index++)
        {
            Assert.Equal(before[index].Position, after[index].Position);
        }
    }

    [Fact]
    public void AnEffectOutsideTheGroup_KeepsItsParticles()
    {
        var (world, _, component) = CreatePlayingEffect(ParticleSimulationSpace.World, new Vector3(5.0f, 2.0f, 3.0f));
        var other = new Entity { Name = "Other", RootComponent = new TransformComponent() };
        world.AddEntity(other);
        world.Update(1.0f / 60.0f);
        List<Particle> before = AliveParticles(component);

        world.ShiftEntities([other], Offset);

        List<Particle> after = AliveParticles(component);
        for (int index = 0; index < before.Count; index++)
        {
            Assert.Equal(before[index].Position, after[index].Position);
        }
    }

    [Fact]
    public void AShiftBeforeTheEffectHasParticles_DoesNothingWrong()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var component = new ParticleSystemComponent { PlayOnStart = false };
        component.SetParticleEffectAsset(CreateAsset(ParticleSimulationSpace.World));
        var entity = new Entity { Name = "Idle effect", RootComponent = component };
        world.AddEntity(entity);
        world.Update(1.0f / 60.0f);

        world.ShiftEntities([entity], Offset);

        Assert.Equal(0, component.RuntimeInstance!.AliveCount);
        Assert.False(component.RuntimeInstance.HasBounds);
    }
}
