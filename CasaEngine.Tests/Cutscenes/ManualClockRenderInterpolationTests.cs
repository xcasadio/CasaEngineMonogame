using System.Reflection;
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
/// A director on a game-driven clock drawn on a render interpolation clock (ADR-0350 D5): the state of its clips and the
/// trace of its plays stay what they are without the clock, the pose drawn at step k is key k, and its gestures are drawn
/// interpolated. At 15 steps per second, "Clip" lasts 10 steps (its joint goes from 0 to 8) with an event "hit" at 3 steps,
/// "Loop" lasts 4 steps, and "Period" is "Loop" with a loop period of 5 steps (from 8 back to 0 over the fifth).
/// </summary>
public sealed class ManualClockRenderInterpolationTests
{
    private const int Rate = 15;
    private const double StepSeconds = 1d / Rate;

    public static TheoryData<string, bool, float, float> Clips => new()
    {
        { "Clip", false, 0f, 1f },
        { "Clip", false, 2f / Rate, 1.5f },
        { "Clip", false, 1f / Rate, 0.5f },
        { "Loop", true, 0f, 1f },
        { "Loop", true, 1f / Rate, 1f },
        { "Loop", true, 0f, 0.75f },
        { "Clip", false, 12f / Rate, 1f },
        { "Period", true, 0f, 1f },
    };

    [Theory]
    [MemberData(nameof(Clips))]
    public void TheTraceOfAClip_IsTheSameWithAndWithoutTheClock(string clip, bool loop, float start, float speed)
    {
        List<string> plain = RunClip(clip, loop, start, speed, withClock: false, out _);
        List<string> drawn = RunClip(clip, loop, start, speed, withClock: true, out _);

        Assert.Equal(plain, drawn);
        Assert.Contains(plain, line => loop ? line.Contains("loop", StringComparison.Ordinal) : line.Contains("finished", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Clips))]
    public void ThePoseDrawnAtStepK_IsKeyK(string clip, bool loop, float start, float speed)
    {
        RunClip(clip, loop, start, speed, withClock: true, out List<(int Step, float DrawnX)> drawn);

        AssertKeys(clip, loop, start, speed, drawn);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMeshThatIsNotTheRootOfItsEntity_IsDrawnAtItsKeys(bool synchronous)
    {
        RunClip("Clip", false, 0f, 1f, withClock: true, out List<(int Step, float DrawnX)> drawn, meshAsChild: true, synchronous: synchronous);

        AssertKeys("Clip", false, 0f, 1f, drawn);
    }

    [Theory]
    [MemberData(nameof(Clips))]
    public void SynchronousCaptureWithoutDrawing_DoesNotChangeThePlaybackTrace(string clip, bool loop, float start, float speed)
    {
        List<string> plain = RunClip(clip, loop, start, speed, withClock: false, out _);
        List<string> captured = RunClip(clip, loop, start, speed, withClock: true, out _, synchronous: true, draw: false);

        Assert.Equal(plain, captured);
    }

    [Fact]
    public void TheFirstStep_IsDrawnAtTheFirstKey()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var clock = new RenderInterpolationClock(StepSeconds);
        director.RenderInterpolationClock = clock;
        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip" } });

        // Step 0 shows key 0 and step 1 key 1: halfway through step 1 the drawing is halfway between them, never ahead.
        director.Step();
        clock.Commit();
        clock.Advance(StepSeconds / 2d);
        Assert.Equal(0f, DrawnX(clock, mesh), 3);
        clock.Advance(StepSeconds / 2d);
        director.Step();
        clock.Commit();
        clock.Advance(StepSeconds / 2d);
        Assert.Equal(0.4f, DrawnX(clock, mesh), 3);
    }

    [Theory]
    [InlineData(false, 1.2f)]
    [InlineData(true, 0.8f)]
    public void AnchorPose_IsIndependentOfTheDrawnAndCurrentPoses(bool optedIn, float anchorX)
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor", meshAsChild: true);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate, optedIn);
        var clock = new RenderInterpolationClock(StepSeconds);
        director.RenderInterpolationClock = clock;
        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip" } });

        director.Step();
        clock.Commit();
        clock.Advance(StepSeconds);
        director.Step();
        clock.Commit();
        clock.Advance(StepSeconds / 2d);

        Assert.Equal(anchorX, mesh.CameraAnchorPose.GetTransform(0).Translation.X, 3);
        Assert.Equal(0.4f, DrawnX(clock, mesh), 3);
        Assert.Equal(1.2f, mesh.CurrentModelPose.GetTransform(0).Translation.X, 3);
    }

    [Theory]
    [MemberData(nameof(Clips))]
    public void AnchorSampling_DoesNotChangeThePlaybackTrace(string clip, bool loop, float start, float speed)
    {
        List<string> normal = RunClip(clip, loop, start, speed, withClock: false, out _);
        List<string> optedIn = RunClip(clip, loop, start, speed, withClock: false, out _, sampleAnchors: true);
        Assert.Equal(normal, optedIn);
    }

    [Fact]
    public void AnchorPose_IsKeptAfterReleaseButNotAfterExternalChanges()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate, true);
        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip" } });
        director.Step();
        director.Step();
        world.RuntimeSystems.ReleaseCutsceneDirector(director);

        Assert.Equal(0.8f, mesh.CameraAnchorPose.GetTransform(0).Translation.X, 3);
        mesh.Update(0.1f);
        Assert.Equal(0.8f, mesh.CameraAnchorPose.GetTransform(0).Translation.X, 3);
        mesh.SeekAnimation(0f);
        Assert.Same(mesh.CurrentModelPose, mesh.CameraAnchorPose);
    }

    [Fact]
    public void AnchorPose_FallsBackForAppliedRootMotion()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        mesh.RootMotionMode = RootMotionMode.Apply;
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate, true);
        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip" } });
        director.Step();
        Assert.Same(mesh.CurrentModelPose, mesh.CameraAnchorPose);
    }

    [Fact]
    public void AnchorPose_UsesStartAndSpeedAndTheExactEndStep()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate, true);
        director.Play(new CutsceneAsset
        {
            Name = "Clip",
            RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip", StartSeconds = 2f / Rate, Speed = 1.5f },
        });

        for (int step = 0; step <= 6; step++)
        {
            director.Step();
            float expected = step == 6 ? 8f : 8f * (2f + step * 1.5f) / 10f;
            Assert.Equal(expected, mesh.CameraAnchorPose.GetTransform(0).Translation.X, 3);
        }
    }

    [Fact]
    public void AnchorPose_UsesTheLoopPeriodAndSurvivesStoppingALoop()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate, true);
        director.Play(new CutsceneAsset
        {
            Name = "Period",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Period", Loop = true, Speed = 0.5f, Wait = PlayClipWait.None },
                    new WaitCutsceneActionData { Seconds = 20f / Rate },
                },
            },
        });
        for (int step = 0; step <= 9; step++)
        {
            director.Step();
        }

        Assert.Equal(4f, mesh.CameraAnchorPose.GetTransform(0).Translation.X, 3);
        director.Stop();
        Assert.Equal(4f, mesh.CameraAnchorPose.GetTransform(0).Translation.X, 3);
    }

    [Theory]
    [InlineData("seek")]
    [InlineData("advance")]
    [InlineData("resume")]
    [InlineData("replace")]
    [InlineData("layer")]
    [InlineData("model")]
    [InlineData("same-rig")]
    public void AnchorPose_StopsBeingAvailableAfterExternalChanges(string change)
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate, true);
        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip" } });
        director.Step();
        director.Step();
        Assert.NotSame(mesh.CurrentModelPose, mesh.CameraAnchorPose);

        switch (change)
        {
            case "seek": mesh.SeekAnimation(0f); break;
            case "advance": mesh.AdvanceAnimation(0.01f); break;
            case "resume": mesh.ResumeAnimation(); break;
            case "replace": mesh.PlayAnimation("Idle"); break;
            case "layer": mesh.SetAnimationLayer(0, mesh.AnimationClips[0]); break;
            case "model": mesh.SkinnedMesh = CreateSkinnedMesh(); break;
            case "same-rig":
                var replacement = new SkinnedMesh();
                replacement.SetRiggedModel(mesh.SkinnedMesh.RiggedModel);
                mesh.SkinnedMesh = replacement;
                break;
        }

        Assert.Same(mesh.CurrentModelPose, mesh.CameraAnchorPose);
    }

    [Fact]
    public void AClipTakenOverFromAnEvent_DoesNotPublishTheOldAnchor()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate, true);
        mesh.AnimationEventTriggered += _ => mesh.PlayAnimation("Idle", false);
        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip" } });
        for (int step = 0; step <= 3; step++)
        {
            director.Step();
        }

        Assert.Equal(0, mesh.CurrentAnimationIndex);
        Assert.Same(mesh.CurrentModelPose, mesh.CameraAnchorPose);
    }

    [Fact]
    public void AnchorPose_ResumesSamplingOnceAnExternalLayerIsRemoved()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate, true);
        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip" } });
        director.Step();
        mesh.SetAnimationLayer(0, mesh.AnimationClips[0]);
        director.Step();
        Assert.Same(mesh.CurrentModelPose, mesh.CameraAnchorPose);

        mesh.ClearAnimationLayer(0);
        director.Step();
        Assert.Equal(1.6f, mesh.CameraAnchorPose.GetTransform(0).Translation.X, 3);
    }

    [Fact]
    public void ThePlayEnd_DetachesTheEntitiesTheDirectorAttached()
    {
        var world = new World();
        Entity actor = AddEntity(world, "Actor", Vector3.Zero);
        Entity other = AddEntity(world, "Other", Vector3.Zero);
        var own = new RenderInterpolationClock(StepSeconds);
        other.RootComponent!.AttachRenderInterpolation(own);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var clock = new RenderInterpolationClock(StepSeconds);
        director.RenderInterpolationClock = clock;
        director.Play(new CutsceneAsset
        {
            Name = "Move",
            RootAction = new ParallelCutsceneActionData
            {
                Actions =
                {
                    new MoveByCutsceneActionData { EntityName = "Actor", Offset = Vector3.UnitX, Seconds = 0.2f },
                    new MoveByCutsceneActionData { EntityName = "Other", Offset = Vector3.UnitX, Seconds = 0.2f },
                },
            },
        });
        director.Step();
        Assert.Same(clock, actor.RootComponent!.RenderInterpolationClock);
        for (int step = 0; step < 10 && director.IsPlaying; step++)
        {
            director.Step();
            clock.Commit();
        }

        // The last step is still drawn between its steps; from the next step the entity is drawn at its logic state,
        // wherever it is moved. The other one keeps its own clock.
        Assert.False(director.IsPlaying);
        Assert.Same(clock, actor.RootComponent.RenderInterpolationClock);
        director.Step();
        Assert.Null(actor.RootComponent.RenderInterpolationClock);
        Assert.Same(own, other.RootComponent.RenderInterpolationClock);
        actor.RootComponent.Position = new Vector3(9f, 0f, 0f);
        Assert.Equal(9f, Drawn(clock, actor).Position.X);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReleasingTheDirector_DetachesTheEntitiesAtOnce(bool afterTheEnd)
    {
        var world = new World();
        Entity actor = AddEntity(world, "Actor", Vector3.Zero);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.RenderInterpolationClock = new RenderInterpolationClock(StepSeconds);
        director.Play(new CutsceneAsset { Name = "Move", RootAction = new MoveByCutsceneActionData { EntityName = "Actor", Offset = Vector3.UnitX, Seconds = 0.2f } });
        director.Step();
        for (int step = 0; afterTheEnd && step < 10 && director.IsPlaying; step++)
        {
            director.Step();
        }

        Assert.NotNull(actor.RootComponent!.RenderInterpolationClock);
        world.RuntimeSystems.ReleaseCutsceneDirector(director);

        Assert.Null(actor.RootComponent.RenderInterpolationClock);
    }

    [Fact]
    public void ChangingTheClock_DetachesTheEntitiesFromTheOldOne()
    {
        var world = new World();
        Entity actor = AddEntity(world, "Actor", Vector3.Zero);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.RenderInterpolationClock = new RenderInterpolationClock(StepSeconds);
        director.Play(new CutsceneAsset
        {
            Name = "Move",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new MoveByCutsceneActionData { EntityName = "Actor", Offset = Vector3.UnitX, Seconds = 0.2f },
                    new MoveByCutsceneActionData { EntityName = "Actor", Offset = Vector3.UnitX, Seconds = 0.2f },
                },
            },
        });
        director.Step();
        var next = new RenderInterpolationClock(StepSeconds);
        director.RenderInterpolationClock = next;

        // The gesture under way is drawn at its steps; the next one attaches the entity to the new clock.
        Assert.Null(actor.RootComponent!.RenderInterpolationClock);
        for (int step = 0; step < 4; step++)
        {
            director.Step();
        }

        Assert.Same(next, actor.RootComponent.RenderInterpolationClock);
    }

    [Fact]
    public void TwoStepsInAFrame_DrawTheKeyOfTheLastOne()
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var clock = new RenderInterpolationClock(2d * StepSeconds);
        director.RenderInterpolationClock = clock;
        director.Play(new CutsceneAsset { Name = "Clip", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Clip" } });

        float previousKey = float.NaN;
        for (int frame = 0; frame < 4; frame++)
        {
            director.Step();
            director.Step();
            clock.Commit();
            float key = 8f * (2 * frame + 1) / 10f;
            clock.Advance(StepSeconds);
            if (frame > 0)
            {
                Assert.Equal((previousKey + key) / 2f, DrawnX(clock, mesh), 3);
            }

            clock.Advance(StepSeconds);
            Assert.Equal(key, DrawnX(clock, mesh), 3);
            previousKey = key;
        }
    }

    public static TheoryData<string> Gestures => new() { "MoveBy", "MoveRelative", "FaceEntity", "RestoreTransform" };

    [Theory]
    [MemberData(nameof(Gestures))]
    public void AGesture_IsDrawnBetweenItsSteps(string gesture)
    {
        var world = new World();
        Entity actor = AddEntity(world, "Actor", Vector3.Zero);
        AddEntity(world, "Target", new Vector3(30f, 0f, 30f));
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var clock = new RenderInterpolationClock(StepSeconds);
        director.RenderInterpolationClock = clock;
        CutsceneActionData action = gesture switch
        {
            "MoveBy" => new MoveByCutsceneActionData { EntityName = "Actor", Offset = new Vector3(15f, 0f, 0f), Seconds = 1f },
            "MoveRelative" => new MoveRelativeCutsceneActionData { EntityName = "Actor", TowardName = "Target", Seconds = 1f },
            "FaceEntity" => new FaceEntityCutsceneActionData { EntityName = "Actor", TowardName = "Target", Seconds = 1f },
            _ => new SequenceCutsceneActionData
            {
                Actions =
                {
                    new MoveByCutsceneActionData { EntityName = "$actor", Offset = new Vector3(0f, 0f, 15f), Seconds = 0.2f },
                    new FaceEntityCutsceneActionData { EntityName = "$actor", TowardName = "Target", Seconds = 0.2f },
                    new RestoreTransformCutsceneActionData { EntityName = "$actor", Seconds = 1f },
                },
            },
        };
        var asset = new CutsceneAsset { Name = gesture, RootAction = action };
        if (gesture == "RestoreTransform")
        {
            asset.Roles.Add("actor");
            director.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });
        }
        else
        {
            director.Play(asset);
        }

        int moving = 0;
        for (int frame = 0; frame < 40 && director.IsPlaying; frame++)
        {
            Vector3 previousPosition = actor.RootComponent!.Position;
            Quaternion previousOrientation = actor.RootComponent.Orientation;
            director.Step();
            clock.Commit();
            clock.Advance(StepSeconds / 2d);
            Vector3 position = actor.RootComponent.Position;
            Quaternion orientation = actor.RootComponent.Orientation;
            (Vector3 drawnPosition, Quaternion drawnOrientation) = Drawn(clock, actor);
            clock.Advance(StepSeconds / 2d);

            if (frame == 0 || (previousPosition == position && previousOrientation == orientation))
            {
                continue;
            }

            moving++;
            Vector3 expectedPosition = Vector3.Lerp(previousPosition, position, 0.5f);
            Quaternion expectedOrientation = Quaternion.Slerp(previousOrientation, orientation, 0.5f);
            Assert.Equal(expectedPosition.X, drawnPosition.X, 3);
            Assert.Equal(expectedPosition.Z, drawnPosition.Z, 3);
            Assert.True(MathF.Abs(Quaternion.Dot(expectedOrientation, drawnOrientation)) > 0.99999f, $"{gesture}, frame {frame}: {drawnOrientation} drawn, {expectedOrientation} expected.");
        }

        Assert.True(moving >= 10, $"{gesture}: {moving} moving frames.");
        Assert.Equal(CutsceneRuntimeState.Completed, director.GetDebugSnapshot().State);
    }

    [Fact]
    public void AGestureOfNoDuration_IsDrawnAtItsNewPlace()
    {
        var world = new World();
        Entity actor = AddEntity(world, "Actor", Vector3.Zero);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var clock = new RenderInterpolationClock(StepSeconds);
        director.RenderInterpolationClock = clock;
        director.Play(new CutsceneAsset
        {
            Name = "Place",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new MoveByCutsceneActionData { EntityName = "Actor", Offset = new Vector3(1f, 0f, 0f), Seconds = 0.2f },
                    new MoveByCutsceneActionData { EntityName = "Actor", Offset = new Vector3(50f, 0f, 0f) },
                },
            },
        });

        bool placed = false;
        for (int frame = 0; frame < 10 && director.IsPlaying; frame++)
        {
            float before = actor.RootComponent!.Position.X;
            director.Step();
            clock.Commit();
            clock.Advance(StepSeconds / 2d);
            float after = actor.RootComponent.Position.X;
            if (after - before > 40f)
            {
                placed = true;
                Assert.Equal(after, Drawn(clock, actor).Position.X, 4);
            }

            clock.Advance(StepSeconds / 2d);
        }

        Assert.True(placed);
    }

    [Fact]
    public void WithoutAClock_NothingIsAttached()
    {
        var world = new World();
        Entity actor = AddEntity(world, "Actor", Vector3.Zero);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.Play(new CutsceneAsset { Name = "Move", RootAction = new MoveByCutsceneActionData { EntityName = "Actor", Offset = Vector3.UnitX, Seconds = 0.2f } });
        director.Step();
        director.Step();

        Assert.Null(actor.RootComponent!.RenderInterpolationClock);
    }

    [Fact]
    public void AnEntityAlreadyOnAnotherClock_StaysOnIt()
    {
        var world = new World();
        Entity actor = AddEntity(world, "Actor", Vector3.Zero);
        var own = new RenderInterpolationClock(StepSeconds);
        actor.RootComponent!.AttachRenderInterpolation(own);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.RenderInterpolationClock = new RenderInterpolationClock(StepSeconds);
        director.Play(new CutsceneAsset { Name = "Move", RootAction = new MoveByCutsceneActionData { EntityName = "Actor", Offset = Vector3.UnitX, Seconds = 0.2f } });
        director.Step();
        director.Step();

        Assert.Same(own, actor.RootComponent.RenderInterpolationClock);
    }

    [Fact]
    public void ADirectorTheWorldAdvances_RefusesAClock()
    {
        var world = new World();

        Assert.Throws<InvalidOperationException>(() => world.CutsceneDirector.RenderInterpolationClock = new RenderInterpolationClock(StepSeconds));
    }

    // Plays one clip, a step per frame, and records per step: the step of the state time, the events, the end and the loops.
    // With the clock, each step is committed and drawn at the end of its interval.
    private static List<string> RunClip(string clip, bool loop, float start, float speed, bool withClock, out List<(int Step, float DrawnX)> drawn,
        bool meshAsChild = false, bool sampleAnchors = false, bool synchronous = false, bool draw = true)
    {
        var world = new World();
        SkinnedMeshComponent mesh = AddActor(world, "Actor", meshAsChild);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate, sampleAnchors);
        RenderInterpolationClock clock = null;
        if (withClock)
        {
            clock = synchronous
                ? world.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds, captureSkinnedPosesSynchronously: true)
                : new RenderInterpolationClock(StepSeconds);
            director.RenderInterpolationClock = clock;
        }

        var trace = new List<string>();
        drawn = new List<(int, float)>();
        int step = 0;
        mesh.AnimationEventTriggered += e => trace.Add($"{e.EventName}@{step}");
        mesh.AnimationFinished += _ => trace.Add($"finished@{step}");
        mesh.AnimationLooped += _ => trace.Add($"loop@{step}");
        director.ActionEnded += (in CutsceneActionNotification n) => trace.Add($"ended@{step}");
        var play = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = clip, Loop = loop, StartSeconds = start, Speed = speed, Wait = loop ? PlayClipWait.None : PlayClipWait.End };
        CutsceneActionData root = loop
            ? new SequenceCutsceneActionData { Actions = { play, new WaitCutsceneActionData { Seconds = 12f / Rate } } }
            : play;
        director.Play(new CutsceneAsset { Name = clip, RootAction = root });

        bool clipEnded = false;
        director.ActionEnded += (in CutsceneActionNotification n) => clipEnded |= ReferenceEquals(n.Action, play);
        for (step = 0; step < 40 && director.IsPlaying; step++)
        {
            // A step the clip poses: every step until its end, the end step included.
            bool posed = !clipEnded;
            director.Step();
            trace.Add($"{step}:{Math.Floor(mesh.AnimationTimeSeconds * Rate + 0.001)}");
            RootMotionDelta rootMotion = mesh.ConsumeRootMotionDelta();
            trace.Add($"root:{rootMotion.Translation}:{rootMotion.Rotation}");
            if (clock != null)
            {
                clock.Commit();
                clock.Advance(StepSeconds);
                if (!draw)
                {
                    continue;
                }

                float x = DrawnX(clock, mesh);
                if (posed && (!loop || director.IsPlaying))
                {
                    drawn.Add((step, x));
                }
            }
        }

        return trace;
    }

    // The key the director's render time samples: wrapped in the loop period or clamped to the duration, in float as the
    // sampler does. "Period" goes back from 8 to 0 over its fifth step.
    private static void AssertKeys(string clip, bool loop, float start, float speed, List<(int Step, float DrawnX)> drawn)
    {
        float duration = clip == "Clip" ? 10f / Rate : 4f / Rate;
        float period = clip == "Period" ? 5f / Rate : duration;
        Assert.NotEmpty(drawn);
        foreach ((int step, float drawnX) in drawn)
        {
            float time = (float)(start + (double)step / Rate * speed);
            time = loop ? time % period : MathF.Min(time, duration);
            float expected = time <= duration ? 8f * time / duration : 8f * (period - time) / (period - duration);
            Assert.Equal(expected, drawnX, 3);
        }
    }

    private static float DrawnX(RenderInterpolationClock clock, SkinnedMeshComponent mesh)
    {
        var field = typeof(SkinnedMeshComponent).GetField("_renderPose", BindingFlags.Instance | BindingFlags.NonPublic);
        var pose = (ISkinnedMeshPoseProvider)field!.GetValue(mesh);
        Assert.NotNull(pose);
        clock.OpenRenderScope();
        try
        {
            return pose.SkinningPalette[0].Translation.X;
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    private static (Vector3 Position, Quaternion Orientation) Drawn(RenderInterpolationClock clock, Entity entity)
    {
        clock.OpenRenderScope();
        try
        {
            return (entity.RootComponent!.Position, entity.RootComponent.Orientation);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    private static Entity AddEntity(World world, string name, Vector3 position)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        entity.RootComponent.Position = position;
        world.Entities.Add(entity);
        return entity;
    }

    private static SkinnedMeshComponent AddActor(World world, string name, bool meshAsChild = false)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        if (meshAsChild)
        {
            var root = new TestSceneComponent();
            root.AddChildComponent(mesh);
            world.Entities.Add(new Entity { Name = name, RootComponent = root });
        }
        else
        {
            world.Entities.Add(new Entity { Name = name, RootComponent = mesh });
        }

        return mesh;
    }

    private static SkinnedMesh CreateSkinnedMesh()
    {
        var skeleton = new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) });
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

        riggedModel.RootNodeOfTree = rootNode;
        riggedModel.FirstRealBoneInTree = rootNode;
        riggedModel.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        riggedModel.FlatListToAllNodes.Add(rootNode);
        riggedModel.FlatListToBoneNodes.Add(rootNode);
        riggedModel.NumberOfBonesInUse = 1;
        riggedModel.NumberOfNodesInUse = 1;
        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[]
            {
                CreateClip(skeleton, "Idle", 1f, null),
                CreateClip(skeleton, "Clip", 10f / Rate, new AnimationEventTrack([new AnimationEventKeyframe(3f / Rate, "hit")])),
                CreateClip(skeleton, "Loop", 4f / Rate, new AnimationEventTrack([new AnimationEventKeyframe(1f / Rate, "step")])),
                CreateClip(skeleton, "Period", 4f / Rate, null).WithLoopPeriod(5f / Rate),
            });

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }

    private static AnimationClip CreateClip(SkeletonDefinition skeleton, string name, float duration, AnimationEventTrack events)
    {
        return new AnimationClip(
            name,
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                            new AnimationKeyframe<Vector3>(duration, new Vector3(8f, 0f, 0f)),
                        }),
                    null,
                    null),
            },
            duration,
            events);
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
