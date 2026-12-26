using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Rendering;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>A mesh that faces the camera: version 12 format and validation (ADR-0412).</summary>
public sealed class VisualEffectMeshFacingFormatTests
{
    private const string Mesh = "\"type\": \"mesh\", \"model\": \"11111111-1111-1111-1111-111111111111\"";

    private static string Effect(string element, int version = 12) => $$"""
        {
          "id": "77777777-7777-7777-7777-777777777777",
          "name": "Facing",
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
    [InlineData("camera_plane", CameraFacingMode.CameraPlane)]
    [InlineData("camera_position", CameraFacingMode.CameraPosition)]
    [InlineData("camera_yaw", CameraFacingMode.CameraYaw)]
    public void AFacing_IsReadAndWrittenBackAtVersion12(string name, CameraFacingMode facing)
    {
        string json = Effect($"{Mesh}, \"facing\": \"{name}\"");

        VisualEffectAsset asset = Load(json);

        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        Assert.Equal(facing, Assert.IsType<VisualEffectMeshElement>(asset.Elements[0]).Facing);
        var saved = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, saved);
        Assert.Equal(JObject.Parse(json).ToString(Formatting.None), saved.ToString(Formatting.None));
    }

    [Fact]
    public void TheDefaultFacing_IsNotWritten()
    {
        VisualEffectAsset asset = Load(Effect($"{Mesh}, \"facing\": \"none\""));

        Assert.True(asset.Validate().IsValid);
        var saved = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, saved);
        Assert.Null(saved["elements"]![0]!["facing"]);
        Assert.Equal(1, saved["version"]!.Value<int>());
    }

    [Theory]
    [InlineData("camera_plane")]
    [InlineData("none")]
    public void AFacing_IsRefusedUnderVersion12(string name)
        => AssertError(Effect($"{Mesh}, \"facing\": \"{name}\"", version: 10), "elements[0].facing", "requires visual effect version 12");

    [Theory]
    [InlineData("\"type\": \"particles\", \"particle\": \"22222222-2222-2222-2222-222222222222\"")]
    [InlineData("\"type\": \"bound_meshes\", \"target\": \"Hero\"")]
    [InlineData("\"type\": \"trail\"")]
    public void AnotherElement_DoesNotTakeAFacing(string element)
        => AssertError(Effect($"{element}, \"facing\": \"camera_plane\""), "elements[0].facing", "only supported on mesh elements");

    [Theory]
    [InlineData("\"up\"", "must be one of none, camera_plane, camera_position, camera_yaw")]
    [InlineData("3", "string")]
    [InlineData("\"camera_yaw\", \"anchor\": { \"target\": \"Hero\", \"inherit_bone_rotation\": true }", "exclusive with inherit_bone_rotation")]
    public void AWrongFacing_IsRefusedWithItsPath(string facing, string reason)
        => AssertError(Effect($"{Mesh}, \"facing\": {facing}"), "elements[0].facing", reason);

    [Fact]
    public void AnOffsetInBoneSpace_IsAllowed()
        => Assert.True(Load(Effect($"{Mesh}, \"facing\": \"camera_plane\", \"anchor\": {{ \"target\": \"Hero\", \"offset_in_bone_space\": true }}")).Validate().IsValid);
}
