using CasaEngine.Core.Time;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The SetVisible cutscene action (ADR-0346) without a graphics device.</summary>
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
        Assert.Equal(["entity", "visible"], CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray());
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
