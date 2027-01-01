using CasaEngine.Framework.Effects;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The effects shipped with the visual effect asset demo load and are valid.</summary>
public sealed class DemoEffectFilesTests
{
    [Theory]
    [InlineData("character_fade.vfx", "CharacterFade", 2)]
    [InlineData("expanding_glow.vfx", "ExpandingGlow", 1)]
    [InlineData("impact_sparks.vfx", "ImpactSparks", 3)]
    [InlineData("projectile_ribbon.vfx", "ProjectileRibbon", 2)]
    [InlineData("arc_smoothing.vfx", "ArcSmoothing", 4)]
    public void AShippedEffect_LoadsAndIsValid(string fileName, string name, int elements)
    {
        var effect = new VisualEffectAsset();
        effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(EffectsFolder(), fileName))));

        Assert.Equal(name, effect.Name);
        Assert.Equal(elements, effect.Elements.Count);
        Assert.Empty(effect.Validate().Errors);
    }

    private static string EffectsFolder()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName, "CasaEngine.Demos", "Content", "Effects");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("CasaEngine.Demos/Content/Effects not found above the test output.");
    }
}
