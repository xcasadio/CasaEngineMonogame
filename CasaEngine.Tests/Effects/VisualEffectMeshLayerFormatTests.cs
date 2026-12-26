using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Rendering.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The render layer and the background priority of an effect mesh: version 12 format and validation (ADR-0415).</summary>
public sealed class VisualEffectMeshLayerFormatTests
{
    private const string Mesh = "\"type\": \"mesh\", \"model\": \"11111111-1111-1111-1111-111111111111\"";

    private static string Effect(string element, int version = 12) => $$"""
        {
          "id": "77777777-7777-7777-7777-777777777777",
          "name": "Sky",
          "type": "VisualEffectAsset",
          "version": {{version}},
          "schema_version": {{version}},
          "duration_seconds": 1.0,
          "elements": [ { {{element}} } ]
        }
        """;

    private static VisualEffectAsset Load(string json)
    {
        var asset = new VisualEffectAsset();
        asset.Load(JObject.Parse(json));
        return asset;
    }

    private static JObject Save(VisualEffectAsset asset)
    {
        var node = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static void AssertError(string json, string path, string reason)
    {
        VisualEffectValidationResult result = Load(json).Validate();
        Assert.Contains(result.Errors, error => error.Path == path && error.Message.Contains(reason, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("")]
    [InlineData(", \"background_priority\": 2")]
    [InlineData(", \"background_priority\": -2147483648")]
    public void ABackgroundMesh_IsReadAndWrittenBackAtVersion12(string priority)
    {
        string json = Effect($"{Mesh}, \"render_layer\": \"background\"{priority}");

        VisualEffectAsset asset = Load(json);

        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        Assert.Equal(MeshRenderLayer.Background, ((VisualEffectMeshElement)asset.Elements[0]).RenderLayer);
        Assert.Equal(JObject.Parse(json).ToString(Formatting.None), Save(asset).ToString(Formatting.None));
    }

    [Fact]
    public void DefaultValues_AreNotWrittenAndKeepTheOldVersion()
    {
        VisualEffectAsset asset = Load(Effect($"{Mesh}, \"render_layer\": \"default\", \"background_priority\": 0"));

        Assert.True(asset.Validate().IsValid);
        JObject saved = Save(asset);
        Assert.Equal(VisualEffectAsset.LegacyWriteVersion, (int)saved["version"]!);
        Assert.Null(saved["elements"]![0]!["render_layer"]);
        Assert.Null(saved["elements"]![0]!["background_priority"]);
    }

    [Theory]
    [InlineData("\"render_layer\": \"background\"", "elements[0].render_layer")]
    [InlineData("\"render_layer\": \"default\"", "elements[0].render_layer")]
    [InlineData("\"background_priority\": 0", "elements[0].background_priority")]
    public void TheKeys_AreRefusedUnderVersion12(string key, string path)
        => AssertError(Effect($"{Mesh}, {key}", version: 10), path, "requires visual effect version 12");

    [Theory]
    [InlineData("\"background_priority\": 2", "elements[0].background_priority", "only used with render_layer background")]
    [InlineData("\"render_layer\": \"foreground\"", "elements[0].render_layer", "must be one of default, background")]
    [InlineData("\"render_layer\": 1", "elements[0].render_layer", "must be a string")]
    [InlineData("\"render_layer\": \"background\", \"background_priority\": 1.5", "elements[0].background_priority", "must be an integer")]
    [InlineData("\"render_layer\": \"background\", \"background_priority\": 2147483648", "elements[0].background_priority", "must be an integer")]
    public void AWrongValue_IsRefusedWithItsPath(string keys, string path, string reason)
        => AssertError(Effect($"{Mesh}, {keys}"), path, reason);

    [Fact]
    public void AnotherElement_DoesNotTakeTheLayer()
        => AssertError(
            Effect("\"type\": \"particles\", \"particle\": \"22222222-2222-2222-2222-222222222222\", \"render_layer\": \"background\""),
            "elements[0].render_layer",
            "only supported on mesh elements");
}
