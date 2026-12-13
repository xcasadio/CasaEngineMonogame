using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The follow and bone keys of the PlayCameraTrack cutscene action (ADR-0320) without a graphics device.</summary>
public sealed class PlayCameraTrackFollowCutsceneActionTests
{
    [Fact]
    public void SaveLoad_RoundTripsFollowAndBone_AndWritesThemOnlyWhenGiven()
    {
        var asset = new CutsceneAsset
        {
            Roles = { "target" },
            RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "$target", Bone = "head" },
        };
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal(["type", "entity", "follow", "bone"], root.Properties().Select(property => property.Name).ToArray());
        Assert.Equal("$target", root["follow"]!.ToString());
        Assert.Equal("head", root["bone"]!.ToString());
        var back = Assert.IsType<PlayCameraTrackCutsceneActionData>(loaded.RootAction);
        Assert.Equal("Camera", back.EntityName);
        Assert.Equal("$target", back.FollowName);
        Assert.Equal("head", back.Bone);
        Assert.Empty(back.FormatErrors);

        var saveAgain = new JObject();
        CutsceneAssetJsonSerializer.Save(loaded, saveAgain);
        Assert.True(JToken.DeepEquals(node["root_action"], saveAgain["root_action"]));
    }

    [Fact]
    public void SaveLoad_WithoutTheKeys_WritesNothingMore_AndReadsThemAsAbsent()
    {
        var asset = new CutsceneAsset { RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "Camera" } };
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal(["type", "entity"], root.Properties().Select(property => property.Name).ToArray());
        Assert.Equal("""{"type":"PlayCameraTrack","entity":"Camera"}""", root.ToString(Newtonsoft.Json.Formatting.None));
        var back = Assert.IsType<PlayCameraTrackCutsceneActionData>(loaded.RootAction);
        Assert.Null(back.FollowName);
        Assert.Null(back.Bone);
        Assert.Empty(back.FormatErrors);

        var saveAgain = new JObject();
        CutsceneAssetJsonSerializer.Save(loaded, saveAgain);
        Assert.True(JToken.DeepEquals(node["root_action"], saveAgain["root_action"]));
    }

    [Fact]
    public void SaveLoad_AnEmptyFollowOrBone_IsNotWritten()
    {
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(
            new CutsceneAsset { RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "", Bone = "" } },
            node);

        Assert.Equal(["type", "entity"], ((JObject)node["root_action"]!).Properties().Select(property => property.Name).ToArray());
    }

    [Theory]
    [InlineData("follow", "5")]
    [InlineData("follow", "true")]
    [InlineData("follow", "\"\"")]
    [InlineData("bone", "5")]
    [InlineData("bone", "[\"head\"]")]
    [InlineData("bone", "\"\"")]
    public void Load_AFollowOrBoneThatIsNotAText_IsAFormatErrorNamedByItsKey_WithoutThrowing(string key, string value)
    {
        var node = new JObject
        {
            ["version"] = 1,
            ["root_action"] = JObject.Parse($$"""{ "type": "PlayCameraTrack", "entity": "Camera", "{{key}}": {{value}} }"""),
        };
        var asset = new CutsceneAsset();

        CutsceneAssetJsonSerializer.Load(asset, node);

        var action = Assert.IsType<PlayCameraTrackCutsceneActionData>(asset.RootAction);
        var error = Assert.Single(action.FormatErrors);
        Assert.Equal(key, error.Key);
        Assert.StartsWith($"{key} must be a non-empty string", error.Value);
        Assert.Null(action.FollowName);
        Assert.Null(action.Bone);
    }
}
