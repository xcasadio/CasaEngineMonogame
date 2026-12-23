using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The texture filter of a particle emitter: version 8 format, defaults, validation and packets (ADR-0417).</summary>
public sealed class ParticleTextureFilterFormatTests
{
    private static ParticleEffectAsset Asset(params ParticleTextureFilter[] filters)
    {
        var asset = new ParticleEffectAsset();
        foreach (ParticleTextureFilter filter in filters)
        {
            var emitter = new ParticleEmitterDefinition { Name = $"Emitter {filter}", MaxParticles = 4 };
            emitter.Renderer.TextureFilter = filter;
            asset.Emitters.Add(emitter);
        }
        return asset;
    }

    private static JObject Save(ParticleEffectAsset asset)
    {
        var node = new JObject();
        ParticleEffectAssetJsonSerializer.Save(asset, node);
        return node;
    }

    private static JObject Document(int version, string value)
        => JObject.Parse($"{{\"version\":{version},\"emitters\":[{{}},{{\"renderer\":{{\"texture_filter\":{value}}}}}]}}");

    [Fact]
    public void Point_RoundTripsAtVersion8_AndOnlyTheEmitterThatUsesItWritesTheKey()
    {
        ParticleEffectAsset asset = Asset(ParticleTextureFilter.Linear, ParticleTextureFilter.Point);
        Assert.Empty(asset.Validate());

        JObject saved = Save(asset);
        Assert.Equal(ParticleEffectAsset.TextureFilterVersion, (int)saved["version"]!);
        Assert.Equal(8, (int)saved["schema_version"]!);
        Assert.Null(saved["emitters"]![0]!["renderer"]!["texture_filter"]);
        Assert.Equal("Point", (string)saved["emitters"]![1]!["renderer"]!["texture_filter"]!);

        var loaded = new ParticleEffectAsset();
        loaded.Load(saved);
        Assert.Equal(ParticleTextureFilter.Linear, loaded.Emitters[0].Renderer.TextureFilter);
        Assert.Equal(ParticleTextureFilter.Point, loaded.Emitters[1].Renderer.TextureFilter);
        Assert.True(JToken.DeepEquals(saved, Save(loaded)));

        loaded.Emitters[1].Renderer.TextureFilter = ParticleTextureFilter.Linear;
        Assert.Equal(ParticleEffectAsset.LegacyWriteVersion, (int)Save(loaded)["version"]!);
    }

    [Fact]
    public void Point_KeepsVersion8_WithTheKeysOfTheOlderVersions()
    {
        ParticleEffectAsset asset = Asset(ParticleTextureFilter.Point);
        asset.Emitters[0].Renderer.BillboardPivot = new Vector2(0f, -0.5f);
        Assert.Equal(8, (int)Save(asset)["version"]!);
    }

    [Fact]
    public void Linear_KeepsItsVersionAndWritesNoKey()
    {
        JObject saved = Save(Asset(ParticleTextureFilter.Linear));
        Assert.Equal(ParticleEffectAsset.LegacyWriteVersion, (int)saved["version"]!);
        Assert.Null(saved["emitters"]![0]!["renderer"]!["texture_filter"]);
    }

    [Theory]
    [InlineData(7, "\"Point\"", "emitters[1].renderer.texture_filter: requires particle version 8.")]
    [InlineData(2, "\"Linear\"", "emitters[1].renderer.texture_filter: requires particle version 8.")]
    [InlineData(8, "\"Nearest\"", "emitters[1].renderer.texture_filter: must be Linear or Point, but is \"Nearest\".")]
    [InlineData(8, "\"point\"", "emitters[1].renderer.texture_filter: must be Linear or Point, but is \"point\".")]
    [InlineData(8, "1", "emitters[1].renderer.texture_filter: must be Linear or Point, but is 1.")]
    [InlineData(8, "null", "emitters[1].renderer.texture_filter: must be Linear or Point, but is null.")]
    public void AnInvalidKey_IsRefusedWithItsPath(int version, string value, string message)
        => Assert.Equal(message, Assert.Throws<JsonSerializationException>(
            () => ParticleEffectAssetJsonSerializer.Load(new ParticleEffectAsset(), Document(version, value))).Message);

    [Fact]
    public void AnUnknownFilter_IsReported()
        => Assert.Contains(Asset((ParticleTextureFilter)5).Validate(), error => error.Contains("texture filter 5 is not a texture filter", StringComparison.Ordinal));

    [Theory]
    [InlineData(ParticleTextureFilter.Linear, false)]
    [InlineData(ParticleTextureFilter.Point, true)]
    public void AMeshEmitter_RefusesTheFilter(ParticleTextureFilter filter, bool refused)
    {
        ParticleEffectAsset asset = Asset(filter);
        asset.Emitters[0].Renderer.RenderMode = ParticleRenderMode.Mesh;
        asset.Emitters[0].Renderer.ModelAssetId = Guid.NewGuid();
        Assert.Equal(refused, asset.Validate().Any(error => error.Contains("texture_filter", StringComparison.Ordinal)));
    }

    [Fact]
    public void ThePackets_CarryTheFilterOfTheirEmitter()
    {
        var runtime = new ParticleRuntimeInstance(Asset(ParticleTextureFilter.Point, ParticleTextureFilter.Linear));
        runtime.Emit(2);
        var packets = new List<ParticleRenderPacket>();
        ParticleRenderPacketExtractor.Extract(runtime, Vector3.Zero, Color.White, packets);

        Assert.Equal(4, packets.Count);
        Assert.All(packets, packet => Assert.Equal(
            packet.EmitterIndex == 0 ? ParticleTextureFilter.Point : ParticleTextureFilter.Linear, packet.TextureFilter));
    }
}
