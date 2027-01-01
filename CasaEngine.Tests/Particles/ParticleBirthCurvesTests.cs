using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Effects;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>A particle is born with the values its curves give at the age 0, not with its start values alone (ADR-0460).</summary>
public sealed class ParticleBirthCurvesTests
{
    private const int Rate = 4;
    private const float Life = 2f;

    public static TheoryData<string, string, ParticleSimulationSpace> Births()
    {
        var data = new TheoryData<string, string, ParticleSimulationSpace>();
        foreach (string curve in new[] { "size", "color", "intensity", "alpha", "all" })
        {
            foreach (string route in new[] { "step rate", "step burst", "emit", "update emission", "step event", "update event" })
            {
                data.Add(curve, route, ParticleSimulationSpace.World);
                if (!route.EndsWith("event", StringComparison.Ordinal))
                {
                    // The target of an event is always in world space.
                    data.Add(curve, route, ParticleSimulationSpace.Local);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Births))]
    public void AParticleIsBorn_WithItsCurvesAtTheAgeZero(string curve, string route, ParticleSimulationSpace space)
    {
        ParticleEmitterDefinition definition = Emitter(curve, space);
        ParticleRuntimeInstance instance = Instance(definition, route);
        ParticleEmitterRuntime emitter = instance.Emitters[^1];
        int born = 0;
        for (int step = 0; step < 6; step++)
        {
            Advance(instance, route);
            foreach (int index in emitter.AliveParticleIndices)
            {
                ref Particle particle = ref emitter.GetParticle(index);
                born += particle.Age == 0f ? 1 : 0;
                AssertCurves(definition, in particle, particle.Age / particle.Lifetime);
            }
        }

        Assert.True(born >= 2, $"{born} births seen");
    }

    // Where the curves are flat at the start of the life, the birth and the next update give the same values, to the bit.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheBirthAndTheUpdate_GiveTheSameValues_OnAFlatStart(bool stepped)
    {
        ParticleEmitterDefinition definition = Emitter("none", ParticleSimulationSpace.Local);
        definition.GetOrAddModule<SizeOverLifeModule>().Curve = Curve((0f, 0.3f), (0.5f, 0.3f), (1f, 2f));
        definition.GetOrAddModule<AlphaOverLifeModule>().Curve = Curve((0f, 0.7f), (0.5f, 0.7f), (1f, 0f));
        definition.GetOrAddModule<ColorOverLifeModule>().Gradient = Gradient((0f, new Color(130, 77, 211), 1.7f), (0.5f, new Color(130, 77, 211), 1.7f), (1f, Color.Red, 0f));
        var instance = new ParticleRuntimeInstance(Asset(definition), 7u);
        instance.Emit(5);
        Particle[] born = Alive(instance.Emitters[0]);
        if (stepped)
        {
            instance.Step(Rate);
        }
        else
        {
            instance.Update(1f / Rate);
        }

        Particle[] updated = Alive(instance.Emitters[0]);
        Assert.Equal(5, updated.Length);
        for (int index = 0; index < born.Length; index++)
        {
            Assert.True(updated[index].Age > 0f);
            Assert.Equal(updated[index].Size, born[index].Size);
            Assert.Equal(updated[index].Color, born[index].Color);
            Assert.Equal(updated[index].ColorIntensity, born[index].ColorIntensity);
            Assert.Equal(updated[index].Alpha, born[index].Alpha);
        }
    }

    // The continuous playback ages a particle in the update it is born in: it never showed the start values.
    [Fact]
    public void TheContinuousPlayback_ShowsAParticleAtTheAgeOfItsFirstUpdate()
    {
        ParticleEmitterDefinition definition = Emitter("all", ParticleSimulationSpace.Local);
        definition.GetOrAddModule<RateModule>().Rate = 12f;
        var instance = new ParticleRuntimeInstance(Asset(definition), 7u);
        instance.Play();
        instance.Update(0.25f);
        Particle[] particles = Alive(instance.Emitters[0]);
        Assert.Equal(3, particles.Length);
        Assert.All(particles, particle =>
        {
            Assert.Equal(0.25f, particle.Age);
            AssertCurves(definition, in particle, 0.25f / Life);
        });
    }

    [Fact]
    public void WithoutACurve_AParticleIsBornWithItsStartValues_ToTheBit()
    {
        ParticleEmitterDefinition definition = Emitter("none", ParticleSimulationSpace.Local);
        var instance = new ParticleRuntimeInstance(Asset(definition), 7u);
        instance.Emit(20);
        Color start = definition.FindModule<ParticleModule>().StartColor.Evaluate(0f);
        Assert.All(Alive(instance.Emitters[0]), particle =>
        {
            Assert.Equal(particle.StartSize, particle.Size);
            Assert.Equal(start, particle.Color);
            Assert.Equal(start.A / 255f, particle.Alpha);
            Assert.Equal(3f, particle.ColorIntensity);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheCurves_LeaveTheRandomSequenceAsItWas(bool stepped)
    {
        ParticleRuntimeInstance plain = Play("none");
        ParticleRuntimeInstance curved = Play("all");
        Assert.Equal(plain.Emitters[0].RandomState, curved.Emitters[0].RandomState);
        Particle[] first = Alive(plain.Emitters[0]);
        Particle[] second = Alive(curved.Emitters[0]);
        Assert.Equal(first.Length, second.Length);
        for (int index = 0; index < first.Length; index++)
        {
            Assert.Equal(first[index].Position, second[index].Position);
            Assert.Equal(first[index].Velocity, second[index].Velocity);
            Assert.Equal(first[index].StartSize, second[index].StartSize);
            Assert.Equal(first[index].Rotation, second[index].Rotation);
            Assert.Equal(first[index].FlipX, second[index].FlipX);
        }

        ParticleRuntimeInstance Play(string curve)
        {
            ParticleEmitterDefinition definition = Emitter(curve, ParticleSimulationSpace.World);
            definition.GetOrAddModule<RateModule>().Rate = 12f;
            definition.FindModule<ParticleModule>().Rotation = new FloatRange(0f, 360f);
            definition.GetOrAddModule<FlipModule>().XProbability = 0.5f;
            var instance = new ParticleRuntimeInstance(Asset(definition), 7u);
            instance.Play();
            for (int step = 0; step < 20; step++)
            {
                _ = stepped ? instance.Step(Rate) : instance.Update(1f / Rate);
            }

            Assert.True(instance.AliveCount > 10);
            return instance;
        }
    }

    [Fact]
    public void BirthsWithCurves_AllocateNothing()
    {
        ParticleEmitterDefinition definition = Emitter("all", ParticleSimulationSpace.Local);
        definition.GetOrAddModule<RateModule>().Rate = 12f;
        definition.Modules.Add(new RibbonModule { LifetimeSeconds = 0.5f, MaxPoints = 8, Width = 0.1f });
        var instance = new ParticleRuntimeInstance(Asset(definition), 7u);
        instance.Play();
        for (int step = 0; step < 64; step++)
        {
            instance.Step(Rate);
        }

        int born = 0;
        long before = AllocationWindow.Start();
        for (int step = 0; step < 64; step++)
        {
            born += instance.Step(Rate);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(3 * 64, born);
    }

    // The box, the packet and the ribbon read the values of the particle: they are those of its curves from its birth on.
    [Theory]
    [InlineData(1f, 0f, 4f)]
    [InlineData(1f, 4f, 0f)]
    [InlineData(0f, 1f, 4f)]
    public void TheBoxAndTheQuad_HaveTheSizeOfTheCurve_FromTheBirthOn(float startSize, float first, float last)
    {
        ParticleEmitterDefinition definition = Emitter("none", ParticleSimulationSpace.Local);
        definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Point;
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(startSize));
        definition.GetOrAddModule<SizeOverLifeModule>().Curve = Curve((0f, first), (1f, last));
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { CountMin = 1, CountMax = 1 });
        var instance = new ParticleRuntimeInstance(Asset(definition), 7u) { WorldMatrix = Matrix.CreateTranslation(10f, 20f, 30f) };
        instance.Play();
        var packets = new List<ParticleRenderPacket>();
        for (int step = 0; step < 8; step++)
        {
            instance.Step(Rate);
            float size = startSize * MathHelper.Lerp(first, last, step / 8f);
            Assert.True(instance.HasBounds, $"step {step}");
            AssertNear(new Vector3(10f, 20f, 30f) - new Vector3(size / 2f), instance.Bounds.Min);
            AssertNear(new Vector3(10f, 20f, 30f) + new Vector3(size / 2f), instance.Bounds.Max);
            ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, packets);
            Assert.Equal(size, Assert.Single(packets).Size.X, 5);
        }
    }

    [Fact]
    public void TheRibbon_HasTheColourOfItsParticle_FromTheBirthOn()
    {
        ParticleEmitterDefinition definition = Emitter("all", ParticleSimulationSpace.Local);
        definition.GetOrAddModule<RateModule>().Rate = 4f;
        definition.Modules.Add(new RibbonModule { LifetimeSeconds = 1f, MaxPoints = 8, Width = 0.1f });
        var instance = new ParticleRuntimeInstance(Asset(definition), 7u);
        instance.Play();
        for (int step = 0; step < 4; step++)
        {
            instance.Step(Rate);
            ParticleEmitterRuntime emitter = instance.Emitters[0];
            ParticleRibbons ribbons = emitter.Trails.GetRibbons(emitter.AliveParticleIndices);
            Assert.Equal(step + 1, ribbons.Items.Length);
            for (int index = 0; index < ribbons.Items.Length; index++)
            {
                Particle particle = Alive(emitter)[index];
                float life = particle.Age / particle.Lifetime;
                Color color = Multiply(definition.FindModule<ParticleModule>().StartColor.Evaluate(0f), definition.GetOrAddModule<ColorOverLifeModule>().Gradient.Evaluate(life));
                Assert.Equal(color, ribbons.Items[index].Color);
                Assert.Equal(color.A / 255f * definition.GetOrAddModule<AlphaOverLifeModule>().Curve.Evaluate(life), ribbons.Items[index].Alpha);
                Assert.Equal(3f * definition.GetOrAddModule<ColorOverLifeModule>().Gradient.EvaluateIntensity(life), ribbons.Items[index].Intensity);
            }
        }
    }

    // What an update integrates (rotation, velocity, forces) has nothing to add at the age 0; what it reads from a curve is read at 0.
    [Fact]
    public void TheOtherModules_AreAlreadyAtTheAgeZero()
    {
        ParticleEmitterDefinition definition = Emitter("none", ParticleSimulationSpace.Local);
        definition.FindModule<ParticleModule>().Rotation = FloatRange.Constant(30f);
        definition.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(90f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(2f);
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = Curve((0f, 0.5f), (1f, 0f));
        definition.FindModule<DrawModule>().RenderMode = ParticleRenderMode.StretchedBillboard;
        definition.GetOrAddModule<FlipbookModule>().Columns = 4;
        definition.GetOrAddModule<FlipbookModule>().FrameCount = 4;
        definition.GetOrAddModule<FlipbookModule>().FrameOverLifetime = Curve((0f, 0.5f), (1f, 1f));
        var emitter = new ParticleEmitterRuntime(definition, 7u);
        emitter.Emit(1);
        int index = emitter.AliveParticleIndices[0];
        Particle particle = emitter.GetParticle(index);
        Assert.Equal(2, particle.FlipbookFrame);
        Assert.Equal(MathHelper.ToRadians(30f), particle.Rotation);
        AssertNear(particle.InitialVelocity, particle.Velocity);
        AssertNear(particle.Velocity * 0.5f, emitter.Headings[index].Velocity);
    }

    private static ParticleEffectAsset Asset(params ParticleEmitterDefinition[] emitters)
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.AddRange(emitters);
        Assert.Empty(asset.Validate());
        return asset;
    }

    private static ParticleEmitterDefinition Emitter(string curve, ParticleSimulationSpace space)
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, EmitterId = Guid.NewGuid(), Name = "Curved", Duration = 100f, MaxParticles = 64 };
        emitter.GetOrAddModule<RateModule>().Rate = 0f;
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        emitter.GetOrAddModule<ShapeModule>().Radius = 1f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(Life);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(1f, 3f);
        emitter.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(1f, 2f), new Vector2(3f, 4f));
        emitter.FindModule<ParticleModule>().StartColor = Gradient((0f, new Color(200, 100, 50), 3f), (1f, Color.Black, 9f));
        emitter.FindModule<ParticleModule>().StartColor.AddAlphaKey(0f, 0.8f);
        emitter.SimulationSpace = space;
        bool all = curve == "all";
        if (all || curve == "size")
        {
            emitter.GetOrAddModule<SizeOverLifeModule>().Curve = Curve((0f, 0.25f), (1f, 1.25f));
        }

        if (all || curve == "alpha")
        {
            emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = Curve((0f, 0.5f), (1f, 1f));
        }

        if (all || curve is "color" or "intensity")
        {
            float intensity = curve == "color" ? 1f : 2f;
            Color color = curve == "intensity" ? Color.White : new Color(128, 255, 64);
            emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = Gradient((0f, color, intensity), (1f, Color.White, 1f));
            emitter.GetOrAddModule<ColorOverLifeModule>().Gradient.AddAlphaKey(0f, curve == "intensity" ? 1f : 0.5f);
            emitter.GetOrAddModule<ColorOverLifeModule>().Gradient.AddAlphaKey(1f, 1f);
        }

        return emitter;
    }

    private static ParticleRuntimeInstance Instance(ParticleEmitterDefinition definition, string route)
    {
        ParticleEffectAsset asset;
        if (route.EndsWith("event", StringComparison.Ordinal))
        {
            ParticleEmitterDefinition source = Emitter("none", ParticleSimulationSpace.World);
            source.GetOrAddModule<RateModule>().Rate = Rate;
            source.SubEmitters.Add(new(ParticleEventKind.Birth, definition.EmitterId, 2));
            asset = Asset(source, definition);
        }
        else
        {
            if (route is "step rate" or "update emission")
            {
                definition.GetOrAddModule<RateModule>().Rate = 2 * Rate;
            }
            else if (route == "step burst")
            {
                definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.5f, CountMin = 3, CountMax = 3 });
            }

            asset = Asset(definition);
        }

        var instance = new ParticleRuntimeInstance(asset, 7u) { WorldMatrix = Matrix.CreateTranslation(1f, 2f, 3f) };
        if (route != "emit")
        {
            instance.Play();
        }

        return instance;
    }

    private static void Advance(ParticleRuntimeInstance instance, string route)
    {
        switch (route)
        {
            case "emit":
                instance.Update(1f / Rate);
                instance.Emit(2);
                break;
            case "update emission":
                instance.UpdateEmission(1f / Rate);
                break;
            case "update event":
                instance.Update(1f / Rate);
                break;
            default:
                instance.Step(Rate);
                break;
        }
    }

    private static void AssertCurves(ParticleEmitterDefinition definition, in Particle particle, float life)
    {
        var simulation = new ParticleEmitterSettings(definition);
        Color color = Multiply(definition.FindModule<ParticleModule>().StartColor.Evaluate(0f), simulation.ColorOverLifetime.Evaluate(life));
        Assert.Equal(particle.StartSize * simulation.SizeOverLifetime.Evaluate(life), particle.Size);
        Assert.Equal(color, particle.Color);
        Assert.Equal(3f * simulation.ColorOverLifetime.EvaluateIntensity(life), particle.ColorIntensity);
        Assert.Equal(color.A / 255f * simulation.AlphaOverLifetime.Evaluate(life), particle.Alpha);
    }

    private static Color Multiply(Color first, Color second)
        => new((byte)(first.R * second.R / 255), (byte)(first.G * second.G / 255), (byte)(first.B * second.B / 255), (byte)(first.A * second.A / 255));

    private static Particle[] Alive(ParticleEmitterRuntime emitter)
    {
        var particles = new List<Particle>();
        foreach (int index in emitter.AliveParticleIndices)
        {
            particles.Add(emitter.GetParticle(index));
        }

        return particles.ToArray();
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, actual {actual}");

    internal static FloatCurve Curve(params (float Time, float Value)[] keys)
    {
        var curve = new FloatCurve();
        foreach ((float time, float value) in keys)
        {
            curve.AddKey(time, value);
        }

        return curve;
    }

    private static ColorGradient Gradient(params (float Time, Color Color, float Intensity)[] keys)
    {
        var gradient = new ColorGradient();
        foreach ((float time, Color color, float intensity) in keys)
        {
            gradient.AddColorKey(time, color, intensity);
        }

        return gradient;
    }
}

/// <summary>The same rule in a visual effect played by a director the game steps, where a birth lasts a whole step.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParticleBirthCurvesInAnEffectTests
{
    [Theory]
    [InlineData(true, ParticleSimulationSpace.Local)]
    [InlineData(true, ParticleSimulationSpace.World)]
    [InlineData(false, ParticleSimulationSpace.Local)]
    [InlineData(false, ParticleSimulationSpace.World)]
    public void ParticlesThatGrowFromNothing_AreDrawnWithoutASizeAtTheirBirth(bool onAClock, ParticleSimulationSpace space)
    {
        var frame = new RenderFrame(Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(1f, 1f, 0.1f, 1000f), new Vector3(0f, 0f, 10f), new Rectangle(0, 0, 64, 64));
        var scene = new VisualEffectRenderClockTests.TrackedScene(attachBody: false, directorHasClock: onAClock);
        VisualEffectParticlesElement element = scene.Particles(new EffectAnchorData { Position = Vector3.Zero }, space);
        ParticleEmitterDefinition emitter = VisualEffectRenderClockBaselineTests.BaselineFixture.Emitter();
        emitter.SimulationSpace = space;
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = ParticleBirthCurvesTests.Curve((0f, 0f), (1f, 1f));
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = ParticleBirthCurvesTests.Curve((0f, 0f), (1f, 1f));
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(emitter);
        element.ParticleAssetId = scene.Fixture.Add(asset, "growing");
        Entity entity = scene.PlayOne(element);
        var component = Assert.IsType<ParticleSystemComponent>(entity.RootComponent);

        var drawn = new List<ParticleRenderPacket>();
        for (int step = 0; step < 4 && drawn.Count == 0; step++)
        {
            scene.Frame();
            scene.Drawn(() =>
            {
                if (component.EffectRenderState is not { IsDrawnVisible: false })
                {
                    component.ExtractPackets(in frame);
                    drawn.AddRange(component.RenderPackets);
                }
            });
        }

        // Two births per step, over the step of the play and the one after: those of the last step have nothing to show, the others have
        // lived one step of 1/15 s out of 0.3 s at least.
        Assert.Equal(4, drawn.Count);
        Assert.Equal(2, drawn.Count(packet => packet.Size == Vector2.Zero && packet.Alpha == 0f));
        Assert.All(drawn, packet => Assert.True(packet.Size.X < 0.25f && packet.Alpha < 0.25f, $"{packet.Size}, {packet.Alpha}"));
    }
}
