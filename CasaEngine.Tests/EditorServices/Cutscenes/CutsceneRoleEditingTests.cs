using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The role list in the editor core (ADR-0302): the entity choice, the add, rename and remove commands, and the load fidelity of <c>roles</c>.</summary>
public sealed class CutsceneRoleEditingTests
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

    private static JObject Document(JToken? roles, params JObject[] actions)
    {
        var node = new JObject
        {
            ["id"] = "5f9d4a52-6a3b-4a53-9d63-0a4b6b7c0002",
            ["name"] = "Fixture",
            ["type"] = "CutsceneAsset",
            ["version"] = 1,
            ["root_action"] = new JObject { ["type"] = "Sequence", ["actions"] = new JArray(actions) },
        };
        if (roles != null)
        {
            node["roles"] = roles;
        }

        return node;
    }

    [Fact]
    public void TheEntityChoice_OffersADollarReferenceForEachRole_ThenTheEntities()
    {
        var asset = new CutsceneAsset();
        asset.Roles.AddRange(["attacker", "target", "attacker", "not valid", string.Empty]);

        var choices = CutsceneRoleEditing.GetEntityChoices(asset, ["Hero", "Boss"]);

        Assert.Equal(["$attacker", "$target", "Hero", "Boss"], choices);
        Assert.Equal(["Hero"], CutsceneRoleEditing.GetEntityChoices(new CutsceneAsset(), ["Hero"]));
    }

    [Fact]
    public void AddingARole_AppendsItInOneHistoryEntry_AndUndoRemovesIt()
    {
        var session = Session(["attacker"]);

        var command = CutsceneRoleEditing.TryCreateAdd(session, "  target ", out string error);

        Assert.Equal(string.Empty, error);
        Assert.NotNull(command);
        Assert.Equal("Add role target", command.Description);
        history.Execute(command);
        Assert.Equal(["attacker", "target"], session.Asset.Roles);

        history.Undo();
        Assert.Equal(["attacker"], session.Asset.Roles);
        Assert.False(history.CanUndo);
        history.Redo();
        Assert.Equal(["attacker", "target"], session.Asset.Roles);
    }

    [Theory]
    [InlineData("", "A role name must not be empty.")]
    [InlineData("   ", "A role name must not be empty.")]
    [InlineData("two words", "Role name 'two words' is not an identifier: use ASCII letters, digits, '-' and '_'.")]
    [InlineData("é", "Role name 'é' is not an identifier: use ASCII letters, digits, '-' and '_'.")]
    [InlineData("attacker", "Role 'attacker' is already declared.")]
    public void AddingABadOrDuplicateRole_IsRefusedWithTheReason(string name, string reason)
    {
        var session = Session(["attacker"]);

        Assert.Null(CutsceneRoleEditing.TryCreateAdd(session, name, out string error));
        Assert.Equal(reason, error);
        Assert.Equal(reason, CutsceneRoleEditing.GetAddRefusal(session, name));
        Assert.Equal(["attacker"], session.Asset.Roles);
    }

    [Fact]
    public void RenamingARole_RewritesEveryReference_InNestedContainers_InOneEntry_AndUndoPutsThemBack()
    {
        var first = new MoveToCutsceneActionData { EntityName = "$attacker" };
        var nested = new ShowSpriteCutsceneActionData { EntityName = "$attacker" };
        var inRepeat = new TintSpriteCutsceneActionData { EntityName = "$attacker" };
        var inAt = new HideSpriteCutsceneActionData { EntityName = "$attacker" };
        var other = new MoveToCutsceneActionData { EntityName = "$target" };
        var plain = new MoveToCutsceneActionData { EntityName = "attacker" };
        var session = Session(
            ["attacker", "target"],
            first,
            new ParallelCutsceneActionData { Actions = { nested, new RepeatCutsceneActionData { Count = 2, Actions = { inRepeat } } } },
            new AtCutsceneActionData { Seconds = 1, Actions = { inAt } },
            other,
            plain);

        var command = CutsceneRoleEditing.TryCreateRename(session, 0, "striker", out string error);

        Assert.Equal(string.Empty, error);
        Assert.NotNull(command);
        Assert.Equal("Rename role attacker to striker", command.Description);
        history.Execute(command);
        Assert.Equal(["striker", "target"], session.Asset.Roles);
        Assert.All(new CutsceneActionData[] { first, nested, inRepeat, inAt }, action => Assert.Equal("$striker", CutsceneRoles.GetEntityReference(action)));
        Assert.Equal("$target", other.EntityName);
        Assert.Equal("attacker", plain.EntityName);
        Assert.DoesNotContain(session.Asset.Validate().Messages, message => message.Message.Contains("declared role", StringComparison.Ordinal));

        history.Undo();
        Assert.Equal(["attacker", "target"], session.Asset.Roles);
        Assert.All(new CutsceneActionData[] { first, nested, inRepeat, inAt }, action => Assert.Equal("$attacker", CutsceneRoles.GetEntityReference(action)));
        Assert.False(history.CanUndo);
        history.Redo();
        Assert.Equal("$striker", first.EntityName);
    }

    [Theory]
    [InlineData(0, "attacker", "The role already has this name.")]
    [InlineData(0, "target", "Role 'target' is already declared.")]
    [InlineData(0, "", "A role name must not be empty.")]
    [InlineData(0, "a b", "Role name 'a b' is not an identifier: use ASCII letters, digits, '-' and '_'.")]
    [InlineData(5, "x", "The role is not in the cutscene.")]
    [InlineData(-1, "x", "The role is not in the cutscene.")]
    public void RenamingToABadName_OrAnUnknownRole_IsRefused(int index, string name, string reason)
    {
        var session = Session(["attacker", "target"]);

        Assert.Null(CutsceneRoleEditing.TryCreateRename(session, index, name, out string error));
        Assert.Equal(reason, error);
        Assert.Equal(["attacker", "target"], session.Asset.Roles);
    }

    [Fact]
    public void RemovingAnUnusedRole_IsOneEntry_AndUndoPutsItBackAtItsPlace()
    {
        var session = Session(["attacker", "target", "witness"], new MoveToCutsceneActionData { EntityName = "$target" });

        var command = CutsceneRoleEditing.TryCreateRemove(session, 0, out string error);

        Assert.Equal(string.Empty, error);
        Assert.NotNull(command);
        Assert.Equal("Remove role attacker", command.Description);
        history.Execute(command);
        Assert.Equal(["target", "witness"], session.Asset.Roles);

        history.Undo();
        Assert.Equal(["attacker", "target", "witness"], session.Asset.Roles);
    }

    [Fact]
    public void RemovingARoleThatAnActionTargets_IsRefused_AndNamesTheFirstUser()
    {
        var session = Session(
            ["attacker", "target"],
            new WaitCutsceneActionData { Seconds = 1 },
            new MoveToCutsceneActionData { EntityName = "$target" },
            new HideSpriteCutsceneActionData { EntityName = "$target" });

        Assert.Null(CutsceneRoleEditing.TryCreateRemove(session, 1, out string error));

        Assert.Equal("Role 'target' is used by 2 action(s), the first at root_action.actions[1]: target another entity first.", error);
        Assert.Equal(["attacker", "target"], session.Asset.Roles);
        Assert.Null(CutsceneRoleEditing.GetRemoveRefusal(session, 0));
        Assert.Equal("The role is not in the cutscene.", CutsceneRoleEditing.GetRemoveRefusal(session, 2));
    }

    [Fact]
    public void ARoleDeclaredTwice_CanLoseOneDeclaration_WhileAnActionTargetsIt_AndKeepsItsReferences()
    {
        var move = new MoveToCutsceneActionData { EntityName = "$attacker" };
        var session = Session(["attacker", "attacker"], move);

        Assert.Null(CutsceneRoleEditing.GetRemoveRefusal(session, 0));
        history.Execute(CutsceneRoleEditing.TryCreateRename(session, 1, "striker", out _)!);

        Assert.Equal(["attacker", "striker"], session.Asset.Roles);
        Assert.Equal("$attacker", move.EntityName);
    }

    [Fact]
    public void WritingTheRoles_ClearsTheFormatErrorAndTheLoadLoss_AndUndoRestoresThem()
    {
        var source = Document(new JArray("attacker", 5));
        var session = CutsceneEditSession.Load(source);
        Assert.NotNull(session.Asset.RolesFormatError);
        var loss = Assert.Single(session.LoadLosses);
        Assert.Equal(("roles", "roles"), (loss.Key, loss.Path));
        Assert.True(CutsceneSaveGuard.TryGetBlockingReason(session, out _));

        history.Execute(CutsceneRoleEditing.TryCreateAdd(session, "target", out _)!);

        Assert.Null(session.Asset.RolesFormatError);
        Assert.Empty(session.LoadLosses);
        Assert.False(CutsceneSaveGuard.TryGetBlockingReason(session, out string reason), reason);

        history.Undo();
        Assert.NotNull(session.Asset.RolesFormatError);
        Assert.Single(session.LoadLosses);
        Assert.Equal(["attacker"], session.Asset.Roles);
    }

    [Fact]
    public void LoadFidelity_AcceptsTheRolesOfAFile_AndReportsWhatASaveWouldDrop()
    {
        Assert.Empty(CutsceneEditSession.Load(Document(new JArray("attacker", "target"))).LoadLosses);
        Assert.Empty(CutsceneEditSession.Load(Document(new JArray())).LoadLosses);
        Assert.Empty(CutsceneEditSession.Load(Document(null)).LoadLosses);

        foreach (var roles in new JToken[] { new JArray("attacker", 5, "target"), new JArray(null, "x"), "attacker", new JObject(), JValue.CreateNull() })
        {
            var session = CutsceneEditSession.Load(Document(roles));
            var loss = Assert.Single(session.LoadLosses);
            Assert.Equal("roles", loss.Key);
            Assert.Null(loss.Action);
        }
    }

    [Fact]
    public void LoadFidelity_ChecksTheRoles_EvenWithoutARootAction()
    {
        var source = Document(new JArray("attacker", 5));
        source.Remove("root_action");

        Assert.Single(CutsceneEditSession.Load(source).LoadLosses);
    }

    [Fact]
    public void TheRolesOfAFile_AreSavedBackInTheSameOrder()
    {
        var session = CutsceneEditSession.Load(Document(new JArray("b", "a"), new JObject { ["type"] = "MoveTo", ["entity"] = "$a" }));
        history.Execute(CutsceneRoleEditing.TryCreateAdd(session, "c", out _)!);

        var saved = new JObject();
        CutsceneAssetJsonSerializer.Save(session.Asset, saved);

        Assert.Equal(["b", "a", "c"], saved["roles"]!.Select(role => (string?)role));
    }

    [Fact]
    public void RenamingARole_RewritesTheTowardOfFaceEntityAndMoveRelative_AndUndoPutsItBack()
    {
        var face = new FaceEntityCutsceneActionData { EntityName = "$attacker", TowardName = "$target" };
        var move = new MoveRelativeCutsceneActionData { EntityName = "$attacker", TowardName = "$target" };
        var towardOnly = new FaceEntityCutsceneActionData { EntityName = "Hero", TowardName = "$target" };
        var plain = new MoveRelativeCutsceneActionData { EntityName = "$attacker", TowardName = "target" };
        var session = Session(
            ["attacker", "target"],
            face,
            new ParallelCutsceneActionData { Actions = { move, towardOnly } },
            plain);

        var command = CutsceneRoleEditing.TryCreateRename(session, 1, "victim", out string error);

        Assert.Equal(string.Empty, error);
        Assert.NotNull(command);
        history.Execute(command);
        Assert.Equal("$victim", face.TowardName);
        Assert.Equal("$victim", move.TowardName);
        Assert.Equal("$victim", towardOnly.TowardName);
        Assert.Equal("$attacker", face.EntityName);
        Assert.Equal("$attacker", move.EntityName);
        Assert.Equal("target", plain.TowardName);
        Assert.DoesNotContain(session.Asset.Validate().Messages, message => message.Message.Contains("declared role", StringComparison.Ordinal));

        history.Undo();
        Assert.Equal("$target", face.TowardName);
        Assert.Equal("$target", move.TowardName);
        Assert.Equal("$target", towardOnly.TowardName);
        Assert.False(history.CanUndo);
        history.Redo();
        Assert.Equal("$victim", face.TowardName);
    }

    [Fact]
    public void RenamingARoleThatAnActionTargetsByEntityAndByToward_RewritesBothFields()
    {
        var face = new FaceEntityCutsceneActionData { EntityName = "$actor", TowardName = "$actor" };
        var session = Session(["actor"], face);

        history.Execute(CutsceneRoleEditing.TryCreateRename(session, 0, "hero", out _)!);

        Assert.Equal("$hero", face.EntityName);
        Assert.Equal("$hero", face.TowardName);
        history.Undo();
        Assert.Equal("$actor", face.EntityName);
        Assert.Equal("$actor", face.TowardName);
    }

    [Fact]
    public void ARoleUsedOnlyByToward_CannotBeRemoved_AndTheReasonCountsTheActions()
    {
        var face = new FaceEntityCutsceneActionData { EntityName = "Hero", TowardName = "$target" };
        var move = new MoveRelativeCutsceneActionData { EntityName = "Hero", TowardName = "$target" };
        var both = new FaceEntityCutsceneActionData { EntityName = "$target", TowardName = "$target" };
        var session = Session(["attacker", "target"], face, move, both);

        Assert.Equal([face, move, both], CutsceneRoleEditing.FindUsers(session.Asset, "target"));
        Assert.Empty(CutsceneRoleEditing.FindUsers(session.Asset, "attacker"));
        Assert.Null(CutsceneRoleEditing.TryCreateRemove(session, 1, out string error));
        Assert.Equal("Role 'target' is used by 3 action(s), the first at root_action.actions[0]: target another entity first.", error);
        Assert.Equal(["attacker", "target"], session.Asset.Roles);

        face.TowardName = "Boss";
        move.TowardName = "Boss";
        both.EntityName = "Boss";
        both.TowardName = "Boss";
        Assert.NotNull(CutsceneRoleEditing.TryCreateRemove(session, 1, out error));
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public void TheEntityOfRestoreTransformAndPlaySound_IsFollowedByTheRoleEditing()
    {
        var restore = new RestoreTransformCutsceneActionData { EntityName = "$actor" };
        var sound = new PlaySoundCutsceneActionData { EntityName = "$actor" };
        var clip = new PlayClipCutsceneActionData { EntityName = "$actor", Clip = "Swing" };
        var by = new MoveByCutsceneActionData { EntityName = "$actor" };
        var visible = new SetVisibleCutsceneActionData { EntityName = "$actor", Visible = true };
        var fade = new FadeEntityCutsceneActionData { EntityName = "$actor", Opacity = 0f };
        var session = Session(["actor"], restore, sound, clip, by, visible, fade);

        Assert.Equal([restore, sound, clip, by, visible, fade], CutsceneRoleEditing.FindUsers(session.Asset, "actor"));
        Assert.Equal("Role 'actor' is used by 6 action(s), the first at root_action.actions[0]: target another entity first.", CutsceneRoleEditing.GetRemoveRefusal(session, 0));

        history.Execute(CutsceneRoleEditing.TryCreateRename(session, 0, "hero", out _)!);

        Assert.All(new CutsceneActionData[] { restore, sound, clip, by, visible, fade }, action => Assert.Equal("$hero", CutsceneRoles.GetEntityReference(action)));
        history.Undo();
        Assert.All(new CutsceneActionData[] { restore, sound, clip, by, visible, fade }, action => Assert.Equal("$actor", CutsceneRoles.GetEntityReference(action)));
    }
}
