using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The module stack of an emitter (ADR-0656): group order, repeated types and switched-off modules.</summary>
public sealed class ParticleModuleStackTests
{
    private static ParticleEmitterDefinition Definition(params EmitterModule[] modules)
    {
        var definition = new ParticleEmitterDefinition { MaxParticles = 8, SimulationSpace = ParticleSimulationSpace.World };
        definition.Emission.RateOverTime = 0f;
        definition.Shape.ShapeType = ParticleShapeType.Sphere;
        definition.Initial.Lifetime = FloatRange.Constant(100f);
        definition.Initial.Speed = FloatRange.Constant(2f);
        definition.Initial.Size = Vector2Range.Constant(Vector2.One);
        definition.Modules.AddRange(modules);
        return definition;
    }

    private static Particle[] Play(ParticleEmitterDefinition definition, int steps = 30)
    {
        var emitter = new ParticleEmitterRuntime(definition, 7u);
        emitter.Play();
        emitter.Emit(8);
        for (int step = 0; step < steps; step++)
        {
            emitter.Update(1f / 30f);
        }

        var particles = new List<Particle>();
        foreach (int index in emitter.AliveParticleIndices)
        {
            particles.Add(emitter.GetParticle(index));
        }

        return particles.ToArray();
    }

    private static OrbitModule Orbit(float degrees) => new() { Strength = new FloatRange(degrees, degrees * 2f) };

    private static RadialModule Radial(float speed) => new() { Center = Vector3.Right, Strength = new FloatRange(speed, speed * 2f) };

    private static AttractionModule Attraction() => new() { Center = Vector3.Up, Strength = new FloatRange(1f, 3f) };

    [Fact]
    public void ASwitchedOffModule_PlaysAsIfItWereAbsent()
    {
        EmitterModule[] off =
        [
            new GravityModule(), new DragModule { Drag = 1f }, Attraction(), Orbit(90f),
            new DampingModule { Damping = Vector3.One }, new SizeOverLifeModule { Curve = FloatCurve.Constant(3f) },
            new ColorOverLifeModule { Gradient = ColorGradient.Constant(Color.Red) },
            new AlphaOverLifeModule { Curve = FloatCurve.Constant(0.5f) },
            new SpeedOverLifeModule { Curve = FloatCurve.Constant(0.5f) },
        ];
        foreach (EmitterModule module in off)
        {
            module.Enabled = false;
        }

        Assert.Equal(Play(Definition()), Play(Definition(off)));
    }

    [Fact]
    public void ModulesOfOneType_AddUpOrMultiply()
    {
        Particle[] twice = Play(Definition(
            new GravityModule { Acceleration = new Vector3(0f, -2f, 0f) }, new GravityModule { Acceleration = new Vector3(1f, -3f, 0f) },
            new SizeOverLifeModule { Curve = FloatCurve.Constant(2f) }, new SizeOverLifeModule { Curve = FloatCurve.Constant(3f) },
            new SpeedOverLifeModule { Curve = FloatCurve.Constant(0.5f) }, new SpeedOverLifeModule { Curve = FloatCurve.Constant(0.5f) },
            new AlphaOverLifeModule { Curve = FloatCurve.Constant(0.5f) }, new AlphaOverLifeModule { Curve = FloatCurve.Constant(0.5f) }));
        Particle[] once = Play(Definition(
            new GravityModule { Acceleration = new Vector3(1f, -5f, 0f) },
            new SizeOverLifeModule { Curve = FloatCurve.Constant(6f) },
            new SpeedOverLifeModule { Curve = FloatCurve.Constant(0.25f) },
            new AlphaOverLifeModule { Curve = FloatCurve.Constant(0.25f) }));

        Assert.Equal(once, twice);
    }

    [Fact]
    public void AModuleMovedAcrossGroups_ChangesNothing()
    {
        var gravity = new GravityModule();
        var drag = new DragModule { Drag = 0.5f };
        var damping = new DampingModule { Damping = Vector3.One };
        var size = new SizeOverLifeModule { Curve = FloatCurve.FadeOut() };

        Assert.Equal(Play(Definition(gravity, drag, Orbit(90f), damping, size)),
            Play(Definition(size, damping, Orbit(90f), gravity, drag)));
    }

    [Fact]
    public void AnOrbitAndARadial_RunInTheOrderOfTheStack()
    {
        // Constant strengths: only the order of the moves changes, not what is drawn.
        var orbit = new OrbitModule { Strength = FloatRange.Constant(180f) };
        var radial = new RadialModule { Center = Vector3.Right, Strength = FloatRange.Constant(2f) };

        Assert.NotEqual(Play(Definition(orbit, radial)), Play(Definition(radial, orbit)));
    }

    [Fact]
    public void ForcesOfAFileInAMixedOrder_KeepThatOrderAndTheirStrengths()
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(Definition(Orbit(90f), Attraction()));
        var document = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, document);
        var loaded = new ParticleEffectAsset();
        loaded.Load(document);

        Assert.Equal(new[] { ParticleForceType.Orbit, ParticleForceType.Attraction },
            loaded.Emitters[0].Modules.OfType<ForceModule>().Select(force => force.ForceType));
        Assert.Equal(Play(asset.Emitters[0]), Play(loaded.Emitters[0]));
        Assert.NotEqual(Play(Definition(Orbit(90f), Attraction())), Play(Definition(Attraction(), Orbit(90f))));
    }

    [Fact]
    public void AStackTheEmitterDoesNotTake_IsRefused()
    {
        ParticleEmitterDefinition twoGrounds = Definition(new GroundModule(), new GroundModule());
        ParticleEmitterDefinition noMove = Definition();
        noMove.Modules.Clear();
        ParticleEmitterDefinition moveOff = Definition();
        moveOff.FindModule<MoveModule>().Enabled = false;

        foreach (ParticleEmitterDefinition definition in new[] { twoGrounds, noMove, moveOff })
        {
            Assert.Throws<ArgumentException>(() => new ParticleEmitterRuntime(definition));
            var asset = new ParticleEffectAsset();
            asset.Emitters.Add(definition);
            Assert.Contains(asset.Validate(), error => error.Contains("modules", StringComparison.Ordinal) || error.Contains("module", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void AStackTheFormatCannotHold_IsNotWritten()
    {
        foreach (ParticleEmitterDefinition definition in new[]
        {
            Definition(new GravityModule(), new GravityModule()),
            Definition(new SizeOverLifeModule(), new SizeOverLifeModule()),
            Definition(new DragModule { Enabled = false }),
        })
        {
            var asset = new ParticleEffectAsset();
            asset.Emitters.Add(definition);
            Assert.Throws<InvalidOperationException>(() => ParticleEffectAssetJsonWriter.Save(asset, new JObject()));
        }
    }

    [Fact]
    public void AStackWithEveryModule_AllocatesNothingWhileItPlays()
    {
        ParticleEmitterDefinition definition = Definition(
            new GravityModule(), Attraction(), new VortexModule(), new DirectionalModule(), new DragModule { Drag = 0.1f },
            new SpeedOverLifeModule { Curve = FloatCurve.FadeOut() }, new GroundModule { GroundHeight = -5f, Restitution = 0.5f },
            Orbit(45f), Radial(0.1f), new DampingModule { Damping = Vector3.One },
            new SizeOverLifeModule { Curve = FloatCurve.FadeOut() }, new AlphaOverLifeModule { Curve = FloatCurve.FadeOut() },
            new ColorOverLifeModule { Gradient = ColorGradient.Fire() });
        var emitter = new ParticleEmitterRuntime(definition, 7u);
        emitter.Play();
        emitter.Emit(8);
        emitter.Update(1f / 30f);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int step = 0; step < 600; step++)
        {
            emitter.Update(1f / 30f);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
