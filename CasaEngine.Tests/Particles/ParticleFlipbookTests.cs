using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

public class ParticleFlipbookTests
{
    [Fact]
    public void ResolveFlipbookFrame_UsesLifetimeCurveWhenFpsIsZero()
    {
        var flipbook = new FlipbookModule
        {
            Columns = 4,
            Rows = 2,
            FrameCount = 8,
            FrameOverLifetime = FloatCurve.FadeIn(),
        };

        int frame = ParticleEmitterRuntime.ResolveFlipbookFrame(flipbook, 0, 0.25f, 0.5f);

        Assert.Equal(4, frame);
    }

    [Fact]
    public void ResolveFlipbookFrame_UsesFpsAndWrapsFromRandomStartFrame()
    {
        var flipbook = new FlipbookModule
        {
            Columns = 2,
            Rows = 2,
            FrameCount = 4,
            FramesPerSecond = 8.0f,
        };

        int frame = ParticleEmitterRuntime.ResolveFlipbookFrame(flipbook, 3, 0.25f, 0.0f);

        Assert.Equal(1, frame);
    }

    [Fact]
    public void Update_AdvancesParticleFlipbookFrame()
    {
        ParticleEmitterDefinition definition = CreateDefinition();
        definition.GetOrAddModule<FlipbookModule>().Columns = 4;
        definition.GetOrAddModule<FlipbookModule>().Rows = 1;
        definition.GetOrAddModule<FlipbookModule>().FrameCount = 4;
        definition.GetOrAddModule<FlipbookModule>().FramesPerSecond = 4.0f;
        var runtime = new ParticleEmitterRuntime(definition);
        runtime.Emit(1);

        runtime.Update(0.5f);

        Assert.Equal(2, runtime.GetParticle(0).FlipbookFrame);
    }

    [Fact]
    public void Extract_WritesFlipbookDataToRenderPacket()
    {
        var asset = new ParticleEffectAsset();
        ParticleEmitterDefinition definition = CreateDefinition();
        definition.GetOrAddModule<FlipbookModule>().Columns = 3;
        definition.GetOrAddModule<FlipbookModule>().Rows = 2;
        definition.GetOrAddModule<FlipbookModule>().FrameCount = 6;
        asset.Emitters.Add(definition);
        var runtime = new ParticleRuntimeInstance(asset);
        runtime.Emit(1);
        ref Particle particle = ref runtime.Emitters[0].GetParticle(0);
        particle.FlipbookFrame = 5;
        var packets = new List<ParticleRenderPacket>();

        ParticleRenderPacketExtractor.Extract(runtime, Vector3.Zero, Color.White, packets);

        Assert.Single(packets);
        Assert.Equal(3, packets[0].FlipbookColumns);
        Assert.Equal(2, packets[0].FlipbookRows);
        Assert.Equal(5, packets[0].FlipbookFrameIndex);
    }

    [Fact]
    public void Renderer_CalculatesUvRectangleFromFlipbookFrame()
    {
        var packet = new ParticleRenderPacket
        {
            FlipbookColumns = 4,
            FlipbookRows = 2,
            FlipbookFrameIndex = 5,
        };

        ParticleRendererComponent.GetFlipbookTextureCoordinates(
            packet,
            out Vector2 uvTopLeft,
            out Vector2 uvTopRight,
            out Vector2 uvBottomRight,
            out Vector2 uvBottomLeft);

        Assert.Equal(new Vector2(0.25f, 0.5f), uvTopLeft);
        Assert.Equal(new Vector2(0.5f, 0.5f), uvTopRight);
        Assert.Equal(new Vector2(0.5f, 1.0f), uvBottomRight);
        Assert.Equal(new Vector2(0.25f, 1.0f), uvBottomLeft);
    }

    private static ParticleEmitterDefinition CreateDefinition()
    {
        var definition = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Duration = 10.0f,
            MaxParticles = 4,
        };

        definition.GetOrAddModule<RateModule>().Rate = 0.0f;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(10.0f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().Rotation = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0.0f);
        definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        definition.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.White);
        definition.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        definition.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Constant(Color.White);
        return definition;
    }
}