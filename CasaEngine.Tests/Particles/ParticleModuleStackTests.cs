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
        var definition = new ParticleEmitterDefinition { Modules = { new RateModule() }, MaxParticles = 8, SimulationSpace = ParticleSimulationSpace.World };
        definition.GetOrAddModule<RateModule>().Rate = 0f;
        definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(100f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(2f);
        definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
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
    public void ABirthOrEmissionModuleMovedAcrossGroups_ChangesNoDraw()
    {
        ParticleEmitterDefinition straight = Births();
        ParticleEmitterDefinition reversed = Births();
        reversed.Modules.Reverse();

        Assert.Equal(PlayEmission(straight), PlayEmission(reversed));
    }

    [Fact]
    public void WithoutARateModuleNothingIsEmitted_AndWithoutAShapeAParticleIsBornAtTheOriginLeavingUpward()
    {
        var definition = new ParticleEmitterDefinition { MaxParticles = 8 };
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(2f);

        Assert.Empty(PlayEmission(definition));

        var emitter = new ParticleEmitterRuntime(definition, 7u);
        emitter.Play();
        emitter.Emit(1);
        Particle particle = emitter.GetParticle(emitter.AliveParticleIndices[0]);
        Assert.Equal(Vector3.Zero, particle.Position);
        Assert.Equal(new Vector3(0f, 2f, 0f), particle.Velocity);
    }

    [Fact]
    public void TheRatesBurstsAndAddedVelocitiesOfSeveralModules_AddUp()
    {
        static ParticleEmitterDefinition Make(params EmitterModule[] modules)
        {
            var definition = new ParticleEmitterDefinition { MaxParticles = 100 };
            definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
            definition.Modules.AddRange(modules);
            return definition;
        }

        static AddVelocityModule Added(float x) => new() { Velocity = Vector3Range.Constant(new Vector3(x, 0f, 0f)) };

        static BurstsModule Burst(int count) => new() { Bursts = { new ParticleBurst { CountMin = count, CountMax = count } } };

        Particle[] twice = PlayEmission(Make(new RateModule { Rate = 5f }, new RateModule { Rate = 7f }, Burst(2), Burst(3), Added(1f), Added(2f)));
        Particle[] once = PlayEmission(Make(new RateModule { Rate = 12f }, Burst(5), Added(3f)));

        Assert.Equal(once, twice);
    }

    [Fact]
    public void AnEmitterWithoutItsParticleModule_IsRefused()
    {
        var definition = new ParticleEmitterDefinition();
        definition.Modules.RemoveAll(static module => module is ParticleModule);

        Assert.Throws<ArgumentException>(() => new ParticleEmitterRuntime(definition));
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(definition);
        Assert.Throws<InvalidOperationException>(() => ParticleEffectAssetJsonWriter.Save(asset, new JObject()));
    }

    [Fact]
    public void ASwitchedOffFlipbookOrRibbon_PlaysAsIfItWereAbsent()
    {
        var flipbook = new FlipbookModule { Columns = 2, Rows = 2, FrameCount = 4, RandomStartFrame = true, Enabled = false };
        var ribbon = new RibbonModule { Enabled = false };
        ParticleEmitterDefinition with = Definition(flipbook, ribbon);
        var emitter = new ParticleEmitterRuntime(with, 7u);

        Assert.Null(emitter.Trails);
        Assert.Equal(Play(Definition()), Play(with));
    }

    [Fact]
    public void AnEmitterWithoutItsDrawModule_IsRefused()
    {
        var definition = new ParticleEmitterDefinition();
        definition.Modules.RemoveAll(static module => module is DrawModule);

        Assert.Throws<ArgumentException>(() => new ParticleEmitterRuntime(definition));
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(definition);
        Assert.Contains(asset.Validate(), error => error.Contains("draw module", StringComparison.Ordinal));
    }

    [Fact]
    public void AFlipbookThatDiffersFromTheOneWrittenWithoutModule_KeepsItsModuleAndItsBytes()
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(Definition());
        var without = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, without);

        var loaded = new ParticleEffectAsset();
        loaded.Load(without);
        Assert.Null(loaded.Emitters[0].FindModule<FlipbookModule>());

        // Two keys at 0 play as the single one, but are written otherwise.
        var curve = FloatCurve.Constant(0f);
        curve.AddKey(1f, 0f);
        asset.Emitters[0].Modules.Add(new FlipbookModule { FrameOverLifetime = curve });
        var with = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, with);
        var reloaded = new ParticleEffectAsset();
        reloaded.Load(with);
        var again = new JObject();
        ParticleEffectAssetJsonWriter.Save(reloaded, again);

        Assert.NotNull(reloaded.Emitters[0].FindModule<FlipbookModule>());
        Assert.Equal(with.ToString(), again.ToString());
    }

    private static ParticleEmitterDefinition Births()
    {
        var definition = new ParticleEmitterDefinition { MaxParticles = 16, SimulationSpace = ParticleSimulationSpace.World };
        definition.Modules.AddRange(
        [
            new RateModule { Rate = 6f },
            new BurstsModule { Bursts = { new ParticleBurst { CountMin = 1, CountMax = 5 } } },
            new ShapeModule { ShapeType = ParticleShapeType.Sphere },
            new AddVelocityModule { Velocity = new Vector3Range(-Vector3.One, Vector3.One) },
            new FlipModule { XProbability = 0.5f, YProbability = 0.5f },
            new MeshRotationModule { YawDegrees = new DiscreteFloatRange(0f, 90f, 4) },
        ]);
        return definition;
    }

    private static Particle[] PlayEmission(ParticleEmitterDefinition definition)
    {
        var emitter = new ParticleEmitterRuntime(definition, 7u);
        emitter.Play();
        for (int step = 0; step < 30; step++)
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
    public void AStackTheReaderWouldRefuse_IsNotWritten()
    {
        foreach (ParticleEmitterDefinition definition in new[]
        {
            Definition(new DragModule(), new DragModule()),
            Definition(new ShapeModule(), new ShapeModule()),
        })
        {
            var asset = new ParticleEffectAsset();
            asset.Emitters.Add(definition);
            Assert.Throws<InvalidOperationException>(() => ParticleEffectAssetJsonWriter.Save(asset, new JObject()));
        }
    }

    [Fact]
    public void RepeatedAndSwitchedOffModules_AreSavedAndReadBack()
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(Definition(
            new SizeOverLifeModule { Curve = FloatCurve.FadeOut() },
            new SizeOverLifeModule { Curve = FloatCurve.EaseOut() },
            new OrbitModule { Enabled = false, Strength = FloatRange.Constant(90f) },
            new DragModule { Enabled = false, Drag = 0.5f }));
        var document = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, document);

        var loaded = new ParticleEffectAsset();
        loaded.Load(document);
        var again = new JObject();
        ParticleEffectAssetJsonWriter.Save(loaded, again);

        Assert.Equal(document.ToString(), again.ToString());
        Assert.Equal(asset.Emitters[0].Modules.Select(module => (module.Type.Key, module.Enabled)),
            loaded.Emitters[0].Modules.Select(module => (module.Type.Key, module.Enabled)));
        Assert.Equal(0.5f, loaded.Emitters[0].FindModule<DragModule>().Drag);
    }

    [Theory]
    [InlineData("simulation", "{}", "emitters[0].simulation: is not read by particle version 11, which holds it in modules.")]
    [InlineData("renderer", "{}", "emitters[0].renderer: is not read by particle version 11, which holds it in modules.")]
    [InlineData("modules", "3", "emitters[0].modules: expected an array of modules.")]
    [InlineData("modules", "[3]", "emitters[0].modules[0]: expected an object.")]
    [InlineData("modules", "[{\"type\":\"turbulence\"}]", "emitters[0].modules[0].type: \"turbulence\" is not a module type.")]
    [InlineData("modules", "[{}]", "emitters[0].modules[0].type: missing is not a module type.")]
    [InlineData("modules", "[{\"type\":\"rate\",\"speed\":1}]", "emitters[0].modules[0].speed: is not a setting of a rate module.")]
    [InlineData("modules", "[{\"type\":\"rate\",\"rate\":\"fast\"}]", "emitters[0].modules[0].rate: expected a finite single-precision number.")]
    [InlineData("modules", "[{\"type\":\"draw\",\"blend_mode\":\"Screen\"}]", "emitters[0].modules[0].blend_mode: must be Alpha, Additive, Multiply, Subtractive, but is \"Screen\".")]
    [InlineData("modules", "[{\"type\":\"drag\"},{\"type\":\"drag\"}]", "emitters[0].modules[1]: an emitter takes one drag module.")]
    [InlineData("modules", "[{\"type\":\"move\",\"enabled\":false}]", "emitters[0].modules[0]: the move module cannot be switched off.")]
    public void ABadStackDocument_IsRefusedWithItsPath(string key, string value, string message)
    {
        var emitter = new JObject { ["name"] = "Bad", ["modules"] = new JArray() };
        emitter[key] = JToken.Parse(value);
        var document = new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "Document", ["version"] = 11, ["emitters"] = new JArray(emitter) };

        var error = Assert.Throws<Newtonsoft.Json.JsonSerializationException>(() => new ParticleEffectAsset().Load(document));

        Assert.Equal(message, error.Message);
    }

    [Fact]
    public void AStackDocument_AlwaysHasItsThreeFixedModules_AndModulesIsRefusedInAnOlderFile()
    {
        var emitter = new JObject { ["modules"] = new JArray(new JObject { ["type"] = "gravity" }) };
        var document = new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "Document", ["version"] = 11, ["emitters"] = new JArray(emitter) };
        var asset = new ParticleEffectAsset();
        asset.Load(document);

        Assert.Equal(new[] { "gravity", "particle", "move", "draw" }, asset.Emitters[0].Modules.Select(module => module.Type.Key));
        Assert.Equal(new Vector3(0f, -9.81f, 0f), asset.Emitters[0].FindModule<GravityModule>().Acceleration);

        document["version"] = 10;
        Assert.Equal("emitters[0].modules: requires particle version 11.",
            Assert.Throws<Newtonsoft.Json.JsonSerializationException>(() => new ParticleEffectAsset().Load(document)).Message);
    }

    [Fact]
    public void AStackWithEveryModule_AllocatesNothingWhileItPlays()
    {
        ParticleEmitterDefinition definition = Definition(
            new AddVelocityModule { Velocity = Vector3Range.Constant(Vector3.One) }, new FlipModule { XProbability = 0.5f },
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
