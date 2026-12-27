using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;


namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The upgrade of a version 1 cutscene to version 2 on load (ADR-0392): WaitFrames N becomes a Wait of N / R seconds and
/// FadeScreenFrames the explicit FadeScreen of N / R seconds, at the default rate of 60 or the rate the file declares, in
/// every container; an action the version 1 validator refused is left as it is, with its cause.
/// </summary>
public sealed class CutsceneAssetUpgradeTests
{
    private const string Version1 = """
        {
          "id": "6f8a1f8e-1a2b-4c3d-9e0f-000000000001",
          "name": "Old",
          "type": "CutsceneAsset",
          "version": 1,
          "schema_version": 1,
          "root_action": {
            "type": "Sequence",
            "actions": [
              { "type": "WaitFrames", "frames": 1 },
              { "type": "FadeScreenFrames", "from": [0, 0, 0, 255], "to": [10, 20, 30], "frames": 90, "layer": "AboveUI", "blend_mode": "AlphaBlend", "wipe_edge": "Right", "wipe_from": 1, "wipe_to": 0 },
              { "type": "Wait", "seconds": 0.5 }
            ]
          }
        }
        """;

    private const string Version2 = """
        {
          "id": "6f8a1f8e-1a2b-4c3d-9e0f-000000000001",
          "name": "Old",
          "type": "CutsceneAsset",
          "version": 2,
          "schema_version": 2,
          "root_action": {
            "type": "Sequence",
            "actions": [
              {
                "type": "Wait",
                "seconds": 0.016666668
              },
              {
                "type": "FadeScreen",
                "duration_seconds": 1.5,
                "blend_mode": "AlphaBlend",
                "from": [
                  0,
                  0,
                  0,
                  255
                ],
                "to": [
                  10,
                  20,
                  30,
                  255
                ],
                "layer": "AboveUI",
                "wipe_edge": "Right",
                "wipe_from": 1.0,
                "wipe_to": 0.0
              },
              {
                "type": "Wait",
                "seconds": 0.5
              }
            ]
          }
        }
        """;

    [Fact]
    public void AVersion1File_SavesAsTheExpectedVersion2File_AndAResaveGivesTheSameBytes()
    {
        CutsceneAsset asset = Load(Version1);

        string saved = Save(asset);
        Assert.True(JToken.DeepEquals(JToken.Parse(Version2), JToken.Parse(saved)), saved);
        Assert.Equal(saved, Save(Load(saved)));
        Assert.Contains("0.016666668", saved, StringComparison.Ordinal);
    }

    [Fact]
    public void AVersion1File_LoadsAsSecondsActions_AndKeepsWhereItCameFrom()
    {
        CutsceneAsset asset = Load(Version1);

        Assert.Equal(CutsceneAsset.CurrentVersion, asset.Version);
        Assert.Equal(1, asset.UpgradedFrom);
        Assert.NotNull(asset.UpgradeReport);
        Assert.Equal(60d, asset.UpgradeReport.FramesPerSecond);
        Assert.False(asset.UpgradeReport.RateDeclared);
        Assert.Equal(2, asset.UpgradeReport.ConvertedActions);
        Assert.Empty(asset.UpgradeReport.NotConverted);

        var root = Assert.IsType<SequenceCutsceneActionData>(asset.RootAction);
        Assert.Equal(1f / 60f, Assert.IsType<WaitCutsceneActionData>(root.Actions[0]).Seconds);
        var fade = Assert.IsType<FadeScreenCutsceneActionData>(root.Actions[1]);
        Assert.True(fade.IsExplicit);
        Assert.Equal(1.5f, fade.DurationSeconds);
        Assert.Equal(new Color(0, 0, 0, 255), fade.From);
        Assert.Equal(new Color(10, 20, 30, 255), fade.To);
        Assert.Equal(ScreenEffectLayer.AboveUI, fade.Layer);
        Assert.Equal(SpriteBlendMode.AlphaBlend, fade.BlendMode);
        Assert.Equal(ScreenWipeEdge.Right, fade.WipeEdge);
        Assert.Equal(1f, fade.WipeFrom);
        Assert.Equal(0f, fade.WipeTo);
        Assert.True(asset.Validate().IsValid);
    }

    [Fact]
    public void TheUpgrade_ReachesEveryContainer()
    {
        CutsceneAsset asset = Load(Wrap("""
            { "type": "Parallel", "actions": [
              { "type": "Repeat", "count": 2, "actions": [ { "type": "WaitFrames", "frames": 30 } ] },
              { "type": "At", "seconds": 1, "actions": [ { "type": "Sequence", "actions": [ { "type": "WaitFrames", "frames": 120 } ] } ] }
            ] }
            """));

        var parallel = Assert.IsType<ParallelCutsceneActionData>(asset.RootAction);
        var repeat = Assert.IsType<RepeatCutsceneActionData>(parallel.Actions[0]);
        Assert.Equal(0.5f, Assert.IsType<WaitCutsceneActionData>(repeat.Actions[0]).Seconds);
        var at = Assert.IsType<AtCutsceneActionData>(parallel.Actions[1]);
        var sequence = Assert.IsType<SequenceCutsceneActionData>(at.Actions[0]);
        Assert.Equal(2f, Assert.IsType<WaitCutsceneActionData>(sequence.Actions[0]).Seconds);
        Assert.Equal(2, asset.UpgradeReport.ConvertedActions);
    }

    [Fact]
    public void ADeclaredRate_ConvertsTheFramesAtThatRate_AndIsNotWrittenBack()
    {
        var node = JObject.Parse(Wrap("""{ "type": "WaitFrames", "frames": 45 }"""));
        node[CutsceneAssetUpgrader.FramesPerSecondKey] = 30;
        CutsceneAsset asset = Load(node.ToString());

        Assert.Equal(1.5f, Assert.IsType<WaitCutsceneActionData>(asset.RootAction).Seconds);
        Assert.Equal(30d, asset.UpgradeReport.FramesPerSecond);
        Assert.True(asset.UpgradeReport.RateDeclared);
        Assert.Null(JObject.Parse(Save(asset))[CutsceneAssetUpgrader.FramesPerSecondKey]);
        Assert.True(asset.Validate().IsValid);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-24")]
    [InlineData("\"fast\"")]
    public void ARateThatIsNotAFiniteNumberAboveZero_IsAnError_AndNoFrameActionIsConverted(string rate)
    {
        var node = JObject.Parse(Wrap("""{ "type": "WaitFrames", "frames": 45 }"""));
        node[CutsceneAssetUpgrader.FramesPerSecondKey] = JToken.Parse(rate);
        CutsceneAsset asset = Load(node.ToString());

        Assert.Equal("WaitFrames", Assert.IsType<UnknownCutsceneActionData>(asset.RootAction).UnknownType);
        Assert.Equal(0, asset.UpgradeReport.ConvertedActions);
        Assert.Single(asset.UpgradeReport.NotConverted);
        var result = asset.Validate();
        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, message => message.Path == CutsceneAssetUpgrader.FramesPerSecondKey && message.Message.StartsWith("frames_per_second must be a finite number above 0", StringComparison.Ordinal));
    }

    [Fact]
    public void TheRateKey_IsAnErrorInAVersion2File()
    {
        var node = JObject.Parse(Wrap("""{ "type": "Wait", "seconds": 1 }"""));
        node["version"] = 2;
        node[CutsceneAssetUpgrader.FramesPerSecondKey] = 30;
        CutsceneAsset asset = Load(node.ToString());

        Assert.Null(asset.UpgradedFrom);
        var error = Assert.Single(asset.Validate().Messages, message => message.Severity == CutsceneValidationSeverity.Error);
        Assert.Equal(CutsceneAssetUpgrader.FramesPerSecondKey, error.Path);
    }

    [Fact]
    public void AFileWithoutVersion_IsAVersion1File()
    {
        var node = JObject.Parse(Wrap("""{ "type": "WaitFrames", "frames": 6 }"""));
        node.Remove("version");
        CutsceneAsset asset = Load(node.ToString());

        Assert.Equal(1, asset.UpgradedFrom);
        Assert.Equal(0.1f, Assert.IsType<WaitCutsceneActionData>(asset.RootAction).Seconds);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void WithoutVersion_TheSchemaVersionIsRead(int schemaVersion, bool upgraded)
    {
        var node = JObject.Parse(Wrap("""{ "type": "Wait", "seconds": 1 }"""));
        node.Remove("version");
        node["schema_version"] = schemaVersion;
        CutsceneAsset asset = Load(node.ToString());

        Assert.Equal(upgraded ? 1 : null, asset.UpgradedFrom);
    }

    [Fact]
    public void AVersion2File_IsNotTransformed()
    {
        var node = JObject.Parse(Wrap("""{ "type": "Wait", "seconds": 0.25 }"""));
        node["version"] = 2;
        CutsceneAsset asset = Load(node.ToString());

        Assert.Null(asset.UpgradedFrom);
        Assert.Null(asset.UpgradeReport);
        Assert.Equal(0.25f, Assert.IsType<WaitCutsceneActionData>(asset.RootAction).Seconds);
    }

    [Fact]
    public void AVersion3File_IsRefused()
    {
        var node = JObject.Parse(Wrap("""{ "type": "Wait", "seconds": 1 }"""));
        node["version"] = 3;

        var error = Assert.Throws<InvalidOperationException>(() => Load(node.ToString()));
        Assert.Contains("version 3 is newer than supported version 2", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AVersionBelow1_IsRefused_AsInvalid_NotAsNewer(int version)
    {
        var node = JObject.Parse(Wrap("""{ "type": "Wait", "seconds": 1 }"""));
        node["version"] = version;

        var error = Assert.Throws<InvalidOperationException>(() => Load(node.ToString()));
        Assert.Equal($"Cutscene asset version {version} is invalid (the first version is 1).", error.Message);
    }

    [Fact]
    public void TheUpgrade_LeavesItsSourceUnchanged()
    {
        var source = JObject.Parse(Version1);
        string before = source.ToString();

        CutsceneAssetUpgrader.Upgrade(source, out _);

        Assert.Equal(before, source.ToString());
    }

    [Fact]
    public void AWaitFramesOfZero_BecomesAWaitOfZeroSeconds()
    {
        CutsceneAsset asset = Load(Wrap("""{ "type": "WaitFrames", "frames": 0 }"""));

        Assert.Equal(0f, Assert.IsType<WaitCutsceneActionData>(asset.RootAction).Seconds);
    }

    [Theory]
    [InlineData("""{ "type": "WaitFrames" }""", "WaitFrames.frames is required.")]
    [InlineData("""{ "type": "WaitFrames", "frames": -1 }""", "WaitFrames.frames must be greater than or equal to zero.")]
    [InlineData("""{ "type": "WaitFrames", "frames": 1.5 }""", "frames must be an integer, but is 1.5.")]
    public void AWaitFramesTheValidatorRefused_IsLeftAsItIs_WithItsCause(string action, string cause)
    {
        CutsceneAsset asset = Load(Wrap(action));

        Assert.Equal("WaitFrames", Assert.IsType<UnknownCutsceneActionData>(asset.RootAction).UnknownType);
        var issue = Assert.Single(asset.UpgradeReport.NotConverted);
        Assert.Equal("root_action", issue.Path);
        Assert.Equal("WaitFrames", issue.Type);
        Assert.Equal(cause, issue.Cause);
        Assert.Contains("not upgraded to a Wait", issue.Message, StringComparison.Ordinal);

        // The unknown type names its replacement, and the cause of the upgrade is an error of its own (ADR-0392, D6).
        var result = asset.Validate();
        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, message => message.Path == "root_action" && message.Message == issue.Message);
        Assert.Contains(result.Messages, message => message.Path == "root_action" && message.Message.StartsWith("WaitFrames was removed (ADR-0392)", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("from", null, "FadeScreenFrames.from is required.")]
    [InlineData("to", null, "FadeScreenFrames.to is required.")]
    [InlineData("frames", null, "FadeScreenFrames.frames is required.")]
    [InlineData("layer", null, "FadeScreenFrames.layer is required.")]
    [InlineData("blend_mode", null, "FadeScreenFrames.blend_mode is required.")]
    [InlineData("from", "[1, 2]", "from must be [r, g, b] or [r, g, b, a], each an integer from 0 to 255, but is [1,2].")]
    [InlineData("layer", "\"Top\"", "layer must be one of BelowUI, AboveUI, but is \"Top\".")]
    [InlineData("frames", "-4", "FadeScreenFrames.frames must be greater than or equal to zero.")]
    [InlineData("wipe_from", "1", "FadeScreenFrames.wipe_edge is required with wipe_from and wipe_to.")]
    public void AFadeScreenFramesTheValidatorRefused_IsLeftAsItIs_WithItsCause(string key, string value, string cause)
    {
        var action = JObject.Parse("""{ "type": "FadeScreenFrames", "from": [0, 0, 0, 255], "to": [0, 0, 0, 0], "frames": 4, "layer": "AboveUI", "blend_mode": "AlphaBlend" }""");
        if (value == null)
        {
            action.Remove(key);
        }
        else
        {
            action[key] = JToken.Parse(value);
        }

        CutsceneAsset asset = Load(Wrap(action.ToString()));

        Assert.Equal("FadeScreenFrames", Assert.IsType<UnknownCutsceneActionData>(asset.RootAction).UnknownType);
        var issue = Assert.Single(asset.UpgradeReport.NotConverted);
        Assert.Equal(cause, issue.Cause);
        var result = asset.Validate();
        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, message => message.Path == "root_action" && message.Message == issue.Message);
        Assert.Contains(result.Messages, message => message.Path == "root_action" && message.Message.StartsWith("FadeScreenFrames was removed (ADR-0392)", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""{ "wipe_edge": "Left" }""", "FadeScreenFrames.wipe_from is required with a wipe_edge.")]
    [InlineData("""{ "wipe_edge": "Left", "wipe_from": 2, "wipe_to": 0 }""", "FadeScreenFrames.wipe_from must be a number from 0 to 1, but is 2.")]
    public void AFadeScreenFramesWithAWrongWipe_IsLeftAsItIs(string wipe, string cause)
    {
        var action = JObject.Parse("""{ "type": "FadeScreenFrames", "from": [0, 0, 0, 255], "to": [0, 0, 0, 0], "frames": 4, "layer": "AboveUI", "blend_mode": "AlphaBlend" }""");
        action.Merge(JObject.Parse(wipe));

        CutsceneAsset asset = Load(Wrap(action.ToString()));

        Assert.Equal(cause, Assert.Single(asset.UpgradeReport.NotConverted).Cause);
    }

    [Fact]
    public void ARefusedAction_DoesNotStopTheOthersFromBeingUpgraded()
    {
        CutsceneAsset asset = Load(Wrap("""
            { "type": "Sequence", "actions": [ { "type": "WaitFrames" }, { "type": "WaitFrames", "frames": 60 } ] }
            """));

        var root = Assert.IsType<SequenceCutsceneActionData>(asset.RootAction);
        Assert.IsType<UnknownCutsceneActionData>(root.Actions[0]);
        Assert.Equal(1f, Assert.IsType<WaitCutsceneActionData>(root.Actions[1]).Seconds);
        Assert.Equal("root_action.actions[0]", Assert.Single(asset.UpgradeReport.NotConverted).Path);
        Assert.Equal(1, asset.UpgradeReport.ConvertedActions);
    }

    [Theory]
    [InlineData("""{ "type": "WaitFrames", "frames": 30 }""", "WaitFrames was removed (ADR-0392): durations are in seconds. Use a Wait with seconds = frames / rate; a version 1 file is upgraded to it on load.")]
    [InlineData("""{ "type": "FadeScreenFrames", "from": [0, 0, 0, 255], "to": [0, 0, 0, 0], "frames": 4, "layer": "AboveUI", "blend_mode": "AlphaBlend" }""", "FadeScreenFrames was removed (ADR-0392): durations are in seconds. Use the explicit FadeScreen with the same keys and duration_seconds = frames / rate; a version 1 file is upgraded to it on load.")]
    public void AFrameActionInAVersion2File_IsAnUnknownType_ThatNamesItsReplacement(string action, string message)
    {
        var node = JObject.Parse(Wrap(action));
        node["version"] = 2;
        CutsceneAsset asset = Load(node.ToString());

        Assert.Null(asset.UpgradedFrom);
        Assert.IsType<UnknownCutsceneActionData>(asset.RootAction);
        var error = Assert.Single(asset.Validate().Messages);
        Assert.Equal("root_action", error.Path);
        Assert.Equal(message, error.Message);
    }

    [Fact]
    public void AnUpgradedFadeScreenFrames_HasNoSortOrder()
    {
        CutsceneAsset asset = Load(Version1);

        var fade = Assert.IsType<FadeScreenCutsceneActionData>(Assert.IsType<SequenceCutsceneActionData>(asset.RootAction).Actions[1]);
        Assert.Null(fade.SortOrder);
        Assert.Null(JObject.Parse(Save(asset))["root_action"]!["actions"]![1]!["sort_order"]);
    }

    [Fact]
    public void TheUpgrade_KeepsTheSortOrderOfASecondsFadeScreen()
    {
        const string action = """{ "type": "FadeScreen", "from": [0, 0, 0, 255], "to": [0, 0, 0, 0], "duration_seconds": 0.5, "layer": "BelowUI", "blend_mode": "AlphaBlend", "sort_order": 150 }""";
        CutsceneAsset asset = Load(Wrap(action));

        var fade = Assert.IsType<FadeScreenCutsceneActionData>(asset.RootAction);
        Assert.Equal(0.5f, fade.DurationSeconds);
        Assert.Equal(150, fade.SortOrder);
        Assert.True(asset.Validate().IsValid);
        Assert.Equal(150, (int)JObject.Parse(Save(asset))["root_action"]!["sort_order"]!);
    }

    // Version 1 ignored these keys on a frame action: before or after frames, the converted duration wins and the action
    // means what it meant (R1 of the verification).
    [Theory]
    [InlineData("""{ "type": "WaitFrames", "seconds": 9, "frames": 30 }""")]
    [InlineData("""{ "type": "WaitFrames", "frames": 30, "seconds": 9 }""")]
    public void TheUpgrade_OfAWaitFrames_IgnoresASecondsKey_WhateverItsOrder(string action)
    {
        CutsceneAsset asset = Load(Wrap(action));

        Assert.Equal(0.5f, Assert.IsType<WaitCutsceneActionData>(asset.RootAction).Seconds);
        Assert.True(asset.Validate().IsValid);
        Assert.Equal(0.5f, (float)JObject.Parse(Save(asset))["root_action"]!["seconds"]!);
    }

    [Theory]
    [InlineData("""{ "type": "FadeScreenFrames", "duration_seconds": 9, "r": 255, "g": 0, "b": 0, "sort_order": 150, "mask": "x", "mask_from": 1, "mask_to": 0, "mask_softness": 0.2, "mask_invert": true, "from": [0, 0, 0, 255], "to": [0, 0, 0, 0], "frames": 30, "layer": "BelowUI", "blend_mode": "AlphaBlend" }""")]
    [InlineData("""{ "type": "FadeScreenFrames", "from": [0, 0, 0, 255], "to": [0, 0, 0, 0], "frames": 30, "layer": "BelowUI", "blend_mode": "AlphaBlend", "duration_seconds": 9, "r": 255, "g": 0, "b": 0, "sort_order": 150, "mask": "x", "mask_from": 1, "mask_to": 0, "mask_softness": 0.2, "mask_invert": true }""")]
    public void TheUpgrade_OfAFadeScreenFrames_IgnoresTheKeysVersion1Ignored_WhateverTheirOrder(string action)
    {
        CutsceneAsset asset = Load(Wrap(action));

        var fade = Assert.IsType<FadeScreenCutsceneActionData>(asset.RootAction);
        Assert.Equal(0.5f, fade.DurationSeconds);
        Assert.Null(fade.SortOrder);
        Assert.Null(fade.Mask);
        Assert.False(fade.HasColourChannels);
        Assert.True(asset.Validate().IsValid);
        var saved = (JObject)JObject.Parse(Save(asset))["root_action"]!;
        Assert.Equal(0.5f, (float)saved["duration_seconds"]!);
        foreach (var key in new[] { "r", "g", "b", "sort_order", "mask", "mask_from", "mask_to", "mask_softness", "mask_invert" })
        {
            Assert.Null(saved[key]);
        }
    }

    [Fact]
    public void TheUpgrade_KeepsAKeyNeitherVersionReads()
    {
        var upgraded = CutsceneAssetUpgrader.Upgrade(JObject.Parse(Wrap("""{ "type": "WaitFrames", "frames": 30, "note": "kept" }""")), out _);

        Assert.Equal("kept", (string)upgraded["root_action"]!["note"]!);
        Assert.Equal(0.5f, (float)upgraded["root_action"]!["seconds"]!);
    }

    private static string Wrap(string rootAction)
        => $$"""{ "id": "6f8a1f8e-1a2b-4c3d-9e0f-000000000002", "name": "Unit", "type": "CutsceneAsset", "version": 1, "root_action": {{rootAction}} }""";

    private static CutsceneAsset Load(string json)
    {
        var asset = new CutsceneAsset();
        asset.Load(JObject.Parse(json));
        return asset;
    }

    private static string Save(CutsceneAsset asset)
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(asset, node);
        return node.ToString(Formatting.Indented);
    }
}
