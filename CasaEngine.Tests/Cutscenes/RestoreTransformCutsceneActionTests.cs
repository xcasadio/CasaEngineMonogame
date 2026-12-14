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
/// The RestoreTransform cutscene action and the poses the play records for it (ADR-0303) without a graphics device. The actors
/// have a bare scene component as root. A step is a quarter of a second, which a float adds exactly: the action starts during
/// the first update, and the play clock reads a quarter of a second more at each update after it. With a duration of one
/// second, the entity is half way after three steps and has arrived after five. A test plays the asset, moves the entity
/// away, then runs the first update: the pose of the play is the one the entity had at the call to Play, and the action reads
/// the pose it has when the first update starts it.
/// </summary>
public sealed class RestoreTransformCutsceneActionTests
{
    private const float Step = 0.25f;

    private static readonly Vector3 StartPosition = new(1f, 2f, 3f);
    private static readonly Quaternion StartOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver4);
    private static readonly Vector3 MovedPosition = new(11f, -4f, 7f);
    private static readonly Quaternion MovedOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);

    private long _frame;

    [Fact]
    public void SaveLoad_RoundTripsEveryField()
    {
        var action = new RestoreTransformCutsceneActionData
        {
            EntityName = "$actor",
            Position = false,
            Rotation = true,
            Seconds = 0.75f,
        };
        var asset = new CutsceneAsset { Roles = { "actor" }, RootAction = action };
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal("RestoreTransform", root["type"]!.ToString());
        Assert.Equal("$actor", root["entity"]!.ToString());
        Assert.False(root["position"]!.Value<bool>());
        Assert.True(root["rotation"]!.Value<bool>());
        Assert.Equal(0.75f, root["seconds"]!.Value<float>());
        var back = Assert.IsType<RestoreTransformCutsceneActionData>(loaded.RootAction);
        Assert.Equal("$actor", back.EntityName);
        Assert.False(back.Position);
        Assert.True(back.Rotation);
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
        RestoreTransformCutsceneActionData action = Load("""{ "type": "RestoreTransform", "entity": "$actor" }""");

        Assert.True(action.Position);
        Assert.True(action.Rotation);
        Assert.Equal(0f, action.Seconds);
        Assert.Empty(action.FormatErrors);
        Assert.True(new CutsceneAsset { Roles = { "actor" }, RootAction = action }.Validate().IsValid);
    }

    [Theory]
    [InlineData("""{ "type": "RestoreTransform" }""", "RestoreTransform.entity is required.")]
    [InlineData("""{ "type": "RestoreTransform", "entity": "" }""", "RestoreTransform.entity must be a non-empty string")]
    [InlineData("""{ "type": "RestoreTransform", "entity": "Actor" }""", "RestoreTransform.entity 'Actor' is not a role")]
    [InlineData("""{ "type": "RestoreTransform", "entity": "$actor", "position": false, "rotation": false }""", "RestoreTransform.position and RestoreTransform.rotation are both false")]
    [InlineData("""{ "type": "RestoreTransform", "entity": "$actor", "position": "yes" }""", "RestoreTransform.position must be true or false")]
    [InlineData("""{ "type": "RestoreTransform", "entity": "$actor", "rotation": 1 }""", "RestoreTransform.rotation must be true or false")]
    [InlineData("""{ "type": "RestoreTransform", "entity": "$actor", "seconds": -1 }""", "RestoreTransform.seconds must be greater than or equal to zero.")]
    [InlineData("""{ "type": "RestoreTransform", "entity": "$actor", "seconds": "slow" }""", "RestoreTransform.seconds must be a number")]
    public void Validate_NamesTheFieldThatIsWrong(string json, string message)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse(json), "actor"));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_RefusesAPlainName_NamingTheAction_AndAnUndeclaredRole()
    {
        var plain = new CutsceneAsset { Name = "Plain", RootAction = new RestoreTransformCutsceneActionData { EntityName = "Actor" } };
        var undeclared = new CutsceneAsset { Roles = { "actor" }, RootAction = new RestoreTransformCutsceneActionData { EntityName = "$other" } };
        var declared = new CutsceneAsset { Roles = { "actor" }, RootAction = new RestoreTransformCutsceneActionData { EntityName = "$actor" } };

        string plainMessage = Assert.Single(plain.Validate().Messages).Message;
        Assert.StartsWith("RestoreTransform.entity 'Actor' is not a role", plainMessage);
        Assert.Equal("RestoreTransform.entity '$other' is not a declared role of the cutscene.", Assert.Single(undeclared.Validate().Messages).Message);
        Assert.True(declared.Validate().IsValid);
        Assert.Equal("$actor", CutsceneRoles.GetEntityReference(declared.RootAction!));
    }

    [Fact]
    public void APlayOfAPlainName_IsInvalid_AndStartsNothing()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition);

        world.CutsceneDirector.Play(new CutsceneAsset { Name = "Plain", RootAction = new RestoreTransformCutsceneActionData { EntityName = "Actor" } });

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.Contains("RestoreTransform", Assert.Single(snapshot.ValidationMessages).Message);
        Assert.Equal(StartPosition, actor.RootComponent!.Position);
    }

    [Fact]
    public void TheCatalog_ListsTheActionUnderMovement_AndTheSummaryNamesTheEntity()
    {
        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == "RestoreTransform" && kind.Category == CutsceneActionCatalog.MovementCategory);
        Assert.IsType<RestoreTransformCutsceneActionData>(CutsceneActionCatalog.Create("RestoreTransform"));
        Assert.Equal("RestoreTransform  $actor", CutsceneActionSummary.Describe(new RestoreTransformCutsceneActionData { EntityName = "$actor" }));
        Assert.Equal("RestoreTransform  (none)", CutsceneActionSummary.Describe(new RestoreTransformCutsceneActionData()));
    }

    [Fact]
    public void TheEditor_ListsEveryFieldOfTheAction()
    {
        var action = new RestoreTransformCutsceneActionData();

        string[] keys = CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray();

        Assert.Equal(["entity", "position", "rotation", "seconds"], keys);
        Assert.NotNull(CutsceneActionPropertyEditor.GetFormatErrors(action));
    }

    [Fact]
    public void BothByDefault_TheEntityReturnsAtOnceToItsPoseOfThePlay()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);

        PlayThenDisplace(world, actor, Restore());
        Start(world);

        Assert.Equal(StartPosition, actor.RootComponent!.Position);
        Assert.Equal(StartOrientation, actor.RootComponent.Orientation);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void PositionOnly_LeavesTheOrientationWhereItIs()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);
        RestoreTransformCutsceneActionData action = Restore();
        action.Rotation = false;

        PlayThenDisplace(world, actor, action);
        Start(world);

        Assert.Equal(StartPosition, actor.RootComponent!.Position);
        Assert.Equal(MovedOrientation, actor.RootComponent.Orientation);
    }

    [Fact]
    public void RotationOnly_LeavesThePositionWhereItIs()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);
        RestoreTransformCutsceneActionData action = Restore();
        action.Position = false;

        PlayThenDisplace(world, actor, action);
        Start(world);

        Assert.Equal(MovedPosition, actor.RootComponent!.Position);
        Assert.Equal(StartOrientation, actor.RootComponent.Orientation);
    }

    [Fact]
    public void ADuration_ReturnsLinearlyOnThePlayClock_AndHalfWayItIsHalfTheWay()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);
        RestoreTransformCutsceneActionData action = Restore();
        action.Seconds = 1f;

        PlayThenDisplace(world, actor, action);
        Start(world);
        Tick(world);
        Assert.Equal(MovedPosition, actor.RootComponent!.Position);
        Tick(world);
        AssertVector(Vector3.Lerp(MovedPosition, StartPosition, 0.25f), actor.RootComponent.Position);
        AssertQuaternion(Quaternion.Slerp(MovedOrientation, StartOrientation, 0.25f), actor.RootComponent.Orientation);
        Tick(world);

        AssertVector(Vector3.Lerp(MovedPosition, StartPosition, 0.5f), actor.RootComponent.Position);
        AssertQuaternion(Quaternion.Slerp(MovedOrientation, StartOrientation, 0.5f), actor.RootComponent.Orientation);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    [Fact]
    public void ADuration_EndsOnTheExactRecordedPose()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);
        RestoreTransformCutsceneActionData action = Restore();
        action.Seconds = 1f;

        PlayThenDisplace(world, actor, action);
        Start(world);
        for (int index = 0; index < 4; index++)
        {
            Tick(world);
            Assert.Equal(CutsceneRuntimeState.Playing, State(world));
            Assert.NotEqual(StartPosition, actor.RootComponent!.Position);
        }

        Tick(world);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(StartPosition, actor.RootComponent!.Position);
        Assert.Equal(StartOrientation, actor.RootComponent.Orientation);
        Tick(world);
        Assert.Equal(StartPosition, actor.RootComponent.Position);
    }

    [Fact]
    public void ADurationWithOnePartOnly_ChangesOnlyThatPartAtEveryStep()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);
        RestoreTransformCutsceneActionData action = Restore();
        action.Rotation = false;
        action.Seconds = 1f;

        PlayThenDisplace(world, actor, action);
        Start(world);
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
            Assert.Equal(MovedOrientation, actor.RootComponent!.Orientation);
        }

        Assert.Equal(StartPosition, actor.RootComponent!.Position);
    }

    [Fact]
    public void ThePoseIsTheOneOfThePlay_NotTheOneOfTheFirstGesture()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);
        var asset = new CutsceneAsset
        {
            Name = "Attack",
            Roles = { "actor" },
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new MoveByCutsceneActionData { EntityName = "$actor", Offset = new Vector3(0f, 0f, -5f) },
                    new RestoreTransformCutsceneActionData { EntityName = "$actor" },
                },
            },
        };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });
        // The entity is moved after the play started and before its first gesture: that is not the pose it returns to.
        Displace(actor);
        Start(world);
        Tick(world);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(StartPosition, actor.RootComponent!.Position);
        Assert.Equal(StartOrientation, actor.RootComponent.Orientation);
    }

    [Fact]
    public void AnEarlierGestureOfTheSequence_IsUndone()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);
        var asset = new CutsceneAsset
        {
            Name = "Attack",
            Roles = { "actor" },
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new MoveByCutsceneActionData { EntityName = "$actor", Offset = new Vector3(0f, 0f, -5f), Seconds = 0.5f },
                    new RestoreTransformCutsceneActionData { EntityName = "$actor", Seconds = 0.5f },
                },
            },
        };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });
        Start(world);
        Tick(world);
        Tick(world);
        Tick(world);
        Assert.NotEqual(StartPosition, actor.RootComponent!.Position);
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(StartPosition, actor.RootComponent.Position);
    }

    [Fact]
    public void TwoPlaysOnTwoDirectors_ReturnEachEntityToItsOwnPose()
    {
        var world = new World();
        Entity left = AddActor(world, "Left", StartPosition, StartOrientation);
        Entity right = AddActor(world, "Right", new Vector3(-6f, 0f, 9f));
        CutsceneDirector rightDirector = world.RuntimeSystems.CreateCutsceneDirector();
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor" }, RootAction = Restore() };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = left });
        rightDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = right });
        Displace(left);
        Displace(right);
        Start(world);

        Assert.Equal(StartPosition, left.RootComponent!.Position);
        Assert.Equal(StartOrientation, left.RootComponent.Orientation);
        Assert.Equal(new Vector3(-6f, 0f, 9f), right.RootComponent!.Position);
        Assert.Equal(Quaternion.Identity, right.RootComponent.Orientation);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(CutsceneRuntimeState.Completed, rightDirector.GetDebugSnapshot().State);
    }

    [Fact]
    public void TwoRolesOfOnePlay_EachReturnToTheirOwnPose()
    {
        World world = new();
        Entity first = AddActor(world, "First", StartPosition);
        Entity second = AddActor(world, "Second", new Vector3(8f, 8f, 8f));
        var asset = new CutsceneAsset
        {
            Name = "Pair",
            Roles = { "first", "second" },
            RootAction = new ParallelCutsceneActionData
            {
                Actions =
                {
                    new RestoreTransformCutsceneActionData { EntityName = "$first" },
                    new RestoreTransformCutsceneActionData { EntityName = "$second" },
                },
            },
        };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["first"] = first, ["second"] = second });
        Displace(first);
        Displace(second);
        Start(world);
        Tick(world);

        Assert.Equal(StartPosition, first.RootComponent!.Position);
        Assert.Equal(new Vector3(8f, 8f, 8f), second.RootComponent!.Position);
    }

    [Fact]
    public void AnEntityWithAParentComponent_ReturnsToItsLocalPose_WhateverTheParentDoes()
    {
        World world = new();
        var parent = new TestSceneComponent { LocalPosition = new Vector3(100f, 0f, 0f) };
        var root = new TestSceneComponent { Parent = parent, LocalPosition = new Vector3(1f, 2f, 3f), LocalOrientation = StartOrientation };
        var actor = new Entity { Name = "Child", RootComponent = root };
        world.Entities.Add(actor);
        Assert.Equal(new Vector3(101f, 2f, 3f), root.Position);

        world.CutsceneDirector.Play(Asset(Restore()), new Dictionary<string, Entity> { ["actor"] = actor });
        // The entity moves, then its parent moves: the local pose of the entity is the one that comes back, not the world one.
        root.LocalPosition = new Vector3(40f, 40f, 40f);
        root.LocalOrientation = MovedOrientation;
        parent.LocalPosition = new Vector3(-50f, 0f, 0f);
        Start(world);

        Assert.Equal(new Vector3(1f, 2f, 3f), root.LocalPosition);
        Assert.Equal(StartOrientation, root.LocalOrientation);
        Assert.Equal(new Vector3(-49f, 2f, 3f), root.Position);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AnEntityWithAParentComponent_IsRestoredToItsLocalPose_AfterAMoveBy()
    {
        World world = new();
        var parent = new TestSceneComponent { LocalPosition = new Vector3(100f, 0f, 0f) };
        var root = new TestSceneComponent { Parent = parent, LocalPosition = new Vector3(1f, 2f, 3f) };
        var actor = new Entity { Name = "Child", RootComponent = root };
        world.Entities.Add(actor);
        var asset = new CutsceneAsset
        {
            Name = "Attack",
            Roles = { "actor" },
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new MoveByCutsceneActionData { EntityName = "$actor", Offset = new Vector3(5f, 0f, 0f), Seconds = 0.5f },
                    new RestoreTransformCutsceneActionData { EntityName = "$actor", Seconds = 0.5f },
                },
            },
        };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });
        Start(world);
        Tick(world);
        Tick(world);
        Tick(world);
        Assert.Equal(new Vector3(106f, 2f, 3f), root.Position);
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(new Vector3(1f, 2f, 3f), root.LocalPosition);
        Assert.Equal(new Vector3(101f, 2f, 3f), root.Position);
    }

    [Fact]
    public void AnUnboundRole_MakesThePlayInvalid()
    {
        World world = new();
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor" }, RootAction = Restore() };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>());

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.Contains("'actor'", Assert.Single(snapshot.ValidationMessages).Message);
        Assert.False(world.CutsceneDirector.TryGetRolePose("actor", out _, out _));
    }

    [Fact]
    public void ThePoses_DoNotOutliveTheirPlay()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);
        CutsceneDirector director = world.CutsceneDirector;
        var waiting = new CutsceneAsset { Name = "Waiting", Roles = { "actor" }, RootAction = new WaitCutsceneActionData { Seconds = 5f } };
        var bound = new Dictionary<string, Entity> { ["actor"] = actor };

        director.Play(new CutsceneAsset { Name = "Restore", Roles = { "actor" }, RootAction = Restore() }, bound);
        Assert.True(director.TryGetRolePose("actor", out Vector3 recordedPosition, out Quaternion recordedOrientation));
        Assert.Equal(StartPosition, recordedPosition);
        Assert.Equal(StartOrientation, recordedOrientation);
        Start(world);
        Tick(world);
        Assert.Equal(CutsceneRuntimeState.Completed, director.GetDebugSnapshot().State);
        Assert.False(director.TryGetRolePose("actor", out _, out _));

        director.Play(waiting, bound);
        Assert.True(director.TryGetRolePose("actor", out _, out _));
        Start(world);
        Tick(world);
        director.Stop();
        Assert.False(director.TryGetRolePose("actor", out _, out _));

        director.Play(waiting, bound);
        Start(world);
        director.Play(new CutsceneAsset { Name = "Plain", RootAction = new WaitCutsceneActionData { Seconds = 1f } });
        Assert.False(director.TryGetRolePose("actor", out _, out _));

        director.Play(waiting, bound);
        director.Play(waiting, new Dictionary<string, Entity>());
        Assert.Equal(CutsceneRuntimeState.Invalid, director.GetDebugSnapshot().State);
        Assert.False(director.TryGetRolePose("actor", out _, out _));
    }

    [Fact]
    public void AnEndedHandlerThatPlaysAgain_KeepsThePoseOfItsOwnPlay()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);
        var asset = new CutsceneAsset { Name = "Restore", Roles = { "actor" }, RootAction = Restore() };
        var bound = new Dictionary<string, Entity> { ["actor"] = actor };
        Vector3 secondPose = new(-3f, -3f, -3f);
        int ended = 0;
        world.CutsceneDirector.Ended += (_, _) =>
        {
            ended++;
            if (ended == 1)
            {
                actor.RootComponent!.LocalPosition = secondPose;
                world.CutsceneDirector.Play(asset, bound);
                actor.RootComponent.LocalPosition = MovedPosition;
            }
        };

        world.CutsceneDirector.Play(asset, bound);
        Start(world);
        Tick(world);

        Assert.Equal(2, ended);
        Assert.Equal(secondPose, actor.RootComponent!.LocalPosition);
    }

    [Fact]
    public void ARoleWhoseEntityLeftTheWorld_FailsTheAction()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition);

        world.CutsceneDirector.Play(Asset(Restore()), new Dictionary<string, Entity> { ["actor"] = actor });
        world.Entities.Remove(actor);
        Start(world);
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'$actor'", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void ADynamicPhysicsBody_FailsTheActionNamingTheEntity_AndLeavesThePose()
    {
        World world = new();
        Entity actor = AddCollisionActor(world, "Actor", PhysicsType.Dynamic, StartPosition);
        RestoreTransformCutsceneActionData action = Restore();
        action.Seconds = 1f;

        world.CutsceneDirector.Play(Asset(action), new Dictionary<string, Entity> { ["actor"] = actor });
        actor.RootComponent!.LocalPosition = MovedPosition;
        Start(world);
        Tick(world);
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'$actor'", snapshot.ActiveActionStopReason);
        Assert.Contains("dynamic physics body", snapshot.ActiveActionStopReason);
        Assert.Equal(MovedPosition, actor.RootComponent.Position);
    }

    [Fact]
    public void ACharacterController_FailsTheActionNamingTheEntity_AndLeavesThePose()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition);
        actor.AddComponent(new CharacterControllerComponent());

        world.CutsceneDirector.Play(Asset(Restore()), new Dictionary<string, Entity> { ["actor"] = actor });
        actor.RootComponent!.LocalPosition = MovedPosition;
        Start(world);
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'$actor'", snapshot.ActiveActionStopReason);
        Assert.Contains("CharacterControllerComponent", snapshot.ActiveActionStopReason);
        Assert.Equal(MovedPosition, actor.RootComponent.Position);
    }

    [Fact]
    public void AKinematicBody_IsRestoredByTheGesture_AndReachesTheExactPose()
    {
        World world = new();
        Entity actor = AddCollisionActor(world, "Actor", PhysicsType.Kinetic, StartPosition);
        RestoreTransformCutsceneActionData action = Restore();
        action.Seconds = 1f;

        world.CutsceneDirector.Play(Asset(action), new Dictionary<string, Entity> { ["actor"] = actor });
        actor.RootComponent!.LocalPosition = MovedPosition;
        Start(world);
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(StartPosition, actor.RootComponent.Position);
    }

    [Fact]
    public void AStoppedPlay_LeavesTheEntityWhereItIs()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);
        RestoreTransformCutsceneActionData action = Restore();
        action.Seconds = 2f;

        PlayThenDisplace(world, actor, action);
        Start(world);
        Tick(world);
        Tick(world);
        Tick(world);
        Vector3 stopped = actor.RootComponent!.Position;
        Assert.NotEqual(MovedPosition, stopped);
        Assert.NotEqual(StartPosition, stopped);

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
        Entity actor = AddActor(world, "Actor", StartPosition, StartOrientation);
        RestoreTransformCutsceneActionData action = Restore();
        action.Seconds = 1000f;
        PlayThenDisplace(world, actor, action);
        Start(world);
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

    private static RestoreTransformCutsceneActionData Restore() => new() { EntityName = "$actor" };

    private static CutsceneAsset Asset(CutsceneActionData action)
        => new() { Name = "Restore", Roles = { "actor" }, RootAction = action };

    private static RestoreTransformCutsceneActionData Load(string json)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) });
        return Assert.IsType<RestoreTransformCutsceneActionData>(asset.RootAction);
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action, params string[] roles)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = action };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        asset.Roles.AddRange(roles);
        return asset.Validate().Messages;
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    private static void AssertVector(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");
    }

    private static void AssertQuaternion(Quaternion expected, Quaternion actual)
    {
        Assert.True(MathF.Abs(Quaternion.Dot(expected, actual)) > 1f - 1e-5f, $"expected {expected}, got {actual}");
    }

    /// <summary>Moves the entity away from the pose it had when the play started, the way a gesture or the game would.</summary>
    private static void Displace(Entity entity)
    {
        entity.RootComponent!.LocalPosition = MovedPosition;
        entity.RootComponent.LocalOrientation = MovedOrientation;
    }

    private static Entity AddActor(World world, string name, Vector3 position, Quaternion? orientation = null)
    {
        var root = new TestSceneComponent();
        root.LocalPosition = position;
        root.LocalOrientation = orientation ?? Quaternion.Identity;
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

    /// <summary>
    /// Plays the action with the entity bound to the role <c>actor</c>, which records its pose, then moves the entity away.
    /// The first update is left to the test.
    /// </summary>
    private static void PlayThenDisplace(World world, Entity actor, CutsceneActionData action)
    {
        world.CutsceneDirector.Play(Asset(action), new Dictionary<string, Entity> { ["actor"] = actor });
        Displace(actor);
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
