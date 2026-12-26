using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Cutscenes.ManualClockPlacementCutTests;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// A gesture of no duration on a director drawn on a render clock, with or without a change of animation on its step (the
/// actor and clips of <see cref="ManualClockPlacementCutTests"/>; "HalfBack" moves the root joint back by 1.35, which
/// compensates a move of 3 by less than half). Each step is committed, then drawn at alpha 0, 1/4, 1/2, 3/4 and 1. After the
/// gesture, an event hides the entity and changes its opacity: drawn by step when only the root is cut, from the start of
/// the interval when the whole body is cut (ADR-0379 D4).
/// </summary>
public sealed class ManualClockPlacementClipCutTests
{
    private const int Rate = 15;
    private const double StepSeconds = 1d / Rate;
    private const float Tolerance = 1e-4f;
    private const int WalkIndex = 1;

    private static readonly string[] Gestures = ["MoveBy", "FaceEntity", "TurnBy", "RestoreTransform", "MoveRelative"];

    public static TheoryData<ClockMode, string> ModesAndGestures
    {
        get
        {
            var data = new TheoryData<ClockMode, string>();
            foreach (ClockMode mode in new[] { ClockMode.Deferred, ClockMode.Synchronous })
            {
                foreach (string gesture in Gestures)
                {
                    data.Add(mode, gesture);
                }
            }

            return data;
        }
    }

    public static TheoryData<ClockMode, string, string> ModesGesturesAndPlaybackChanges
    {
        get
        {
            var data = new TheoryData<ClockMode, string, string>();
            foreach (ClockMode mode in new[] { ClockMode.Deferred, ClockMode.Synchronous })
            {
                foreach (string gesture in Gestures)
                {
                    foreach (string change in new[] { "seek", "speed", "pause" })
                    {
                        data.Add(mode, gesture, change);
                    }
                }
            }

            return data;
        }
    }

    public static TheoryData<ClockMode> DrawnModes => new() { ClockMode.Deferred, ClockMode.Synchronous };

    // ---- Kept by ADR-0382 (D6): no change of animation on the step of the placement, or no placement. ----

    [Theory]
    [MemberData(nameof(ModesAndGestures))]
    public void AnUncompensatedPlacementWithTheClipGoingOn_CutsTheRootAlone(ClockMode mode, string gesture)
    {
        Run run = PlaySequence(mode, gesture, baseClip: "Walk", clipAtPlacement: null);

        AssertRootCut(run, run.PlacementStep, expectGlide: true);
    }

    [Theory]
    [MemberData(nameof(ModesGesturesAndPlaybackChanges))]
    public void AnUncompensatedPlacementWithASeekASpeedOrAPause_CutsTheRootAlone(ClockMode mode, string gesture, string playbackChange)
    {
        Run run = PlaySequence(mode, gesture, baseClip: "Walk", clipAtPlacement: null, playbackChange: playbackChange);

        AssertRootCut(run, run.PlacementStep, expectGlide: false);
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void AClipPlayedWithoutAPlacement_IsDrawnBetweenItsSteps(ClockMode mode)
    {
        Run run = PlaySequence(mode, gesture: null, baseClip: "Idle", clipAtPlacement: "Walk");

        AssertRootCut(run, run.PlacementStep, expectGlide: true);
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void AFaceEntityThatKeepsTheDirectionOfARestingRoot_KeepsTheSkeletonBlendedUnderAClip(ClockMode mode)
    {
        // O3 and R2 of the plan: the root at rest on the step before, the gesture writes the same orientation again.
        Run run = PlaySequence(mode, "FaceEntityAgain", baseClip: "Idle", clipAtPlacement: "Walk");

        AssertRootCut(run, run.PlacementStep, expectGlide: true);
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void TheEndOfACrossFadeAtAnUncompensatedPlacement_CutsTheRootAlone(ClockMode mode)
    {
        // A cross-fade of the host from Idle to Walk, advanced by the updates of the mesh, ends on the step of the placement:
        // the target becomes the current state, the same object.
        (Entity actor, SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreateActorOnClock(mode);
        mesh.CrossFadeToAnimation(WalkIndex, 2f / Rate, loop: true);
        Sample[] before = CommitAndDraw(clock, actor, mesh, () => mesh.Update((float)StepSeconds));
        Assert.True(GetRenderPose(mesh).Runtime.AnimationController.IsCrossFading);

        Sample[] interval = CommitAndDraw(clock, actor, mesh, () =>
        {
            mesh.Update((float)StepSeconds);
            Assert.False(GetRenderPose(mesh).Runtime.AnimationController.IsCrossFading);
            PlaceAndChange(actor, mesh);
        });

        AssertRootCutInterval(before, interval, new Vector3(3f, 0f, 0f), expectGlide: true);
    }

    // ---- Changed by ADR-0382 (D3): before it, the new root was drawn over the skeleton blended from the clip before (T0.1);
    // the whole body is now cut, as a drawing without interpolation shows it. ----

    [Theory]
    [InlineData(ClockMode.Deferred, false)]
    [InlineData(ClockMode.Deferred, true)]
    [InlineData(ClockMode.Synchronous, false)]
    [InlineData(ClockMode.Synchronous, true)]
    public void AMoveWithAClipThatCompensatesLessThanHalf_IsCutWhole(ClockMode mode, bool clipFirst)
    {
        // The root jumps by 3 and the clip moves the root joint back by 1.35 (0.55 of the jump left when cut): the body is
        // drawn at 1.65 from the start of the interval, where the root alone drew it at 3 then glided to 1.65.
        Run run = PlaySequence(mode, "MoveBy", baseClip: "Idle", clipAtPlacement: "HalfBack", clipFirst: clipFirst);

        AssertWholeCut(run, run.PlacementStep);
        AssertNear(new Vector3(1.65f, 0f, 0f), run.Interval(run.PlacementStep)[0].Joint);
        AssertNear(new Vector3(1.65f, 0f, 0f), run.Interval(run.PlacementStep)[4].Joint);
    }

    [Theory]
    [MemberData(nameof(ModesAndGestures))]
    public void APlacementWithAnotherClip_IsCutWhole(ClockMode mode, string gesture)
    {
        Run run = PlaySequence(mode, gesture, baseClip: "Idle", clipAtPlacement: "Walk");

        AssertWholeCut(run, run.PlacementStep);
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void AMoveWithTheSameClipPlayedAgain_IsCutWhole(ClockMode mode)
    {
        // A new state of the same clip (O2 of the plan): it starts again from its first key.
        Run run = PlaySequence(mode, "MoveBy", baseClip: "Walk", clipAtPlacement: "Walk");

        AssertWholeCut(run, run.PlacementStep);
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void AMoveWithACrossFadeOfTheHost_IsCutWhole(ClockMode mode)
    {
        // A PlayClip with a fade is refused on a game-driven clock (CutsceneDirector.GetWorldTimeReason): the cross-fade is
        // started by the host, from an event on the step of the placement. A new target: cut, at the logic pose of the step
        // (D5 of the plan).
        Run run = PlaySequence(mode, "MoveBy", baseClip: "Idle", clipAtPlacement: null, playbackChange: "crossfade");

        AssertWholeCut(run, run.PlacementStep);
    }

    [Fact]
    public void ADeferredCatchUpWithAPlacementAndAClipInTheSecondStep_IsCutWhole()
    {
        // Two commits without a drawing between them, the placement and Walk in the second: the first step is flushed by the
        // second commit, at the pose of the moment (Walk at half a step, 1.4), and the change of clip belongs to the second,
        // read at its commit (D2 of the plan). Before ADR-0382, the skeleton glided from 1.4 to key 0 of Walk (1).
        int placed = PlaySequence(ClockMode.Deferred, "MoveBy", baseClip: "Idle", clipAtPlacement: "Walk").PlacementStep;
        Run run = PlaySequence(ClockMode.Deferred, "MoveBy", baseClip: "Idle", clipAtPlacement: "Walk", skipDrawStep: placed - 1);

        Assert.Equal(placed, run.PlacementStep);
        Sample[] interval = run.Interval(placed);
        AssertNear(new Vector3(1f, 0f, 0f), interval[0].ModelJoint);
        AssertWholeCutInterval(interval, run.LogicRoots[placed].Position);
    }

    [Theory]
    [InlineData(ClockMode.Deferred, false)]
    [InlineData(ClockMode.Deferred, true)]
    [InlineData(ClockMode.Synchronous, false)]
    [InlineData(ClockMode.Synchronous, true)]
    public void AGraphOrAStopOnTheStepOfAPlacement_IsCutWhole(ClockMode mode, bool stop)
    {
        (Entity actor, SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreateActorOnClock(mode);
        AnimationClip walk = FindClip(mesh, "Walk");

        Sample[] interval = CommitAndDraw(clock, actor, mesh, () =>
        {
            PlaceAndChange(actor, mesh);
            if (stop)
            {
                mesh.StopAnimation();
            }
            else
            {
                mesh.PlayAnimationGraph(new AnimationClipNode(walk));
            }
        });

        AssertWholeCutInterval(interval, new Vector3(3f, 0f, 0f));
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void TwoMeshesOfAnEntity_OnlyTheOneWhoseAnimationChangedIsCut_AndTheVisibilityWithIt(ClockMode mode)
    {
        var root = new TestSceneComponent();
        var changed = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        var kept = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        root.AddChildComponent(changed);
        root.AddChildComponent(kept);
        var actor = new Entity { Name = "Actor", RootComponent = root };
        new World().Entities.Add(actor);
        changed.PlayAnimation("Idle", true);
        kept.PlayAnimation("Walk", true);
        RenderInterpolationClock clock = mode == ClockMode.Synchronous
            ? new RenderInterpolationClock(StepSeconds, captureSkinnedPosesSynchronously: true)
            : new RenderInterpolationClock(StepSeconds);
        root.AttachRenderInterpolation(clock);
        changed.Update(0f);
        kept.Update(0f);
        clock.Commit();
        Draw(clock, actor, changed);
        Draw(clock, actor, kept);
        clock.Advance(StepSeconds);

        // Neither compensates the move: the changed mesh is cut by its new clip, the other keeps its root cut alone.
        root.Position = new Vector3(3f, 0f, 0f);
        root.NotePlacement();
        root.ResetTransformInterpolation();
        actor.IsVisible = false;
        changed.Opacity = 0.5f;
        kept.Opacity = 0.5f;
        changed.PlayAnimation("Walk", true);
        kept.Update((float)StepSeconds);
        clock.Commit();

        Vector3 keptFrom = Vector3.Zero;
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample keptSample = Draw(clock, actor, kept);
            Sample changedSample = Draw(clock, actor, changed);
            Assert.False(keptSample.Visible);
            Assert.Equal(0.5f, changedSample.Opacity);
            Assert.Equal(quarter == 4 ? 0.5f : 1f, keptSample.Opacity);
            AssertNear(new Vector3(1f, 0f, 0f), changedSample.ModelJoint);
            if (quarter == 0)
            {
                keptFrom = keptSample.ModelJoint;
            }
            else if (quarter == 4)
            {
                Assert.True(Vector3.Distance(keptFrom, keptSample.ModelJoint) > 0.1f, "The kept mesh is cut.");
            }

            clock.Advance(StepSeconds / 4d);
        }
    }

    [Fact]
    public void AClipPlayedAfterTheCommitAndBeforeTheDrawing_IsSeenAtTheNextStep()
    {
        // R1 of the plan, deferred capture: the clip is played after the commit of the placement, before the first drawing.
        // The flush of the step reads its pose, but the change is read at the next commit: the placement is judged by
        // ADR-0379 (HalfBack leaves 0.55 of the jump: root alone, the skeleton glides from 0 to -1.35), and the next
        // placement, with no new clip, is cut whole.
        (Entity actor, SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreateActorOnClock(ClockMode.Deferred);
        Sample before = Draw(clock, actor, mesh);
        mesh.Position += new Vector3(3f, 0f, 0f);
        mesh.NotePlacement();
        mesh.ResetTransformInterpolation();
        clock.Commit();
        mesh.PlayAnimation("HalfBack", true);
        mesh.Update(0f);

        var first = new Sample[5];
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            first[quarter] = Draw(clock, actor, mesh);
            if (quarter < 4)
            {
                clock.Advance(StepSeconds / 4d);
            }
        }

        AssertNear(new Vector3(-1.35f, 0f, 0f), first[4].ModelJoint);
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            AssertNear(Vector3.Lerp(before.ModelJoint, first[4].ModelJoint, quarter * 0.25f), first[quarter].ModelJoint);
        }

        Sample[] second = CommitAndDraw(clock, actor, mesh, () => PlaceAndChange(actor, mesh));
        AssertWholeCutInterval(second, new Vector3(6f, 0f, 0f));
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void PlacementsThatChangeTheAnimation_AllocateNothing(ClockMode mode)
    {
        // R3 of the plan: Play allocates a state, so the animation changes by graphs built before the window.
        (Entity actor, SkinnedMeshComponent mesh, RenderInterpolationClock clock) = CreateActorOnClock(mode);
        var idle = new AnimationClipNode(FindClip(mesh, "Idle"));
        var walk = new AnimationClipNode(FindClip(mesh, "Walk"));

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
                mesh.PlayAnimationGraph(step % 2 == 0 ? walk : idle);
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

    // The root at its logic state of the step over the whole interval; the skeleton blended from the pose before (the end of
    // the interval before, or alpha 0 when that step was never drawn) to the pose of the step; the visibility and the values
    // changed after the gesture drawn by step.
    internal static void AssertRootCut(Run run, int placed, bool expectGlide)
    {
        Assert.True(placed > 1, $"Placed at step {placed}.");
        Sample[] interval = run.Interval(placed);
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            AssertSameRotation(run.LogicRoots[placed].Orientation, interval[quarter].Orientation);
        }

        AssertRootCutInterval(run.Interval(placed - 1), interval, run.LogicRoots[placed].Position, expectGlide);
    }

    // Without changesByStep, the visibility and the values are not checked: a step never drawn is flushed at the next commit
    // with the values of that instant.
    internal static void AssertRootCutInterval(Sample[] before, Sample[] interval, Vector3 root, bool expectGlide, bool changesByStep = true)
    {
        Vector3 from = before != null ? before[4].ModelJoint : interval[0].ModelJoint;
        Vector3 to = interval[4].ModelJoint;
        if (expectGlide)
        {
            Assert.True(Vector3.Distance(from, to) > 0.1f, $"The skeleton does not move ({from} to {to}).");
        }

        for (int quarter = 0; quarter <= 4; quarter++)
        {
            float alpha = quarter * 0.25f;
            Sample sample = interval[quarter];
            bool last = quarter == 4;
            AssertNear(root, sample.Root);
            AssertNear(Vector3.Lerp(from, to, alpha), sample.ModelJoint);
            if (!changesByStep)
            {
                continue;
            }

            Assert.True(sample.HasVisibility);
            Assert.Equal(!last, sample.Visible);
            Assert.True(sample.HasValues);
            Assert.Equal(last ? 0.5f : 1f, sample.Opacity);
        }
    }

    // The whole body cut (ADR-0379 D4): the root and the skeleton at the pose of the step, the visibility and the values
    // changed on the step, over the whole interval.
    internal static void AssertWholeCut(Run run, int placed)
    {
        Assert.True(placed > 1, $"Placed at step {placed}.");
        AssertWholeCutInterval(run.Interval(placed), run.LogicRoots[placed].Position);
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            AssertSameRotation(run.LogicRoots[placed].Orientation, run.Interval(placed)[quarter].Orientation);
        }
    }

    internal static void AssertWholeCutInterval(Sample[] interval, Vector3 root)
    {
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample sample = interval[quarter];
            AssertNear(root, sample.Root);
            AssertNear(interval[4].ModelJoint, sample.ModelJoint);
            AssertNear(interval[4].ModelTip, sample.ModelTip);
            Assert.True(sample.HasVisibility);
            Assert.False(sample.Visible);
            Assert.True(sample.HasValues);
            Assert.Equal(0.5f, sample.Opacity);
        }
    }

    // ---- Runs ----

    // Plays a base clip, a gesture of some steps that attaches the entity to the clock, then on one step the gesture of no
    // duration (none when gesture is null), the clip played on that step, the playback change and the change of visibility
    // and values, then a few steps. The step is the one of the "mark" event, raised just before the gesture.
    internal static Run PlaySequence(ClockMode mode, string gesture, string baseClip, string clipAtPlacement, bool clipFirst = false,
        string playbackChange = null, int skipDrawStep = -1)
    {
        var world = new World();
        Entity actor = AddActor(world, "Actor");
        var target = new Entity { Name = "Target", RootComponent = new TestSceneComponent() };
        target.RootComponent.Position = new Vector3(10f, 0f, 0f);
        world.Entities.Add(target);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        RenderInterpolationClock clock = mode == ClockMode.Deferred
            ? new RenderInterpolationClock(StepSeconds)
            : world.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds, captureSkinnedPosesSynchronously: true);
        director.RenderInterpolationClock = clock;

        var run = new Run { Root = actor.RootComponent };
        var mesh = (SkinnedMeshComponent)actor.RootComponent;
        int step = 0;
        director.EventRaised += (in CutsceneEventNotification n) =>
        {
            switch (n.Name)
            {
                case "mark":
                    run.PlacementStep = step;
                    break;
                case "change":
                    actor.IsVisible = false;
                    mesh.Opacity = 0.5f;
                    break;
                case "seek":
                    mesh.SeekAnimation(0.2f);
                    break;
                case "speed":
                    mesh.AnimationPlaybackSpeed = 2f;
                    break;
                case "pause":
                    mesh.PauseAnimation();
                    break;
                case "crossfade":
                    mesh.CrossFadeToAnimation(WalkIndex, 2f / Rate, loop: true);
                    break;
            }
        };

        var asset = new CutsceneAsset { Name = "Placement", RootAction = CreateSequence(gesture, baseClip, clipAtPlacement, clipFirst, playbackChange) };
        asset.Roles.Add("actor");
        director.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });

        for (step = 0; step < 32 && director.IsPlaying; step++)
        {
            director.Step();
            run.LogicRoots.Add(new LogicRoot(actor.RootComponent!.Position, actor.RootComponent.Orientation, actor.RootComponent.Scale));
            clock.Commit();
            if (step == skipDrawStep)
            {
                clock.Advance(StepSeconds);
                run.Samples.Add(null);
                continue;
            }

            var samples = new Sample[5];
            for (int quarter = 0; quarter <= 4; quarter++)
            {
                samples[quarter] = Draw(clock, actor, mesh);
                if (quarter < 4)
                {
                    clock.Advance(StepSeconds / 4d);
                }
            }

            run.Samples.Add(samples);
        }

        Assert.False(director.IsPlaying);
        return run;
    }

    private static SequenceCutsceneActionData CreateSequence(string gesture, string baseClip, string clipAtPlacement, bool clipFirst, string playbackChange)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new PlayClipCutsceneActionData { EntityName = "$actor", Clip = baseClip, Loop = true, Wait = PlayClipWait.None });

        bool restore = gesture == "RestoreTransform";
        sequence.Actions.Add(new MoveByCutsceneActionData { EntityName = "$actor", TurnDegrees = restore ? 90f : 0f, Seconds = (restore ? 6f : 2f) / Rate });
        if (gesture == "FaceEntityAgain")
        {
            // Faced first, then at rest for two steps.
            sequence.Actions.Add(new FaceEntityCutsceneActionData { EntityName = "$actor", TowardName = "Target" });
            sequence.Actions.Add(new MoveByCutsceneActionData { EntityName = "$actor", Seconds = 2f / Rate });
        }

        PlayClipCutsceneActionData clip = clipAtPlacement != null
            ? new PlayClipCutsceneActionData { EntityName = "$actor", Clip = clipAtPlacement, Loop = true, Wait = PlayClipWait.None }
            : null;
        if (clipFirst && clip != null)
        {
            sequence.Actions.Add(clip);
        }

        sequence.Actions.Add(new EventCutsceneActionData { Name = "mark" });
        CutsceneActionData placement = gesture switch
        {
            null => null,
            "FaceEntity" or "FaceEntityAgain" => new FaceEntityCutsceneActionData { EntityName = "$actor", TowardName = "Target" },
            "TurnBy" => new MoveByCutsceneActionData { EntityName = "$actor", TurnDegrees = 120f },
            "RestoreTransform" => new RestoreTransformCutsceneActionData { EntityName = "$actor", Position = false },
            "MoveRelative" => new MoveRelativeCutsceneActionData { EntityName = "$actor", TowardName = "Target", StopDistance = 4f },
            _ => new MoveByCutsceneActionData { EntityName = "$actor", Offset = new Vector3(3f, 0f, 0f) },
        };
        if (placement != null)
        {
            sequence.Actions.Add(placement);
        }

        if (playbackChange != null)
        {
            sequence.Actions.Add(new EventCutsceneActionData { Name = playbackChange });
        }

        if (!clipFirst && clip != null)
        {
            sequence.Actions.Add(clip);
        }

        sequence.Actions.Add(new EventCutsceneActionData { Name = "change" });
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 3f / Rate });
        return sequence;
    }

    // An actor in Idle, attached to a clock, committed and drawn at the end of its interval.
    internal static (Entity Actor, SkinnedMeshComponent Mesh, RenderInterpolationClock Clock) CreateActorOnClock(ClockMode mode)
    {
        Entity actor = AddActor(new World(), "Actor");
        var mesh = (SkinnedMeshComponent)actor.RootComponent;
        mesh.PlayAnimation("Idle", true);
        RenderInterpolationClock clock = mode == ClockMode.Synchronous
            ? new RenderInterpolationClock(StepSeconds, captureSkinnedPosesSynchronously: true)
            : new RenderInterpolationClock(StepSeconds);
        mesh.AttachRenderInterpolation(clock);
        mesh.Update(0f);
        clock.Commit();
        Draw(clock, actor, mesh);
        clock.Advance(StepSeconds);
        Draw(clock, actor, mesh);
        return (actor, mesh, clock);
    }

    // The logic of a step, its commit, then its drawing at alpha 0, 1/4, 1/2, 3/4 and 1.
    internal static Sample[] CommitAndDraw(RenderInterpolationClock clock, Entity actor, SkinnedMeshComponent mesh, Action logic)
    {
        logic();
        clock.Commit();
        var samples = new Sample[5];
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            samples[quarter] = Draw(clock, actor, mesh);
            if (quarter < 4)
            {
                clock.Advance(StepSeconds / 4d);
            }
        }

        return samples;
    }

    // A gesture of no duration that moves the root by 3, as ResetIfPlacement does, then the change of visibility and values.
    internal static void PlaceAndChange(Entity actor, SkinnedMeshComponent mesh)
    {
        mesh.Position += new Vector3(3f, 0f, 0f);
        mesh.NotePlacement();
        mesh.ResetTransformInterpolation();
        actor.IsVisible = false;
        mesh.Opacity = 0.5f;
    }

    private static AnimationClip FindClip(SkinnedMeshComponent mesh, string name)
    {
        IReadOnlyList<AnimationClip> clips = mesh.AnimationClips;
        for (int index = 0; index < clips.Count; index++)
        {
            if (clips[index].Name == name)
            {
                return clips[index];
            }
        }

        throw new InvalidOperationException($"No clip '{name}'.");
    }

    internal static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) <= Tolerance, $"{actual} drawn, {expected} expected.");
    }

    private static void AssertSameRotation(Quaternion expected, Quaternion actual)
    {
        Assert.True(MathF.Abs(Quaternion.Dot(expected, actual)) > 0.99999f, $"{actual} drawn, {expected} expected.");
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
