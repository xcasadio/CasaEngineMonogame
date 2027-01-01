using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>A setting that changes nothing when the emitter is built is still read once it is changed while it plays.</summary>
public sealed class ParticleLiveDefinitionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANeutralSettingChangedWhilePlaying_Acts(bool stepped)
    {
        var definition = new ParticleEmitterDefinition { MaxParticles = 1 };
        definition.Emission.RateOverTime = 0f;
        definition.Initial.Lifetime = FloatRange.Constant(10f);
        definition.Initial.Speed = FloatRange.Constant(2f);
        definition.Initial.Size = Vector2Range.Constant(Vector2.One);
        definition.Renderer.Flipbook.Columns = 4;
        var emitter = new ParticleEmitterRuntime(definition);
        emitter.Play();
        Assert.Equal(1, emitter.Emit(1));

        definition.Simulation.SizeOverLifetime = FloatCurve.Constant(3f);
        definition.Simulation.AlphaOverLifetime = FloatCurve.Constant(0.5f);
        definition.Simulation.ColorOverLifetime = ColorGradient.Constant(Color.Red);
        definition.Simulation.Damping = new Vector3(1f);
        definition.Renderer.Flipbook.FrameCount = 4;
        definition.Renderer.Flipbook.FramesPerSecond = 4f;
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
        definition.Simulation.SizeOverLifetime = FloatCurve.Constant(1f);
        definition.Simulation.AlphaOverLifetime = FloatCurve.Constant(1f);
        definition.Simulation.ColorOverLifetime = ColorGradient.White;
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
