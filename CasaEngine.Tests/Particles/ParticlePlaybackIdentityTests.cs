using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// Read identity of the particle playback (ADR-0356 P7): the particles of the sample files and of default circle emitters, played
/// by whole steps with a fixed seed, are the ones the runtime produced before the shape and velocity additions, with a
/// zero tolerance.
/// The reference was captured from the runtime of <c>chantier/effect-assets</c> at 634178259, before any change of the particle
/// runtime. Each reference is a 64-bit FNV-1a hash of the raw bits of every particle field, of the alive count and of the
/// random state after every step, plus the final random state and alive count in clear. The hash holds the exact bits of
/// <see cref="MathF"/> results, so it is tied to the platform and runtime the reference was captured on (x64, .NET 9).
/// The captured runtime left a particle at its start values until its first update; it is now born with its curves
/// (ADR-0460). A particle of age 0 is therefore hashed with its start values, which keeps the reference as captured and shows
/// that nothing else moved; <see cref="ParticleBirthCurvesTests"/> covers the values at birth.
/// </summary>
public class ParticlePlaybackIdentityTests
{
    private const int Cadence = 15;
    private const int StepCount = 60;
    private const uint Seed = 20261215u;

    private readonly record struct Reference(ulong Hash, uint FinalRandomState, int FinalAliveCount, int Observations);

    private static readonly Dictionary<string, Reference> References = new()
    {
        ["Circle_Default|Entity"] = new Reference(0xA683DC3EC829ADFFUL, 1330117800u, 18, 1280),
        ["Circle_Default|Identity"] = new Reference(0x540B05C7DA12F44AUL, 1330117800u, 18, 1280),
        ["Circle_Local|Entity"] = new Reference(0x6363521C7AB916E1UL, 1330117800u, 18, 1280),
        ["Circle_Local|Identity"] = new Reference(0x6363521C7AB916E1UL, 1330117800u, 18, 1280),
        ["Circle_ZeroRadius|Entity"] = new Reference(0x09FCD64AC0431D8DUL, 1330117800u, 18, 1280),
        ["Circle_ZeroRadius|Identity"] = new Reference(0x424226E7DED8B879UL, 1330117800u, 18, 1280),
        ["FireLoop_Minimal|Entity"] = new Reference(0xC93F48AD95D26453UL, 467821051u, 18, 957),
        ["FireLoop_Minimal|Identity"] = new Reference(0x16AFF76AE345F2C1UL, 467821051u, 18, 957),
        ["SmokePuff_Minimal|Entity"] = new Reference(0x816DF54010125C56UL, 2243944787u, 0, 213),
        ["SmokePuff_Minimal|Identity"] = new Reference(0x70A8518DEB690E86UL, 2243944787u, 0, 213),
        ["SparkBurst_Additive|Entity"] = new Reference(0xB83D1445E565874AUL, 3558742273u, 0, 219),
        ["SparkBurst_Additive|Identity"] = new Reference(0x83305224E1520AB8UL, 3558742273u, 0, 219),
    };

    public static IEnumerable<object[]> Cases()
    {
        foreach (string caseName in new[] { "FireLoop_Minimal", "SmokePuff_Minimal", "SparkBurst_Additive", "Circle_Default", "Circle_ZeroRadius", "Circle_Local" })
        {
            foreach (string matrixName in new[] { "Identity", "Entity" })
            {
                yield return new object[] { caseName, matrixName };
            }
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Playback_IsIdenticalToTheCapturedReference(string caseName, string matrixName)
    {
        Reference actual = Capture(caseName, matrixName);
        string key = caseName + "|" + matrixName;
        string literal = $"[\"{key}\"] = new Reference(0x{actual.Hash:X16}UL, {actual.FinalRandomState}u, {actual.FinalAliveCount}, {actual.Observations}),";

        Assert.True(actual.Observations > 0, "The case must produce particles. " + literal);
        Assert.True(References.TryGetValue(key, out Reference expected), "No reference for this case. Captured: " + literal);
        Assert.True(expected == actual, "The playback differs from the reference. Captured: " + literal);
    }

    private static Reference Capture(string caseName, string matrixName)
    {
        Matrix matrix = matrixName == "Identity"
            ? Matrix.Identity
            : Matrix.CreateScale(2.5f) * Matrix.CreateFromYawPitchRoll(0.7f, -0.4f, 0.3f) * Matrix.CreateTranslation(3.0f, -2.0f, 5.0f);

        List<ParticleEmitterDefinition> definitions = CreateDefinitions(caseName);
        ulong hash = 14695981039346656037UL;
        uint finalRandomState = 0u;
        int finalAliveCount = 0;
        int observations = 0;

        for (int emitterIndex = 0; emitterIndex < definitions.Count; emitterIndex++)
        {
            var emitter = new ParticleEmitterRuntime(definitions[emitterIndex], Seed + (uint)emitterIndex);
            emitter.WorldMatrix = matrix;
            emitter.Play();
            for (int step = 0; step < StepCount; step++)
            {
                emitter.Step(Cadence);
                Mix(ref hash, emitter.AliveCount);
                Mix(ref hash, emitter.RandomState);
                for (int slot = 0; slot < emitter.AliveCount; slot++)
                {
                    MixParticle(ref hash, in emitter.Particles[emitter.AliveParticleIndices[slot]]);
                    observations++;
                }
            }

            finalRandomState = emitter.RandomState;
            finalAliveCount += emitter.AliveCount;
        }

        return new Reference(hash, finalRandomState, finalAliveCount, observations);
    }

    private static List<ParticleEmitterDefinition> CreateDefinitions(string caseName)
    {
        switch (caseName)
        {
            case "Circle_Default":
                return new List<ParticleEmitterDefinition> { CreateCircle(radius: 1.0f, ParticleSimulationSpace.World) };
            case "Circle_ZeroRadius":
                return new List<ParticleEmitterDefinition> { CreateCircle(radius: 0.0f, ParticleSimulationSpace.World) };
            case "Circle_Local":
                return new List<ParticleEmitterDefinition> { CreateCircle(radius: 0.5f, ParticleSimulationSpace.Local) };
            default:
                string path = Path.Combine(FindRepositoryRoot(), "Projects", "SampleProject", "Particles", caseName + ".particle");
                var asset = new ParticleEffectAsset();
                asset.Load(JObject.Parse(File.ReadAllText(path)));
                return new List<ParticleEmitterDefinition>(asset.Emitters);
        }
    }

    private static ParticleEmitterDefinition CreateCircle(float radius, ParticleSimulationSpace space)
    {
        var definition = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Looping = true,
            Duration = 2.0f,
            MaxParticles = 200,
        };
        definition.GetOrAddModule<RateModule>().Rate = 20.0f;
        definition.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 3, CountMax = 6 });
        definition.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        definition.GetOrAddModule<ShapeModule>().Radius = radius;
        definition.FindModule<ParticleModule>().Lifetime = new FloatRange(0.5f, 1.5f);
        definition.FindModule<ParticleModule>().Speed = new FloatRange(0.5f, 2.0f);
        definition.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.1f, 0.2f), new Vector2(0.3f, 0.5f));
        definition.SimulationSpace = space;
        definition.GetOrAddModule<DragModule>().Drag = 0.5f;
        return definition;
    }

    private static void MixParticle(ref ulong hash, in Particle particle)
    {
        Mix(ref hash, particle.Position);
        Mix(ref hash, particle.Velocity);
        Mix(ref hash, particle.InitialVelocity);
        bool newborn = particle.Age == 0.0f;
        Vector2 size = newborn ? particle.StartSize : particle.Size;
        Mix(ref hash, size.X);
        Mix(ref hash, size.Y);
        Mix(ref hash, particle.StartSize.X);
        Mix(ref hash, particle.StartSize.Y);
        Mix(ref hash, particle.Rotation);
        Mix(ref hash, newborn ? particle.StartColor.A / 255.0f : particle.Alpha);
        Mix(ref hash, particle.Age);
        Mix(ref hash, particle.Lifetime);
        Mix(ref hash, particle.AgeSteps);
        Mix(ref hash, particle.LifeSteps);
        Mix(ref hash, particle.FlipbookFrame);
        Mix(ref hash, (newborn ? particle.StartColor : particle.Color).PackedValue);
        Mix(ref hash, particle.FlipX ? 1 : 0);
        Mix(ref hash, particle.FlipY ? 1 : 0);
    }

    private static void Mix(ref ulong hash, Vector3 value)
    {
        Mix(ref hash, value.X);
        Mix(ref hash, value.Y);
        Mix(ref hash, value.Z);
    }

    private static void Mix(ref ulong hash, float value) => Mix(ref hash, BitConverter.SingleToUInt32Bits(value));

    private static void Mix(ref ulong hash, int value) => Mix(ref hash, (uint)value);

    private static void Mix(ref ulong hash, uint value)
    {
        for (int shift = 0; shift < 32; shift += 8)
        {
            hash ^= (value >> shift) & 0xFFu;
            hash *= 1099511628211UL;
        }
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
