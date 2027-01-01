using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The directional force of an emitter: its axes, its independence from the step rate, the gravity and the ground (ADR-0548).</summary>
public sealed class ParticleDirectionalForceTests
{
    private const ParticleSimulationSpace Local = ParticleSimulationSpace.Local;
    private const ParticleSimulationSpace World = ParticleSimulationSpace.World;

    private static readonly Matrix QuarterTurn = Matrix.CreateRotationY(MathHelper.PiOver2);

    public static TheoryData<int, bool, ParticleSimulationSpace> Clocks()
    {
        var cases = new TheoryData<int, bool, ParticleSimulationSpace>();
        foreach (int cadence in new[] { 15, 30, 60 })
        {
            foreach (bool stepped in new[] { false, true })
            {
                cases.Add(cadence, stepped, Local);
                cases.Add(cadence, stepped, World);
            }
        }
        return cases;
    }

    private static ForceModule Push(Vector3 direction, float strength, ParticleSimulationSpace space = Local)
        => new DirectionalModule { Axis = direction, Strength = FloatRange.Constant(strength), Space = space };

    private static ParticleEmitterDefinition Definition(ParticleSimulationSpace simulation, params ForceModule[] forces)
    {
        var definition = new ParticleEmitterDefinition { Modules = { new RateModule() }, Duration = 100f, MaxParticles = 32 };
        definition.GetOrAddModule<RateModule>().Rate = 0f;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(100f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        definition.SimulationSpace = simulation;
        definition.Modules.AddRange(forces);
        return definition;
    }

    /// <summary>One still particle at the origin of the simulation.</summary>
    private static ParticleEmitterRuntime Born(ParticleEmitterDefinition definition, Matrix? matrix = null, Vector3 velocity = default)
    {
        var runtime = new ParticleEmitterRuntime(definition) { WorldMatrix = matrix ?? Matrix.Identity };
        Assert.Equal(1, runtime.Emit(1));
        runtime.GetParticle(0).Position = Vector3.Zero;
        runtime.GetParticle(0).Velocity = velocity;
        return runtime;
    }

    private static void Play(ParticleEmitterRuntime runtime, int steps, int cadence = 30, bool stepped = true)
    {
        for (int step = 0; step < steps; step++)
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
    }

    private static void Near(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
        => Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, was {actual}");

    [Theory]
    [MemberData(nameof(Clocks))]
    public void AConstantPush_GivesTheExactVelocityAndPosition_AtAnyCadence(int cadence, bool stepped, ParticleSimulationSpace simulation)
    {
        // The length of the axis and the centre are not read.
        ForceModule push = Push(new Vector3(3, 0, 0), 10f);
        push.Center = new Vector3(5, 5, 5);
        ParticleEmitterRuntime runtime = Born(Definition(simulation, push), velocity: new Vector3(0, 2, 0));
        Play(runtime, cadence, cadence, stepped);
        Near(new Vector3(10, 2, 0), runtime.GetParticle(0).Velocity);
        Near(new Vector3(5, 2, 0), runtime.GetParticle(0).Position);
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void ARisingCurve_GivesTheExactVelocityAndPosition_AtAnyCadence(int cadence, bool stepped, ParticleSimulationSpace simulation)
    {
        ForceModule push = Push(Vector3.UnitZ, -6f, World);
        push.OverLifetime = FloatCurve.FadeIn();
        ParticleEmitterDefinition definition = Definition(simulation, push);
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2f);
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(0.5f);
        ParticleEmitterRuntime runtime = Born(definition);
        Play(runtime, cadence, cadence, stepped);
        Near(new Vector3(0, 0, -1.5f), runtime.GetParticle(0).Velocity);
        Near(new Vector3(0, 0, -0.25f), runtime.GetParticle(0).Position);
    }

    /// <summary>The gravity keeps its own integration, so the same value as a gravity and as a push ends at two places.</summary>
    [Theory]
    [MemberData(nameof(Clocks))]
    public void WithAGravity_EachKeepsItsOwnIntegration(int cadence, bool stepped, ParticleSimulationSpace simulation)
    {
        ParticleEmitterDefinition falling = Definition(simulation);
        falling.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0, -10, 0);
        ParticleEmitterDefinition both = Definition(simulation, Push(Vector3.UnitX, 4f), Push(Vector3.Down, 10f, World));
        both.GetOrAddModule<GravityModule>().Acceleration = falling.FindModule<GravityModule>().Acceleration;
        ParticleEmitterRuntime gravity = Born(falling);
        ParticleEmitterRuntime runtime = Born(both);
        Play(gravity, cadence, cadence, stepped);
        Play(runtime, cadence, cadence, stepped);
        // Euler steps move by the speed at the end of the step: half a step ahead of 5 m.
        Near(new Vector3(0, -5f - 5f / cadence, 0), gravity.GetParticle(0).Position);
        Near(gravity.GetParticle(0).Position + new Vector3(2, -5, 0), runtime.GetParticle(0).Position, 2e-4f);
        Near(new Vector3(4, -20, 0), runtime.GetParticle(0).Velocity);
    }

    [Theory]
    [InlineData(Local)]
    [InlineData(World)]
    public void PushesInDifferentSpaces_AddUp_InAnEmitterThatIsTurned(ParticleSimulationSpace simulation)
    {
        ParticleEmitterRuntime runtime = Born(Definition(simulation, Push(Vector3.UnitX, 4f), Push(Vector3.UnitX, 6f, World), Push(Vector3.UnitY, 2f)), QuarterTurn);
        Play(runtime, 30);
        // +X of the emitter is -Z of the world.
        Vector3 position = runtime.GetParticle(0).Position;
        Near(new Vector3(3, 1, -2), simulation == Local ? Vector3.Transform(position, QuarterTurn) : position);
    }

    [Fact]
    public void InAWorldSimulation_ALocalPushTurnsWithTheEmitter_AndTheGainedVelocityStays()
    {
        ParticleEmitterRuntime runtime = Born(Definition(World, Push(Vector3.UnitX, 10f)));
        Play(runtime, 30);
        runtime.WorldMatrix = QuarterTurn;
        Play(runtime, 30);
        Near(new Vector3(10, 0, -10), runtime.GetParticle(0).Velocity);
        Near(new Vector3(15, 0, -5), runtime.GetParticle(0).Position);
    }

    [Fact]
    public void InALocalSimulation_AWorldPushStaysInTheWorld_AndTheGainedVelocityTurnsWithTheEmitter()
    {
        ParticleEmitterRuntime runtime = Born(Definition(Local, Push(Vector3.UnitX, 10f, World)));
        Play(runtime, 30);
        runtime.WorldMatrix = QuarterTurn;
        Play(runtime, 30);
        Near(new Vector3(10, 0, -10), Vector3.TransformNormal(runtime.GetParticle(0).Velocity, QuarterTurn));
    }

    public static TheoryData<Matrix> Parents => new()
    {
        Matrix.CreateScale(-2f, 1f, 3f) * QuarterTurn,
        // A turned child of a parent with an uneven scale: the axes are no longer square to each other.
        Matrix.CreateRotationZ(0.6f) * Matrix.CreateScale(-2f, 1f, 3f) * Matrix.CreateTranslation(7, 8, 9),
    };

    [Theory]
    [MemberData(nameof(Parents))]
    public void InALocalSimulation_AWorldPushIsExactInTheWorld_UnderAnyParent(Matrix matrix)
    {
        var direction = new Vector3(2, -1, 2);
        ParticleEmitterRuntime runtime = Born(Definition(Local, Push(direction, 9f, World)), matrix);
        Play(runtime, 30);
        Near(new Vector3(3, -1.5f, 3), Vector3.TransformNormal(runtime.GetParticle(0).Position, matrix));
    }

    [Theory]
    [InlineData(Local, false, -1f, 0f)]
    [InlineData(World, false, 1f, 0f)]
    // An element of an effect gives its emission a pure rotation, which has no mirror.
    [InlineData(Local, true, 0f, -1f)]
    [InlineData(World, true, 1f, 0f)]
    public void InAWorldSimulation_TheScaleIsIgnored_AndAMirrorMirrorsALocalPush(ParticleSimulationSpace space, bool emissionRotation, float x, float z)
    {
        ParticleEmitterRuntime runtime = Born(Definition(World, Push(Vector3.UnitX, 10f, space)), Matrix.CreateScale(-4f, 1f, 3f));
        if (emissionRotation)
        {
            runtime.WorldEmissionRotation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        }
        Play(runtime, 30);
        Near(new Vector3(x, 0, z) * 5f, runtime.GetParticle(0).Position);
    }

    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(1f, 0f, 1f)]
    public void AFlatLocalEmitter_HasNoWorldPush_AndNoValueThatIsNotFinite(float x, float y, float z)
    {
        ParticleEmitterRuntime runtime = Born(Definition(Local, Push(Vector3.One, 10f, World)), Matrix.CreateScale(x, y, z));
        Play(runtime, 5);
        Assert.Equal(Vector3.Zero, runtime.GetParticle(0).Position);
        runtime.WorldMatrix = Matrix.Identity;
        Play(runtime, 30);
        Near(Vector3.Normalize(Vector3.One) * 5f, runtime.GetParticle(0).Position);
    }

    [Fact]
    public void ADragThatStopsAParticle_NeverMovesItBackwards()
    {
        ParticleEmitterDefinition definition = Definition(World, Push(Vector3.UnitX, 10f));
        definition.GetOrAddModule<DragModule>().Drag = 30f;
        ParticleEmitterRuntime runtime = Born(definition);
        Play(runtime, 5, 15);
        Assert.Equal(Vector3.Zero, runtime.GetParticle(0).Position);
    }

    [Fact]
    public void TheStrength_IsDrawnOncePerParticle()
    {
        ForceModule push = Push(Vector3.UnitX, 5f);
        ParticleEmitterDefinition definition = Definition(World, push);
        var constant = new ParticleEmitterRuntime(definition, 3u);
        constant.Emit(32);
        var plain = new ParticleEmitterRuntime(Definition(World), 3u);
        plain.Emit(32);
        Assert.Equal(plain.RandomState, constant.RandomState);

        push.Strength = new FloatRange(4f, 6f);
        var runtime = new ParticleEmitterRuntime(definition, 3u);
        runtime.Emit(32);
        Play(runtime, 1);
        float[] first = Array.ConvertAll(runtime.Particles, particle => particle.Velocity.X);
        Play(runtime, 1);
        for (int index = 0; index < 32; index++)
        {
            Assert.InRange(first[index] * 30f, 3.999f, 6.001f);
            Assert.Equal(first[index] * 2f, runtime.Particles[index].Velocity.X, 5);
        }
        Assert.True(first.Max() - first.Min() > 1f / 30f);
    }

    [Theory]
    [InlineData(15, null)]
    [InlineData(30, null)]
    [InlineData(60, null)]
    [InlineData(15, 0f)]
    [InlineData(30, 0f)]
    [InlineData(60, 0f)]
    [InlineData(15, 0.5f)]
    [InlineData(30, 0.5f)]
    [InlineData(60, 0.5f)]
    public void OverAGround_APushIsPartOfTheAccelerationOfTheBounces_LikeTheGravity(int cadence, float? restSpeed)
    {
        ParticleEmitterDefinition pushed = Debris(new Vector3(0, -10, 0), restSpeed, Push(Vector3.UnitX, 3f, World), Push(Vector3.Down, 5f));
        ParticleEmitterDefinition tilted = Debris(new Vector3(3, -15, 0), restSpeed);
        foreach (bool stepped in new[] { false, true })
        {
            ParticleEmitterRuntime runtime = Thrown(pushed);
            ParticleEmitterRuntime expected = Thrown(tilted);
            for (int step = 0; step < cadence * 3; step++)
            {
                Play(runtime, 1, cadence, stepped);
                Play(expected, 1, cadence, stepped);
                Assert.Equal(expected.Particles, runtime.Particles);
                Assert.All(runtime.Particles, particle => Assert.True(particle.Position.Y >= 1f));
            }
            Assert.All(runtime.Particles, particle => Assert.True(particle.GroundContactCount > 0));
            Assert.True(runtime.Particles.Average(particle => particle.Position.X) > 3f);
        }

        static ParticleEmitterDefinition Debris(Vector3 gravity, float? restSpeed, params ForceModule[] forces)
        {
            ParticleEmitterDefinition definition = Definition(World, forces);
            definition.GetOrAddModule<GravityModule>().Acceleration = gravity;
            definition.FindModule<ParticleModule>().Speed = new FloatRange(0f, 4f);
            definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
            definition.Modules.Add(new GroundModule { GroundHeight = 1f, Restitution = 0.6f, RestSpeed = restSpeed });
            return definition;
        }

        static ParticleEmitterRuntime Thrown(ParticleEmitterDefinition definition)
        {
            var runtime = new ParticleEmitterRuntime(definition, 5u) { WorldMatrix = Matrix.CreateTranslation(0, 3, 0) };
            runtime.Emit(32);
            return runtime;
        }
    }

    [Theory]
    [InlineData(Local)]
    [InlineData(World)]
    public void AStep_AllocatesNothing(ParticleSimulationSpace simulation)
    {
        ForceModule wind = Push(Vector3.UnitX, 3f, World);
        wind.OverLifetime = FloatCurve.Pulse();
        ParticleEmitterRuntime runtime = Born(Definition(simulation, wind, Push(Vector3.UnitY, 2f)), QuarterTurn);
        Play(runtime, 60);
        long before = AllocationWindow.Start();
        Play(runtime, 60);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
