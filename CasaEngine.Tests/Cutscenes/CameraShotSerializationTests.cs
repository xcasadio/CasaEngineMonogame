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
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { RootAction = loaded }, second);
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
        CutsceneAssetJsonSerializer.Save(asset, saved);

        Assert.True(JToken.DeepEquals(JObject.Parse(text), saved["root_action"]));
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
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { RootAction = shot }, node);
        return node;
    }

    private static CameraShotCutsceneActionData Load(JObject node)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return Assert.IsType<CameraShotCutsceneActionData>(asset.RootAction);
    }
}
