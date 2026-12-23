using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The load fidelity of the entity gestures and of <c>PlaySound.entity</c> (ADR-0303, ADR-0134): a field the loader drops or rewrites is reported.</summary>
public sealed class CutsceneEntityGestureFidelityTests
{
    private static JObject Document(params JObject[] actions)
    {
        return new JObject
        {
            ["id"] = "5f9d4a52-6a3b-4a53-9d63-0a4b6b7c0003",
            ["name"] = "Fixture",
            ["type"] = "CutsceneAsset",
            ["version"] = 1,
            ["roles"] = new JArray("actor", "target"),
            ["root_action"] = new JObject { ["type"] = "Sequence", ["actions"] = new JArray(actions) },
        };
    }

    private static JObject Vector(float x, float y, float z) => new() { ["x"] = x, ["y"] = y, ["z"] = z };

    [Fact]
    public void EveryFieldOfTheNewActions_IsLoadedWithoutLoss_AndSavedBackIdentically()
    {
        var source = Document(
            new JObject { ["type"] = "PlayClip", ["entity"] = "$actor", ["clip"] = "Swing", ["loop"] = true, ["wait"] = "none", ["hold"] = true, ["speed"] = 1.5, ["fade_seconds"] = 0.25 },
            new JObject { ["type"] = "FaceEntity", ["entity"] = "$actor", ["toward"] = "$target", ["seconds"] = 0.5, ["yaw_offset_degrees"] = -90 },
            new JObject { ["type"] = "MoveRelative", ["entity"] = "$actor", ["toward"] = "$target", ["stop_distance"] = 1.25, ["stop_distance_add"] = "reach", ["seconds"] = 2, ["keep_height"] = false },
            new JObject { ["type"] = "MoveBy", ["entity"] = "$actor", ["offset"] = Vector(0, 0.5f, -1.5f), ["seconds"] = 0.25, ["turn_degrees"] = 450 },
            new JObject { ["type"] = "RestoreTransform", ["entity"] = "$actor", ["position"] = true, ["rotation"] = false, ["seconds"] = 1 },
            new JObject { ["type"] = "PlaySound", ["sound_asset_id"] = Guid.NewGuid().ToString(), ["entity"] = "$target", ["bone"] = "hand_r", ["follow"] = true });

        var session = CutsceneEditSession.Load(source);

        Assert.Empty(session.LoadLosses);
        Assert.False(CutsceneSaveGuard.TryGetBlockingReason(session, out _));
        var saved = new JObject();
        CutsceneAssetJsonSerializer.Save(session.Asset, saved);
        var actions = (JArray)saved["root_action"]!["actions"]!;
        Assert.Equal("none", (string?)actions[0]["wait"]);
        Assert.Equal("$target", (string?)actions[1]["toward"]);
        Assert.Equal("reach", (string?)actions[2]["stop_distance_add"]);
        Assert.Equal(-1.5f, (float?)actions[3]["offset"]!["z"]);
        Assert.Equal(450f, (float?)actions[3]["turn_degrees"]);
        Assert.False((bool?)actions[4]["rotation"]);
        Assert.Equal("$target", (string?)actions[5]["entity"]);
        Assert.Equal("hand_r", (string?)actions[5]["bone"]);
        Assert.True((bool?)actions[5]["follow"]);
    }

    public static TheoryData<string, string, object?> LossyFields => new()
    {
        { "PlayClip", "entity", 5 },
        { "PlayClip", "clip", true },
        { "PlayClip", "loop", "yes" },
        { "PlayClip", "wait", "sometimes" },
        { "PlayClip", "hold", 1 },
        { "PlayClip", "speed", "fast" },
        { "PlayClip", "fade_seconds", "slow" },
        { "PlayClip", "start_seconds", "late" },
        { "PlayClip", "start_seconds_add", 7 },
        { "FaceEntity", "entity", 5 },
        { "FaceEntity", "toward", true },
        { "FaceEntity", "seconds", "soon" },
        { "FaceEntity", "yaw_offset_degrees", "left" },
        { "MoveRelative", "entity", 5 },
        { "MoveRelative", "toward", true },
        { "MoveRelative", "stop_distance", "near" },
        { "MoveRelative", "stop_distance_add", 7 },
        { "MoveRelative", "seconds", "soon" },
        { "MoveRelative", "keep_height", "yes" },
        { "MoveBy", "entity", 5 },
        { "MoveBy", "offset", "left" },
        { "MoveBy", "seconds", "soon" },
        { "MoveBy", "turn_degrees", "left" },
        { "RestoreTransform", "entity", 5 },
        { "RestoreTransform", "position", "yes" },
        { "RestoreTransform", "rotation", 0 },
        { "RestoreTransform", "seconds", "soon" },
        { "PlaySound", "entity", 5 },
        { "PlaySound", "entity", "" },
        { "PlaySound", "bone", 5 },
        { "PlaySound", "bone", "" },
        { "PlaySound", "follow", "yes" },
    };

    [Theory]
    [MemberData(nameof(LossyFields))]
    public void AFieldTheLoaderCouldNotRead_IsReportedAsALoss_NamingTheKeyAndTheAction(string type, string key, object? value)
    {
        var action = new JObject { ["type"] = type, [key] = JToken.FromObject(value!) };
        if (type == "PlayClip")
        {
            action.TryAdd("entity", "Hero");
            action.TryAdd("clip", "Swing");
        }

        var session = CutsceneEditSession.Load(Document(action));

        var loss = Assert.Single(session.LoadLosses, candidate => candidate.Key == key);
        Assert.Equal(type, loss.Action!.Type);
        Assert.Equal("root_action.actions[0]", loss.Path);
        Assert.True(CutsceneSaveGuard.TryGetBlockingReason(session, out string reason));
        Assert.Contains(key, reason, StringComparison.Ordinal);
    }

    [Fact]
    public void AFile_ThatSavesAnOffsetAsAnArray_IsReported_BecauseASaveWritesAnObject()
    {
        var session = CutsceneEditSession.Load(Document(new JObject { ["type"] = "MoveBy", ["entity"] = "$actor", ["offset"] = new JArray(1, 2, 3) }));

        Assert.Equal("offset", Assert.Single(session.LoadLosses).Key);
    }
}
