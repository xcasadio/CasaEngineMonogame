using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>An anchor in the frame of the camera: version 12 format and validation (ADR-0412).</summary>
public sealed class VisualEffectCameraAnchorFormatTests
{
    private const string Mesh = "\"type\": \"mesh\", \"model\": \"11111111-1111-1111-1111-111111111111\"";

    private const string Particles = "\"type\": \"particles\", \"particle\": \"22222222-2222-2222-2222-222222222222\"";

    private static string Effect(string element, int version = 12) => $$"""
        {
          "id": "77777777-7777-7777-7777-777777777777",
          "name": "Camera",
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
    [InlineData("\"distance\": 5.0", 5f, EffectCameraUnit.Meters)]
    [InlineData("\"distance\": 0.5, \"unit\": \"view_height\"", 0.5f, EffectCameraUnit.ViewHeight)]
    [InlineData("\"distance\": 2.0, \"unit\": \"view\"", 2f, EffectCameraUnit.View)]
    public void ACameraAnchor_IsReadAndWrittenBackAtVersion12(string camera, float distance, EffectCameraUnit unit)
    {
        string json = Effect($"{Mesh}, \"anchor\": {{ \"camera\": {{ {camera} }}, \"offset\": {{ \"x\": 0.25, \"y\": -0.5, \"z\": 0.0 }} }}");

        VisualEffectAsset asset = Load(json);

        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        EffectAnchorData anchor = Assert.IsType<VisualEffectMeshElement>(asset.Elements[0]).Anchor!;
        Assert.Equal((distance, unit), (anchor.Camera!.Distance, anchor.Camera.Unit));
        Assert.Equal(new Vector3(0.25f, -0.5f, 0f), anchor.Offset);
        var saved = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, saved);
        Assert.Equal(JObject.Parse(json).ToString(Formatting.None), saved.ToString(Formatting.None));
    }

    [Fact]
    public void AParticlesElement_TakesACameraAnchorInMetres()
        => Assert.True(Load(Effect($"{Particles}, \"anchor\": {{ \"camera\": {{ \"distance\": 3.0, \"unit\": \"meters\" }} }}")).Validate().IsValid);

    [Fact]
    public void ACameraAnchor_IsRefusedUnderVersion12()
        => AssertError(Effect($"{Mesh}, \"anchor\": {{ \"camera\": {{ \"distance\": 5.0 }} }}", version: 10), "elements[0].anchor.camera", "requires visual effect version 12");

    [Theory]
    [InlineData("\"camera\": 3", "camera", "must be an object")]
    [InlineData("\"camera\": { }", "camera.distance", "greater than zero")]
    [InlineData("\"camera\": { \"distance\": 0.0 }", "camera.distance", "greater than zero")]
    [InlineData("\"camera\": { \"distance\": -1.0 }", "camera.distance", "greater than zero")]
    [InlineData("\"camera\": { \"distance\": 1.0, \"unit\": \"pixels\" }", "camera.unit", "must be one of meters, view_height, view")]
    [InlineData("\"camera\": { \"distance\": 1.0, \"fov\": 1.0 }", "camera.fov", "use distance and unit")]
    [InlineData("\"camera\": { \"distance\": 1.0 }, \"follow\": true", "follow", "not supported with a camera anchor")]
    [InlineData("\"camera\": { \"distance\": 1.0 }, \"follow\": false", "follow", "not supported with a camera anchor")]
    [InlineData("\"camera\": { \"distance\": 1.0 }, \"bone\": \"hand\"", "bone", "not supported with a camera anchor")]
    [InlineData("\"camera\": { \"distance\": 1.0 }, \"bone_walk\": \"walk\"", "bone_walk", "not supported with a camera anchor")]
    [InlineData("\"camera\": { \"distance\": 1.0 }, \"bone_pose_sample\": \"step_start\"", "bone_pose_sample", "needs a single target")]
    [InlineData("\"camera\": { \"distance\": 1.0 }, \"child_path\": \"Hand\"", "child_path", "not supported with a camera anchor")]
    [InlineData("\"camera\": { \"distance\": 1.0 }, \"ground_height\": 0.0", "ground_height", "not supported with a camera anchor")]
    [InlineData("\"camera\": { \"distance\": 1.0 }, \"inherit_bone_rotation\": true", "inherit_bone_rotation", "not supported with a camera anchor")]
    [InlineData("\"camera\": { \"distance\": 1.0 }, \"offset_in_bone_space\": true", "offset_in_bone_space", "not supported with a camera anchor")]
    [InlineData("\"camera\": { \"distance\": 1.0 }, \"axes\": \"root\"", "axes", "has no effect")]
    public void AWrongCameraAnchor_IsRefusedWithItsPath(string anchor, string path, string reason)
        => AssertError(Effect($"{Mesh}, \"anchor\": {{ {anchor} }}"), $"elements[0].anchor.{path}", reason);

    [Theory]
    [InlineData("\"position\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }")]
    [InlineData("\"target\": \"Hero\"")]
    [InlineData("\"targets\": [ \"Hero\", \"Foe\" ]")]
    public void AnotherSource_IsExclusiveWithTheCamera(string source)
        => AssertError(Effect($"{Mesh}, \"anchor\": {{ \"camera\": {{ \"distance\": 1.0 }}, {source} }}"), "elements[0].anchor", "exactly one of position, target, targets, camera and capture");

    [Fact]
    public void AFacing_IsExclusiveWithTheCamera()
        => AssertError(Effect($"{Mesh}, \"facing\": \"camera_plane\", \"anchor\": {{ \"camera\": {{ \"distance\": 1.0 }} }}"), "elements[0].facing", "exclusive with a camera anchor");

    [Fact]
    public void AParticlesElement_RefusesAnotherUnitAndAVelocityFrame()
    {
        AssertError(Effect($"{Particles}, \"anchor\": {{ \"camera\": {{ \"distance\": 1.0, \"unit\": \"view\" }} }}"), "elements[0].anchor.camera.unit", "must be meters");
        AssertError(Effect($"{Particles}, \"anchor\": {{ \"camera\": {{ \"distance\": 1.0 }} }}, \"velocity_frame\": {{ \"target\": \"Hero\" }}"), "elements[0].velocity_frame", "not supported with a camera anchor");
    }

    [Fact]
    public void ATrail_RefusesTheCamera_FromAFileOrBuiltInCode()
    {
        AssertError(Effect("\"type\": \"trail\", \"anchor\": { \"camera\": { \"distance\": 1.0 } }"), "elements[0].anchor.camera", "not supported in the anchor of a trail element");
        var asset = new VisualEffectAsset { DurationSeconds = 1.0 };
        asset.Elements.Add(new VisualEffectTrailElement { Anchor = new EffectAnchorData { Target = "Hero", Camera = new EffectCameraAnchorData { Distance = 1f } } });

        Assert.Contains(asset.Validate().Errors, error => error.Path == "elements[0].anchor.camera" && error.Message.Contains("trail", StringComparison.Ordinal));
    }
}
