using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// A version 1 cutscene opened by the editor (ADR-0392, D11): upgraded in memory with a notice that names the rate, compared
/// with the upgraded JSON so that the conversion is no load loss, saved as version 2, and reopened without a notice. The
/// companions the binding slots read are upgraded in memory and never written.
/// </summary>
public sealed class CutsceneEditSessionUpgradeTests
{
    private const string Version1 = """
        {
          "id": "6f8a1f8e-1a2b-4c3d-9e0f-000000000002",
          "name": "Old",
          "type": "CutsceneAsset",
          "version": 1,
          "schema_version": 1,
          "root_action": {
            "type": "Sequence",
            "actions": [
              { "type": "WaitFrames", "frames": 90 },
              { "type": "FadeScreenFrames", "from": [0, 0, 0, 255], "to": [10, 20, 30], "frames": 30, "layer": "AboveUI", "blend_mode": "AlphaBlend", "wipe_edge": "Right", "wipe_from": 1, "wipe_to": 0 },
              { "type": "Wait", "seconds": 0.5 }
            ]
          }
        }
        """;

    private static CutsceneEditSession Open(string json) => CutsceneEditSession.Load(JObject.Parse(json));

    private static JObject Save(CutsceneAsset asset)
    {
        var saved = new JObject();
        CutsceneAssetJsonSerializer.Save(asset, saved);
        return saved;
    }

    [Fact]
    public void AVersion1File_HasANoticeThatNamesTheDefaultRate_AndNoLoadLoss()
    {
        var session = Open(Version1);

        Assert.Equal("Upgraded from version 1 at 60 frames per second (the version 1 default); save to write version 2.", session.UpgradeNotice);
        Assert.Empty(session.LoadLosses);
        Assert.False(CutsceneSaveGuard.TryGetBlockingReason(session, out string reason), reason);
    }

    [Fact]
    public void AVersion1FileThatDeclaresItsRate_HasANoticeThatNamesIt()
    {
        var source = JObject.Parse(Version1);
        source[CutsceneAssetUpgrader.FramesPerSecondKey] = 30;

        var session = CutsceneEditSession.Load(source);

        Assert.Equal("Upgraded from version 1 at 30 frames per second (declared by frames_per_second); save to write version 2.", session.UpgradeNotice);
        var wait = (WaitCutsceneActionData)((SequenceCutsceneActionData)session.Asset.RootAction!).Actions[0];
        Assert.Equal(3f, wait.Seconds);
    }

    [Fact]
    public void AVersion1FileWithARateThatCannotBeUsed_SaysSo_AndCannotBeSaved()
    {
        var source = JObject.Parse(Version1);
        source[CutsceneAssetUpgrader.FramesPerSecondKey] = 0;

        var session = CutsceneEditSession.Load(source);

        Assert.Equal("Upgraded from version 1 at 60 frames per second (frames_per_second is not usable, so no frame action was converted); save to write version 2.", session.UpgradeNotice);
        Assert.True(CutsceneSaveGuard.TryGetBlockingReason(session, out _));
    }

    [Fact]
    public void AVersion2File_HasNoNotice()
    {
        var session = Open(Save(Open(Version1).Asset).ToString());

        Assert.Null(session.UpgradeNotice);
        Assert.Empty(session.LoadLosses);
    }

    [Fact]
    public void TheSave_WritesVersion2_WithTheFramesInSeconds_AndLosesNothing()
    {
        var saved = Save(Open(Version1).Asset);

        Assert.Equal(CutsceneAsset.CurrentVersion, saved["version"]!.Value<int>());
        Assert.Equal(CutsceneAsset.CurrentVersion, saved["schema_version"]!.Value<int>());
        var actions = (JArray)saved["root_action"]!["actions"]!;
        Assert.Equal(3, actions.Count);
        Assert.Equal("Wait", actions[0]["type"]!.Value<string>());
        Assert.Equal(1.5f, actions[0]["seconds"]!.Value<float>());
        Assert.Null(actions[0]["frames"]);
        Assert.Equal("FadeScreen", actions[1]["type"]!.Value<string>());
        Assert.Equal(0.5f, actions[1]["duration_seconds"]!.Value<float>());
        Assert.Null(actions[1]["frames"]);
        Assert.Equal("AboveUI", actions[1]["layer"]!.Value<string>());
        Assert.Equal("Right", actions[1]["wipe_edge"]!.Value<string>());
        Assert.Equal(0.5f, actions[2]["seconds"]!.Value<float>());

        // What the save wrote reads back to the same file.
        Assert.True(JToken.DeepEquals(saved, Save(Open(saved.ToString()).Asset)));
    }

    [Fact]
    public void AFrameActionTheUpgradeLeftAsItIs_BlocksTheSave_WithItsPath()
    {
        var source = JObject.Parse(Version1);
        source["root_action"]!["actions"]![0]!["frames"] = -4;

        var session = CutsceneEditSession.Load(source);

        Assert.NotNull(session.UpgradeNotice);
        Assert.True(CutsceneSaveGuard.TryGetBlockingReason(session, out string reason));
        Assert.Contains("root_action.actions[0]", reason);
        Assert.Contains("WaitFrames", reason);
    }

    [Fact]
    public void MarkUpgradeSaved_ClearsTheNotice()
    {
        var session = Open(Version1);

        session.MarkUpgradeSaved();

        Assert.Null(session.UpgradeNotice);
    }

    [Fact]
    public void AVersion1Companion_IsReadUpgraded_AndItsFileIsNotChanged()
    {
        string path = Path.Combine(Path.GetTempPath(), "casa-cutscene-companion-" + Guid.NewGuid().ToString("N") + ".cutscene");
        File.WriteAllText(path, Version1);
        try
        {
            var asset = CutsceneBindingSlots.TryRead(path, out string error);

            Assert.NotNull(asset);
            Assert.Equal(string.Empty, error);
            Assert.Equal((int?)1, asset.UpgradedFrom);
            Assert.IsType<WaitCutsceneActionData>(((SequenceCutsceneActionData)asset.RootAction!).Actions[0]);
            Assert.Equal(Version1, File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
