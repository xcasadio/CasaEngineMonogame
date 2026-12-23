using System.Reflection;
using CasaEngine.Core.Math;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// A gesture of no duration on a director drawn on a render clock (ADR-0350): the root is placed, drawn at its new place over
/// the whole interval of its step. These tests characterize the placements that the skeleton does not compensate, which must
/// be drawn the same with and without the cut of a compensated placement (ADR-0379). At 15 steps per second, the actor has a
/// root joint and a tip one unit in front of it on z; "Idle" keeps the root joint at 0, "Walk" moves it from x = 1 to x = 9
/// over 10 steps.
/// </summary>
public sealed class ManualClockPlacementCutTests
{
    private const int Rate = 15;
    private const double StepSeconds = 1d / Rate;
    private const float Tolerance = 1e-4f;

    public enum ClockMode
    {
        None,
        Deferred,
        Synchronous,
    }

    public static TheoryData<ClockMode> DrawnModes => new() { ClockMode.Deferred, ClockMode.Synchronous };

    public static TheoryData<ClockMode, string> UncompensatedGestures
    {
        get
        {
            var data = new TheoryData<ClockMode, string>();
            foreach (ClockMode mode in new[] { ClockMode.Deferred, ClockMode.Synchronous })
            {
                foreach (string placement in new[] { "MoveBy", "FaceEntity", "TurnBy", "RestoreTransform", "MoveRelative" })
                {
                    data.Add(mode, placement);
                }
            }

            return data;
        }
    }

    public static TheoryData<ClockMode, string> UncompensatedPlacements
    {
        get
        {
            var data = new TheoryData<ClockMode, string>();
            foreach (ClockMode mode in new[] { ClockMode.Deferred, ClockMode.Synchronous })
            {
                foreach (string placement in new[] { "MoveBy", "FaceEntity", "TurnBy", "RestoreTransform", "MoveRelative", "SameClip" })
                {
                    data.Add(mode, placement);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void AnUncompensatedMove_DrawsTheNewRootWithTheSkeletonBlendedFromThePoseBefore(ClockMode mode)
    {
        Run run = Play(mode, "MoveBy");
        int placed = run.PlacementStep;

        // Before: the root at 0 and Idle. The step of the placement plays Walk: since ADR-0382 the whole body is cut, the
        // new root with the first key of Walk (1) over the whole interval (before it, the joint went from Idle, 0, to 1).
        // The step after: the joint from key 1 to key 2 (1.8).
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            float alpha = quarter * 0.25f;
            AssertNear(0f, run.Interval(placed - 1)[quarter].Root.X);
            AssertNear(0f, run.Interval(placed - 1)[quarter].Joint.X);
            AssertNear(3f, run.Interval(placed)[quarter].Root.X);
            AssertNear(4f, run.Interval(placed)[quarter].Joint.X);
            AssertNear(4f, run.Interval(placed)[quarter].Tip.X);
            AssertNear(1f, run.Interval(placed)[quarter].Tip.Z);
            AssertNear(3f, run.Interval(placed + 1)[quarter].Root.X);
            AssertNear(3f + MathHelper.Lerp(1f, 1.8f, alpha), run.Interval(placed + 1)[quarter].Joint.X);
        }
    }

    [Theory]
    [MemberData(nameof(UncompensatedPlacements))]
    public void AnUncompensatedPlacement_IsDrawnWithItsRootCutAndItsSkeletonBlended(ClockMode mode, string placement)
    {
        Run run = Play(mode, placement);
        if (placement != "SameClip")
        {
            // Each placement but SameClip plays a clip on its step: since ADR-0382 the whole body is cut, at the pose of the
            // step under the new root. The cases without a change of animation are those of
            // AnUncompensatedPlacementWithoutAChangeOfAnimation_IsDrawnWithItsRootCutAndItsSkeletonBlended.
            AssertWholeCut(run, run.PlacementStep);
            AssertStepAfterIsBlended(run, run.PlacementStep);
            return;
        }

        AssertRootCutAndSkeletonBlended(run, placement);
    }

    // ADR-0379 without a change of animation on the step: the clip that played before goes on.
    [Theory]
    [MemberData(nameof(UncompensatedGestures))]
    public void AnUncompensatedPlacementWithoutAChangeOfAnimation_IsDrawnWithItsRootCutAndItsSkeletonBlended(ClockMode mode, string placement)
    {
        Run run = Play(mode, placement, clipGoesOn: true);

        AssertRootCutAndSkeletonBlended(run, placement);
    }

    private static void AssertRootCutAndSkeletonBlended(Run run, string placement)
    {
        int placed = run.PlacementStep;
        Assert.True(placed > 1, $"{placement}: placed at step {placed}.");

        // The root is cut: drawn at its logic state of the step over the whole interval. The skeleton is blended from the pose
        // of the step before to that of the step, under the new root.
        Sample[] interval = run.Interval(placed);
        Sample[] before = run.Interval(placed - 1);
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            float alpha = quarter * 0.25f;
            Sample sample = interval[quarter];
            AssertNear(run.LogicRoots[placed].Position, sample.Root);
            AssertSameRotation(run.LogicRoots[placed].Orientation, sample.Orientation);
            Matrix root = run.LogicRoots[placed].Matrix;
            AssertNear(Vector3.Transform(Vector3.Lerp(before[4].ModelJoint, interval[4].ModelJoint, alpha), root), sample.Joint);
            AssertNear(Vector3.Transform(Vector3.Lerp(before[4].ModelTip, interval[4].ModelTip, alpha), root), sample.Tip);
        }

        AssertStepAfterIsBlended(run, placed);
    }

    // The step after is drawn between its two steps, as any step.
    private static void AssertStepAfterIsBlended(Run run, int placed)
    {
        Sample[] interval = run.Interval(placed);
        Sample[] after = run.Interval(placed + 1);
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            float alpha = quarter * 0.25f;
            AssertNear(Vector3.Lerp(run.LogicRoots[placed].Position, run.LogicRoots[placed + 1].Position, alpha), after[quarter].Root);
            AssertNear(Vector3.Lerp(interval[4].ModelJoint, after[4].ModelJoint, alpha), after[quarter].ModelJoint);
        }
    }

    // ADR-0382: the whole body at the pose of the step under the new root, over the whole interval.
    private static void AssertWholeCut(Run run, int placed)
    {
        Assert.True(placed > 1, $"Placed at step {placed}.");
        Sample[] interval = run.Interval(placed);
        Matrix root = run.LogicRoots[placed].Matrix;
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample sample = interval[quarter];
            AssertNear(run.LogicRoots[placed].Position, sample.Root);
            AssertSameRotation(run.LogicRoots[placed].Orientation, sample.Orientation);
            AssertNear(interval[4].ModelJoint, sample.ModelJoint);
            AssertNear(interval[4].ModelTip, sample.ModelTip);
            AssertNear(Vector3.Transform(interval[4].ModelJoint, root), sample.Joint);
        }
    }

    [Theory]
    [InlineData("MoveBy")]
    [InlineData("FaceEntity")]
    [InlineData("TurnBy")]
    [InlineData("RestoreTransform")]
    [InlineData("MoveRelative")]
    [InlineData("SameClip")]
    public void WithoutAClock_ThePlacementIsTheLogicAndTheTraceIsTheSame(string placement)
    {
        Run plain = Play(ClockMode.None, placement);
        Run deferred = Play(ClockMode.Deferred, placement);
        Run synchronous = Play(ClockMode.Synchronous, placement);

        Assert.Null(plain.Root.RenderInterpolationClock);
        Assert.Equal(plain.Trace, deferred.Trace);
        Assert.Equal(plain.Trace, synchronous.Trace);
        Assert.Contains(plain.Trace, line => line.StartsWith("ended", StringComparison.Ordinal));
        for (int step = 0; step < plain.Samples.Count; step++)
        {
            Sample[] interval = plain.Interval(step);
            for (int quarter = 0; quarter <= 4; quarter++)
            {
                AssertNear(plain.LogicRoots[step].Position, interval[quarter].Root);
            }
        }
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void AnEntityWithoutASkeleton_IsDrawnAtItsNewPlaceAndKeepsItsVisibility(ClockMode mode)
    {
        Run run = Play(mode, "MoveBy", withSkeleton: false);
        int placed = run.PlacementStep;

        for (int quarter = 0; quarter <= 4; quarter++)
        {
            AssertNear(3f, run.Interval(placed)[quarter].Root.X);
            AssertNear(0f, run.Interval(placed - 1)[quarter].Root.X);
            Assert.True(run.Interval(placed)[quarter].Visible);
            Assert.True(run.Interval(placed)[quarter].HasVisibility);
        }
    }

    [Theory]
    [InlineData(ClockMode.Deferred, true)]
    [InlineData(ClockMode.Deferred, false)]
    [InlineData(ClockMode.Synchronous, true)]
    [InlineData(ClockMode.Synchronous, false)]
    public void VisibilityAndValuesChangedAtAnUncompensatedPlacement_AreDrawnByStep(ClockMode mode, bool beforeTheGesture)
    {
        // MoveBy plays Walk on its step: since ADR-0382 the whole body is cut, its visibility and values with it, from the
        // start of the interval. The case without a change of animation is the test below.
        Run run = Play(mode, "MoveBy", change: beforeTheGesture ? ChangeAt.BeforeTheGesture : ChangeAt.AfterTheGesture);
        int placed = run.PlacementStep;
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample sample = run.Interval(placed)[quarter];
            Assert.True(sample.HasVisibility);
            Assert.False(sample.Visible);
            Assert.True(sample.HasValues);
            Assert.Equal(0.5f, sample.Opacity);
            Assert.Equal(0.25f, sample.TintAmount);
            AssertNear(3f, sample.Root.X);
        }
    }

    [Theory]
    [InlineData(ClockMode.Deferred, true)]
    [InlineData(ClockMode.Deferred, false)]
    [InlineData(ClockMode.Synchronous, true)]
    [InlineData(ClockMode.Synchronous, false)]
    public void VisibilityAndValuesChangedAtAnUncompensatedPlacementWithoutAChangeOfAnimation_AreDrawnByStep(ClockMode mode, bool beforeTheGesture)
    {
        Run run = Play(mode, "MoveBy", change: beforeTheGesture ? ChangeAt.BeforeTheGesture : ChangeAt.AfterTheGesture, clipGoesOn: true);
        int placed = run.PlacementStep;

        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample sample = run.Interval(placed)[quarter];
            bool last = quarter == 4;

            // The reset of the root draws its logic visibility until the next step: a change made before the gesture is
            // drawn at once, one made after it at the end of the interval (O5 of the plan, kept as it is).
            Assert.True(sample.HasVisibility);
            Assert.Equal(!beforeTheGesture && !last, sample.Visible);

            // The values are captured with the pose, which the root cut does not touch: drawn by step.
            Assert.True(sample.HasValues);
            Assert.Equal(last ? 0.5f : 1f, sample.Opacity);
            Assert.Equal(last ? 0.25f : 0f, sample.TintAmount);
            AssertNear(3f, sample.Root.X);
        }
    }

    public static TheoryData<ClockMode, string, bool> CompensatedPlacements
    {
        get
        {
            var data = new TheoryData<ClockMode, string, bool>();
            foreach (ClockMode mode in new[] { ClockMode.Deferred, ClockMode.Synchronous })
            {
                foreach (string placement in new[] { "MoveBy", "FaceEntity", "TurnBy", "RestorePosition", "MoveRelative" })
                {
                    data.Add(mode, placement, false);
                }

                data.Add(mode, "MoveBy", true);
            }

            return data;
        }
    }

    // ADR-0379: the clip played on the step of the placement compensates it, before or after the gesture in the step: the
    // body is drawn at the pose of the step, under the new root, over the whole interval, where it was drawn before.
    [Theory]
    [MemberData(nameof(CompensatedPlacements))]
    public void ACompensatedPlacement_DrawsTheBodyWhereItWasOverTheWholeInterval(ClockMode mode, string placement, bool clipFirst)
    {
        Run run = Play(mode, placement, afterClip: CompensatingClip(placement), clipFirst: clipFirst);
        int placed = run.PlacementStep;
        Assert.True(placed > 1, $"{placement}: placed at step {placed}.");

        AssertCut(run, placed);
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void AMeshThatIsNotTheRoot_IsCutWithItsRoot(ClockMode mode)
    {
        Run run = Play(mode, "MoveBy", afterClip: "Back", meshAsChild: true);

        AssertCut(run, run.PlacementStep);
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void ATraceWithACompensatedPlacement_IsTheSameWithAndWithoutTheClock(ClockMode mode)
    {
        Run plain = Play(ClockMode.None, "MoveBy", afterClip: "Back");
        Run drawn = Play(mode, "MoveBy", afterClip: "Back");

        Assert.Equal(plain.Trace, drawn.Trace);
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void AResetBeforeACompensatedPlacement_NeverDrawsTheNewRootWithTheOldSkeleton(ClockMode mode)
    {
        Run run = Play(mode, "MoveBy", afterClip: "Back", resetFirst: true);
        int placed = run.PlacementStep;

        // Both modes draw the pose of the step (the clip's key, -3) under the new root (3) over the whole interval: the
        // synchronous reset captures the old pose and the placement is then cut; the deferred reset takes the key itself.
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample sample = run.Interval(placed)[quarter];
            AssertNear(3f, sample.Root.X);
            AssertNear(-3f, sample.ModelJoint.X);
            AssertNear(0f, sample.Joint.X);
        }
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void TwoEntitiesPlacedOnTheSameStep_AreEachJudgedByTheirOwnPose(ClockMode mode)
    {
        var world = new World();
        Entity first = AddActor(world, "First");
        Entity second = AddActor(world, "Second");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        RenderInterpolationClock clock = mode == ClockMode.Deferred
            ? new RenderInterpolationClock(StepSeconds)
            : world.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds, captureSkinnedPosesSynchronously: true);
        director.RenderInterpolationClock = clock;
        var asset = new CutsceneAsset
        {
            Name = "Two",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new PlayClipCutsceneActionData { EntityName = "$first", Clip = "Idle", Loop = true, Wait = PlayClipWait.None },
                    new PlayClipCutsceneActionData { EntityName = "$second", Clip = "Idle", Loop = true, Wait = PlayClipWait.None },
                    new WaitCutsceneActionData { Seconds = 2f / Rate },
                    new MoveByCutsceneActionData { EntityName = "$first", Offset = new Vector3(3f, 0f, 0f) },
                    new MoveByCutsceneActionData { EntityName = "$second", Offset = new Vector3(3f, 0f, 0f) },
                    new PlayClipCutsceneActionData { EntityName = "$first", Clip = "Back", Loop = true, Wait = PlayClipWait.None },
                    new PlayClipCutsceneActionData { EntityName = "$second", Clip = "Walk", Wait = PlayClipWait.None },
                    new WaitCutsceneActionData { Seconds = 2f / Rate },
                },
            },
        };
        asset.Roles.Add("first");
        asset.Roles.Add("second");
        director.Play(asset, new Dictionary<string, Entity> { ["first"] = first, ["second"] = second });

        var firstMesh = (SkinnedMeshComponent)first.RootComponent;
        var secondMesh = (SkinnedMeshComponent)second.RootComponent;
        bool placed = false;
        for (int step = 0; step < 8 && !placed; step++)
        {
            director.Step();
            clock.Commit();
            placed = first.RootComponent!.Position.X > 2f;
            for (int quarter = 0; quarter <= 4 && placed; quarter++)
            {
                float alpha = quarter * 0.25f;
                AssertNear(0f, Draw(clock, first, firstMesh).Joint.X);

                // Walk is a change of animation: since ADR-0382 the body is cut whole, at key 0 of Walk (1) under the new
                // root; before it, the joint went from Idle (0) to 1. The case without a change is the test below.
                AssertNear(4f, Draw(clock, second, secondMesh).Joint.X);
                clock.Advance(StepSeconds / 4d);
            }

            if (!placed)
            {
                // Drawn every step, as a host does: a deferred pose is read at its first drawing.
                Draw(clock, first, firstMesh);
                Draw(clock, second, secondMesh);
                clock.Advance(StepSeconds);
            }
        }

        Assert.True(placed);
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void TwoEntitiesPlacedOnTheSameStepWithoutAChangeOfAnimationForOne_AreEachJudgedByTheirOwnPose(ClockMode mode)
    {
        var world = new World();
        Entity first = AddActor(world, "First");
        Entity second = AddActor(world, "Second");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        RenderInterpolationClock clock = mode == ClockMode.Deferred
            ? new RenderInterpolationClock(StepSeconds)
            : world.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds, captureSkinnedPosesSynchronously: true);
        director.RenderInterpolationClock = clock;
        var asset = new CutsceneAsset
        {
            Name = "Two",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new PlayClipCutsceneActionData { EntityName = "$first", Clip = "Idle", Loop = true, Wait = PlayClipWait.None },
                    new PlayClipCutsceneActionData { EntityName = "$second", Clip = "Walk", Wait = PlayClipWait.None },
                    new WaitCutsceneActionData { Seconds = 2f / Rate },
                    new MoveByCutsceneActionData { EntityName = "$first", Offset = new Vector3(3f, 0f, 0f) },
                    new MoveByCutsceneActionData { EntityName = "$second", Offset = new Vector3(3f, 0f, 0f) },
                    new PlayClipCutsceneActionData { EntityName = "$first", Clip = "Back", Loop = true, Wait = PlayClipWait.None },
                    new WaitCutsceneActionData { Seconds = 2f / Rate },
                },
            },
        };
        asset.Roles.Add("first");
        asset.Roles.Add("second");
        director.Play(asset, new Dictionary<string, Entity> { ["first"] = first, ["second"] = second });

        var firstMesh = (SkinnedMeshComponent)first.RootComponent;
        var secondMesh = (SkinnedMeshComponent)second.RootComponent;
        bool placed = false;
        Vector3 secondBefore = Vector3.Zero;
        for (int step = 0; step < 8 && !placed; step++)
        {
            director.Step();
            clock.Commit();
            placed = first.RootComponent!.Position.X > 2f;
            if (!placed)
            {
                // Drawn at the start and the end of the interval: the end is what the placement starts from.
                Draw(clock, first, firstMesh);
                Draw(clock, second, secondMesh);
                clock.Advance(StepSeconds);
                Draw(clock, first, firstMesh);
                secondBefore = Draw(clock, second, secondMesh).ModelJoint;
                continue;
            }

            // The first is compensated by Back and cut; the second goes on with Walk, its root cut alone: its skeleton goes
            // from the key drawn before to the key of the step, under the new root.
            var secondSamples = new Sample[5];
            for (int quarter = 0; quarter <= 4; quarter++)
            {
                AssertNear(0f, Draw(clock, first, firstMesh).Joint.X);
                secondSamples[quarter] = Draw(clock, second, secondMesh);
                clock.Advance(StepSeconds / 4d);
            }

            Assert.True(Vector3.Distance(secondBefore, secondSamples[4].ModelJoint) > 0.1f);
            for (int quarter = 0; quarter <= 4; quarter++)
            {
                AssertNear(3f, secondSamples[quarter].Root.X);
                AssertNear(Vector3.Lerp(secondBefore, secondSamples[4].ModelJoint, quarter * 0.25f), secondSamples[quarter].ModelJoint);
            }
        }

        Assert.True(placed);
    }

    // The clip that compensates each placement of the sequence (see CreateSkinnedMesh).
    private static string CompensatingClip(string placement) => placement switch
    {
        "FaceEntity" => "FaceBack",
        "TurnBy" => "TurnBack",
        "RestorePosition" => "Forth",
        "MoveRelative" => "BackFar",
        _ => "Back",
    };

    // Cut: the root at its new place and the skeleton at the pose of the step over the whole interval, so that the body is
    // drawn where it was drawn at the end of the interval before.
    private static void AssertCut(Run run, int placed)
    {
        Sample[] before = run.Interval(placed - 1);
        Sample[] interval = run.Interval(placed);
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample sample = interval[quarter];
            AssertNear(run.LogicRoots[placed].Position, sample.Root);
            AssertSameRotation(run.LogicRoots[placed].Orientation, sample.Orientation);
            AssertNear(interval[4].ModelJoint, sample.ModelJoint);
            AssertNear(interval[4].ModelTip, sample.ModelTip);
            AssertNear(before[4].Joint, sample.Joint);
            AssertNear(before[4].Tip, sample.Tip);
        }
    }

    // ADR-0379 with ADR-0378: the visibility and the material values of a body cut with its root are drawn with it.
    [Theory]
    [InlineData(ClockMode.Deferred, true)]
    [InlineData(ClockMode.Deferred, false)]
    [InlineData(ClockMode.Synchronous, true)]
    [InlineData(ClockMode.Synchronous, false)]
    public void VisibilityAndValuesChangedAtACompensatedPlacement_AreDrawnWithTheBodyFromTheStart(ClockMode mode, bool beforeTheGesture)
    {
        Run run = Play(mode, "MoveBy", change: beforeTheGesture ? ChangeAt.BeforeTheGesture : ChangeAt.AfterTheGesture, afterClip: "Back");
        int placed = run.PlacementStep;

        // Read in the order of Draw: the visibility before the values and the pose.
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample sample = run.Interval(placed)[quarter];
            Assert.True(sample.HasVisibility);
            Assert.False(sample.Visible);
            Assert.True(sample.HasValues);
            Assert.Equal(0.5f, sample.Opacity);
            Assert.Equal(0.25f, sample.TintAmount);
            AssertNear(0f, sample.Joint.X);
        }
    }

    [Theory]
    [InlineData(ClockMode.Deferred, false)]
    [InlineData(ClockMode.Deferred, true)]
    [InlineData(ClockMode.Synchronous, false)]
    [InlineData(ClockMode.Synchronous, true)]
    public void TheVisibilityCut_DoesNotDependOnTheOrderOfTheTargetsOfTheClock(ClockMode mode, bool poseFirst)
    {
        (Entity actor, SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreateClockActor(mode, poseFirst);

        mesh.Position = new Vector3(3f, 0f, 0f);
        mesh.NotePlacement();
        mesh.ResetTransformInterpolation();
        actor.IsVisible = false;
        mesh.PlayAnimation("Back", true);
        clock.Commit();

        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample sample = Draw(clock, actor, mesh);
            Assert.False(sample.Visible, $"Drawn visible at alpha {clock.Alpha}.");
            AssertNear(0f, sample.Joint.X);
            clock.Advance(StepSeconds / 4d);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACutOfAStepNeverDrawn_DoesNotCutTheVisibilityOfTheNextStep(bool poseFirst)
    {
        // Deferred, two commits without a drawing between them: the placement of the first is judged when the second is
        // committed, and its cut is ignored by the visibility of the second.
        (Entity actor, SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreateClockActor(ClockMode.Deferred, poseFirst);

        mesh.Position = new Vector3(3f, 0f, 0f);
        mesh.NotePlacement();
        mesh.ResetTransformInterpolation();
        actor.IsVisible = false;
        mesh.PlayAnimation("Back", true);
        clock.Commit();
        clock.Advance(StepSeconds);
        actor.IsVisible = true;
        clock.Commit();

        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample sample = Draw(clock, actor, mesh);
            Assert.Equal(quarter == 4, sample.Visible);
            clock.Advance(StepSeconds / 4d);
        }
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void TwoMeshesOfAnEntity_AreCutEachByItsPose_AndTheVisibilityWithTheOneCut(ClockMode mode)
    {
        var root = new TestSceneComponent();
        var cut = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        var kept = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        root.AddChildComponent(cut);
        root.AddChildComponent(kept);
        var actor = new Entity { Name = "Actor", RootComponent = root };
        new World().Entities.Add(actor);
        cut.PlayAnimation("Idle", true);
        kept.PlayAnimation("Idle", true);
        RenderInterpolationClock clock = CreateClock(mode);
        root.AttachRenderInterpolation(clock);
        cut.Update(0f);
        kept.Update(0f);
        clock.Commit();
        Draw(clock, actor, cut);
        Draw(clock, actor, kept);
        clock.Advance(StepSeconds);

        root.Position = new Vector3(3f, 0f, 0f);
        root.NotePlacement();
        root.ResetTransformInterpolation();
        actor.IsVisible = false;
        cut.Opacity = 0.5f;
        kept.Opacity = 0.5f;
        cut.PlayAnimation("Back", true);
        kept.PlayAnimation("Walk", false);
        clock.Commit();

        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample kept1 = Draw(clock, actor, kept);
            Sample cut1 = Draw(clock, actor, cut);
            Assert.False(kept1.Visible);

            // Walk is a change of animation: since ADR-0382 this mesh is cut whole too, its values with it (before it, they
            // were drawn by step). A mesh without a change on the step is in ManualClockPlacementClipCutTests.
            Assert.Equal(0.5f, kept1.Opacity);
            Assert.Equal(0.5f, cut1.Opacity);
            clock.Advance(StepSeconds / 4d);
        }
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void CutsOfTheVisibility_AllocateNothing(ClockMode mode)
    {
        (Entity actor, SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreateClockActor(mode, poseFirst: false);

        PlaceManySteps();
        long before = AllocationWindow.Start();
        PlaceManySteps();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void PlaceManySteps()
        {
            for (int step = 0; step < 100; step++)
            {
                mesh.Position = new Vector3((step % 2) * 3f, 0f, 0f);
                mesh.NotePlacement();
                mesh.ResetTransformInterpolation();
                actor.IsVisible = step % 3 != 0;
                clock.Advance(StepSeconds);
                clock.Commit();
                clock.OpenRenderScope();
                mesh.TryGetDrawnVisibility(out _);
                mesh.TryGetDrawnJoint(0, out _);
                clock.CloseRenderScope();
            }
        }
    }

    private static RenderInterpolationClock CreateClock(ClockMode mode) => mode == ClockMode.Synchronous
        ? new RenderInterpolationClock(StepSeconds, captureSkinnedPosesSynchronously: true)
        : new RenderInterpolationClock(StepSeconds);

    // An actor in Idle on a clock, committed and drawn at the end of its interval. With poseFirst, the visibility of the root
    // is captured after the pose in each commit, as after a detachment and a new attachment of the root.
    private static (Entity Actor, SkinnedMeshComponent Mesh, RenderInterpolationClock Clock) CreateClockActor(ClockMode mode, bool poseFirst)
    {
        Entity actor = AddActor(new World(), "Actor");
        var mesh = (SkinnedMeshComponent)actor.RootComponent;
        mesh.PlayAnimation("Idle", true);
        RenderInterpolationClock clock = CreateClock(mode);
        mesh.AttachRenderInterpolation(clock);
        mesh.Update(0f);
        if (poseFirst)
        {
            var state = (IRenderInterpolated)typeof(SceneComponent).GetField("_visibilityRenderState", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(mesh);
            clock.Detach(state);
            clock.Attach(state);
        }

        clock.Commit();
        Draw(clock, actor, mesh);
        clock.Advance(StepSeconds);
        Draw(clock, actor, mesh);
        return (actor, mesh, clock);
    }

    internal enum ChangeAt
    {
        Never,
        BeforeTheGesture,
        AfterTheGesture,
    }

    internal readonly record struct LogicRoot(Vector3 Position, Quaternion Orientation, Vector3 Scale)
    {
        public Matrix Matrix => Matrix.CreateScale(Scale) * Matrix.CreateFromQuaternion(Orientation) * Matrix.CreateTranslation(Position);
    }

    internal readonly record struct Sample(
        Vector3 Root, Quaternion Orientation, Vector3 ModelJoint, Vector3 ModelTip, Vector3 Joint, Vector3 Tip,
        bool HasVisibility, bool Visible, bool HasValues, float Opacity, float TintAmount);

    internal sealed class Run
    {
        public List<string> Trace { get; } = new();

        public List<LogicRoot> LogicRoots { get; } = new();

        public List<Sample[]> Samples { get; } = new();

        public SceneComponent Root { get; set; }

        public int PlacementStep { get; set; } = -1;

        public Sample[] Interval(int step) => Samples[step];
    }

    // Plays the placement, a step per frame: each step is committed, then drawn at alpha 0, 1/4, 1/2, 3/4 and 1 of its interval.
    internal static Run Play(ClockMode mode, string placement, bool withSkeleton = true, ChangeAt change = ChangeAt.Never,
        string afterClip = null, bool clipFirst = false, bool resetFirst = false, bool meshAsChild = false, bool clipGoesOn = false)
    {
        var world = new World();
        Entity actor = withSkeleton ? AddActor(world, "Actor", meshAsChild) : AddEntity(world, "Actor", Vector3.Zero);
        AddEntity(world, "Target", new Vector3(10f, 0f, 0f));
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        RenderInterpolationClock clock = mode switch
        {
            ClockMode.Deferred => new RenderInterpolationClock(StepSeconds),
            ClockMode.Synchronous => world.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds, captureSkinnedPosesSynchronously: true),
            _ => null,
        };
        if (clock != null)
        {
            director.RenderInterpolationClock = clock;
        }

        var run = new Run { Root = actor.RootComponent };
        var mesh = actor.RootComponent as SkinnedMeshComponent ?? (actor.RootComponent!.Children.Count > 0 ? actor.RootComponent.Children[0] as SkinnedMeshComponent : null);
        int step = 0;
        if (mesh != null)
        {
            mesh.AnimationEventTriggered += e => run.Trace.Add($"{e.EventName}@{step}");
            mesh.AnimationFinished += _ => run.Trace.Add($"finished@{step}");
        }

        director.ActionEnded += (in CutsceneActionNotification n) => run.Trace.Add($"ended:{n.Action.Type}@{step}");
        director.EventRaised += (in CutsceneEventNotification n) =>
        {
            if (n.Name == "reset")
            {
                actor.RootComponent!.ResetInterpolation();
                return;
            }

            actor.IsVisible = false;
            if (mesh != null)
            {
                mesh.Opacity = 0.5f;
                mesh.TintAmount = 0.25f;
            }
        };

        var asset = new CutsceneAsset { Name = placement, RootAction = CreateSequence(placement, withSkeleton, change, afterClip, clipFirst, resetFirst, clipGoesOn) };
        asset.Roles.Add("actor");
        director.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });

        for (step = 0; step < 24 && director.IsPlaying; step++)
        {
            Vector3 before = actor.RootComponent!.Position;
            Quaternion beforeOrientation = actor.RootComponent.Orientation;
            director.Step();
            var root = new LogicRoot(actor.RootComponent.Position, actor.RootComponent.Orientation, actor.RootComponent.Scale);
            run.LogicRoots.Add(root);
            run.Trace.Add($"{step}:{root.Position}:{root.Orientation}:{(mesh != null ? MathF.Round(mesh.AnimationTimeSeconds * Rate, 3) : 0f)}");
            if (run.PlacementStep < 0 && step > 0 && (Vector3.Distance(before, root.Position) > 2f || Quaternion.Dot(beforeOrientation, root.Orientation) < 0.99f))
            {
                run.PlacementStep = step;
            }

            var samples = new Sample[5];
            clock?.Commit();
            for (int quarter = 0; quarter <= 4; quarter++)
            {
                samples[quarter] = Draw(clock, actor, mesh);
                if (quarter < 4)
                {
                    clock?.Advance(StepSeconds / 4d);
                }
            }

            run.Samples.Add(samples);
        }

        Assert.False(director.IsPlaying);
        return run;
    }

    // Idle, a few steps, then the placement of no duration followed by a clip on the same step, then a few steps. With
    // clipGoesOn, Walk from the start and no clip on the step of the placement, as for SameClip.
    private static SequenceCutsceneActionData CreateSequence(string placement, bool withSkeleton, ChangeAt change,
        string afterClip = null, bool clipFirst = false, bool resetFirst = false, bool clipGoesOn = false)
    {
        var sequence = new SequenceCutsceneActionData();
        bool walkGoesOn = placement == "SameClip" || clipGoesOn;
        if (withSkeleton)
        {
            sequence.Actions.Add(new PlayClipCutsceneActionData { EntityName = "$actor", Clip = walkGoesOn ? "Walk" : "Idle", Loop = !walkGoesOn, Wait = PlayClipWait.None });
        }

        // A gesture of some steps first, which attaches the entity to the clock: a slow turn of 15 degrees a step that the
        // zero-duration gesture goes back from, or a wait in place.
        bool restore = placement == "RestoreTransform";
        bool restorePosition = placement == "RestorePosition";
        sequence.Actions.Add(new MoveByCutsceneActionData
        {
            EntityName = "$actor",
            Offset = restorePosition ? new Vector3(3f, 0f, 0f) : Vector3.Zero,
            TurnDegrees = restore ? 90f : 0f,
            Seconds = (restore || restorePosition ? 6f : 2f) / Rate,
        });

        if (restorePosition)
        {
            // The move ends with its exact value on a step of its own, before the step of the placement.
            sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 1f / Rate });
        }

        if (resetFirst)
        {
            sequence.Actions.Add(new EventCutsceneActionData { Name = "reset" });
        }

        PlayClipCutsceneActionData compensating = afterClip != null
            ? new PlayClipCutsceneActionData { EntityName = "$actor", Clip = afterClip, Loop = true, Wait = PlayClipWait.None }
            : null;
        if (clipFirst && compensating != null)
        {
            sequence.Actions.Add(compensating);
        }

        if (change == ChangeAt.BeforeTheGesture)
        {
            sequence.Actions.Add(new EventCutsceneActionData { Name = "change" });
        }

        sequence.Actions.Add(placement switch
        {
            "FaceEntity" => new FaceEntityCutsceneActionData { EntityName = "$actor", TowardName = "Target" },
            "TurnBy" => new MoveByCutsceneActionData { EntityName = "$actor", TurnDegrees = 120f },
            "RestoreTransform" => new RestoreTransformCutsceneActionData { EntityName = "$actor", Position = false },
            "RestorePosition" => new RestoreTransformCutsceneActionData { EntityName = "$actor", Rotation = false },
            "MoveRelative" => new MoveRelativeCutsceneActionData { EntityName = "$actor", TowardName = "Target", StopDistance = 4f },
            _ => new MoveByCutsceneActionData { EntityName = "$actor", Offset = new Vector3(3f, 0f, 0f) },
        });

        if (change == ChangeAt.AfterTheGesture)
        {
            sequence.Actions.Add(new EventCutsceneActionData { Name = "change" });
        }

        if (compensating != null)
        {
            if (!clipFirst)
            {
                sequence.Actions.Add(compensating);
            }
        }
        else if (withSkeleton && !walkGoesOn)
        {
            sequence.Actions.Add(new PlayClipCutsceneActionData { EntityName = "$actor", Clip = placement == "MoveBy" ? "Walk" : "Idle", Loop = placement != "MoveBy", Wait = PlayClipWait.None });
        }

        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 3f / Rate });
        return sequence;
    }

    internal static Sample Draw(RenderInterpolationClock clock, Entity actor, SkinnedMeshComponent mesh)
    {
        clock?.OpenRenderScope();
        try
        {
            SceneComponent root = actor.RootComponent!;
            bool hasVisibility = root.TryGetDrawnVisibility(out bool visible);
            SkinnedMaterialValues values = default;
            bool hasValues = mesh != null && GetRenderPose(mesh)?.TryGetDrawnMaterialValues(out values) == true;
            Vector3 modelJoint = Vector3.Zero;
            Vector3 modelTip = Vector3.Zero;
            Matrix world = ((SceneComponent)mesh ?? root).WorldMatrixWithScale;
            if (mesh != null)
            {
                Assert.True(mesh.TryGetDrawnJoint(0, out Matrix joint));
                Assert.True(mesh.TryGetDrawnJoint(1, out Matrix tip));
                modelJoint = joint.Translation;
                modelTip = tip.Translation;
            }

            return new Sample(
                root.Position, root.Orientation, modelJoint, modelTip,
                Vector3.Transform(modelJoint, world), Vector3.Transform(modelTip, world),
                hasVisibility, hasVisibility ? visible : actor.IsVisible, hasValues, hasValues ? values.Opacity : 1f, hasValues ? values.TintAmount : 0f);
        }
        finally
        {
            clock?.CloseRenderScope();
        }
    }

    internal static SkinnedMeshRenderPose GetRenderPose(SkinnedMeshComponent component)
    {
        var field = typeof(SkinnedMeshComponent).GetField("_renderPose", BindingFlags.Instance | BindingFlags.NonPublic);
        return (SkinnedMeshRenderPose)field!.GetValue(component);
    }

    private static void AssertNear(float expected, float actual)
    {
        Assert.InRange(MathF.Abs(expected - actual), 0f, Tolerance);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) <= Tolerance, $"{actual} drawn, {expected} expected.");
    }

    private static void AssertSameRotation(Quaternion expected, Quaternion actual)
    {
        Assert.True(MathF.Abs(Quaternion.Dot(expected, actual)) > 0.99999f, $"{actual} drawn, {expected} expected.");
    }

    private static Entity AddEntity(World world, string name, Vector3 position)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        entity.RootComponent.Position = position;
        world.Entities.Add(entity);
        return entity;
    }

    internal static Entity AddActor(World world, string name, bool meshAsChild = false)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        Entity entity;
        if (meshAsChild)
        {
            // Off the root, so that the mesh is not drawn in the space of the root.
            var root = new TestSceneComponent();
            mesh.LocalPosition = new Vector3(0.5f, 0f, -0.25f);
            root.AddChildComponent(mesh);
            entity = new Entity { Name = name, RootComponent = root };
        }
        else
        {
            entity = new Entity { Name = name, RootComponent = mesh };
        }

        world.Entities.Add(entity);
        return entity;
    }

    // A root joint and a tip one unit in front of it on z.
    internal static SkinnedMesh CreateSkinnedMesh()
    {
        var tipBind = new Vector3(0f, 0f, 1f);
        var riggedModel = new RiggedModel();
        var rootNode = new RiggedModel.RiggedModelNode
        {
            Name = "Root",
            IsTheRootNode = true,
            IsThisARealBone = true,
            BoneShaderFinalTransformIndex = 0,
            BindLocalTransformMg = Matrix.Identity,
            LocalTransformMg = Matrix.Identity,
            CombinedTransformMg = Matrix.Identity,
            OffsetMatrixMg = Matrix.Identity,
        };
        var tipNode = new RiggedModel.RiggedModelNode
        {
            Name = "Tip",
            Parent = rootNode,
            IsThisARealBone = true,
            BoneShaderFinalTransformIndex = 1,
            BindLocalTransformMg = Matrix.CreateTranslation(tipBind),
            OffsetMatrixMg = Matrix.CreateTranslation(-tipBind),
        };
        rootNode.Children.Add(tipNode);
        riggedModel.RootNodeOfTree = rootNode;
        riggedModel.FirstRealBoneInTree = rootNode;
        riggedModel.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        riggedModel.FlatListToAllNodes.Add(rootNode);
        riggedModel.FlatListToAllNodes.Add(tipNode);
        riggedModel.FlatListToBoneNodes.Add(rootNode);
        riggedModel.FlatListToBoneNodes.Add(tipNode);
        riggedModel.NumberOfBonesInUse = 2;
        riggedModel.NumberOfNodesInUse = 2;
        var skeleton = new SkeletonDefinition([
            new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
            new SkeletonJointDefinition("Tip", 0, new BoneTransform(tipBind, Quaternion.Identity, Vector3.One), tipNode.OffsetMatrixMg, 1),
        ]);
        riggedModel.OverrideRuntimeAnimationAssets(skeleton, [
            CreateClip(skeleton, "Idle", 1f, Vector3.Zero, Vector3.Zero),
            CreateClip(skeleton, "Walk", 10f / Rate, new Vector3(1f, 0f, 0f), new Vector3(9f, 0f, 0f)),

            // Clips that compensate the placements of the sequence: the root joint moves or turns back on all its keys.
            CreateClip(skeleton, "Back", 1f, new Vector3(-3f, 0f, 0f), new Vector3(-3f, 0f, 0f)),
            CreateClip(skeleton, "BackFar", 1f, new Vector3(-6f, 0f, 0f), new Vector3(-6f, 0f, 0f)),
            CreateClip(skeleton, "Forth", 1f, new Vector3(3f, 0f, 0f), new Vector3(3f, 0f, 0f)),
            CreateTurnClip(skeleton, "FaceBack", MathHelper.PiOver2),
            CreateTurnClip(skeleton, "TurnBack", -MathHelper.ToRadians(120f)),

            // A clip that compensates a move of 3 by less than half (cut, the body jumps by 1.65 of the 3): ADR-0382.
            CreateClip(skeleton, "HalfBack", 1f, new Vector3(-1.35f, 0f, 0f), new Vector3(-1.35f, 0f, 0f)),
        ]);

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }

    internal static AnimationClip CreateClip(SkeletonDefinition skeleton, string name, float duration, Vector3 from, Vector3 to)
    {
        return new AnimationClip(
            name,
            skeleton,
            [
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack([new AnimationKeyframe<Vector3>(0f, from), new AnimationKeyframe<Vector3>(duration, to)]),
                    null,
                    null),
            ],
            duration,
            new AnimationEventTrack([new AnimationEventKeyframe(3f / Rate, "hit")]));
    }

    // The root joint turned about the vertical axis on all its keys.
    private static AnimationClip CreateTurnClip(SkeletonDefinition skeleton, string name, float radians)
    {
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.Up, radians);
        return new AnimationClip(
            name,
            skeleton,
            [new JointAnimationTrack(0, null, new QuaternionAnimationTrack([new AnimationKeyframe<Quaternion>(0f, turn), new AnimationKeyframe<Quaternion>(1f, turn)]), null)],
            1f);
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
