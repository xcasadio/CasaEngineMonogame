using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The ribbon module in a version 8 file and its validation (ADR-0409).</summary>
public sealed class ParticleTrailFormatTests
{
    private static readonly (string Key, Action<ParticleTrailModule> Set)[] Settings =
    {
        ("min_vertex_distance", trail => trail.MinVertexDistance = 0.2f),
        ("max_points", trail => trail.MaxPoints = 32),
        ("width_over_trail", trail => { trail.WidthOverTrail = FloatCurve.Constant(1f); trail.WidthOverTrail.AddKey(1f, 0f); }),
        ("color_over_trail", trail => trail.ColorOverTrail = Glow()),
        ("texture_asset_id", trail => trail.TextureAssetId = Guid.Parse("6f0a3f52-1f0e-4a57-9c7d-2d0c6c1b0001")),
        ("texture_mode", trail => trail.TextureMode = RibbonTextureMode.RepeatPerSegment),
        ("alignment", trail => trail.Alignment = RibbonAlignment.Axis),
        ("width_axis", trail => trail.WidthAxis = new Vector3(1f, 0f, 0.5f)),
        ("jitter", trail => trail.Jitter = 0.1f),
        ("jitter_interval_seconds", trail => trail.JitterIntervalSeconds = 0.05f),
        ("inherit_particle_color", trail => trail.InheritParticleColor = false),
        ("die_with_particle", trail => trail.DieWithParticle = false),
        ("draw_particle", trail => trail.DrawParticle = false),
    };

    public static TheoryData<int> SettingIndices => new(Enumerable.Range(0, Settings.Length));

    private static ColorGradient Glow()
    {
        var gradient = new ColorGradient();
        gradient.AddColorKey(0f, new Color(255, 200, 100), 4f);
        gradient.AddColorKey(1f, new Color(255, 40, 0));
        gradient.AddAlphaKey(0f, 1f);
        gradient.AddAlphaKey(1f, 0f);
        return gradient;
    }

    private static ParticleEffectAsset Asset(ParticleTrailModule trail)
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(new ParticleEmitterDefinition { Name = "Comet", Trail = trail });
        return asset;
    }

    private static JObject Save(ParticleEffectAsset asset)
    {
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static string LoadError(JObject node)
        => Assert.Throws<JsonSerializationException>(() => new ParticleEffectAsset().Load(node)).Message;

    [Fact]
    public void ADefaultModule_WritesItsLifetimeAndWidthOnly_InVersion8()
    {
        ParticleEffectAsset asset = Asset(null);
        JObject without = Save(asset);
        asset.Emitters[0].Trail = new ParticleTrailModule();
        JObject with = Save(asset);

        Assert.Equal(2, (int)without["version"]!);
        Assert.Equal(8, (int)with["version"]!);
        var node = (JObject)with["emitters"]![0]!["trail"]!;
        Assert.Equal(new[] { "lifetime_seconds", "width" }, node.Properties().Select(property => property.Name));

        node.Parent!.Remove();
        with["version"] = with["schema_version"] = 2;
        Assert.True(JToken.DeepEquals(without, with));
    }

    [Theory]
    [MemberData(nameof(SettingIndices))]
    public void EachSetting_IsWrittenAlone_AndReadBack(int index)
    {
        var trail = new ParticleTrailModule { LifetimeSeconds = 0.3f, Width = 0.4f };
        Settings[index].Set(trail);
        ParticleEffectAsset asset = Asset(trail);
        Assert.Empty(asset.Validate());

        JObject saved = Save(asset);
        var node = (JObject)saved["emitters"]![0]!["trail"]!;
        Assert.Equal(new[] { "lifetime_seconds", "width", Settings[index].Key }.Order(), node.Properties().Select(property => property.Name).Order());
        var loaded = new ParticleEffectAsset();
        loaded.Load(saved);
        Assert.True(JToken.DeepEquals(saved, Save(loaded)));
        Assert.Equal(0.3f, loaded.Emitters[0].Trail.LifetimeSeconds);
        Assert.Equal(0.4f, loaded.Emitters[0].Trail.Width);
    }

    [Fact]
    public void TheModule_IsRefusedInAnOlderFile()
    {
        JObject node = Save(Asset(new ParticleTrailModule()));
        node["version"] = 7;

        Assert.Equal("emitters[0].trail: requires particle version 8.", LoadError(node));
    }

    [Theory]
    [InlineData("lifetime_seconds", "0", "lifetime_seconds must be finite and greater than zero.")]
    [InlineData("lifetime_seconds", null, "lifetime_seconds: expected a finite single-precision number.")]
    [InlineData("width", "-0.1", "width must be finite and greater than zero.")]
    [InlineData("width", null, "width: expected a finite single-precision number.")]
    [InlineData("min_vertex_distance", "-1", "min_vertex_distance must be finite and non-negative.")]
    [InlineData("max_points", "1", "max_points must be from 2 to 256, but is 1.")]
    [InlineData("max_points", "257", "max_points must be from 2 to 256, but is 257.")]
    [InlineData("max_points", "2.5", "max_points: expected an integer.")]
    [InlineData("max_points", "128", "max_points: 1000 ribbons of 128 points make 128000 points, above the limit of 65536 for an emitter.")]
    [InlineData("width_over_trail", "{\"keys\":[{\"time\":0,\"value\":-1}]}", "width_over_trail cannot have negative values.")]
    [InlineData("width_over_trail", "3", "width_over_trail: expected an object with at least one key.")]
    [InlineData("color_over_trail", "3", "color_over_trail: expected an object with color_keys and alpha_keys.")]
    [InlineData("texture_asset_id", "\"smoke\"", "texture_asset_id: expected the id of an asset.")]
    [InlineData("texture_mode", "\"tile\"", "texture_mode: must be stretch, repeat_per_segment, but is \"tile\".")]
    [InlineData("alignment", "\"world\"", "alignment: must be camera, axis, but is \"world\".")]
    [InlineData("width_axis", "{\"x\":0,\"y\":0,\"z\":0}", "width_axis cannot be zero.")]
    [InlineData("jitter", "-1", "jitter must be finite and non-negative.")]
    [InlineData("jitter_interval_seconds", "-1", "jitter_interval_seconds must be finite and non-negative.")]
    [InlineData("draw_particle", "1", "draw_particle: expected true or false.")]
    public void ABadValue_IsRefusedWithItsPath(string key, string value, string message)
    {
        JObject node = Save(Asset(new ParticleTrailModule()));
        var trail = (JObject)node["emitters"]![0]!["trail"]!;
        if (value == null)
        {
            trail.Remove(key);
        }
        else
        {
            trail[key] = JToken.Parse(value);
        }

        Assert.Equal("emitters[0].trail." + message, LoadError(node));
    }

    [Fact]
    public void ARibbonThatOutlivesItsParticle_CountsTwiceInTheBudget()
    {
        ParticleEffectAsset asset = Asset(new ParticleTrailModule { MaxPoints = 64 });
        Assert.Empty(asset.Validate());

        asset.Emitters[0].Trail.DieWithParticle = false;
        const string Message = "Emitter 'Comet' trail.max_points: 2000 ribbons of 64 points make 128000 points, above the limit of 65536 for an emitter.";
        Assert.Equal(Message, Assert.Single(asset.Validate()));
        Assert.Contains(Message, Assert.Throws<ArgumentException>(() => new ParticleEmitterRuntime(asset.Emitters[0])).Message);
    }
}
