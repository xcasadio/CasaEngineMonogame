using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The exact step laws of a particle emitter played by whole steps of a game-driven clock (ADR-0351, P9).</summary>
public class ParticleStepPlaybackTests
{
    private const int Cadence = 15;

    [Fact]
    public void StepExact_Rate15Over14Steps_OneBirthPerStep()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 15.0f, duration: 14.0f / 15.0f, lifetime: 100.0f);
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        for (int step = 0; step < 14; step++)
        {
            Assert.Equal(1, emitter.Step(Cadence));
            Assert.Equal(step + 1, emitter.AliveCount);
            Assert.Equal(step, emitter.StepIndex);
        }

        Assert.Equal(14, emitter.AliveCount);
        Assert.Equal(ParticlePlaybackState.Playing, emitter.PlaybackState);

        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(14, emitter.AliveCount);
        Assert.Equal(ParticlePlaybackState.Stopped, emitter.PlaybackState);
        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(14, emitter.AliveCount);
    }

    [Fact]
    public void StepExact_Lifetime8Steps_DiesAfterEightSteps()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 5.0f, lifetime: 8.0f / 15.0f);
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 1, CountMax = 1 });
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        Assert.Equal(1, emitter.Step(Cadence));
        for (int age = 0; age <= 7; age++)
        {
            Assert.Equal(1, emitter.AliveCount);
            Assert.Equal(age, emitter.Particles[emitter.AliveParticleIndices[0]].AgeSteps);
            emitter.Step(Cadence);
        }

        Assert.Equal(0, emitter.AliveCount);
        Assert.Equal(1, emitter.LastKilledCount);
    }

    [Fact]
    public void StepExact_Flipbook7_5Fps_FramesOverNineSteps()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 5.0f, lifetime: 9.0f / 15.0f);
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 1, CountMax = 1 });
        definition.GetOrAddModule<FlipbookModule>().Columns = 5;
        definition.GetOrAddModule<FlipbookModule>().Rows = 1;
        definition.GetOrAddModule<FlipbookModule>().FrameCount = 5;
        definition.GetOrAddModule<FlipbookModule>().FramesPerSecond = 7.5f;
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();
        int[] expected = { 0, 0, 1, 1, 2, 2, 3, 3, 4 };

        for (int step = 0; step < expected.Length; step++)
        {
            emitter.Step(Cadence);
            Assert.Equal(1, emitter.AliveCount);
            Assert.Equal(expected[step], emitter.Particles[emitter.AliveParticleIndices[0]].FlipbookFrame);
        }

        emitter.Step(Cadence);
        Assert.Equal(0, emitter.AliveCount);
    }

    [Fact]
    public void StepExact_BurstAtZero_BornAtStepZero()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 5.0f, lifetime: 9.0f / 15.0f);
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 1, CountMax = 1 });
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        Assert.Equal(1, emitter.Step(Cadence));
        Assert.Equal(1, emitter.AliveCount);
        Assert.Equal(0, emitter.Particles[emitter.AliveParticleIndices[0]].AgeSteps);

        for (int step = 1; step < 9; step++)
        {
            Assert.Equal(0, emitter.Step(Cadence));
            Assert.Equal(1, emitter.AliveCount);
        }

        emitter.Step(Cadence);
        Assert.Equal(0, emitter.AliveCount);
    }

    [Fact]
    public void StepExact_BurstAtLaterTime_LeavesAtTheRoundedStep()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 5.0f, lifetime: 100.0f);
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 4.0f / 15.0f, CountMin = 3, CountMax = 3 });
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        for (int step = 0; step < 4; step++)
        {
            Assert.Equal(0, emitter.Step(Cadence));
        }

        Assert.Equal(3, emitter.Step(Cadence));
        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(3, emitter.AliveCount);
    }

    [Fact]
    public void StepExact_NonLooping_DurationOffTheGrid_BurstAtTheDurationLeavesAtItsRoundedStep()
    {
        // 0.1 s at 15 steps per second is 1.5 steps: the burst at 0.1 s rounds to step 2, past the step the emitter stops at.
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 0.1f, lifetime: 100.0f);
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.1f, CountMin = 2, CountMax = 2 });
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(ParticlePlaybackState.Playing, emitter.PlaybackState);
        Assert.Equal(2, emitter.Step(Cadence));
        Assert.Equal(ParticlePlaybackState.Stopped, emitter.PlaybackState);
        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(2, emitter.AliveCount);
    }

    [Fact]
    public void StepExact_NonLooping_DurationOffTheGrid_BurstRoundedDownLeavesBeforeTheStop()
    {
        // 1.4 steps: the burst at the duration rounds to step 1, and the emitter stops at step 2.
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 1.4f / 15.0f, lifetime: 100.0f);
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 1.4f / 15.0f, CountMin = 1, CountMax = 1 });
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(1, emitter.Step(Cadence));
        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(ParticlePlaybackState.Stopped, emitter.PlaybackState);
        Assert.Equal(1, emitter.AliveCount);
    }

    [Fact]
    public void StepExact_Looping_DurationOffTheGrid_BurstBeforeTheEndStillLeavesOncePerCycle()
    {
        // 14.4 steps make a cycle of 14 steps; a burst at step 13.6 rounds to 14, the first step of the next cycle,
        // so it leaves at the last step of its own cycle instead of being dropped.
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 14.4f / 15.0f, lifetime: 0.1f);
        definition.Looping = true;
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 13.6f / 15.0f, CountMin = 1, CountMax = 1 });
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        int[] born = new int[28];
        for (int step = 0; step < born.Length; step++)
        {
            born[step] = emitter.Step(Cadence);
        }

        for (int step = 0; step < born.Length; step++)
        {
            Assert.Equal(step == 13 || step == 27 ? 1 : 0, born[step]);
        }
    }

    [Fact]
    public void StepExact_Looping_DurationBurstAndNextCycleZeroBurstFireOnDifferentSteps()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 4.0f / Cadence, lifetime: 100.0f);
        definition.Looping = true;
        definition.StartDelay = 1.0f / Cadence;
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 1, CountMax = 1 });
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = definition.Duration, CountMin = 2, CountMax = 2 });
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        int[] expectedBirths = { 0, 1, 0, 0, 2, 1, 0, 0, 2, 1 };
        foreach (int expected in expectedBirths)
        {
            Assert.Equal(expected, emitter.Step(Cadence));
        }
    }

    [Fact]
    public void StepExact_FractionalRate_FollowsTheFloorLaw()
    {
        // 10 per second at 15 steps per second: floor((k + 1) * 10 / 15) - floor(k * 10 / 15).
        ParticleEmitterDefinition definition = CreateDefinition(rate: 10.0f, duration: 1.0f, lifetime: 100.0f);
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        int total = 0;
        for (int step = 0; step < 15; step++)
        {
            int expected = (int)Math.Floor((step + 1) * 10.0 / 15.0) - (int)Math.Floor(step * 10.0 / 15.0);
            int born = emitter.Step(Cadence);
            Assert.Equal(expected, born);
            total += born;
        }

        Assert.Equal(10, total);
    }

    [Fact]
    public void StepExact_StartDelay_ShiftsTheEmissionByWholeSteps()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 15.0f, duration: 5.0f, lifetime: 100.0f);
        definition.StartDelay = 3.0f / 15.0f;
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(1, emitter.Step(Cadence));
    }

    [Fact]
    public void StepExact_Looping_KeepsEmittingAndRepeatsBursts()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 4.0f / 15.0f, lifetime: 2.0f / 15.0f);
        definition.Looping = true;
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 1, CountMax = 1 });
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        int[] born = new int[10];
        for (int step = 0; step < born.Length; step++)
        {
            born[step] = emitter.Step(Cadence);
        }

        Assert.Equal(new[] { 1, 0, 0, 0, 1, 0, 0, 0, 1, 0 }, born);
        Assert.Equal(ParticlePlaybackState.Playing, emitter.PlaybackState);
    }

    [Fact]
    public void Step_PausedEmitter_DoesNotAdvance()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 15.0f, duration: 5.0f, lifetime: 100.0f);
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();
        emitter.Step(Cadence);
        emitter.Pause();

        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(1, emitter.AliveCount);
        Assert.Equal(0, emitter.StepIndex);

        emitter.Play();
        Assert.Equal(1, emitter.Step(Cadence));
        Assert.Equal(1, emitter.StepIndex);
    }

    [Fact]
    public void Step_StoppedEmitter_StillAgesTheParticlesThatAreAlive()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 5.0f, lifetime: 3.0f / 15.0f);
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 2, CountMax = 2 });
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();
        emitter.Step(Cadence);
        emitter.Stop(clearParticles: false);

        Assert.Equal(0, emitter.Step(Cadence));
        Assert.Equal(2, emitter.AliveCount);
        emitter.Step(Cadence);
        Assert.Equal(2, emitter.AliveCount);
        emitter.Step(Cadence);
        Assert.Equal(0, emitter.AliveCount);
    }

    [Fact]
    public void Step_IgnoresTheSimulationSpeed()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 15.0f, duration: 5.0f, lifetime: 100.0f);
        var emitter = new ParticleEmitterRuntime(definition) { SimulationSpeed = 7.0f };
        emitter.Play();

        for (int step = 0; step < 5; step++)
        {
            Assert.Equal(1, emitter.Step(Cadence));
        }
    }

    [Fact]
    public void Step_ParticlesMoveByOneStepOfTimePerStep()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 5.0f, lifetime: 100.0f);
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 1, CountMax = 1 });
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(3.0f);
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();
        emitter.Step(Cadence);
        Vector3 start = emitter.Particles[emitter.AliveParticleIndices[0]].Position;

        for (int step = 0; step < Cadence; step++)
        {
            emitter.Step(Cadence);
        }

        Vector3 end = emitter.Particles[emitter.AliveParticleIndices[0]].Position;
        Assert.Equal(3.0f, Vector3.Distance(start, end), 3);
    }

    [Fact]
    public void Step_SameSeed_SameParticles_DifferentSeed_DifferentParticles()
    {
        Vector3 first = RunAndReadFirstParticle(seed: 5u);
        Vector3 second = RunAndReadFirstParticle(seed: 5u);
        Vector3 other = RunAndReadFirstParticle(seed: 99u);

        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
    }

    [Fact]
    public void Step_RejectsANonPositiveCadence()
    {
        var emitter = new ParticleEmitterRuntime(CreateDefinition(rate: 1.0f, duration: 1.0f, lifetime: 1.0f));
        emitter.Play();

        Assert.Throws<ArgumentOutOfRangeException>(() => emitter.Step(0));
    }

    [Fact]
    public void Step_AllocatesNothing()
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 30.0f, duration: 5.0f, lifetime: 0.4f);
        definition.Looping = true;
        definition.GetOrAddModule<FlipbookModule>().Columns = 4;
        definition.GetOrAddModule<FlipbookModule>().Rows = 1;
        definition.GetOrAddModule<FlipbookModule>().FrameCount = 4;
        definition.GetOrAddModule<FlipbookModule>().FramesPerSecond = 7.5f;
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.2f, CountMin = 1, CountMax = 3 });
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(definition);
        var instance = new ParticleRuntimeInstance(asset);
        instance.Play();
        for (int step = 0; step < 40; step++)
        {
            instance.Step(Cadence);
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            instance.Step(Cadence);
        }

        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0L, after - before);
        Assert.True(instance.AliveCount > 0);
    }

    [Fact]
    public void Instance_Step_AdvancesEveryEmitter()
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(CreateDefinition(rate: 15.0f, duration: 5.0f, lifetime: 100.0f));
        asset.Emitters.Add(CreateDefinition(rate: 30.0f, duration: 5.0f, lifetime: 100.0f));
        var instance = new ParticleRuntimeInstance(asset);
        instance.Play();

        int born = instance.Step(Cadence);

        Assert.Equal(3, born);
        Assert.Equal(3, instance.AliveCount);
        Assert.Equal(3, instance.Metrics.LastEmittedCount);
    }

    private static Vector3 RunAndReadFirstParticle(uint seed)
    {
        ParticleEmitterDefinition definition = CreateDefinition(rate: 15.0f, duration: 5.0f, lifetime: 100.0f);
        definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        definition.GetOrAddModule<ShapeModule>().Radius = 2.0f;
        definition.FindModule<ParticleModule>().Speed = new FloatRange(1.0f, 4.0f);
        var asset = new ParticleEffectAsset { Seed = seed };
        asset.Emitters.Add(definition);
        var instance = new ParticleRuntimeInstance(asset, asset.Seed);
        instance.Play();
        for (int step = 0; step < 10; step++)
        {
            instance.Step(Cadence);
        }

        ParticleEmitterRuntime emitter = instance.Emitters[0];
        return emitter.Particles[emitter.AliveParticleIndices[0]].Position;
    }

    [Fact]
    public void StepExact_DampingPerAxis_PositionIsTheGeometricSumAndTheVerticalSpeedIsKept()
    {
        // k = -15 * ln(7/8): at 15 steps per second each step multiplies the damped axes by exactly 7/8.
        float k = -Cadence * MathF.Log(7.0f / 8.0f);
        Vector3 v0 = new(1.5f, 0.75f, -1.2f);
        ParticleEmitterDefinition definition = CreateDefinition(rate: 0.0f, duration: 5.0f, lifetime: 100.0f);
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 1, CountMax = 1 });
        definition.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(v0);
        definition.GetOrAddModule<DampingModule>().Damping = new Vector3(k, 0.0f, k);
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();

        emitter.Step(Cadence);
        Assert.Equal(Vector3.Zero, emitter.Particles[emitter.AliveParticleIndices[0]].Position);

        double sum = 0.0;
        for (int step = 1; step <= 40; step++)
        {
            emitter.Step(Cadence);
            sum += Math.Pow(7.0 / 8.0, step - 1) / Cadence;
            Particle particle = emitter.Particles[emitter.AliveParticleIndices[0]];

            Assert.Equal(step, particle.AgeSteps);
            Assert.Equal(v0.X * sum, particle.Position.X, 1e-5);
            Assert.Equal(v0.Z * sum, particle.Position.Z, 1e-5);
            Assert.Equal(v0.Y * step / Cadence, particle.Position.Y, 1e-5);
            Assert.Equal(v0.Y, particle.Velocity.Y);
            Assert.Equal(v0.X * Math.Pow(7.0 / 8.0, step), particle.Velocity.X, 1e-5);
        }
    }

    [Fact]
    public void StepExact_DampingZero_ChangesNothing()
    {
        ParticleEmitterDefinition plain = CreateDefinition(rate: 0.0f, duration: 5.0f, lifetime: 100.0f);
        ParticleEmitterDefinition zero = CreateDefinition(rate: 0.0f, duration: 5.0f, lifetime: 100.0f);
        foreach (ParticleEmitterDefinition definition in new[] { plain, zero })
        {
            definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 1, CountMax = 1 });
            definition.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(1.0f, 2.0f, 3.0f));
        }

        zero.GetOrAddModule<DampingModule>().Damping = Vector3.Zero;
        var a = new ParticleEmitterRuntime(plain);
        var b = new ParticleEmitterRuntime(zero);
        a.Play();
        b.Play();

        for (int step = 0; step < 30; step++)
        {
            a.Step(Cadence);
            b.Step(Cadence);
        }

        Assert.Equal(a.Particles[a.AliveParticleIndices[0]].Position, b.Particles[b.AliveParticleIndices[0]].Position);
        Assert.Equal(new Vector3(1.0f, 2.0f, 3.0f), b.Particles[b.AliveParticleIndices[0]].Velocity);
    }

    private static ParticleEmitterDefinition CreateDefinition(float rate, float duration, float lifetime)
    {
        var definition = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Duration = duration,
            Looping = false,
            MaxParticles = 256,
        };

        definition.GetOrAddModule<RateModule>().Rate = rate;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(lifetime);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        definition.FindModule<ParticleModule>().Rotation = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.White);
        definition.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Constant(Color.White);
        return definition;
    }
}
