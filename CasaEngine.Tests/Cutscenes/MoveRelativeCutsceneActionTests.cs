using System.Reflection;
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
/// The MoveRelative cutscene action and the play parameters it reads (ADR-0303) without a graphics device. The actors have a
/// bare scene component as root. A step is a quarter of a second, which a float adds exactly: the action starts during the
/// first update, and the play clock reads a quarter of a second more at each update after it. With a duration of one second,
/// the entity is half way after three steps and has arrived after five.
/// </summary>
public sealed class MoveRelativeCutsceneActionTests
{
    private const float Step = 0.25f;

    private long _frame;

    [Fact]
    public void SaveLoad_RoundTripsEveryField()
    {
        var action = new MoveRelativeCutsceneActionData
        {
            EntityName = "$actor",
            TowardName = "$target",
            StopDistance = 1.5f,
            StopDistanceAddParameter = "target_radius",
            Seconds = 0.75f,
            KeepHeight = false,
        };
        var asset = new CutsceneAsset { Roles = { "actor", "target" }, RootAction = action };
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal("MoveRelative", root["type"]!.ToString());
        Assert.Equal("$actor", root["entity"]!.ToString());
        Assert.Equal("$target", root["toward"]!.ToString());
        Assert.Equal(1.5f, root["stop_distance"]!.Value<float>());
        Assert.Equal("target_radius", root["stop_distance_add"]!.ToString());
        Assert.Equal(0.75f, root["seconds"]!.Value<float>());
        Assert.False(root["keep_height"]!.Value<bool>());
        var back = Assert.IsType<MoveRelativeCutsceneActionData>(loaded.RootAction);
        Assert.Equal("$actor", back.EntityName);
        Assert.Equal("$target", back.TowardName);
        Assert.Equal(1.5f, back.StopDistance);
        Assert.Equal("target_radius", back.StopDistanceAddParameter);
        Assert.Equal(0.75f, back.Seconds);
        Assert.False(back.KeepHeight);
        Assert.Empty(back.FormatErrors);
        Assert.True(loaded.Validate().IsValid);

        var saveAgain = new JObject();
        CutsceneAssetJsonSerializer.Save(loaded, saveAgain);
        Assert.True(JToken.DeepEquals(node["root_action"], saveAgain["root_action"]));
    }

    [Fact]
    public void Save_WritesTheParameterKeyOnlyWhenItIsGiven_AndRoundTripsWithoutIt()
    {
        var asset = new CutsceneAsset { RootAction = Action("Actor", "Target") };
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);

        var root = (JObject)node["root_action"]!;
        Assert.False(root.ContainsKey("stop_distance_add"));
        Assert.True(root["keep_height"]!.Value<bool>());
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);
        Assert.Null(Assert.IsType<MoveRelativeCutsceneActionData>(loaded.RootAction).StopDistanceAddParameter);
        var saveAgain = new JObject();
        CutsceneAssetJsonSerializer.Save(loaded, saveAgain);
        Assert.True(JToken.DeepEquals(node["root_action"], saveAgain["root_action"]));
    }

    [Fact]
    public void Load_OfAnActionWithOnlyItsRequiredFields_UsesTheDefaults()
    {
        MoveRelativeCutsceneActionData action = Load("""{ "type": "MoveRelative", "entity": "Actor", "toward": "Target" }""");

        Assert.Equal(0f, action.StopDistance);
        Assert.Null(action.StopDistanceAddParameter);
        Assert.Equal(0f, action.Seconds);
        Assert.True(action.KeepHeight);
        Assert.Empty(action.FormatErrors);
    }

    [Theory]
    [InlineData("""{ "type": "MoveRelative", "toward": "Target" }""", "MoveRelative.entity is required.")]
    [InlineData("""{ "type": "MoveRelative", "entity": "Actor" }""", "MoveRelative.toward is required.")]
    [InlineData("""{ "type": "MoveRelative", "entity": "", "toward": "Target" }""", "MoveRelative.entity must be a non-empty string")]
    [InlineData("""{ "type": "MoveRelative", "entity": "Actor", "toward": "" }""", "MoveRelative.toward must be a non-empty string")]
    [InlineData("""{ "type": "MoveRelative", "entity": "Actor", "toward": "Target", "stop_distance": -1 }""", "MoveRelative.stop_distance must be greater than or equal to zero.")]
    [InlineData("""{ "type": "MoveRelative", "entity": "Actor", "toward": "Target", "stop_distance": "far" }""", "MoveRelative.stop_distance must be a number")]
    [InlineData("""{ "type": "MoveRelative", "entity": "Actor", "toward": "Target", "seconds": -1 }""", "MoveRelative.seconds must be greater than or equal to zero.")]
    [InlineData("""{ "type": "MoveRelative", "entity": "Actor", "toward": "Target", "seconds": "slow" }""", "MoveRelative.seconds must be a number")]
    [InlineData("""{ "type": "MoveRelative", "entity": "Actor", "toward": "Target", "keep_height": "yes" }""", "MoveRelative.keep_height must be true or false")]
    [InlineData("""{ "type": "MoveRelative", "entity": "Actor", "toward": "Target", "stop_distance_add": 3 }""", "MoveRelative.stop_distance_add must be a string")]
    [InlineData("""{ "type": "MoveRelative", "entity": "Actor", "toward": "Target", "stop_distance_add": "two words" }""", "MoveRelative.stop_distance_add 'two words' is not a parameter name")]
    [InlineData("""{ "type": "MoveRelative", "entity": "Actor", "toward": "Target", "stop_distance_add": "$radius" }""", "MoveRelative.stop_distance_add '$radius' is not a parameter name")]
    public void Validate_NamesTheFieldThatIsWrong(string json, string message)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse(json)));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_AcceptsAnEmptyParameterName_AsNoParameter()
    {
        MoveRelativeCutsceneActionData action = Load("""{ "type": "MoveRelative", "entity": "Actor", "toward": "Target", "stop_distance_add": "" }""");

        Assert.Equal(string.Empty, action.StopDistanceAddParameter);
        Assert.True(new CutsceneAsset { RootAction = action }.Validate().IsValid);
        Assert.Null(CutscenePlayParameters.GetParameterReference(action));
        Assert.True(CutscenePlayParameters.IsValidName("target_radius-2"));
        Assert.False(CutscenePlayParameters.IsValidName(""));
    }

    [Fact]
    public void Validate_AcceptsARoleInBothFields_AndRefusesOneTheAssetDoesNotDeclare()
    {
        var declared = new CutsceneAsset
        {
            Roles = { "actor", "target" },
            RootAction = new MoveRelativeCutsceneActionData { EntityName = "$actor", TowardName = "$target" },
        };
        var undeclaredEntity = new CutsceneAsset
        {
            Roles = { "actor", "target" },
            RootAction = new MoveRelativeCutsceneActionData { EntityName = "$other", TowardName = "$target" },
        };
        var undeclaredToward = new CutsceneAsset
        {
            Roles = { "actor" },
            RootAction = new MoveRelativeCutsceneActionData { EntityName = "$actor", TowardName = "$other" },
        };

        Assert.True(declared.Validate().IsValid);
        Assert.Equal("MoveRelative.entity '$other' is not a declared role of the cutscene.", Assert.Single(undeclaredEntity.Validate().Messages).Message);
        Assert.Equal("MoveRelative.toward '$other' is not a declared role of the cutscene.", Assert.Single(undeclaredToward.Validate().Messages).Message);
        Assert.Equal("$actor", CutsceneRoles.GetEntityReference(declared.RootAction!));
        Assert.Equal("$target", CutsceneRoles.GetTowardReference(declared.RootAction!));
    }

    [Fact]
    public void TheCatalog_ListsTheActionUnderMovement_AndTheSummaryNamesBothEntities()
    {
        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == "MoveRelative" && kind.Category == CutsceneActionCatalog.MovementCategory);
        Assert.IsType<MoveRelativeCutsceneActionData>(CutsceneActionCatalog.Create("MoveRelative"));
        Assert.Equal("MoveRelative  Actor → Target", CutsceneActionSummary.Describe(new MoveRelativeCutsceneActionData { EntityName = "Actor", TowardName = "Target" }));
        Assert.Equal("MoveRelative  (none) → (none)", CutsceneActionSummary.Describe(new MoveRelativeCutsceneActionData()));
    }

    [Fact]
    public void TheEditor_ListsEveryFieldOfTheAction()
    {
        var action = new MoveRelativeCutsceneActionData();

        string[] keys = CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray();

        Assert.Equal(["entity", "toward", "stop_distance", "stop_distance_add", "seconds", "keep_height"], keys);
        Assert.NotNull(CutsceneActionPropertyEditor.GetFormatErrors(action));
    }

    [Fact]
    public void WithoutATime_TheEntityStopsAtTheStopDistance_OnTheLineToTheTarget()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(10f, 0f, 0f));
        AddActor(world, "Target", Vector3.Zero);
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
        action.StopDistance = 2f;

        Play(world, action);
        Tick(world);

        AssertVector(new Vector3(2f, 0f, 0f), actor.RootComponent!.Position);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void TheEntity_StopsOnTheLineThatJoinsTheTwoPositions_WhateverTheDirection()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(13f, 2f, 20f));
        Entity target = AddActor(world, "Target", new Vector3(1f, 2f, 4f));
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
        action.StopDistance = 5f;

        Play(world, action);
        Tick(world);

        Vector3 position = actor.RootComponent!.Position;
        Assert.Equal(5f, Vector3.Distance(position, target.RootComponent!.Position), 4);
        Vector3 toStart = Vector3.Normalize(new Vector3(13f, 2f, 20f) - target.RootComponent.Position);
        AssertVector(target.RootComponent.Position + toStart * 5f, position);
    }

    [Fact]
    public void ADuration_MovesLinearlyOnThePlayClock_AndHalfWayItIsHalfTheWay()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(10f, 0f, 0f));
        AddActor(world, "Target", Vector3.Zero);
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
        action.StopDistance = 2f;
        action.Seconds = 1f;

        Play(world, action);
        Tick(world);
        AssertVector(new Vector3(10f, 0f, 0f), actor.RootComponent!.Position);
        Tick(world);
        AssertVector(new Vector3(8f, 0f, 0f), actor.RootComponent.Position);
        Tick(world);

        AssertVector(new Vector3(6f, 0f, 0f), actor.RootComponent.Position);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    [Fact]
    public void ADuration_EndsOnTheExactPositionOfTheInstantMove()
    {
        World instantWorld = new();
        Entity instant = AddActor(instantWorld, "Actor", new Vector3(13f, 1f, 7f));
        AddActor(instantWorld, "Target", new Vector3(-3f, 1f, 2f));
        MoveRelativeCutsceneActionData instantAction = Action("Actor", "Target");
        instantAction.StopDistance = 1.3f;
        Play(instantWorld, instantAction);
        Tick(instantWorld);

        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(13f, 1f, 7f));
        AddActor(world, "Target", new Vector3(-3f, 1f, 2f));
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
        action.StopDistance = 1.3f;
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
    public void TheParameter_IsAddedToTheStopDistance()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(10f, 0f, 0f));
        AddActor(world, "Target", Vector3.Zero);
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
        action.StopDistance = 1f;
        action.StopDistanceAddParameter = "radius";

        world.CutsceneDirector.Play(Asset(action), new Dictionary<string, Entity>(), new Dictionary<string, float> { ["radius"] = 1.5f });
        Start(world);
        Tick(world);

        AssertVector(new Vector3(2.5f, 0f, 0f), actor.RootComponent!.Position);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AnEntityAlreadyAsCloseAsTheStopDistance_DoesNotMove_AndTheActionStillLastsItsDuration()
    {
        foreach (float x in new[] { 1f, 2f })
        {
            World world = new();
            Entity actor = AddActor(world, "Actor", new Vector3(x, 0f, 0f));
            AddActor(world, "Target", Vector3.Zero);
            MoveRelativeCutsceneActionData action = Action("Actor", "Target");
            action.StopDistance = 2f;
            action.Seconds = 1f;

            Play(world, action);
            for (int index = 0; index < 4; index++)
            {
                Tick(world);
                Assert.Equal(new Vector3(x, 0f, 0f), actor.RootComponent!.Position);
                Assert.Equal(CutsceneRuntimeState.Playing, State(world));
            }

            Tick(world);

            Assert.Equal(CutsceneRuntimeState.Completed, State(world));
            Assert.Equal(new Vector3(x, 0f, 0f), actor.RootComponent!.Position);
        }
    }

    [Fact]
    public void AnEntityAtTheSamePointAsItsTarget_DoesNotMove_AndNothingIsNotANumber()
    {
        foreach (bool keepHeight in new[] { true, false })
        {
            World world = new();
            Entity actor = AddActor(world, "Actor", new Vector3(2f, 0f, 3f));
            // Same point in the plane, four meters higher: for keep_height it is the same point, otherwise it is nearer than the distance.
            AddActor(world, "Target", new Vector3(2f, keepHeight ? 4f : 0f, 3f));
            MoveRelativeCutsceneActionData action = Action("Actor", "Target");
            action.KeepHeight = keepHeight;
            action.StopDistance = keepHeight ? 1f : 0f;
            action.Seconds = 0.5f;

            Play(world, action);
            Tick(world);
            Tick(world);
            Tick(world);

            Assert.Equal(CutsceneRuntimeState.Completed, State(world));
            Assert.Equal(new Vector3(2f, 0f, 3f), actor.RootComponent!.Position);
            Assert.False(float.IsNaN(actor.RootComponent.Position.X));
        }

        World self = new();
        Entity alone = AddActor(self, "Alone", new Vector3(1f, 2f, 3f));
        Play(self, Action("Alone", "Alone"));
        Tick(self);

        Assert.Equal(new Vector3(1f, 2f, 3f), alone.RootComponent!.Position);
        Assert.Equal(CutsceneRuntimeState.Completed, State(self));
    }

    [Fact]
    public void KeepHeight_KeepsTheHeightOfTheEntity_AndMeasuresInTheHorizontalPlane()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(10f, 5f, 0f));
        AddActor(world, "Target", new Vector3(0f, 1f, 0f));
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
        action.StopDistance = 2f;

        Play(world, action);
        Tick(world);

        AssertVector(new Vector3(2f, 5f, 0f), actor.RootComponent!.Position);
    }

    [Fact]
    public void WithoutKeepHeight_TheEntityMovesInThreeDimensions()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(0f, 8f, 6f));
        Entity target = AddActor(world, "Target", Vector3.Zero);
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
        action.StopDistance = 5f;
        action.KeepHeight = false;

        Play(world, action);
        Tick(world);

        AssertVector(new Vector3(0f, 4f, 3f), actor.RootComponent!.Position);
        Assert.Equal(5f, Vector3.Distance(actor.RootComponent.Position, target.RootComponent!.Position), 4);
    }

    [Fact]
    public void InAWorldWhoseVerticalAxisIsZ_TheHeightIsKeptAlongZ()
    {
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
        action.StopDistance = 2f;

        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new Identity3dZUpSimulationSpacePolicy());
        World zUp = NewWorldWithPhysics(physicsWorld);
        Entity zActor = AddActor(zUp, "Actor", new Vector3(10f, 0f, 5f));
        AddActor(zUp, "Target", Vector3.Zero);
        Play(zUp, action);
        Tick(zUp);

        // The plane is X-Y: the height 5 along Z stays, and the entity is two meters from the target along X.
        AssertVector(new Vector3(2f, 0f, 5f), zActor.RootComponent!.Position);

        World yUp = new();
        Entity yActor = AddActor(yUp, "Actor", new Vector3(10f, 0f, 5f));
        AddActor(yUp, "Target", Vector3.Zero);
        Play(yUp, action);
        Tick(yUp);

        // The plane is X-Z: the height 0 along Y stays, and the Z part is part of the distance.
        Assert.Equal(0f, yActor.RootComponent!.Position.Y, 4);
        Assert.Equal(2f, new Vector2(yActor.RootComponent.Position.X, yActor.RootComponent.Position.Z).Length(), 4);
        Assert.NotEqual(zActor.RootComponent.Position, yActor.RootComponent.Position);
    }

    [Fact]
    public void ARoleInBothFields_MovesTheBoundEntityTowardTheBoundTarget()
    {
        var world = new World();
        Entity twinActor = AddActor(world, "Twin", Vector3.Zero);
        Entity boundActor = AddActor(world, "Twin", new Vector3(0f, 0f, 20f));
        Entity twinTarget = AddActor(world, "Mark", new Vector3(-10f, 0f, 20f));
        Entity boundTarget = AddActor(world, "Mark", new Vector3(10f, 0f, 20f));
        MoveRelativeCutsceneActionData action = Action("$actor", "$target");
        action.StopDistance = 3f;
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor", "target" }, RootAction = action };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = boundActor, ["target"] = boundTarget });
        Start(world);
        Tick(world);

        Assert.NotSame(twinActor, boundActor);
        Assert.NotSame(twinTarget, boundTarget);
        AssertVector(new Vector3(7f, 0f, 20f), boundActor.RootComponent!.Position);
        Assert.Equal(Vector3.Zero, twinActor.RootComponent!.Position);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void ARoleWhoseEntityLeftTheWorld_FailsTheAction_ForEachField()
    {
        foreach (bool removeTarget in new[] { false, true })
        {
            var world = new World();
            Entity actor = AddActor(world, "Actor", Vector3.Zero);
            Entity target = AddActor(world, "Target", new Vector3(10f, 0f, 0f));
            var asset = new CutsceneAsset { Name = "Role", Roles = { "actor", "target" }, RootAction = Action("$actor", "$target") };
            world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor, ["target"] = target });
            world.Entities.Remove(removeTarget ? target : actor);

            Start(world);
            Tick(world);

            CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
            Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
            Assert.Contains(removeTarget ? "'$target'" : "'$actor'", snapshot.ActiveActionStopReason);
        }
    }

    [Fact]
    public void AMissingEntity_FailsTheActionNamingIt()
    {
        World world = new();
        AddActor(world, "Target", Vector3.Zero);

        Play(world, Action("Ghost", "Target"));
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Ghost'", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void AMissingTarget_FailsTheActionNamingItAndTheEntity_AndTheEntityDoesNotMove()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", new Vector3(4f, 0f, 0f));

        Play(world, Action("Actor", "Ghost"));
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Ghost'", snapshot.ActiveActionStopReason);
        Assert.Contains("'Actor'", snapshot.ActiveActionStopReason);
        Assert.Equal(new Vector3(4f, 0f, 0f), actor.RootComponent!.Position);
    }

    [Fact]
    public void ADynamicPhysicsBody_FailsTheActionNamingTheEntity_AndLeavesThePose()
    {
        World world = new();
        Entity actor = AddCollisionActor(world, "Actor", PhysicsType.Dynamic, new Vector3(10f, 0f, 0f));
        AddActor(world, "Target", Vector3.Zero);
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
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
        AddActor(world, "Target", Vector3.Zero);

        Play(world, Action("Actor", "Target"));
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
        AddActor(instantWorld, "Target", Vector3.Zero);
        MoveRelativeCutsceneActionData instantAction = Action("Actor", "Target");
        instantAction.StopDistance = 2f;
        Play(instantWorld, instantAction);
        Tick(instantWorld);

        World world = new();
        Entity actor = AddCollisionActor(world, "Actor", PhysicsType.Kinetic, new Vector3(10f, 0f, 3f));
        AddActor(world, "Target", Vector3.Zero);
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
        action.StopDistance = 2f;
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
        Entity actor = AddActor(world, "Actor", new Vector3(10f, 0f, 0f));
        AddActor(world, "Target", Vector3.Zero);
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
        action.Seconds = 2f;

        Play(world, action);
        Tick(world);
        Tick(world);
        Tick(world);
        Vector3 stopped = actor.RootComponent!.Position;
        Assert.NotEqual(new Vector3(10f, 0f, 0f), stopped);
        Assert.NotEqual(Vector3.Zero, stopped);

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
        AddActor(world, "Target", Vector3.Zero);
        MoveRelativeCutsceneActionData action = Action("Actor", "Target");
        action.StopDistance = 1f;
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

    private static MoveRelativeCutsceneActionData Action(string entity, string toward)
        => new() { EntityName = entity, TowardName = toward };

    private static CutsceneAsset Asset(CutsceneActionData action)
        => new() { Name = "Move", RootAction = action };

    private static MoveRelativeCutsceneActionData Load(string json)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) });
        return Assert.IsType<MoveRelativeCutsceneActionData>(asset.RootAction);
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

    /// <summary>A world that has the given physics world, the way the tests of the character controller give one.</summary>
    private static World NewWorldWithPhysics(IPhysicsWorld physicsWorld)
    {
        var world = new World();
        typeof(World)
            .GetProperty(nameof(World.PhysicsWorld), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(world, physicsWorld);
        return world;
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
