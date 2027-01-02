using CasaEngine.Framework.Particles.Authoring;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The particle effect shipped with the particle modules demo loads and has the parameters the demo sets.</summary>
public sealed class DemoParticleFilesTests
{
    [Fact]
    public void TheParameterFountain_LoadsWithItsParameters()
    {
        var effect = new ParticleEffectAsset();
        effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(ContentFolder(), "Particles", "parameter_fountain.particle"))));

        Assert.Equal(ParticleParameterType.Number, effect.FindParameter("density").Type);
        Assert.Equal(ParticleParameterType.Color, effect.FindParameter("tint").Type);
    }

    private static string ContentFolder()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName, "CasaEngine.Demos", "Content");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("CasaEngine.Demos/Content not found above the test output.");
    }
}
