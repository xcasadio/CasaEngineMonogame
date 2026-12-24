using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Effects;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The file of the AnimateTransform cutscene action (ADR-0437): what it holds, and one error per rule.</summary>
public sealed class AnimateTransformCutsceneActionTests
{
    private const string ZeroToOne = """[{"t":0.0,"v":{"x":0.0,"y":0.0,"z":0.0}},{"t":0.5,"v":{"x":0.0,"y":1.0,"z":0.0}}]""";

    internal static CutsceneAsset Load(string action)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "jump",
            ["version"] = CutsceneAsset.CurrentVersion,
            ["root_action"] = JObject.Parse(action),
        });
        return asset;
    }

    private static string Position(string keys, string more = "")
        => "{ \"type\": \"AnimateTransform\", \"entity\": \"Hero\"" + more + ", \"tracks\": { \"position\": { \"keys\": " + keys + " } } }";

    [Theory]
    [InlineData("""{"type":"AnimateTransform","entity":"Hero","tracks":{"position":{"keys":[{"t":0.0,"v":{"x":0.0,"y":0.0,"z":0.0},"interpolation":"decelerate"},{"t":0.4,"v":{"x":0.0,"y":3.0,"z":0.0}}]}}}""")]
    [InlineData("""{"type":"AnimateTransform","entity":"$actor","axes":"parent","at_end":"restore","tracks":{"position":{"interpolation":"ease","scale_by":"height","min":-1.0,"max":4.0,"keys":[{"t":0.4,"v":{"x":0.0,"y":3.0,"z":0.0}}]},"rotation":{"keys":[{"t":0.0,"v":{"x":720.0,"y":0.0,"z":0.0}}]},"scale":{"keys":[{"t":1.0,"v":0.5}]}}}""")]
    [InlineData("""{"type":"AnimateTransform","entity":"Hero","tracks":{"scale":{"interpolation":"step","keys":[{"t":0.0,"v":{"x":1.0,"y":2.0,"z":0.5}}]}}}""")]
    public void AnAction_IsReadAndWrittenBack(string json)
    {
        CutsceneAsset asset = Load(json);
        asset.Roles.Add("actor");
        Assert.IsType<AnimateTransformCutsceneActionData>(asset.RootAction);
        Assert.Empty(asset.Validate().Messages);

        var saved = new JObject();
        CutsceneAssetJsonSerializer.Save(asset, saved);
        Assert.Equal(json, saved["root_action"]!.ToString(Newtonsoft.Json.Formatting.None));
    }

    [Fact]
    public void TheDuration_IsTheLastKeyOfAllTheTracks()
    {
        var action = (AnimateTransformCutsceneActionData)Load("""
            { "type": "AnimateTransform", "entity": "Hero", "tracks": {
                "position": { "keys": [ { "t": 0, "v": { "x": 0, "y": 0, "z": 0 } }, { "t": 0.5, "v": { "x": 1, "y": 0, "z": 0 } } ] },
                "scale": { "keys": [ { "t": 1.5, "v": 2 } ] } } }
            """).RootAction;

        Assert.Equal(1.5d, action.DurationSeconds);
        Assert.NotNull(action.FindTrack(VisualEffectProperty.Position));
        Assert.Null(action.FindTrack(VisualEffectProperty.Rotation));
        Assert.Equal(0d, new AnimateTransformCutsceneActionData().DurationSeconds);
    }

    public static TheoryData<string, string> Errors => new()
    {
        { """{ "type": "AnimateTransform", "tracks": { "scale": { "keys": [ { "t": 0, "v": 1 } ] } } }""", "AnimateTransform.entity is required." },
        { """{ "type": "AnimateTransform", "entity": 3, "tracks": { "scale": { "keys": [ { "t": 0, "v": 1 } ] } } }""", "AnimateTransform.entity must be" },
        { """{ "type": "AnimateTransform", "entity": "Hero" }""", "AnimateTransform.tracks needs a position, a rotation or a scale track." },
        { """{ "type": "AnimateTransform", "entity": "Hero", "tracks": {} }""", "AnimateTransform.tracks needs a position, a rotation or a scale track." },
        { """{ "type": "AnimateTransform", "entity": "Hero", "tracks": [] }""", "AnimateTransform.tracks must be an object of position, rotation and scale tracks, but is []." },
        { """{ "type": "AnimateTransform", "entity": "Hero", "tracks": { "opacity": { "keys": [ { "t": 0, "v": 1 } ] } } }""", "AnimateTransform.tracks.opacity is not a property of a transform" },
        { """{ "type": "AnimateTransform", "entity": "Hero", "tracks": { "jump": {} } }""", "AnimateTransform.tracks.jump is not a property of a transform" },
        { """{ "type": "AnimateTransform", "entity": "Hero", "tracks": { "scale": 2 } }""", "AnimateTransform.tracks.scale must be an object, but is 2." },
        { """{ "type": "AnimateTransform", "entity": "Hero", "tracks": { "scale": { "keys": [] } } }""", "AnimateTransform.tracks.scale has no key." },
        { Position(ZeroToOne, ""","axes":"world" """), "AnimateTransform.axes must be \"entity\" or \"parent\", but is \"world\"." },
        { Position(ZeroToOne, ""","at_end":"stop" """), "AnimateTransform.at_end must be \"keep\" or \"restore\", but is \"stop\"." },
        { Position("""[{"t":-1,"v":{"x":0,"y":0,"z":0}}]"""), "AnimateTransform.tracks.position.keys[0].t must be greater than or equal to zero, but is -1." },
        { Position("""[{"t":0,"v":{"x":0,"y":0,"z":0},"interpolation":"bounce"}]"""), "AnimateTransform.tracks.position.keys[0].interpolation must be one of" },
        { Position("""[{"v":{"x":0,"y":0,"z":0}}]"""), "AnimateTransform.tracks.position.keys[0].t is missing." },
        { Position("""[{"t":0,"v":1}]"""), "AnimateTransform.tracks.position.keys[0].v must be" },
        { """{ "type": "AnimateTransform", "entity": "Hero", "tracks": { "scale": { "keys": [ { "t": 0, "v": 0 } ] } } }""", "AnimateTransform.tracks.scale.keys[0].v must be above zero" },
        { """{ "type": "AnimateTransform", "entity": "Hero", "tracks": { "scale": { "keys": [ { "t": 0, "v": { "x": 1, "y": 1, "z": -1 } } ] } } }""", "AnimateTransform.tracks.scale.keys[0].v must be above zero" },
        { """{ "type": "AnimateTransform", "entity": "Hero", "tracks": { "scale": { "max": 0, "keys": [ { "t": 0, "v": 1 } ] } } }""", "AnimateTransform.tracks.scale.max must be a finite number above zero." },
        { """{ "type": "AnimateTransform", "entity": "Hero", "tracks": { "scale": { "min": 2, "max": 1, "keys": [ { "t": 0, "v": 1 } ] } } }""", "AnimateTransform.tracks.scale.min (2) is greater than its max (1)." },
        { """{ "type": "AnimateTransform", "entity": "Hero", "tracks": { "scale": { "scale_by": "big size", "keys": [ { "t": 0, "v": 1 } ] } } }""", "AnimateTransform.tracks.scale.scale_by 'big size' is not a parameter name" },
    };

    [Theory]
    [MemberData(nameof(Errors))]
    public void Validate_NamesTheKeyThatIsMissingOrWrong(string json, string message)
        => Assert.StartsWith(message, Assert.Single(Load(json).Validate().Messages).Message, StringComparison.Ordinal);

    [Fact]
    public void APropertyGivenTwiceInCode_IsRefused()
    {
        var action = new AnimateTransformCutsceneActionData { EntityName = "Hero" };
        for (int count = 0; count < 2; count++)
        {
            var track = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
            track.AddNumberKey(0d, 1f);
            action.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, track));
        }

        CutsceneValidationResult result = new CutsceneAsset { Name = "jump", RootAction = action }.Validate();

        Assert.Equal("AnimateTransform.tracks.scale is given twice.", Assert.Single(result.Messages).Message);
    }

    [Fact]
    public void TheParametersOfTheTracks_AreParametersOfTheCutscene()
    {
        CutsceneActionData action = Load("""
            { "type": "AnimateTransform", "entity": "Hero", "tracks": {
                "position": { "scale_by": "height", "keys": [ { "t": 0, "v": { "x": 0, "y": 1, "z": 0 } } ] },
                "rotation": { "keys": [ { "t": 0, "v": { "x": 0, "y": 1, "z": 0 } } ] },
                "scale": { "scale_by": "size", "keys": [ { "t": 0, "v": 1 } ] } } }
            """).RootAction;

        Assert.Equal(["height", "size"], CutscenePlayParameters.GetTrackParameterReferences(action));
        Assert.Empty(CutscenePlayParameters.GetTrackParameterReferences(new WaitCutsceneActionData()));
    }

    [Fact]
    public void TheSummary_NamesTheEntityTheTracksTheDurationAndTheReturn()
    {
        CutsceneActionData action = Load("""
            { "type": "AnimateTransform", "entity": "Hero", "at_end": "restore", "tracks": {
                "scale": { "keys": [ { "t": 0.8, "v": 1 } ] },
                "position": { "keys": [ { "t": 0, "v": { "x": 0, "y": 1, "z": 0 } } ] } } }
            """).RootAction;

        Assert.Equal("AnimateTransform  Hero  position, scale over 0.8 s, then back", CutsceneActionSummary.Describe(action));
    }
}
