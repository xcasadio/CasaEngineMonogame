using CasaEngine.Core.Logging;
using CasaEngine.Core.Time;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.RenderGroups;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The SetVisible cutscene action (ADR-0346, ADR-0463) without a graphics device.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SetVisibleCutsceneActionTests
{
    private long _frame;

    [Fact]
    public void SaveLoad_RoundTripsBothFields_AndWritesOnlyTheKeysThatAreGiven()
    {
        var asset = new CutsceneAsset
        {
            Roles = { "actor" },
            RootAction = new SetVisibleCutsceneActionData { EntityName = "$actor", Visible = false },
        };
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal(["type", "entity", "visible"], root.Properties().Select(property => property.Name).ToArray());
        Assert.Equal("SetVisible", root["type"]!.ToString());
        Assert.Equal("$actor", root["entity"]!.ToString());
        Assert.False(root["visible"]!.Value<bool>());
        var back = Assert.IsType<SetVisibleCutsceneActionData>(loaded.RootAction);
        Assert.Equal("$actor", back.EntityName);
        Assert.False(back.Visible);
        Assert.Empty(back.FormatErrors);
        Assert.True(loaded.Validate().IsValid);

        var saveAgain = new JObject();
        CutsceneAssetJsonSerializer.Save(loaded, saveAgain);
        Assert.True(JToken.DeepEquals(node["root_action"], saveAgain["root_action"]));

        var bare = new JObject();
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { RootAction = new SetVisibleCutsceneActionData() }, bare);
        Assert.Equal(["type"], ((JObject)bare["root_action"]!).Properties().Select(property => property.Name).ToArray());
    }

    [Theory]
    [InlineData("""{ "type": "SetVisible", "visible": true }""", "SetVisible.entity is required.")]
    [InlineData("""{ "type": "SetVisible", "entity": "Actor" }""", "SetVisible.visible is required.")]
    [InlineData("""{ "type": "SetVisible", "entity": "", "visible": true }""", "SetVisible.entity must be a non-empty string")]
    [InlineData("""{ "type": "SetVisible", "entity": "Actor", "visible": "yes" }""", "SetVisible.visible must be true or false")]
    [InlineData("""{ "type": "SetVisible", "entity": "Actor", "visible": 1 }""", "SetVisible.visible must be true or false")]
    [InlineData("""{ "type": "SetVisible", "group": "scenery" }""", "SetVisible.visible is required.")]
    [InlineData("""{ "type": "SetVisible", "group": "  ", "visible": true }""", "SetVisible.group must")]
    [InlineData("""{ "type": "SetVisible", "group": 3, "visible": true }""", "SetVisible.group must be a non-empty string")]
    [InlineData("""{ "type": "SetVisible", "group": "scenery", "entity": "Actor", "visible": true }""", "SetVisible names an entity or a group, not both.")]
    public void Validate_NamesTheKeyThatIsMissingOrWrong(string json, string message)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse(json)));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_AcceptsARole_AndRefusesOneTheAssetDoesNotDeclare()
    {
        var declared = new CutsceneAsset { Roles = { "actor" }, RootAction = new SetVisibleCutsceneActionData { EntityName = "$actor", Visible = true } };
        var undeclared = new CutsceneAsset { Roles = { "actor" }, RootAction = new SetVisibleCutsceneActionData { EntityName = "$other", Visible = true } };

        Assert.True(declared.Validate().IsValid);
        Assert.Equal("SetVisible.entity '$other' is not a declared role of the cutscene.", Assert.Single(undeclared.Validate().Messages).Message);
        Assert.Equal("$actor", CutsceneRoles.GetEntityReference(declared.RootAction!));
    }

    [Fact]
    public void TheEditor_ListsTheActionAndItsFields_AndSummarisesIt()
    {
        var action = new SetVisibleCutsceneActionData();

        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == "SetVisible" && kind.Category == CutsceneActionCatalog.EntityCategory);
        Assert.IsType<SetVisibleCutsceneActionData>(CutsceneActionCatalog.Create("SetVisible"));
        Assert.Equal(["entity", "group", "visible"], CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray());
        Assert.True(CutsceneActionPropertyEditor.FindProperty(action, "visible")!.IsNullable);
        Assert.NotNull(CutsceneActionPropertyEditor.GetFormatErrors(action));
        Assert.Equal("SetVisible  (none) → ?", CutsceneActionSummary.Describe(action));
        Assert.Equal("SetVisible  Actor → hidden", CutsceneActionSummary.Describe(new SetVisibleCutsceneActionData { EntityName = "Actor", Visible = false }));
        Assert.Equal("SetVisible  $actor → visible", CutsceneActionSummary.Describe(new SetVisibleCutsceneActionData { EntityName = "$actor", Visible = true }));
    }

    [Fact]
    public void TheTimeline_PlacesTheActionAsAMarkerOnTheRowOfItsEntity()
    {
        var action = new SetVisibleCutsceneActionData { EntityName = "Actor", Visible = true };

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(action);

        var item = Assert.Single(layout.Items);
        Assert.Same(action, item.Action);
        Assert.Equal(CutsceneTimelineItemShape.Marker, item.Shape);
        Assert.Equal(0d, item.DurationSeconds);
    }

    [Fact]
    public void TheReadOnlyDocument_ShowsTheEntityAndTheVisibleFlag()
    {
        var action = new SetVisibleCutsceneActionData { EntityName = "Actor", Visible = false };

        CutsceneReadOnlyDocument document = CutsceneReadOnlyDocumentBuilder.Build(new CutsceneAsset { Name = "Show", RootAction = action });

        CutsceneReadOnlyActionNode node = document.RootAction!;
        Assert.Contains(node.Properties, property => property is { Name: "entity", Value: "Actor" });
        Assert.Contains(node.Properties, property => property is { Name: "visible", Value: "false" });
    }

    [Fact]
    public void TheAction_HidesAnEntityAtOnce_AndShowsItAgain()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor");
        Assert.True(actor.IsVisible);

        Play(world, Sequence(Action("Actor", false)));
        Assert.False(actor.IsVisible);
        Assert.False(actor.IsVisibleInHierarchy);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));

        Play(world, Sequence(Action("Actor", true)));
        Assert.True(actor.IsVisible);
        Assert.True(actor.IsVisibleInHierarchy);
    }

    [Fact]
    public void TheAction_LeavesOtherEntitiesAndTheChildrenOfTheEntityToTheHierarchy()
    {
        World world = new();
        Entity other = AddActor(world, "Other");
        Entity actor = AddActor(world, "Actor");
        Entity child = new() { Name = "Child", RootComponent = new TestSceneComponent() };
        actor.AddChild(child);

        Play(world, Sequence(Action("Actor", false)));

        Assert.True(other.IsVisible);
        Assert.True(child.IsVisible);
        Assert.False(child.IsVisibleInHierarchy);
    }

    [Fact]
    public void ARole_ChangesTheBoundEntityOnly()
    {
        var world = new World();
        Entity twin = AddActor(world, "Twin");
        Entity bound = AddActor(world, "Twin");
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor" }, RootAction = Action("$actor", false) };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = bound });
        Start(world);

        Assert.NotSame(twin, bound);
        Assert.False(bound.IsVisible);
        Assert.True(twin.IsVisible);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void ARoleWhoseEntityLeftTheWorld_FailsTheAction()
    {
        var world = new World();
        Entity actor = AddActor(world, "Actor");
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor" }, RootAction = Action("$actor", false) };
        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });
        world.Entities.Remove(actor);

        Start(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'$actor'", snapshot.ActiveActionStopReason);
        Assert.True(actor.IsVisible);
    }

    [Fact]
    public void AMissingEntity_FailsTheActionNamingIt()
    {
        World world = new();

        Play(world, Action("Ghost", false));

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Ghost'", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void AHiddenEntity_KeepsUpdating_VisibilityOnlyAffectsRendering()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor");

        Play(world, Action("Actor", false));

        Assert.False(actor.IsVisible);
        Assert.True(actor.IsEnabled);
        Assert.Contains(actor, world.Entities);
    }

    [Fact]
    public void AGroup_IsReadWrittenAndShownInTheEditor()
    {
        const string json = """{"type":"SetVisible","group":"scenery","visible":false}""";
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) });
        Assert.True(asset.Validate().IsValid);
        var saved = new JObject();
        CutsceneAssetJsonSerializer.Save(asset, saved);
        Assert.Equal(json, saved["root_action"]!.ToString(Newtonsoft.Json.Formatting.None));

        CutsceneActionData action = asset.RootAction!;
        Assert.Equal("SetVisible  group scenery → hidden", CutsceneActionSummary.Describe(action));
        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(action);
        CutsceneTimelineItem item = Assert.Single(layout.Items);
        Assert.Equal(CutsceneTimelineItemShape.Marker, item.Shape);
        Assert.Equal(CutsceneTimelineRowKind.RenderGroups, layout.Rows[item.RowIndex].Kind);
        CutsceneReadOnlyActionNode node = CutsceneReadOnlyDocumentBuilder.Build(asset).RootAction!;
        Assert.Equal(["group", "visible"], node.Properties.Select(property => property.Name).ToArray());
        Assert.Null(CutsceneRoles.GetEntityReference(action));
    }

    // The editor leaves an empty text in a field it clears: it is an absent target, whatever the order of the two edits.
    [Theory]
    [InlineData("entity", "Actor", "group", "scenery", true)]
    [InlineData("entity", "Actor", "group", "scenery", false)]
    [InlineData("group", "scenery", "entity", "Actor", true)]
    [InlineData("group", "scenery", "entity", "Actor", false)]
    public void TheEditor_SwitchesTheTarget_AndTheFileIsReadBack(string from, string oldTarget, string to, string newTarget, bool clearFirst)
    {
        var action = new SetVisibleCutsceneActionData { Visible = false };
        var asset = new CutsceneAsset { RootAction = action };
        var session = new CutsceneEditSession(asset);
        var history = new EditorHistoryStack();
        Set(from, oldTarget);
        if (clearFirst)
        {
            Set(from, string.Empty);
            Assert.StartsWith("SetVisible.entity is required", Assert.Single(asset.Validate().Messages).Message);
            Set(to, newTarget);
        }
        else
        {
            Set(to, newTarget);
            Assert.StartsWith("SetVisible names an entity or a group", Assert.Single(asset.Validate().Messages).Message);
            Set(from, string.Empty);
        }

        Assert.True(asset.Validate().IsValid);
        bool isGroup = to == "group";
        Assert.Equal(isGroup ? "SetVisible  group scenery → hidden" : "SetVisible  Actor → hidden", CutsceneActionSummary.Describe(action));
        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(action);
        Assert.Equal(isGroup ? CutsceneTimelineRowKind.RenderGroups : CutsceneTimelineRowKind.Entity, layout.Rows[Assert.Single(layout.Items).RowIndex].Kind);
        Assert.Equal([to, "visible"], CutsceneReadOnlyDocumentBuilder.Build(asset).RootAction!.Properties.Select(property => property.Name).ToArray());

        var saved = new JObject();
        CutsceneAssetJsonSerializer.Save(asset, saved);
        Assert.Equal($$"""{"type":"SetVisible","{{to}}":"{{newTarget}}","visible":false}""", saved["root_action"]!.ToString(Newtonsoft.Json.Formatting.None));
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, saved);
        Assert.True(loaded.Validate().IsValid);

        // Played as edited, without the round trip: the empty target is ignored there too.
        var world = new World();
        var actor = new Entity { Name = "Actor" };
        var floor = new Entity { Name = "Floor" };
        floor.AddComponent(new RenderGroupComponent { Group = "scenery" });
        world.AddRuntimeEntityImmediate(actor);
        world.AddRuntimeEntityImmediate(floor);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(15);
        var wait = new SequenceCutsceneActionData();
        wait.Actions.Add(action);
        wait.Actions.Add(new WaitCutsceneActionData { Seconds = 1f });
        director.Play(new CutsceneAsset { Name = "edited", RootAction = wait });
        director.Step();
        Assert.True(director.IsPlaying);
        Assert.Equal(isGroup, actor.IsVisible);
        Assert.Equal(isGroup, world.RuntimeSystems.RenderGroups.IsHidden("scenery"));

        void Set(string key, string text)
        {
            CutsceneActionProperty property = CutsceneActionPropertyEditor.FindProperty(action, key)!;
            Assert.True(property.TryParse(text, out object value, out _));
            history.Execute(new SetCutsceneActionPropertyCommand(session, action, property, value));
        }
    }

    [Fact]
    public void AGroupHiddenTwiceThenShown_IsShown_AndTheMembersKeepTheirOwnVisibility()
    {
        World world = new();
        Entity floor = AddMember(world, "Floor");
        Entity broken = AddMember(world, "Broken");
        broken.IsVisible = false;
        var wait = new WaitCutsceneActionData { Seconds = 1f };

        Play(world, new SequenceCutsceneActionData { Actions = { GroupAction(false), GroupAction(false), wait } });
        Assert.False(floor.IsDrawnVisible);
        Assert.True(floor.IsVisible);

        Play(world, new SequenceCutsceneActionData { Actions = { GroupAction(false), GroupAction(false), GroupAction(true), wait } });
        Assert.True(floor.IsDrawnVisible);
        Assert.False(broken.IsDrawnVisible);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    [Fact]
    public void ShowingAGroupAnotherSourceHides_LeavesItHidden()
    {
        World world = new();
        Entity floor = AddMember(world, "Floor");
        RenderGroupHideHandle game = world.RuntimeSystems.RenderGroups.Hide("scenery");

        Play(world, new SequenceCutsceneActionData { Actions = { GroupAction(false), GroupAction(true) } });

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.False(floor.IsDrawnVisible);
        world.RuntimeSystems.RenderGroups.Show(game);
        Assert.True(floor.IsDrawnVisible);
    }

    [Theory]
    [InlineData("fails")]
    [InlineData("completes")]
    [InlineData("cleared")]
    public void HoweverThePlayEnds_ItHidesTheGroupNoMore(string end)
    {
        World world = new();
        AddMember(world, "Floor");
        Play(world, new SequenceCutsceneActionData
        {
            Actions = { GroupAction(false), end == "fails" ? Action("Ghost", false) : new WaitCutsceneActionData { Seconds = end == "cleared" ? 1f : 0f } },
        });
        if (end == "cleared")
        {
            Assert.True(world.RuntimeSystems.RenderGroups.HasHides);
            world.Clear();
        }

        Assert.False(world.RuntimeSystems.RenderGroups.HasHides);
    }

    [Fact]
    public void AGroupNobodyIsIn_IsNamedOnceByAWarning_AndThePlayGoesOn()
    {
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            World world = new();
            Play(world, new SequenceCutsceneActionData { Actions = { GroupAction(false), GroupAction(true), GroupAction(false) } });

            Assert.Contains("'scenery'", Assert.Single(logger.Warnings), StringComparison.Ordinal);
            Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        }
        finally
        {
            Logs.Close();
        }
    }

    private static SetVisibleCutsceneActionData GroupAction(bool visible) => new() { Group = "scenery", Visible = visible };

    private static Entity AddMember(World world, string name)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        entity.AddComponent(new RenderGroupComponent { Group = "scenery" });
        world.AddRuntimeEntityImmediate(entity);
        return entity;
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }

        public void WriteTrace(string msg) { }

        public void WriteDebug(string msg) { }

        public void WriteInfo(string msg) { }

        public void WriteWarning(string msg) => Warnings.Add(msg);

        public void WriteError(string msg) { }
    }

    private static SetVisibleCutsceneActionData Action(string entity, bool visible)
        => new() { EntityName = entity, Visible = visible };

    private static CutsceneActionData Sequence(CutsceneActionData action)
        => new SequenceCutsceneActionData { Actions = { action } };

    private static CutsceneAsset Asset(CutsceneActionData action)
        => new() { Name = "SetVisible", RootAction = action };

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = action };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.Validate().Messages;
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    private static Entity AddActor(World world, string name)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        world.Entities.Add(entity);
        return entity;
    }

    private void Play(World world, CutsceneActionData action)
    {
        world.CutsceneDirector.Play(Asset(action));
        Start(world);
    }

    /// <summary>The first update of a play, which lets no time pass: the coroutine starts and runs its first step.</summary>
    private void Start(World world)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(0f, _frame));
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
