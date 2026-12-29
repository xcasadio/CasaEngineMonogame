using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The second anchor and the path of an element: version 12 format and validation (ADR-0411).</summary>
public sealed class VisualEffectPathFormatTests
{
    private const string Mesh = "\"type\": \"mesh\", \"model\": \"11111111-1111-1111-1111-111111111111\"";

    private const string Particles = "\"type\": \"particles\", \"particle\": \"22222222-2222-2222-2222-222222222222\"";

    private static string Effect(string element, int version = 12) => $$"""
        {
          "id": "77777777-7777-7777-7777-777777777777",
          "name": "Path",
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

    private static void AssertRoundTrip(string json)
    {
        VisualEffectAsset asset = Load(json);
        Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
        var saved = new JObject();
        VisualEffectAssetJsonWriter.Save(asset, saved);
        Assert.Equal(JObject.Parse(json).ToString(Formatting.None), saved.ToString(Formatting.None));
    }

    [Theory]
    [InlineData(Mesh)]
    [InlineData(Particles)]
    public void AnEndAnchor_IsReadAndWrittenBackAtVersion12(string element)
    {
        AssertRoundTrip(Effect($"{element}, \"anchor\": {{ \"target\": \"Hero\", \"bone\": \"hand\" }}, \"end_anchor\": {{ \"targets\": [ \"Foe\", \"$other\" ], \"offset\": {{ \"x\": 0.0, \"y\": 1.5, \"z\": 0.0 }}, \"follow\": false }}"));
        AssertRoundTrip(Effect($"{element}, \"end_anchor\": {{ \"target\": \"Foe\", \"bone\": \"head\", \"bone_pose_sample\": \"step_start\", \"offset_in_bone_space\": true, \"ground_height\": 0.5 }}"));
    }

    [Fact]
    public void AnEndAnchor_IsRefusedUnderVersion12()
        => AssertError(Effect($"{Mesh}, \"end_anchor\": {{ \"target\": \"Foe\" }}", version: 10), "elements[0].end_anchor", "requires visual effect version 12");

    [Theory]
    [InlineData("\"type\": \"bound_meshes\", \"target\": \"Hero\"")]
    [InlineData("\"type\": \"trail\"")]
    public void AnotherElement_DoesNotTakeAnEndAnchor(string element)
        => AssertError(Effect($"{element}, \"end_anchor\": {{ \"target\": \"Foe\" }}"), "elements[0].end_anchor", "only supported on mesh, particles and beam elements");

    [Theory]
    [InlineData("3", "", "must be an object")]
    [InlineData("{ }", "", "needs exactly one of")]
    [InlineData("{ \"target\": \"Foe\", \"inherit_bone_rotation\": true }", ".inherit_bone_rotation", "not supported at the end of a path")]
    [InlineData("{ \"target\": \"Foe\", \"bone_walk\": \"walk\" }", ".bone_walk", "not supported at the end of a path")]
    [InlineData("{ \"camera\": { \"distance\": 1.0 } }", ".camera", "no place in the world")]
    [InlineData("{ \"target\": \"Foe\", \"offset_turn_degrees\": \"turn\" }", ".offset_turn_degrees", "not declared by the effect")]
    public void AWrongEndAnchor_IsRefusedWithItsPath(string anchor, string path, string reason)
        => AssertError(Effect($"{Mesh}, \"end_anchor\": {anchor}"), $"elements[0].end_anchor{path}", reason);

    [Fact]
    public void ACameraAnchor_CannotStartAPath()
        => AssertError(Effect($"{Particles}, \"anchor\": {{ \"camera\": {{ \"distance\": 1.0 }} }}, \"end_anchor\": {{ \"target\": \"Foe\" }}"), "elements[0].anchor.camera", "no place in the world");

    private const string Ends = "\"end_anchor\": { \"target\": \"Foe\" }";

    [Theory]
    [InlineData("{ }")]
    [InlineData("{ \"speed\": 12.0, \"at_arrival\": \"end\", \"orient\": \"along\" }")]
    [InlineData("{ \"arc\": { \"side\": -1.0, \"up\": 2.0, \"scale_by\": \"curve\" }, \"wave\": { \"side\": 0.5, \"up\": 0.25, \"frequency_hz\": 2.0, \"phase_degrees\": 90.0, \"taper\": true, \"scale_by\": \"curve\" } }")]
    [InlineData("{ \"arc\": { \"up\": 2.0 }, \"wave\": { \"frequency_hz\": 2.0 } }")]
    public void APath_IsReadAndWrittenBackAtVersion12(string path)
        => AssertRoundTrip(Effect($"{Mesh}, {Ends}, \"path\": {path}")
            .Replace("\"elements\"", "\"parameters\": { \"curve\": 1.0 }, \"elements\"", StringComparison.Ordinal));

    [Theory]
    [InlineData(Mesh)]
    [InlineData(Particles)]
    public void AProgressTrack_IsTakenByEveryElementWithAPath(string element)
        => AssertRoundTrip(Effect($"{element}, {Ends}, \"tracks\": {{ \"path_progress\": {{ \"keys\": [ {{ \"t\": 0.0, \"v\": 0.5 }} ] }} }}"));

    [Theory]
    [InlineData("3", "", "must be an object")]
    [InlineData("{ \"curve\": 1.0 }", ".curve", "use speed, at_arrival, orient, arc, wave")]
    [InlineData("{ \"speed\": 0.0 }", ".speed", "greater than zero")]
    [InlineData("{ \"speed\": -2.0 }", ".speed", "greater than zero")]
    [InlineData("{ \"at_arrival\": \"stop\" }", ".at_arrival", "must be one of hold, end")]
    [InlineData("{ \"orient\": \"up\" }", ".orient", "must be one of none, along")]
    [InlineData("{ \"arc\": { \"height\": 1.0 } }", ".arc.height", "use side, up, scale_by")]
    [InlineData("{ \"arc\": { \"up\": 1.0, \"scale_by\": \"curve\" } }", ".arc.scale_by", "not declared by the effect")]
    [InlineData("{ \"wave\": { \"up\": 1.0 } }", ".wave.frequency_hz", "greater than zero")]
    [InlineData("{ \"wave\": { \"frequency_hz\": 1.0, \"scale_by\": \"curve\" } }", ".wave.scale_by", "not declared by the effect")]
    public void AWrongPath_IsRefusedWithItsPath(string way, string path, string reason)
        => AssertError(Effect($"{Mesh}, {Ends}, \"path\": {way}"), $"elements[0].path{path}", reason);

    [Fact]
    public void APathOrAProgress_NeedsAnEndAnchor()
    {
        AssertError(Effect($"{Mesh}, \"path\": {{ \"speed\": 1.0 }}"), "elements[0].path", "needs end_anchor");
        AssertError(Effect($"{Mesh}, {Progress}"), "elements[0].tracks.path_progress", "needs end_anchor");
        AssertError(Effect($"\"type\": \"trail\", {Progress}"), "elements[0].tracks.path_progress", "cannot animate path_progress");
    }

    [Fact]
    public void TwoSourcesOfProgressOrOfOrientation_AreRefused()
    {
        AssertError(Effect($"{Mesh}, {Ends}, \"path\": {{ \"speed\": 1.0 }}, {Progress}"), "elements[0].path.speed", "exclusive with a path_progress track");
        AssertError(Effect($"{Mesh}, {Ends}, \"facing\": \"camera_plane\", \"path\": {{ \"orient\": \"along\" }}"), "elements[0].path.orient", "exclusive with facing");
        AssertError(Effect($"{Mesh}, {Ends}, \"anchor\": {{ \"target\": \"Hero\", \"inherit_bone_rotation\": true }}, \"path\": {{ \"orient\": \"along\" }}"),
            "elements[0].path.orient", "exclusive with inherit_bone_rotation");
    }

    [Fact]
    public void ThePathKeys_AreRefusedUnderVersion12()
    {
        AssertError(Effect($"{Mesh}, {Ends}, \"path\": {{ }}", version: 10), "elements[0].path", "requires visual effect version 12");
        AssertError(Effect($"{Mesh}, {Ends}, {Progress}", version: 10), "elements[0].tracks.path_progress", "requires visual effect version 12");
    }

    private const string Progress = "\"tracks\": { \"path_progress\": { \"keys\": [ { \"t\": 0.0, \"v\": 0.5 } ] } }";
}
