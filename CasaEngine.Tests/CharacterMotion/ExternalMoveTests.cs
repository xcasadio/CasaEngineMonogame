using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using CasaEngine.Tests.Physics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.CharacterMotion;

/// <summary>
/// External moves of a character on a triangle field (P11): <see cref="JumpMove"/> and <see cref="LadderMove"/>. The mesh is a
/// Z-up rectangle from (0, 0) to (10, 10) split along the diagonal from (0, 0) to (10, 10): triangle 0 is the one below it
/// (y &lt;= x) and triangle 1 the one above it. A character has a speed of 2 and a step of 0.5 s, so it walks 1 unit per step.
/// </summary>
public sealed class ExternalMoveTests
{
    private const float Tolerance = 1e-4f;
    private const float Step = 0.5f;

    private static TriangleMeshCollisionField Rectangle() => new(TriangleMeshTestData.RectangleZUp(0f, 0f, 10f, 10f));

    private static Rig CreateRig(
        Vector3 position, int triangleId, World? world = null, float gravity = 0f, CharacterFieldMoveMode fieldMoveMode = CharacterFieldMoveMode.HeadingDeflect)
    {
        world ??= new World { CollisionField = Rectangle() };
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        var controller = new CharacterControllerComponent();
        var settings = controller.Settings;
        settings.MaxHorizontalSpeed = 2f;
        settings.Acceleration = float.PositiveInfinity;
        settings.Deceleration = float.PositiveInfinity;
        settings.Gravity = gravity;
        settings.FieldMoveMode = fieldMoveMode;
        controller.Settings = settings;
        entity.AddComponent(controller);
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        if (world.CollisionField is TriangleMeshCollisionField)
        {
            controller.Teleport(position, triangleId);
        }
        else
        {
            entity.RootComponent.Position = position;
        }

        return new Rig(world, entity, controller);
    }

    private static void RunSteps(Rig rig, int count, int firstFrame = 1)
    {
        for (var frame = firstFrame; frame < firstFrame + count; frame++)
        {
            rig.World.Update(FrameTime.FromElapsedTime(Step, frame));
        }
    }

    private static void AssertPosition(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, Tolerance);
        Assert.Equal(expected.Y, actual.Y, Tolerance);
        Assert.Equal(expected.Z, actual.Z, Tolerance);
    }

    // JumpMove

    [Fact]
    public void Jump_FollowsTheArc_AndReachesTheTargetAtTheEndOfItsDuration_WithTheArrivalTriangle()
    {
        var rig = CreateRig(new Vector3(5f, 2f, 0f), 0);
        var jump = JumpMove.WithDuration(new Vector3(5f, 2f, 0f), new Vector3(2f, 6f, 0f), 1, 4 * Step, 2f);
        rig.Controller.BeginExternalMove(jump);
        Assert.Same(jump, rig.Controller.ExternalMove);

        //  Linear on the plane, parabola of height 2 above the line: 4 h t (1 - t) with t = step / 4. The triangle is the one left
        //  until the last step.
        RunSteps(rig, 1);
        AssertPosition(new Vector3(4.25f, 3f, 1.5f), rig.Root);
        Assert.Equal(0, rig.Controller.CurrentTriangleId);
        Assert.Equal(1 * Step, jump.ElapsedTime, Tolerance);

        RunSteps(rig, 1, 2);
        AssertPosition(new Vector3(3.5f, 4f, 2f), rig.Root);
        Assert.Equal(0, rig.Controller.CurrentTriangleId);

        RunSteps(rig, 1, 3);
        AssertPosition(new Vector3(2.75f, 5f, 1.5f), rig.Root);
        Assert.False(jump.IsCompleted);
        Assert.Equal(0, rig.Controller.CurrentTriangleId);

        RunSteps(rig, 1, 4);
        AssertPosition(new Vector3(2f, 6f, 0f), rig.Root);
        Assert.Equal(1, rig.Controller.CurrentTriangleId);
        Assert.True(jump.IsCompleted);
        Assert.Equal(jump.Duration, jump.ElapsedTime);
        Assert.Null(rig.Controller.ExternalMove);
    }

    [Fact]
    public void Jump_ReachesTheTargetBitForBit_AndAFurtherStepDoesNotMoveIt()
    {
        var rig = CreateRig(new Vector3(1f, 1f, 0f), 0);
        var target = new Vector3(7.123456f, 3.654321f, 0.333333f);
        rig.Controller.BeginExternalMove(JumpMove.WithDuration(new Vector3(1f, 1f, 0f), target, 0, 7 * Step, 1.5f));

        RunSteps(rig, 7);
        Assert.Equal(target, rig.Root);

        //  Walking again: no intent, so the character stays, set on the plane of its triangle plus the ground offset.
        RunSteps(rig, 1, 8);
        Assert.Equal(target.X, rig.Root.X);
        Assert.Equal(target.Y, rig.Root.Y);
        Assert.Equal(0f, rig.Root.Z, Tolerance);
    }

    [Fact]
    public void Jump_NeitherGravityNorGroundSnapActMidArc()
    {
        //  A strong gravity and an arc that stays above the plane: the height is the one of the arc, not the plane's.
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0, gravity: 50f);
        rig.Controller.BeginExternalMove(JumpMove.WithDuration(new Vector3(2f, 1f, 0f), new Vector3(8f, 1f, 0f), 0, 6 * Step, 3f));

        for (var step = 1; step <= 5; step++)
        {
            RunSteps(rig, 1, step);
            var t = step / 6f;
            Assert.Equal(4f * 3f * t * (1f - t), rig.Root.Z, Tolerance);
        }

        RunSteps(rig, 1, 6);
        Assert.Equal(0f, rig.Root.Z, Tolerance);
    }

    [Fact]
    public void Jump_IsNotDeflectedByTheGameObstacleProbe_NorByTheMoveIntent()
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        rig.World.MovementObstacleProbe = new EverywhereProbe(rig.Pawn);
        rig.Controller.SetMoveIntent(new Vector2(0f, -1f));
        rig.Controller.BeginExternalMove(JumpMove.WithDuration(new Vector3(2f, 1f, 0f), new Vector3(6f, 1f, 0f), 0, 2 * Step, 0f));

        RunSteps(rig, 2);

        AssertPosition(new Vector3(6f, 1f, 0f), rig.Root);
        Assert.Empty(rig.Controller.LastContact.WalkMeshObstacles);
    }

    [Fact]
    public void Jump_PublishesTheDisplacementOfTheStep_AndTheVelocity()
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        rig.Controller.BeginExternalMove(JumpMove.WithDuration(new Vector3(2f, 1f, 0f), new Vector3(6f, 1f, 0f), 0, 2 * Step, 0f));

        RunSteps(rig, 1);

        AssertPosition(new Vector3(2f, 0f, 0f), rig.Controller.LastActualDisplacement);
        AssertPosition(new Vector3(2f, 0f, 0f) / Step, rig.Controller.Velocity);
    }

    [Fact]
    public void Jump_AdvancesAtTheFixedStepOfTheWorld()
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        rig.World.CharacterMotion.FixedTimeStep = 0.1f;
        var jump = JumpMove.WithDuration(new Vector3(2f, 1f, 0f), new Vector3(7f, 1f, 0f), 0, 5 * 0.1f, 0f);
        rig.Controller.BeginExternalMove(jump);

        rig.World.Update(FrameTime.FromElapsedTime(0.35f, 1));
        Assert.Equal(3 * 0.1f, jump.ElapsedTime, Tolerance);
        Assert.Equal(5f, rig.Root.X, Tolerance);

        rig.World.Update(FrameTime.FromElapsedTime(0.2f, 2));
        Assert.True(jump.IsCompleted);
        Assert.Equal(7f, rig.Root.X, Tolerance);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void Jump_LastsItsDurationWhateverTheUpdateRate(int updatesPerSecond)
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        var target = new Vector3(6f, 1f, 0f);
        var jump = JumpMove.WithDuration(new Vector3(2f, 1f, 0f), target, 0, 0.5f, 2f);
        rig.Controller.BeginExternalMove(jump);

        var updates = 0;
        while (!jump.IsCompleted && updates < 1000)
        {
            updates++;
            rig.World.Update(FrameTime.FromElapsedTime(1f / updatesPerSecond, updates));
        }

        // The first update that reaches the duration: at 15 per second, half a second falls between the seventh and the eighth.
        Assert.Equal((updatesPerSecond + 1) / 2, updates);
        Assert.Equal(target, rig.Root);
    }

    /// <summary>A jump of N steps given as N times the step keeps the positions it had when it counted steps.</summary>
    [Fact]
    public void Jump_OfFifteenFixedSteps_HasThePositionsOfTheStepCount()
    {
        const float FixedStep = 1f / 60f;
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        var start = new Vector3(2f, 1f, 0f);
        var target = new Vector3(8f, 3f, 0f);
        var jump = JumpMove.WithDuration(start, target, 0, 15 * FixedStep, 2f);
        rig.Controller.BeginExternalMove(jump);

        for (var step = 1; step <= 15; step++)
        {
            rig.World.Update(FrameTime.FromElapsedTime(FixedStep, step));

            var t = step / 15f;
            var expected = start + (target - start) * t + Vector3.UnitZ * (4f * 2f * t * (1f - t));
            AssertPosition(expected, rig.Root);
            Assert.Equal(step == 15, jump.IsCompleted);
        }

        Assert.Equal(target, rig.Root);
    }

    [Fact]
    public void Jump_ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => JumpMove.WithDuration(Vector3.Zero, Vector3.One, 0, 0f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => JumpMove.WithDuration(Vector3.Zero, Vector3.One, 0, -1f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => JumpMove.WithDuration(Vector3.Zero, Vector3.One, 0, float.NaN, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => JumpMove.WithDuration(Vector3.Zero, Vector3.One, 0, float.PositiveInfinity, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => JumpMove.WithDuration(Vector3.Zero, Vector3.One, 0, 3 * Step, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => JumpMove.WithDuration(Vector3.Zero, Vector3.One, 0, 3 * Step, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => JumpMove.WithDuration(new Vector3(float.NaN, 0f, 0f), Vector3.One, 0, 3 * Step, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => JumpMove.WithDuration(Vector3.Zero, new Vector3(0f, float.PositiveInfinity, 0f), 0, 3 * Step, 1f));
    }

    // Begin, cancel, teleport

    [Fact]
    public void BeginExternalMove_Refuses_ANullMove_AWorldWithoutAWalkMesh_AnUnknownTriangle_ASecondMove_AndAReusedMove()
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        Assert.Throws<ArgumentNullException>(() => rig.Controller.BeginExternalMove(null!));

        var unknown = Assert.Throws<ArgumentException>(
            () => rig.Controller.BeginExternalMove(JumpMove.WithDuration(Vector3.Zero, Vector3.One, 99, 2 * Step, 0f)));
        Assert.Contains("99", unknown.Message);
        Assert.Contains("index 99", unknown.Message);
        Assert.Null(rig.Controller.ExternalMove);

        Assert.Throws<ArgumentException>(
            () => rig.Controller.BeginExternalMove(new LadderMove(Vector3.Zero, 0, Vector3.UnitZ, 98, LadderIntentAxis.ForwardBackward, 1f)));

        var first = JumpMove.WithDuration(new Vector3(2f, 1f, 0f), new Vector3(4f, 1f, 0f), 0, 2 * Step, 0f);
        rig.Controller.BeginExternalMove(first);
        var second = Assert.Throws<InvalidOperationException>(
            () => rig.Controller.BeginExternalMove(JumpMove.WithDuration(Vector3.Zero, Vector3.One, 0, 2 * Step, 0f)));
        Assert.Contains("already", second.Message);
        Assert.Same(first, rig.Controller.ExternalMove);

        RunSteps(rig, 2);
        Assert.True(first.IsCompleted);
        Assert.Throws<InvalidOperationException>(() => rig.Controller.BeginExternalMove(first));

        var flat = CreateRig(new Vector3(2f, 1f, 0f), -1, new World());
        Assert.Throws<InvalidOperationException>(
            () => flat.Controller.BeginExternalMove(JumpMove.WithDuration(Vector3.Zero, Vector3.One, 0, 2 * Step, 0f)));

        //  A controller that is not in the heading mode refuses the move, even with a triangle field in its world.
        var glide = CreateRig(new Vector3(2f, 1f, 0f), 0, fieldMoveMode: CharacterFieldMoveMode.TriangleMover);
        var mode = Assert.Throws<InvalidOperationException>(
            () => glide.Controller.BeginExternalMove(JumpMove.WithDuration(Vector3.Zero, Vector3.One, 0, 2 * Step, 0f)));
        Assert.Contains(nameof(CharacterFieldMoveMode.HeadingDeflect), mode.Message);
    }

    [Fact]
    public void CancelExternalMove_LeavesTheCharacterWhereItIs_AndItWalksAgain()
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        var jump = JumpMove.WithDuration(new Vector3(2f, 1f, 0f), new Vector3(6f, 1f, 0f), 1, 4 * Step, 0f);
        rig.Controller.BeginExternalMove(jump);
        RunSteps(rig, 2);
        AssertPosition(new Vector3(4f, 1f, 0f), rig.Root);

        rig.Controller.CancelExternalMove();
        Assert.Null(rig.Controller.ExternalMove);
        Assert.False(jump.IsCompleted);

        //  Walking resumes from where the jump left the character, on the triangle it had.
        rig.Controller.SetMoveIntent(Vector2.UnitX);
        RunSteps(rig, 1, 3);
        AssertPosition(new Vector3(5f, 1f, 0f), rig.Root);
        Assert.Equal(0, rig.Controller.CurrentTriangleId);
        Assert.Equal(2 * Step, jump.ElapsedTime, Tolerance);
    }

    [Fact]
    public void Teleport_AndRestoreStateSnapshot_CancelTheExternalMove()
    {
        var rig = CreateRig(new Vector3(2f, 1f, 0f), 0);
        rig.Controller.BeginExternalMove(JumpMove.WithDuration(new Vector3(2f, 1f, 0f), new Vector3(6f, 1f, 0f), 0, 4 * Step, 0f));
        rig.Controller.Teleport(new Vector3(8f, 1f, 0f), 0);
        Assert.Null(rig.Controller.ExternalMove);

        rig.Controller.BeginExternalMove(JumpMove.WithDuration(new Vector3(8f, 1f, 0f), new Vector3(9f, 1f, 0f), 0, 4 * Step, 0f));
        var snapshot = rig.Controller.CaptureStateSnapshot();
        rig.Controller.RestoreStateSnapshot(snapshot);
        Assert.Null(rig.Controller.ExternalMove);
    }

    // LadderMove

    [Fact]
    public void Ladder_AdvancesAndGoesBackWithTheIntent_AndSetsTheTriangleAtTheEnd()
    {
        var rig = CreateRig(new Vector3(5f, 5f, 0f), 0);
        var ladder = new LadderMove(new Vector3(5f, 5f, 0f), 0, new Vector3(5f, 5f, 4f), 1, LadderIntentAxis.ForwardBackward, 2f);
        rig.Controller.BeginExternalMove(ladder);
        Assert.Equal(0f, ladder.Parameter, Tolerance);

        //  Full intent forward: 1 unit per step along 4 units.
        rig.Controller.SetMoveIntent(Vector2.UnitY);
        RunSteps(rig, 2);
        AssertPosition(new Vector3(5f, 5f, 2f), rig.Root);
        Assert.Equal(0.5f, ladder.Parameter, Tolerance);
        Assert.Equal(0, rig.Controller.CurrentTriangleId);

        //  No intent: it stands still.
        rig.Controller.SetMoveIntent(Vector2.Zero);
        RunSteps(rig, 3, 3);
        AssertPosition(new Vector3(5f, 5f, 2f), rig.Root);

        //  Backward, then half an intent forward.
        rig.Controller.SetMoveIntent(new Vector2(0f, -1f));
        RunSteps(rig, 1, 6);
        AssertPosition(new Vector3(5f, 5f, 1f), rig.Root);
        rig.Controller.SetMoveIntent(new Vector2(0f, 0.5f));
        RunSteps(rig, 1, 7);
        AssertPosition(new Vector3(5f, 5f, 1.5f), rig.Root);
        Assert.False(ladder.IsCompleted);
        Assert.Equal(LadderEnd.None, ladder.ReachedEnd);

        //  Full forward to the top: 2.5, 3.5 then the end, exactly.
        rig.Controller.SetMoveIntent(Vector2.UnitY);
        RunSteps(rig, 2, 8);
        AssertPosition(new Vector3(5f, 5f, 3.5f), rig.Root);
        Assert.Equal(0, rig.Controller.CurrentTriangleId);
        RunSteps(rig, 1, 10);
        Assert.Equal(new Vector3(5f, 5f, 4f), rig.Root);
        Assert.Equal(1, rig.Controller.CurrentTriangleId);
        Assert.True(ladder.IsCompleted);
        Assert.Equal(LadderEnd.To, ladder.ReachedEnd);
        Assert.Equal(1f, ladder.Parameter);
        Assert.Null(rig.Controller.ExternalMove);
    }

    [Fact]
    public void Ladder_BackToTheFirstEnd_SetsItsTriangle()
    {
        var rig = CreateRig(new Vector3(5f, 5f, 0f), 0);
        rig.Pawn.RootComponent!.Position = new Vector3(5f, 5f, 1.5f);
        var ladder = new LadderMove(new Vector3(5f, 5f, 0f), 0, new Vector3(5f, 5f, 4f), 1, LadderIntentAxis.ForwardBackward, 2f);
        rig.Controller.BeginExternalMove(ladder);

        //  The character starts from the projection of its position.
        Assert.Equal(1.5f / 4f, ladder.Parameter, Tolerance);

        rig.Controller.SetMoveIntent(new Vector2(0f, -1f));
        RunSteps(rig, 1);
        AssertPosition(new Vector3(5f, 5f, 0.5f), rig.Root);
        Assert.False(ladder.IsCompleted);
        RunSteps(rig, 1, 2);
        Assert.Equal(new Vector3(5f, 5f, 0f), rig.Root);
        Assert.Equal(0, rig.Controller.CurrentTriangleId);
        Assert.Equal(LadderEnd.From, ladder.ReachedEnd);
        Assert.True(ladder.IsCompleted);
    }

    [Fact]
    public void Ladder_AtAnEndWithoutIntent_StaysActive_AndTheIntentAgainstTheEndLeavesIt()
    {
        var rig = CreateRig(new Vector3(5f, 5f, 0f), 0);
        var ladder = new LadderMove(new Vector3(5f, 5f, 0f), 0, new Vector3(5f, 5f, 4f), 1, LadderIntentAxis.ForwardBackward, 2f);
        rig.Controller.BeginExternalMove(ladder);

        RunSteps(rig, 3);
        Assert.False(ladder.IsCompleted);
        Assert.Same(ladder, rig.Controller.ExternalMove);

        rig.Controller.SetMoveIntent(new Vector2(0f, -1f));
        RunSteps(rig, 1, 4);
        Assert.True(ladder.IsCompleted);
        Assert.Equal(LadderEnd.From, ladder.ReachedEnd);
    }

    [Fact]
    public void Ladder_LeftRightAxis_ReadsTheFirstComponentOfTheIntent_AndIgnoresTheOther()
    {
        var rig = CreateRig(new Vector3(5f, 5f, 0f), 0);
        var ladder = new LadderMove(new Vector3(5f, 5f, 0f), 0, new Vector3(5f, 5f, 4f), 1, LadderIntentAxis.LeftRight, 2f);
        rig.Controller.BeginExternalMove(ladder);

        rig.Controller.SetMoveIntent(Vector2.UnitY);
        RunSteps(rig, 2);
        Assert.Equal(0f, rig.Root.Z, Tolerance);

        rig.Controller.SetMoveIntent(Vector2.UnitX);
        RunSteps(rig, 1, 3);
        AssertPosition(new Vector3(5f, 5f, 1f), rig.Root);
    }

    [Fact]
    public void Ladder_Speed_AndTheStepDuration_ScaleTheDistance()
    {
        var rig = CreateRig(new Vector3(5f, 5f, 0f), 0);
        var ladder = new LadderMove(new Vector3(5f, 5f, 0f), 0, new Vector3(5f, 5f, 4f), 1, LadderIntentAxis.ForwardBackward, 1f);
        rig.Controller.BeginExternalMove(ladder);
        rig.Controller.SetMoveIntent(Vector2.UnitY);

        rig.World.Update(FrameTime.FromElapsedTime(0.25f, 1));

        AssertPosition(new Vector3(5f, 5f, 0.25f), rig.Root);
    }

    [Fact]
    public void Ladder_ArgumentsAreValidated()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LadderMove(Vector3.Zero, 0, Vector3.UnitZ, 1, LadderIntentAxis.LeftRight, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LadderMove(Vector3.Zero, 0, Vector3.UnitZ, 1, LadderIntentAxis.LeftRight, float.NaN));
        Assert.Throws<ArgumentException>(() => new LadderMove(Vector3.One, 0, Vector3.One, 1, LadderIntentAxis.LeftRight, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LadderMove(new Vector3(float.NaN, 0f, 0f), 0, Vector3.UnitZ, 1, LadderIntentAxis.LeftRight, 1f));
    }

    // Hot path

    [Fact]
    public void ExternalMoveSteps_AllocateNothing()
    {
        var rig = CreateRig(new Vector3(5f, 5f, 0f), 0);
        rig.Pawn.RootComponent!.Position = new Vector3(5f, 5f, 2f);
        rig.Controller.BeginExternalMove(new LadderMove(new Vector3(5f, 5f, 0f), 0, new Vector3(5f, 5f, 4f), 1, LadderIntentAxis.ForwardBackward, 0.2f));

        void Run(int fromFrame, int toFrame)
        {
            for (var frame = fromFrame; frame <= toFrame; frame++)
            {
                rig.Controller.SetMoveIntent(new Vector2(0f, frame % 2 == 0 ? 1f : -1f));
                rig.World.CharacterMotion.Update(FrameTime.FromElapsedTime(Step, frame));
            }
        }

        Run(1, 8);
        var before = AllocationWindow.Start();
        Run(9, 1008);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.NotNull(rig.Controller.ExternalMove);
        Assert.True(allocated < 1024, $"Allocated {allocated} bytes over 1000 ladder steps.");
    }

    private sealed class EverywhereProbe : IMovementObstacleProbe
    {
        private readonly Entity _obstacle = new();

        public EverywhereProbe(Entity mover)
        {
            _ = mover;
        }

        public bool TryFindObstacle(Entity mover, in Vector3 candidateRootPosition, out Entity obstacle)
        {
            obstacle = _obstacle;
            return true;
        }
    }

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
