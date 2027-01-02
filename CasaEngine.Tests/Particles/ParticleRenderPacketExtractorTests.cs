using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

public class ParticleRenderPacketExtractorTests
{
    [Fact]
    public void Extract_ClearsDestinationAndWritesParticleRenderData()
    {
        Guid textureAssetId = Guid.NewGuid();
        ParticleRuntimeInstance runtime = CreateRuntime(textureAssetId);
        runtime.Emit(1);
        ref Particle particle = ref runtime.Emitters[0].GetParticle(0);
        particle.Position = new Vector3(0.0f, 3.0f, 4.0f);
        particle.Size = new Vector2(2.0f, 3.0f);
        particle.Rotation = 0.25f;
        particle.Color = new Color(100, 150, 200, 255);
        particle.Alpha = 0.5f;
        var packets = new List<ParticleRenderPacket>
        {
            new(),
        };

        int packetCount = ParticleRenderPacketExtractor.Extract(runtime, Vector3.Zero, new Color(128, 255, 128, 128), packets);

        Assert.Equal(1, packetCount);
        Assert.Single(packets);
        ParticleRenderPacket packet = packets[0];
        Assert.Equal(new Vector3(0.0f, 3.0f, 4.0f), packet.Position);
        Assert.Equal(new Vector2(2.0f, 3.0f), packet.Size);
        Assert.Equal(0.25f, packet.Rotation);
        Assert.Equal(50, packet.Color.R);
        Assert.Equal(150, packet.Color.G);
        Assert.Equal(100, packet.Color.B);
        Assert.Equal(64, packet.Color.A);
        Assert.Equal(0.2509804f, packet.Alpha, 5);
        Assert.Equal(textureAssetId, packet.TextureAssetId);
        Assert.Equal(ParticleBlendMode.Additive, packet.BlendMode);
        Assert.Equal(ParticleSortMode.Distance, packet.SortMode);
        Assert.True(packet.DepthTest);
        Assert.False(packet.DepthWrite);
        Assert.Equal(3001, packet.RenderQueue);
        Assert.Equal(2, packet.Layer);
        Assert.Equal(25.0f, packet.DistanceToCameraSquared);
    }

    [Fact]
    public void Extract_ReturnsNoPacketsForDeadParticles()
    {
        ParticleRuntimeInstance runtime = CreateRuntime(Guid.Empty);
        var packets = new List<ParticleRenderPacket>();

        int packetCount = ParticleRenderPacketExtractor.Extract(runtime, Vector3.Zero, Color.White, packets);

        Assert.Equal(0, packetCount);
        Assert.Empty(packets);
    }

    private static ParticleRuntimeInstance CreateRuntime(Guid textureAssetId)
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            MaxParticles = 4,
        };

        emitter.FindModule<DrawModule>().TextureAssetId = textureAssetId;
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Additive;
        emitter.FindModule<DrawModule>().SortMode = ParticleSortMode.Distance;
        emitter.FindModule<DrawModule>().RenderQueue = 3001;
        emitter.FindModule<DrawModule>().Layer = 2;
        emitter.FindModule<DrawModule>().DepthTest = true;
        emitter.FindModule<DrawModule>().DepthWrite = false;
        emitter.GetOrAddModule<RateModule>().Rate = 0.0f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(10.0f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Color.White);
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(1.0f);
        emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Constant(Color.White);
        asset.Emitters.Add(emitter);
        return new ParticleRuntimeInstance(asset);
    }
}