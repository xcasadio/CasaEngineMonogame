using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// The editor core of <c>CameraShot</c> (ADR-0355): the Inspector rows of the eye, the focus and their transitions, the format
/// errors and load losses under the path of their key, the roles, the summary and the read-only document.
/// </summary>
public sealed class CameraShotEditorTests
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

    private static JObject Document(JObject action, params string[] roles)
    {
        return new JObject
        {
            ["id"] = "5f9d4a52-6a3b-4a53-9d63-0a4b6b7c0005",
            ["name"] = "Fixture",
            ["type"] = "CutsceneAsset",
            ["version"] = 1,
            ["roles"] = new JArray(roles),
            ["root_action"] = new JObject { ["type"] = "Sequence", ["actions"] = new JArray(action) },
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
    public void TheRows_AreTheEntity_ThenTheEyeThenTheFocusByThePathOfTheirKey_ThenWait()
    {
        string[] Point(bool relative) =>
        [
            "position", "target", "targets", "bone", .. (relative ? new[] { "relative_to" } : []), "offset", "follow", "anchor_height",
            "offset_scale", "offset_turn_degrees", "offset_add",
            "orbit.degrees", "orbit.radius", "orbit.height", "orbit.degrees_per_second", "orbit.radius_per_second", "orbit.height_per_second",
            "orbit.seconds", "orbit.hold_at_end",
            "blend.curve", "blend.seconds", "blend.half_life_seconds", "blend.tolerance",
        ];
        string[] expected = ["entity", .. Point(true).Select(key => $"eye.{key}"), .. Point(false).Select(key => $"focus.{key}"), "wait"];

        var rows = CutsceneActionPropertyEditor.GetProperties(CutsceneActionTypes.CameraShot);

        Assert.Equal(expected, rows.Select(row => row.Key));
        Assert.Equal(CutsceneActionPropertySemantic.Entity, rows.Single(row => row.Key == "eye.target").Semantic);
        Assert.Equal(CutsceneActionPropertyKind.Vector3, rows.Single(row => row.Key == "focus.position").Kind);
        Assert.True(rows.Single(row => row.Key == "focus.position").IsNullable);
        Assert.Equal(CutsceneActionPropertyKind.Enum, rows.Single(row => row.Key == "eye.blend.curve").Kind);
        Assert.Equal(CutsceneActionPropertyKind.Enum, rows.Single(row => row.Key == "eye.relative_to").Kind);
        Assert.Equal(CutsceneActionPropertyKind.Boolean, rows.Single(row => row.Key == "eye.orbit.hold_at_end").Kind);
        Assert.Equal(CutsceneActionPropertyKind.Boolean, rows.Single(row => row.Key == "focus.anchor_height").Kind);
        Assert.DoesNotContain(rows, row => row.Key == "focus.relative_to");
    }

    [Fact]
    public void TheRowsOfARelativeEyeInOrbit_WriteTheirFields_AndAPointSetBackToItsDefaultsIsRemoved_AndUndoRestoresTheFile()
    {
        var shot = new CameraShotCutsceneActionData { EntityName = "Camera", Focus = new CameraShotPointData { Target = "Hero" } };
        var session = Session([], shot);
        string before = SavedAction(session).ToString();

        Assert.Equal(CameraShotRelativePoint.None, CutsceneActionPropertyEditor.FindProperty(shot, "eye.relative_to")!.GetValue(shot));
        Assert.Equal(true, CutsceneActionPropertyEditor.FindProperty(shot, "eye.anchor_height")!.GetValue(shot));
        Assert.Equal(false, CutsceneActionPropertyEditor.FindProperty(shot, "eye.orbit.hold_at_end")!.GetValue(shot));
        Assert.Null(shot.Eye);

        history.Execute(Set(session, shot, "eye.relative_to", CameraShotRelativePoint.Focus));
        history.Execute(Set(session, shot, "eye.anchor_height", false));
        history.Execute(Set(session, shot, "eye.orbit.degrees", 30f));
        history.Execute(Set(session, shot, "eye.orbit.radius", 4f));
        history.Execute(Set(session, shot, "eye.orbit.height", 1.5f));
        history.Execute(Set(session, shot, "eye.orbit.degrees_per_second", 90f));
        history.Execute(Set(session, shot, "eye.orbit.radius_per_second", -1f));
        history.Execute(Set(session, shot, "eye.orbit.height_per_second", 0.5f));
        history.Execute(Set(session, shot, "eye.orbit.seconds", 2f));
        history.Execute(Set(session, shot, "eye.orbit.hold_at_end", true));
        history.Execute(Set(session, shot, "focus.anchor_height", false));

        var eye = (JObject)SavedAction(session)["eye"]!;
        Assert.Equal(["relative_to", "anchor_height", "orbit"], eye.Properties().Select(property => property.Name).ToArray());
        Assert.Equal("focus", (string?)eye["relative_to"]);
        var orbit = (JObject)eye["orbit"]!;
        Assert.Equal(30f, (float)orbit["degrees"]!);
        Assert.Equal(4f, (float)orbit["radius"]!);
        Assert.Equal(1.5f, (float)orbit["height"]!);
        Assert.Equal(90f, (float)orbit["degrees_per_second"]!);
        Assert.Equal(-1f, (float)orbit["radius_per_second"]!);
        Assert.Equal(0.5f, (float)orbit["height_per_second"]!);
        Assert.Equal(2f, (float)orbit["seconds"]!);
        Assert.True((bool)orbit["hold_at_end"]!);
        Assert.False((bool)SavedAction(session)["focus"]!["anchor_height"]!);
        Assert.Equal(true, CutsceneActionPropertyEditor.FindProperty(shot, "eye.orbit.hold_at_end")!.GetValue(shot));
        Assert.True(session.Asset.Validate().IsValid);

        // Each field set back to its default: the last one (the hold at end) removes the eye.
        history.Execute(Set(session, shot, "eye.relative_to", CameraShotRelativePoint.None));
        history.Execute(Set(session, shot, "eye.anchor_height", true));
        foreach (string key in new[] { "degrees", "radius", "height", "degrees_per_second", "radius_per_second", "height_per_second", "seconds" })
        {
            history.Execute(Set(session, shot, $"eye.orbit.{key}", 0f));
        }

        Assert.NotNull(shot.Eye);
        history.Execute(Set(session, shot, "eye.orbit.hold_at_end", false));
        Assert.Null(shot.Eye);

        while (history.CanUndo)
        {
            history.Undo();
        }

        Assert.Equal(before, SavedAction(session).ToString());
    }

    [Fact]
    public void ARowOfAnAbsentPoint_ShowsTheDefaults_AndReadingDoesNotCreateThePoint()
    {
        var shot = new CameraShotCutsceneActionData { EntityName = "Camera" };

        Assert.Null(CutsceneActionPropertyEditor.FindProperty(shot, "eye.position")!.GetValue(shot));
        Assert.Equal(string.Empty, CutsceneActionPropertyEditor.FindProperty(shot, "eye.target")!.GetValue(shot));
        Assert.Equal(true, CutsceneActionPropertyEditor.FindProperty(shot, "eye.follow")!.GetValue(shot));
        Assert.Equal(CameraShotCurve.Cut, CutsceneActionPropertyEditor.FindProperty(shot, "focus.blend.curve")!.GetValue(shot));
        Assert.Equal(CameraShotBlend.DefaultTolerance, CutsceneActionPropertyEditor.FindProperty(shot, "focus.blend.tolerance")!.GetValue(shot));
        Assert.Null(shot.Eye);
        Assert.Null(shot.Focus);
    }

    [Fact]
    public void SettingARow_CreatesThePoint_AndClearingEveryRowRemovesIt_AndUndoPutsEachBack()
    {
        var shot = new CameraShotCutsceneActionData { EntityName = "Camera" };
        var session = Session(["actor"], shot);

        history.Execute(Set(session, shot, "eye.target", "$actor"));
        history.Execute(Set(session, shot, "eye.bone", "head"));
        history.Execute(Set(session, shot, "eye.offset", new Vector3(0f, 1.5f, -4f)));
        history.Execute(Set(session, shot, "eye.blend.curve", CameraShotCurve.Damp));
        history.Execute(Set(session, shot, "eye.blend.half_life_seconds", 0.25f));
        history.Execute(Set(session, shot, "eye.targets", new List<string>()));
        history.Execute(Set(session, shot, "wait", false));

        var saved = SavedAction(session);
        Assert.Equal(["type", "entity", "eye", "wait"], saved.Properties().Select(property => property.Name).ToArray());
        var eye = (JObject)saved["eye"]!;
        Assert.Equal(["target", "bone", "offset", "blend"], eye.Properties().Select(property => property.Name).ToArray());
        Assert.Equal("damp", (string?)eye["blend"]!["curve"]);
        Assert.Equal(0.25f, (float)eye["blend"]!["half_life_seconds"]!);
        Assert.True(session.Asset.Validate().IsValid);

        history.Execute(Set(session, shot, "eye.target", string.Empty));
        history.Execute(Set(session, shot, "eye.bone", string.Empty));
        history.Execute(Set(session, shot, "eye.offset", Vector3.Zero));
        history.Execute(Set(session, shot, "eye.blend.curve", CameraShotCurve.Cut));
        Assert.NotNull(shot.Eye);
        history.Execute(Set(session, shot, "eye.blend.half_life_seconds", 0f));
        Assert.Null(shot.Eye);
        Assert.False(SavedAction(session).ContainsKey("eye"));

        while (history.CanUndo)
        {
            history.Undo();
        }

        Assert.Null(shot.Eye);
        Assert.True(shot.Wait);
    }

    [Fact]
    public void TheFocusAndTheEyeAreIndependent_AndAFocusOfCentredEntitiesRoundTrips()
    {
        var shot = new CameraShotCutsceneActionData { EntityName = "Camera" };
        var session = Session(["a", "b"], shot);

        history.Execute(Set(session, shot, "focus.targets", new List<string> { "$a", "$b" }));
        history.Execute(Set(session, shot, "eye.position", new Vector3(1f, 2f, 3f)));

        Assert.Equal(["$a", "$b"], shot.Focus!.Targets);
        Assert.Equal(new Vector3(1f, 2f, 3f), shot.Eye!.Position);
        Assert.Null(shot.Eye.Target);
        Assert.Equal(["$a", "$b"], (IEnumerable<string>)CutsceneActionPropertyEditor.FindProperty(shot, "focus.targets")!.GetValue(shot)!);

        history.Execute(Set(session, shot, "eye.position", null));
        Assert.Null(shot.Eye);
        Assert.NotNull(shot.Focus);
    }

    [Fact]
    public void AFormatErrorOfAPointRow_IsSeenByTheValidatorUntilTheRowIsWritten()
    {
        var action = new JObject
        {
            ["type"] = "CameraShot",
            ["entity"] = "Camera",
            ["eye"] = new JObject { ["target"] = "Hero", ["follow"] = "yes" },
        };
        var session = CutsceneEditSession.Load(Document(action));
        var shot = (CameraShotCutsceneActionData)((SequenceCutsceneActionData)session.Asset.RootAction!).Actions[0];

        Assert.True(shot.FormatErrors.ContainsKey("eye.follow"));
        Assert.Contains(session.Asset.Validate().Messages, message => message.Message.Contains("eye.follow must be true or false", StringComparison.Ordinal));
        Assert.Contains(session.LoadLosses, loss => loss.Key == "eye.follow");
        Assert.True(CutsceneSaveGuard.TryGetBlockingReason(session, out _));

        history.Execute(Set(session, shot, "eye.follow", true));

        Assert.Empty(shot.FormatErrors);
        Assert.DoesNotContain(session.LoadLosses, loss => loss.Key == "eye.follow");
        Assert.True(session.Asset.Validate().IsValid);

        history.Undo();

        Assert.True(shot.FormatErrors.ContainsKey("eye.follow"));
        Assert.False(session.Asset.Validate().IsValid);
    }

    [Fact]
    public void AFileThatSpellsOutTheDefaults_LosesNothing_AndOneThatSpellsOutAnotherValueIsKept()
    {
        var action = new JObject
        {
            ["type"] = "CameraShot",
            ["entity"] = "Camera",
            ["wait"] = true,
            ["eye"] = new JObject
            {
                ["target"] = "Hero",
                ["follow"] = true,
                ["offset"] = new JObject { ["x"] = 0.0, ["y"] = 0.0, ["z"] = 0.0 },
                ["blend"] = new JObject { ["curve"] = "cut", ["seconds"] = 0.0, ["tolerance"] = 0.001 },
            },
            ["focus"] = new JObject { ["position"] = new JObject { ["x"] = 1.0, ["y"] = 2.0, ["z"] = 3.0 }, ["follow"] = false },
        };

        var session = CutsceneEditSession.Load(Document(action));

        Assert.Empty(session.LoadLosses);
        Assert.False(CutsceneSaveGuard.TryGetBlockingReason(session, out _));
        var shot = (CameraShotCutsceneActionData)((SequenceCutsceneActionData)session.Asset.RootAction!).Actions[0];
        Assert.False(shot.Focus!.Follow);
    }

    [Fact]
    public void RenamingARole_RewritesTheTargetAndTheTargetsOfTheEyeAndTheFocus_InOneHistoryEntry()
    {
        var shot = new CameraShotCutsceneActionData { EntityName = "$camera", Eye = new CameraShotPointData { Target = "$actor" } };
        shot.Focus = new CameraShotPointData();
        shot.Focus.Targets.AddRange(["$actor", "other", "$camera"]);
        var other = new CameraShotCutsceneActionData { EntityName = "Camera", Focus = new CameraShotPointData { Target = "actor" } };
        var session = Session(["actor", "camera"], shot, other);

        var command = CutsceneRoleEditing.TryCreateRename(session, 0, "hero", out string error);

        Assert.Equal(string.Empty, error);
        history.Execute(command!);
        Assert.Equal("$hero", shot.Eye!.Target);
        Assert.Equal(["$hero", "other", "$camera"], shot.Focus.Targets);
        Assert.Equal("actor", other.Focus!.Target);
        Assert.True(session.Asset.Validate().IsValid);

        history.Undo();
        Assert.Equal("$actor", shot.Eye.Target);
        Assert.Equal(["$actor", "other", "$camera"], shot.Focus.Targets);
        Assert.False(history.CanUndo);
    }

    [Fact]
    public void ARoleUsedOnlyByAFocusTarget_CannotBeRemoved_AndTheActionIsListedOnce()
    {
        var shot = new CameraShotCutsceneActionData { EntityName = "Camera", Focus = new CameraShotPointData() };
        shot.Focus.Targets.AddRange(["$actor", "$actor"]);
        shot.Eye = new CameraShotPointData { Target = "$actor" };
        var session = Session(["actor"], shot);

        Assert.Same(shot, Assert.Single(CutsceneRoleEditing.FindUsers(session.Asset, "actor")));
        Assert.Null(CutsceneRoleEditing.TryCreateRemove(session, 0, out string error));
        Assert.Contains("used by 1 action", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSummary_ShowsTheEyeAndTheFocus_AndTheirTransition_OnlyWhenGiven()
    {
        var shot = new CameraShotCutsceneActionData { EntityName = "Camera" };
        Assert.Equal("CameraShot  Camera", CutsceneActionSummary.Describe(shot));

        shot.Eye = new CameraShotPointData { Target = "$actor", Bone = "head" };
        shot.Eye.Transition.Curve = CameraShotCurve.Ease;
        shot.Eye.Transition.Seconds = 2f;
        shot.Focus = new CameraShotPointData { Position = new Vector3(1f, 2f, 3.5f) };
        Assert.Equal("CameraShot  Camera  eye $actor:head  ease 2 s  focus (1, 2, 3.5)", CutsceneActionSummary.Describe(shot));

        shot.Focus = new CameraShotPointData();
        shot.Focus.Targets.AddRange(["$a", "$b"]);
        shot.Focus.Transition.Curve = CameraShotCurve.Damp;
        shot.Focus.Transition.HalfLifeSeconds = 0.5f;
        Assert.Equal("CameraShot  Camera  eye $actor:head  ease 2 s  focus centre of 2  damp 0.5 s", CutsceneActionSummary.Describe(shot));

        shot.Eye = new CameraShotPointData { RelativeTo = CameraShotRelativePoint.Focus };
        shot.Eye.Orbit.Degrees = 30f;
        shot.Eye.Orbit.DegreesPerSecond = 90f;
        shot.Eye.Orbit.Seconds = 2f;
        Assert.Equal("CameraShot  Camera  eye around focus  orbit 30° 90°/s 2 s  focus centre of 2  damp 0.5 s", CutsceneActionSummary.Describe(shot));
    }

    [Fact]
    public void TheReadOnlyDocument_ShowsTheRowsOfThePointsTheShotHas()
    {
        var shot = new CameraShotCutsceneActionData { EntityName = "Camera", Eye = new CameraShotPointData { Target = "Hero" } };
        var asset = new CutsceneAsset { RootAction = new SequenceCutsceneActionData { Actions = { shot } } };

        var node = CutsceneReadOnlyDocumentBuilder.Build(asset).RootAction!.Children[0];

        var lines = node.Properties.Select(property => property.Name).ToArray();
        Assert.Equal(["entity", "wait"], lines.Take(2));
        Assert.Contains("eye.target", lines);
        Assert.Contains("eye.blend.curve", lines);
        Assert.DoesNotContain(lines, name => name.StartsWith("focus.", StringComparison.Ordinal));
        Assert.Equal("Hero", node.Properties.Single(property => property.Name == "eye.target").Value);
        Assert.Contains("eye.relative_to", lines);
        Assert.Contains("eye.orbit.hold_at_end", lines);
    }
}
