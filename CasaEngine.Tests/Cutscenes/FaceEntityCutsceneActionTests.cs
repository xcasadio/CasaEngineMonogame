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
/// The FaceEntity cutscene action (ADR-0303) without a graphics device. The actors have a bare scene component as root.
/// An actor with the identity orientation looks along -Z. A step is a quarter of a second, which a float adds exactly:
/// the action starts during the first update, and the play clock reads a quarter of a second more at each update after it.
/// </summary>
public sealed class FaceEntityCutsceneActionTests
{
    private const float Step = 0.25f;

    private long _frame;

    [Fact]
    public void SaveLoad_RoundTripsEveryField()
    {
        var action = new FaceEntityCutsceneActionData
        {
            EntityName = "$actor",
            TowardName = "$target",
            Seconds = 0.75f,
            YawOffsetDegrees = -30f,
        };
        var asset = new CutsceneAsset { Roles = { "actor", "target" }, RootAction = action };
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = (JObject)node["root_action"]!;
        Assert.Equal("FaceEntity", root["type"]!.ToString());
        Assert.Equal("$actor", root["entity"]!.ToString());
        Assert.Equal("$target", root["toward"]!.ToString());
        Assert.Equal(0.75f, root["seconds"]!.Value<float>());
        Assert.Equal(-30f, root["yaw_offset_degrees"]!.Value<float>());
        var back = Assert.IsType<FaceEntityCutsceneActionData>(loaded.RootAction);
        Assert.Equal("$actor", back.EntityName);
        Assert.Equal("$target", back.TowardName);
        Assert.Equal(0.75f, back.Seconds);
        Assert.Equal(-30f, back.YawOffsetDegrees);
        Assert.Empty(back.FormatErrors);
        Assert.True(loaded.Validate().IsValid);

        var saveAgain = new JObject();
        CutsceneAssetJsonSerializer.Save(loaded, saveAgain);
        Assert.True(JToken.DeepEquals(node["root_action"], saveAgain["root_action"]));
    }

    [Fact]
    public void Load_OfAnActionWithOnlyItsRequiredFields_UsesTheDefaults()
    {
        FaceEntityCutsceneActionData action = Load("""{ "type": "FaceEntity", "entity": "Actor", "toward": "Target" }""");

        Assert.Equal(0f, action.Seconds);
        Assert.Equal(0f, action.YawOffsetDegrees);
        Assert.Empty(action.FormatErrors);
    }

    [Theory]
    [InlineData("""{ "type": "FaceEntity", "toward": "Target" }""", "FaceEntity.entity is required.")]
    [InlineData("""{ "type": "FaceEntity", "entity": "Actor" }""", "FaceEntity.toward is required.")]
    [InlineData("""{ "type": "FaceEntity", "entity": "", "toward": "Target" }""", "FaceEntity.entity must be a non-empty string")]
    [InlineData("""{ "type": "FaceEntity", "entity": "Actor", "toward": "" }""", "FaceEntity.toward must be a non-empty string")]
    [InlineData("""{ "type": "FaceEntity", "entity": "Actor", "toward": "Target", "seconds": -1 }""", "FaceEntity.seconds must be greater than or equal to zero.")]
    [InlineData("""{ "type": "FaceEntity", "entity": "Actor", "toward": "Target", "seconds": "slow" }""", "FaceEntity.seconds must be a number")]
    [InlineData("""{ "type": "FaceEntity", "entity": "Actor", "toward": "Target", "yaw_offset_degrees": "left" }""", "FaceEntity.yaw_offset_degrees must be a number")]
    public void Validate_NamesTheFieldThatIsWrong(string json, string message)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse(json)));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_AcceptsARoleInBothFields_AndRefusesOneTheAssetDoesNotDeclare()
    {
        var declared = new CutsceneAsset
        {
            Roles = { "actor", "target" },
            RootAction = new FaceEntityCutsceneActionData { EntityName = "$actor", TowardName = "$target" },
        };
        var undeclaredEntity = new CutsceneAsset
        {
            Roles = { "actor", "target" },
            RootAction = new FaceEntityCutsceneActionData { EntityName = "$other", TowardName = "$target" },
        };
        var undeclaredToward = new CutsceneAsset
        {
            Roles = { "actor" },
            RootAction = new FaceEntityCutsceneActionData { EntityName = "$actor", TowardName = "$other" },
        };

        Assert.True(declared.Validate().IsValid);
        Assert.Equal("FaceEntity.entity '$other' is not a declared role of the cutscene.", Assert.Single(undeclaredEntity.Validate().Messages).Message);
        Assert.Equal("FaceEntity.toward '$other' is not a declared role of the cutscene.", Assert.Single(undeclaredToward.Validate().Messages).Message);
    }

    [Fact]
    public void TheRoleReferences_AreTheEntityAndTheTowardFields()
    {
        var action = new FaceEntityCutsceneActionData { EntityName = "$actor", TowardName = "$target" };

        Assert.Equal("$actor", CutsceneRoles.GetEntityReference(action));
        Assert.Equal("$target", CutsceneRoles.GetTowardReference(action));
        Assert.Null(CutsceneRoles.GetTowardReference(new PlayClipCutsceneActionData { EntityName = "$actor" }));
    }

    [Fact]
    public void TheCatalog_ListsTheActionUnderMovement_AndTheSummaryNamesBothEntities()
    {
        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == "FaceEntity" && kind.Category == CutsceneActionCatalog.MovementCategory);
        Assert.IsType<FaceEntityCutsceneActionData>(CutsceneActionCatalog.Create("FaceEntity"));
        Assert.Equal("FaceEntity  Actor → Target", CutsceneActionSummary.Describe(new FaceEntityCutsceneActionData { EntityName = "Actor", TowardName = "Target" }));
        Assert.Equal("FaceEntity  (none) → (none)", CutsceneActionSummary.Describe(new FaceEntityCutsceneActionData()));
    }

    [Fact]
    public void TheEditor_ListsEveryFieldOfTheAction()
    {
        var action = new FaceEntityCutsceneActionData();

        string[] keys = CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray();

        Assert.Equal(["entity", "toward", "seconds", "yaw_offset_degrees"], keys);
        Assert.NotNull(CutsceneActionPropertyEditor.GetFormatErrors(action));
    }

    [Fact]
    public void WithoutATime_TheEntityTurnsAtOnce_ItsForwardPointingAtTheTarget()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", Vector3.Zero);
        AddActor(world, "Target", new Vector3(10f, 0f, 0f));

        Play(world, Action("Actor", "Target"));
        Tick(world);

        AssertVector(new Vector3(1f, 0f, 0f), ForwardOf(actor));
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void TheTarget_IsProjectedOnTheHorizontalPlane_AndWhatIsNotYawIsKept()
    {
        World world = new();
        // Pitched up by thirty degrees, so that its forward axis is not horizontal.
        Quaternion pitched = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.ToRadians(30f));
        Entity actor = AddActor(world, "Actor", Vector3.Zero, pitched);
        AddActor(world, "Target", new Vector3(10f, 5f, 0f));
        Vector3 forwardBefore = ForwardOf(actor);

        Play(world, Action("Actor", "Target"));
        Tick(world);

        Vector3 forward = ForwardOf(actor);
        Assert.Equal(forwardBefore.Y, forward.Y, 4);
        Assert.Equal(1f, new Vector2(forward.X, forward.Z).Length() / new Vector2(forwardBefore.X, forwardBefore.Z).Length(), 4);
        AssertVector(Vector3.UnitX, Vector3.Normalize(new Vector3(forward.X, 0f, forward.Z)));
        Assert.Equal(Vector3.Transform(Vector3.Up, pitched).Y, Vector3.Transform(Vector3.Up, actor.RootComponent!.Orientation).Y, 4);
    }

    [Fact]
    public void ADuration_InterpolatesOnThePlayClock_AndHalfWayItIsHalfTheTurn()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", Vector3.Zero);
        AddActor(world, "Target", new Vector3(10f, 0f, 0f));
        FaceEntityCutsceneActionData action = Action("Actor", "Target");
        action.Seconds = 1f;

        Play(world, action);
        Tick(world);
        AssertVector(new Vector3(0f, 0f, -1f), ForwardOf(actor));
        Tick(world);
        Tick(world);

        // Half of the quarter turn from -Z to +X.
        AssertVector(new Vector3(MathF.Sqrt(0.5f), 0f, -MathF.Sqrt(0.5f)), ForwardOf(actor));
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    [Fact]
    public void ADuration_EndsOnTheExactOrientationOfTheInstantTurn()
    {
        World instantWorld = new();
        Entity instant = AddActor(instantWorld, "Actor", Vector3.Zero);
        AddActor(instantWorld, "Target", new Vector3(3f, 0f, 7f));
        Play(instantWorld, Action("Actor", "Target"));
        Tick(instantWorld);

        World world = new();
        Entity actor = AddActor(world, "Actor", Vector3.Zero);
        AddActor(world, "Target", new Vector3(3f, 0f, 7f));
        FaceEntityCutsceneActionData action = Action("Actor", "Target");
        action.Seconds = 1f;
        Play(world, action);
        for (int index = 0; index < 4; index++)
        {
            Tick(world);
            Assert.Equal(CutsceneRuntimeState.Playing, State(world));
            Assert.NotEqual(instant.RootComponent!.Orientation, actor.RootComponent!.Orientation);
        }

        Tick(world);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(instant.RootComponent!.Orientation, actor.RootComponent!.Orientation);
        Tick(world);
        Assert.Equal(instant.RootComponent!.Orientation, actor.RootComponent!.Orientation);
    }

    [Fact]
    public void TheTurn_TakesTheShortestWay()
    {
        World world = new();
        // A hundred and seventy degrees away from the target direction, which is -Z: the short way is -170, not +190.
        Quaternion start = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(170f));
        Entity actor = AddActor(world, "Actor", Vector3.Zero, start);
        AddActor(world, "Target", new Vector3(0f, 0f, -10f));
        FaceEntityCutsceneActionData action = Action("Actor", "Target");
        action.Seconds = 1f;

        Play(world, action);
        Tick(world);
        Tick(world);
        Tick(world);

        Vector3 halfWay = Vector3.Transform(Vector3.Forward, Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(85f)));
        AssertVector(halfWay, ForwardOf(actor));
    }

    [Fact]
    public void TheYawOffset_IsAddedAboutTheVerticalAxis()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", Vector3.Zero);
        AddActor(world, "Target", new Vector3(10f, 0f, 0f));
        FaceEntityCutsceneActionData action = Action("Actor", "Target");
        action.YawOffsetDegrees = 180f;

        Play(world, action);
        Tick(world);

        AssertVector(new Vector3(-1f, 0f, 0f), ForwardOf(actor));

        // A quarter turn counter-clockwise seen from above (right-hand rule about +Y): from +X it ends on -Z.
        World quarterWorld = new();
        Entity quarterActor = AddActor(quarterWorld, "Actor", Vector3.Zero);
        AddActor(quarterWorld, "Target", new Vector3(10f, 0f, 0f));
        FaceEntityCutsceneActionData quarter = Action("Actor", "Target");
        quarter.YawOffsetDegrees = 90f;
        Play(quarterWorld, quarter);
        Tick(quarterWorld);

        AssertVector(new Vector3(0f, 0f, -1f), ForwardOf(quarterActor));
    }

    [Fact]
    public void AnEntityAtTheSamePointAsItsTarget_DoesNotTurn_AndNothingIsNotANumber()
    {
        foreach (float height in new[] { 0f, 4f })
        {
            World world = new();
            Quaternion start = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.3f);
            Entity actor = AddActor(world, "Actor", new Vector3(2f, 0f, 3f), start);
            AddActor(world, "Target", new Vector3(2f, height, 3f));
            FaceEntityCutsceneActionData action = Action("Actor", "Target");
            action.YawOffsetDegrees = 90f;
            action.Seconds = 0.5f;

            Play(world, action);
            Tick(world);
            Tick(world);
            Tick(world);

            Assert.Equal(CutsceneRuntimeState.Completed, State(world));
            Assert.Equal(start, actor.RootComponent!.Orientation);
            Assert.False(float.IsNaN(actor.RootComponent.Orientation.X));
        }

        World self = new();
        Entity alone = AddActor(self, "Alone", new Vector3(1f, 2f, 3f));
        Play(self, Action("Alone", "Alone"));
        Tick(self);

        Assert.Equal(Quaternion.Identity, alone.RootComponent!.Orientation);
        Assert.Equal(CutsceneRuntimeState.Completed, State(self));
    }

    [Fact]
    public void InAWorldWhoseVerticalAxisIsZ_TheEntityTurnsAboutZ()
    {
        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new Identity3dZUpSimulationSpacePolicy());
        World world = NewWorldWithPhysics(physicsWorld);
        // Rolled a quarter turn about X: its forward axis (-Z) now looks along +Y, which is horizontal when Z is up.
        Quaternion rolled = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2);
        Entity actor = AddActor(world, "Actor", Vector3.Zero, rolled);
        AddActor(world, "Target", new Vector3(10f, 0f, 5f));
        AssertVector(Vector3.UnitY, ForwardOf(actor));

        Play(world, Action("Actor", "Target"));
        Tick(world);

        AssertVector(Vector3.UnitX, ForwardOf(actor));
        // The part that is not yaw is kept: the roll is still there, so the entity still looks along the plane.
        Assert.Equal(0f, ForwardOf(actor).Z, 4);
    }

    [Fact]
    public void InAWorldWhoseVerticalAxisIsZ_AForwardAxisParallelToItFailsTheActionNamingTheEntity()
    {
        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new Identity3dZUpSimulationSpacePolicy());
        World world = NewWorldWithPhysics(physicsWorld);
        // Identity: the forward axis is -Z, which is down when Z is up: no turn about the vertical axis can aim it.
        Entity actor = AddActor(world, "Actor", Vector3.Zero);
        AddActor(world, "Target", new Vector3(10f, 0f, 0f));

        Play(world, Action("Actor", "Target"));
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Actor'", snapshot.ActiveActionStopReason);
        Assert.Contains("vertical axis", snapshot.ActiveActionStopReason);
        Assert.Equal(Quaternion.Identity, actor.RootComponent!.Orientation);
    }

    [Fact]
    public void ARoleInBothFields_TurnsTheBoundEntityTowardTheBoundTarget()
    {
        var world = new World();
        Entity twinActor = AddActor(world, "Twin", Vector3.Zero);
        Entity boundActor = AddActor(world, "Twin", new Vector3(0f, 0f, 20f));
        Entity twinTarget = AddActor(world, "Mark", new Vector3(-10f, 0f, 20f));
        Entity boundTarget = AddActor(world, "Mark", new Vector3(10f, 0f, 20f));
        var asset = new CutsceneAsset { Name = "Role", Roles = { "actor", "target" }, RootAction = Action("$actor", "$target") };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = boundActor, ["target"] = boundTarget });
        Start(world);
        Tick(world);

        Assert.NotSame(twinActor, boundActor);
        Assert.NotSame(twinTarget, boundTarget);
        AssertVector(Vector3.UnitX, ForwardOf(boundActor));
        Assert.Equal(Quaternion.Identity, twinActor.RootComponent!.Orientation);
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
    public void AMissingTarget_FailsTheActionNamingItAndTheEntity_AndTheEntityDoesNotTurn()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", Vector3.Zero);

        Play(world, Action("Actor", "Ghost"));
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Ghost'", snapshot.ActiveActionStopReason);
        Assert.Contains("'Actor'", snapshot.ActiveActionStopReason);
        Assert.Equal(Quaternion.Identity, actor.RootComponent!.Orientation);
    }

    [Fact]
    public void ADynamicPhysicsBody_OnTheRootOfTheEntity_FailsTheActionAndLeavesThePose()
    {
        World world = new();
        Entity actor = AddCollisionActor(world, "Actor", PhysicsType.Dynamic);
        AddActor(world, "Target", new Vector3(10f, 0f, 0f));
        Quaternion before = actor.RootComponent!.Orientation;

        Play(world, Action("Actor", "Target"));
        Tick(world);

        AssertRefusedForADynamicBody(world, actor, before);
    }

    [Fact]
    public void ADynamicPhysicsBody_UnderTheRootOrAmongTheComponents_FailsTheActionToo()
    {
        foreach (bool underRoot in new[] { true, false })
        {
            World world = new();
            Entity actor = AddActor(world, "Actor", Vector3.Zero);
            var body = new CollisionComponent();
            body.PhysicsDefinition.PhysicsType = PhysicsType.Dynamic;
            if (underRoot)
            {
                actor.RootComponent!.AddChildComponent(body);
            }
            else
            {
                actor.AddComponent(body);
            }

            AddActor(world, "Target", new Vector3(10f, 0f, 0f));
            Quaternion before = actor.RootComponent!.Orientation;

            Play(world, Action("Actor", "Target"));
            Tick(world);

            AssertRefusedForADynamicBody(world, actor, before);
        }
    }

    [Fact]
    public void ACharacterController_FailsTheActionNamingTheEntityAndLeavesThePose()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", Vector3.Zero);
        actor.AddComponent(new CharacterControllerComponent());
        AddActor(world, "Target", new Vector3(10f, 0f, 0f));

        Play(world, Action("Actor", "Target"));
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Actor'", snapshot.ActiveActionStopReason);
        Assert.Contains("CharacterControllerComponent", snapshot.ActiveActionStopReason);
        Assert.Equal(Quaternion.Identity, actor.RootComponent!.Orientation);
    }

    [Fact]
    public void AKinematicBody_IsMovedByTheGesture_AndReachesTheExactFinalPose()
    {
        World instantWorld = new();
        Entity expected = AddActor(instantWorld, "Actor", Vector3.Zero);
        AddActor(instantWorld, "Target", new Vector3(10f, 0f, 0f));
        Play(instantWorld, Action("Actor", "Target"));
        Tick(instantWorld);

        World world = new();
        Entity actor = AddCollisionActor(world, "Actor", PhysicsType.Kinetic);
        AddActor(world, "Target", new Vector3(10f, 0f, 0f));
        FaceEntityCutsceneActionData action = Action("Actor", "Target");
        action.Seconds = 1f;

        Play(world, action);
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(expected.RootComponent!.Orientation, actor.RootComponent!.Orientation);
    }

    [Fact]
    public void AStoppedPlay_LeavesTheEntityWhereItIs()
    {
        World world = new();
        Entity actor = AddActor(world, "Actor", Vector3.Zero);
        AddActor(world, "Target", new Vector3(10f, 0f, 0f));
        FaceEntityCutsceneActionData action = Action("Actor", "Target");
        action.Seconds = 2f;

        Play(world, action);
        Tick(world);
        Tick(world);
        Tick(world);
        Quaternion stopped = actor.RootComponent!.Orientation;
        Assert.NotEqual(Quaternion.Identity, stopped);

        world.CutsceneDirector.Stop();
        for (int index = 0; index < 10; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
        Assert.Equal(stopped, actor.RootComponent.Orientation);
    }

    [Fact]
    public void TheInterpolatingUpdate_AllocatesNothing()
    {
        World world = new();
        AddActor(world, "Actor", Vector3.Zero);
        AddActor(world, "Target", new Vector3(10f, 0f, 3f));
        FaceEntityCutsceneActionData action = Action("Actor", "Target");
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

    private static FaceEntityCutsceneActionData Action(string entity, string toward)
        => new() { EntityName = entity, TowardName = toward };

    private static FaceEntityCutsceneActionData Load(string json)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) });
        return Assert.IsType<FaceEntityCutsceneActionData>(asset.RootAction);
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

    private static Vector3 ForwardOf(Entity entity) => Vector3.Transform(Vector3.Forward, entity.RootComponent!.Orientation);

    private static void AssertRefusedForADynamicBody(World world, Entity actor, Quaternion before)
    {
        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Actor'", snapshot.ActiveActionStopReason);
        Assert.Contains("dynamic physics body", snapshot.ActiveActionStopReason);
        Assert.Equal(before, actor.RootComponent!.Orientation);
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

    private static Entity AddCollisionActor(World world, string name, PhysicsType physicsType)
    {
        var root = new CollisionComponent();
        root.PhysicsDefinition.PhysicsType = physicsType;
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
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "Face", RootAction = action });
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
