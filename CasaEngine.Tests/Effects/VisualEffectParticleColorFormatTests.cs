using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The colour track of a particles element: version 10 format and validation (ADR-0397).</summary>
public sealed class VisualEffectParticleColorFormatTests
{
    private const string ParticleId = "22222222-2222-2222-2222-222222222222";
    private const string ModelId = "11111111-1111-1111-1111-111111111111";

    private static string ParticleColor(int version = 10, string second = "[ 1.0, 1.0, 1.0 ]") => $$"""
        {
          "id": "77777777-7777-7777-7777-777777777777",
          "name": "Glow",
          "type": "VisualEffectAsset",
          "version": {{version}},
          "schema_version": {{version}},
          "duration_seconds": 1.0,
          "elements": [
            {
              "type": "particles",
              "particle": "{{ParticleId}}",
              "anchor": { "position": { "x": 0.0, "y": 0.0, "z": 0.0 } },
              "tracks": {
                "color": {
                  "keys": [
                    { "t": 0.0, "v": [ 2.0, 1.2, 0.4 ] },
                    { "t": 0.3, "v": {{second}} }
                  ]
                }
              }
            }
          ]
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

    [Fact]
    public void AParticleColorTrack_IsReadAndWrittenBackAtVersion10()
    {
        VisualEffectAsset asset = Load(ParticleColor());
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        EffectTrack track = asset.Elements[0].FindTrack(VisualEffectProperty.Color)!;
        Assert.Equal(2f, track.Keys[0].Value.X);

        JObject saved = Save(asset);
        Assert.Equal(VisualEffectAsset.ParticleColorVersion, (int)saved["version"]!);
        // The float components are written as the file wrote them.
        Assert.Equal(JObject.Parse(ParticleColor()).ToString(Newtonsoft.Json.Formatting.None), saved.ToString(Newtonsoft.Json.Formatting.None));
    }

    [Fact]
    public void AParticleColorTrack_IsRefusedUnderVersion9WithItsPath()
    {
        VisualEffectValidationResult result = Load(ParticleColor(version: 9)).Validate();
        Assert.Contains(result.Errors, error => error.Path == "elements[0].tracks.color"
            && error.Message.Contains("requires visual effect version 10", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("[ -0.5, 1.0, 1.0 ]", "colour of particles")]
    [InlineData("[ 1.0, 1e39, 1.0 ]", "three finite numbers")]
    public void AParticleColorBelowZeroOrNotFinite_IsRefused(string second, string reason)
    {
        VisualEffectValidationResult result = Load(ParticleColor(second: second)).Validate();
        Assert.Contains(result.Errors, error => error.Path == "elements[0].tracks.color.keys[1].v"
            && error.Message.Contains(reason, StringComparison.Ordinal));
    }

    [Fact]
    public void TheColorTrackOfAMesh_KeepsItsVersionAndItsRule()
    {
        var asset = new VisualEffectAsset { DurationSeconds = 1.0 };
        var mesh = new VisualEffectMeshElement { ModelAssetId = Guid.Parse(ModelId), Anchor = new EffectAnchorData { Position = Microsoft.Xna.Framework.Vector3.Zero } };
        var track = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0.0, new Microsoft.Xna.Framework.Vector3(3f, 1f, 0.5f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, track));
        asset.Elements.Add(mesh);
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        Assert.Equal(VisualEffectAsset.LegacyWriteVersion, (int)Save(asset)["version"]!);
    }
}
