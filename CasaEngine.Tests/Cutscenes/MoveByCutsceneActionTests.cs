using CasaEngine.Core.Time;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The MoveBy cutscene action (ADR-0303) without a graphics device. The actors have a bare scene component as root. A step is
/// a quarter of a second, which a float adds exactly: the action starts during the first update, and the play clock reads a
/// quarter of a second more at each update after it. With a duration of one second, the entity is half way after three steps
/// and has arrived after five.
/// </summary>
public sealed class MoveByCutsceneActionTests
{
    private const float Step = 0.25f;

    private long _frame;

    [Fact]
    public void SaveLoad_RoundTripsEveryField_AndTheOffsetIsAnObjectLikeADestination()
    {
        var action = new MoveByCutsceneActionData
        {
            EntityName = "$actor",
            Offset = new Vector3(1.5f, -2f, 0.25f),
            Seconds = 0.75f,
        };
        var asset = new CutsceneAsset { Roles = { "actor" }, RootAction = action };
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal("MoveBy", root["type"]!.ToString());
        Assert.Equal("$actor", root["entity"]!.ToString());
        var offset = Assert.IsType<JObject>(root["offset"]);
        Assert.Equal([1.5f, -2f, 0.25f], new[] { offset["x"]!.Value<float>(), offset["y"]!.Value<float>(), offset["z"]!.Value<float>() });
        Assert.Equal(["x", "y", "z"], offset.Properties().Select(property => property.Name).ToArray());
        Assert.Equal(0.75f, root["seconds"]!.Value<float>());
        var back = Assert.IsType<MoveByCutsceneActionData>(loaded.RootAction);
        Assert.Equal("$actor", back.EntityName);
        Assert.Equal(new Vector3(1.5f, -2f, 0.25f), back.Offset);
        Assert.Equal(0.75f, back.Seconds);
        Assert.Empty(back.FormatErrors);
        Assert.True(loaded.Validate().IsValid);

        var saveAgain = new JObject();
        CutsceneAssetJsonSerializer.Save(loaded, saveAgain);
        Assert.True(JToken.DeepEquals(node["root_action"], saveAgain["root_action"]));
    }

    [Fact]
    public void Load_OfAnActionWithOnlyItsEntity_UsesTheDefaults()
    {
        MoveByCutsceneActionData action = Load("""{ "type": "MoveBy", "entity": "Actor" }""");

        Assert.Equal(Vector3.Zero, action.Offset);
        Assert.Equal(0f, action.Seconds);
        Assert.Empty(action.FormatErrors);
        Assert.True(new CutsceneAsset { RootAction = action }.Validate().IsValid);
    }

    [Fact]
    public void Load_ReadsIntegersAndFloatsInTheOffset()
    {
        MoveByCutsceneActionData action = Load("""{ "type": "MoveBy", "entity": "Actor", "offset": { "x": 1, "y": -2.5, "z": 3 } }""");

        Assert.Equal(new Vector3(1f, -2.5f, 3f), action.Offset);
        Assert.Empty(action.FormatErrors);
    }

    [Theory]
    [InlineData("""{ "type": "MoveBy" }""", "MoveBy.entity is required.")]
    [InlineData("""{ "type": "MoveBy", "entity": "" }""", "MoveBy.entity must be a non-empty string")]
    [InlineData("""{ "type": "MoveBy", "entity": "Actor", "offset": { "x": 1, "y": 2 } }""", "MoveBy.offset must be { \"x\", \"y\", \"z\" }, three finite numbers")]
    [InlineData("""{ "type": "MoveBy", "entity": "Actor", "offset": [1, 2, 3] }""", "MoveBy.offset must be { \"x\", \"y\", \"z\" }, three finite numbers")]
    [InlineData("""{ "type": "MoveBy", "entity": "Actor", "offset": { "x": 1, "y": "two", "z": 3 } }""", "MoveBy.offset must be { \"x\", \"y\", \"z\" }, three finite numbers")]
    [InlineData("""{ "type": "MoveBy", "entity": "Actor", "offset": { "x": 1, "y": 2, "z": null } }""", "MoveBy.offset must be { \"x\", \"y\", \"z\" }, three finite numbers")]
    [InlineData("""{ "type": "MoveBy", "entity": "Actor", "offset": 4 }""", "MoveBy.offset must be { \"x\", \"y\", \"z\" }, three finite numbers")]
    [InlineData("""{ "type": "MoveBy", "entity": "Actor", "seconds": -1 }""", "MoveBy.seconds must be greater than or equal to zero.")]
    [InlineData("""{ "type": "MoveBy", "entity": "Actor", "seconds": "slow" }""", "MoveBy.seconds must be a number")]
    public void Validate_NamesTheFieldThatIsWrong(string json, string message)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse(json)));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_AcceptsARole_AndRefusesOneTheAssetDoesNotDeclare()
    {
        var declared = new CutsceneAsset { Roles = { "actor" }, RootAction = new MoveByCutsceneActionData { EntityName = "$actor" } };
        var undeclared = new CutsceneAsset { Roles = { "actor" }, RootAction = new MoveByCutsceneActionData { EntityName = "$other" } };

        Assert.True(declared.Validate().IsValid);
        Assert.Equal("MoveBy.entity '$other' is not a declared role of the cutscene.", Assert.Single(undeclared.Validate().Messages).Message);
        Assert.Equal("$actor", CutsceneRoles.GetEntityReference(declared.RootAction!));
    }

    [Fact]
    public void TheCatalog_ListsTheActionUnderMovement_AndTheSummaryNamesTheEntity()
    {
        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == "MoveBy" && kind.Category == CutsceneActionCatalog.MovementCategory);
        Assert.IsType<MoveByCutsceneActionData>(CutsceneActionCatalog.Create("MoveBy"));
        Assert.Equal("MoveBy  Actor", CutsceneActionSummary.Describe(new MoveByCutsceneActionData { EntityName = "Actor" }));
        Assert.Equal("MoveBy  (none)", CutsceneActionSummary.Describe(new MoveByCutsceneActionData()));
    }

    [Fact]
    public void TheEditor_ListsEveryFieldOfTheAction_AndTheOffsetIsAVector()
    {
        var action = new MoveByCutsceneActionData();

        var properties = CutsceneActionPropertyEditor.GetProperties(action);

        Assert.Equal(["entity", "offset", "seconds"], properties.Select(property => property.Key).ToArray());
        Assert.Equal(CutsceneActionPropertyKind.Vector3, CutsceneActionPropertyEditor.FindProperty(action, "offset")!.Kind);
        Assert.NotNull(CutsceneActionPropertyEditor.GetFormatErrors(action));
    }

    [Fact]
    public void WithoutATime_TheEntityMovesAtOnce_ByTheOffset()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(1f, 2f, 3f));

        Play(world, Action("Actor", new Vector3(10f, -1f, 0.5f)));
        Tick(world);

        AssertVector(new Vector3(11f, 1f, 3.5f), actor.RootComponent!.Position);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void ADuration_MovesLinearlyOnThePlayClock_AndHalfWayItIsHalfTheWay()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(1f, 0f, 0f));
        MoveByCutsceneActionData action = Action("Actor", new Vector3(8f, 0f, 4f));
        action.Seconds = 1f;

        Play(world, action);
        Tick(world);
        AssertVector(new Vector3(1f, 0f, 0f), actor.RootComponent!.Position);
        Tick(world);
        AssertVector(new Vector3(3f, 0f, 1f), actor.RootComponent.Position);
        Tick(world);

        AssertVector(new Vector3(5f, 0f, 2f), actor.RootComponent.Position);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    [Fact]
    public void ADuration_EndsOnTheExactPositionOfTheInstantMove()
    {
        Vector3 offset = new(1.3f, -0.7f, 2.9f);
        World instantWorld = new();
        Entity instant = AddActor(instantWorld, "Actor", new Vector3(13f, 1f, 7f));
        Play(instantWorld, Action("Actor", offset));
        Tick(instantWorld);

        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(13f, 1f, 7f));
        MoveByCutsceneActionData action = Action("Actor", offset);
        action.Seconds = 1f;
        Play(world, action);
        for (int index = 0; index < 4; index++)
        {
            Tick(world);
            Assert.Equal(CutsceneRuntimeState.Playing, State(world));
            Assert.NotEqual(instant.RootComponent!.Position, actor.RootComponent!.Position);
        }

        Tick(world);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(instant.RootComponent!.Position, actor.RootComponent!.Position);
        Tick(world);
        Assert.Equal(instant.RootComponent.Position, actor.RootComponent.Position);
    }

    [Fact]
    public void TheOffset_IsInTheFrameOfTheEntity_ItsForwardIsItsOwnForward()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(5f, 0f, 5f));
        // A quarter turn about the vertical axis: the forward axis (-Z) points to -X, and the right axis (+X) to -Z.
        actor.RootComponent!.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);

        Play(world, Action("Actor", new Vector3(0f, 1f, -2f)));
        Tick(world);
        AssertVector(new Vector3(3f, 1f, 5f), actor.RootComponent.Position);

        World rightWorld = new();
        Entity right = AddActor(rightWorld, "Actor", new Vector3(5f, 0f, 5f));
        right.RootComponent!.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        Play(rightWorld, Action("Actor", new Vector3(3f, 0f, 0f)));
        Tick(rightWorld);
        AssertVector(new Vector3(5f, 0f, 2f), right.RootComponent.Position);

        World plain = new();
        Entity unturned = AddActor(plain, "Actor", new Vector3(5f, 0f, 5f));
        Play(plain, Action("Actor", new Vector3(0f, 1f, -2f)));
        Tick(plain);
        AssertVector(new Vector3(5f, 1f, 3f), unturned.RootComponent!.Position);
    }

    [Fact]
    public void TheFrameIsTheOneOfTheStart_AnEntityThatTurnsWhileItMovesStillArrivesWhereItWasSent()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", Vector3.Zero);
        MoveByCutsceneActionData action = Action("Actor", new Vector3(0f, 0f, -4f));
        action.Seconds = 1f;

        Play(world, action);
        Tick(world);
        Tick(world);
        actor.RootComponent!.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        for (int index = 0; index < 3; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(new Vector3(0f, 0f, -4f), actor.RootComponent.Position);
    }

    [Fact]
    public void AZeroOffset_DoesNotMove_AndTheActionStillLastsItsDuration()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(2f, 3f, 4f));
        MoveByCutsceneActionData action = Action("Actor", Vector3.Zero);
        action.Seconds = 1f;

        Play(world, action);
        for (int index = 0; index < 4; index++)
        {
            Tick(world);
            Assert.Equal(new Vector3(2f, 3f, 4f), actor.RootComponent!.Position);
            Assert.Equal(CutsceneRuntimeState.Playing, State(world));
        }

        Tick(world);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(new Vector3(2f, 3f, 4f), actor.RootComponent!.Position);
    }

    [Fact]
    public void ARole_MovesTheBoundEntityOnly()
    {
        var world = new World();
        Entity twin = AddActor(world, "Twin", Vector3.Zero);
        Entity bound = AddActor(world, "Twin", new Vector3(0f, 0f, 20f));
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor" }, RootAction = Action("$actor", new Vector3(3f, 0f, 0f)) };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = bound });
        Start(world);
        Tick(world);

        Assert.NotSame(twin, bound);
        AssertVector(new Vector3(3f, 0f, 20f), bound.RootComponent!.Position);
        Assert.Equal(Vector3.Zero, twin.RootComponent!.Position);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void TwoPlaysOfTheSameAsset_MoveTheirOwnEntityByTheirOwnFrame()
    {
        var world = new World();
        Entity left = AddActor(world, "Left", Vector3.Zero);
        Entity right = AddActor(world, "Right", new Vector3(0f, 0f, 10f));
        right.RootComponent!.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        CutsceneDirector rightDirector = world.RuntimeSystems.CreateCutsceneDirector();
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor" }, RootAction = Action("$actor", new Vector3(0f, 0f, -2f)) };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = left });
        rightDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = right });
        Start(world);
        Tick(world);

        AssertVector(new Vector3(0f, 0f, -2f), left.RootComponent!.Position);
        AssertVector(new Vector3(-2f, 0f, 10f), right.RootComponent.Position);
    }

    [Fact]
    public void ARoleWhoseEntityLeftTheWorld_FailsTheAction()
    {
        var world = new World();
        Entity actor = AddActor(world, "Actor", Vector3.Zero);
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor" }, RootAction = Action("$actor", Vector3.One) };
        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });
        world.Entities.Remove(actor);

        Start(world);
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'$actor'", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void AMissingEntity_FailsTheActionNamingIt()
    {
        World world = new();

        Play(world, Action("Ghost", Vector3.One));
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Ghost'", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void ADynamicPhysicsBody_FailsTheActionNamingTheEntity_AndLeavesThePose()
    {
        World world = new();
        Entity actor = AddCollisionActor(world, "Actor", PhysicsType.Dynamic, new Vector3(10f, 0f, 0f));
        MoveByCutsceneActionData action = Action("Actor", new Vector3(1f, 0f, 0f));
        action.Seconds = 1f;

        Play(world, action);
        Tick(world);
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Actor'", snapshot.ActiveActionStopReason);
        Assert.Contains("dynamic physics body", snapshot.ActiveActionStopReason);
        Assert.Equal(new Vector3(10f, 0f, 0f), actor.RootComponent!.Position);
    }

    [Fact]
    public void ACharacterController_FailsTheActionNamingTheEntity_AndLeavesThePose()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(10f, 0f, 0f));
        actor.AddComponent(new CharacterControllerComponent());

        Play(world, Action("Actor", new Vector3(1f, 0f, 0f)));
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Actor'", snapshot.ActiveActionStopReason);
        Assert.Contains("CharacterControllerComponent", snapshot.ActiveActionStopReason);
        Assert.Equal(new Vector3(10f, 0f, 0f), actor.RootComponent!.Position);
    }

    [Fact]
    public void AKinematicBody_IsMovedByTheGesture_AndReachesTheExactFinalPosition()
    {
        World instantWorld = new();
        Entity expected = AddActor(instantWorld, "Actor", new Vector3(10f, 0f, 3f));
        Play(instantWorld, Action("Actor", new Vector3(1.1f, 2.2f, 3.3f)));
        Tick(instantWorld);

        World world = new();
        Entity actor = AddCollisionActor(world, "Actor", PhysicsType.Kinetic, new Vector3(10f, 0f, 3f));
        MoveByCutsceneActionData action = Action("Actor", new Vector3(1.1f, 2.2f, 3.3f));
        action.Seconds = 1f;

        Play(world, action);
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(expected.RootComponent!.Position, actor.RootComponent!.Position);
    }

    [Fact]
    public void AStoppedPlay_LeavesTheEntityWhereItIs()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", Vector3.Zero);
        MoveByCutsceneActionData action = Action("Actor", new Vector3(8f, 0f, 0f));
        action.Seconds = 2f;

        Play(world, action);
        Tick(world);
        Tick(world);
        Tick(world);
        Vector3 stopped = actor.RootComponent!.Position;
        Assert.NotEqual(Vector3.Zero, stopped);
        Assert.NotEqual(new Vector3(8f, 0f, 0f), stopped);

        world.CutsceneDirector.Stop();
        for (int index = 0; index < 10; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
        Assert.Equal(stopped, actor.RootComponent.Position);
    }

    [Fact]
    public void TheInterpolatingUpdate_AllocatesNothing()
    {
        World world = new();
        AddActor(world, "Actor", new Vector3(10f, 0f, 3f));
        MoveByCutsceneActionData action = Action("Actor", new Vector3(1f, 2f, 3f));
        action.Seconds = 1000f;
        Play(world, action);
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        FrameTime frameTime = NextFrameTime();
        long before = AllocationWindow.Start();
        for (int index = 0; index < 100; index++)
        {
            world.RuntimeSystems.Update(frameTime);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    private static MoveByCutsceneActionData Action(string entity, Vector3 offset)
        => new() { EntityName = entity, Offset = offset };

    private static CutsceneAsset Asset(CutsceneActionData action)
        => new() { Name = "MoveBy", RootAction = action };

    private static MoveByCutsceneActionData Load(string json)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) });
        return Assert.IsType<MoveByCutsceneActionData>(asset.RootAction);
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = action };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.Validate().Messages;
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    private static void AssertVector(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");
    }

    private static Entity AddActor(World world, string name, Vector3 position)
    {
        var root = new TestSceneComponent();
        root.LocalPosition = position;
        var entity = new Entity { Name = name, RootComponent = root };
        world.Entities.Add(entity);
        return entity;
    }

    private static Entity AddCollisionActor(World world, string name, PhysicsType physicsType, Vector3 position)
    {
        var root = new CollisionComponent();
        root.PhysicsDefinition.PhysicsType = physicsType;
        root.LocalPosition = position;
        var entity = new Entity { Name = name, RootComponent = root };
        world.Entities.Add(entity);
        return entity;
    }

    private void Play(World world, CutsceneActionData action)
    {
        world.CutsceneDirector.Play(Asset(action));
        Start(world);
    }

    /// <summary>
    /// The first update of a play, which lets no time pass: the coroutine starts and runs its first step. Whatever it does at
    /// start is done when this returns.
    /// </summary>
    private void Start(World world)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(0f, _frame));
    }

    private FrameTime NextFrameTime()
    {
        _frame++;
        return FrameTime.FromElapsedTime(Step, _frame);
    }

    /// <summary>One update of the runtime of the world: the coroutines run, then the play clock advances by a step.</summary>
    private void Tick(World world) => world.RuntimeSystems.Update(NextFrameTime());

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
