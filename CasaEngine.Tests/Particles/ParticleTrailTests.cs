using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The points of the ribbon behind each particle (ADR-0409), before they are drawn.</summary>
public sealed class ParticleTrailTests
{
    /// <summary>One particle that leaves the origin along +Y at the first step.</summary>
    private static ParticleEmitterDefinition Emitter(ParticleTrailModule trail, float speed = 4f, float life = 10f, int particles = 1)
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Comet", Duration = 0.01f, Looping = false, MaxParticles = particles, Trail = trail };
        emitter.GetOrAddModule<RateModule>().Rate = 0f;
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { CountMin = particles, CountMax = particles });
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(life);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(speed);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(0.01f));
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        return emitter;
    }

    private static ParticleTrailModule Trail(float lifetime = 0.5f, int points = 64)
        => new() { LifetimeSeconds = lifetime, MaxPoints = points, Width = 0.4f };

    private static ParticleEmitterRuntime Play(ParticleEmitterDefinition definition, uint seed = 7u)
    {
        var runtime = new ParticleEmitterRuntime(definition, seed) { WorldMatrix = Matrix.Identity };
        runtime.Play();
        return runtime;
    }

    private static void Advance(ParticleEmitterRuntime runtime, int rate, int steps, bool stepped)
    {
        for (int step = 0; step < steps; step++)
        {
            if (stepped)
            {
                runtime.Step(rate);
            }
            else
            {
                runtime.Update(1f / rate);
            }
        }
    }

    private static ParticleRibbon[] Ribbons(ParticleEmitterRuntime runtime)
    {
        var ribbons = new ParticleRibbon[runtime.Trails.Capacity];
        return ribbons[..runtime.Trails.CopyRibbons(runtime.AliveParticleIndices, ribbons)];
    }

    private static RibbonPoint[] Read(ParticleEmitterRuntime runtime, int ribbon = 0)
        => Read(runtime, Ribbons(runtime)[ribbon], runtime.Trails.Time, runtime.Trails.Shift);

    private static RibbonPoint[] Read(ParticleEmitterRuntime runtime, ParticleRibbon ribbon, double time, Vector3 shift)
    {
        var points = new RibbonPoint[runtime.Trails.MaxPoints];
        return points[..runtime.Trails.Read(in ribbon, time, shift, points, out _)];
    }

    private static float Length(RibbonPoint[] points)
    {
        float length = 0f;
        for (int index = 1; index < points.Length; index++)
        {
            length += Vector3.Distance(points[index - 1].Position, points[index].Position);
        }

        return length;
    }

    [Theory]
    [InlineData(15, true)]
    [InlineData(30, true)]
    [InlineData(60, true)]
    [InlineData(15, false)]
    [InlineData(30, false)]
    [InlineData(60, false)]
    public void AStraightRibbon_IsAsLongAsItsLifetime_AtAnyRate(int rate, bool stepped)
    {
        ParticleEmitterRuntime runtime = Play(Emitter(Trail()));
        Advance(runtime, rate, rate, stepped);

        RibbonPoint[] points = Read(runtime);
        Vector3 particle = runtime.Particles[0].Position;
        Assert.Equal(particle, points[0].Position);
        Assert.Equal(0f, points[0].Age);
        Assert.Equal(1f, points[^1].Age);
        Assert.Equal(2f, Length(points), 1e-4f);
        Assert.Equal(2f, Vector3.Distance(particle, points[^1].Position), 1e-4f);
        Assert.All(points, point => Assert.Equal(Vector3.Distance(particle, point.Position) / 2f, point.Age, 1e-4f));
    }

    [Fact]
    public void AYoungRibbon_BeginsWhereItsParticleWasBorn()
    {
        ParticleEmitterRuntime runtime = Play(Emitter(Trail()));
        runtime.Step(60);
        Assert.Single(Read(runtime));
        Advance(runtime, 60, 6, true);

        Assert.Equal(Vector3.Zero, Read(runtime)[^1].Position);
    }

    [Fact]
    public void APoint_IsLeftOnlyAfterTheMinimumDistance()
    {
        ParticleTrailModule trail = Trail();
        trail.MinVertexDistance = 0.3f;
        ParticleEmitterRuntime runtime = Play(Emitter(trail));
        Advance(runtime, 60, 120, true);

        RibbonPoint[] points = Read(runtime);
        // 4/60 m per step: a point every fifth step, 1/3 m apart, between the live head and the cut tail.
        for (int index = 2; index < points.Length - 1; index++)
        {
            Assert.Equal(1f / 3f, Vector3.Distance(points[index - 1].Position, points[index].Position), 1e-4f);
        }
        Assert.InRange(points.Length, 7, 8);
        Assert.Equal(2f, Length(points), 1e-4f);
    }

    [Fact]
    public void AtItsNumberOfPoints_TheRibbonLosesItsOldestOne_AndAllocatesNothing()
    {
        ParticleTrailModule trail = Trail(points: 5);
        trail.Jitter = 0.1f;
        ParticleEmitterRuntime runtime = Play(Emitter(trail));
        Advance(runtime, 60, 30, true);

        long before = AllocationWindow.Start();
        for (int step = 0; step < 100; step++)
        {
            runtime.Step(60);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        RibbonPoint[] points = Read(runtime);
        Assert.InRange(points.Length, 4, 5);
        Assert.True(points[^1].Age < 1f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ARibbonThatDiesWithItsParticle_IsGoneAtOnce(bool stepped)
    {
        ParticleEmitterRuntime runtime = Play(Emitter(Trail(), life: 0.5f));
        Advance(runtime, 60, 40, stepped);

        Assert.Empty(Ribbons(runtime));
        Assert.False(runtime.IsAlive);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ARibbonThatOutlivesItsParticle_ShortensThenDisappears_AndKeepsTheEmitterAlive(bool stepped)
    {
        ParticleTrailModule trail = Trail();
        trail.DieWithParticle = false;
        ParticleEmitterRuntime runtime = Play(Emitter(trail, life: 1f));
        int steps = 0;
        do
        {
            Advance(runtime, 60, 1, stepped);
            steps++;
        }
        while (runtime.AliveCount > 0 && steps < 100);

        Assert.Equal(0, runtime.AliveCount);
        Assert.Equal(ParticlePlaybackState.Stopped, runtime.PlaybackState);
        Vector3 end = Read(runtime)[0].Position;
        float last = Length(Read(runtime));
        for (int step = 1; step < 30; step++)
        {
            Assert.True(runtime.IsAlive);
            Advance(runtime, 60, 1, stepped);
            RibbonPoint[] points = Read(runtime);
            Assert.Equal(end, points[0].Position);
            Assert.Equal(step / 30f, points[0].Age, 1e-3f);
            Assert.True(Length(points) < last);
            last = Length(points);

            runtime.UpdateBounds(Matrix.Identity);
            Assert.True(runtime.HasBounds);
            Assert.All(points, point => Assert.Equal(ContainmentType.Contains, runtime.WorldBounds.Contains(point.Position)));
        }

        Advance(runtime, 60, 1, stepped);
        Assert.False(runtime.IsAlive);
        Assert.Empty(Ribbons(runtime));
        runtime.UpdateBounds(Matrix.Identity);
        Assert.False(runtime.HasBounds);
    }

    [Fact]
    public void TheRibbonOfARestingParticle_RunsOut_ThenStartsAgainFromThere()
    {
        ParticleEmitterRuntime runtime = Play(Emitter(Trail()));
        Advance(runtime, 60, 60, true);
        Vector3 velocity = runtime.Particles[0].Velocity;
        runtime.Particles[0].Velocity = Vector3.Zero;
        Vector3 rest = runtime.Particles[0].Position;
        Advance(runtime, 60, 31, true);
        Assert.Equal(0f, Length(Read(runtime)));

        runtime.Particles[0].Velocity = velocity;
        Advance(runtime, 60, 6, true);
        RibbonPoint[] points = Read(runtime);
        Assert.Equal(0.4f, Length(points), 1e-4f);
        Assert.Equal(rest, points[^1].Position);
    }

    [Fact]
    public void WhenAllRibbonsAreTaken_TheOldestFadingOneGivesItsPlace()
    {
        ParticleTrailModule trail = Trail(lifetime: 5f);
        trail.DieWithParticle = false;
        ParticleEmitterDefinition definition = Emitter(trail, life: 0.1f);
        definition.GetOrAddModule<BurstsModule>().Bursts.Clear();
        ParticleEmitterRuntime runtime = Play(definition);
        for (int birth = 1; birth <= 4; birth++)
        {
            Assert.Equal(1, runtime.Emit(1));
            Assert.Equal(Math.Min(birth, 2), Ribbons(runtime).Length);
            Advance(runtime, 60, 20, true);
            Assert.Equal(0, runtime.AliveCount);
        }

        // The two last ones, the older first.
        ParticleRibbon[] left = Ribbons(runtime);
        Assert.Equal(2, left.Length);
        Assert.Equal(20 / 60.0, left[1].HeadTime - left[0].HeadTime, 1e-6);
        Assert.All(left, ribbon => Assert.Equal(Vector3.Zero, Read(runtime, ribbon, runtime.Trails.Time, Vector3.Zero)[^1].Position));
    }

    [Fact]
    public void ACopyOfARibbon_StaysReadableAfterTheNextStep_EvenWhenItsPlaceIsReused()
    {
        ParticleTrailModule trail = Trail(points: 4);
        ParticleEmitterDefinition definition = Emitter(trail, life: 0.25f);
        definition.Looping = true;
        definition.Duration = 0.25f;
        ParticleEmitterRuntime runtime = Play(definition);
        bool reused = false;
        ParticleRibbon copy = default;
        RibbonPoint[] expected = null;
        double time = 0.0;
        for (int step = 0; step < 60; step++)
        {
            runtime.Step(60);
            if (expected != null)
            {
                Assert.Equal(expected, Read(runtime, copy, time, Vector3.Zero));
            }

            ParticleRibbon now = Ribbons(runtime)[0];
            reused |= expected != null && now.Seed != copy.Seed && now.Slot == copy.Slot;
            copy = now;
            time = runtime.Trails.Time;
            expected = Read(runtime);
        }

        Assert.True(reused);
    }

    [Fact]
    public void AParticleBornFromAnEvent_HasARibbonThatBeginsThere()
    {
        Guid childId = Guid.NewGuid();
        var asset = new ParticleEffectAsset();
        ParticleEmitterDefinition parent = Emitter(null, life: 0.5f);
        parent.SubEmitters.Add(new ParticleSubEmitterRule(ParticleEventKind.Death, childId, 1));
        parent.EmitterId = Guid.NewGuid();
        ParticleEmitterDefinition child = Emitter(Trail(), speed: 2f);
        child.EmitterId = childId;
        child.GetOrAddModule<BurstsModule>().Bursts.Clear();
        asset.Emitters.Add(parent);
        asset.Emitters.Add(child);
        var instance = new ParticleRuntimeInstance(asset);
        instance.Play();
        Vector3 impact = default;
        while (instance.Emitters[1].AliveCount == 0)
        {
            impact = instance.Emitters[0].AliveCount > 0 ? instance.Emitters[0].Particles[0].Position : impact;
            instance.Step(60);
        }

        Assert.NotEqual(Vector3.Zero, impact);
        for (int step = 0; step < 6; step++)
        {
            instance.Step(60);
        }
        RibbonPoint[] points = Read(instance.Emitters[1]);
        Assert.Equal(impact, points[^1].Position);
        Assert.Equal(0.2f, Length(points), 1e-4f);
    }

    [Fact]
    public void TheModule_ChangesNothingOfTheParticles()
    {
        ParticleTrailModule trail = Trail();
        trail.Jitter = 0.2f;
        ParticleEmitterDefinition with = Emitter(trail, life: 0.4f, particles: 8);
        ParticleEmitterDefinition without = Emitter(null, life: 0.4f, particles: 8);
        foreach (ParticleEmitterDefinition definition in new[] { with, without })
        {
            definition.Looping = true;
            definition.Duration = 0.5f;
            definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        }

        ParticleEmitterRuntime first = Play(with);
        ParticleEmitterRuntime second = Play(without);
        for (int step = 0; step < 120; step++)
        {
            Assert.Equal(second.Step(60), first.Step(60));
            Assert.Equal(second.RandomState, first.RandomState);
            Assert.Equal(second.AliveParticleIndices.ToArray(), first.AliveParticleIndices.ToArray());
            Assert.Equal(second.Particles.Select(particle => particle.Position), first.Particles.Select(particle => particle.Position));
        }
    }

    [Fact]
    public void AReplay_GivesTheSameJitteredRibbon_AndANewPointDoesNotMoveTheOthers()
    {
        ParticleTrailModule trail = Trail();
        trail.Jitter = 0.2f;
        ParticleEmitterRuntime runtime = Play(Emitter(trail));
        Advance(runtime, 60, 40, true);
        RibbonPoint[] first = Read(runtime);
        Assert.Equal(0f, first[0].Offset);
        Assert.Contains(first, point => MathF.Abs(point.Offset) > 0.05f);
        Assert.All(first, point => Assert.InRange(point.Offset, -0.2f, 0.2f));

        runtime.Step(60);
        Dictionary<Vector3, float> later = Read(runtime).ToDictionary(point => point.Position, point => point.Offset);
        // Neither the head, which had no offset, nor the cut tail are points that were left.
        Assert.All(first[1..^2], point => Assert.Equal(point.Offset, later[point.Position]));

        runtime.Restart();
        Advance(runtime, 60, 40, true);
        Assert.Equal(first, Read(runtime));
    }

    [Fact]
    public void TheJitter_IsDrawnAgainAtItsInterval()
    {
        ParticleTrailModule trail = Trail(lifetime: 5f);
        trail.Jitter = 0.2f;
        trail.JitterIntervalSeconds = 0.1f;
        ParticleEmitterRuntime runtime = Play(Emitter(trail));
        Advance(runtime, 60, 10, true);
        int changes = 0;
        for (int step = 0; step < 12; step++)
        {
            float before = Read(runtime)[^1].Offset;
            runtime.Step(60);
            changes += Read(runtime)[^1].Offset != before ? 1 : 0;
        }

        Assert.Equal(2, changes);
    }

    [Theory]
    [InlineData(ParticleSimulationSpace.World)]
    [InlineData(ParticleSimulationSpace.Local)]
    public void AChangeOfOrigin_MovesThePointsOfAWorldRibbon_AndLeavesAnOlderCopyWhereItWas(ParticleSimulationSpace space)
    {
        ParticleEmitterDefinition definition = Emitter(Trail());
        definition.SimulationSpace = space;
        ParticleEmitterRuntime runtime = Play(definition);
        Advance(runtime, 60, 20, true);
        RibbonPoint[] before = Read(runtime);
        ParticleRibbon copy = Ribbons(runtime)[0];
        var offset = new Vector3(128f, 0f, -64f);
        runtime.TranslateWorldSpaceParticles(offset);

        Vector3 expected = space == ParticleSimulationSpace.World ? offset : Vector3.Zero;
        RibbonPoint[] after = Read(runtime);
        Assert.Equal(before.Length, after.Length);
        RibbonPoint[] older = Read(runtime, copy, runtime.Trails.Time, Vector3.Zero);
        for (int index = 0; index < before.Length; index++)
        {
            Assert.Equal(0f, Vector3.Distance(before[index].Position + expected, after[index].Position), 1e-4f);
            Assert.Equal(0f, Vector3.Distance(before[index].Position, older[index].Position), 1e-4f);
        }
    }

    [Fact]
    public void TheBounds_HoldTheWidthTheJitterAndTheEmitterOfALocalRibbon()
    {
        ParticleTrailModule trail = Trail();
        trail.Jitter = 0.3f;
        ParticleEmitterDefinition definition = Emitter(trail);
        definition.SimulationSpace = ParticleSimulationSpace.Local;
        ParticleEmitterRuntime runtime = Play(definition);
        Advance(runtime, 60, 20, true);
        Matrix world = Matrix.CreateTranslation(0f, 10f, 0f);
        runtime.UpdateBounds(world);

        RibbonPoint[] points = Read(runtime);
        foreach (RibbonPoint point in points)
        {
            Vector3 position = Vector3.Transform(point.Position, world);
            Assert.Equal(ContainmentType.Contains, runtime.WorldBounds.Contains(position + Vector3.Up * 0.49f));
            Assert.Equal(ContainmentType.Contains, runtime.LocalBounds.Contains(point.Position - Vector3.Up * 0.49f));
        }
    }
}
