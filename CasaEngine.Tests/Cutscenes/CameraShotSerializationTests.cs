using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

public sealed class CameraShotSerializationTests
{
    [Fact]
    public void MinimalShot_IsWrittenWithoutDefaults_AndRoundTrips()
    {
        var shot = new CameraShotCutsceneActionData
        {
            EntityName = "Cam",
            Eye = new CameraShotPointData { Position = new Vector3(1f, 2f, 3f) },
        };

        JObject node = Save(shot);

        JObject action = (JObject)node["root_action"]!;
        Assert.Equal(["type", "entity", "eye"], action.Properties().Select(property => property.Name).ToArray());
        Assert.Equal(["position"], ((JObject)action["eye"]!).Properties().Select(property => property.Name).ToArray());

        CameraShotCutsceneActionData loaded = Load(node);
        Assert.Equal("Cam", loaded.EntityName);
        Assert.Equal(new Vector3(1f, 2f, 3f), loaded.Eye!.Position);
        Assert.Null(loaded.Focus);
        Assert.True(loaded.Wait);
        Assert.True(loaded.Eye.Follow);
        Assert.Equal(CameraShotCurve.Cut, loaded.Eye.Transition.Curve);
        Assert.Equal(CameraShotBlend.DefaultTolerance, loaded.Eye.Transition.Tolerance);
        Assert.Empty(loaded.FormatErrors);
        Assert.Empty(loaded.Eye.FormatErrors);
    }

    [Fact]
    public void FullShot_RoundTripsAndSavesTheSameText()
    {
        var shot = new CameraShotCutsceneActionData { EntityName = "$camera", Wait = false };
        shot.Eye = new CameraShotPointData
        {
            Target = "$actor",
            Bone = "head",
            Offset = new Vector3(0f, 1.5f, -4f),
            Follow = false,
            OffsetTurnParameter = "turn",
        };
        shot.Eye.OffsetScaleParameters.AddRange(["sx", "sy", "sz"]);
        shot.Eye.OffsetAddParameters.AddRange(["ax", "ay", "az"]);
        shot.Eye.Transition.Curve = CameraShotCurve.Ease;
        shot.Eye.Transition.Seconds = 2f;
        shot.Focus = new CameraShotPointData();
        shot.Focus.Targets.AddRange(["$a", "$b"]);
        shot.Focus.Transition.Curve = CameraShotCurve.Damp;
        shot.Focus.Transition.HalfLifeSeconds = 0.25f;
        shot.Focus.Transition.Tolerance = 0.01f;

        JObject first = Save(shot);
        CameraShotCutsceneActionData loaded = Load(first);

        Assert.Equal("$actor", loaded.Eye!.Target);
        Assert.Equal("head", loaded.Eye.Bone);
        Assert.Equal(new Vector3(0f, 1.5f, -4f), loaded.Eye.Offset);
        Assert.False(loaded.Eye.Follow);
        Assert.False(loaded.Wait);
        Assert.Equal(["sx", "sy", "sz"], loaded.Eye.OffsetScaleParameters);
        Assert.Equal("turn", loaded.Eye.OffsetTurnParameter);
        Assert.Equal(["ax", "ay", "az"], loaded.Eye.OffsetAddParameters);
        Assert.Equal(CameraShotCurve.Ease, loaded.Eye.Transition.Curve);
        Assert.Equal(2f, loaded.Eye.Transition.Seconds);
        Assert.Equal(["$a", "$b"], loaded.Focus!.Targets);
        Assert.Equal(CameraShotCurve.Damp, loaded.Focus.Transition.Curve);
        Assert.Equal(0.25f, loaded.Focus.Transition.HalfLifeSeconds);
        Assert.Equal(0.01f, loaded.Focus.Transition.Tolerance);

        var second = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = loaded }, second);
        Assert.Equal(first["root_action"]!.ToString(), second["root_action"]!.ToString());

        var asset = new CutsceneAsset { RootAction = loaded };
        asset.Roles.AddRange(["camera", "actor", "a", "b"]);
        Assert.True(asset.Validate().IsValid);
    }

    [Fact]
    public void AnExistingCutsceneFile_IsWrittenBackUnchanged()
    {
        const string text = """
            {
              "type": "Sequence",
              "actions": [
                { "type": "Wait", "seconds": 0.5 },
                { "type": "PlayCameraTrack", "entity": "Cam", "follow": "Hero", "bone": "head" },
                { "type": "MoveBy", "entity": "Hero", "offset": { "x": 0.0, "y": 0.0, "z": 1.0 }, "seconds": 1.0 }
              ]
            }
            """;
        var node = new JObject { ["root_action"] = JObject.Parse(text) };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);

        var saved = new JObject();
        CutsceneAssetJsonWriter.Save(asset, saved);

        Assert.True(JToken.DeepEquals(JObject.Parse(text), saved["root_action"]));
    }

    [Fact]
    public void AShotWithoutTheOrbitKeys_IsWrittenBackByteForByte()
    {
        // ADR-0387 P9: the new keys are additive; a file without them is saved as the same text.
        const string text = """
            {
              "type": "CameraShot",
              "entity": "Cam",
              "eye": {
                "target": "Hero",
                "bone": "head",
                "offset": {
                  "x": 0.5,
                  "y": 1.5,
                  "z": -3.0
                },
                "follow": false,
                "blend": {
                  "curve": "ease",
                  "seconds": 2.0
                }
              },
              "focus": {
                "targets": [
                  "A",
                  "B"
                ],
                "blend": {
                  "curve": "damp",
                  "half_life_seconds": 0.25
                }
              },
              "wait": false
            }
            """;
        var node = new JObject { ["root_action"] = JObject.Parse(text) };
        CameraShotCutsceneActionData loaded = Load(node);

        Assert.Equal(CameraShotRelativePoint.None, loaded.Eye!.RelativeTo);
        Assert.True(loaded.Eye.AnchorHeight);
        Assert.True(loaded.Eye.Orbit.IsDefault);
        Assert.True(loaded.Focus!.Orbit.IsDefault);

        JObject saved = Save(loaded);
        Assert.Equal(JObject.Parse(text).ToString(), saved["root_action"]!.ToString());
    }

    [Fact]
    public void ARelativeEyeInOrbit_RoundTripsEachKey()
    {
        var shot = new CameraShotCutsceneActionData { EntityName = "Cam" };
        shot.Eye = new CameraShotPointData { RelativeTo = CameraShotRelativePoint.Focus, AnchorHeight = false };
        shot.Eye.Orbit.Degrees = 30f;
        shot.Eye.Orbit.Radius = 4f;
        shot.Eye.Orbit.Height = 1.5f;
        shot.Eye.Orbit.DegreesPerSecond = 90f;
        shot.Eye.Orbit.RadiusPerSecond = -1f;
        shot.Eye.Orbit.HeightPerSecond = 0.5f;
        shot.Eye.Orbit.Seconds = 2f;
        shot.Eye.Orbit.HoldAtEnd = true;
        shot.Focus = new CameraShotPointData { Target = "Hero", Bone = "hand", AnchorHeight = false };
        shot.Focus.Orbit.Radius = 0.25f;

        JObject first = Save(shot);
        var eyeNode = (JObject)first["root_action"]!["eye"]!;
        Assert.Equal(["relative_to", "anchor_height", "orbit"], eyeNode.Properties().Select(property => property.Name).ToArray());
        Assert.Equal("focus", eyeNode["relative_to"]!.ToString());
        Assert.Equal(
            ["degrees", "radius", "height", "degrees_per_second", "radius_per_second", "height_per_second", "seconds", "hold_at_end"],
            ((JObject)eyeNode["orbit"]!).Properties().Select(property => property.Name).ToArray());
        Assert.Equal(["radius"], ((JObject)first["root_action"]!["focus"]!["orbit"]!).Properties().Select(property => property.Name).ToArray());

        CameraShotCutsceneActionData loaded = Load(first);
        Assert.Equal(CameraShotRelativePoint.Focus, loaded.Eye!.RelativeTo);
        Assert.False(loaded.Eye.AnchorHeight);
        CameraShotOrbitData orbit = loaded.Eye.Orbit;
        Assert.Equal(30f, orbit.Degrees);
        Assert.Equal(4f, orbit.Radius);
        Assert.Equal(1.5f, orbit.Height);
        Assert.Equal(90f, orbit.DegreesPerSecond);
        Assert.Equal(-1f, orbit.RadiusPerSecond);
        Assert.Equal(0.5f, orbit.HeightPerSecond);
        Assert.Equal(2f, orbit.Seconds);
        Assert.True(orbit.HoldAtEnd);
        Assert.False(loaded.Focus!.AnchorHeight);
        Assert.Equal(0.25f, loaded.Focus.Orbit.Radius);
        Assert.Empty(loaded.FormatErrors);

        Assert.Equal(first["root_action"]!.ToString(), Save(loaded)["root_action"]!.ToString());
        Assert.True(new CutsceneAsset { RootAction = loaded }.Validate().IsValid);
    }

    [Fact]
    public void HoldAtEndFalse_IsNotWritten()
    {
        var shot = new CameraShotCutsceneActionData { EntityName = "Cam" };
        shot.Eye = new CameraShotPointData { Target = "Hero" };
        shot.Eye.Orbit.Seconds = 1f;

        var orbitNode = (JObject)Save(shot)["root_action"]!["eye"]!["orbit"]!;

        Assert.Equal(["seconds"], orbitNode.Properties().Select(property => property.Name).ToArray());

        shot.Eye.Orbit.Seconds = 0f;
        Assert.Null(Save(shot)["root_action"]!["eye"]!["orbit"]);
    }

    [Theory]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "relative_to": "focus", "target": "A" } }""", "exactly one of position, target, targets and relative_to")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "relative_to": "focus", "bone": "head" } }""", "eye.bone needs target")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "focus": { "relative_to": "focus" } }""", "focus.relative_to is refused")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "relative_to": "eye" } }""", "eye.relative_to must be \"focus\"")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "relative_to": 1 } }""", "eye.relative_to must be \"focus\"")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "position": { "x": 0, "y": 0, "z": 0 }, "anchor_height": false } }""", "eye.anchor_height false needs an anchor")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "anchor_height": 0 } }""", "eye.anchor_height must be true or false")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "orbit": 2 } }""", "eye.orbit must be an object")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "orbit": { "degrees": "x" } } }""", "eye.orbit.degrees must be a number")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "orbit": { "radius_per_second": 1e39 } } }""", "eye.orbit.radius_per_second must be a finite number")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "orbit": { "seconds": -0.5 } } }""", "eye.orbit.seconds must be greater than or equal to zero")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "orbit": { "hold_at_end": "yes" } } }""", "eye.orbit.hold_at_end must be true or false")]
    public void InvalidRelativePointsAndOrbits_AreRefusedWithANamedError(string actionText, string expected)
    {
        var node = new JObject { ["root_action"] = JObject.Parse(actionText) };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);

        CutsceneValidationResult result = asset.Validate();

        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, message => message.Severity == CutsceneValidationSeverity.Error && message.Message.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void ARelativeEyeAlone_IsValid()
    {
        var node = new JObject { ["root_action"] = JObject.Parse("""{ "type": "CameraShot", "entity": "Cam", "eye": { "relative_to": "focus", "anchor_height": false } }""") };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);

        Assert.True(asset.Validate().IsValid);
    }

    [Theory]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam" }""", "needs an eye, a focus")]
    [InlineData("""{ "type": "CameraShot", "eye": { "position": { "x": 0, "y": 0, "z": 0 } } }""", "CameraShot.entity is required")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { } }""", "exactly one of position, target and targets")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "targets": ["B"] } }""", "exactly one of position, target and targets")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "focus": { "targets": ["A"], "bone": "head" } }""", "focus.bone needs target")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "$missing" } }""", "not a declared role")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "blend": { "curve": "linear", "seconds": -1 } } }""", "blend.seconds must be greater than or equal to zero")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "blend": { "curve": "damp" } } }""", "half_life_seconds must be greater than zero")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "blend": { "curve": "wobble" } } }""", "curve must be one of")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "offset_scale": ["a", "b"] } }""", "must list three parameter names")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "offset_add": ["a", "b c", "d"] } }""", "is not a parameter name")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "offset_turn_degrees": "no way" } }""", "is not a parameter name")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "offset": { "x": 1 } } }""", "offset must be")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A", "follow": "yes" } }""", "follow must be true or false")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": 3 }""", "eye must be an object")]
    [InlineData("""{ "type": "CameraShot", "entity": "Cam", "eye": { "target": "A" }, "wait": 1 }""", "wait must be true or false")]
    public void InvalidShots_AreRefusedWithANamedError(string actionText, string expected)
    {
        var node = new JObject { ["root_action"] = JObject.Parse(actionText) };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);

        CutsceneValidationResult result = asset.Validate();

        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, message => message.Severity == CutsceneValidationSeverity.Error && message.Message.Contains(expected, StringComparison.Ordinal));
    }

    private static JObject Save(CameraShotCutsceneActionData shot)
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = shot }, node);
        return node;
    }

    private static CameraShotCutsceneActionData Load(JObject node)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return Assert.IsType<CameraShotCutsceneActionData>(asset.RootAction);
    }
}
