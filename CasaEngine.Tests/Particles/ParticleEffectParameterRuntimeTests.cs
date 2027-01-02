using CasaEngine.EditorServices;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

public sealed class ParticleEffectParameterRuntimeTests
{
    private const int StepsPerSecond = 60;

    private static ParticleParameterBinding Multiply(string name) => new(name, ParticleBindingMode.Multiply);

    private static ParticleEffectAsset Effect(params ParticleParameter[] parameters)
    {
        var particle = new ParticleModule
        {
            Lifetime = FloatRange.Constant(100f),
            Speed = FloatRange.Constant(0f),
            Size = new Vector2Range(new Vector2(1f), new Vector2(2f)),
        };
        var emitter = new ParticleEmitterDefinition { Duration = 100f, MaxParticles = 500 };
        emitter.Modules.Clear();
        emitter.Modules.AddRange([new RateModule { Rate = StepsPerSecond }, particle, new MoveModule(), new DrawModule()]);
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(emitter);
        asset.Parameters.AddRange(parameters);
        return asset;
    }

    private static ParticleParameter Number(string name, float value = 1f) => new() { Name = name, DefaultNumber = value };

    private static T Module<T>(ParticleEffectAsset asset) where T : EmitterModule => asset.Emitters[0].Modules.OfType<T>().Single();

    private static ParticleRuntimeInstance Play(ParticleEffectAsset asset)
    {
        var instance = new ParticleRuntimeInstance(asset);
        instance.Play();
        return instance;
    }

    private static void Steps(ParticleRuntimeInstance instance, int count)
    {
        for (int step = 0; step < count; step++)
        {
            instance.Step(StepsPerSecond);
        }
    }

    private static Particle[] Alive(ParticleRuntimeInstance instance)
    {
        ParticleEmitterRuntime emitter = instance.Emitters[0];
        var particles = new Particle[emitter.AliveCount];
        for (int index = 0; index < particles.Length; index++)
        {
            particles[index] = emitter.Particles[emitter.AliveParticleIndices[index]];
        }

        return particles;
    }

    [Fact]
    public void A_Multiplied_Range_Keeps_The_Draw_Of_Each_Particle()
    {
        ParticleEffectAsset asset = Effect(Number("scale"));
        Module<ParticleModule>(asset).Bindings["size"] = Multiply("scale");
        ParticleRuntimeInstance plain = Play(asset);
        ParticleRuntimeInstance tripled = Play(asset);
        Assert.True(tripled.Parameters.TrySet("scale", ParticleParameterValue.From(3f)));

        Steps(plain, 10);
        Steps(tripled, 10);

        Particle[] first = Alive(plain);
        Particle[] second = Alive(tripled);
        Assert.NotEmpty(first);
        Assert.Equal(first.Length, second.Length);
        for (int index = 0; index < first.Length; index++)
        {
            Assert.Equal(first[index].StartSize.X * 3f, second[index].StartSize.X, 4);
        }

        Assert.Equal(new Vector2(2f), Module<ParticleModule>(asset).Size.Max);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Rate_Multiplier_Changes_The_Births_Of_One_Instance_Only(bool stepped)
    {
        ParticleEffectAsset asset = Effect(Number("density"));
        Module<RateModule>(asset).Bindings["rate"] = Multiply("density");
        ParticleRuntimeInstance plain = Play(asset);
        ParticleRuntimeInstance doubled = Play(asset);
        doubled.Parameters.TrySet("density", ParticleParameterValue.From(2f));

        for (int step = 0; step < 60; step++)
        {
            if (stepped)
            {
                plain.Step(StepsPerSecond);
                doubled.Step(StepsPerSecond);
            }
            else
            {
                plain.Update(1f / StepsPerSecond);
                doubled.Update(1f / StepsPerSecond);
            }
        }

        Assert.InRange(plain.AliveCount, 59, 61);
        Assert.InRange(doubled.AliveCount, 118, 122);
        Assert.Equal(60f, Module<RateModule>(asset).Rate);
    }

    [Fact]
    public void A_Gravity_Changed_In_Flight_Moves_Every_Living_Particle()
    {
        ParticleEffectAsset asset = Effect(Number("weight", 0f));
        var gravity = new GravityModule { Acceleration = new Vector3(0f, -10f, 0f) };
        gravity.Bindings["acceleration"] = Multiply("weight");
        asset.Emitters[0].Modules.Add(gravity);
        ParticleRuntimeInstance instance = Play(asset);
        Steps(instance, 10);
        Assert.All(Alive(instance), particle => Assert.Equal(0f, particle.Velocity.Y));

        instance.Parameters.TrySet("weight", ParticleParameterValue.From(2f));
        Steps(instance, 1);

        Assert.All(Alive(instance).Where(static particle => particle.AgeSteps > 0),
            particle => Assert.Equal(-20f / StepsPerSecond, particle.Velocity.Y, 5));
    }

    [Fact]
    public void A_Force_Strength_Changed_In_Flight_Acts_On_Particles_Already_Born()
    {
        ParticleEffectAsset asset = Effect(Number("wind", 0f));
        var wind = new DirectionalModule { Axis = Vector3.UnitX, Strength = FloatRange.Constant(6f) };
        wind.Bindings["strength"] = Multiply("wind");
        asset.Emitters[0].Modules.Add(wind);
        ParticleRuntimeInstance instance = Play(asset);
        Steps(instance, 10);

        instance.Parameters.TrySet("wind", ParticleParameterValue.From(1f));
        Steps(instance, 1);

        Particle[] old = Alive(instance).Where(static particle => particle.AgeSteps > 1).ToArray();
        Assert.NotEmpty(old);
        Assert.All(old, particle => Assert.Equal(6f / StepsPerSecond, particle.Velocity.X, 5));
    }

    [Fact]
    public void A_Vector_And_A_Color_Replace_Or_Multiply_Their_Settings()
    {
        var gravityParameter = new ParticleParameter { Name = "pull", Type = ParticleParameterType.Vector, DefaultVector = new Vector3(3f, 0f, 0f) };
        var tint = new ParticleParameter { Name = "tint", Type = ParticleParameterType.Color, DefaultColor = new Color(255, 0, 0, 255) };
        ParticleEffectAsset asset = Effect(gravityParameter, tint);
        var gravity = new GravityModule { Acceleration = new Vector3(0f, -10f, 0f) };
        gravity.Bindings["acceleration"] = new ParticleParameterBinding("pull", ParticleBindingMode.Replace);
        asset.Emitters[0].Modules.Add(gravity);
        Module<ParticleModule>(asset).Bindings["start_color"] = Multiply("tint");
        ParticleRuntimeInstance instance = Play(asset);

        Steps(instance, 2);

        Particle particle = Alive(instance).First(static p => p.AgeSteps > 0);
        Assert.Equal(3f / StepsPerSecond, particle.Velocity.X, 5);
        Assert.Equal(0f, particle.Velocity.Y);
        Assert.Equal(new Color(255, 0, 0, 255), particle.StartColor);
    }

    [Fact]
    public void Reading_And_Changing_A_Value_Allocates_Nothing()
    {
        var tint = new ParticleParameter { Name = "tint", Type = ParticleParameterType.Color };
        ParticleEffectAsset asset = Effect(Number("scale"), tint);
        Module<RateModule>(asset).Bindings["rate"] = Multiply("scale");
        Module<ParticleModule>(asset).Bindings["size"] = Multiply("scale");
        var size = new SizeOverLifeModule { Curve = FloatCurve.FadeOut() };
        size.Bindings["curve"] = Multiply("scale");
        var color = new ColorOverLifeModule();
        color.Bindings["gradient"] = Multiply("tint");
        var vortex = new VortexModule { Strength = new FloatRange(1f, 2f) };
        vortex.Bindings["strength"] = Multiply("scale");
        vortex.Bindings["center"] = Multiply("scale");
        asset.Emitters[0].Modules.AddRange([size, color, vortex]);
        ParticleRuntimeInstance instance = Play(asset);
        ParticleParameterValue[] values = [ParticleParameterValue.From(1.5f), ParticleParameterValue.From(0.5f)];
        ParticleParameterValue[] colors = [ParticleParameterValue.From(Color.Red), ParticleParameterValue.From(Color.Green)];
        for (int step = 0; step < 30; step++)
        {
            instance.Parameters.TrySet("scale", values[step & 1]);
            instance.Parameters.TrySet("tint", colors[step & 1]);
            instance.Step(StepsPerSecond);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int step = 0; step < 60; step++)
        {
            instance.Parameters.TrySet("scale", values[step & 1]);
            instance.Parameters.TrySet("tint", colors[step & 1]);
            instance.Step(StepsPerSecond);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void A_Component_Sets_Reads_And_Resets_Its_Own_Values()
    {
        var limited = Number("density");
        limited.Maximum = 4f;
        ParticleEffectAsset asset = Effect(limited);
        var component = new ParticleSystemComponent();
        component.ParameterOverrides["density"] = ParticleParameterValue.From(2f);
        var other = new ParticleSystemComponent();
        component.SetParticleEffectAsset(asset);
        other.SetParticleEffectAsset(asset);

        Assert.True(component.TryGetParameter("density", out float value));
        Assert.Equal(2f, value);
        Assert.True(other.TryGetParameter("density", out float untouched));
        Assert.Equal(1f, untouched);
        Assert.False(component.SetParameter("nobody", 1f));
        Assert.False(component.SetParameter("density", Color.Red));
        Assert.Throws<ArgumentOutOfRangeException>(() => component.SetParameter("density", float.NaN));

        Assert.True(component.SetParameter("density", 9f));
        Assert.True(component.TryGetParameter("density", out value));
        Assert.Equal(4f, value);

        component.Restart();
        component.SetParticleEffectAsset(asset);
        Assert.True(component.TryGetParameter("density", out value));
        Assert.Equal(4f, value);

        Assert.True(component.ResetParameter("density"));
        Assert.True(component.TryGetParameter("density", out value));
        Assert.Equal(2f, value);
        Assert.Equal(1f, asset.Parameters[0].DefaultNumber);
    }

    [Fact]
    public void The_Values_Of_An_Entity_Are_Saved_Loaded_And_Copied()
    {
        var component = new ParticleSystemComponent();
        component.ParameterOverrides["density"] = ParticleParameterValue.From(2f);
        component.ParameterOverrides["push"] = ParticleParameterValue.From(new Vector3(1f, 2f, 3f));
        component.ParameterOverrides["tint"] = ParticleParameterValue.From(new Color(1, 2, 3, 4));
        var entity = new Entity { RootComponent = component };
        var node = new JObject();

        EditorEntityJsonSerializer.SaveEntity(entity, node);
        JObject saved = node.Descendants().OfType<JObject>().First(static candidate => candidate.ContainsKey("particle_effect_asset_id"));
        var loaded = new ParticleSystemComponent();
        loaded.Load(saved);

        Assert.Equal(component.ParameterOverrides.OrderBy(static p => p.Key), loaded.ParameterOverrides.OrderBy(static p => p.Key));
        Assert.Equal(component.ParameterOverrides.OrderBy(static p => p.Key), component.Clone().ParameterOverrides.OrderBy(static p => p.Key));

        var plain = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { RootComponent = new ParticleSystemComponent() }, plain);
        Assert.DoesNotContain("\"parameters\"", plain.ToString());
    }
}
