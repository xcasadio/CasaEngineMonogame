using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>A setting of a module that changes nothing when the emitter is built is still read once it is changed while it plays.</summary>
public sealed class ParticleLiveDefinitionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANeutralSettingChangedWhilePlaying_Acts(bool stepped)
    {
        var definition = new ParticleEmitterDefinition { Modules = { new RateModule() }, MaxParticles = 1 };
        definition.GetOrAddModule<RateModule>().Rate = 0f;
        definition.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(10f);
        definition.FindModule<ParticleModule>().Speed = FloatRange.Constant(2f);
        definition.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        definition.GetOrAddModule<FlipbookModule>().Columns = 4;
        // The stack is read when the runtime is built: the modules are there, with neutral values.
        definition.GetOrAddModule<SizeOverLifeModule>();
        definition.GetOrAddModule<AlphaOverLifeModule>();
        definition.GetOrAddModule<ColorOverLifeModule>();
        definition.GetOrAddModule<DampingModule>();
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();
        Assert.Equal(1, emitter.Emit(1));

        definition.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Constant(3f);
        definition.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(0.5f);
        definition.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Constant(Color.Red);
        definition.GetOrAddModule<DampingModule>().Damping = new Vector3(1f);
        definition.GetOrAddModule<FlipbookModule>().FrameCount = 4;
        definition.GetOrAddModule<FlipbookModule>().FramesPerSecond = 4f;
        if (stepped)
        {
            emitter.Step(2);
        }
        else
        {
            emitter.Update(0.5f);
        }

        Particle particle = emitter.Particles[emitter.AliveParticleIndices[0]];
        Assert.Equal(new Vector2(3f), particle.Size);
        Assert.Equal(Color.Red, particle.Color);
        Assert.Equal(0.5f, particle.Alpha);
        Assert.Equal(2f * MathF.Exp(-0.5f), particle.Velocity.Length(), 5);
        Assert.Equal(2, particle.FlipbookFrame);

        // Changed back to values that change nothing, the particle follows too.
        definition.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Constant(1f);
        definition.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1f);
        definition.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.White;
        if (stepped)
        {
            emitter.Step(2);
        }
        else
        {
            emitter.Update(0.5f);
        }

        particle = emitter.Particles[emitter.AliveParticleIndices[0]];
        Assert.Equal(Vector2.One, particle.Size);
        Assert.Equal(Color.White, particle.Color);
        Assert.Equal(1f, particle.Alpha);
    }
}
