using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The sample file <c>DustTrail_Minimal.particle</c>: it uses the additions of ADR-0356 and does what its demo shows.</summary>
public class ParticleSampleDustTrailTests
{
    private const int Cadence = 30;

    [Fact]
    public void TheFile_Loads_IsValid_AndUsesTheAdditions()
    {
        ParticleEffectAsset asset = LoadSample();

        Assert.Empty(asset.Validate());
        ParticleEmitterDefinition emitter = Assert.Single(asset.Emitters);
        Assert.Equal(140.0f, emitter.GetOrAddModule<ShapeModule>().ArcDegrees);
        Assert.Equal(new Vector3(90.0f, 180.0f, -70.0f), emitter.GetOrAddModule<ShapeModule>().RotationDegrees);
        Assert.True(emitter.GetOrAddModule<ShapeModule>().DirectionFromAngle);
        Assert.True(emitter.FindModule<ParticleModule>().UniformSize);
        Assert.False(emitter.GetOrAddModule<AddVelocityModule>().Velocity.IsZero);
        Assert.Equal(new Vector3(3.0f, 0.0f, 3.0f), emitter.GetOrAddModule<DampingModule>().Damping);
    }

    [Fact]
    public void TheFile_RewrittenByTheSerializer_GivesTheSameJson()
    {
        ParticleEffectAsset asset = LoadSample();
        var rewritten = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, rewritten);

        var reloaded = new ParticleEffectAsset();
        reloaded.Load(rewritten);
        var again = new JObject();
        ParticleEffectAssetJsonWriter.Save(reloaded, again);

        Assert.True(JToken.DeepEquals(rewritten, again));
        Assert.Equal(asset.Emitters[0].GetOrAddModule<ShapeModule>().ArcDegrees, reloaded.Emitters[0].GetOrAddModule<ShapeModule>().ArcDegrees);
        Assert.Equal(asset.Emitters[0].GetOrAddModule<AddVelocityModule>().Velocity.Max, reloaded.Emitters[0].GetOrAddModule<AddVelocityModule>().Velocity.Max);
        Assert.Equal(asset.Emitters[0].GetOrAddModule<DampingModule>().Damping, reloaded.Emitters[0].GetOrAddModule<DampingModule>().Damping);
    }

    [Fact]
    public void ThePuffs_LeaveOnAHorizontalArcBehindTheEmitter_RiseAndStaySquare()
    {
        ParticleEffectAsset asset = LoadSample();
        var emitter = new ParticleEmitterRuntime(asset.Emitters[0], 7u);
        emitter.Play();
        int observed = 0;

        for (int step = 0; step < 60; step++)
        {
            emitter.Step(Cadence);
            ReadOnlySpan<int> alive = emitter.AliveParticleIndices;
            for (int index = 0; index < alive.Length; index++)
            {
                Particle particle = emitter.Particles[alive[index]];
                // The arc is horizontal (the rise comes from VelocityAdd alone) and centred on -X, behind an emitter moving to +X.
                Assert.InRange(particle.InitialVelocity.Y, 0.6f - 0.001f, 1.0f + 0.001f);
                Assert.True(particle.InitialVelocity.X < 0.0f);
                Assert.Equal(particle.StartSize.X, particle.StartSize.Y);
                observed++;
            }
        }

        Assert.True(observed > 0);
    }

    [Fact]
    public void TheDamping_SlowsTheHorizontalSpeedOnly_AndTheRiseKeepsItsSpeed()
    {
        ParticleEffectAsset asset = LoadSample();
        var emitter = new ParticleEmitterRuntime(asset.Emitters[0], 7u);
        emitter.Emit(1);
        Particle born = emitter.Particles[emitter.AliveParticleIndices[0]];

        for (int step = 0; step < 6; step++)
        {
            emitter.Step(Cadence);
        }

        Particle later = emitter.Particles[emitter.AliveParticleIndices[0]];
        float expected = MathF.Exp(-3.0f * (6.0f / Cadence));
        Assert.Equal(born.InitialVelocity.X * expected, later.Velocity.X, 3);
        Assert.Equal(born.InitialVelocity.Z * expected, later.Velocity.Z, 3);
        Assert.Equal(born.InitialVelocity.Y, later.Velocity.Y, 5);
    }

    private static ParticleEffectAsset LoadSample()
    {
        string path = Path.Combine(FindRepositoryRoot(), "Projects", "SampleProject", "Particles", "DustTrail_Minimal.particle");
        var asset = new ParticleEffectAsset();
        asset.Load(JObject.Parse(File.ReadAllText(path)));
        return asset;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
