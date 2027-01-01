using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Physics;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.CharacterMotion;

/// <summary>
/// A character in a shifted group (<c>World.ShiftEntities</c>, ADR-0323, decision D11). The triangle field is a Z-up rectangle
/// from (0, 0) to (10, 10) and a copy of it from (20, 0) to (30, 10), the scenery a game duplicates for a world that wraps
/// around: triangles 0 and 1 are the ones of the original (split along the diagonal from (0, 0) to (10, 10), triangle 0 below
/// it), triangles 2 and 3 their copies. The shift is (20, 0, 0), one period. A character has a speed of 2 and a step of 0.5 s,
/// so it walks 1 unit per step.
/// </summary>
public sealed class EntityShiftCharacterTests
{
    private const float Tolerance = 1e-4f;
    private const float Step = 0.5f;
    private static readonly Vector3 Period = new(20f, 0f, 0f);

    private static int _frame;

    private static TriangleMeshCollisionField TwoRectangles()
    {
        Vector3[] vertices =
        [
            new(0, 0, 0), new(10, 0, 0), new(10, 10, 0), new(0, 10, 0),
            new(20, 0, 0), new(30, 0, 0), new(30, 10, 0), new(20, 10, 0),
        ];
        int[][] triangles =
        [
            [0, 1, 2, -1, -1, 1], [0, 2, 3, 0, -1, -1],
            [4, 5, 6, -1, -1, 3], [4, 6, 7, 2, -1, -1],
        ];
        return new TriangleMeshCollisionField(TriangleMeshTestData.BuildZUp(vertices, triangles));
    }

    private static Rig CreateRig(Vector3 position, int triangleId, bool raisesRegionEvents = false, World? world = null)
    {
        world ??= new World { CollisionField = TwoRectangles() };
        var entity = new Entity { Name = "Pawn", RootComponent = new TestSceneComponent() };
        var controller = new CharacterControllerComponent();
        var settings = controller.Settings;
        settings.MaxHorizontalSpeed = 2f;
        settings.Acceleration = float.PositiveInfinity;
        settings.Deceleration = float.PositiveInfinity;
        settings.Gravity = 0f;
        settings.FieldMoveMode = CharacterFieldMoveMode.HeadingDeflect;
        settings.RaisesRegionEvents = raisesRegionEvents;
        controller.Settings = settings;
        entity.AddComponent(controller);
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        controller.Teleport(position, triangleId);
        return new Rig(world, entity, controller);
    }

    private static void RunSteps(Rig rig, int count)
    {
        for (var i = 0; i < count; i++)
        {
            rig.World.Update(FrameTime.FromElapsedTime(Step, ++_frame));
        }
    }

    private static void AssertPosition(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, Tolerance);
        Assert.Equal(expected.Y, actual.Y, Tolerance);
        Assert.Equal(expected.Z, actual.Z, Tolerance);
    }

    [Fact]
    public void AShift_FindsTheSameTriangleInTheCopy_KeepsTheVelocity_AndRaisesNoEvent()
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        rig.Controller.SetMoveIntent(Vector2.UnitX);
        RunSteps(rig, 2);
        AssertPosition(new Vector3(4f, 1f, 0f), rig.Root);
        var velocity = rig.Controller.Velocity;
        Assert.Equal(new Vector3(2f, 0f, 0f), velocity);
        Assert.Equal(0, rig.Controller.CurrentTriangleId);

        var events = new List<string>();
        rig.Controller.GroundChanged += (_, _) => events.Add("GroundChanged");
        rig.Controller.Landed += (_, _) => events.Add("Landed");

        rig.World.ShiftEntities([rig.Pawn], Period);

        AssertPosition(new Vector3(24f, 1f, 0f), rig.Root);
        Assert.Equal(2, rig.Controller.CurrentTriangleId);
        Assert.Equal(velocity, rig.Controller.Velocity);
        Assert.True(rig.Controller.IsGrounded);
        Assert.Equal(CharacterMovementState.Grounded, rig.Controller.MovementState);

        // The walk goes on in the copy, over the diagonal, onto the triangle that is the copy of the one above it.
        RunSteps(rig, 3);
        AssertPosition(new Vector3(27f, 1f, 0f), rig.Root);
        Assert.Equal(2, rig.Controller.CurrentTriangleId);
        Assert.Empty(events);
    }

    [Fact]
    public void AShift_TranslatesTheStepDataOfTheLastStep()
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        rig.Controller.SetMoveIntent(Vector2.UnitX);
        RunSteps(rig, 1);
        var start = rig.Controller.SegmentStepStart;
        var candidate = rig.Controller.SegmentStepCandidate;

        rig.World.ShiftEntities([rig.Pawn], Period);

        Assert.Equal(start + Period, rig.Controller.SegmentStepStart);
        Assert.Equal(candidate + Period, rig.Controller.SegmentStepCandidate);
    }

    [Fact]
    public void AShift_IsSilentForTheGroundRegions_TheNextEvaluationOnlyReportsPresence()
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0, raisesRegionEvents: true);
        rig.World.GroundRegions.Add(1, Square(0f, 10f), Vector3.UnitZ);
        rig.World.GroundRegions.Add(2, Square(20f, 30f), Vector3.UnitZ);
        var log = new List<string>();
        rig.World.GroundRegions.EventRaised += e => log.Add($"{e.Region.Id}:{e.Kind}");

        RunSteps(rig, 1);
        Assert.Equal(["1:Entered", "1:Inside"], log);

        log.Clear();
        rig.World.ShiftEntities([rig.Pawn], Period);
        Assert.Empty(log);

        RunSteps(rig, 1);
        Assert.Equal(["2:Inside"], log);
    }

    [Fact]
    public void AShift_LeavesAnEntityOutsideTheGroupAlone()
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        var other = CreateRig(new Vector3(7f, 3f, 0f), 0, world: rig.World);
        other.Controller.SetMoveIntent(Vector2.UnitX);
        RunSteps(rig, 1);

        rig.World.ShiftEntities([rig.Pawn], Period);

        Assert.Equal(0, other.Controller.CurrentTriangleId);
        AssertPosition(new Vector3(8f, 3f, 0f), other.Root);
        Assert.Equal(new Vector3(2f, 0f, 0f), other.Controller.Velocity);
    }

    [Fact]
    public void AControllerOnAChildEntityOfTheGroup_FindsItsGroundInTheCopyToo()
    {
        var world = new World { CollisionField = TwoRectangles() };
        var parent = new Entity { Name = "Parent", RootComponent = new TestSceneComponent() };
        var child = new Entity { Name = "Child", RootComponent = new TestSceneComponent() };
        var controller = new CharacterControllerComponent();
        var settings = controller.Settings;
        settings.FieldMoveMode = CharacterFieldMoveMode.HeadingDeflect;
        settings.Gravity = 0f;
        controller.Settings = settings;
        child.AddComponent(controller);
        parent.AddChild(child);
        world.AddEntity(parent);
        world.Update(FrameTime.FromElapsedTime(0f));
        controller.Teleport(new Vector3(2f, 1f, 0f), 0);

        world.ShiftEntities([parent], Period);

        AssertPosition(new Vector3(22f, 1f, 0f), child.RootComponent!.Position);
        Assert.Equal(2, controller.CurrentTriangleId);
    }

    [Fact]
    public void AMoveToInProgress_ArrivesAtItsTranslatedDestination()
    {
        var rig = CreateRig(new Vector3(1f, 5f, 0f), 1);
        var handle = rig.World.CharacterMotion.MoveTo(rig.Pawn, new Vector3(9f, 5f, 0f), CharacterMoveToOptions.Default);
        RunSteps(rig, 2);
        Assert.True(handle.IsActive);
        Assert.True(rig.Root.X > 2.5f);

        rig.World.ShiftEntities([rig.Pawn], Period);
        RunSteps(rig, 10);

        Assert.True(handle.HasReachedDestination);
        Assert.InRange(rig.Root.X, 28.8f, 29.2f);
        Assert.InRange(rig.Root.Y, 4.9f, 5.1f);
    }

    [Fact]
    public void AMoveToOfAnEntityOutsideTheGroup_KeepsItsDestination()
    {
        var rig = CreateRig(new Vector3(1f, 5f, 0f), 1);
        var other = CreateRig(new Vector3(1f, 2f, 0f), 0, world: rig.World);
        var handle = rig.World.CharacterMotion.MoveTo(other.Pawn, new Vector3(9f, 2f, 0f), CharacterMoveToOptions.Default);
        RunSteps(rig, 1);

        rig.World.ShiftEntities([rig.Pawn], Period);
        RunSteps(rig, 10);

        Assert.True(handle.HasReachedDestination);
        Assert.InRange(other.Root.X, 8.8f, 9.2f);
    }

    [Fact]
    public void AJumpInProgress_LandsOnTheTranslatedTarget_WithTheTriangleOfTheCopy()
    {
        var rig = CreateRig(new Vector3(5f, 2f, 0f), 0);
        var jump = JumpMove.WithDuration(new Vector3(5f, 2f, 0f), new Vector3(2f, 6f, 0f), 1, 4 * Step, 2f);
        rig.Controller.BeginExternalMove(jump);
        RunSteps(rig, 2);
        Assert.Equal(2 * Step, jump.ElapsedTime);
        AssertPosition(new Vector3(3.5f, 4f, 2f), rig.Root);

        rig.World.ShiftEntities([rig.Pawn], Period);

        Assert.Same(jump, rig.Controller.ExternalMove);
        Assert.Equal(2 * Step, jump.ElapsedTime);
        Assert.Equal(new Vector3(25f, 2f, 0f), jump.Start);
        Assert.Equal(new Vector3(22f, 6f, 0f), jump.Target);
        Assert.Equal(3, jump.ArrivalTriangleId);
        AssertPosition(new Vector3(23.5f, 4f, 2f), rig.Root);

        // The triangle is looked up again under the character: (3.5, 4) is above the diagonal, so it is the copy of triangle 1,
        // not the copy of triangle 0 that the jump left at the start.
        Assert.Equal(3, rig.Controller.CurrentTriangleId);

        RunSteps(rig, 1);
        AssertPosition(new Vector3(22.75f, 5f, 1.5f), rig.Root);
        RunSteps(rig, 1);

        Assert.True(jump.IsCompleted);
        Assert.Equal(new Vector3(22f, 6f, 0f), rig.Root);
        Assert.Equal(3, rig.Controller.CurrentTriangleId);
        Assert.Null(rig.Controller.ExternalMove);
    }

    [Fact]
    public void ALadderInProgress_ClimbsOnInTheCopy_AndEndsOnItsTriangles()
    {
        var rig = CreateRig(new Vector3(6f, 3f, 0f), 0);
        var ladder = new LadderMove(new Vector3(6f, 3f, 0f), 0, new Vector3(3f, 6f, 4f), 1, LadderIntentAxis.ForwardBackward, 2f);
        rig.Controller.BeginExternalMove(ladder);
        rig.Controller.SetMoveIntent(Vector2.UnitY);
        RunSteps(rig, 2);
        var parameter = ladder.Parameter;
        Assert.InRange(parameter, 0.3f, 0.4f);

        rig.World.ShiftEntities([rig.Pawn], Period);

        Assert.Same(ladder, rig.Controller.ExternalMove);
        Assert.Equal(parameter, ladder.Parameter);
        Assert.Equal(new Vector3(26f, 3f, 0f), ladder.From);
        Assert.Equal(new Vector3(23f, 6f, 4f), ladder.To);
        Assert.Equal(2, ladder.FromTriangleId);
        Assert.Equal(3, ladder.ToTriangleId);

        for (var i = 0; i < 20 && !ladder.IsCompleted; i++)
        {
            RunSteps(rig, 1);
        }

        Assert.True(ladder.IsCompleted);
        Assert.Equal(LadderEnd.To, ladder.ReachedEnd);
        Assert.Equal(new Vector3(23f, 6f, 4f), rig.Root);
        Assert.Equal(3, rig.Controller.CurrentTriangleId);
    }

    [Fact]
    public void AMoveInProgress_IsCancelled_WhenTheTranslatedPositionHasNoTriangle()
    {
        var rig = CreateRig(new Vector3(5f, 2f, 0f), 0);
        var jump = JumpMove.WithDuration(new Vector3(5f, 2f, 0f), new Vector3(2f, 6f, 0f), 1, 4 * Step, 2f);
        rig.Controller.BeginExternalMove(jump);
        RunSteps(rig, 1);

        rig.World.ShiftEntities([rig.Pawn], new Vector3(50f, 0f, 0f));

        Assert.Null(rig.Controller.ExternalMove);
        Assert.False(jump.IsCompleted);
        Assert.Equal(1 * Step, jump.ElapsedTime);
        Assert.Equal(new Vector3(2f, 6f, 0f), jump.Target);
        Assert.Equal(1, jump.ArrivalTriangleId);
        Assert.Equal(-1, rig.Controller.CurrentTriangleId);
    }

    [Fact]
    public void AShift_FindsNoTriangle_TheCharacterLosesItsGroundAtItsNextUpdate()
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        RunSteps(rig, 1);

        rig.World.ShiftEntities([rig.Pawn], new Vector3(50f, 0f, 0f));

        Assert.Equal(-1, rig.Controller.CurrentTriangleId);
        RunSteps(rig, 1);
        Assert.False(rig.Controller.IsGrounded);
        Assert.Equal(CharacterMovementState.Falling, rig.Controller.MovementState);
    }

    [Fact]
    public void ALegacyMoveToDriver_AimsAtTheTranslatedDestination()
    {
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        var driver = new CharacterControllerMoveToDriverComponent();
        entity.AddComponent(new CharacterControllerComponent());
        entity.AddComponent(driver);
        var world = new World();
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        driver.MoveTo(new Vector3(5f, 0f, 1f));

        world.ShiftEntities([entity], new Vector3(3f, 0f, 0f));

        Assert.Equal(new Vector3(8f, 0f, 1f), driver.Destination);
    }

    [Fact]
    public void ANavigationDriver_AimsAtTheTranslatedWaypoints_AndAFollowedEntityIsLeftAlone()
    {
        var world = new World();
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        var driver = new CharacterControllerNavigationDriverComponent();
        entity.AddComponent(new CharacterControllerComponent());
        entity.AddComponent(driver);
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        driver.SetPath([new Vector3(1f, 0f, 0f), new Vector3(2f, 0f, 0f)]);

        world.ShiftEntities([entity], new Vector3(3f, 0f, 1f));

        Assert.Equal(new Vector3(4f, 0f, 1f), driver.Waypoints[0]);
        Assert.Equal(new Vector3(5f, 0f, 1f), driver.Waypoints[1]);
        Assert.Equal(0, driver.CurrentWaypointIndex);
    }

    [Fact]
    public void ANavigationAgent_DropsItsPath_AndAsksAgainFromTheNewPlaceToTheSameDestination()
    {
        var (world, entity, agent) = CreateNavigationRig();
        agent.MoveTo(new Vector3(2.5f, 0f, 0.5f));
        world.Update(FrameTime.FromElapsedTime(0.1f, 1));
        Assert.True(agent.HasPath);
        var oldPath = agent.CurrentPath;

        world.ShiftEntities([entity], new Vector3(1f, 0f, 0f));

        Assert.False(agent.HasPath);
        Assert.Null(agent.CurrentPath);
        Assert.True(agent.IsPathRequestPending);
        Assert.True(agent.HasDestination);
        Assert.Equal(new Vector3(2.5f, 0f, 0.5f), agent.Destination);

        world.Update(FrameTime.FromElapsedTime(0.1f, 2));

        Assert.True(agent.HasPath);
        Assert.False(agent.IsPathRequestPending);
        Assert.NotSame(oldPath, agent.CurrentPath);
        Assert.Equal(new Vector3(2.5f, 0f, 0.5f), agent.CurrentPath!.Points[^1]);
    }

    [Fact]
    public void ANavigationAgent_WithoutAutomaticRequest_WaitsForRequestPath()
    {
        var (world, entity, agent) = CreateNavigationRig();
        agent.AutoRequestPathOnUpdate = false;
        agent.MoveTo(new Vector3(2.5f, 0f, 0.5f));
        Assert.True(agent.RequestPath());

        world.ShiftEntities([entity], new Vector3(1f, 0f, 0f));
        world.Update(FrameTime.FromElapsedTime(0.1f, 1));

        Assert.False(agent.HasPath);
        Assert.True(agent.IsPathRequestPending);
        Assert.True(agent.RequestPath());
        Assert.True(agent.HasPath);
    }

    [Fact]
    public void ANavigationAgentWithoutAPath_IsLeftAlone()
    {
        var (world, entity, agent) = CreateNavigationRig();

        world.ShiftEntities([entity], new Vector3(1f, 0f, 0f));

        Assert.False(agent.HasPath);
        Assert.False(agent.IsPathRequestPending);
        Assert.False(agent.HasDestination);
    }

    [Fact]
    public void ASteeringAgent_HasItsTargetAndItsWaypointsShiftedWithItsEntity()
    {
        var world = new World();
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        var path = new FollowPathSteeringBehaviorRuntime { WaypointTolerance = 0.1f };
        path.SetWaypoints([new Vector3(0f, 0f, 0f), new Vector3(5f, 0f, 0f)]);
        var agent = new SteeringAgentComponent { TargetPosition = new Vector3(7f, 1f, 2f) };
        agent.RegisterBehavior(path);
        entity.AddComponent(agent);
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0.1f, 1));
        int waypointIndex = path.CurrentWaypointIndex;

        world.ShiftEntities([entity], new Vector3(1f, 0f, 0f));

        Assert.Equal(new Vector3(8f, 1f, 2f), agent.TargetPosition);
        Assert.Equal([new Vector3(1f, 0f, 0f), new Vector3(6f, 0f, 0f)], path.Waypoints);
        Assert.Equal(waypointIndex, path.CurrentWaypointIndex);
    }

    [Fact]
    public void ASteeringAgentWithoutATarget_KeepsNone()
    {
        var world = new World();
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        var agent = new SteeringAgentComponent();
        entity.AddComponent(agent);
        world.AddEntity(entity);

        world.Update(FrameTime.FromElapsedTime(0.1f, 1));

        world.ShiftEntities([entity], new Vector3(1f, 0f, 0f));

        Assert.Null(agent.TargetPosition);
    }

    private static (World World, Entity Entity, NavigationAgentComponent Agent) CreateNavigationRig()
    {
        var grid = new NavigationGrid2D(3, 1, 1f);
        for (var x = 0; x < 3; x++)
        {
            grid.SetCell(x, 0, new NavigationGridCell(true, 1f, NavigationLayerMask.Ground));
        }

        var world = new World();
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        entity.RootComponent.Position = new Vector3(0.5f, 0f, 0.5f);
        var agent = new NavigationAgentComponent
        {
            NavigationMap = grid,
            Query = new NavigationQuery { LayerMask = NavigationLayerMask.Ground },
            StoppingDistance = 0.05f,
        };
        entity.AddComponent(new CharacterControllerNavigationDriverComponent());
        entity.AddComponent(agent);
        entity.AddComponent(new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings { MaxHorizontalSpeed = 10f, Acceleration = 100f, Deceleration = 100f, Gravity = 0f },
        });
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        return (world, entity, agent);
    }

    private static Vector3[] Square(float min, float max)
        => [new(min, 0f, 0f), new(max, 0f, 0f), new(max, 10f, 0f), new(min, 10f, 0f)];

    private sealed class Rig
    {
        public Rig(World world, Entity pawn, CharacterControllerComponent controller)
        {
            World = world;
            Pawn = pawn;
            Controller = controller;
        }

        public World World { get; }

        public Entity Pawn { get; }

        public CharacterControllerComponent Controller { get; }

        public Vector3 Root => Pawn.RootComponent!.Position;
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
