using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The track key of the PlayCameraTrack and StartCameraTrack cutscene actions (ADR-0353) without a graphics device.</summary>
public sealed class CameraTrackKeyCutsceneActionTests
{
    private static CutsceneActionData Create(string type, string track) => type == "PlayCameraTrack"
        ? new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = track }
        : new StartCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = track };

    private static string TrackOf(CutsceneActionData action) => action switch
    {
        PlayCameraTrackCutsceneActionData play => play.TrackName,
        StartCameraTrackCutsceneActionData start => start.TrackName,
        _ => throw new ArgumentException(action.Type),
    };

    private static Dictionary<string, string> FormatErrorsOf(CutsceneActionData action) => action switch
    {
        PlayCameraTrackCutsceneActionData play => play.FormatErrors,
        StartCameraTrackCutsceneActionData start => start.FormatErrors,
        _ => throw new ArgumentException(action.Type),
    };

    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void SaveLoad_RoundTripsTheTrack_AndWritesItOnlyWhenGiven(string type)
    {
        var asset = new CutsceneAsset { RootAction = Create(type, "shot-2") };
        var node = new JObject();

        CutsceneAssetJsonWriter.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal(["type", "entity", "track"], root.Properties().Select(property => property.Name).ToArray());
        Assert.Equal("shot-2", root["track"]!.ToString());
        var back = loaded.RootAction!;
        Assert.Equal(type, back.Type);
        Assert.Equal("shot-2", TrackOf(back));
        Assert.Empty(FormatErrorsOf(back));

        var saveAgain = new JObject();
        CutsceneAssetJsonWriter.Save(loaded, saveAgain);
        Assert.True(JToken.DeepEquals(node["root_action"], saveAgain["root_action"]));
    }

    [Fact]
    public void SaveLoad_ThePlayTrackKeyComesAfterTheEntityAndBeforeTheFollow()
    {
        var node = new JObject();

        CutsceneAssetJsonWriter.Save(
            new CutsceneAsset
            {
                RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot", FollowName = "Actor", Bone = "head" },
            },
            node);

        Assert.Equal(
            ["type", "entity", "track", "follow", "bone"],
            ((JObject)node["root_action"]!).Properties().Select(property => property.Name).ToArray());
    }

    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void SaveLoad_AFileWithoutTheKey_IsWrittenBackAsItWas(string type)
    {
        var node = new JObject
        {
            ["version"] = 1,
            ["root_action"] = JObject.Parse($$"""{ "type": "{{type}}", "entity": "Camera" }"""),
        };
        var loaded = new CutsceneAsset();

        CutsceneAssetJsonSerializer.Load(loaded, node);
        var saved = new JObject();
        CutsceneAssetJsonWriter.Save(loaded, saved);

        Assert.Null(TrackOf(loaded.RootAction!));
        Assert.Empty(FormatErrorsOf(loaded.RootAction!));
        Assert.Equal($$"""{"type":"{{type}}","entity":"Camera"}""", saved["root_action"]!.ToString(Newtonsoft.Json.Formatting.None));
    }

    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void SaveLoad_AnEmptyTrack_IsNotWritten(string type)
    {
        var node = new JObject();

        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = Create(type, "") }, node);

        Assert.Equal(["type", "entity"], ((JObject)node["root_action"]!).Properties().Select(property => property.Name).ToArray());
    }

    [Theory]
    [InlineData("PlayCameraTrack", "5")]
    [InlineData("PlayCameraTrack", "true")]
    [InlineData("PlayCameraTrack", "\"\"")]
    [InlineData("StartCameraTrack", "5")]
    [InlineData("StartCameraTrack", "[\"shot\"]")]
    [InlineData("StartCameraTrack", "\"\"")]
    public void Load_ATrackThatIsNotAText_IsAFormatErrorNamedByItsKey_WithoutThrowing(string type, string value)
    {
        var node = new JObject
        {
            ["version"] = 1,
            ["root_action"] = JObject.Parse($$"""{ "type": "{{type}}", "entity": "Camera", "track": {{value}} }"""),
        };
        var asset = new CutsceneAsset();

        CutsceneAssetJsonSerializer.Load(asset, node);

        var action = asset.RootAction!;
        var error = Assert.Single(FormatErrorsOf(action));
        Assert.Equal("track", error.Key);
        Assert.StartsWith("track must be a non-empty string", error.Value);
        Assert.Null(TrackOf(action));
        var message = Assert.Single(asset.Validate().Messages);
        Assert.StartsWith($"{type}.track must be a non-empty string", message.Message);
    }

    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void Validate_ATrack_IsAccepted_AndTheCatalogueIsNotConsultedAtValidation(string type)
    {
        var node = new JObject
        {
            ["version"] = 1,
            ["root_action"] = JObject.Parse($$"""{ "type": "{{type}}", "entity": "Camera", "track": "a name that is nowhere" }"""),
        };
        var asset = new CutsceneAsset();

        CutsceneAssetJsonSerializer.Load(asset, node);

        Assert.True(asset.Validate().IsValid);
    }
}
