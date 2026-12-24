using CasaEngine.Core.Time;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The AnimateTransform cutscene action (ADR-0437) in play, without a graphics device. On the clock of the game there are ten steps
/// per second: the first Step poses the instant 0, Step k + 1 the instant k / 10. On the clock of the world, the first update lets no
/// time pass and each update after it adds its step.
/// </summary>
public sealed class AnimateTransformPlaybackTests
{
    private const int Rate = 10;
    private static readonly Vector3 StartPosition = new(1f, 2f, 3f);
    private static readonly Quaternion StartOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
    private static readonly Vector3 StartScale = new(2f, 1f, 0.5f);

    private readonly World _world = new();
    private readonly SceneComponent _actor;
    private long _frame;

    public AnimateTransformPlaybackTests()
    {
        _actor = AddActor("Actor");
    }

    // ---- the values ----

    [Fact]
    public void ThreeTracks_AreReadTogether_FromThePoseOfTheStart()
    {
        CutsceneDirector director = Play(Action(0.4f, position: new Vector3(0f, 4f, 0f), rotation: new Vector3(0f, 0f, 180f), scale: 3f));

        director.Step();
        AssertPose(StartPosition, StartOrientation, StartScale);

        Steps(director, 2);
        AssertPose(StartPosition + new Vector3(0f, 2f, 0f), Turned(new Vector3(0f, 0f, 90f)), StartScale * 2f);

        Steps(director, 2);
        AssertPose(StartPosition + new Vector3(0f, 4f, 0f), Turned(new Vector3(0f, 0f, 180f)), StartScale * 3f);
        Assert.Equal(CutsceneRuntimeState.Completed, State(director));
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void OnlyThePropertiesWithATrack_AreWritten(bool position, bool rotation, bool scale)
    {
        CutsceneDirector director = Play(Action(1f, position ? Vector3.One : null, rotation ? new Vector3(10f, 0f, 0f) : null, scale ? 2f : null));
        director.Step();
        var otherPosition = new Vector3(50f, 0f, 0f);
        Quaternion otherOrientation = Quaternion.CreateFromAxisAngle(Vector3.Right, 1f);
        var otherScale = new Vector3(7f, 7f, 7f);
        _actor.LocalPosition = otherPosition;
        _actor.LocalOrientation = otherOrientation;
        _actor.LocalScale = otherScale;

        director.Step();

        Assert.Equal(!position, _actor.LocalPosition == otherPosition);
        Assert.Equal(!rotation, _actor.LocalOrientation == otherOrientation);
        Assert.Equal(!scale, _actor.LocalScale == otherScale);
    }

    [Fact]
    public void ThePositionOffset_IsInTheAxesOfTheEntity_OrInThoseOfItsParent()
    {
        var ahead = new Vector3(0f, 0f, -2f);

        Play(Action(0f, position: ahead)).Step();
        AssertVector(StartPosition + Vector3.Transform(ahead, StartOrientation), _actor.LocalPosition);

        _actor.LocalPosition = StartPosition;
        AnimateTransformCutsceneActionData action = Action(0f, position: ahead);
        action.Axes = TransformOffsetAxes.Parent;
        Play(action).Step();
        AssertVector(StartPosition + ahead, _actor.LocalPosition);
    }

    [Fact]
    public void AChildEntity_MovesInTheSpaceOfItsParent()
    {
        var parent = new TestSceneComponent { LocalPosition = new Vector3(100f, 0f, 0f), LocalOrientation = StartOrientation };
        var root = new TestSceneComponent { Parent = parent, LocalPosition = StartPosition };
        _world.Entities.Add(new Entity { Name = "Child", RootComponent = root });
        AnimateTransformCutsceneActionData action = Action(0f, position: new Vector3(0f, 0f, -2f));
        action.EntityName = "Child";

        Play(action).Step();

        AssertVector(StartPosition + new Vector3(0f, 0f, -2f), root.LocalPosition);
        AssertVector(new Vector3(100f, 0f, 0f), parent.LocalPosition);
    }

    [Fact]
    public void AScaleTrackOfVectors_ScalesEachAxis()
    {
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0d, new Vector3(1f, 2f, 4f));
        var action = new AnimateTransformCutsceneActionData { EntityName = "Actor" };
        action.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, track));

        Play(action).Step();

        AssertVector(new Vector3(2f, 2f, 2f), _actor.LocalScale);
    }

    [Fact]
    public void AJumpWithACurvePerKey_FollowsAConstantAcceleration()
    {
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddKey(0d, Vector4.Zero, EffectTrackInterpolation.Decelerate);
        track.AddKey(0.4d, new Vector4(0f, 4f, 0f, 0f), EffectTrackInterpolation.Accelerate);
        track.AddKey(0.8d, Vector4.Zero);
        var action = new AnimateTransformCutsceneActionData { EntityName = "Actor" };
        action.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, track));
        CutsceneDirector director = Play(action);

        float[] heights = [0f, 1.75f, 3f, 3.75f, 4f, 3.75f, 3f, 1.75f];
        foreach (float height in heights)
        {
            director.Step();
            Assert.Equal(StartPosition.Y + height, _actor.LocalPosition.Y, 4);
        }

        director.Step();
        Assert.Equal(StartPosition, _actor.LocalPosition);
    }

    [Fact]
    public void TwoTurns_StayTwoTurns_AndEndOnTheExactStartOrientation()
    {
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0d, new Vector3(720f, 0f, 0f));
        track.AddVectorKey(0.8d, Vector3.Zero);
        var action = new AnimateTransformCutsceneActionData { EntityName = "Actor" };
        action.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, track));
        CutsceneDirector director = Play(action);

        Steps(director, 2);
        AssertOrientation(Turned(new Vector3(630f, 0f, 0f)), _actor.LocalOrientation);

        Steps(director, 7);
        Assert.Equal(StartOrientation, _actor.LocalOrientation);
    }

    // ---- the parameters of the play ----

    [Fact]
    public void ScaleBy_MultipliesTheTrackByAPlayParameter()
    {
        AnimateTransformCutsceneActionData action = Action(0f, position: Vector3.Up);
        action.Tracks[0].Track.ScaleByParameter = "height";

        Play(action, new Dictionary<string, float> { ["height"] = 2.5f }).Step();

        Assert.Equal(StartPosition.Y + 2.5f, _actor.LocalPosition.Y, 5);
    }

    [Fact]
    public void AMissingParameter_MakesThePlayInvalid()
    {
        AnimateTransformCutsceneActionData action = Action(0f, position: Vector3.Up);
        action.Tracks[0].Track.ScaleByParameter = "height";

        CutsceneDirector director = Play(action);

        Assert.Equal(CutsceneRuntimeState.Invalid, State(director));
        Assert.Contains(director.GetDebugSnapshot().ValidationMessages, message => message.Message.Contains("Play parameter 'height'", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void AParameterThatGivesNoSize_FailsTheActionNamingIt_AndLeavesThePose(float size)
    {
        AnimateTransformCutsceneActionData action = Action(0.4f, position: Vector3.Up, scale: 2f);
        action.Tracks[1].Track.ScaleByParameter = "size";

        CutsceneDirector director = Play(action, new Dictionary<string, float> { ["size"] = size });
        Steps(director, 3);

        Assert.Equal(CutsceneRuntimeState.Failed, State(director));
        string reason = director.GetDebugSnapshot().ActiveActionStopReason;
        Assert.Contains("'Actor'", reason);
        Assert.Contains("'size'", reason);
        AssertStartPose();
    }

    // ---- the clocks ----

    [Theory]
    [InlineData(0.25f, 4)]
    [InlineData(0.125f, 8)]
    public void OnTheClockOfTheWorld_TheEndIsTheSameAtTwoRates(float step, int updates)
    {
        var offset = new Vector3(0.3f, 0.7f, -1.1f);
        AnimateTransformCutsceneActionData action = Action(1f, offset, new Vector3(10f, 20f, 30f), 1.7f);
        _world.CutsceneDirector.Play(Asset(action));
        Update(0f);
        AssertPose(StartPosition, StartOrientation, StartScale);

        for (int index = 0; index < updates / 2; index++)
        {
            Update(step);
        }

        // The coroutines run before the play clock counts the update.
        double elapsed = 0.5d - step;
        AssertVector(StartPosition + Vector3.Transform(offset * (float)elapsed, StartOrientation), _actor.LocalPosition);
        for (int index = 0; index <= updates / 2; index++)
        {
            Update(step);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(_world.CutsceneDirector));
        Assert.Equal(StartPosition + Vector3.Transform(offset, StartOrientation), _actor.LocalPosition);
        Assert.Equal(Turned(new Vector3(10f, 20f, 30f)), _actor.LocalOrientation);
        Assert.Equal(StartScale * 1.7f, _actor.LocalScale);
    }

    [Fact]
    public void TheNextAction_RunsOnTheStepOfTheLastKey_OrOneStepLaterAfterARestore()
    {
        Assert.Equal(5, StepsUntilSignal(AnimateTransformEnd.Keep));
        Assert.Equal(6, StepsUntilSignal(AnimateTransformEnd.Restore));
    }

    [Fact]
    public void APosedStep_AllocatesNothing()
    {
        CutsceneDirector director = Play(Action(1000f, Vector3.One, new Vector3(10f, 20f, 30f), 2f, AnimateTransformEnd.Restore));
        Steps(director, 5);

        long before = AllocationWindow.Start();
        Steps(director, 100);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(CutsceneRuntimeState.Playing, State(director));
    }

    // ---- the end ----

    [Fact]
    public void Keep_LeavesTheEntityWhereAStopFindsIt()
    {
        CutsceneDirector director = Play(Action(0.4f, Vector3.Up, new Vector3(0f, 0f, 90f), 2f));
        Steps(director, 3);
        Vector3 position = _actor.LocalPosition;
        Assert.NotEqual(StartPosition, position);

        director.Stop();
        Steps(director, 3);

        Assert.Equal(position, _actor.LocalPosition);
    }

    [Fact]
    public void Restore_GivesTheStartPoseBack_OneStepAfterTheLastKey()
    {
        CutsceneDirector director = Play(Action(0.4f, Vector3.Up, new Vector3(0f, 0f, 90f), 2f, AnimateTransformEnd.Restore));

        Steps(director, 5);
        AssertPose(StartPosition + Vector3.Up, Turned(new Vector3(0f, 0f, 90f)), StartScale * 2f);
        Assert.Equal(CutsceneRuntimeState.Playing, State(director));

        director.Step();
        AssertStartPose();
        Assert.Equal(CutsceneRuntimeState.Completed, State(director));
    }

    [Fact]
    public void Restore_GivesTheStartPoseBack_AsSoonAsThePlayIsStopped_AndOnlyOnce()
    {
        CutsceneDirector director = Play(Action(0.4f, Vector3.Up, new Vector3(0f, 0f, 90f), 2f, AnimateTransformEnd.Restore));
        Steps(director, 3);

        director.Stop();
        AssertStartPose();

        var later = new Vector3(9f, 9f, 9f);
        _actor.LocalPosition = later;
        Steps(director, 3);
        Assert.Equal(later, _actor.LocalPosition);
    }

    [Fact]
    public void Restore_GivesBackOnlyTheAnimatedProperties()
    {
        CutsceneDirector director = Play(Action(0.4f, scale: 2f, atEnd: AnimateTransformEnd.Restore));
        Steps(director, 2);
        var moved = new Vector3(9f, 9f, 9f);
        _actor.LocalPosition = moved;

        director.Stop();

        Assert.Equal(moved, _actor.LocalPosition);
        Assert.Equal(StartScale, _actor.LocalScale);
    }

    [Fact]
    public void Restore_GivesTheStartPoseBack_WhenAnotherBranchFails()
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(Action(2f, Vector3.Up, new Vector3(0f, 0f, 90f), 2f, AnimateTransformEnd.Restore));
        var failing = new SequenceCutsceneActionData();
        failing.Actions.Add(new WaitCutsceneActionData { Seconds = 0.2f });
        failing.Actions.Add(new MoveByCutsceneActionData { EntityName = "Ghost" });
        parallel.Actions.Add(failing);

        CutsceneDirector director = Play(parallel);
        Steps(director, 2);
        Assert.NotEqual(StartScale, _actor.LocalScale);
        Steps(director, 6);

        Assert.Equal(CutsceneRuntimeState.Failed, State(director));
        AssertStartPose();
    }

    [Fact]
    public void Restore_ComesBeforeAReplacingPlayReadsThePose()
    {
        CutsceneDirector director = Play(Action(1f, new Vector3(0f, 10f, 0f), atEnd: AnimateTransformEnd.Restore));
        Steps(director, 5);
        Assert.NotEqual(StartPosition, _actor.LocalPosition);

        director.Play(Asset(Action(0f, Vector3.Up)));
        director.Step();

        AssertVector(StartPosition + Vector3.Up, _actor.LocalPosition);
    }

    [Fact]
    public void OfTwoActionsOnTheSameProperty_TheStopGivesBackThePoseTheFirstOneFound()
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(Action(2f, new Vector3(0f, 10f, 0f), atEnd: AnimateTransformEnd.Restore));
        var second = new SequenceCutsceneActionData();
        second.Actions.Add(new WaitCutsceneActionData { Seconds = 0.2f });
        second.Actions.Add(Action(2f, new Vector3(5f, 0f, 0f), atEnd: AnimateTransformEnd.Restore));
        parallel.Actions.Add(second);
        CutsceneDirector director = Play(parallel);
        Steps(director, 6);

        director.Stop();

        Assert.Equal(StartPosition, _actor.LocalPosition);
    }

    /// <summary>
    /// The first action moves up from 0 to 0.4 s, or to 1 s; the second one moves sideways from 0.2 to 0.7 s: it starts and ends in the
    /// middle of the first one, or outlives it.
    /// </summary>
    [Theory]
    [InlineData(0.4f, false, false)]
    [InlineData(0.4f, true, false)]
    [InlineData(1f, false, false)]
    [InlineData(1f, true, false)]
    [InlineData(0.4f, false, true)]
    [InlineData(1f, true, true)]
    public void OfTwoActionsOnTheSameProperties_TheirEndsGiveBackThePoseTheFirstOneFound(float firstSeconds, bool isSecondBranchFirst, bool isWorldClock)
    {
        CutsceneActionData root = Overlapping(firstSeconds, isSecondBranchFirst);
        CutsceneDirector director = _world.CutsceneDirector;
        if (isWorldClock)
        {
            director.Play(Asset(root));
        }
        else
        {
            director = Play(root);
        }

        for (int step = 0; step < 14; step++)
        {
            if (isWorldClock)
            {
                Update(1f / Rate);
            }
            else
            {
                director.Step();
            }
        }

        Assert.Equal(CutsceneRuntimeState.Completed, State(director));
        AssertStartPose();
    }

    [Theory]
    [InlineData(0.4f, false)]
    [InlineData(0.4f, true)]
    [InlineData(1f, false)]
    [InlineData(1f, true)]
    public void OfTwoActionsOnTheSameProperty_TheOneThatEndsFirst_DoesNotInterruptTheOther(float firstSeconds, bool isSecondBranchFirst)
    {
        CutsceneDirector director = Play(Overlapping(firstSeconds, isSecondBranchFirst));
        var offsets = new List<Vector3>();
        for (int step = 0; step < 14; step++)
        {
            director.Step();
            offsets.Add(_actor.LocalPosition - StartPosition);
        }

        // The entity leaves its start pose once and comes back to it once.
        int first = offsets.FindIndex(offset => offset != Vector3.Zero);
        int last = offsets.FindLastIndex(offset => offset != Vector3.Zero);
        Assert.True(first >= 0 && last < offsets.Count - 1, "the entity moves, then comes back");
        Assert.DoesNotContain(Vector3.Zero, offsets.GetRange(first, last - first + 1));

        // On the steps where only the first action moves the entity, it goes up without going back: the return of the second one
        // is not drawn.
        List<Vector3> firstOnly = offsets.GetRange(first, last - first + 1).FindAll(offset => MathF.Abs(offset.X) + MathF.Abs(offset.Z) < 1e-4f);
        for (int index = 1; index < firstOnly.Count; index++)
        {
            Assert.True(firstOnly[index].Y > firstOnly[index - 1].Y, $"{firstOnly[index - 1].Y} then {firstOnly[index].Y}");
        }
    }

    [Fact]
    public void ThreeActionsInAChain_GiveBackThePoseTheFirstOneFound()
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(Action(0.3f, new Vector3(0f, 10f, 0f), atEnd: AnimateTransformEnd.Restore));
        parallel.Actions.Add(After(0.2f, Action(0.4f, new Vector3(5f, 0f, 0f), atEnd: AnimateTransformEnd.Restore)));
        parallel.Actions.Add(After(0.5f, Action(0.5f, new Vector3(0f, 0f, 7f), atEnd: AnimateTransformEnd.Restore)));
        CutsceneDirector director = Play(parallel);

        Steps(director, 16);

        Assert.Equal(CutsceneRuntimeState.Completed, State(director));
        AssertStartPose();
    }

    [Fact]
    public void OfTwoActionsThatShareOneProperty_EachGivesBackTheOthersAtItsOwnEnd()
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(Action(0.4f, new Vector3(0f, 10f, 0f), scale: 2f, atEnd: AnimateTransformEnd.Restore));
        parallel.Actions.Add(After(0.2f, Action(0.8f, new Vector3(5f, 0f, 0f), atEnd: AnimateTransformEnd.Restore)));
        CutsceneDirector director = Play(parallel);

        Steps(director, 7);

        Assert.Equal(StartScale, _actor.LocalScale);
        Assert.NotEqual(StartPosition, _actor.LocalPosition);

        Steps(director, 8);

        Assert.Equal(CutsceneRuntimeState.Completed, State(director));
        AssertStartPose();
    }

    [Fact]
    public void Restore_GivesTheStartPoseBack_WhenTheWorldIsCleared()
    {
        CutsceneDirector director = Play(Action(0.4f, Vector3.Up, new Vector3(0f, 0f, 90f), 2f, AnimateTransformEnd.Restore));
        Steps(director, 3);

        _world.Clear();

        AssertStartPose();
    }

    [Fact]
    public void Restore_LeavesAnEntityThatLeftTheWorldAlone()
    {
        Entity entity = _world.Entities.Single(candidate => candidate.Name == "Actor");
        CutsceneDirector director = Play(Action(0.4f, Vector3.Up, atEnd: AnimateTransformEnd.Restore));
        Steps(director, 3);
        entity.RootComponent = new TestSceneComponent();
        Vector3 position = _actor.LocalPosition;

        director.Stop();

        Assert.Equal(position, _actor.LocalPosition);
    }

    // ---- drawn interpolated ----

    [Fact]
    public void OnARenderClock_TheMoveIsDrawnBetweenItsSteps_AndTheReturnIsACut()
    {
        CutsceneDirector director = _world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var clock = new RenderInterpolationClock(1d / Rate);
        director.RenderInterpolationClock = clock;
        AnimateTransformCutsceneActionData action = Action(0.2f, new Vector3(0f, 2f, 0f), atEnd: AnimateTransformEnd.Restore);
        director.Play(Asset(action));

        // Heights at the start, the middle and the end of the interval of each step.
        AssertDrawn(director, clock, 0f, 0f, 0f);
        AssertDrawn(director, clock, 0f, 0.5f, 1f);
        AssertDrawn(director, clock, 1f, 1.5f, 2f);
        AssertDrawn(director, clock, 0f, 0f, 0f);
        Assert.Equal(CutsceneRuntimeState.Completed, State(director));
    }

    [Fact]
    public void OnARenderClock_AnActionOfNoDuration_IsDrawnAtItsPlaceAtOnce()
    {
        CutsceneDirector director = _world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var clock = new RenderInterpolationClock(1d / Rate);
        director.RenderInterpolationClock = clock;
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 0.1f });
        sequence.Actions.Add(Action(0f, new Vector3(0f, 2f, 0f)));
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 0.5f });
        director.Play(Asset(sequence));

        AssertDrawn(director, clock, 0f, 0f, 0f);
        AssertDrawn(director, clock, 2f, 2f, 2f);
    }

    // ---- refusals ----

    [Fact]
    public void AMissingEntity_FailsTheActionNamingIt()
    {
        AnimateTransformCutsceneActionData action = Action(1f, Vector3.One);
        action.EntityName = "Ghost";

        CutsceneDirector director = Play(action);
        director.Step();

        Assert.Equal(CutsceneRuntimeState.Failed, State(director));
        Assert.Contains("'Ghost'", director.GetDebugSnapshot().ActiveActionStopReason);
    }

    [Fact]
    public void ADynamicPhysicsBody_FailsTheAction_AndLeavesThePose()
    {
        var root = new CollisionComponent();
        root.PhysicsDefinition.PhysicsType = PhysicsType.Dynamic;
        root.LocalPosition = StartPosition;
        _world.Entities.Add(new Entity { Name = "Crate", RootComponent = root });
        AnimateTransformCutsceneActionData action = Action(1f, Vector3.One);
        action.EntityName = "Crate";

        CutsceneDirector director = Play(action);
        Steps(director, 3);

        Assert.Equal(CutsceneRuntimeState.Failed, State(director));
        Assert.Contains("dynamic physics body", director.GetDebugSnapshot().ActiveActionStopReason);
        Assert.Equal(StartPosition, root.LocalPosition);
    }

    // ---- helpers ----

    /// <summary>Tracks from the neutral value at 0 to the given one at <paramref name="seconds"/>, or that value alone at 0.</summary>
    private static AnimateTransformCutsceneActionData Action(float seconds, Vector3? position = null, Vector3? rotation = null, float? scale = null, AnimateTransformEnd atEnd = AnimateTransformEnd.Keep)
    {
        var action = new AnimateTransformCutsceneActionData { EntityName = "Actor", AtEnd = atEnd };
        AddTrack(action, VisualEffectProperty.Position, EffectTrackKind.Vector3, seconds, Vector4.Zero, position is { } offset ? new Vector4(offset, 0f) : null);
        AddTrack(action, VisualEffectProperty.Rotation, EffectTrackKind.Vector3, seconds, Vector4.Zero, rotation is { } degrees ? new Vector4(degrees, 0f) : null);
        AddTrack(action, VisualEffectProperty.Scale, EffectTrackKind.Number, seconds, Vector4.UnitX, scale is { } factor ? new Vector4(factor, 0f, 0f, 0f) : null);
        return action;
    }

    private static void AddTrack(AnimateTransformCutsceneActionData action, VisualEffectProperty property, EffectTrackKind kind, float seconds, Vector4 neutral, Vector4? value)
    {
        if (value == null)
        {
            return;
        }

        var track = new EffectTrack(kind, EffectTrackInterpolation.Linear);
        if (seconds > 0f)
        {
            track.AddKey(0d, neutral);
        }

        track.AddKey(Math.Round(seconds, 4), value.Value);
        action.Tracks.Add(new VisualEffectPropertyTrack(property, track));
    }

    private static SequenceCutsceneActionData After(float seconds, CutsceneActionData action)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = seconds });
        sequence.Actions.Add(action);
        return sequence;
    }

    private static ParallelCutsceneActionData Overlapping(float firstSeconds, bool isSecondBranchFirst)
    {
        CutsceneActionData first = Action(firstSeconds, new Vector3(0f, 10f, 0f), new Vector3(0f, 0f, 90f), 2f, AnimateTransformEnd.Restore);
        CutsceneActionData second = After(0.2f, Action(0.5f, new Vector3(5f, 0f, 0f), new Vector3(40f, 0f, 0f), 3f, AnimateTransformEnd.Restore));
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(isSecondBranchFirst ? second : first);
        parallel.Actions.Add(isSecondBranchFirst ? first : second);
        return parallel;
    }

    private static CutsceneAsset Asset(CutsceneActionData action) => new() { Name = "gesture", RootAction = action };

    private CutsceneDirector Play(CutsceneActionData action, Dictionary<string, float> parameters = null)
    {
        CutsceneDirector director = _world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.Play(Asset(action), new Dictionary<string, Entity>(), parameters ?? new Dictionary<string, float>());
        return director;
    }

    private static void Steps(CutsceneDirector director, int count)
    {
        for (int step = 0; step < count; step++)
        {
            director.Step();
        }
    }

    private int StepsUntilSignal(AnimateTransformEnd atEnd)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(Action(0.4f, Vector3.Up, atEnd: atEnd));
        sequence.Actions.Add(new SetVisibleCutsceneActionData { EntityName = "Marker", Visible = false });
        AddActor("Marker");
        Entity marker = _world.Entities.Single(entity => entity.Name == "Marker");
        CutsceneDirector director = Play(sequence);
        int steps = 0;
        while (marker.IsVisible && steps < 20)
        {
            director.Step();
            steps++;
        }

        _world.Entities.Remove(marker);
        return steps;
    }

    private void Update(float elapsed)
    {
        _frame++;
        _world.RuntimeSystems.Update(FrameTime.FromElapsedTime(elapsed, _frame));
    }

    private static CutsceneRuntimeState State(CutsceneDirector director) => director.GetDebugSnapshot().State;

    private SceneComponent AddActor(string name)
    {
        var root = new TestSceneComponent { LocalPosition = StartPosition, LocalOrientation = StartOrientation, LocalScale = StartScale };
        _world.AddRuntimeEntityImmediate(new Entity { Name = name, RootComponent = root });
        return root;
    }

    /// <summary>The start orientation after angles applied in the axes of the entity.</summary>
    private static Quaternion Turned(Vector3 degrees)
        => Quaternion.Normalize(Quaternion.Concatenate(VisualEffectRuntime.ComposeRotation(degrees), StartOrientation));

    private void AssertStartPose()
    {
        Assert.Equal(StartPosition, _actor.LocalPosition);
        Assert.Equal(StartOrientation, _actor.LocalOrientation);
        Assert.Equal(StartScale, _actor.LocalScale);
    }

    private void AssertPose(Vector3 position, Quaternion orientation, Vector3 scale)
    {
        AssertVector(position, _actor.LocalPosition);
        AssertOrientation(orientation, _actor.LocalOrientation);
        AssertVector(scale, _actor.LocalScale);
    }

    private void AssertDrawn(CutsceneDirector director, RenderInterpolationClock clock, params float[] heights)
    {
        director.Step();
        clock.Commit();
        for (int index = 0; index < heights.Length; index++)
        {
            Assert.Equal(StartPosition.Y + heights[index], DrawnHeight(clock), 4);
            if (index < heights.Length - 1)
            {
                clock.Advance(1d / Rate / (heights.Length - 1));
            }
        }
    }

    private float DrawnHeight(RenderInterpolationClock clock)
    {
        clock.OpenRenderScope();
        try
        {
            return _actor.Position.Y;
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    private static void AssertVector(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");

    private static void AssertOrientation(Quaternion expected, Quaternion actual)
        => Assert.True(MathF.Abs(Quaternion.Dot(expected, actual)) > 0.99999f, $"expected {expected}, got {actual}");

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
