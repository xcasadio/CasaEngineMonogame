using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The intensity a particle carries and the HDR colour factor of its packet (ADR-0397).</summary>
public sealed class ParticleHdrColorTests
{
    private static ParticleEffectAsset CreateAsset(ColorGradient start, ColorGradient lifetime, int rate = 0)
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Duration = 100.0f, MaxParticles = 64 };
        emitter.GetOrAddModule<RateModule>().Rate = rate;
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        emitter.GetOrAddModule<ShapeModule>().Radius = 1.0f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2.0f);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(1.0f, 3.0f);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        emitter.FindModule<ParticleModule>().StartColor = start;
        emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = lifetime;
        asset.Emitters.Add(emitter);
        return asset;
    }

    private static ColorGradient Intensities(Color color, float first, float last)
    {
        var gradient = new ColorGradient();
        gradient.AddColorKey(0.0f, color, first);
        gradient.AddColorKey(1.0f, color, last);
        return gradient;
    }

    private static Particle First(ParticleRuntimeInstance instance)
        => instance.Emitters[0].Particles[instance.Emitters[0].AliveParticleIndices[0]];

    [Fact]
    public void TheStartIntensity_IsThatOfTheStartColourAtZero()
    {
        // The start colour is evaluated at 0, as the colour (R4): its last key does not count.
        var instance = new ParticleRuntimeInstance(CreateAsset(Intensities(Color.White, 2f, 6f), ColorGradient.White));
        instance.Emit(1);
        Assert.Equal(2f, First(instance).ColorIntensity);

        instance.Update(1.0f);
        Assert.Equal(2f, First(instance).ColorIntensity);
    }

    [Fact]
    public void TheIntensity_FollowsTheLifetimeGradientAtTheRelativeAge()
    {
        var instance = new ParticleRuntimeInstance(CreateAsset(Intensities(Color.White, 2f, 2f), Intensities(Color.White, 4f, 0f)));
        instance.Emit(1);
        instance.Update(0.5f);

        // A quarter of a life of 2 s: 4 + (0 - 4) × 0.25 = 3, times 2 for the start colour.
        Assert.Equal(6f, First(instance).ColorIntensity, 5);

        var stepped = new ParticleRuntimeInstance(CreateAsset(Intensities(Color.White, 1f, 1f), Intensities(Color.White, 4f, 0f)));
        stepped.Emit(1);
        stepped.Step(4);
        stepped.Step(4);
        Particle particle = First(stepped);
        float relativeAge = particle.Age / particle.Lifetime;
        Assert.Equal(4f - 4f * relativeAge, particle.ColorIntensity, 5);
    }

    [Fact]
    public void Intensities_LeaveTheRandomSequenceAndTheColoursAsTheyWere()
    {
        var plain = new ParticleRuntimeInstance(CreateAsset(ColorGradient.Fire(), ColorGradient.Smoke(), rate: 20), 77u);
        ColorGradient brightFire = ColorGradient.Fire();
        var brightStart = new ColorGradient();
        foreach (ColorGradientKey key in brightFire.ColorKeys)
        {
            brightStart.AddColorKey(key.Time, key.Color, 3f);
        }

        foreach (AlphaGradientKey key in brightFire.AlphaKeys)
        {
            brightStart.AddAlphaKey(key);
        }

        var bright = new ParticleRuntimeInstance(CreateAsset(brightStart, ColorGradient.Smoke(), rate: 20), 77u);
        plain.Play();
        bright.Play();
        for (int step = 0; step < 30; step++)
        {
            plain.Step(15);
            bright.Step(15);
        }

        ParticleEmitterRuntime a = plain.Emitters[0];
        ParticleEmitterRuntime b = bright.Emitters[0];
        Assert.Equal(a.AliveParticleIndices.ToArray(), b.AliveParticleIndices.ToArray());
        Assert.NotEmpty(a.AliveParticleIndices.ToArray());
        foreach (int index in a.AliveParticleIndices)
        {
            Assert.Equal(a.Particles[index].Position, b.Particles[index].Position);
            Assert.Equal(a.Particles[index].Velocity, b.Particles[index].Velocity);
            Assert.Equal(a.Particles[index].Color, b.Particles[index].Color);
            Assert.Equal(a.Particles[index].Alpha, b.Particles[index].Alpha);
            Assert.Equal(1f, a.Particles[index].ColorIntensity);
            Assert.Equal(3f, b.Particles[index].ColorIntensity);
        }
    }

    [Fact]
    public void ThePacket_CarriesTheIntensityTimesTheFactorOfTheElement_AndOneByDefault()
    {
        var instance = new ParticleRuntimeInstance(CreateAsset(Intensities(new Color(200, 100, 50), 3f, 3f), ColorGradient.White));
        instance.Emit(1);
        var packets = new List<ParticleRenderPacket>();

        ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, packets);
        Assert.Equal(new Vector3(3f), packets[0].ColorScale);
        Color eightBit = packets[0].Color;

        ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, new Vector3(2f, 1f, 0.5f), packets);
        Assert.Equal(new Vector3(6f, 3f, 1.5f), packets[0].ColorScale);
        Assert.Equal(eightBit, packets[0].Color);

        Assert.Equal(Vector3.One, default(ParticleRenderPacket).ColorScale);
        Assert.Equal(1f, default(Particle).ColorIntensity);
    }

    [Fact]
    public void BirthUpdateAndExtraction_AllocateNothing()
    {
        var instance = new ParticleRuntimeInstance(CreateAsset(Intensities(Color.White, 2f, 2f), Intensities(Color.White, 4f, 0f), rate: 30));
        var packets = new List<ParticleRenderPacket>(128);
        instance.Play();
        for (int step = 0; step < 30; step++)
        {
            instance.Step(15);
            ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, new Vector3(2f), packets);
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            instance.Step(15);
            ParticleRenderPacketExtractor.Extract(instance, Vector3.Zero, Color.White, new Vector3(2f), packets);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    /// <summary>
    /// The factor of a quad as the shader reads it, (factor / k, k): a negative or non-finite component is drawn as 0, as the
    /// factor of a <c>Mesh</c> particle is, and the factor 1 is exactly (1, 1, 1, 1).
    /// </summary>
    [Theory]
    [InlineData(1f, 1f, 1f, 1f, 1f, 1f, 1f)]
    [InlineData(2f, 1f, 0.5f, 1f, 0.5f, 0.25f, 2f)]
    [InlineData(-2f, 0.5f, 0.25f, 0f, 0.5f, 0.25f, 1f)]
    [InlineData(-1f, -1f, 4f, 0f, 0f, 1f, 4f)]
    [InlineData(float.NaN, float.PositiveInfinity, 0.5f, 0f, 0f, 0.5f, 1f)]
    public void TheFactorOfAQuad_DrawsANegativeComponentAsZero(float x, float y, float z, float ex, float ey, float ez, float ek)
    {
        Vector4 scale = ParticleVertex.HdrScale(new Vector3(x, y, z));

        Assert.Equal(new Vector4(ex, ey, ez, ek), scale);
    }
}
