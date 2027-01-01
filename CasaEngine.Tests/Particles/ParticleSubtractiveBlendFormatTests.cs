using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The subtractive blend of an emitter: version 8 format and the render modes that accept it (ADR-0438).</summary>
public sealed class ParticleSubtractiveBlendFormatTests
{
    private static JObject Save(ParticleEffectAsset asset)
    {
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static ParticleEffectAsset Asset(ParticleBlendMode blend)
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() } });
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Dark" });
        asset.Emitters[1].FindModule<DrawModule>().BlendMode = blend;
        return asset;
    }

    [Fact]
    public void Subtractive_IsTheLastValue_SoTheOthersKeepTheirs()
        => Assert.Equal(
            new[] { ParticleBlendMode.Alpha, ParticleBlendMode.Additive, ParticleBlendMode.Multiply, ParticleBlendMode.Subtractive },
            Enum.GetValues<ParticleBlendMode>());

    [Fact]
    public void Subtractive_IsWrittenAtVersion8_AndReadBack()
    {
        JObject saved = Save(Asset(ParticleBlendMode.Subtractive));
        Assert.Equal(8, (int)saved["version"]!);
        Assert.Equal(8, (int)saved["schema_version"]!);

        var loaded = new ParticleEffectAsset();
        loaded.Load(saved);
        Assert.Equal(ParticleBlendMode.Subtractive, loaded.Emitters[1].FindModule<DrawModule>().BlendMode);
        Assert.Empty(loaded.Validate());
        JObject again = Save(loaded);
        Assert.True(JToken.DeepEquals(saved, again), saved + "\n----\n" + again);
    }

    [Theory]
    [InlineData(ParticleBlendMode.Alpha)]
    [InlineData(ParticleBlendMode.Additive)]
    [InlineData(ParticleBlendMode.Multiply)]
    public void TheOtherBlends_KeepTheVersionTheyHad(ParticleBlendMode blend)
        => Assert.Equal(ParticleEffectAsset.LegacyWriteVersion, (int)Save(Asset(blend))["version"]!);

    [Fact]
    public void Subtractive_UnderVersion8_IsRefusedWithItsPath()
    {
        JObject node = Save(Asset(ParticleBlendMode.Subtractive));
        node["version"] = 7;
        node["schema_version"] = 7;

        var error = Assert.Throws<JsonSerializationException>(
            () => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), node));

        Assert.Equal("emitters[1].renderer.blend_mode Subtractive: requires particle version 8.", error.Message);
    }

    [Theory]
    [InlineData(ParticleBlendMode.Alpha, true)]
    [InlineData(ParticleBlendMode.Additive, true)]
    [InlineData(ParticleBlendMode.Multiply, false)]
    [InlineData(ParticleBlendMode.Subtractive, true)]
    public void MeshRendering_AcceptsEveryBlendButMultiply(ParticleBlendMode blend, bool accepted)
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        emitter.FindModule<DrawModule>().ModelAssetId = Guid.NewGuid();
        emitter.FindModule<DrawModule>().BlendMode = blend;

        Assert.Equal(accepted, emitter.GetMeshConfigurationError() is null);
    }
}
