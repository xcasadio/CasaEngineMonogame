using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The data of the FollowPath cutscene action: its file format and its validation.</summary>
public sealed class FollowPathCutsceneActionTests
{
    private const string ThreePoints = """
        {
          "type": "FollowPath",
          "entity": "$walker",
          "points": [
            { "time": 0, "position": { "x": 0, "y": 0, "z": 0 } },
            { "time": 0.5, "position": { "x": 1, "y": 0, "z": 0 }, "event": { "name": "step", "payload": "left" } },
            { "time": 1.25, "position": { "x": 1, "y": 0.5, "z": -2 } }
          ]
        }
        """;

    [Fact]
    public void SaveLoad_OfThreePointsWithAnEvent_RoundTripsThePoints_AndWritesNoOptionalFieldThatWasNotGiven()
    {
        var asset = new CutsceneAsset { Roles = { "walker" } };
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["roles"] = new JArray("walker"), ["root_action"] = JObject.Parse(ThreePoints) });
        var loaded = Assert.IsType<FollowPathCutsceneActionData>(asset.RootAction);

        Assert.Equal("$walker", loaded.EntityName);
        Assert.Equal(3, loaded.Points.Count);
        Assert.Equal([0f, 0.5f, 1.25f], loaded.Points.Select(point => point.Time!.Value).ToArray());
        Assert.Equal(new Vector3(1f, 0.5f, -2f), loaded.Points[2].Position);
        Assert.Null(loaded.Points[0].Event);
        Assert.Equal("step", loaded.Points[1].Event!.Name);
        Assert.Equal("left", loaded.Points[1].Event.Payload);
        Assert.Null(loaded.Seconds);
        Assert.Null(loaded.Orient);
        Assert.Null(loaded.YawOffsetDegrees);
        Assert.Equal(1.25f, loaded.GetDurationSeconds());
        Assert.Empty(loaded.FormatErrors);
        Assert.True(asset.Validate().IsValid);

        var saved = new JObject();
        CutsceneAssetJsonWriter.Save(asset, saved);
        var root = (JObject)saved["root_action"]!;
        Assert.Equal(["type", "entity", "points"], root.Properties().Select(property => property.Name).ToArray());
        var points = Assert.IsType<JArray>(root["points"]);
        Assert.Equal(3, points.Count);
        Assert.Equal(["time", "position"], ((JObject)points[0]).Properties().Select(property => property.Name).ToArray());
        Assert.Equal(["time", "position", "event"], ((JObject)points[1]).Properties().Select(property => property.Name).ToArray());
        Assert.Equal(0.5f, points[1]["time"]!.Value<float>());
        Assert.Equal(-2f, points[2]["position"]!["z"]!.Value<float>());
        Assert.Equal("step", points[1]["event"]!["name"]!.ToString());
        Assert.Equal("left", points[1]["event"]!["payload"]!.ToString());

        var again = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(again, saved);
        var savedAgain = new JObject();
        CutsceneAssetJsonWriter.Save(again, savedAgain);
        Assert.True(JToken.DeepEquals(saved["root_action"], savedAgain["root_action"]));
    }

    [Fact]
    public void SaveLoad_WritesTheOptionalFieldsThatAreGiven()
    {
        FollowPathCutsceneActionData action = Load("""
            {
              "type": "FollowPath", "entity": "Walker", "seconds": 3, "orient": "Path", "yaw_offset_degrees": 90,
              "points": [ { "time": 2, "position": { "x": 1, "y": 2, "z": 3 }, "event": { "name": "arrived" } } ]
            }
            """);

        Assert.Equal(3f, action.Seconds);
        Assert.Equal(FollowPathOrientation.Path, action.Orient);
        Assert.Equal(90f, action.YawOffsetDegrees);
        Assert.Equal(3f, action.GetDurationSeconds());
        Assert.Null(action.Points[0].Event!.Payload);

        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = action }, node);
        var root = (JObject)node["root_action"]!;
        Assert.Equal(3f, root["seconds"]!.Value<float>());
        Assert.Equal("Path", root["orient"]!.ToString());
        Assert.Equal(90f, root["yaw_offset_degrees"]!.Value<float>());
        var eventNode = Assert.IsType<JObject>(root["points"]![0]!["event"]);
        Assert.Equal(["name"], eventNode.Properties().Select(property => property.Name).ToArray());
    }

    [Fact]
    public void ARole_IsTheEntityReferenceOfTheAction()
    {
        var declared = new CutsceneAsset { Roles = { "walker" }, RootAction = Action("$walker") };
        var undeclared = new CutsceneAsset { Roles = { "walker" }, RootAction = Action("$other") };

        Assert.True(declared.Validate().IsValid);
        Assert.Equal("FollowPath.entity '$other' is not a declared role of the cutscene.", Assert.Single(undeclared.Validate().Messages).Message);
        Assert.Equal("$walker", CutsceneRoles.GetEntityReference(declared.RootAction!));
    }

    [Fact]
    public void SaveLoad_OfTheShapeTheEaseAndTheTurnTime_RoundTripsThem()
    {
        FollowPathCutsceneActionData action = Load("""
            {
              "type": "FollowPath", "entity": "Walker", "shape": "Smooth", "ease": "InOut", "turn_seconds": 0.25,
              "points": [ { "time": 0, "position": { "x": 0, "y": 0, "z": 0 } } ]
            }
            """);

        Assert.Equal(FollowPathShape.Smooth, action.Shape);
        Assert.Equal(FollowPathEase.InOut, action.Ease);
        Assert.Equal(0.25f, action.TurnSeconds);

        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = action }, node);
        Assert.Equal(2, node["version"]!.Value<int>());
        var root = (JObject)node["root_action"]!;
        Assert.Equal("Smooth", root["shape"]!.ToString());
        Assert.Equal("InOut", root["ease"]!.ToString());
        Assert.Equal(0.25f, root["turn_seconds"]!.Value<float>());

        var copy = Assert.IsType<FollowPathCutsceneActionData>(CutsceneActionCatalog.Clone(action));
        Assert.Equal((action.Shape, action.Ease, action.TurnSeconds), (copy.Shape, copy.Ease, copy.TurnSeconds));
    }

    [Fact]
    public void SaveLoad_WritesNoneOfThemAtItsDefault_EvenWhenTheFileSpellsItOut()
    {
        FollowPathCutsceneActionData action = Load("""
            {
              "type": "FollowPath", "entity": "Walker", "shape": "Linear", "ease": "None", "turn_seconds": 0,
              "points": [ { "time": 0, "position": { "x": 0, "y": 0, "z": 0 } } ]
            }
            """);

        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = action }, node);

        Assert.Equal(["type", "entity", "points"], ((JObject)node["root_action"]!).Properties().Select(property => property.Name).ToArray());
    }

    [Fact]
    public void Validate_RefusesAShapeOrAnEaseOrATurnTimeThatIsWrong()
    {
        const string Points = """ "points": [ { "time": 0, "position": { "x": 0, "y": 0, "z": 0 } } ] }""";
        (string Field, string Message)[] cases =
        [
            ("\"shape\": \"Round\"", "FollowPath.shape must be one of Linear, Smooth"),
            ("\"ease\": 1", "FollowPath.ease must be one of None, In, Out, InOut"),
            ("\"turn_seconds\": -1", "FollowPath.turn_seconds must be a finite number greater than or equal to zero, but is -1."),
            ("\"turn_seconds\": \"slow\"", "FollowPath.turn_seconds must be a number"),
        ];

        foreach ((string field, string message) in cases)
        {
            CutsceneValidationMessage error = Assert.Single(ValidateAction(JObject.Parse($"{{ \"type\": \"FollowPath\", \"entity\": \"Walker\", {field}, {Points}")));

            Assert.Equal("root_action", error.Path);
            Assert.StartsWith(message, error.Message);
        }

        var action = Action("Walker");
        action.TurnSeconds = float.NaN;
        Assert.StartsWith("FollowPath.turn_seconds", Assert.Single(new CutsceneAsset { RootAction = action }.Validate().Messages).Message);
    }

    [Theory]
    [InlineData("""{ "type": "FollowPath", "points": [ { "time": 0, "position": { "x": 0, "y": 0, "z": 0 } } ] }""", "root_action", "FollowPath.entity is required.")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker" }""", "root_action", "FollowPath.points must hold at least one point.")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": [] }""", "root_action", "FollowPath.points must hold at least one point.")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": 3 }""", "root_action", "FollowPath.points must be a list of points")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": [ 3 ] }""", "root_action", "FollowPath.points[0] must be an object with time and position")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": [ { "position": { "x": 0, "y": 0, "z": 0 } } ] }""", "root_action.points[0]", "FollowPath.points[0].time is required.")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": [ { "time": -0.5, "position": { "x": 0, "y": 0, "z": 0 } } ] }""", "root_action.points[0]", "FollowPath.points[0].time must be a finite number greater than or equal to zero")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": [ { "time": "soon", "position": { "x": 0, "y": 0, "z": 0 } } ] }""", "root_action.points[0]", "FollowPath.points[0].time must be a number")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": [ { "time": 0 } ] }""", "root_action.points[0]", "FollowPath.points[0].position is required.")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": [ { "time": 0, "position": [0, 0, 0] } ] }""", "root_action.points[0]", "FollowPath.points[0].position must be { \"x\", \"y\", \"z\" }, three finite numbers")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": [ { "time": 0, "position": { "x": 0, "y": 0 } } ] }""", "root_action.points[0]", "FollowPath.points[0].position must be { \"x\", \"y\", \"z\" }, three finite numbers")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": [ { "time": 0, "position": { "x": 0, "y": 0, "z": 0 }, "event": "step" } ] }""", "root_action.points[0]", "FollowPath.points[0].event must be an object")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": [ { "time": 0, "position": { "x": 0, "y": 0, "z": 0 }, "event": { "payload": "left" } } ] }""", "root_action.points[0]", "FollowPath.points[0].event.name is required.")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "points": [ { "time": 0, "position": { "x": 0, "y": 0, "z": 0 }, "event": { "name": "step", "payload": 4 } } ] }""", "root_action.points[0]", "FollowPath.points[0].event.payload must be a string")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "seconds": 1, "points": [ { "time": 2, "position": { "x": 0, "y": 0, "z": 0 } } ] }""", "root_action", "FollowPath.seconds (1) must be at least the time of the last point (2).")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "seconds": "long", "points": [ { "time": 0, "position": { "x": 0, "y": 0, "z": 0 } } ] }""", "root_action", "FollowPath.seconds must be a number")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "orient": "Target", "points": [ { "time": 0, "position": { "x": 0, "y": 0, "z": 0 } } ] }""", "root_action", "FollowPath.orient must be one of None, Path")]
    [InlineData("""{ "type": "FollowPath", "entity": "Walker", "yaw_offset_degrees": true, "points": [ { "time": 0, "position": { "x": 0, "y": 0, "z": 0 } } ] }""", "root_action", "FollowPath.yaw_offset_degrees must be a number")]
    public void Validate_NamesTheFieldThatIsWrong_OnThePathOfThePoint(string json, string path, string message)
    {
        CutsceneValidationMessage error = Assert.Single(ValidateAction(JObject.Parse(json)));

        Assert.Equal(CutsceneValidationSeverity.Error, error.Severity);
        Assert.Equal(path, error.Path);
        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_RefusesTimesThatDoNotIncreaseStrictly()
    {
        CutsceneValidationMessage error = Assert.Single(ValidateAction(JObject.Parse("""
            {
              "type": "FollowPath", "entity": "Walker",
              "points": [
                { "time": 1, "position": { "x": 0, "y": 0, "z": 0 } },
                { "time": 1, "position": { "x": 1, "y": 0, "z": 0 } }
              ]
            }
            """)));

        Assert.Equal("root_action.points[1]", error.Path);
        Assert.Equal("FollowPath.points[1].time (1) must be greater than the time of the point before it (1): the times of the points must increase strictly.", error.Message);
    }

    [Fact]
    public void Validate_RefusesANonFiniteTimeOrPositionSetInCode()
    {
        var action = Action("Walker");
        action.Points[0].Time = float.NaN;
        action.Points.Add(new FollowPathPoint { Time = 1f, Position = new Vector3(float.PositiveInfinity, 0f, 0f) });

        IReadOnlyList<CutsceneValidationMessage> messages = new CutsceneAsset { RootAction = action }.Validate().Messages;

        Assert.Equal(2, messages.Count);
        Assert.StartsWith("FollowPath.points[0].time must be a finite number greater than or equal to zero", messages[0].Message);
        Assert.Equal("FollowPath.points[1].position must be three finite numbers.", messages[1].Message);
    }

    [Fact]
    public void Validate_AcceptsASecondsEqualToTheLastTime_AndAPointAtTimeZero()
    {
        FollowPathCutsceneActionData action = Load("""
            { "type": "FollowPath", "entity": "Walker", "seconds": 2, "points": [ { "time": 0, "position": { "x": 0, "y": 0, "z": 0 } }, { "time": 2, "position": { "x": 1, "y": 0, "z": 0 } } ] }
            """);

        Assert.True(new CutsceneAsset { RootAction = action }.Validate().IsValid);
    }

    /// <summary>The sample file of the engine that holds a path: reading and saving it writes the same text.</summary>
    [Fact]
    public void TheSampleCutsceneWithAPath_IsSavedAsItWas()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !Directory.Exists(Path.Combine(directory.FullName, "Projects", "WalkMeshSample")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        string text = File.ReadAllText(Path.Combine(directory.FullName, "Projects", "WalkMeshSample", "Cutscenes", "walk.cutscene"));
        var asset = new CutsceneAsset();
        asset.Load(JObject.Parse(text));
        var saved = new JObject();
        CutsceneAssetJsonWriter.Save(asset, saved);

        Assert.Equal(text.ReplaceLineEndings("\n").TrimEnd(), saved.ToString().ReplaceLineEndings("\n"));
    }

    private static FollowPathCutsceneActionData Action(string entity)
    {
        var action = new FollowPathCutsceneActionData { EntityName = entity };
        action.Points.Add(new FollowPathPoint { Time = 0f, Position = Vector3.Zero });
        return action;
    }

    private static FollowPathCutsceneActionData Load(string json)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) });
        return Assert.IsType<FollowPathCutsceneActionData>(asset.RootAction);
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = action });
        return asset.Validate().Messages;
    }
}
