using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// PlayCameraTrack under a director on a clock the game advances (ADR-0352), over real camera tracks and a real world, without
/// a graphics device. The director runs at 10 steps per second; unless a test says otherwise a track runs at 10 keys per
/// second, so step k shows key k. Key f of <see cref="TrackJson"/> is at (base + f, f * f, 0), so the camera tells which key of
/// which track it shows. Runs in <see cref="ProjectEnvironmentCollection"/>: the asset catalogue and the log seam are global
/// state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ManualClockCameraTrackTests
{
    private const int Rate = 10;

    /// <summary>A track of <paramref name="keyCount"/> keys: key f at (baseX + f, f * f, 0), field of view 0.5 + 0.01 (f mod 100).</summary>
    private static string TrackJson(int keyCount, float baseX, string interpolation = "step", uint rate = 10)
    {
        var keys = string.Join(",", Enumerable.Range(0, keyCount).Select(frame => FormattableString.Invariant(
            $"{{\"frame\": {frame}, \"position\": [{baseX + frame}, {frame * frame}, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": {0.5f + 0.01f * (frame % 100)}}}")));
        return $"{{\"frame_rate\": {{\"numerator\": {rate}, \"denominator\": 1}}, \"interpolation\": \"{interpolation}\", \"keys\": [{keys}]}}";
    }

    private static Vector3 KeyAt(float baseX, int frame) => new(baseX + frame, frame * frame, 0f);

    [Theory]
    [InlineData("step")]
    [InlineData("linear")]
    [InlineData("hermite")]
    public void ATrackAtTheRateOfTheDirector_ShowsKeyKAtStepK_AndEndsOnTheStepOfItsLastKey(string interpolation)
    {
        using var scene = new Scene(TrackJson(6, 100f, interpolation));
        var asset = CameraTrackAsset.Parse(TrackJson(6, 100f, interpolation), "oracle");

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });
        for (var step = 0; step < 6; step++)
        {
            scene.Director.Step();

            Assert.Equal(KeyAt(100f, step), scene.Camera.LocalPosition);
            Assert.True(asset.TrySampleFrame(step, out var key));
            Assert.Equal(key.FieldOfView, scene.Camera.FieldOfView, 5);
            Assert.Equal(step < 5, scene.Track.IsPlaying);
        }

        // The track ended on the step that shows its last key; the action sees it on the next step, and the play ends.
        Assert.True(scene.Track.IsEnded);
        Assert.Equal(CutsceneRuntimeState.Playing, scene.Director.GetDebugSnapshot().State);
        scene.Director.Step();
        Assert.Equal(CutsceneRuntimeState.Completed, scene.Director.GetDebugSnapshot().State);
        Assert.Equal(KeyAt(100f, 5), scene.Camera.LocalPosition);
    }

    [Fact]
    public void TheFirstKeyIsPosedOnTheStepOfThePlay_NotBefore_AndNotOnTheStepOfTheAction()
    {
        using var scene = new Scene(TrackJson(6, 100f));
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 3f / Rate });
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });

        scene.Play(sequence);
        for (var step = 0; step < 3; step++)
        {
            scene.Director.Step();
            Assert.False(scene.Track.HasPose);
        }

        scene.Director.Step();
        Assert.Equal(KeyAt(100f, 0), scene.Camera.LocalPosition);
        scene.Director.Step();
        Assert.Equal(KeyAt(100f, 1), scene.Camera.LocalPosition);
    }

    [Theory]
    [InlineData("step")]
    [InlineData("linear")]
    [InlineData("hermite")]
    public void ATrackFasterThanTheDirector_ShowsItsPositionAtEachStep_ComputedFromTheCount(string interpolation)
    {
        // 24 keys per second under 15 steps per second: step k is at the position 1.6 k of the track. Keys 0 to 9 last
        // until the step whose successor reaches the frame 10: step 6 shows the last key and ends the track.
        var json = TrackJson(10, 100f, interpolation, rate: 24);
        using var scene = new Scene(json, rate: 15);
        var asset = CameraTrackAsset.Parse(json, "oracle");
        int[] stepKeys = [0, 1, 3, 4, 6, 8, 9];

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });
        for (var step = 0; step < 7; step++)
        {
            scene.Director.Step();

            // The step track shows the whole key at or before the position; the others the exact value of the track.
            Assert.True(asset.TrySampleFrame(interpolation == "step" ? stepKeys[step] : step * 24d / 15d, out var expected));
            Assert.Equal(expected.Position, scene.Camera.LocalPosition);
            Assert.Equal(step < 6, scene.Track.IsPlaying);
        }

        // Step 6 is the last step: it shows the last key, not the position 9.6 that no key follows.
        Assert.Equal(KeyAt(100f, 9), scene.Camera.LocalPosition);
        Assert.True(scene.Track.IsEnded);
    }

    [Theory]
    [InlineData("step")]
    [InlineData("linear")]
    [InlineData("hermite")]
    public void ATrackSlowerThanTheDirector_HoldsOrBlendsBetweenItsKeys_AndEndsAfterItsLastKeyWasShownForItsSteps(string interpolation)
    {
        // 10 keys per second under 20 steps per second: step k is at the position k / 2, so each key lasts two steps. Keys 0
        // to 4: the track ends on the step whose successor reaches the frame 5, step 9 (the position 4.5), which shows the
        // last key.
        var json = TrackJson(5, 100f, interpolation);
        using var scene = new Scene(json, rate: 20);
        var asset = CameraTrackAsset.Parse(json, "oracle");

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });
        for (var step = 0; step < 10; step++)
        {
            scene.Director.Step();

            Assert.True(asset.TrySampleFrame(interpolation == "step" ? step / 2 : step / 2d, out var expected));
            Assert.Equal(expected.Position, scene.Camera.LocalPosition);
            Assert.Equal(step < 9, scene.Track.IsPlaying);

            // On an odd step the position is between two keys: a step track holds the key before it, the others are between.
            if (step % 2 == 1)
            {
                var between = scene.Camera.LocalPosition.X > 100f + step / 2 && scene.Camera.LocalPosition.X < 100f + step / 2 + 1;
                Assert.Equal(interpolation != "step" && step < 9, between);
            }
        }

        Assert.Equal(KeyAt(100f, 4), scene.Camera.LocalPosition);
    }

    [Fact]
    public void ThreePiecesInASequence_EachPosesItsKeyZeroOnTheStepAfterTheLastKeyOfThePrevious_NoStepLost()
    {
        using var scene = new Scene(TrackJson(2, 0f), ownTrack: false);
        var first = scene.Rig.AddTrack("shot-1", TrackJson(3, 100f));
        var second = scene.Rig.AddTrack("shot-2", TrackJson(4, 200f));
        var third = scene.Rig.AddTrack("shot-3", TrackJson(5, 300f));
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1" });
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-2" });
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-3" });

        scene.Play(sequence);
        var expected = new List<Vector3>();
        var generations = new List<int>();
        foreach (var (baseX, count, generation) in new[] { (100f, 3, 1), (200f, 4, 2), (300f, 5, 3) })
        {
            for (var key = 0; key < count; key++)
            {
                expected.Add(KeyAt(baseX, key));
                generations.Add(generation);
            }
        }

        var shown = new List<Vector3>();
        var shownGenerations = new List<int>();
        for (var step = 0; step < expected.Count; step++)
        {
            scene.Director.Step();
            shown.Add(scene.Camera.LocalPosition);
            shownGenerations.Add(scene.Track.PlayGeneration);
        }

        // One key per step, from the first step to the last: the camera was posed on each of the 12 steps.
        Assert.Equal(expected, shown);
        Assert.Equal(generations, shownGenerations);
        Assert.Equal(CutsceneRuntimeState.Playing, scene.Director.GetDebugSnapshot().State);

        scene.Director.Step();
        Assert.Equal(CutsceneRuntimeState.Completed, scene.Director.GetDebugSnapshot().State);
        Assert.Equal(KeyAt(300f, 4), scene.Camera.LocalPosition);
        Assert.True(scene.Track.IsEnded);

        // The component holds the track of its last play; the first two were given back when the next play took over.
        Assert.Equal(0, scene.Rig.HandleCount(first));
        Assert.Equal(0, scene.Rig.HandleCount(second));
        Assert.Equal(1, scene.Rig.HandleCount(third));
    }

    [Fact]
    public void AGivenTrackAndTheOwnTrack_AreBothDriven()
    {
        using var scene = new Scene(TrackJson(2, 100f));
        scene.Rig.AddTrack("shot-1", TrackJson(2, 200f));
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1" });
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });

        scene.Play(sequence);
        var shown = new List<Vector3>();
        for (var step = 0; step < 4; step++)
        {
            scene.Director.Step();
            shown.Add(scene.Camera.LocalPosition);
        }

        Assert.Equal([KeyAt(200f, 0), KeyAt(200f, 1), KeyAt(100f, 0), KeyAt(100f, 1)], shown);
    }

    [Fact]
    public void ATrackOfASingleKey_LastsOneStep_AndTheNextPieceStartsOnTheNextStep()
    {
        using var scene = new Scene(TrackJson(2, 0f), ownTrack: false);
        scene.Rig.AddTrack("single", TrackJson(1, 100f));
        scene.Rig.AddTrack("double", TrackJson(2, 200f));
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "single" });
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "double" });

        scene.Play(sequence);
        var shown = new List<Vector3>();
        for (var step = 0; step < 3; step++)
        {
            scene.Director.Step();
            shown.Add(scene.Camera.LocalPosition);
        }

        Assert.Equal([KeyAt(100f, 0), KeyAt(200f, 0), KeyAt(200f, 1)], shown);
    }

    [Fact]
    public void TheDirectorStopped_PosesNothingMore_AndTheTrackStopsOnTheNextStep()
    {
        using var scene = new Scene(TrackJson(2, 0f), ownTrack: false);
        var given = scene.Rig.AddTrack("shot-1", TrackJson(20, 100f));
        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1" });
        scene.Director.Step();
        scene.Director.Step();
        scene.Director.Step();
        Assert.Equal(KeyAt(100f, 2), scene.Camera.LocalPosition);

        scene.Director.Stop();
        scene.Director.Step();
        scene.Director.Step();

        Assert.Equal(CutsceneRuntimeState.Stopped, scene.Director.GetDebugSnapshot().State);
        Assert.Equal(KeyAt(100f, 2), scene.Camera.LocalPosition);
        Assert.False(scene.Track.IsPlaying);
        Assert.Equal(0, scene.Rig.HandleCount(given));
    }

    [Fact]
    public void TheDirectorReplayed_PosesTheNewTrackFromItsStepZero_AndTheOldOneNoMore()
    {
        using var scene = new Scene(TrackJson(2, 0f), ownTrack: false);
        var first = scene.Rig.AddTrack("shot-1", TrackJson(20, 100f));
        var second = scene.Rig.AddTrack("shot-2", TrackJson(20, 200f));
        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1" });
        scene.Director.Step();
        scene.Director.Step();
        scene.Director.Step();

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-2" });
        Assert.Equal(KeyAt(100f, 2), scene.Camera.LocalPosition); // nothing is posed between two steps
        var shown = new List<Vector3>();
        for (var step = 0; step < 3; step++)
        {
            scene.Director.Step();
            shown.Add(scene.Camera.LocalPosition);
        }

        // The new play counts its own steps: its first step shows key 0, whatever step the old play was on.
        Assert.Equal([KeyAt(200f, 0), KeyAt(200f, 1), KeyAt(200f, 2)], shown);
        Assert.True(scene.Track.IsPlaying);
        Assert.Equal(0, scene.Rig.HandleCount(first));
        Assert.Equal(1, scene.Rig.HandleCount(second));
    }

    [Fact]
    public void ATrackTakenOverByAnotherPlay_IsNoLongerPosedByTheDirector()
    {
        using var scene = new Scene(TrackJson(20, 100f));
        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });
        scene.Director.Step();
        scene.Director.Step();
        Assert.Equal(KeyAt(100f, 1), scene.Camera.LocalPosition);

        // Another caller plays the component: it poses its key 0 at once and counts the time of the world from there.
        scene.Track.Play();
        Assert.Equal(KeyAt(100f, 0), scene.Camera.LocalPosition);
        scene.Director.Step();
        scene.Director.Step();

        Assert.Equal(KeyAt(100f, 0), scene.Camera.LocalPosition);
        Assert.True(scene.Track.IsPlaying);
        Assert.Equal(CutsceneRuntimeState.Completed, scene.Director.GetDebugSnapshot().State);

        // The play of the other caller is a play of the world: it advances with the updates of the world.
        scene.WorldUpdates(1, 0.25f);
        Assert.Equal(KeyAt(100f, 2), scene.Camera.LocalPosition);
    }

    [Fact]
    public void ATrackStoppedByItsOwner_EndsTheActionOnTheNextStep_AndIsNotPosedAgain()
    {
        using var scene = new Scene(TrackJson(20, 100f));
        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });
        scene.Director.Step();
        scene.Director.Step();

        scene.Track.Stop();
        scene.Director.Step();

        Assert.Equal(KeyAt(100f, 1), scene.Camera.LocalPosition);
        Assert.False(scene.Track.IsPlaying);
        Assert.False(scene.Track.IsEnded);
        Assert.Equal(CutsceneRuntimeState.Completed, scene.Director.GetDebugSnapshot().State);
    }

    [Fact]
    public void WhenTheEntityLeavesTheWorld_TheTrackIsDropped_AndTheNextStepsPoseNothingAndThrowNothing()
    {
        using var scene = new Scene(TrackJson(20, 100f));
        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });
        scene.Director.Step();
        scene.Director.Step();
        Assert.Equal(KeyAt(100f, 1), scene.Camera.LocalPosition);

        scene.World.RemoveEntity(scene.CameraEntity);
        scene.Director.Step();
        scene.Director.Step();

        Assert.False(scene.Track.IsPlaying);
        Assert.Equal(KeyAt(100f, 1), scene.Camera.LocalPosition);
        Assert.Equal(CutsceneRuntimeState.Completed, scene.Director.GetDebugSnapshot().State);
    }

    [Fact]
    public void AStartCameraTrack_IsRefused_AndTheCameraIsNeverPosed()
    {
        using var scene = new Scene(TrackJson(6, 100f));

        scene.Play(new StartCameraTrackCutsceneActionData { EntityName = "Camera" });
        scene.Director.Step();
        scene.Director.Step();

        CutsceneDebugSnapshot snapshot = scene.Director.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        var message = Assert.Single(snapshot.ValidationMessages);
        Assert.Contains("StartCameraTrack", message.Message, StringComparison.Ordinal);
        Assert.Contains("camera track outlives the cutscene", message.Message, StringComparison.Ordinal);
        Assert.False(scene.Track.IsPlaying);
        Assert.Equal(0, scene.Track.PlayGeneration);
        Assert.False(scene.Track.HasPose);
    }

    [Fact]
    public void AStartCameraTrackInTheTreeOfAPlayCameraTrack_RefusesTheWholePlay()
    {
        using var scene = new Scene(TrackJson(6, 100f));
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });
        parallel.Actions.Add(new StartCameraTrackCutsceneActionData { EntityName = "Camera" });

        scene.Play(parallel);

        Assert.Equal(CutsceneRuntimeState.Invalid, scene.Director.GetDebugSnapshot().State);
        Assert.Contains(scene.Director.GetDebugSnapshot().ValidationMessages, message => message.Path == "root_action.actions[1]");
    }

    [Fact]
    public void ACameraWithAVideoClock_FailsTheAction_NamingTheActionTheEntityAndTheReason()
    {
        using var scene = new Scene(TrackJson(6, 100f), clock: "Film");

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" });
        scene.Director.Step();

        CutsceneDebugSnapshot snapshot = scene.Director.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Equal(
            "PlayCameraTrack: entity 'Camera' cannot play its camera track on a game-driven clock: its CameraTrackComponent is clocked by the video 'Film', and a video plays on its own time.",
            snapshot.ActiveActionStopReason);
        Assert.Equal(0, scene.Track.PlayGeneration);
        Assert.False(scene.Track.IsPlaying);
        Assert.False(scene.Track.HasPose);
    }

    [Fact]
    public void ACameraWithAVideoClock_FailsBeforeAGivenTrackIsAcquired()
    {
        using var scene = new Scene(TrackJson(6, 100f), clock: "Film");
        var given = scene.Rig.AddTrack("shot-1", TrackJson(3, 200f));

        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1" });
        scene.Director.Step();

        Assert.Equal(CutsceneRuntimeState.Failed, scene.Director.GetDebugSnapshot().State);
        Assert.Equal(0, scene.Rig.HandleCount(given));
    }

    [Fact]
    public void UpdatesOfTheWorldBetweenSteps_NeverMoveTheDrivenCamera_AndTheNextStepShowsTheNextKey()
    {
        using var scene = new Scene(TrackJson(20, 100f));
        Entity actor = PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Actor", new Vector3(0f, 0f, 7f));
        scene.Play(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Actor" });
        scene.Director.Step();
        Assert.Equal(KeyAt(100f, 0) + new Vector3(0f, 0f, 7f), scene.Camera.LocalPosition);

        // A second of the world, in updates of every size, and the followed entity moves: nothing reaches the camera.
        actor.RootComponent!.LocalPosition = new Vector3(0f, 0f, 9f);
        scene.WorldUpdates(3, 0.5f);
        scene.WorldUpdates(5, 0.003f);
        scene.WorldUpdates(1, 10f);

        Assert.True(scene.Track.IsPlaying);
        Assert.Equal(KeyAt(100f, 0) + new Vector3(0f, 0f, 7f), scene.Camera.LocalPosition);

        scene.Director.Step();
        Assert.Equal(KeyAt(100f, 1) + new Vector3(0f, 0f, 9f), scene.Camera.LocalPosition);
    }

    [Fact]
    public void TheWitness_ATrackOfTheWorldDoesAdvanceWithItsUpdates()
    {
        using var scene = new Scene(TrackJson(20, 100f));

        scene.Track.Play();
        scene.WorldUpdates(1, 0.35f);

        Assert.Equal(KeyAt(100f, 3), scene.Camera.LocalPosition);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheCameraReadsTheEntityOfTheSameStep_WhateverTheOrderOfTheBranches(bool moveFirst)
    {
        using var scene = new Scene(TrackJson(20, 100f));
        Entity actor = PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Actor", Vector3.Zero);
        var move = new MoveByCutsceneActionData { EntityName = "Actor", Offset = new Vector3(0f, 0f, 10f), Seconds = 1f };
        var track = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Actor" };
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(moveFirst ? move : track);
        parallel.Actions.Add(moveFirst ? track : move);

        scene.Play(parallel);
        for (var step = 0; step < 10; step++)
        {
            scene.Director.Step();

            // The move writes the position of its step: step k is at k / 10 of the way.
            Assert.Equal(step, actor.RootComponent!.Position.Z, 4);
            Assert.Equal(0f, (scene.Camera.LocalPosition - KeyAt(100f, step) - actor.RootComponent.Position).Length(), 4);
        }
    }

    [Fact]
    public void ADrivenStep_AllocatesNothing()
    {
        using var scene = new Scene(TrackJson(2000, 100f, "hermite"));
        Entity actor = PlaySoundAtEntityCutsceneActionTests.AddActor(scene.World, "Actor", Vector3.Zero);
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new MoveByCutsceneActionData { EntityName = "Actor", Offset = new Vector3(0f, 0f, 1000f), Seconds = 150f });
        parallel.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Actor" });
        scene.Play(parallel);
        for (var step = 0; step < 30; step++)
        {
            scene.Director.Step();
        }

        var before = AllocationWindow.Start();
        for (var step = 0; step < 1000; step++)
        {
            scene.Director.Step();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(scene.Track.IsPlaying);
        Assert.True(actor.RootComponent!.Position.Z > 0f);
    }

    [Fact]
    public void WhenTheCameraIsOnTheClockOfTheDirector_EachPieceStartsWithACut_AndTheStepsOfAPieceAreInterpolated()
    {
        using var scene = new Scene(TrackJson(2, 0f), ownTrack: false);
        scene.Rig.AddTrack("shot-1", TrackJson(3, 100f));
        scene.Rig.AddTrack("shot-2", TrackJson(3, 200f));
        var clock = scene.World.RuntimeSystems.CreateRenderInterpolationClock(1d / Rate);
        clock.AdvancesWithWorld = false;
        scene.Director.RenderInterpolationClock = clock;
        scene.Camera.AttachRenderInterpolation(clock);
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-1" });
        sequence.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "shot-2" });

        scene.Play(sequence);
        // A frame of the game: half a step of the clock, the drawing (half way between the last two commits), half a step, the
        // step of the director, its commit. The camera is drawn before the step of the same iteration, so draw n shows the state
        // between the commits of step n - 2 and step n - 1.
        var drawn = new List<Vector3>();
        for (var step = 0; step < 6; step++)
        {
            clock.Advance(0.05d);
            if (step >= 1)
            {
                drawn.Add(DrawnPosition(scene, clock));
            }

            clock.Advance(0.05d);
            scene.Director.Step();
            clock.Commit();
        }

        // After step 0, the start of the first piece: a cut, the camera does not come from where it was before the track. Then
        // between key 0 and key 1, between key 1 and key 2, the cut to the key 0 of the second piece (not interpolated from the
        // last key of the first), and between its key 0 and its key 1.
        var expected = new[]
        {
            KeyAt(100f, 0),
            (KeyAt(100f, 0) + KeyAt(100f, 1)) * 0.5f,
            (KeyAt(100f, 1) + KeyAt(100f, 2)) * 0.5f,
            KeyAt(200f, 0),
            (KeyAt(200f, 0) + KeyAt(200f, 1)) * 0.5f,
        };
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.True((drawn[index] - expected[index]).Length() < 1e-3f, $"drawn {index}: {drawn[index]}, expected {expected[index]}");
        }
    }

    [Fact]
    public void DrivenHermiteResumesFromPresentedTrackTimeAndKeepsItAcrossSimultaneousCommits()
    {
        const double interval = 0.125d;
        var json = TrackJson(16, 100f, "hermite", rate: 12);
        using var scene = new Scene(json, rate: 8);
        var asset = CameraTrackAsset.Parse(json, "oracle");
        var clock = new RenderInterpolationClock(interval);
        scene.Camera.AttachRenderInterpolation(clock);
        scene.Camera.SampleCameraTrackAtRenderTime = true;
        var action = new PlayCameraTrackCutsceneActionData { EntityName = "Camera" };
        scene.Play(action);
        Step(0d);
        Step(interval);
        Step(interval / 4d);
        Step(0d);

        // The last two logic steps happened at the same instant, when the old 0..1.5 interval was at 0.375.
        AssertDraw(0.375d);
        clock.Advance(interval / 8d);
        AssertDraw(2.4375d);
        Assert.True(asset.TrySampleFrame(4.5d, out var logic));
        Assert.Equal(logic.Position, scene.Camera.Position);
        Assert.Equal(logic.FieldOfView, scene.Camera.FieldOfView);

        scene.Director.Stop();
        clock.OpenRenderScope();
        try
        {
            Assert.Equal(logic.FieldOfView, scene.Camera.FieldOfView);
        }
        finally
        {
            clock.CloseRenderScope();
        }

        // A new play of the same asset must cut, even on a commit simultaneous with the previous one.
        scene.Play(action);
        scene.Director.Step();
        clock.Commit(interval / 8d);
        Assert.Equal(2, scene.Track.PlayGeneration);
        AssertDraw(0d);

        void Step(double advance)
        {
            clock.Advance(advance);
            int commits = clock.CommitCount;
            scene.Director.Step();
            Assert.Equal(commits, clock.CommitCount);
            clock.Commit();
        }

        void AssertDraw(double position)
        {
            Assert.True(asset.TrySampleFrame(position, out var expected));
            clock.OpenRenderScope();
            try
            {
                Assert.InRange(Vector3.Distance(scene.Camera.Position, expected.Position), 0f, 1e-5f);
                Assert.InRange(MathF.Abs(scene.Camera.FieldOfView - expected.FieldOfView), 0f, 1e-5f);
            }
            finally
            {
                clock.CloseRenderScope();
            }
        }
    }

    private static Vector3 DrawnPosition(Scene scene, RenderInterpolationClock clock)
    {
        clock.OpenRenderScope();
        try
        {
            return scene.Camera.LocalPosition;
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    private sealed class Scene : IDisposable
    {
        private long _frame;

        /// <param name="ownTrackJson">The track the camera names as its own, when <paramref name="ownTrack"/>.</param>
        public Scene(string ownTrackJson, bool ownTrack = true, string clock = null, int rate = Rate)
        {
            Rig = new CameraTrackTestRig(ownTrackJson);
            CameraEntity = Rig.AddCamera(clock, "Camera", ownTrack ? CameraTrackTestRig.TrackName : string.Empty);
            Director = Rig.World.RuntimeSystems.CreateCutsceneDirector(rate);
        }

        public CameraTrackTestRig Rig { get; }

        public World World => Rig.World;

        public Entity CameraEntity { get; }

        public CutsceneDirector Director { get; }

        public CameraTrackComponent Track => CameraTrackTestRig.Track(CameraEntity);

        public PerspectiveCameraComponent Camera => CameraTrackTestRig.Camera(CameraEntity);

        public void Dispose() => Rig.Dispose();

        public void Play(CutsceneActionData action) => Director.Play(new CutsceneAsset { Name = "Driven", RootAction = action });

        /// <summary>Updates of the world, which update its entities, as a game between its steps does.</summary>
        public void WorldUpdates(int count, float seconds)
        {
            for (var index = 0; index < count; index++)
            {
                World.Update(FrameTime.FromElapsedTime(seconds, ++_frame));
            }
        }
    }
}
