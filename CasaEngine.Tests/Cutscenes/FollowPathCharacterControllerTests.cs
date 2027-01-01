using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Physics;
using Microsoft.Xna.Framework;
using Xunit;
using Xunit.Abstractions;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// FollowPath on an entity with a <see cref="CharacterControllerComponent"/>, in a whole world: the update runs the coroutines,
/// then the character motion system, which updates the controller after the action has posed it. The world is Y-up, its ground
/// the square [0, 20] x [0, 20] in (x, z) at height 0 (<see cref="TriangleMeshTestData.RectangleYUp"/>), and the controller has
/// a gravity of 20. A step is a quarter of a second: the update number n after the first one poses the time
/// (n - 1) / 4 of the path.
/// </summary>
public sealed class FollowPathCharacterControllerTests
{
    private const float Step = 0.25f;

    private readonly ITestOutputHelper _output;

    private long _frame;

    public FollowPathCharacterControllerTests(ITestOutputHelper output)
    {
        _output = output;
    }

    public static TheoryData<CharacterFieldMoveMode> Modes => new()
    {
        CharacterFieldMoveMode.Footprint,
        CharacterFieldMoveMode.TriangleMover,
        CharacterFieldMoveMode.HeadingDeflect,
    };

    [Theory]
    [MemberData(nameof(Modes))]
    public void TheController_IsDisabledWhileThePathRuns_AndGetsItsModeBackAtTheEnd(CharacterFieldMoveMode mode)
    {
        (World world, Entity _, CharacterControllerComponent controller) = CreateWalker(mode, new Vector3(1f, 0f, 1f));
        controller.SetControlMode(CharacterControlMode.Script);
        controller.SetMoveIntent(Vector2.UnitX);
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "FollowPath", RootAction = Path((0f, new Vector3(2f, 0f, 5f)), (0.5f, new Vector3(3f, 0f, 5f))) });

        Update(world, 0f);
        Assert.Equal(CharacterControlMode.Disabled, controller.ControlMode);
        Assert.Equal(Vector3.Zero, controller.Velocity);
        Update(world, Step);
        Update(world, Step);
        Assert.Equal(CharacterControlMode.Disabled, controller.ControlMode);
        Update(world, Step);

        Assert.Equal(CutsceneRuntimeState.Completed, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(CharacterControlMode.Script, controller.ControlMode);
    }

    [Fact]
    public void AStoppedPlay_GivesTheControllerItsModeBack_AndLeavesTheEntityWhereItIs()
    {
        (World world, Entity walker, CharacterControllerComponent controller) = CreateWalker(CharacterFieldMoveMode.HeadingDeflect, new Vector3(1f, 0f, 1f));
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "FollowPath", RootAction = Path((0f, new Vector3(2f, 0f, 5f)), (2f, new Vector3(10f, 0f, 5f))) });
        Update(world, 0f);
        Update(world, Step);
        Update(world, Step);
        Vector3 stopped = walker.RootComponent!.Position;
        Assert.Equal(new Vector3(3f, 0f, 5f), stopped);

        // The coroutine of a stopped play is released at the next update of the coroutines, which runs before the character
        // motion: the controller has its mode back for its own update of that same world update.
        world.CutsceneDirector.Stop();
        Update(world, Step);

        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
        Assert.Equal(CutsceneRuntimeState.Stopped, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(stopped, walker.RootComponent.Position);
    }

    [Fact]
    public void APlayThatReplacesAnotherOnItsPath_KeepsTheControllerDisabledForTheWholeNewPath()
    {
        (World world, Entity walker, CharacterControllerComponent controller) = CreateWalker(CharacterFieldMoveMode.Footprint, new Vector3(1f, 0f, 1f));
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "First", RootAction = Path((0f, new Vector3(2f, 0f, 5f)), (2f, new Vector3(10f, 0f, 5f))) });
        Update(world, 0f);
        Update(world, Step);

        // The first path releases its hold when its coroutine is disposed, in the update where the new path starts: the
        // controller must stay Disabled for the new path, whose points are above the ground where its gravity would pull.
        FollowPathCutsceneActionData second = Path((0f, new Vector3(5f, 1.5f, 5f)), (1f, new Vector3(6f, 1.5f, 5f)));
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "Second", RootAction = second });
        for (int index = 0; index < 4; index++)
        {
            Update(world, Step);
            Assert.Equal(CutsceneRuntimeState.Playing, world.CutsceneDirector.GetDebugSnapshot().State);
            Assert.Equal(CharacterControlMode.Disabled, controller.ControlMode);
            Assert.Equal(1.5f, walker.RootComponent!.Position.Y);
        }

        Update(world, Step);

        Assert.Equal(CutsceneRuntimeState.Completed, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
    }

    [Fact]
    public void TwoPathsOfAParallelOnOneEntity_KeepTheControllerDisabledUntilTheLastOneEnds()
    {
        (World world, Entity walker, CharacterControllerComponent controller) = CreateWalker(CharacterFieldMoveMode.Footprint, new Vector3(1f, 0f, 1f));
        FollowPathCutsceneActionData shorter = Path((0f, new Vector3(2f, 1.5f, 5f)), (0.25f, new Vector3(3f, 1.5f, 5f)));
        FollowPathCutsceneActionData longer = Path((0f, new Vector3(2f, 1.5f, 5f)), (1f, new Vector3(6f, 1.5f, 5f)));
        bool longerEnded = false;
        world.CutsceneDirector.ActionEnded += (in CutsceneActionNotification notification) => longerEnded |= ReferenceEquals(notification.Action, longer);
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "Both", RootAction = new ParallelCutsceneActionData { Actions = { shorter, longer } } });
        Update(world, 0f);
        int updates = 0;
        while (world.CutsceneDirector.GetDebugSnapshot().State == CutsceneRuntimeState.Playing)
        {
            Update(world, Step);
            _output.WriteLine($"update {updates}: t={world.CutsceneDirector.PlayElapsedSeconds} mode={controller.ControlMode} y={walker.RootComponent!.Position.Y}");
            if (!longerEnded)
            {
                Assert.Equal(CharacterControlMode.Disabled, controller.ControlMode);
                Assert.Equal(1.5f, walker.RootComponent!.Position.Y);
            }

            Assert.True(++updates < 20);
        }

        // The shorter path ended at 0.25 s: the longer one held the controller through the updates up to its own end at 1 s.
        Assert.True(longerEnded);
        Assert.True(updates > 2);

        Assert.Equal(CutsceneRuntimeState.Completed, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(CharacterControlMode.Player, controller.ControlMode);
    }

    [Fact]
    public void AGameThatSetsAModeDuringThePath_KeepsIt()
    {
        (World world, Entity _, CharacterControllerComponent controller) = CreateWalker(CharacterFieldMoveMode.HeadingDeflect, new Vector3(1f, 0f, 1f));
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "FollowPath", RootAction = Path((0f, new Vector3(2f, 0f, 5f)), (0.5f, new Vector3(3f, 0f, 5f))) });
        Update(world, 0f);
        controller.SetControlMode(CharacterControlMode.AI);
        for (int index = 0; index < 3; index++)
        {
            Update(world, Step);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(CharacterControlMode.AI, controller.ControlMode);
    }

    /// <summary>ADR-0638: a smooth path is posed through the controller by the same rule as a straight one.</summary>
    [Theory]
    [MemberData(nameof(Modes))]
    public void ASmoothPath_ImposesItsHeight_AndGivesTheControllerItsModeBack(CharacterFieldMoveMode mode)
    {
        (World world, Entity walker, CharacterControllerComponent controller) = CreateWalker(mode, new Vector3(1f, 0f, 1f));
        controller.SetControlMode(CharacterControlMode.Script);
        FollowPathCutsceneActionData action = Path((0f, new Vector3(2f, 1f, 5f)), (1f, new Vector3(6f, 1.5f, 5f)), (2f, new Vector3(6f, 0.5f, 8f)));
        action.Shape = FollowPathShape.Smooth;
        action.Ease = FollowPathEase.InOut;
        var path = new CutscenePath();
        path.SetPoints(action.Points, action.Shape, action.Ease, Vector3.Up);

        world.CutsceneDirector.Play(new CutsceneAsset { Name = "FollowPath", RootAction = action });
        for (int update = 0; update < 8; update++)
        {
            Update(world, update == 0 ? 0f : Step);
            Vector3 expected = path.PositionAt(Math.Max(update - 1, 0) * Step);
            Assert.True(Vector3.Distance(expected, walker.RootComponent!.Position) < 1e-4f, $"update {update}: expected {expected}, got {walker.RootComponent.Position}");
            Assert.Equal(CharacterControlMode.Disabled, controller.ControlMode);
        }

        Update(world, Step);
        Update(world, Step);
        Assert.Equal(CutsceneRuntimeState.Completed, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(CharacterControlMode.Script, controller.ControlMode);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void ASmoothPathThatClimbsStraightUp_PosesTheControllerOnIt(CharacterFieldMoveMode mode)
    {
        (World world, Entity walker, CharacterControllerComponent controller) = CreateWalker(mode, new Vector3(2f, 0f, 5f));
        FollowPathCutsceneActionData action = Path((0f, new Vector3(2f, 0f, 5f)), (0.5f, new Vector3(2f, 3f, 5f)), (1f, new Vector3(2f, 6f, 5f)));
        action.Shape = FollowPathShape.Smooth;
        action.Orient = FollowPathOrientation.Path;
        Quaternion orientation = walker.RootComponent!.Orientation;

        world.CutsceneDirector.Play(new CutsceneAsset { Name = "FollowPath", RootAction = action });
        for (int update = 0; update < 5; update++)
        {
            Update(world, update == 0 ? 0f : Step);
            var expected = new Vector3(2f, 6f * Math.Max(update - 1, 0) * Step, 5f);
            Assert.True(Vector3.Distance(expected, walker.RootComponent.Position) < 1e-3f, $"update {update}: expected {expected}, got {walker.RootComponent.Position}");
            Assert.Equal(orientation, walker.RootComponent.Orientation);
        }

        for (int update = 0; update < 20 && world.CutsceneDirector.GetDebugSnapshot().State == CutsceneRuntimeState.Playing; update++)
        {
            Update(world, Step);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.NotEqual(CharacterControlMode.Disabled, controller.ControlMode);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void TheFollowingUpdateOfAController_AllocatesNothing(CharacterFieldMoveMode mode)
    {
        (World world, Entity _, CharacterControllerComponent _) = CreateWalker(mode, new Vector3(1f, 0f, 1f));
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "FollowPath", RootAction = Path((0f, new Vector3(2f, 0f, 5f)), (1000f, new Vector3(12f, 0f, 15f))) });
        for (int index = 0; index < 5; index++)
        {
            Update(world, Step);
        }

        _frame++;
        FrameTime frameTime = FrameTime.FromElapsedTime(Step, _frame);
        long before = AllocationWindow.Start();
        for (int index = 0; index < 100; index++)
        {
            world.RuntimeSystems.Update(frameTime);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(CutsceneRuntimeState.Playing, world.CutsceneDirector.GetDebugSnapshot().State);
    }

    [Fact]
    public void OrientPath_OnAControllerInTheHeadingMode_IsNotRewrittenByTheController()
    {
        (World world, Entity walker, CharacterControllerComponent controller) = CreateWalker(CharacterFieldMoveMode.HeadingDeflect, new Vector3(1f, 0f, 1f));
        FollowPathCutsceneActionData action = Path((0f, new Vector3(2f, 0f, 5f)), (1f, new Vector3(6f, 0f, 5f)), (2f, new Vector3(6f, 0f, 1f)));
        action.Orient = FollowPathOrientation.Path;
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "FollowPath", RootAction = action });

        Update(world, 0f);
        Update(world, Step);
        Update(world, Step);
        AssertForward(Vector3.UnitX, walker);
        for (int index = 0; index < 4; index++)
        {
            Update(world, Step);
        }

        AssertForward(-Vector3.UnitZ, walker);
        Assert.Equal(Vector2.Zero, controller.MoveIntent);
    }

    [Fact]
    public void TheGesturesOfTransform_StillRefuseAnEntityWithAController()
    {
        (World world, Entity walker, CharacterControllerComponent _) = CreateWalker(CharacterFieldMoveMode.HeadingDeflect, new Vector3(1f, 0f, 1f));
        var target = new Entity { Name = "Target", RootComponent = new TestSceneComponent() };
        target.RootComponent.Position = new Vector3(5f, 0f, 5f);
        world.AddEntity(target);
        Update(world, 0f);

        world.CutsceneDirector.Play(new CutsceneAsset { Name = "MoveBy", RootAction = new MoveByCutsceneActionData { EntityName = "Walker", Offset = Vector3.UnitX } });
        Update(world, 0f);
        CutsceneDebugSnapshot moveBy = world.CutsceneDirector.GetDebugSnapshot();
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "FaceEntity", RootAction = new FaceEntityCutsceneActionData { EntityName = "Walker", TowardName = "Target" } });
        Update(world, 0f);
        CutsceneDebugSnapshot faceEntity = world.CutsceneDirector.GetDebugSnapshot();

        Assert.Equal(CutsceneRuntimeState.Failed, moveBy.State);
        Assert.Contains("CharacterControllerComponent", moveBy.ActiveActionStopReason);
        Assert.Equal(CutsceneRuntimeState.Failed, faceEntity.State);
        Assert.Contains("CharacterControllerComponent", faceEntity.ActiveActionStopReason);
        Assert.Equal(new Vector3(1f, 0f, 1f), walker.RootComponent!.Position);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void OnTheGround_ThePositionAfterTheWholeUpdate_IsThePositionOfThePath(CharacterFieldMoveMode mode)
    {
        (World world, Entity walker, CharacterControllerComponent _) = CreateWalker(mode, new Vector3(1f, 0f, 1f));
        FollowPathCutsceneActionData action = Path((0f, new Vector3(2f, 0f, 5f)), (1f, new Vector3(6f, 0f, 5f)), (2f, new Vector3(6f, 0f, 8f)));

        float largest = PlayAndMeasure(world, walker, action);

        _output.WriteLine($"{mode}: largest distance to the path after the update {largest}");
        Assert.Equal(0f, largest);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void AboveTheGround_ThePositionAfterTheWholeUpdate_IsThePositionOfThePath(CharacterFieldMoveMode mode)
    {
        (World world, Entity walker, CharacterControllerComponent _) = CreateWalker(mode, new Vector3(1f, 0f, 1f));
        FollowPathCutsceneActionData action = Path((0f, new Vector3(2f, 1f, 5f)), (1f, new Vector3(6f, 1.5f, 5f)), (2f, new Vector3(6f, 0.5f, 8f)));

        float largest = PlayAndMeasure(world, walker, action);

        _output.WriteLine($"{mode}: largest distance to the path after the update {largest}");
        Assert.Equal(0f, largest);
    }

    /// <summary>
    /// Plays the path to its end and returns the largest distance, after each update of the world while the action runs, to the
    /// position of the path at the time that update posed, and at the end of the action to its last point. The end is read when
    /// the action ends, in the update of the coroutines: from then on the controller has its own mode back.
    /// </summary>
    private float PlayAndMeasure(World world, Entity walker, FollowPathCutsceneActionData action)
    {
        Vector3? ended = null;
        world.CutsceneDirector.ActionEnded += (in CutsceneActionNotification notification) =>
        {
            if (ReferenceEquals(notification.Action, action))
            {
                ended = walker.RootComponent!.Position;
            }
        };
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "FollowPath", RootAction = action });
        Update(world, 0f);
        float largest = Vector3.Distance(Expected(action, 0d), walker.RootComponent!.Position);
        int updates = 0;
        while (world.CutsceneDirector.GetDebugSnapshot().State == CutsceneRuntimeState.Playing)
        {
            double time = world.CutsceneDirector.PlayElapsedSeconds;
            Update(world, Step);
            if (world.CutsceneDirector.GetDebugSnapshot().State != CutsceneRuntimeState.Playing)
            {
                break;
            }

            Vector3 expected = Expected(action, time);
            float distance = Vector3.Distance(expected, walker.RootComponent.Position);
            _output.WriteLine($"t={time:0.00} expected {expected} actual {walker.RootComponent.Position} distance {distance}");
            largest = Math.Max(largest, distance);
            updates++;
            Assert.True(updates < 100);
        }

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.True(snapshot.State == CutsceneRuntimeState.Completed, $"{snapshot.State}: {snapshot.ActiveActionStopReason}");
        Assert.NotNull(ended);
        return Math.Max(largest, Vector3.Distance(action.Points[^1].Position!.Value, ended.Value));
    }

    /// <summary>The position of the path at a time, worked out here from the points.</summary>
    private static Vector3 Expected(FollowPathCutsceneActionData action, double time)
    {
        List<FollowPathPoint> points = action.Points;
        if (time <= points[0].Time!.Value)
        {
            return points[0].Position!.Value;
        }

        for (int index = 1; index < points.Count; index++)
        {
            float to = points[index].Time!.Value;
            if (time < to)
            {
                float from = points[index - 1].Time!.Value;
                return Vector3.Lerp(points[index - 1].Position!.Value, points[index].Position!.Value, (float)((time - from) / (to - from)));
            }
        }

        return points[^1].Position!.Value;
    }

    private static void AssertForward(Vector3 expected, Entity entity)
    {
        Vector3 forward = Vector3.Transform(Vector3.Forward, entity.RootComponent!.Orientation);
        forward.Y = 0f;
        forward = Vector3.Normalize(forward);
        Assert.True(Vector3.Distance(expected, forward) < 1e-4f, $"expected {expected}, got {forward}");
    }

    private static FollowPathCutsceneActionData Path(params (float Time, Vector3 Position)[] points)
    {
        var action = new FollowPathCutsceneActionData { EntityName = "Walker" };
        for (int index = 0; index < points.Length; index++)
        {
            action.Points.Add(new FollowPathPoint { Time = points[index].Time, Position = points[index].Position });
        }

        return action;
    }

    private void Update(World world, float seconds)
    {
        _frame++;
        world.Update(FrameTime.FromElapsedTime(seconds, _frame));
    }

    /// <summary>A walker in a world of its own, as the character controller tests build it, added to the world and updated once.</summary>
    private (World World, Entity Walker, CharacterControllerComponent Controller) CreateWalker(CharacterFieldMoveMode mode, Vector3 position)
    {
        var world = new World { CollisionField = new TriangleMeshCollisionField(TriangleMeshTestData.RectangleYUp(20f)) };

        var walker = new Entity { Name = "Walker", RootComponent = new TestSceneComponent() };
        var controller = new CharacterControllerComponent();
        CharacterControllerSettings settings = controller.Settings;
        settings.Radius = 0.35f;
        settings.Height = 2f;
        settings.StepHeight = 0.3f;
        settings.GroundSnapDistance = 0.3f;
        settings.SkinWidth = 0.01f;
        settings.Gravity = 20f;
        settings.MaxFallSpeed = 20f;
        settings.MaxHorizontalSpeed = 2f;
        settings.Acceleration = float.PositiveInfinity;
        settings.FieldMoveMode = mode;
        controller.Settings = settings;
        walker.AddComponent(controller);
        walker.RootComponent!.Position = position;
        world.AddEntity(walker);
        Update(world, 0f);
        Assert.Contains(walker, world.Entities);
        return (world, walker, controller);
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
