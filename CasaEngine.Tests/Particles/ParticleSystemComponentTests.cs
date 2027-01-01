using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Physics;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

public class ParticleSystemComponentTests
{
    [Fact]
    public void Clone_CopiesAuthoringPropertiesWithoutRuntime()
    {
        var assetId = Guid.NewGuid();
        var component = new ParticleSystemComponent
        {
            ParticleEffectAssetId = assetId,
            PlayOnStart = false,
            LoopingOverride = false,
            SimulateInEditor = false,
            SimulationSpeed = 2.0f,
            ColorTint = Color.CornflowerBlue,
            EmissionScale = 0.5f,
        };

        ParticleSystemComponent clone = component.Clone();

        Assert.NotSame(component, clone);
        Assert.Equal(assetId, clone.ParticleEffectAssetId);
        Assert.False(clone.PlayOnStart);
        Assert.False(clone.LoopingOverride);
        Assert.False(clone.SimulateInEditor);
        Assert.Equal(2.0f, clone.SimulationSpeed);
        Assert.Equal(Color.CornflowerBlue, clone.ColorTint);
        Assert.Equal(0.5f, clone.EmissionScale);
        Assert.Null(clone.RuntimeInstance);
    }

    [Fact]
    public void Load_ReadsParticleSystemProperties()
    {
        var assetId = Guid.NewGuid();
        var component = new ParticleSystemComponent();

        component.Load(CreateComponentNode(assetId));

        Assert.Equal(assetId, component.ParticleEffectAssetId);
        Assert.False(component.PlayOnStart);
        Assert.False(component.LoopingOverride);
        Assert.True(component.SimulateInEditor);
        Assert.Equal(1.5f, component.SimulationSpeed);
        Assert.Equal(0.25f, component.EmissionScale);
        Assert.Equal(new Color(10, 20, 30, 40), component.ColorTint);
    }

    [Fact]
    public void SimulationSpeed_RejectsInvalidValues()
    {
        var component = new ParticleSystemComponent();

        Assert.Throws<ArgumentOutOfRangeException>(() => component.SimulationSpeed = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => component.SimulationSpeed = float.NaN);
    }

    [Fact]
    public void EmissionScale_RejectsInvalidValues()
    {
        var component = new ParticleSystemComponent();

        Assert.Throws<ArgumentOutOfRangeException>(() => component.EmissionScale = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => component.EmissionScale = float.PositiveInfinity);
    }

    [Fact]
    public void Update_AdvancesRuntimeOncePerWorldSequence()
    {
        ParticleSystemComponent component = CreateAttachedComponent(out _);
        component.SetParticleEffectAsset(CreateRuntimeAsset(rateOverTime: 1.0f));

        component.Update(1.0f);
        int emittedAfterFirstUpdate = component.LastEmittedCount;
        float ageAfterFirstUpdate = component.RuntimeInstance!.Emitters[0].GetParticle(0).Age;
        component.Update(1.0f);

        Assert.Equal(1, emittedAfterFirstUpdate);
        Assert.Equal(1, component.RuntimeInstance.AliveCount);
        Assert.Equal(ageAfterFirstUpdate, component.RuntimeInstance.Emitters[0].GetParticle(0).Age);
    }

    [Fact]
    public void Update_SkipsRuntimeWhenOwnerIsDisabled()
    {
        ParticleSystemComponent component = CreateAttachedComponent(out Entity entity);
        component.SetParticleEffectAsset(CreateRuntimeAsset(rateOverTime: 1.0f));
        entity.IsEnabled = false;

        component.Update(1.0f);

        Assert.Equal(0, component.LastEmittedCount);
        Assert.Equal(0, component.RuntimeInstance!.AliveCount);
    }

    [Fact]
    public void Update_DoesNotEmitWhenPlayOnStartIsFalse()
    {
        ParticleSystemComponent component = CreateAttachedComponent(out _);
        component.PlayOnStart = false;
        component.SetParticleEffectAsset(CreateRuntimeAsset(rateOverTime: 1.0f));

        component.Update(1.0f);

        Assert.Equal(0, component.LastEmittedCount);
        Assert.Equal(0, component.RuntimeInstance!.AliveCount);
    }

    [Fact]
    public void GetBoundingBox_UsesRuntimeBoundsWhenParticlesAreAlive()
    {
        ParticleSystemComponent component = CreateAttachedComponent(out _);
        component.LocalPosition = new Vector3(5.0f, 0.0f, 0.0f);
        component.SetParticleEffectAsset(CreateRuntimeAsset(rateOverTime: 1.0f));

        component.Update(1.0f);
        BoundingBox bounds = component.GetBoundingBox();

        Assert.Equal(new Vector3(4.5f, -0.5f, -0.5f), bounds.Min);
        Assert.Equal(new Vector3(5.5f, 0.5f, 0.5f), bounds.Max);
    }

    [Fact]
    public void GetBoundingBox_UsesAuthoringFallbackWithoutLiveParticles()
    {
        ParticleSystemComponent component = CreateAttachedComponent(out _);
        component.LocalPosition = new Vector3(2.0f, 0.0f, 0.0f);
        component.PlayOnStart = false;
        ParticleEffectAsset asset = CreateRuntimeAsset(rateOverTime: 0.0f);
        asset.Emitters[0].GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        asset.Emitters[0].GetOrAddModule<ShapeModule>().Radius = 3.0f;
        asset.Emitters[0].FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(2.0f, 2.0f));
        component.SetParticleEffectAsset(asset);

        BoundingBox bounds = component.GetBoundingBox();

        Assert.Equal(new Vector3(-2.0f, -4.0f, -4.0f), bounds.Min);
        Assert.Equal(new Vector3(6.0f, 4.0f, 4.0f), bounds.Max);
    }

    [Fact]
    public void AlwaysVisible_ReflectsParticleRendererFlags()
    {
        ParticleSystemComponent component = CreateAttachedComponent(out _);
        ParticleEffectAsset asset = CreateRuntimeAsset(rateOverTime: 0.0f);
        asset.Emitters[0].FindModule<DrawModule>().AlwaysVisible = true;

        component.SetParticleEffectAsset(asset);

        Assert.True(component.AlwaysVisible);
    }

    [Fact]
    public void GameplayControls_ForwardPlaybackToRuntime()
    {
        ParticleSystemComponent component = CreateAttachedComponent(out _);
        component.PlayOnStart = false;
        component.SetParticleEffectAsset(CreateRuntimeAsset(rateOverTime: 0.0f));

        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance!.PlaybackState);

        component.Play();
        Assert.Equal(ParticlePlaybackState.Playing, component.RuntimeInstance.PlaybackState);

        component.Pause();
        Assert.Equal(ParticlePlaybackState.Paused, component.RuntimeInstance.PlaybackState);

        component.Restart(clearParticles: true);
        Assert.Equal(ParticlePlaybackState.Playing, component.RuntimeInstance.PlaybackState);

        component.Stop(clearParticles: true);
        Assert.Equal(ParticlePlaybackState.Stopped, component.RuntimeInstance.PlaybackState);
    }

    [Fact]
    public void DrawOrder_IsZeroWithoutTheKey_AndIsReadAndCopied()
    {
        var component = new ParticleSystemComponent();
        JObject node = CreateComponentNode(Guid.NewGuid());
        component.Load(node);
        Assert.Equal(0, component.DrawOrder);

        node["draw_order"] = -3;
        component.Load(node);
        Assert.Equal(-3, component.DrawOrder);
        Assert.Equal(-3, component.Clone().DrawOrder);
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("\"3\"")]
    [InlineData("null")]
    [InlineData("3000000000")]
    [InlineData("99999999999999999999")]
    public void DrawOrder_ThatIsNotAnInteger_FailsTheLoad_NamingTheComponentAndTheValue(string value)
    {
        JObject node = CreateComponentNode(Guid.NewGuid());
        node["draw_order"] = JToken.Parse(value);

        var error = Assert.Throws<InvalidDataException>(() => new ParticleSystemComponent().Load(node));

        Assert.Contains(nameof(ParticleSystemComponent), error.Message);
        Assert.Contains("'draw_order'", error.Message);
        Assert.Contains(value, error.Message);
    }

    [Fact]
    public void Emit_SpawnsParticlesAndUpdatesBounds()
    {
        ParticleSystemComponent component = CreateAttachedComponent(out _);
        component.PlayOnStart = false;
        component.SetParticleEffectAsset(CreateRuntimeAsset(rateOverTime: 0.0f));

        int emittedCount = component.Emit(3);

        Assert.Equal(3, emittedCount);
        Assert.Equal(3, component.RuntimeInstance!.AliveCount);
        Assert.True(component.RuntimeInstance.HasBounds);
    }

    [Fact]
    public void EmissionScale_PropagatesToExistingRuntime()
    {
        ParticleSystemComponent component = CreateAttachedComponent(out _);
        component.SetParticleEffectAsset(CreateRuntimeAsset(rateOverTime: 2.0f));
        component.EmissionScale = 0.5f;

        component.Update(1.0f);

        Assert.Equal(1, component.LastEmittedCount);
        Assert.Equal(1, component.RuntimeInstance!.AliveCount);
    }

    private static JObject CreateComponentNode(Guid assetId)
        => new()
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Particle Component",
            ["type"] = nameof(ParticleSystemComponent),
            ["coordinates"] = new JObject
            {
                ["position"] = CreateVector3Node(Vector3.Zero),
                ["scale"] = CreateVector3Node(Vector3.One),
                ["rotation"] = new JObject
                {
                    ["x"] = 0.0f,
                    ["y"] = 0.0f,
                    ["z"] = 0.0f,
                    ["w"] = 1.0f,
                },
            },
            ["children_component"] = new JArray(),
            ["particle_effect_asset_id"] = assetId.ToString(),
            ["play_on_start"] = false,
            ["looping"] = false,
            ["simulate_in_editor"] = true,
            ["simulation_speed"] = 1.5f,
            ["emission_scale"] = 0.25f,
            ["color_tint"] = new JObject
            {
                ["r"] = 10,
                ["g"] = 20,
                ["b"] = 30,
                ["a"] = 40,
            },
        };

    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_WritesTheLoopOnlyWhenTheComponentSetsIt_AndItIsReadBack(bool? loopingOverride)
    {
        var node = new JObject();
        CasaEngine.EditorServices.EditorEntityJsonSerializer.SaveEntity(
            new Entity { RootComponent = new ParticleSystemComponent { LoopingOverride = loopingOverride } }, node);
        var written = (JObject)node["root_component"]!;
        var loaded = new ParticleSystemComponent();
        loaded.Load(written);

        Assert.False(written.ContainsKey("looping"));
        Assert.Equal(loopingOverride.HasValue, written.ContainsKey("looping_override"));
        Assert.Equal(loopingOverride, loaded.LoopingOverride);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, null)]
    public void Load_OfAnOldFile_KeepsAnExplicitNoLoop_AndLetsTheEffectDecideOtherwise(bool looping, bool? expected)
    {
        JObject node = CreateComponentNode(Guid.NewGuid());
        node["looping"] = looping;
        var component = new ParticleSystemComponent();

        component.Load(node);

        Assert.Equal(expected, component.LoopingOverride);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void TheEmittersLoopAsTheEffectSays_UnlessTheComponentSetsIt(bool? loopingOverride, bool expected)
    {
        var component = new ParticleSystemComponent { LoopingOverride = loopingOverride };
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Burst", Looping = false, MaxParticles = 4 });

        component.SetParticleEffectAsset(asset);

        Assert.Equal(expected, component.RuntimeInstance.Emitters[0].Looping);
    }

    private static JObject CreateVector3Node(Vector3 value)
        => new()
        {
            ["x"] = value.X,
            ["y"] = value.Y,
            ["z"] = value.Z,
        };

    private static ParticleSystemComponent CreateAttachedComponent(out Entity entity)
    {
        var world = new World();
        entity = new Entity();
        var component = new ParticleSystemComponent();
        entity.RootComponent = component;
        // ADR-0257: the effect plays and updates only while the component is active, so the entity enters the world.
        ManualEntityEntry.Enter(entity, world);
        return component;
    }

    private static ParticleEffectAsset CreateRuntimeAsset(float rateOverTime)
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Duration = 10.0f,
            MaxParticles = 8,
        };

        emitter.GetOrAddModule<RateModule>().Rate = rateOverTime;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(10.0f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        emitter.FindModule<ParticleModule>().Rotation = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.White);
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Constant(Color.White);
        asset.Emitters.Add(emitter);
        return asset;
    }
}