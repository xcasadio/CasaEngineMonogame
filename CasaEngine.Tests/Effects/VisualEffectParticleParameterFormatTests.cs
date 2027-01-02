using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

public sealed class VisualEffectParticleParameterFormatTests
{
    private static VisualEffectAsset Load(JObject node)
    {
        var asset = new VisualEffectAsset();
        VisualEffectAssetJsonSerializer.Load(asset, node);
        return asset;
    }

    private static JObject Save(VisualEffectAsset asset)
    {
        var node = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static VisualEffectAsset Effect()
    {
        var particles = new VisualEffectParticlesElement { ParticleAssetId = Guid.NewGuid() };
        particles.Parameters["density"] = new VisualEffectParticleParameter { Parameter = "power" };
        particles.Parameters["push"] = new VisualEffectParticleParameter { Parameters = ["power", "", "power"] };
        particles.Parameters["tint"] = new VisualEffectParticleParameter { Value = [1f, 0.5f, 0f, 1f] };
        particles.Parameters["size"] = new VisualEffectParticleParameter { Value = [2f] };
        var asset = new VisualEffectAsset();
        asset.Parameters.Add(new VisualEffectParameter("power", 1f));
        asset.Elements.Add(particles);
        return asset;
    }

    [Fact]
    public void ParticleParameters_AreWrittenInVersion18AndReadBack()
    {
        JObject saved = Save(Effect());

        Assert.Equal(18, (int)saved["version"]!);
        VisualEffectAsset loaded = Load((JObject)saved.DeepClone());
        Assert.Empty(loaded.LoadErrors);
        var element = Assert.IsType<VisualEffectParticlesElement>(Assert.Single(loaded.Elements));
        Assert.Equal(["density", "push", "size", "tint"], element.Parameters.Keys.Order());
        Assert.Equal("power", element.Parameters["density"].Parameter);
        Assert.Equal(["power", "", "power"], element.Parameters["push"].Parameters!);
        Assert.Equal([1f, 0.5f, 0f, 1f], element.Parameters["tint"].Value!);
        Assert.Equal([2f], element.Parameters["size"].Value!);
        Assert.Equal(saved["elements"]!.ToString(), Save(loaded)["elements"]!.ToString());
    }

    [Fact]
    public void ParticleParameters_InAnOlderVersion_AreRefusedWithTheirPath()
    {
        JObject saved = Save(Effect());
        saved["version"] = 17;

        Assert.Contains(Load(saved).LoadErrors, error => error.ToString()!.Contains("elements[0].parameters")
            && error.ToString()!.Contains("requires visual effect version 18"));
    }

    [Fact]
    public void AProjectEffect_IsNotRewrittenAsVersion18()
    {
        string[] files = Directory.GetFiles(Path.Combine(TestRepository.FindRoot(), "Projects"), "*.vfx", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        foreach (string file in files)
        {
            JObject saved = Save(Load(JObject.Parse(File.ReadAllText(file))));
            Assert.True((int)saved["version"]! < 18, file);
            Assert.DoesNotContain("\"parameters\": {", saved["elements"]!.ToString());
        }
    }
}
