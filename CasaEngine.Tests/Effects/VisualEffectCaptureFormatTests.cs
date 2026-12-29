using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The named images of an effect, the meshes that show them and the opaque surface: version 14 format and validation (ADR-0568).</summary>
public sealed class VisualEffectCaptureFormatTests
{
    private const string Mesh = "\"type\": \"mesh\", \"model\": \"11111111-1111-1111-1111-111111111111\"";
    private const string Particles = "\"type\": \"particles\", \"particle\": \"22222222-2222-2222-2222-222222222222\"";
    private const string Tail = "\"pixel_width\": 1024, \"pixel_height\": 512";
    private const string DeclaredCamera = "\"camera\": { \"anchor\": { \"target\": \"$ground\" }, \"width\": 40.0, \"height\": 20.0, \"near\": 0.5, \"far\": 50.0 }";
    private const string ViewCamera = "\"camera\": { \"type\": \"view\", \"anchor\": { \"target\": \"$ground\" }, \"width\": 3.0, \"height\": 3.0 }";
    private const string Ground = $"\"source\": \"entities\", \"targets\": [ \"$ground\" ], {DeclaredCamera}, {Tail}";
    private const string Cut = $"\"source\": \"entities\", \"targets\": [ \"$ground\" ], {ViewCamera}, {Tail}";

    private static string Effect(string element, string captures = "", int version = 14) => $$"""
        {
          "id": "77777777-7777-7777-7777-777777777777",
          "name": "Raised ground",
          "type": "VisualEffectAsset",
          "version": {{version}},
          "schema_version": {{version}},
          "duration_seconds": 2.0,
          {{(captures.Length == 0 ? "" : $"\"captures\": {{ {captures} }},")}}
          "elements": [ { {{element}} } ]
        }
        """;

    private static string Capture(string body) => Effect(Mesh, $"\"image\": {{ {body} }}");

    private static string Camera(string camera, string more = "")
        => Capture($"\"source\": \"entities\", \"targets\": [ \"$ground\" ], \"camera\": {{ {camera} }}, {more}{Tail}");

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

    private static void AssertValid(string json)
        => Assert.True(Load(json).Validate().IsValid, string.Join("; ", Load(json).Validate().Errors));

    private static void AssertOnlyError(string json, string path, string reason)
    {
        VisualEffectValidationMessage error = Assert.Single(Load(json).Validate().Errors);
        Assert.Equal(path, error.Path);
        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
    }

    private static void AssertRoundTrip(string json)
    {
        AssertValid(json);
        Assert.Equal(JObject.Parse(json).ToString(Formatting.None), Save(Load(json)).ToString(Formatting.None));
    }

    [Fact]
    public void ADeclaredCapture_IsReadAndWrittenBack()
    {
        const string body = """
            "source": "entities", "targets": [ "$ground", "Bridge" ], "start_seconds": 0.5,
            "camera": {
              "anchor": { "target": "$ground", "inherit_bone_rotation": true, "axes": "root_yaw", "bone": "Hip", "offset_in_bone_space": true, "offset": { "x": 0.0, "y": 20.0, "z": 0.0 }, "follow": false },
              "rotation_degrees": { "x": -90.0, "y": 0.0, "z": 0.0 }, "width": 40.0, "height": 20.0, "near": 0.0, "far": 50.0
            },
            "background": { "r": 0.25, "g": 0.5, "b": 1.0 }, "update": "every_frame", "pixel_width": 16, "pixel_height": 4096
            """;
        string json = Effect($"{Mesh}, \"start_seconds\": 0.5, \"texture_capture\": \"image\", \"surface\": \"opaque\"", $"\"image\": {{ {body} }}");
        // The writer puts the anchor keys in its own order.
        string text = Save(Load(json)).ToString(Formatting.None);

        AssertValid(json);
        Assert.True(JToken.DeepEquals(JObject.Parse(json), JObject.Parse(text)));
        Assert.Equal(text, Save(Load(text)).ToString(Formatting.None));
        VisualEffectCapture capture = Assert.Single(Load(json).Captures);
        Assert.Equal(("image", 0.5, 16, 4096), (capture.Name, capture.StartSeconds, capture.PixelWidth, capture.PixelHeight));
        Assert.Equal(["$ground", "Bridge"], capture.Targets);
        Assert.Equal(new Vector3(0.25f, 0.5f, 1f), capture.Background);
        Assert.Equal(VisualEffectCaptureUpdate.EveryFrame, capture.Update);
        Assert.Equal((new Vector3(-90f, 0f, 0f), 40f, 20f, 0f, 50f),
            (capture.Camera.RotationDegrees, capture.Camera.Width, capture.Camera.Height, capture.Camera.Near, capture.Camera.Far));
        Assert.False(capture.Camera.Anchor!.Follow);
        var mesh = Assert.IsType<VisualEffectMeshElement>(Load(json).Elements[0]);
        Assert.Equal(("image", VisualEffectMeshSurface.Opaque), (mesh.TextureCapture, mesh.Surface));
    }

    [Fact]
    public void AGroupSeenByTheView_WithAMeshOnItsFrame_IsWrittenBack()
        => AssertRoundTrip(Effect(
            $"{Mesh}, \"anchor\": {{ \"capture\": \"cut\", \"offset\": {{ \"x\": 0.0, \"y\": 0.5, \"z\": 0.25 }} }}, \"texture_capture\": \"cut\"",
            $"\"ground\": {{ {Ground} }}, \"cut\": {{ \"source\": \"entities\", \"group\": \"party\", {ViewCamera}, \"transparent\": true, {Tail} }}"));

    [Fact]
    public void AnEffectWithACaptureAndABeam_TakesTheVersionOfTheBeam_AndKeepsItsBytes()
    {
        string json = $$"""
            {
              "id": "77777777-7777-7777-7777-777777777777", "name": "Struck ground", "type": "VisualEffectAsset",
              "version": 15, "schema_version": 15, "duration_seconds": 2.0, "random_seed": true,
              "captures": { "ground": { {{Ground}} }, "cut": { {{Cut}} } },
              "elements": [
                { "type": "beam", "anchor": { "position": { "x": 0.0, "y": 9.0, "z": 0.0 } }, "end_anchor": { "target": "$ground" }, "segments": 4, "width": 0.25 },
                { {{Mesh}}, "anchor": { "capture": "cut" }, "texture_capture": "cut" },
                { {{Mesh}}, "texture_capture": "ground", "surface": "opaque" }
              ]
            }
            """;

        AssertValid(json);
        string written = Save(Load(json)).ToString(Formatting.Indented);
        Assert.Equal(JObject.Parse(json).ToString(Formatting.Indented), written);
        Assert.Equal(written, Save(Load(written)).ToString(Formatting.Indented));

        // Without the beam nor the random seed, the captures alone ask for 14.
        VisualEffectAsset asset = Load(json);
        asset.Elements.RemoveAt(0);
        Assert.Equal(VisualEffectAsset.BeamVersion, (int)Save(asset)["version"]!);
        asset.RandomSeed = false;
        Assert.Equal(VisualEffectAsset.CaptureVersion, (int)Save(asset)["version"]!);
    }

    [Theory]
    [InlineData("anchor")]
    [InlineData("end_anchor")]
    public void AnEndOfABeam_IsNotOnTheFrameOfAnImage(string end)
    {
        string other = end == "anchor" ? "\"end_anchor\": { \"target\": \"Foe\" }, " : string.Empty;
        AssertOnlyError(
            Effect($"\"type\": \"beam\", {other}\"{end}\": {{ \"capture\": \"cut\" }}, \"width\": 1.0", $"\"cut\": {{ {Cut} }}", version: 15),
            $"elements[0].{end}.capture", "only supported on mesh elements");
    }

    [Theory]
    [InlineData("texture_capture", "\"cut\"")]
    [InlineData("surface", "\"opaque\"")]
    public void ABeam_DoesNotTakeTheKeysOfAMesh(string key, string value)
        => AssertOnlyError(
            Effect($"\"type\": \"beam\", \"end_anchor\": {{ \"target\": \"Foe\" }}, \"width\": 1.0, \"{key}\": {value}", $"\"cut\": {{ {Cut} }}", version: 15),
            $"elements[0].{key}", "is not supported in a beam element");

    [Fact]
    public void AnOpaqueSurface_NeedsNoCapture()
        => AssertRoundTrip(Effect($"{Mesh}, \"surface\": \"opaque\""));

    [Fact]
    public void DefaultValues_AreNotWritten()
    {
        string json = Effect($"{Mesh}, \"surface\": \"transparent\"", $$"""
            "image": { "source": "entities", "targets": [ "$ground" ], "start_seconds": 0.0,
              "camera": { "type": "declared", "anchor": { "target": "$ground" }, "rotation_degrees": { "x": 0.0, "y": 0.0, "z": 0.0 }, "width": 40.0, "height": 20.0, "near": 0.5, "far": 50.0 },
              "transparent": false, "background": { "r": 0.0, "g": 0.0, "b": 0.0 }, "update": "once", {{Tail}} }
            """);

        AssertValid(json);
        Assert.Equal(JObject.Parse(Effect(Mesh, $"\"image\": {{ {Ground} }}")).ToString(Formatting.None), Save(Load(json)).ToString(Formatting.None));
    }

    [Fact]
    public void AnEffectWithoutTheseKeys_KeepsItsVersion()
    {
        Assert.Equal(VisualEffectAsset.LegacyWriteVersion, (int)Save(Load(Effect($"{Mesh}, \"surface\": \"transparent\"")))["version"]!);
        Assert.Equal(VisualEffectAsset.ElementViewVersion, (int)Save(Load(Effect($"{Mesh}, \"facing\": \"camera_yaw\"")))["version"]!);
    }

    [Theory]
    [InlineData("\"texture_capture\": \"image\"", "elements[0].texture_capture")]
    [InlineData("\"surface\": \"opaque\"", "elements[0].surface")]
    [InlineData("\"surface\": \"transparent\"", "elements[0].surface")]
    [InlineData("\"anchor\": { \"capture\": \"image\" }", "elements[0].anchor.capture")]
    public void TheKeys_AreRefusedUnderVersion14(string key, string path)
    {
        VisualEffectValidationResult result = Load(Effect($"{Mesh}, {key}", $"\"image\": {{ {Cut} }}", version: 12)).Validate();

        Assert.Equal(["captures", path], result.Errors.Select(error => error.Path));
        Assert.All(result.Errors, error => Assert.Equal("requires visual effect version 14.", error.Message));
    }

    [Theory]
    [InlineData("\"source\": \"view\"", "source", "must be \"entities\"")]
    [InlineData("\"source\": 3", "source", "must be a string")]
    [InlineData("\"targets\": [ ]", "", "exactly one of targets and group")]
    [InlineData("\"group\": \"party\"", "", "exactly one of targets and group")]
    [InlineData("\"targets\": [ \"$ground\", \"\" ]", "targets[1]", "must not be empty")]
    [InlineData("\"targets\": [ ], \"group\": \" \"", "group", "must name a render group")]
    [InlineData("\"start_seconds\": -1.0", "start_seconds", "zero or more")]
    [InlineData("\"start_seconds\": 2.0", "start_seconds", "not before the end of the effect")]
    [InlineData("\"transparent\": true, \"background\": { \"r\": 0.0, \"g\": 0.0, \"b\": 0.0 }", "background", "not supported with transparent")]
    [InlineData("\"background\": { \"r\": 1.5, \"g\": 0.0, \"b\": 0.0 }", "background", "from 0 to 1")]
    [InlineData("\"background\": [ 1.0, 0.0, 0.0 ]", "background", "\"r\", \"g\", \"b\"")]
    [InlineData("\"background\": { \"r\": 1.0, \"g\": 0.0, \"b\": 0.0, \"a\": 1.0 }", "background", "\"r\", \"g\", \"b\"")]
    [InlineData("\"update\": \"always\"", "update", "must be one of once, every_frame")]
    [InlineData("\"pixel_width\": 15", "pixel_width", "not from 16 to 4096")]
    [InlineData("\"pixel_height\": 4097", "pixel_height", "not from 16 to 4096")]
    [InlineData("\"pixel_width\": 64.5", "pixel_width", "must be an integer")]
    [InlineData("\"format\": \"hdr\"", "format", "is not supported in a capture")]
    [InlineData("\"camera\": 3", "camera", "must be an object")]
    public void AWrongCaptureValue_IsRefusedWithItsPath(string keys, string key, string reason)
    {
        var body = JObject.Parse($"{{ {Ground} }}");
        foreach (JProperty property in JObject.Parse($"{{ {keys} }}").Properties())
        {
            body[property.Name] = property.Value;
        }

        string json = Effect(Mesh, $"\"image\": {body}");
        VisualEffectValidationResult result = Load(json).Validate();
        string path = key.Length == 0 ? "captures.image" : $"captures.image.{key}";
        Assert.Contains(result.Errors, error => error.Path == path && error.Message.Contains(reason, StringComparison.Ordinal));
        // The camera that is not read leaves its own missing values too.
        Assert.All(result.Errors, error => Assert.StartsWith(path, error.Path));
    }

    [Theory]
    [InlineData("source", "must be \"entities\", but is missing")]
    [InlineData("targets", "exactly one of targets and group")]
    [InlineData("camera", "is missing")]
    [InlineData("pixel_width", "not from 16 to 4096")]
    [InlineData("pixel_height", "not from 16 to 4096")]
    public void AMissingCaptureKey_IsReported(string key, string reason)
    {
        var body = JObject.Parse($"{{ {Ground} }}");
        body.Remove(key);

        VisualEffectValidationResult result = Load(Effect(Mesh, $"\"image\": {body}")).Validate();
        string path = key == "targets" ? "captures.image" : $"captures.image.{key}";
        Assert.Contains(result.Errors, error => error.Path == path && error.Message.Contains(reason, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("\"near\": 1.0, \"far\": 2.0, \"height\": 1.0", "width", "greater than zero")]
    [InlineData("\"near\": 1.0, \"far\": 2.0, \"width\": 1.0, \"height\": -1.0", "height", "greater than zero")]
    [InlineData("\"width\": 1.0, \"height\": 1.0, \"far\": 2.0", "near", "zero or more")]
    [InlineData("\"width\": 1.0, \"height\": 1.0, \"near\": -1.0, \"far\": 2.0", "near", "zero or more")]
    [InlineData("\"width\": 1.0, \"height\": 1.0, \"near\": 1.0", "far", "greater than near")]
    [InlineData("\"width\": 1.0, \"height\": 1.0, \"near\": 1.0, \"far\": 1.0", "far", "greater than near")]
    [InlineData("\"width\": 1.0, \"height\": 1.0, \"near\": 1.0, \"far\": 2.0, \"fov\": 60.0", "fov", "is not supported in the camera of a capture")]
    [InlineData("\"width\": 1.0, \"height\": 1.0, \"near\": 1.0, \"far\": 2.0, \"type\": \"perspective\"", "type", "must be one of declared, view")]
    [InlineData("\"type\": \"view\", \"width\": 1.0, \"height\": 1.0, \"near\": 1.0", "near", "camera of the view")]
    [InlineData("\"type\": \"view\", \"width\": 1.0, \"height\": 1.0, \"far\": 1.0", "far", "camera of the view")]
    [InlineData("\"type\": \"view\", \"width\": 1.0, \"height\": 1.0, \"rotation_degrees\": { \"x\": 1.0, \"y\": 0.0, \"z\": 0.0 }", "rotation_degrees", "camera of the view")]
    [InlineData("\"type\": \"view\", \"width\": 1.0, \"height\": 1.0, \"rotation_degrees\": { \"x\": 0.0, \"y\": 0.0, \"z\": 0.0 }", "rotation_degrees", "camera of the view")]
    public void AWrongCameraValue_IsRefusedWithItsPath(string keys, string key, string reason)
        => AssertOnlyError(Camera($"\"anchor\": {{ \"target\": \"$ground\" }}, {keys}"), $"captures.image.camera.{key}", reason);

    [Fact]
    public void ACameraWithoutAnchor_IsRefused()
        => AssertOnlyError(Camera("\"width\": 1.0, \"height\": 1.0, \"near\": 1.0, \"far\": 2.0"), "captures.image.camera.anchor", "is missing");

    [Theory]
    [InlineData("declared", "\"target\": \"$ground\", \"inherit_bone_rotation\": true")]
    [InlineData("declared", "\"target\": \"$ground\", \"offset_in_bone_space\": true, \"axes\": \"root_yaw\"")]
    [InlineData("declared", "\"targets\": [ \"$a\", \"$b\" ], \"ground_height\": 0.0")]
    [InlineData("view", "\"position\": { \"x\": 0.0, \"y\": 1.0, \"z\": 0.0 }")]
    [InlineData("view", "\"target\": \"$ground\", \"bone\": \"Hip\", \"offset_in_bone_space\": true")]
    public void TheCameraAnchor_TakesThePlacementKeys(string type, string anchor)
        => AssertValid(CameraWithAnchor(type, anchor));

    [Theory]
    [InlineData("declared", "\"camera\": { \"distance\": 1.0 }", "camera", "not supported in the camera of a capture")]
    [InlineData("declared", "\"capture\": \"image\"", "capture", "not supported in the camera of a capture")]
    [InlineData("view", "\"target\": \"$ground\", \"inherit_bone_rotation\": true", "inherit_bone_rotation", "camera of the view")]
    [InlineData("declared", "\"target\": \"$ground\", \"follow\": true", "follow", "needs update every_frame")]
    [InlineData("view", "\"target\": \"$ground\", \"follow\": false", "follow", "needs update every_frame")]
    [InlineData("declared", "\"target\": \"$ground\", \"bone\": \"Hip\", \"bone_pose_sample\": \"step_start\"", "bone_pose_sample", "only supported in the anchor of")]
    [InlineData("declared", "\"target\": \"$ground\", \"bone_walk\": \"walk\"", "bone_walk", "not supported in the camera of a capture")]
    public void TheCameraAnchor_RefusesTheOtherKeys(string type, string anchor, string key, string reason)
    {
        VisualEffectValidationResult result = Load(CameraWithAnchor(type, anchor)).Validate();

        Assert.Contains(result.Errors, error => error.Path == $"captures.image.camera.anchor.{key}" && error.Message.Contains(reason, StringComparison.Ordinal));
        Assert.All(result.Errors, error => Assert.Equal($"captures.image.camera.anchor.{key}", error.Path));
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    public void AnUpdatedImage_MayFollowItsAnchor(string follow)
    {
        AssertValid(CameraWithAnchor("declared", $"\"target\": \"$ground\", \"follow\": {follow}", "\"update\": \"every_frame\", "));
        AssertValid(CameraWithAnchor("view", $"\"target\": \"$ground\", \"follow\": {follow}", "\"update\": \"every_frame\", "));
    }

    private static string CameraWithAnchor(string type, string anchor, string more = "")
        => Camera($"\"type\": \"{type}\", \"anchor\": {{ {anchor} }}, \"width\": 1.0, \"height\": 1.0{(type == "view" ? "" : ", \"near\": 1.0, \"far\": 2.0")}", more);

    [Theory]
    [InlineData("\"texture_capture\": \"other\"", "texture_capture", "names no capture of the effect")]
    [InlineData("\"texture_capture\": 3", "texture_capture", "must be a string")]
    [InlineData("\"anchor\": { \"capture\": \"other\" }", "anchor.capture", "names no capture of the effect")]
    [InlineData("\"anchor\": { \"capture\": \"ground\" }", "anchor.capture", "is not taken with the camera of the view")]
    [InlineData("\"anchor\": { \"capture\": \"cut\", \"target\": \"$a\" }", "anchor", "exactly one of")]
    [InlineData("\"anchor\": { \"capture\": \"cut\", \"follow\": true }", "anchor.follow", "not supported with a capture anchor")]
    [InlineData("\"anchor\": { \"capture\": \"cut\", \"follow\": false }", "anchor.follow", "not supported with a capture anchor")]
    [InlineData("\"anchor\": { \"capture\": \"cut\", \"ground_height\": 0.0 }", "anchor.ground_height", "not supported with a capture anchor")]
    [InlineData("\"anchor\": { \"capture\": \"cut\" }, \"facing\": \"camera_plane\"", "facing", "exclusive with a capture anchor")]
    [InlineData("\"anchor\": { \"capture\": \"cut\" }, \"end_anchor\": { \"target\": \"$a\" }", "end_anchor", "not supported with a capture anchor")]
    [InlineData("\"anchor\": { \"target\": \"$a\" }, \"end_anchor\": { \"capture\": \"cut\" }", "end_anchor.capture", "not supported at an end of a path")]
    [InlineData("\"texture_capture\": \"late\"", "texture_capture", "after the start of the element")]
    [InlineData("\"surface\": \"mirror\"", "surface", "must be one of transparent, opaque")]
    [InlineData("\"surface\": \"opaque\", \"blend\": \"additive\"", "blend", "not supported with an opaque surface")]
    [InlineData("\"surface\": \"opaque\", \"blend\": \"alpha\"", "blend", "not supported with an opaque surface")]
    [InlineData("\"surface\": \"opaque\", \"render_layer\": \"background\"", "render_layer", "not supported with an opaque surface")]
    [InlineData("\"surface\": \"opaque\", \"tracks\": { \"opacity\": { \"keys\": [ { \"t\": 0.0, \"v\": 1.0 } ] } }", "tracks.opacity", "not supported with an opaque surface")]
    [InlineData("\"surface\": \"opaque\", \"tracks\": { \"blend\": { \"keys\": [ { \"t\": 0.0, \"v\": \"additive\" } ] } }", "tracks.blend", "not supported with an opaque surface")]
    [InlineData("\"surface\": \"opaque\", \"texture_capture\": \"cut\"", "surface", "taken with the camera of the view")]
    [InlineData("\"surface\": \"opaque\", \"texture_capture\": \"clear\"", "surface", "cannot show the transparent image")]
    public void AWrongMeshValue_IsRefusedWithItsPath(string keys, string key, string reason)
        => AssertOnlyError(
            Effect($"{Mesh}, {keys}", $"\"ground\": {{ {Ground} }}, \"cut\": {{ {Cut} }}, \"clear\": {{ {Ground}, \"transparent\": true }}, \"late\": {{ {Ground}, \"start_seconds\": 0.5 }}"),
            $"elements[0].{key}",
            reason);

    [Theory]
    [InlineData("\"texture_capture\": \"cut\"", "texture_capture")]
    [InlineData("\"surface\": \"opaque\"", "surface")]
    [InlineData("\"anchor\": { \"capture\": \"cut\" }", "anchor.capture")]
    public void AnotherElement_DoesNotTakeTheKeys(string keys, string key)
    {
        VisualEffectValidationMessage error = Assert.Single(Load(Effect($"{Particles}, {keys}", $"\"cut\": {{ {Cut} }}")).Validate().Errors);

        Assert.Equal(($"elements[0].{key}", "is only supported on mesh elements."), (error.Path, error.Message));
    }

    [Fact]
    public void TwoCapturesOfOneName_AreRefused()
    {
        VisualEffectAsset asset = Load(Effect(Mesh, $"\"image\": {{ {Ground} }}"));
        asset.Captures.Add(asset.Captures[0]);

        Assert.Contains(asset.Validate().Errors, error => error.Path == "captures.image" && error.Message == "names another capture too.");
    }
}
