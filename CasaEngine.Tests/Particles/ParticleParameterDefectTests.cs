using CasaEngine.EditorServices;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>What a value given by a parameter must not break (ADR-0657).</summary>
public sealed class ParticleParameterDefectTests
{
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void A_Bound_Mesh_Rotation_Turns_Whatever_The_Default_Of_Its_Parameter(float declared)
    {
        ParticleEmitterDefinition definition = ParticleMeshRotationTests.Definition();
        var rotation = definition.GetOrAddModule<MeshRotationModule>();
        rotation.AngularVelocity = Vector3Range.Constant(new Vector3(90f, 0f, 0f));
        rotation.Bindings["angular_velocity"] = new ParticleParameterBinding("spin", ParticleBindingMode.Multiply);
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(definition);
        asset.Parameters.Add(new ParticleParameter { Name = "spin", DefaultNumber = declared });
        Assert.Empty(asset.Validate());
        var instance = new ParticleRuntimeInstance(asset, 5u);
        Assert.True(instance.Parameters.TrySet("spin", ParticleParameterValue.From(1f)));

        instance.Emit(1);
        for (int step = 0; step < 60; step++)
        {
            instance.Step(60);
        }

        ParticleMeshRotationTests.Same(
            Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2), ParticleMeshRotationTests.Drawn(instance.Emitters[0]));
    }

    [Fact]
    public void A_Ribbon_Axis_Brought_To_Zero_Leaves_Finite_Vertices()
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Comet", Duration = 100f, MaxParticles = 1 };
        emitter.GetOrAddModule<RateModule>().Rate = 0f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(50f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(4f);
        var ribbon = new RibbonModule { LifetimeSeconds = 0.5f, MaxPoints = 32, Width = 0.4f, Alignment = RibbonAlignment.Axis, WidthAxis = Vector3.UnitY };
        ribbon.Bindings["width_axis"] = new ParticleParameterBinding("axis", ParticleBindingMode.Multiply);
        emitter.Modules.Add(ribbon);
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(emitter);
        asset.Parameters.Add(new ParticleParameter { Name = "axis", Type = ParticleParameterType.Vector, DefaultVector = Vector3.One });
        Assert.Empty(asset.Validate());
        var instance = new ParticleRuntimeInstance(asset, 5u);
        Assert.True(instance.Parameters.TrySet("axis", ParticleParameterValue.From(Vector3.Zero)));
        instance.Emit(1);
        for (int step = 0; step < 60; step++)
        {
            instance.Step(60);
        }

        var quads = new ParticleExplicitQuadBuffer();
        var packets = new List<ParticleRenderPacket>();
        ParticleRenderPacketExtractor.Extract(instance, ParticleView.At(new Vector3(0f, 0f, 10f)), Color.White, Vector3.One, packets, quads);

        ParticleRenderPacket packet = packets[0];
        Assert.True(packet.QuadCount > 0);
        for (int quad = 0; quad < packet.QuadCount; quad++)
        {
            foreach (var vertex in quads.Get(packet.ExplicitQuadIndex + quad))
            {
                Assert.True(float.IsFinite(vertex.Position.X) && float.IsFinite(vertex.Position.Y) && float.IsFinite(vertex.Position.Z), $"{vertex.Position}");
            }
        }
    }

    [Theory]
    [InlineData("""{ "x": 1, "y": 2 }""")]
    [InlineData("""{ "r": 300, "g": 0, "b": 0, "a": 0 }""")]
    [InlineData("1e60")]
    public void A_Malformed_Value_Of_An_Entity_Names_The_Component_And_The_Parameter(string value)
    {
        var saved = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { RootComponent = new ParticleSystemComponent() }, saved);
        JObject node = saved.Descendants().OfType<JObject>().First(static candidate => candidate.ContainsKey("particle_effect_asset_id"));
        node["parameters"] = JObject.Parse($$"""{ "push": {{value}} }""");

        var error = Assert.Throws<InvalidOperationException>(() => new ParticleSystemComponent().Load(node));

        Assert.StartsWith("ParticleSystemComponent.parameters.push:", error.Message);
    }
}
