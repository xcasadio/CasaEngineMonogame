using System.Diagnostics;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Particles;

/// <summary>What the forces of an emitter do to its particles, on the elapsed clock and on the stepped one (ADR-0439).</summary>
public sealed class ParticleForceTests(ITestOutputHelper output)
{
    public static TheoryData<int, bool> Clocks => new() { { 15, false }, { 30, false }, { 60, false }, { 15, true }, { 30, true }, { 60, true } };

    /// <summary>One particle that lives <paramref name="lifetime"/> seconds, born still at <paramref name="position"/>, without gravity.</summary>
    private static ParticleEmitterDefinition Definition(params ForceModule[] forces)
    {
        var definition = new ParticleEmitterDefinition { Modules = { new RateModule() }, Duration = 100f, MaxParticles = 4 };
        definition.GetOrAddModule<RateModule>().Rate = 0f;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(100f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        definition.Modules.AddRange(forces);
        return definition;
    }

    private static ForceModule Force(ParticleForceType type, float strength, ParticleForceOrigin from = ParticleForceOrigin.Point)
        => TestForces.Of(type, force => { force.Strength = FloatRange.Constant(strength); force.From = from; });

    private static ParticleEmitterRuntime Born(ParticleEmitterDefinition definition, Vector3 position, Vector3 velocity = default)
    {
        var runtime = new ParticleEmitterRuntime(definition);
        Assert.Equal(1, runtime.Emit(1));
        ref Particle particle = ref runtime.GetParticle(0);
        particle.Position = position;
        particle.Velocity = velocity;
        return runtime;
    }

    private static void Play(ParticleEmitterRuntime runtime, int steps, int stepsPerSecond, bool stepped)
    {
        for (int step = 0; step < steps; step++)
        {
            if (stepped)
            {
                runtime.Step(stepsPerSecond);
            }
            else
            {
                runtime.Update(1f / stepsPerSecond);
            }
        }
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance = 2e-4f)
        => Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, was {actual}");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Attraction_AcceleratesTowardsItsCentre_ByItsStrength(bool stepped)
    {
        ParticleEmitterRuntime runtime = Born(Definition(Force(ParticleForceType.Attraction, 4f)), new Vector3(2, 0, 0));
        Play(runtime, 1, 4, stepped);
        Assert.Equal(new Vector3(-1, 0, 0), runtime.GetParticle(0).Velocity);
        Assert.Equal(new Vector3(1.75f, 0, 0), runtime.GetParticle(0).Position);
    }

    [Fact]
    public void Attraction_FromTheAxis_KeepsTheHeight_AndANegativeOnePushesAway()
    {
        ParticleEmitterRuntime runtime = Born(Definition(Force(ParticleForceType.Attraction, -4f, ParticleForceOrigin.Axis)), new Vector3(0, 7, 2));
        Play(runtime, 1, 4, stepped: true);
        Assert.Equal(new Vector3(0, 0, 1), runtime.GetParticle(0).Velocity);
    }

    [Fact]
    public void Vortex_AcceleratesAroundItsAxis_InTheDirectSense()
    {
        ParticleEmitterRuntime runtime = Born(Definition(Force(ParticleForceType.Vortex, 4f)), new Vector3(2, 5, 0));
        Play(runtime, 1, 4, stepped: true);
        Assert.Equal(new Vector3(0, 0, -1), runtime.GetParticle(0).Velocity);
    }

    [Fact]
    public void Accelerations_AreSlowedByTheDragAndTheVelocityCurve_LikeTheGravity()
    {
        ParticleEmitterDefinition definition = Definition(Force(ParticleForceType.Attraction, 4f));
        definition.GetOrAddModule<DragModule>().Drag = 2f;
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(0.5f);
        ParticleEmitterRuntime runtime = Born(definition, new Vector3(2, 0, 0));
        Play(runtime, 1, 4, stepped: true);
        Assert.Equal(new Vector3(-0.5f, 0, 0), runtime.GetParticle(0).Velocity);
        Assert.Equal(new Vector3(1.9375f, 0, 0), runtime.GetParticle(0).Position);
    }

    [Theory]
    [InlineData(ParticleForceType.Attraction)]
    [InlineData(ParticleForceType.Vortex)]
    [InlineData(ParticleForceType.Orbit)]
    [InlineData(ParticleForceType.Radial)]
    public void OnTheCentreAndOnTheAxis_NoForceActs(ParticleForceType type)
    {
        foreach (Vector3 position in new[] { new Vector3(1, 2, 3), new Vector3(1, 9, 3) })
        {
            ForceModule force = Force(type, 5f, type is ParticleForceType.Vortex or ParticleForceType.Orbit ? default : ParticleForceOrigin.Axis);
            force.Center = new Vector3(1, 2, 3);
            ParticleEmitterRuntime runtime = Born(Definition(force), position);
            Play(runtime, 3, 15, stepped: true);
            Assert.Equal(position, runtime.GetParticle(0).Position);
            Assert.Equal(Vector3.Zero, runtime.GetParticle(0).Velocity);
        }
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void Orbit_TurnsAQuarterOfATurnInOneSecond_AtAnyCadence(int cadence, bool stepped)
    {
        ParticleEmitterRuntime runtime = Born(Definition(Force(ParticleForceType.Orbit, 90f)), new Vector3(1, 3, 0));
        Play(runtime, cadence, cadence, stepped);
        AssertNear(new Vector3(0, 3, -1), runtime.GetParticle(0).Position, 2e-5f);
        Assert.Equal(Vector3.Zero, runtime.GetParticle(0).Velocity);
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void Orbit_WithARisingCurve_TurnsByTheMeanOfTheCurve(int cadence, bool stepped)
    {
        ForceModule orbit = Force(ParticleForceType.Orbit, 100f);
        orbit.OverLifetime = FloatCurve.FadeIn();
        ParticleEmitterDefinition definition = Definition(orbit);
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2f);
        ParticleEmitterRuntime runtime = Born(definition, new Vector3(1, 0, 0));
        // Three quarters of the life: 100 * 2 s * 0.75² / 2.
        Play(runtime, cadence * 3 / 2, cadence, stepped);
        float played = cadence * 3 / 2 / (float)cadence / 2f;
        float angle = MathHelper.ToRadians(100f * 2f * played * played / 2f);
        AssertNear(new Vector3(MathF.Cos(angle), 0, -MathF.Sin(angle)), runtime.GetParticle(0).Position);
    }

    [Fact]
    public void Orbit_OfALifeOutOfTheStepGrid_KeepsItsSpeed()
    {
        ParticleEmitterDefinition definition = Definition(Force(ParticleForceType.Orbit, 90f));
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(0.3f);
        ParticleEmitterRuntime runtime = Born(definition, new Vector3(1, 0, 0));
        for (int step = 1; step <= 3; step++)
        {
            runtime.Step(15);
            float angle = MathHelper.ToRadians(6f * step);
            AssertNear(new Vector3(MathF.Cos(angle), 0, -MathF.Sin(angle)), runtime.GetParticle(0).Position, 1e-6f);
        }
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void Radial_ReachesTheCentreAndStaysThere(int cadence, bool stepped)
    {
        ForceModule radial = Force(ParticleForceType.Radial, -2f);
        radial.Center = new Vector3(1000, 0, 0);
        ParticleEmitterRuntime runtime = Born(Definition(radial), new Vector3(1000, 0, 1));
        Play(runtime, cadence, cadence, stepped);
        Assert.Equal(radial.Center, runtime.GetParticle(0).Position);
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void AShellConverges_AndStaysAtTheCentre(int cadence, bool stepped)
    {
        ParticleEmitterDefinition definition = Definition(Force(ParticleForceType.Radial, -2f));
        definition.MaxParticles = 64;
        definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        definition.GetOrAddModule<ShapeModule>().Radius = 3f;
        definition.GetOrAddModule<ShapeModule>().EmitFromShell = true;
        var runtime = new ParticleEmitterRuntime(definition, 5u);
        Assert.Equal(64, runtime.Emit(64));
        Play(runtime, cadence, cadence, stepped);
        Assert.All(runtime.Particles, particle => Assert.Equal(1f, particle.Position.Length(), 4));
        Play(runtime, cadence, cadence, stepped);
        Assert.All(runtime.Particles, particle => Assert.Equal(Vector3.Zero, particle.Position));
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void OrbitAndRadial_MakeASpiral_ThatClimbsWithTheStartVelocity(int cadence, bool stepped)
    {
        // The radius grows by 2 m/s for the first half of a life of 2 s, then shrinks as fast.
        ForceModule radial = Force(ParticleForceType.Radial, 2f, ParticleForceOrigin.Axis);
        radial.OverLifetime = new FloatCurve();
        radial.OverLifetime.AddKey(0f, 1f);
        radial.OverLifetime.AddKey(1f, -1f);
        ParticleEmitterDefinition definition = Definition(Force(ParticleForceType.Orbit, 120f), radial);
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2f);
        ParticleEmitterRuntime runtime = Born(definition, new Vector3(1, 0, 0), new Vector3(0, 3, 0));

        foreach (int part in new[] { 1, 2, 3 })
        {
            Play(runtime, cadence / 5 * 2, cadence, stepped);
            float seconds = 0.4f * part;
            Vector3 position = runtime.GetParticle(0).Position;
            float radius = 1f + 2f * (seconds - seconds * seconds / 2f);
            float angle = MathHelper.ToRadians(120f * seconds);
            AssertNear(new Vector3(radius * MathF.Cos(angle), 3f * seconds, -radius * MathF.Sin(angle)), position);
        }
    }

    [Fact]
    public void Strength_IsDrawnOncePerParticle_AfterEveryOtherDraw()
    {
        ParticleEmitterDefinition plain = Definition();
        plain.MaxParticles = 32;
        plain.FindModule<ParticleModule>().Speed = new FloatRange(1f, 3f);
        plain.GetOrAddModule<FlipbookModule>().Columns = plain.GetOrAddModule<FlipbookModule>().Rows = plain.GetOrAddModule<FlipbookModule>().FrameCount = 2;
        plain.GetOrAddModule<FlipbookModule>().Animation = ParticleFlipbookAnimation.SingleRow;
        plain.GetOrAddModule<FlipbookModule>().RowMode = ParticleFlipbookRowMode.Random;
        ParticleEmitterDefinition constant = Definition(Force(ParticleForceType.Orbit, 90f));
        constant.MaxParticles = 32;
        constant.FindModule<ParticleModule>().Speed = plain.FindModule<ParticleModule>().Speed;
        constant.Modules.RemoveAll(static module => module is DrawModule);
        constant.Modules.Add(plain.FindModule<DrawModule>());
        constant.Modules.Add(plain.FindModule<FlipbookModule>());
        var first = new ParticleEmitterRuntime(plain, 3u);
        var second = new ParticleEmitterRuntime(constant, 3u);
        first.Emit(32);
        second.Emit(32);
        Assert.Equal(first.RandomState, second.RandomState);
        Assert.Equal(first.Particles, second.Particles);

        constant.Modules.OfType<ForceModule>().ElementAt(0).Strength = new FloatRange(30f, 90f);
        var drawn = new ParticleEmitterRuntime(constant, 3u);
        drawn.Emit(1);
        Assert.Equal(first.Particles[0], drawn.Particles[0]);
        drawn.Emit(31);
        Assert.NotEqual(first.RandomState, drawn.RandomState);
        for (int index = 0; index < 32; index++)
        {
            drawn.GetParticle(index).Position = new Vector3(1, 0, 0);
            drawn.GetParticle(index).Velocity = Vector3.Zero;
        }
        var angles = new float[32];
        for (int step = 1; step <= 2; step++)
        {
            drawn.Step(15);
            for (int index = 0; index < 32; index++)
            {
                Vector3 position = drawn.GetParticle(index).Position;
                float angle = MathHelper.ToDegrees(MathF.Atan2(-position.Z, position.X)) * 15f / step;
                Assert.InRange(angle, 29.99f, 90.01f);
                Assert.True(step == 1 || MathF.Abs(angles[index] - angle) < 0.01f, "the strength must not change during a life");
                angles[index] = angle;
            }
        }
        Assert.True(angles.Max() - angles.Min() > 30f);
    }

    [Theory]
    [InlineData(ParticleSimulationSpace.Local)]
    [InlineData(ParticleSimulationSpace.World)]
    public void CentreAndAxis_AreInTheAxesOfTheEmitter_AndTheScaleDoesNotTiltTheAxis(ParticleSimulationSpace space)
    {
        ForceModule orbit = Force(ParticleForceType.Orbit, 90f);
        orbit.Center = new Vector3(1, 0, 0);
        orbit.Axis = new Vector3(1, 1, 0);
        ParticleEmitterDefinition definition = Definition(orbit);
        definition.SimulationSpace = space;
        Matrix matrix = Matrix.CreateScale(3f, 1f, 1f) * Matrix.CreateRotationY(MathHelper.PiOver2) * Matrix.CreateTranslation(0, 10, 0);
        bool world = space == ParticleSimulationSpace.World;
        Vector3 center = world ? Vector3.Transform(orbit.Center, matrix) : orbit.Center;
        Vector3 axis = Vector3.Normalize(orbit.Axis);
        axis = world ? Vector3.TransformNormal(axis, Matrix.CreateRotationY(MathHelper.PiOver2)) : axis;
        Vector3 start = center + new Vector3(0.5f, 0.25f, 2f);
        ParticleEmitterRuntime runtime = Born(definition, start);
        runtime.WorldMatrix = matrix;
        Play(runtime, 15, 15, stepped: true);
        AssertNear(center + Vector3.Transform(start - center, Quaternion.CreateFromAxisAngle(axis, MathHelper.PiOver2)), runtime.GetParticle(0).Position, 1e-5f);
    }

    [Fact]
    public void TheEmissionRotationOfAnElement_TurnsTheAxis()
    {
        ForceModule orbit = Force(ParticleForceType.Orbit, 90f);
        ParticleEmitterDefinition definition = Definition(orbit);
        definition.SimulationSpace = ParticleSimulationSpace.World;
        ParticleEmitterRuntime runtime = Born(definition, new Vector3(1, 0, 0));
        runtime.WorldEmissionRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2);
        Play(runtime, 15, 15, stepped: true);
        // The axis is +Z: +X turns to +Y.
        AssertNear(new Vector3(0, 1, 0), runtime.GetParticle(0).Position, 1e-5f);
    }

    [Fact]
    public void AWorldEmitterThatMoves_CarriesTheCentre()
    {
        ParticleEmitterDefinition definition = Definition(Force(ParticleForceType.Orbit, 180f));
        definition.SimulationSpace = ParticleSimulationSpace.World;
        ParticleEmitterRuntime runtime = Born(definition, new Vector3(1, 0, 0));
        runtime.WorldMatrix = Matrix.CreateTranslation(2, 0, 0);
        Play(runtime, 1, 1, stepped: true);
        AssertNear(new Vector3(3, 0, 0), runtime.GetParticle(0).Position, 1e-5f);
    }

    [Fact]
    public void AnOriginShift_ChangesNothingRelativeToTheEmitter()
    {
        ParticleEmitterDefinition definition = Definition(Force(ParticleForceType.Orbit, 90f), Force(ParticleForceType.Attraction, 1f));
        definition.SimulationSpace = ParticleSimulationSpace.World;
        ParticleEmitterRuntime still = Born(definition, new Vector3(1, 0, 0));
        ParticleEmitterRuntime shifted = Born(definition, new Vector3(1, 0, 0));
        var offset = new Vector3(-64, 0, 32);
        Play(still, 15, 15, stepped: true);
        Play(shifted, 7, 15, stepped: true);
        shifted.WorldMatrix = Matrix.CreateTranslation(offset);
        shifted.TranslateWorldSpaceParticles(offset);
        Play(shifted, 8, 15, stepped: true);
        AssertNear(still.GetParticle(0).Position + offset, shifted.GetParticle(0).Position, 1e-4f);
    }

    [Fact]
    public void ARestart_PlaysTheSameParticles_AndAPauseHoldsThem()
    {
        ParticleEmitterDefinition definition = Definition(Force(ParticleForceType.Vortex, 3f), Force(ParticleForceType.Orbit, 90f));
        definition.MaxParticles = 64;
        definition.GetOrAddModule<RateModule>().Rate = 20f;
        definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        definition.Modules.OfType<ForceModule>().ElementAt(1).Strength = new FloatRange(-90f, 90f);
        var runtime = new ParticleEmitterRuntime(definition, 9u);
        runtime.Play();
        Play(runtime, 20, 15, stepped: true);
        Particle[] first = (Particle[])runtime.Particles.Clone();
        runtime.Pause();
        Play(runtime, 5, 15, stepped: true);
        Assert.Equal(first, runtime.Particles);
        runtime.Restart();
        Play(runtime, 20, 15, stepped: true);
        Assert.Equal(first, runtime.Particles);
    }

    [Fact]
    public void AStepWithForces_AllocatesNothing_AndItsCostIsMeasured()
    {
        double plain = Measure(0, out _);
        double four = Measure(4, out long allocated);
        double five = Measure(5, out long allocatedWithDirectional);
        output.WriteLine($"1000 particles, one step: {plain:0.000} ms without a force, {four:0.000} ms with an attraction, a vortex, an orbit and a radial with curves, {five:0.000} ms with a directional force too");
        Assert.Equal(0, allocated);
        Assert.Equal(0, allocatedWithDirectional);

        static double Measure(int forces, out long allocated)
        {
            ParticleEmitterDefinition definition = Definition();
            for (int index = 0; index < forces; index++)
            {
                definition.Modules.Add(TestForces.Of((ParticleForceType)index, force => { force.Strength = new FloatRange(-1f, 1f); force.OverLifetime = FloatCurve.Pulse(); }));
            }
            definition.MaxParticles = 1000;
            definition.SimulationSpace = ParticleSimulationSpace.World;
            definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
            var runtime = new ParticleEmitterRuntime(definition);
            runtime.Emit(1000);
            Play(runtime, 60, 60, stepped: true);
            double best = double.MaxValue;
            long before = AllocationWindow.Start();
            for (int round = 0; round < 20; round++)
            {
                long start = Stopwatch.GetTimestamp();
                for (int step = 0; step < 10; step++)
                {
                    runtime.Step(60);
                }
                best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds / 10d);
            }
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            return best;
        }
    }
}
