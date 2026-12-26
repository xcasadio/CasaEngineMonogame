using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The morph clip of an effect mesh: version 12 format and validation (ADR-0410).</summary>
public sealed class VisualEffectMeshMorphFormatTests
{
    private const string Mesh = "\"type\": \"mesh\", \"model\": \"11111111-1111-1111-1111-111111111111\"";

    private static string Effect(string element, int version = 12) => $$"""
        {
          "id": "77777777-7777-7777-7777-777777777777",
          "name": "Morph",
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

    private static void AssertError(string json, string path, string reason)
    {
        VisualEffectValidationResult result = Load(json).Validate();
        Assert.Contains(result.Errors, error => error.Path == path && error.Message.Contains(reason, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("\"clip\": \"grow\"", 1.0, false, 0.0)]
    [InlineData("\"clip\": \"grow\", \"speed\": 2.5, \"loop\": true, \"start_seconds\": 0.25", 2.5, true, 0.25)]
    public void AMorph_IsReadAndWrittenBackAtVersion12(string settings, double speed, bool loop, double start)
    {
        string json = Effect($"{Mesh}, \"morph\": {{ {settings} }}");

        VisualEffectAsset asset = Load(json);

        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        VisualEffectMeshMorph morph = Assert.IsType<VisualEffectMeshElement>(asset.Elements[0]).Morph!;
        Assert.Equal(("grow", speed, loop, start), (morph.Clip, morph.Speed, morph.Loop, morph.StartSeconds));
        var saved = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, saved);
        Assert.Equal(JObject.Parse(json).ToString(Formatting.None), saved.ToString(Formatting.None));
    }

    [Fact]
    public void AMorph_IsRefusedUnderVersion12()
        => AssertError(Effect($"{Mesh}, \"morph\": {{ \"clip\": \"grow\" }}", version: 10), "elements[0].morph", "requires visual effect version 12");

    [Theory]
    [InlineData("\"type\": \"particles\", \"particle\": \"22222222-2222-2222-2222-222222222222\"")]
    [InlineData("\"type\": \"bound_meshes\", \"target\": \"Hero\"")]
    [InlineData("\"type\": \"trail\"")]
    public void AnotherElement_DoesNotTakeAMorph(string element)
        => AssertError(Effect($"{element}, \"morph\": {{ \"clip\": \"grow\" }}"), "elements[0].morph", "only supported on mesh elements");

    [Theory]
    [InlineData("3", "elements[0].morph", "must be an object")]
    [InlineData("{ }", "elements[0].morph.clip", "must name a morph clip")]
    [InlineData("{ \"clip\": \" \" }", "elements[0].morph.clip", "must name a morph clip")]
    [InlineData("{ \"clip\": \"grow\", \"speed\": 0.0 }", "elements[0].morph.speed", "greater than zero")]
    [InlineData("{ \"clip\": \"grow\", \"speed\": -1.0 }", "elements[0].morph.speed", "greater than zero")]
    [InlineData("{ \"clip\": \"grow\", \"start_seconds\": -0.1 }", "elements[0].morph.start_seconds", "zero or more")]
    [InlineData("{ \"clip\": \"grow\", \"loop\": 1 }", "elements[0].morph.loop", "true or false")]
    [InlineData("{ \"clip\": \"grow\", \"weight\": 1.0 }", "elements[0].morph.weight", "is not supported in a morph")]
    public void AWrongMorph_IsRefusedWithItsPath(string morph, string path, string reason)
        => AssertError(Effect($"{Mesh}, \"morph\": {morph}"), path, reason);
}
