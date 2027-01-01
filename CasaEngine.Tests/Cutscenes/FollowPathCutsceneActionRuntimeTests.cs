using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The FollowPath cutscene action played without a graphics device, on an entity whose root is a bare scene component. The
/// action is the root of the play, so it starts during the first update, which lets no time pass. The play clock is advanced
/// after the coroutines: the position written by an update is the one of the time the clock read when that update began.
/// With a step of a quarter of a second, the update number n after the first one poses the time (n - 1) / 4.
/// </summary>
public sealed class FollowPathCutsceneActionRuntimeTests
{
    private const float Step = 0.25f;

    private long _frame;

    [Fact]
    public void HalfWayThroughASegment_TheEntityIsHalfWay()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", new Vector3(9f, 9f, 9f));

        Play(world, Path("Walker", (0f, Vector3.Zero), (1f, new Vector3(2f, 0f, 0f))));
        AssertVector(Vector3.Zero, walker.RootComponent!.Position);
        Tick(world);
        Tick(world);
        AssertVector(new Vector3(0.5f, 0f, 0f), walker.RootComponent.Position);
        Tick(world);

        AssertVector(new Vector3(1f, 0f, 0f), walker.RootComponent.Position);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    [Fact]
    public void BeforeTheFirstTime_TheEntityIsOnTheFirstPoint_AndAfterTheLastOneOnTheLastPoint()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        Vector3 first = new(5f, 1f, 0f);
        Vector3 last = new(6f, 1f, -2f);

        Play(world, Path("Walker", (0.5f, first), (1.5f, last)));
        Assert.Equal(first, walker.RootComponent!.Position);
        Tick(world);
        Tick(world);
        Tick(world);
        Assert.Equal(first, walker.RootComponent.Position);
        Tick(world);
        Tick(world);
        AssertVector(Vector3.Lerp(first, last, 0.5f), walker.RootComponent.Position);
        Tick(world);
        Tick(world);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));

        Assert.Equal(last, walker.RootComponent.Position);
    }

    [Fact]
    public void ASecondsLongerThanThePath_HoldsTheLastPoint_AndEndsAtThatDuration()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        Vector3 last = new(2f, 0f, 0f);
        FollowPathCutsceneActionData action = Path("Walker", (0f, Vector3.Zero), (1f, last));
        action.Seconds = 2f;

        Play(world, action);
        for (int index = 0; index < 8; index++)
        {
            Tick(world);
            Assert.Equal(CutsceneRuntimeState.Playing, State(world));
        }

        Assert.Equal(last, walker.RootComponent!.Position);
        Tick(world);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(last, walker.RootComponent.Position);
    }

    [Fact]
    public void TheSamePlayAt30And144UpdatesASecond_PosesTheSamePositionAtTheSameTime_AndEndsOnTheExactLastPoint()
    {
        Vector3 last = new(1.3f, 0.7f, -2.9f);
        FollowPathCutsceneActionData Make() => Path("Walker", (0f, Vector3.Zero), (0.4f, new Vector3(1f, 0f, 0f)), (1f, new Vector3(1f, 0f, -1f)), (1.5f, last));

        var at30 = SampleEverySixthOfASecond(Make(), 1f / 30f, out Vector3 end30);
        var at144 = SampleEverySixthOfASecond(Make(), 1f / 144f, out Vector3 end144);

        Assert.Equal(at30.Keys.Order(), at144.Keys.Order());
        Assert.True(at30.Count >= 8);
        foreach (int sixth in at30.Keys)
        {
            AssertVector(at30[sixth].Position, at144[sixth].Position);
        }

        AssertVector(new Vector3(5f / 6f, 0f, 0f), at30[2].Position);
        Assert.Equal(last, end30);
        Assert.Equal(last, end144);
    }

    [Fact]
    public void TheTimeScale_IsTheTimeOfThePath()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);

        Play(world, Path("Walker", (0f, Vector3.Zero), (1f, new Vector3(4f, 0f, 0f))));
        for (int index = 0; index < 5; index++)
        {
            // A quarter of a second of the game at half speed: an eighth of a second of the play clock.
            _frame++;
            world.RuntimeSystems.Update(new FrameTime(Step * 0.5f, Step, 0f, 0f, 0.5f, _frame));
        }

        AssertVector(new Vector3(2f, 0f, 0f), walker.RootComponent!.Position);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    [Fact]
    public void ThreePointsCrossedByOneUpdate_RaiseTheirEventsInThatUpdate_InOrder_OnceEach_AfterThePose()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        FollowPathCutsceneActionData action = Path(
            "Walker",
            (0f, Vector3.Zero),
            (0.1f, new Vector3(1f, 0f, 0f)),
            (0.2f, new Vector3(2f, 0f, 0f)),
            (0.3f, new Vector3(3f, 0f, 0f)),
            (1.3f, new Vector3(13f, 0f, 0f)));
        action.Points[1].Event = new EventCutsceneActionData { Name = "step", Payload = "left" };
        action.Points[2].Event = new EventCutsceneActionData { Name = "step", Payload = "right" };
        action.Points[3].Event = new EventCutsceneActionData { Name = "halt" };
        var raised = new List<(long Frame, string Name, string Payload, Vector3 Position, EventCutsceneActionData Action)>();
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification notification) =>
            raised.Add((_frame, notification.Name, notification.Payload, walker.RootComponent!.Position, notification.Action));

        Play(world, action);
        Advance(world, 0.05f);
        Advance(world, 0.3f);
        Assert.Empty(raised);
        Advance(world, 0.1f);

        Assert.Equal(3, raised.Count);
        Assert.All(raised, entry => Assert.Equal(_frame, entry.Frame));
        Assert.Equal(["step:left", "step:right", "halt:"], raised.Select(entry => $"{entry.Name}:{entry.Payload}").ToArray());
        Assert.Same(action.Points[1].Event, raised[0].Action);
        Assert.All(raised, entry => AssertVector(new Vector3(3.5f, 0f, 0f), entry.Position));
        for (int index = 0; index < 8; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(3, raised.Count);
    }

    [Fact]
    public void AnEventAtTimeZero_IsRaisedInTheFirstUpdateOfTheAction_AndTheLastOneAtTheEnd()
    {
        World world = new();
        AddWalker(world, "Walker", Vector3.Zero);
        FollowPathCutsceneActionData action = Path("Walker", (0f, Vector3.Zero), (0.5f, Vector3.One));
        action.Points[0].Event = new EventCutsceneActionData { Name = "start" };
        action.Points[1].Event = new EventCutsceneActionData { Name = "end" };
        var raised = new List<string>();
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification notification) => raised.Add(notification.Name);

        Play(world, action);
        Assert.Equal(["start"], raised);
        Tick(world);
        Tick(world);
        Assert.Equal(["start"], raised);
        Tick(world);

        Assert.Equal(["start", "end"], raised);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AHandlerThatStopsThePlay_RaisesNoMoreEvent_AndTheEntityIsNoLongerMoved()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        FollowPathCutsceneActionData action = Path("Walker", (0f, Vector3.Zero), (0.5f, new Vector3(1f, 0f, 0f)), (0.75f, new Vector3(2f, 0f, 0f)), (2f, new Vector3(4f, 0f, 0f)));
        action.Points[1].Event = new EventCutsceneActionData { Name = "stop" };
        action.Points[2].Event = new EventCutsceneActionData { Name = "never" };
        var raised = new List<string>();
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification notification) =>
        {
            raised.Add(notification.Name);
            world.CutsceneDirector.Stop();
        };

        Play(world, action);
        Tick(world);
        Tick(world);
        Tick(world);
        Assert.Equal(["stop"], raised);
        Vector3 stopped = walker.RootComponent!.Position;
        AssertVector(new Vector3(1f, 0f, 0f), stopped);
        for (int index = 0; index < 10; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
        Assert.Equal(["stop"], raised);
        Assert.Equal(stopped, walker.RootComponent.Position);
    }

    [Fact]
    public void AStoppedPlay_LeavesTheEntityWhereItIs_AndRaisesNoRemainingEvent()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        FollowPathCutsceneActionData action = Path("Walker", (0f, Vector3.Zero), (2f, new Vector3(8f, 0f, 0f)));
        action.Points[1].Event = new EventCutsceneActionData { Name = "arrived" };
        var raised = new List<string>();
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification notification) => raised.Add(notification.Name);

        Play(world, action);
        Tick(world);
        Tick(world);
        Tick(world);
        Vector3 stopped = walker.RootComponent!.Position;
        AssertVector(new Vector3(2f, 0f, 0f), stopped);

        world.CutsceneDirector.Stop();
        for (int index = 0; index < 10; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
        Assert.Equal(stopped, walker.RootComponent.Position);
        Assert.Empty(raised);
    }

    [Fact]
    public void OnAGameDrivenClockAt60StepsASecond_TheEntityIsOnTheLastPoint60StepsAfterTheStart()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        Vector3 last = new(0.7f, 0.1f, -1.3f);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(60);
        var asset = new CutsceneAsset { Name = "FollowPath", RootAction = Path("Walker", (0f, Vector3.Zero), (0.5f, new Vector3(0.2f, 0f, 0f)), (1f, last)) };

        director.Play(asset);
        Assert.Empty(director.GetDebugSnapshot().ValidationMessages);
        director.Step();
        Assert.Equal(Vector3.Zero, walker.RootComponent!.Position);
        for (int index = 1; index < 60; index++)
        {
            director.Step();
            Assert.Equal(CutsceneRuntimeState.Playing, director.GetDebugSnapshot().State);
            Assert.NotEqual(last, walker.RootComponent.Position);
        }

        AssertVector(Vector3.Lerp(new Vector3(0.2f, 0f, 0f), last, 59f / 60f * 2f - 1f), walker.RootComponent.Position);
        director.Step();

        Assert.Equal(CutsceneRuntimeState.Completed, director.GetDebugSnapshot().State);
        Assert.Equal(last, walker.RootComponent.Position);
        Assert.Null(director.GetDebugSnapshot().ActiveActionStopReason);
    }

    /// <summary>ADR-0638: the path the editor draws is the one the action plays, at every step and beyond its ends.</summary>
    [Fact]
    public void CutscenePath_GivesThePositionTheActionPlaysAtEachTime()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", new Vector3(9f, 9f, 9f));
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(60);
        FollowPathCutsceneActionData action = Path("Walker",
            (0.25f, Vector3.Zero), (0.5f, new Vector3(2f, 1f, 0f)), (0.7f, new Vector3(2f, 1f, 3f)), (1.5f, new Vector3(-1f, 0f, 3f)));
        action.Seconds = 2f;
        var path = new CutscenePath();
        path.SetPoints(action.Points);

        director.Play(Asset(action));
        for (int step = 0; step <= 120; step++)
        {
            director.Step();
            AssertVector(path.PositionAt(step / 60d), walker.RootComponent!.Position);
        }
    }

    /// <summary>ADR-0638: a smooth, eased path with a turn time is played from the same computation as the one drawn.</summary>
    [Fact]
    public void ASmoothEasedPath_IsPlayedAsCutscenePathGivesIt_AtEveryStep()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(60);
        FollowPathCutsceneActionData action = Smooth(Path("Walker",
            (0f, Vector3.Zero), (0.5f, new Vector3(2f, 0f, 0f)), (1f, new Vector3(2f, 1f, -2f)), (1.5f, new Vector3(-1f, 1f, -2f))));
        var path = new CutscenePath();
        path.SetPoints(action.Points, action.Shape, action.Ease, Vector3.Up, action.TurnSeconds);

        director.Play(Asset(action));
        for (int step = 0; step < 90; step++)
        {
            director.Step();
            AssertVector(path.PositionAt(step / 60d), walker.RootComponent!.Position);
            Assert.True(path.TryGetHeading(step / 60d, out Vector3 heading));
            AssertVector(heading, Forward(walker));
        }

        director.Step();
        director.Step();
        Assert.Equal(CutsceneRuntimeState.Completed, director.GetDebugSnapshot().State);
        Assert.Equal(new Vector3(-1f, 1f, -2f), walker.RootComponent!.Position);
    }

    [Fact]
    public void ASmoothEasedPath_DoesNotDependOnTheRateOfTheUpdates()
    {
        FollowPathCutsceneActionData Action() => Smooth(Path("Walker",
            (0f, Vector3.Zero), (0.5f, new Vector3(2f, 0f, 0f)), (1f, new Vector3(2f, 0f, -3f))));

        var slow = SampleEverySixthOfASecond(Action(), 1f / 30f, out Vector3 slowEnd);
        var fast = SampleEverySixthOfASecond(Action(), 1f / 144f, out Vector3 fastEnd);

        Assert.Equal(slowEnd, fastEnd);
        Assert.NotEmpty(slow.Keys.Intersect(fast.Keys));
        foreach (int sixth in slow.Keys.Intersect(fast.Keys))
        {
            AssertVector(slow[sixth].Position, fast[sixth].Position);
            AssertVector(slow[sixth].Forward, fast[sixth].Forward);
        }
    }

    [Fact]
    public void TheFollowingUpdatesOfASmoothEasedPath_AllocateNothing()
    {
        World world = new();
        AddWalker(world, "Walker", Vector3.Zero);
        FollowPathCutsceneActionData action = Smooth(Path("Walker",
            (0f, Vector3.Zero), (1f, new Vector3(1f, 0f, 0f)), (2f, new Vector3(1f, 0f, 1f)), (100f, new Vector3(5f, 0f, 5f))));
        action.Points[2].Event = new EventCutsceneActionData { Name = "step" };
        Play(world, action);
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        var frameTimes = new FrameTime[100];
        for (int index = 0; index < frameTimes.Length; index++)
        {
            frameTimes[index] = NextFrameTime();
        }

        long before = AllocationWindow.Start();
        for (int index = 0; index < frameTimes.Length; index++)
        {
            world.RuntimeSystems.Update(frameTimes[index]);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    private static FollowPathCutsceneActionData Smooth(FollowPathCutsceneActionData action)
    {
        action.Shape = FollowPathShape.Smooth;
        action.Ease = FollowPathEase.InOut;
        action.TurnSeconds = 0.25f;
        action.Orient = FollowPathOrientation.Path;
        return action;
    }

    [Fact]
    public void OnAGameDrivenClockAt60StepsASecond_TheEventOfAPointAt0Point1_IsRaisedOnStep6()
    {
        World world = new();
        AddWalker(world, "Walker", Vector3.Zero);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(60);
        FollowPathCutsceneActionData action = Path("Walker", (0f, Vector3.Zero), (0.1f, Vector3.UnitX), (0.2f, Vector3.UnitZ));
        action.Points[1].Event = new EventCutsceneActionData { Name = "step" };
        var raisedOn = new List<long>();
        director.EventRaised += (in CutsceneEventNotification notification) => raisedOn.Add(notification.ElapsedFrames);

        director.Play(Asset(action));
        for (int step = 0; step <= 6; step++)
        {
            Assert.Empty(raisedOn);
            director.Step();
        }

        // 6 / 60 is a hair under 0.1f: the thousandth of a step of StepsFor (ADR-0304 P2) puts the event on step 6, not 7.
        Assert.Single(raisedOn);
    }

    [Fact]
    public void AMissingEntity_FailsTheActionNamingIt()
    {
        World world = new();

        Play(world, Path("Ghost", (0f, Vector3.Zero)));

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("FollowPath: entity 'Ghost' was not found", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void ADynamicPhysicsBody_FailsTheActionNamingTheEntityAndTheBody_AndLeavesThePose()
    {
        World world = new();
        var root = new CollisionComponent();
        root.PhysicsDefinition.PhysicsType = PhysicsType.Dynamic;
        root.LocalPosition = new Vector3(10f, 0f, 0f);
        var walker = new Entity { Name = "Walker", RootComponent = root };
        world.Entities.Add(walker);

        Play(world, Path("Walker", (0f, Vector3.Zero), (1f, Vector3.One)));
        Tick(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Walker'", snapshot.ActiveActionStopReason);
        Assert.Contains("dynamic physics body", snapshot.ActiveActionStopReason);
        Assert.Equal(new Vector3(10f, 0f, 0f), walker.RootComponent!.Position);
    }

    [Fact]
    public void ACharacterController_IsAccepted_AndTheEntityIsPosedOnThePath()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", new Vector3(10f, 0f, 0f));
        walker.AddComponent(new CharacterControllerComponent());

        Play(world, Path("Walker", (0f, new Vector3(1f, 2f, 3f))));

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(new Vector3(1f, 2f, 3f), walker.RootComponent!.Position);
    }

    [Fact]
    public void ARole_MovesTheBoundEntity()
    {
        World world = new();
        Entity twin = AddWalker(world, "Twin", Vector3.Zero);
        Entity bound = AddWalker(world, "Twin", new Vector3(0f, 0f, 20f));
        var asset = new CutsceneAsset { Name = "Role", Roles = { "walker" }, RootAction = Path("$walker", (0f, new Vector3(3f, 0f, 0f))) };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["walker"] = bound });
        Start(world);

        Assert.Equal(new Vector3(3f, 0f, 0f), bound.RootComponent!.Position);
        Assert.Equal(Vector3.Zero, twin.RootComponent!.Position);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void OrientPath_OnASegmentTowardPlusX_FacesPlusX()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        FollowPathCutsceneActionData action = Path("Walker", (0f, Vector3.Zero), (1f, new Vector3(1f, 0.5f, 0f)));
        action.Orient = FollowPathOrientation.Path;

        Play(world, action);
        AssertVector(Vector3.UnitX, Forward(walker));
        Tick(world);
        Tick(world);

        AssertVector(Vector3.UnitX, Forward(walker));
    }

    [Fact]
    public void OrientPath_WithAQuarterTurnOfOffset_TurnsCounterClockwiseSeenFromAbove()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        FollowPathCutsceneActionData action = Path("Walker", (0f, Vector3.Zero), (1f, new Vector3(1f, 0f, 0f)));
        action.Orient = FollowPathOrientation.Path;
        action.YawOffsetDegrees = 90f;

        Play(world, action);
        Tick(world);
        Tick(world);

        // A quarter turn about +Y, counter-clockwise seen from above, brings +X onto -Z.
        AssertVector(-Vector3.UnitZ, Forward(walker));
        Tick(world);
        Tick(world);
        Tick(world);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        AssertVector(-Vector3.UnitZ, Forward(walker));
    }

    [Fact]
    public void OrientPath_TurnsAtOnceAtEachPoint_AndASegmentWithNoHorizontalLengthKeepsTheOrientation()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        FollowPathCutsceneActionData action = Path(
            "Walker",
            (0f, Vector3.Zero),
            (0.5f, new Vector3(0f, 0f, 2f)),
            (1f, new Vector3(0f, 3f, 2f)),
            (1.5f, new Vector3(-2f, 3f, 2f)));
        action.Orient = FollowPathOrientation.Path;

        Play(world, action);
        AssertVector(Vector3.UnitZ, Forward(walker));
        Tick(world);
        Tick(world);
        Tick(world);
        AssertVector(Vector3.UnitZ, Forward(walker));
        Tick(world);
        AssertVector(new Vector3(0f, 1.5f, 2f), walker.RootComponent!.Position);
        AssertVector(Vector3.UnitZ, Forward(walker));
        Tick(world);
        AssertVector(-Vector3.UnitX, Forward(walker));
    }

    [Fact]
    public void OrientNone_LeavesTheOrientationAsItIs()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        Quaternion start = Quaternion.CreateFromAxisAngle(Vector3.Up, 0.3f);
        walker.RootComponent!.LocalOrientation = start;
        FollowPathCutsceneActionData action = Path("Walker", (0f, Vector3.Zero), (1f, new Vector3(1f, 0f, 0f)));
        action.Orient = FollowPathOrientation.None;

        Play(world, action);
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Equal(start, walker.RootComponent.Orientation);
    }

    [Fact]
    public void OrientPath_OfAnEntityWhoseForwardIsVertical_FailsTheActionNamingIt()
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        walker.RootComponent!.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2);
        FollowPathCutsceneActionData action = Path("Walker", (0f, Vector3.Zero), (1f, new Vector3(1f, 0f, 0f)));
        action.Orient = FollowPathOrientation.Path;

        Play(world, action);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("forward axis of entity 'Walker' is parallel to the vertical axis", snapshot.ActiveActionStopReason);
        Assert.Equal(Vector3.Zero, walker.RootComponent.Position);
    }

    [Fact]
    public void TheFollowingUpdate_AllocatesNothing()
    {
        World world = new();
        AddWalker(world, "Walker", Vector3.Zero);
        FollowPathCutsceneActionData action = Path("Walker", (0f, Vector3.Zero), (1f, new Vector3(1f, 0f, 0f)), (2f, new Vector3(1f, 0f, 1f)), (1000f, new Vector3(5f, 0f, 5f)));
        // The event at 2 s is raised inside the measured updates, after the five of warm-up (1.25 s).
        action.Points[2].Event = new EventCutsceneActionData { Name = "step" };
        action.Orient = FollowPathOrientation.Path;
        action.YawOffsetDegrees = 15f;
        int raised = 0;
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification notification) => raised++;
        Play(world, action);
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        Assert.Equal(0, raised);

        // Each measured update is a new frame, so that the clock of the play moves on and the event is raised in the window.
        var frameTimes = new FrameTime[100];
        for (int index = 0; index < frameTimes.Length; index++)
        {
            frameTimes[index] = NextFrameTime();
        }

        long before = AllocationWindow.Start();
        for (int index = 0; index < frameTimes.Length; index++)
        {
            world.RuntimeSystems.Update(frameTimes[index]);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
        Assert.Equal(1, raised);
    }

    /// <summary>
    /// Plays <paramref name="action"/> at <paramref name="delta"/> seconds an update, and keeps the pose each update gives
    /// when the time it read is a whole number of sixths of a second, keyed by that number.
    /// </summary>
    private Dictionary<int, (Vector3 Position, Vector3 Forward)> SampleEverySixthOfASecond(FollowPathCutsceneActionData action, float delta, out Vector3 end)
    {
        World world = new();
        Entity walker = AddWalker(world, "Walker", Vector3.Zero);
        var samples = new Dictionary<int, (Vector3 Position, Vector3 Forward)>();
        world.CutsceneDirector.Play(Asset(action));
        Start(world);
        while (State(world) == CutsceneRuntimeState.Playing)
        {
            double time = world.CutsceneDirector.PlayElapsedSeconds;
            Advance(world, delta);
            double sixths = time * 6d;
            int nearest = (int)Math.Round(sixths);
            if (Math.Abs(sixths - nearest) < 1e-4 && State(world) == CutsceneRuntimeState.Playing)
            {
                samples[nearest] = (walker.RootComponent!.Position, Forward(walker));
            }
        }

        end = walker.RootComponent!.Position;
        return samples;
    }

    private static FollowPathCutsceneActionData Path(string entity, params (float Time, Vector3 Position)[] points)
    {
        var action = new FollowPathCutsceneActionData { EntityName = entity };
        for (int index = 0; index < points.Length; index++)
        {
            action.Points.Add(new FollowPathPoint { Time = points[index].Time, Position = points[index].Position });
        }

        return action;
    }

    /// <summary>The forward axis of the entity, projected on the horizontal plane and normalised.</summary>
    private static Vector3 Forward(Entity entity)
    {
        Vector3 forward = Vector3.Transform(Vector3.Forward, entity.RootComponent!.Orientation);
        forward.Y = 0f;
        return Vector3.Normalize(forward);
    }

    private static CutsceneAsset Asset(CutsceneActionData action) => new() { Name = "FollowPath", RootAction = action };

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    private static void AssertVector(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");
    }

    private static Entity AddWalker(World world, string name, Vector3 position)
    {
        var root = new TestSceneComponent();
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

    /// <summary>The first update of a play, which lets no time pass: the action starts and poses the time zero.</summary>
    private void Start(World world) => Advance(world, 0f);

    private void Advance(World world, float seconds)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(seconds, _frame));
    }

    private FrameTime NextFrameTime()
    {
        _frame++;
        return FrameTime.FromElapsedTime(Step, _frame);
    }

    private void Tick(World world) => world.RuntimeSystems.Update(NextFrameTime());

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
