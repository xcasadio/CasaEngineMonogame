using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>Forces and a ground collision in the same emitter (ADR-0407, ADR-0371).</summary>
public sealed class ParticleForceGroundTests
{
    private const float Ground = 1f;

    private static ParticleEmitterDefinition Definition(float? restSpeed, params ParticleForce[] forces)
    {
        var definition = new ParticleEmitterDefinition { Duration = 100f, MaxParticles = 64 };
        definition.Emission.RateOverTime = 0f;
        definition.Initial.Lifetime = FloatRange.Constant(100f);
        definition.Initial.Speed = FloatRange.Constant(0f);
        definition.Simulation.SimulationSpace = ParticleSimulationSpace.World;
        definition.Simulation.Gravity = new Vector3(0, -10, 0);
        definition.Simulation.GravityScale = 1f;
        definition.Simulation.Forces.AddRange(forces);
        definition.Collision = new ParticleGroundCollisionModule { GroundHeight = Ground, Restitution = 0.6f, RestSpeed = restSpeed };
        return definition;
    }

    /// <summary>An attraction so far that its direction and its strength are the same everywhere: a constant acceleration.</summary>
    private static ParticleForce Push(Vector3 direction, float strength)
        => new() { Type = ParticleForceType.Attraction, Center = direction * 1e6f, Strength = FloatRange.Constant(strength) };

    private static ParticleEmitterRuntime Born(ParticleEmitterDefinition definition, Vector3 position, Vector3 velocity = default)
    {
        var runtime = new ParticleEmitterRuntime(definition);
        Assert.Equal(1, runtime.Emit(1));
        ref Particle particle = ref runtime.GetParticle(0);
        particle.Position = position;
        particle.Velocity = velocity;
        return runtime;
    }

    private static void Advance(ParticleEmitterRuntime runtime, int cadence, bool stepped)
    {
        if (stepped)
        {
            runtime.Step(cadence);
        }
        else
        {
            runtime.Update(1f / cadence);
        }
    }

    /// <summary>
    /// The bounces under a vertical gravity, without a force: a hash of the bits of every position, velocity and contact, captured
    /// from the runtime before the forces reached the ground collision. It is tied to x64 and .NET 9, as in
    /// <see cref="ParticlePlaybackIdentityTests"/>.
    /// </summary>
    [Theory]
    [InlineData(15, null, 0x30FE77098696D684UL)]
    [InlineData(60, null, 0x45185C1650E28517UL)]
    [InlineData(15, 0f, 0x84464440F09391DBUL)]
    [InlineData(60, 0f, 0x756D54A16CBBEEABUL)]
    [InlineData(30, 0.5f, 0x9C4DA1E1390D1214UL)]
    public void WithoutAForce_TheBouncesUnderAVerticalGravity_KeepEveryBit(int cadence, float? restSpeed, ulong expected)
    {
        ParticleEmitterDefinition definition = Definition(restSpeed);
        definition.Initial.Speed = new FloatRange(0f, 3f);
        definition.Shape.ShapeType = ParticleShapeType.Sphere;
        definition.Collision.TangentialRetention = 0.8f;
        definition.Simulation.Drag = 0.1f;
        var runtime = new ParticleEmitterRuntime(definition, 11u) { WorldMatrix = Matrix.CreateTranslation(0, 3, 0) };
        runtime.Emit(64);
        ulong hash = 14695981039346656037UL;
        for (int step = 0; step < cadence * 6; step++)
        {
            Advance(runtime, cadence, stepped: step % 2 == 0);
            foreach (Particle particle in runtime.Particles)
            {
                foreach (float value in new[] { particle.Position.X, particle.Position.Y, particle.Position.Z, particle.Velocity.X, particle.Velocity.Y, particle.Velocity.Z })
                {
                    hash = (hash ^ BitConverter.SingleToUInt32Bits(value)) * 1099511628211UL;
                }
                hash = (hash ^ (uint)particle.GroundContactCount) * 1099511628211UL;
            }
        }

        Assert.All(runtime.Particles, particle => Assert.True(particle.GroundContactCount > 2));
        Assert.True(expected == hash, $"captured {cadence} {restSpeed}: 0x{hash:X16}UL");
    }

    public static TheoryData<int, bool, float?> Cases()
    {
        var cases = new TheoryData<int, bool, float?>();
        foreach (int cadence in new[] { 15, 30, 60 })
        {
            foreach (bool stepped in new[] { false, true })
            {
                foreach (float? restSpeed in new float?[] { null, 0f, 0.5f })
                {
                    cases.Add(cadence, stepped, restSpeed);
                }
            }
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ManyRandomForces_NeverSendAParticleUnderTheGround(int cadence, bool stepped, float? restSpeed)
    {
        var random = new ParticleRandom(31u);
        for (int draw = 0; draw < 40; draw++)
        {
            ParticleEmitterDefinition definition = Definition(restSpeed);
            for (int force = 0; force < 3; force++)
            {
                definition.Simulation.Forces.Add(new ParticleForce
                {
                    Type = (ParticleForceType)random.NextInt(0, 3),
                    Center = new Vector3(random.NextFloat(-2f, 2f), random.NextFloat(-4f, 2f), random.NextFloat(-2f, 2f)),
                    Axis = new Vector3(random.NextFloat(-1f, 1f), random.NextFloat(0.1f, 1f), random.NextFloat(-1f, 1f)),
                    Strength = new FloatRange(-30f, 30f),
                    OverLifetime = FloatCurve.Pulse(),
                });
            }
            definition.Collision.Restitution = random.NextFloat01();
            definition.Initial.Lifetime = FloatRange.Constant(4f);
            definition.Initial.Speed = new FloatRange(0f, 4f);
            definition.Shape.ShapeType = ParticleShapeType.Sphere;
            var runtime = new ParticleEmitterRuntime(definition, (uint)draw + 1u) { WorldMatrix = Matrix.CreateTranslation(0, 2.5f, 0) };
            runtime.Emit(64);
            for (int step = 0; step < cadence * 3; step++)
            {
                Advance(runtime, cadence, stepped);
                foreach (int index in runtime.AliveParticleIndices)
                {
                    Particle particle = runtime.Particles[index];
                    Assert.True(particle.Position.Y >= Ground, $"draw {draw}, step {step}: {particle.Position}");
                    Assert.True(float.IsFinite(particle.Position.LengthSquared()) && float.IsFinite(particle.Velocity.LengthSquared()), $"draw {draw}, step {step}");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ASidewaysAttraction_ActsDuringEveryBounce_AtAnyCadence(int cadence, bool stepped, float? restSpeed)
    {
        ParticleEmitterRuntime runtime = Born(Definition(restSpeed, Push(Vector3.UnitX, 3f)), new Vector3(0, 1.5f, 0));
        int held = 0;
        for (int step = 1; step <= cadence * 2; step++)
        {
            Advance(runtime, cadence, stepped);
            // ADR-0374 holds a particle that lands again within the step at its landing point until the next step.
            held += runtime.GetParticle(0).PendingGroundImpactVelocity != null ? 1 : 0;
            // No friction: the speed is the one of the acceleration alone, small bounces and rest included.
            Assert.InRange(runtime.GetParticle(0).Velocity.X, 3f * (step - held) / cadence - 2e-3f, 3f * step / cadence + 2e-3f);
        }
        Assert.True(runtime.GetParticle(0).GroundContactCount > 0);
        // Euler steps move by the speed at the end of the step: half a step ahead of the exact 6 m, exact during a small bounce.
        Assert.InRange(runtime.GetParticle(0).Position.X, 5.99f - 6f * held / cadence, 6.01f + 3f / cadence);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void AParticleAtRestInAnOrbit_TurnsOnTheGround(int cadence, bool stepped, float? restSpeed)
    {
        var orbit = new ParticleForce { Type = ParticleForceType.Orbit, Strength = FloatRange.Constant(90f) };
        ParticleEmitterRuntime runtime = Born(Definition(restSpeed, orbit), new Vector3(2, Ground, 0));
        for (int step = 0; step < cadence; step++)
        {
            Advance(runtime, cadence, stepped);
            Assert.Equal(Ground, runtime.GetParticle(0).Position.Y);
        }
        Assert.True(runtime.GetParticle(0).Grounded);
        Assert.InRange(runtime.GetParticle(0).GroundContactCount, 0, 1);
        Assert.True(Vector3.Distance(new Vector3(0, Ground, -2), runtime.GetParticle(0).Position) < 1e-4f, runtime.GetParticle(0).Position.ToString());
    }

    [Fact]
    public void ATiltedOrbit_KeepsOnlyItsHorizontalPartOnTheGround()
    {
        var orbit = new ParticleForce { Type = ParticleForceType.Orbit, Axis = Vector3.UnitZ, Strength = FloatRange.Constant(90f) };
        ParticleEmitterRuntime runtime = Born(Definition(0f, orbit), new Vector3(2, Ground, 0));
        runtime.WorldMatrix = Matrix.CreateTranslation(0, Ground, 0);
        runtime.GetParticle(0).Grounded = true;
        runtime.Step(1);
        // The quarter of a turn would send it 2 m above the centre.
        Assert.Equal(Ground, runtime.GetParticle(0).Position.Y);
        Assert.Equal(0f, runtime.GetParticle(0).Position.X, 1e-5f);
    }

    [Fact]
    public void AnOrbitThatCrossesTheGround_StopsAtIt_AndTheContactComesAtTheNextStep()
    {
        var orbit = new ParticleForce { Type = ParticleForceType.Orbit, Axis = Vector3.UnitZ, Strength = FloatRange.Constant(-900f) };
        ParticleEmitterDefinition definition = Definition(0f, orbit);
        ParticleEmitterRuntime runtime = Born(definition, new Vector3(2, Ground + 0.5f, 0));
        runtime.WorldMatrix = Matrix.CreateTranslation(0, Ground + 0.5f, 0);
        runtime.Step(10);
        Assert.Equal(Ground, runtime.GetParticle(0).Position.Y);
        Assert.Equal(0, runtime.GetParticle(0).GroundContactCount);
        runtime.Step(10);
        Assert.Equal(1, runtime.GetParticle(0).GroundContactCount);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void AnUpwardAttractionStrongerThanTheGravity_LiftsAParticleAtRest(int cadence, bool stepped, float? restSpeed)
    {
        ParticleEmitterRuntime runtime = Born(Definition(restSpeed, Push(Vector3.UnitY, 14f)), new Vector3(0, Ground, 0));
        runtime.GetParticle(0).Grounded = true;
        float height = Ground;
        for (int step = 0; step < cadence; step++)
        {
            Advance(runtime, cadence, stepped);
            Assert.True(runtime.GetParticle(0).Position.Y > height);
            height = runtime.GetParticle(0).Position.Y;
        }
        Assert.False(runtime.GetParticle(0).Grounded);
        Assert.InRange(height, Ground + 1.9f, Ground + 2.2f);
    }
}
