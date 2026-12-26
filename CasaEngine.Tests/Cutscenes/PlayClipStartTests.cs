using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The start time of a PlayClip action (ADR-0305): its two fields, their file form, their validation and their play parameter.</summary>
public sealed class PlayClipStartTests
{
    [Fact]
    public void SaveLoad_RoundTripsTheStartFields()
    {
        var action = new PlayClipCutsceneActionData
        {
            EntityName = "Actor",
            Clip = "Swing",
            StartSeconds = 0.4f,
            StartSecondsAddParameter = "phase",
        };
        var node = new JObject();

        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = action }, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal(0.4f, root["start_seconds"]!.Value<float>());
        Assert.Equal("phase", root["start_seconds_add"]!.ToString());
        var back = Assert.IsType<PlayClipCutsceneActionData>(loaded.RootAction);
        Assert.Equal(0.4f, back.StartSeconds);
        Assert.Equal("phase", back.StartSecondsAddParameter);
        Assert.Empty(back.FormatErrors);
        Assert.True(loaded.Validate().IsValid);
    }

    [Fact]
    public void Save_OfAClipWithoutAStart_WritesNeitherField()
    {
        var node = new JObject();

        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Swing" } }, node);

        var root = (JObject)node["root_action"]!;
        Assert.False(root.ContainsKey("start_seconds"));
        Assert.False(root.ContainsKey("start_seconds_add"));
    }

    [Fact]
    public void Load_WithoutTheFields_UsesTheDefaults()
    {
        PlayClipCutsceneActionData action = Load("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing" }""");

        Assert.Equal(0f, action.StartSeconds);
        Assert.Null(action.StartSecondsAddParameter);
        Assert.Empty(action.FormatErrors);
    }

    [Theory]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "start_seconds": -0.5 }""", "PlayClip.start_seconds must be a finite number greater than or equal to zero.")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "start_seconds": "late" }""", "PlayClip.start_seconds must be a number")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "start_seconds_add": 3 }""", "PlayClip.start_seconds_add must be a string")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "start_seconds_add": "two words" }""", "PlayClip.start_seconds_add 'two words' is not a parameter name")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "fade_seconds": 0.2, "start_seconds": 0.5 }""", "PlayClip cannot both cross-fade")]
    [InlineData("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "fade_seconds": 0.2, "start_seconds_add": "phase" }""", "PlayClip cannot both cross-fade")]
    public void Validate_NamesTheFieldThatIsWrong(string json, string message)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse(json)));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_AcceptsAFadeWithAZeroStart_AndAStartWithoutAFade()
    {
        Assert.Empty(ValidateAction(JObject.Parse("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "fade_seconds": 0.2, "start_seconds": 0 }""")));
        Assert.Empty(ValidateAction(JObject.Parse("""{ "type": "PlayClip", "entity": "Actor", "clip": "Swing", "start_seconds": 0.5, "start_seconds_add": "phase" }""")));
    }

    [Fact]
    public void TheParameter_IsTheOneTheActionReads()
    {
        Assert.Equal("phase", CutscenePlayParameters.GetParameterReference(new PlayClipCutsceneActionData { StartSecondsAddParameter = "phase" }));
        Assert.Null(CutscenePlayParameters.GetParameterReference(new PlayClipCutsceneActionData { StartSecondsAddParameter = string.Empty }));
        Assert.Null(CutscenePlayParameters.GetParameterReference(new PlayClipCutsceneActionData()));
    }

    [Fact]
    public void AParameterThePlayDoesNotSupply_MakesThePlayInvalid_NamingIt()
    {
        var world = new World();
        var asset = new CutsceneAsset
        {
            Name = "Idle",
            RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Swing", StartSecondsAddParameter = "phase" },
        };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>(), new Dictionary<string, float> { ["other"] = 1f });

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        string message = Assert.Single(snapshot.ValidationMessages).Message;
        Assert.Contains("'phase'", message);
        Assert.Contains("'Idle'", message);
    }

    private static PlayClipCutsceneActionData Load(string json)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) });
        return Assert.IsType<PlayClipCutsceneActionData>(asset.RootAction);
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = action });
        return asset.Validate().Messages;
    }
}
