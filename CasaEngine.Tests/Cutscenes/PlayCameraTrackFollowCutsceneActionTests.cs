using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The follow and bone keys of the PlayCameraTrack cutscene action (ADR-0347) without a graphics device.</summary>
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

        CutsceneAssetJsonWriter.Save(asset, node);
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
        CutsceneAssetJsonWriter.Save(loaded, saveAgain);
        Assert.True(JToken.DeepEquals(node["root_action"], saveAgain["root_action"]));
    }

    [Fact]
    public void SaveLoad_WithoutTheKeys_WritesNothingMore_AndReadsThemAsAbsent()
    {
        var asset = new CutsceneAsset { RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "Camera" } };
        var node = new JObject();

        CutsceneAssetJsonWriter.Save(asset, node);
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
        CutsceneAssetJsonWriter.Save(loaded, saveAgain);
        Assert.True(JToken.DeepEquals(node["root_action"], saveAgain["root_action"]));
    }

    [Fact]
    public void SaveLoad_AnEmptyFollowOrBone_IsNotWritten()
    {
        var node = new JObject();

        CutsceneAssetJsonWriter.Save(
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

    [Fact]
    public void Validate_ABoneWithoutFollow_IsRefused_NamingTheKey()
    {
        var error = Assert.Single(ValidateAction(JObject.Parse("""{ "type": "PlayCameraTrack", "entity": "Camera", "bone": "head" }""")));

        Assert.Equal("PlayCameraTrack.bone needs follow.", error.Message);
    }

    [Fact]
    public void Validate_AMalformedFollow_ReportsOnlyItsFormatError_NotAlsoABoneWithoutFollow()
    {
        var messages = ValidateAction(JObject.Parse("""{ "type": "PlayCameraTrack", "entity": "Camera", "follow": 3, "bone": "head" }"""));

        var error = Assert.Single(messages);
        Assert.StartsWith("PlayCameraTrack.follow must be a non-empty string", error.Message);
    }

    [Theory]
    [InlineData("""{ "type": "PlayCameraTrack", "entity": "Camera", "follow": 3 }""", "PlayCameraTrack.follow must be a non-empty string")]
    [InlineData("""{ "type": "PlayCameraTrack", "entity": "Camera", "follow": "Actor", "bone": [] }""", "PlayCameraTrack.bone must be a non-empty string")]
    [InlineData("""{ "type": "PlayCameraTrack", "follow": "Actor" }""", "PlayCameraTrack.entity is required.")]
    public void Validate_NamesTheKeyThatIsMissingOrWrong(string json, string message)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse(json)));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_AFollowAndABone_AreAccepted_AndAnActionWithoutThemValidatesAsBefore()
    {
        Assert.Empty(ValidateAction(JObject.Parse("""{ "type": "PlayCameraTrack", "entity": "Camera", "follow": "Actor" }""")));
        Assert.Empty(ValidateAction(JObject.Parse("""{ "type": "PlayCameraTrack", "entity": "Camera", "follow": "Actor", "bone": "head" }""")));
        Assert.Empty(ValidateAction(JObject.Parse("""{ "type": "PlayCameraTrack", "entity": "Camera" }""")));
    }

    [Fact]
    public void Validate_AFollowRole_IsAcceptedWhenDeclared_AndRefusedOtherwise()
    {
        var declared = new CutsceneAsset
        {
            Roles = { "target" },
            RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "$target" },
        };
        var undeclared = new CutsceneAsset
        {
            Roles = { "target" },
            RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "$other" },
        };

        Assert.True(declared.Validate().IsValid);
        Assert.Equal(
            "PlayCameraTrack.follow '$other' is not a declared role of the cutscene.",
            Assert.Single(undeclared.Validate().Messages).Message);
    }

    [Fact]
    public void TheRoleReferences_AreTheEntityAndTheFollowFields_AndOnlyPlayCameraTrackHasFollow()
    {
        var action = new PlayCameraTrackCutsceneActionData { EntityName = "$camera", FollowName = "$target" };

        Assert.Equal("$camera", CutsceneRoles.GetEntityReference(action));
        Assert.Equal("$target", CutsceneRoles.GetFollowReference(action));
        Assert.Null(CutsceneRoles.GetFollowReference(new PlayCameraTrackCutsceneActionData { EntityName = "$camera" }));
        Assert.Null(CutsceneRoles.GetFollowReference(new StartCameraTrackCutsceneActionData { EntityName = "$camera" }));
        Assert.Null(CutsceneRoles.GetFollowReference(new FaceEntityCutsceneActionData { EntityName = "$a", TowardName = "$b" }));
        Assert.Null(CutsceneRoles.GetFollowReference(new PlayClipCutsceneActionData { EntityName = "$a" }));
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = action };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.Validate().Messages;
    }
}
