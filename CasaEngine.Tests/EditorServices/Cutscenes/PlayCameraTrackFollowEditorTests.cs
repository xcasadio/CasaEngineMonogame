using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// The editor core of the <c>follow</c> and <c>bone</c> keys of <c>PlayCameraTrack</c> (ADR-0346) and of the <c>track</c> key of
/// both camera actions (ADR-0352): property rows, summary, read-only document, roles, timeline, load fidelity.
/// </summary>
public sealed class PlayCameraTrackFollowEditorTests
{
    private readonly EditorHistoryStack history = new();

    private static CutsceneEditSession Session(string[] roles, params CutsceneActionData[] actions)
    {
        var root = new SequenceCutsceneActionData();
        root.Actions.AddRange(actions);
        var asset = new CutsceneAsset { RootAction = root };
        asset.Roles.AddRange(roles);
        return new CutsceneEditSession(asset);
    }

    private static JObject Document(params JObject[] actions)
    {
        return new JObject
        {
            ["id"] = "5f9d4a52-6a3b-4a53-9d63-0a4b6b7c0004",
            ["name"] = "Fixture",
            ["type"] = "CutsceneAsset",
            ["version"] = 1,
            ["roles"] = new JArray("camera", "actor"),
            ["root_action"] = new JObject { ["type"] = "Sequence", ["actions"] = new JArray(actions) },
        };
    }

    private static JObject SavedAction(CutsceneEditSession session)
    {
        var saved = new JObject();
        CutsceneAssetJsonSerializer.Save(session.Asset, saved);
        return (JObject)saved["root_action"]!["actions"]![0]!;
    }

    private static SetCutsceneActionPropertyCommand Set(CutsceneEditSession session, CutsceneActionData action, string key, object? value)
        => new(session, action, CutsceneActionPropertyEditor.FindProperty(action, key)!, value);

    [Fact]
    public void TheRowsOfPlayCameraTrack_AreTheEntity_ThenTheTrack_ThenTheFollowedEntity_ThenTheBone()
    {
        var properties = CutsceneActionPropertyEditor.GetProperties(CutsceneActionTypes.PlayCameraTrack);

        Assert.Equal(["entity", "track", "follow", "bone"], properties.Select(property => property.Key));
        Assert.All(properties, property => Assert.Equal(CutsceneActionPropertyKind.String, property.Kind));
        Assert.Equal(CutsceneActionPropertySemantic.Entity, properties[0].Semantic);
        Assert.Equal(CutsceneActionPropertySemantic.CameraTrack, properties[1].Semantic);
        Assert.Equal(CutsceneActionPropertySemantic.Entity, properties[2].Semantic);
        Assert.Equal(CutsceneActionPropertySemantic.Joint, properties[3].Semantic);

        // StartCameraTrack does not follow (ADR-0346), and names a track as PlayCameraTrack does (ADR-0352).
        var start = CutsceneActionPropertyEditor.GetProperties(CutsceneActionTypes.StartCameraTrack);
        Assert.Equal(["entity", "track"], start.Select(property => property.Key));
        Assert.Equal(CutsceneActionPropertySemantic.CameraTrack, start[1].Semantic);
    }

    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void SettingTheTrack_WritesTheKeyAfterTheEntity_AndABlankTextWritesNoKey_AndUndoPutsItBack(string type)
    {
        CutsceneActionData action = CutsceneActionCatalog.Create(type);
        CutsceneActionPropertyEditor.FindProperty(action, "entity")!.SetValue(action, "Camera");
        var session = Session([], action);

        history.Execute(Set(session, action, "track", "shot-2"));
        var saved = SavedAction(session);
        Assert.Equal(["type", "entity", "track"], saved.Properties().Select(property => property.Name).ToArray());
        Assert.Equal("shot-2", saved["track"]!.ToString());

        history.Execute(Set(session, action, "track", string.Empty));
        Assert.False(SavedAction(session).ContainsKey("track"));

        history.Undo();
        Assert.Equal("shot-2", SavedAction(session)["track"]!.ToString());
        history.Undo();
        Assert.False(SavedAction(session).ContainsKey("track"));
    }

    [Fact]
    public void TheSummary_ShowsTheTrackOfACameraAction_OnlyWhenGiven()
    {
        var track = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-2" };
        var both = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-2", FollowName = "Hero", Bone = "Head" };
        var start = new StartCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-2" };

        Assert.Equal("PlayCameraTrack  Camera  plays shot-2", CutsceneActionSummary.Describe(track));
        Assert.Equal("PlayCameraTrack  Camera  plays shot-2  follows Hero:Head", CutsceneActionSummary.Describe(both));
        Assert.Equal("StartCameraTrack  Camera  plays shot-2", CutsceneActionSummary.Describe(start));
        Assert.Equal("PlayCameraTrack  Camera", CutsceneActionSummary.Describe(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = string.Empty }));
        Assert.Equal("StartCameraTrack  Camera", CutsceneActionSummary.Describe(new StartCameraTrackCutsceneActionData { EntityName = "Camera" }));
    }

    [Fact]
    public void TheReadOnlyDocument_ShowsTheTrackOfACameraAction_OnlyWhenGiven()
    {
        var asset = new CutsceneAsset
        {
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-2", FollowName = "Hero" },
                    new StartCameraTrackCutsceneActionData { EntityName = "Camera" },
                    new StartCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-3" },
                },
            },
        };

        var children = CutsceneReadOnlyDocumentBuilder.Build(asset).RootAction!.Children;

        static string[] Lines(CutsceneReadOnlyActionNode node) => node.Properties.Select(property => $"{property.Name}={property.Value}").ToArray();
        Assert.Equal(["entity=Camera", "track=shot-2", "follow=Hero"], Lines(children[0]));
        Assert.Equal(["entity=Camera"], Lines(children[1]));
        Assert.Equal(["entity=Camera", "track=shot-3"], Lines(children[2]));
    }

    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void TheTrack_IsLoadedWithoutLoss_AndSavedBackIdentically(string type)
    {
        var session = CutsceneEditSession.Load(Document(
            new JObject { ["type"] = type, ["entity"] = "Camera", ["track"] = "shot-2" }));

        Assert.Empty(session.LoadLosses);
        Assert.False(CutsceneSaveGuard.TryGetBlockingReason(session, out _));
        Assert.Equal("shot-2", SavedAction(session)["track"]!.ToString());
    }

    [Theory]
    [InlineData("PlayCameraTrack", 5)]
    [InlineData("PlayCameraTrack", "")]
    [InlineData("StartCameraTrack", true)]
    [InlineData("StartCameraTrack", "")]
    public void AMalformedTrack_IsReportedAsALoss_NamingTheKey(string type, object value)
    {
        var action = new JObject { ["type"] = type, ["entity"] = "Camera", ["track"] = JToken.FromObject(value) };

        var session = CutsceneEditSession.Load(Document(action));

        var loss = Assert.Single(session.LoadLosses, candidate => candidate.Key == "track");
        Assert.Equal(type, loss.Action!.Type);
        Assert.True(CutsceneSaveGuard.TryGetBlockingReason(session, out string reason));
        Assert.Contains("track", reason, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingFollowAndBone_WritesTheKeys_AndABlankTextWritesNoKey_AndUndoPutsThemBack()
    {
        var action = new PlayCameraTrackCutsceneActionData { EntityName = "Camera" };
        var session = Session([], action);

        history.Execute(Set(session, action, "follow", "$actor"));
        history.Execute(Set(session, action, "bone", "Head"));
        var saved = SavedAction(session);
        Assert.Equal("$actor", (string?)saved["follow"]);
        Assert.Equal("Head", (string?)saved["bone"]);

        history.Execute(Set(session, action, "follow", string.Empty));
        history.Execute(Set(session, action, "bone", string.Empty));
        saved = SavedAction(session);
        Assert.False(saved.ContainsKey("follow"));
        Assert.False(saved.ContainsKey("bone"));
        Assert.Equal("Camera", (string?)saved["entity"]);

        history.Undo();
        history.Undo();
        Assert.Equal("$actor", action.FollowName);
        Assert.Equal("Head", action.Bone);
        history.Undo();
        history.Undo();
        saved = SavedAction(session);
        Assert.False(saved.ContainsKey("follow"));
        Assert.False(saved.ContainsKey("bone"));
    }

    [Fact]
    public void TheSummary_ShowsWhatTheCameraFollows_OnlyWhenFollowIsGiven()
    {
        var plain = new PlayCameraTrackCutsceneActionData { EntityName = "Camera" };
        var entity = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "$actor" };
        var bone = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Hero", Bone = "Head" };
        var boneOnly = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", Bone = "Head" };

        Assert.Equal("PlayCameraTrack  Camera", CutsceneActionSummary.Describe(plain));
        Assert.Equal("PlayCameraTrack  Camera  follows $actor", CutsceneActionSummary.Describe(entity));
        Assert.Equal("PlayCameraTrack  Camera  follows Hero:Head", CutsceneActionSummary.Describe(bone));
        Assert.Equal("PlayCameraTrack  Camera", CutsceneActionSummary.Describe(boneOnly));
        Assert.Equal("PlayCameraTrack  (none)", CutsceneActionSummary.Describe(new PlayCameraTrackCutsceneActionData()));
        Assert.Equal("StartCameraTrack  Camera", CutsceneActionSummary.Describe(new StartCameraTrackCutsceneActionData { EntityName = "Camera" }));
    }

    [Fact]
    public void TheReadOnlyDocument_ShowsFollowAndBone_EachOnlyWhenGiven()
    {
        var asset = new CutsceneAsset
        {
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new PlayCameraTrackCutsceneActionData { EntityName = "Camera" },
                    new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "$actor" },
                    new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Hero", Bone = "Head" },
                },
            },
        };

        var children = CutsceneReadOnlyDocumentBuilder.Build(asset).RootAction!.Children;

        static string[] Lines(CutsceneReadOnlyActionNode node) => node.Properties.Select(property => $"{property.Name}={property.Value}").ToArray();
        Assert.Equal(["entity=Camera"], Lines(children[0]));
        Assert.Equal(["entity=Camera", "follow=$actor"], Lines(children[1]));
        Assert.Equal(["entity=Camera", "follow=Hero", "bone=Head"], Lines(children[2]));
    }

    [Fact]
    public void RenamingARole_RewritesTheEntityAndTheFollowOfOnePlayCameraTrack_InOneHistoryEntry()
    {
        var both = new PlayCameraTrackCutsceneActionData { EntityName = "$actor", FollowName = "$actor", Bone = "Head" };
        var followOnly = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "$actor" };
        var other = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "actor" };
        var session = Session(["actor"], both, new ParallelCutsceneActionData { Actions = { followOnly, other } });

        var command = CutsceneRoleEditing.TryCreateRename(session, 0, "hero", out string error);

        Assert.Equal(string.Empty, error);
        history.Execute(command!);
        Assert.Equal("$hero", both.EntityName);
        Assert.Equal("$hero", both.FollowName);
        Assert.Equal("$hero", followOnly.FollowName);
        Assert.Equal("actor", other.FollowName);
        Assert.DoesNotContain(session.Asset.Validate().Messages, message => message.Message.Contains("declared role", StringComparison.Ordinal));

        history.Undo();
        Assert.Equal("$actor", both.EntityName);
        Assert.Equal("$actor", both.FollowName);
        Assert.Equal("$actor", followOnly.FollowName);
        Assert.False(history.CanUndo);
        history.Redo();
        Assert.Equal("$hero", both.FollowName);
    }

    [Fact]
    public void ARoleUsedOnlyByFollow_CannotBeRemoved_AndTheReasonCountsTheActions()
    {
        var first = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "$actor" };
        var second = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "$actor", Bone = "Head" };
        var session = Session(["actor"], first, second);

        Assert.Equal([first, second], CutsceneRoleEditing.FindUsers(session.Asset, "actor"));
        Assert.Null(CutsceneRoleEditing.TryCreateRemove(session, 0, out string error));
        Assert.Equal("Role 'actor' is used by 2 action(s), the first at root_action.actions[0]: target another entity first.", error);

        first.FollowName = "Hero";
        second.FollowName = string.Empty;
        Assert.NotNull(CutsceneRoleEditing.TryCreateRemove(session, 0, out error));
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public void TheTimeline_ProjectsAPlayCameraTrackTheSameWayWithAndWithoutFollow()
    {
        var plain = new PlayCameraTrackCutsceneActionData { EntityName = "Camera" };
        var following = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Hero", Bone = "Head" };

        foreach (double? measured in new double?[] { null, 2.5 })
        {
            var plainLayout = CutsceneTimelineProjection.Build(Sequence(plain), measured is { } a ? new Dictionary<CutsceneActionData, double> { [plain] = a } : null);
            var followingLayout = CutsceneTimelineProjection.Build(Sequence(following), measured is { } b ? new Dictionary<CutsceneActionData, double> { [following] = b } : null);

            Assert.Equal(plainLayout.Rows.Select(row => (row.Label, row.Kind)), followingLayout.Rows.Select(row => (row.Label, row.Kind)));
            Assert.Equal(["Camera"], plainLayout.Rows.Select(row => row.Label));
            var plainItem = Assert.Single(plainLayout.Items);
            var followingItem = Assert.Single(followingLayout.Items);
            Assert.Equal((plainItem.Shape, plainItem.RowIndex, plainItem.SubRow, plainItem.StartSeconds, plainItem.DurationSeconds),
                (followingItem.Shape, followingItem.RowIndex, followingItem.SubRow, followingItem.StartSeconds, followingItem.DurationSeconds));
            Assert.Equal(plainLayout.DurationSeconds, followingLayout.DurationSeconds);
        }
    }

    [Fact]
    public void FollowAndBone_AreLoadedWithoutLoss_AndSavedBackIdentically()
    {
        var session = CutsceneEditSession.Load(Document(
            new JObject { ["type"] = "PlayCameraTrack", ["entity"] = "Camera", ["follow"] = "$actor", ["bone"] = "Head" }));

        Assert.Empty(session.LoadLosses);
        Assert.False(CutsceneSaveGuard.TryGetBlockingReason(session, out _));
        var saved = SavedAction(session);
        Assert.Equal("$actor", (string?)saved["follow"]);
        Assert.Equal("Head", (string?)saved["bone"]);
    }

    public static TheoryData<string, object> LossyFields => new()
    {
        { "follow", 5 },
        { "follow", "" },
        { "follow", true },
        { "bone", 5 },
        { "bone", "" },
        { "bone", false },
    };

    [Theory]
    [MemberData(nameof(LossyFields))]
    public void AMalformedFollowOrBone_IsReportedAsALoss_NamingTheKey(string key, object value)
    {
        var action = new JObject { ["type"] = "PlayCameraTrack", ["entity"] = "Camera", ["follow"] = "Hero", [key] = JToken.FromObject(value) };

        var session = CutsceneEditSession.Load(Document(action));

        var loss = Assert.Single(session.LoadLosses, candidate => candidate.Key == key);
        Assert.Equal(CutsceneActionTypes.PlayCameraTrack, loss.Action!.Type);
        Assert.Equal("root_action.actions[0]", loss.Path);
        Assert.True(CutsceneSaveGuard.TryGetBlockingReason(session, out string reason));
        Assert.Contains(key, reason, StringComparison.Ordinal);
    }

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }
}
