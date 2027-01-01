using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The intensity of the colour keys of a particle gradient: version 7 format, default and evaluation (ADR-0397).</summary>
public sealed class ParticleHdrColorFormatTests
{
    private static JObject Save(ParticleEffectAsset asset)
    {
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static ParticleEffectAsset Load(JObject node)
    {
        var asset = new ParticleEffectAsset();
        asset.Load(node);
        return asset;
    }

    private static void LoadEmitters(string json) => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), JObject.Parse(json));

    private static ParticleEffectAsset HdrAsset()
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        var start = new ColorGradient();
        start.AddColorKey(0f, new Color(255, 192, 128), 2f);
        start.AddColorKey(1f, new Color(255, 64, 0));
        emitter.FindModule<ParticleModule>().StartColor = start;
        var lifetime = new ColorGradient();
        lifetime.AddColorKey(0f, Color.White, 4f);
        lifetime.AddColorKey(1f, Color.White, 0.5f);
        emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = lifetime;
        asset.Emitters.Add(emitter);
        return asset;
    }

    private static string Gradient(int version, string intensity)
        => $"{{\"version\":{version},\"emitters\":[{{\"simulation\":{{\"color_over_lifetime\":{{\"color_keys\":[{{\"time\":0,\"color\":{{\"r\":255,\"g\":255,\"b\":255,\"a\":255}}{intensity}}}],\"alpha_keys\":[]}}}}}}]}}";

    [Fact]
    public void Intensities_AreWrittenAtVersion7_OnlyWhereTheyDifferFromOne_AndReadBack()
    {
        JObject saved = Save(HdrAsset());
        Assert.Equal(ParticleEffectAsset.HdrColorVersion, (int)saved["version"]!);
        Assert.Equal(ParticleEffectAsset.HdrColorVersion, (int)saved["schema_version"]!);
        var startKeys = (JArray)saved["emitters"]![0]!["initial"]!["start_color"]!["color_keys"]!;
        Assert.Equal(2f, (float)startKeys[0]!["intensity"]!);
        Assert.Null(startKeys[1]!["intensity"]);

        ParticleEffectAsset loaded = Load(saved);
        Assert.Equal(2f, loaded.Emitters[0].FindModule<ParticleModule>().StartColor.ColorKeys[0].Intensity);
        Assert.Equal(1f, loaded.Emitters[0].FindModule<ParticleModule>().StartColor.ColorKeys[1].Intensity);
        Assert.Equal(0.5f, loaded.Emitters[0].GetOrAddModule<ColorOverLifeModule>().Gradient.ColorKeys[1].Intensity);
        JObject again = Save(loaded);
        Assert.True(JToken.DeepEquals(saved, again), saved + "\n----\n" + again);
    }

    [Fact]
    public void AGradientWithoutIntensity_IsWrittenAsBefore()
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Fire();
        asset.Emitters.Add(emitter);
        JObject saved = Save(asset);
        Assert.Equal(ParticleEffectAsset.LegacyWriteVersion, (int)saved["version"]!);
        Assert.DoesNotContain("intensity", saved.ToString(Formatting.None), StringComparison.Ordinal);

        // A key of intensity 1 is the key it was: same equality, same colour.
        Assert.Equal(new ColorGradientKey(0.5f, Color.Red), new ColorGradientKey(0.5f, Color.Red, 1f));
        Assert.Equal(1f, default(ColorGradientKey).Intensity);
    }

    [Fact]
    public void AnIntensityUnderVersion6_IsRefusedWithItsPath()
    {
        var error = Assert.Throws<JsonSerializationException>(() => LoadEmitters(Gradient(6, ",\"intensity\":2")));
        Assert.Equal("emitters[0].simulation.color_over_lifetime.color_keys[0].intensity: requires particle version 7.", error.Message);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("\"bright\"")]
    public void AnIntensityThatIsNotAFiniteNumberZeroOrMore_IsRefused(string value)
    {
        var error = Assert.Throws<JsonSerializationException>(() => LoadEmitters(Gradient(7, ",\"intensity\":" + value)));
        Assert.Contains("color_keys[0].intensity: must be a finite number, 0 or more.", error.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ColorGradientKey(0f, Color.White, float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ColorGradientKey(0f, Color.White, -0.5f));
    }

    [Fact]
    public void TheIntensity_IsInterpolatedLinearlyBetweenTheColourKeys_AndTheColourIsUnchanged()
    {
        ColorGradient lifetime = HdrAsset().Emitters[0].GetOrAddModule<ColorOverLifeModule>().Gradient;
        Assert.Equal(4f, lifetime.EvaluateIntensity(0f));
        Assert.Equal(2.25f, lifetime.EvaluateIntensity(0.5f), 5);
        Assert.Equal(0.5f, lifetime.EvaluateIntensity(1f));
        Assert.Equal(0.5f, lifetime.EvaluateIntensity(2f));
        Assert.Equal(1f, new ColorGradient().EvaluateIntensity(0.3f));

        // The colour of a gradient with intensities is that of the same gradient without them, at every time.
        ColorGradient plain = ColorGradient.Fire();
        var bright = new ColorGradient();
        foreach (ColorGradientKey key in plain.ColorKeys)
        {
            bright.AddColorKey(key.Time, key.Color, 3f);
        }

        foreach (AlphaGradientKey key in plain.AlphaKeys)
        {
            bright.AddAlphaKey(key);
        }

        for (int sample = 0; sample <= 64; sample++)
        {
            float time = sample / 64f;
            Assert.Equal(plain.Evaluate(time), bright.Evaluate(time));
        }
    }

    [Fact]
    public void Version7_IsRead()
    {
        Assert.Equal(7, ParticleEffectAsset.HdrColorVersion);
        Assert.True(ParticleEffectAssetJsonSerializer.CanMigrate(7));
    }
}
