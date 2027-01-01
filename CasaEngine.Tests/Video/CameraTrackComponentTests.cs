using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Video;

/// <summary>
/// The camera track component (ADR-0266) without a graphics device: the track that counts its own time, the depth range, the
/// data, the failures reported once with their context, the release of the asset hold. The component that follows a video is
/// tested in <see cref="CameraTrackComponentGpuTests"/>. Runs in <see cref="ProjectEnvironmentCollection"/>: the asset
/// catalogue and the log seam are global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraTrackComponentTests
{
    private sealed class CapturingLogger : ILogger
    {
        public List<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Add(msg);
    }

    // ---- Life cycle (ADR-0257) ----

    [Fact]
    public void ADisabledEntity_StopsThePlayingTrack_AndItDoesNotStartAgainWhenEnabled()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        track.Play();
        entity.Update(0.11f);
        Assert.Equal(new Vector3(20f, 0f, 0f), camera.LocalPosition);

        entity.IsEnabled = false;

        Assert.False(track.IsPlaying);
        Assert.False(track.IsEnded);
        Assert.Equal(new Vector3(20f, 0f, 0f), camera.LocalPosition);

        entity.IsEnabled = true;
        entity.Update(0.2f);

        Assert.False(track.IsPlaying);
        Assert.Equal(new Vector3(20f, 0f, 0f), camera.LocalPosition);

        track.Play();
        Assert.True(track.IsPlaying);
        Assert.Equal(new Vector3(10f, 0f, 0f), camera.LocalPosition);
    }

    [Fact]
    public void ASleepingEditWorld_StopsThePlayingTrack()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var track = CameraTrackTestRig.Track(entity);
        track.Play();
        Assert.True(track.IsPlaying);

        EditorWorldSleepService.Sleep(rig.World);

        Assert.False(track.IsPlaying);

        EditorWorldSleepService.Wake(rig.World);

        Assert.False(track.IsPlaying);
    }

    // ---- Own time ----

    [Fact]
    public void WithoutAClock_PlayPosesTheCameraOnTheFirstKey_AndTheTimeAdvancesAtTheFrameRateOfTheTrack()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var home = camera.LocalPosition;

        Assert.False(track.IsPlaying);
        Assert.Equal(home, camera.LocalPosition);

        track.Play();
        Assert.True(track.IsPlaying);
        Assert.True(track.HasPose);
        Assert.Equal(new Vector3(10f, 0f, 0f), camera.LocalPosition);
        Assert.Equal(0.5f, camera.FieldOfView, 4);

        entity.Update(0.05f);
        Assert.Equal(new Vector3(10f, 0f, 0f), camera.LocalPosition);

        entity.Update(0.06f);
        Assert.Equal(new Vector3(20f, 0f, 0f), camera.LocalPosition);
        Assert.Equal(0.51f, camera.FieldOfView, 4);

        entity.Update(0.1f);
        Assert.Equal(new Vector3(30f, 0f, 0f), camera.LocalPosition);
        Assert.True(track.IsPlaying);
        Assert.False(track.IsEnded);
    }

    [Fact]
    public void WithoutAClock_ALinearTrackFollowsTheExactTime_AndEndsAsAStepTrackDoes()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }, "linear"));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        track.Play();
        Assert.Equal(new Vector3(10f, 0f, 0f), camera.LocalPosition);

        // 10 frames per second: 0.05 s is half of the first frame, 0.125 s a quarter into the second.
        entity.Update(0.05f);
        Assert.Equal(15f, camera.LocalPosition.X, 3);
        Assert.Equal(0.505f, camera.FieldOfView, 4);
        entity.Update(0.075f);
        Assert.Equal(22.5f, camera.LocalPosition.X, 3);

        // Past the last key the pose stays on it; the track ends once it was shown a whole frame.
        entity.Update(0.1f);
        Assert.Equal(30f, camera.LocalPosition.X, 3);
        Assert.True(track.IsPlaying);
        entity.Update(0.1f);
        Assert.False(track.IsPlaying);
        Assert.True(track.IsEnded);
        Assert.Equal(new Vector3(30f, 0f, 0f), camera.LocalPosition);
    }

    [Fact]
    public void WithoutAClock_AHermiteTrackFollowsTheExactTime()
    {
        // Evenly spaced keys on a line: the Catmull-Rom curve is that line, so the time maps to the same place as linear.
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }, "hermite"));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        CameraTrackTestRig.Track(entity).Play();

        entity.Update(0.05f);
        Assert.Equal(15f, camera.LocalPosition.X, 3);
        entity.Update(0.075f);
        Assert.Equal(22.5f, camera.LocalPosition.X, 3);
    }

    [Fact]
    public void WithoutAClock_TheTrackEndsOnceTheLastKeyWasShownAWholeFrame_AndTheCameraKeepsItsPose()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        track.Play();

        entity.Update(0.25f);
        Assert.True(track.IsPlaying);

        entity.Update(0.06f);

        Assert.False(track.IsPlaying);
        Assert.True(track.IsEnded);
        Assert.Equal(new Vector3(30f, 0f, 0f), camera.LocalPosition);

        entity.Update(5f);
        Assert.Equal(new Vector3(30f, 0f, 0f), camera.LocalPosition);
    }

    [Fact]
    public void WithoutAClock_AnUpdateOfAZeroTimeLeavesTheTrackWhereItIs()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var track = CameraTrackTestRig.Track(entity);
        track.Play();

        for (var i = 0; i < 5; i++)
        {
            entity.Update(0f);
        }

        Assert.Equal(new Vector3(10f, 0f, 0f), CameraTrackTestRig.Camera(entity).LocalPosition);
        Assert.True(track.IsPlaying);
    }

    [Fact]
    public void BeforeTheFirstKey_TheTrackHasNoPose_AndTheCameraKeepsItsOwn()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 2, 3 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        camera.LocalPosition = new Vector3(1f, 2f, 3f);

        track.Play();
        entity.Update(0.1f);

        Assert.True(track.IsPlaying);
        Assert.False(track.HasPose);
        Assert.Equal(new Vector3(1f, 2f, 3f), camera.LocalPosition);

        entity.Update(0.1f);

        Assert.True(track.HasPose);
        Assert.Equal(new Vector3(30f, 0f, 0f), camera.LocalPosition);
    }

    [Fact]
    public void Stop_KeepsThePose_AndTheTrackNoLongerAdvances_AndPlayStartsAgain()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        track.Play();
        entity.Update(0.11f);

        track.Stop();
        entity.Update(0.1f);

        Assert.False(track.IsPlaying);
        Assert.False(track.IsEnded);
        Assert.Equal(new Vector3(20f, 0f, 0f), camera.LocalPosition);

        track.Play();
        Assert.Equal(new Vector3(10f, 0f, 0f), camera.LocalPosition);
        entity.Update(0.11f);
        Assert.Equal(new Vector3(20f, 0f, 0f), camera.LocalPosition);
    }

    [Fact]
    public void Update_AllocatesNothing()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(Enumerable.Range(0, 50).ToArray(), "linear"));
        var entity = rig.AddCamera(null);
        var track = CameraTrackTestRig.Track(entity);
        track.Play();
        track.Update(0.1f);

        var before = AllocationWindow.Start();
        for (var i = 0; i < 30; i++)
        {
            track.Update(0.1f);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.True(track.IsPlaying);
    }

    [Theory]
    [InlineData("step")]
    [InlineData("linear")]
    public void StandaloneTrack_PresentsFractionalTimeWithoutAdvancingLogic(string interpolation)
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([0, 1, 2], interpolation, rateNumerator: 8));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var clock = new RenderInterpolationClock(0.25);
        camera.NearPlane = 3f;
        camera.FarPlane = 500f;
        camera.AttachRenderInterpolation(clock);
        camera.SampleCameraTrackAtRenderTime = true;
        track.Play();
        clock.Commit();
        clock.Advance(0.25);
        track.Update(0.25f);
        clock.Commit();

        for (int i = 0; i <= 4; i++)
        {
            double frame = i * 0.5;
            if (interpolation == "step")
            {
                frame = Math.Floor(frame);
            }

            var drawn = ReadDrawnCamera(camera, clock);
            Assert.Equal(10f + 10f * (float)frame, drawn.X, 5);
            Assert.Equal(0.5f + 0.01f * (float)frame, drawn.Fov, 5);
            Assert.Equal((3f, 500f), (drawn.Near, drawn.Far));
            Assert.Equal(drawn, ReadDrawnCamera(camera, clock));
            if (i < 4)
            {
                clock.Advance(0.0625);
            }
        }

        Assert.Equal(30f, camera.LocalPosition.X);
        Assert.Equal(0.52f, camera.FieldOfView, 5);
        Assert.Equal(2d, track.StandaloneTimeSeconds * 8d);
        Assert.True(track.IsPlaying);
        Assert.False(track.IsEnded);
    }

    [Theory]
    [InlineData("step", 30f)]
    [InlineData("hermite", 32.5f)]
    public void DatedStandaloneTrack_UsesItsRateAndKeepsTheShortIntervalAndFrozenTime(string interpolation, float expected)
    {
        string json = CameraTrackTestRig.TrackJson([0, 1, 2, 3, 4], interpolation,
            depthRange: true, rateNumerator: 16).Replace("\"denominator\": 1", "\"denominator\": 2");
        using var rig = new CameraTrackTestRig(json);
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var clock = rig.World.RuntimeSystems.CreateRenderInterpolationClock(0.125d);
        camera.AttachRenderInterpolation(clock);
        camera.SampleCameraTrackAtRenderTime = true;
        track.Play();
        clock.Advance(1d);
        track.Update(0.125f);
        track.AlignPresentationClock(clock, clockSeconds: 1d, trackSeconds: 0.125d);
        clock.Commit(); // Frame 1.
        clock.Advance(0.25d);
        track.Update(0.25f);
        clock.Commit(); // Frame 3.
        clock.Advance(0.125d);
        track.Update(0.125f);
        clock.Commit(); // Frame 4, from frame 2 of the preceding, longer interval.

        Assert.Equal(30f, ReadDrawnCamera(camera, clock).X);
        clock.Advance(0.015625d);
        Assert.Equal(expected, ReadDrawnCamera(camera, clock).X, 5);
        var drawn = ReadDrawnCamera(camera, clock);
        rig.World.Update(0f);
        // The effective date and track time have not changed, even though the world entered another update.
        clock.Commit(lateSeconds: 0.03125d);
        Assert.Equal(drawn, ReadDrawnCamera(camera, clock));
        Assert.Equal(0.125d, clock.IntervalSeconds);
        Assert.Equal(0.5d, track.StandaloneTimeSeconds);
        Assert.Equal(50f, camera.LocalPosition.X);

        camera.ResetInterpolation();
        Assert.Equal(50f, ReadDrawnCamera(camera, clock).X);
        clock.Advance(0.015625d);
        clock.Commit();
        Assert.Equal(50f, ReadDrawnCamera(camera, clock).X);
    }

    [Fact]
    public void DatedStandaloneTrack_CutsAtItsFirstValidCommitAndInvalidatesItsAlignment()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([2, 3, 4, 5, 6], "linear",
            depthRange: true, rateNumerator: 8));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var clock = rig.World.RuntimeSystems.CreateRenderInterpolationClock(0.125d);
        camera.LocalPosition = new Vector3(5f, 0f, 0f);
        camera.AttachRenderInterpolation(clock);
        camera.SampleCameraTrackAtRenderTime = true;
        track.Play();
        track.AlignPresentationClock(clock, clockSeconds: 0.125d, trackSeconds: 0d);
        clock.Commit(); // Before the aligned play.
        Assert.Equal(5f, ReadDrawnCamera(camera, clock).X);

        track.Update(0.5f);
        clock.Advance(0.25d);
        clock.Commit(); // Frame 1, before the first key despite a later logic pose.
        Assert.Equal(5f, ReadDrawnCamera(camera, clock).X);
        Assert.Equal(50f, camera.LocalPosition.X);
        clock.Advance(0.125d);
        clock.Commit();
        Assert.Equal((30f, 0.52f, 2.5f, 300f), ReadDrawnCamera(camera, clock));

        camera.ResetInterpolation();
        Assert.Equal(30f, ReadDrawnCamera(camera, clock).X);
        clock.Advance(0.125d);
        clock.Commit();
        clock.Advance(0.125d);
        Assert.Equal(40f, ReadDrawnCamera(camera, clock).X); // Reset did not realign to the later logic pose.

        track.Play(); // Same asset; the prior alignment must not survive.
        clock.Advance(0.125d);
        track.Update(0.5f);
        clock.Commit();
        Assert.Equal(50f, ReadDrawnCamera(camera, clock).X);

        track.AlignPresentationClock(clock, clock.TimeSeconds, 0.25d);
        clock.Commit();
        Assert.Equal(30f, ReadDrawnCamera(camera, clock).X);
        camera.DetachRenderInterpolation();
        camera.AttachRenderInterpolation(clock); // Even reattaching the very same clock invalidates the alignment.
        clock.Commit();
        Assert.Equal(50f, ReadDrawnCamera(camera, clock).X);

        track.AlignPresentationClock(clock, clock.TimeSeconds, 0.25d);
        clock.Commit();
        Assert.Equal(30f, ReadDrawnCamera(camera, clock).X);
        track.Stop();
        camera.LocalPosition = new Vector3(80f, 0f, 0f);
        clock.Advance(0.125d);
        clock.Commit();
        clock.Advance(0.125d);
        Assert.Equal(80f, ReadDrawnCamera(camera, clock).X);
    }

    [Fact]
    public void StandaloneTrack_RejectsInvalidPresentationClockAndNonStandalonePlays()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([0, 1]));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var clock = rig.World.RuntimeSystems.CreateRenderInterpolationClock(0.125d);
        var unregistered = new RenderInterpolationClock(0.125d);
        Assert.Throws<InvalidOperationException>(() => track.AlignPresentationClock(clock, 0d, 0d));

        track.Play();
        camera.AttachRenderInterpolation(unregistered);
        Assert.Throws<ArgumentException>(() => track.AlignPresentationClock(unregistered, 0d, 0d));
        camera.DetachRenderInterpolation();
        camera.AttachRenderInterpolation(clock);
        Assert.Throws<ArgumentException>(() => track.AlignPresentationClock(unregistered, 0d, 0d));
        Assert.Throws<ArgumentOutOfRangeException>(() => track.AlignPresentationClock(clock, double.PositiveInfinity, 0d));
        Assert.Throws<ArgumentOutOfRangeException>(() => track.AlignPresentationClock(clock, 0d, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => track.AlignPresentationClock(clock, 0d, -0.5d));
        track.PlayDriven(null, null);
        Assert.Throws<InvalidOperationException>(() => track.AlignPresentationClock(clock, 0d, 0d));
    }

    [Fact]
    public void DatedStandaloneTrack_CommitAndFirstDrawReadEachAllocateNothing()
    {
        const string json = """
            {"frame_rate":{"numerator":8,"denominator":1},"interpolation":"hermite","keys":[
                {"frame":0,"position":[10,0,0],"rotation":[0,0,0,1],"field_of_view":0.5},
                {"frame":5000,"position":[50010,0,0],"rotation":[0,0,0,1],"field_of_view":1}
            ]}
            """;
        using var rig = new CameraTrackTestRig(json);
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var clock = rig.World.RuntimeSystems.CreateRenderInterpolationClock(0.125d);
        clock.AdvancesWithWorld = false;
        entity.PolicySourceMode = EntityPolicySourceMode.Explicit;
        entity.TickPolicy = TickPolicy.EveryFrame;
        camera.AttachRenderInterpolation(clock);
        camera.SampleCameraTrackAtRenderTime = true;
        track.Play();
        track.AlignPresentationClock(clock, 0d, 0d);
        clock.Commit();
        Run(1200);
        AllocationWindow.Start();
        var (commitBytes, drawBytes, checksum) = Run(1200);

        Assert.Equal(0, commitBytes);
        Assert.Equal(0, drawBytes);
        Assert.True(checksum > 0f);
        Assert.Equal(4801, clock.CommitCount);
        Assert.Equal(4800d, track.StandaloneTimeSeconds * 8d);

        (long CommitBytes, long DrawBytes, float Checksum) Run(int updates)
        {
            long commitBytes = 0;
            long drawBytes = 0;
            float sum = 0f;
            for (int i = 0; i < updates; i++)
            {
                rig.World.Update(0.25f);
                clock.Advance(track.StandaloneTimeSeconds - clock.TimeSeconds);
                long beforeCommit = AllocationWindow.Start();
                clock.Commit(lateSeconds: 0.125d);
                clock.Commit();
                commitBytes += GC.GetAllocatedBytesForCurrentThread() - beforeCommit;

                clock.Advance((i % 5) * 0.03125d);
                long beforeDraw = AllocationWindow.Start();
                clock.OpenRenderScope();
                var frame = RenderFrameFactory.From(camera);
                sum += frame.CameraPosition.X + frame.Projection.M11;
                clock.CloseRenderScope();
                drawBytes += GC.GetAllocatedBytesForCurrentThread() - beforeDraw;
            }

            return (commitBytes, drawBytes, sum);
        }
    }

    [Fact]
    public void StandaloneTrack_ResumesFromPresentedPositionAndRetainsItAcrossSimultaneousCommits()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([0, 1, 2, 3, 4, 5, 6], rateNumerator: 8));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var clock = new RenderInterpolationClock(0.5);
        camera.AttachRenderInterpolation(clock);
        camera.SampleCameraTrackAtRenderTime = true;
        track.Play();
        clock.Commit();

        clock.Advance(0.5);
        track.Update(0.5f);
        clock.Commit();
        clock.Advance(0.125);
        track.Update(0.125f);
        clock.Commit();
        track.Update(0.125f);
        clock.Commit();

        // The shortened interval starts at frame 1 of the old 0..4 interval, then runs to frame 6.
        Assert.Equal(20f, ReadDrawnCamera(camera, clock).X);
        clock.Advance(0.0625);
        Assert.Equal(40f, ReadDrawnCamera(camera, clock).X);
        clock.IsEnabled = false;
        Assert.Equal(70f, ReadDrawnCamera(camera, clock).X);
        clock.IsEnabled = true;
        camera.SampleCameraTrackAtRenderTime = false;
        Assert.Equal(45f, ReadDrawnCamera(camera, clock).X);
    }

    [Fact]
    public void StandaloneTrack_CutsOnTheFirstAvailableKeyAndKeepsOnlyItsOwnFinalInterval()
    {
        const string delayed = "delayed";
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([0, 1, 2], "linear", depthRange: true, rateNumerator: 8));
        var delayedId = rig.AddTrack(delayed, CameraTrackTestRig.TrackJson([2, 3], depthRange: true, rateNumerator: 8));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var clock = new RenderInterpolationClock(0.25);
        camera.AttachRenderInterpolation(clock);
        camera.SampleCameraTrackAtRenderTime = true;
        track.Play();
        clock.Commit();

        clock.Advance(0.25);
        track.Update(0.125f);
        clock.Commit();
        Assert.Equal(10f, ReadDrawnCamera(camera, clock).X);
        clock.Advance(0.25);
        track.Update(0.25f);
        clock.Commit();
        Assert.True(track.IsEnded);
        Assert.Equal((20f, 0.51f, 1.5f, 200f), ReadDrawnCamera(camera, clock));
        clock.Advance(0.0625);
        Assert.Equal(25f, ReadDrawnCamera(camera, clock).X);
        clock.Advance(0.1875);
        clock.Commit();
        Assert.Equal((30f, 0.52f, 2.5f, 300f), ReadDrawnCamera(camera, clock));

        // Restart the same asset at alpha 0: neither the outgoing optics nor its position survives the cut.
        track.Play();
        Assert.Equal((10f, 0.5f, 0.5f, 100f), ReadDrawnCamera(camera, clock));
        track.Play(rig.Harness.Manager.Acquire<CameraTrackAsset>(delayedId), null);
        Assert.False(track.HasPose);

        clock.Advance(0.25);
        track.Update(0.125f);
        clock.Commit();
        Assert.False(track.HasPose);
        Assert.Equal(0.5f, ReadDrawnCamera(camera, clock).Fov);

        clock.Advance(0.25);
        track.Update(0.125f);
        clock.Commit();
        Assert.Equal((30f, 0.52f, 2.5f, 300f), ReadDrawnCamera(camera, clock));

        camera.DetachRenderInterpolation();
        var newClock = new RenderInterpolationClock(0.25);
        camera.AttachRenderInterpolation(newClock);
        Assert.Equal((30f, 0.52f, 2.5f, 300f), ReadDrawnCamera(camera, newClock));
        Assert.Equal(0, clock.AttachedCount);

        track.Stop();
        camera.LocalPosition = new Vector3(80f, 0f, 0f);
        newClock.Commit();
        newClock.Advance(0.25);
        Assert.Equal(80f, ReadDrawnCamera(camera, newClock).X);
    }

    [Fact]
    public void StandaloneTrack_DrawingAllocatesNothingAcrossScopesStepsAndCuts()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([0, 2, 4, 6, 8], "hermite", depthRange: true, rateNumerator: 8));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var clock = new RenderInterpolationClock(0.125);
        camera.AttachRenderInterpolation(clock);
        camera.SampleCameraTrackAtRenderTime = true;

        Run(1200);
        long before = AllocationWindow.Start();
        float checksum = Run(1200);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(checksum > 0f);
        Assert.Equal(0, allocated);

        float Run(int count)
        {
            float sum = 0f;
            for (int i = 0; i < count; i++)
            {
                if (i % 8 == 0)
                {
                    track.Play();
                }
                else
                {
                    track.Update(0.125f);
                }

                clock.Commit();
                double offset = i % 5 * 0.03125;
                clock.Advance(offset);
                clock.OpenRenderScope();
                var frame = RenderFrameFactory.From(camera);
                sum += frame.CameraPosition.X + camera.WorldMatrixNoScale.Translation.X + camera.ProjectionMatrix.M11;
                clock.CloseRenderScope();
                clock.Advance(0.125 - offset);
            }

            return sum;
        }
    }

    private static (float X, float Fov, float Near, float Far) ReadDrawnCamera(
        PerspectiveCameraComponent camera, RenderInterpolationClock clock)
    {
        clock.OpenRenderScope();
        try
        {
            return (camera.Position.X, camera.FieldOfView, camera.NearPlane, camera.FarPlane);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    // ---- Depth range ----

    [Fact]
    public void ATrackWithADepthRange_SetsTheDepthRangeOfTheCameraAtEachKey()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }, depthRange: true));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        Assert.Equal(CameraComponent.DefaultNearPlane, camera.NearPlane);
        Assert.Equal(CameraComponent.DefaultFarPlane, camera.FarPlane);

        track.Play();
        Assert.Equal(0.5f, camera.NearPlane);
        Assert.Equal(100f, camera.FarPlane);

        entity.Update(0.11f);
        Assert.Equal(1.5f, camera.NearPlane);
        Assert.Equal(200f, camera.FarPlane);

        entity.Update(0.1f);
        Assert.Equal(2.5f, camera.NearPlane);
        Assert.Equal(300f, camera.FarPlane);
    }

    [Fact]
    public void ADepthRangeThatMovesPastTheOldFarPlane_IsSetWholeAndInOrder()
    {
        // Keys: near 0.5 far 100, then near 1000.5 far 1100: the new near plane is past the old far plane.
        var json = "{\"frame_rate\": {\"numerator\": 10, \"denominator\": 1}, \"keys\": ["
                   + "{\"frame\": 0, \"position\": [0,0,0], \"rotation\": [0,0,0,1], \"field_of_view\": 0.8, \"near_plane\": 0.5, \"far_plane\": 100},"
                   + "{\"frame\": 1, \"position\": [0,0,0], \"rotation\": [0,0,0,1], \"field_of_view\": 0.8, \"near_plane\": 1000.5, \"far_plane\": 1100}]}";
        using var rig = new CameraTrackTestRig(json);
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        track.Play();

        entity.Update(0.11f);

        Assert.Equal(1000.5f, camera.NearPlane);
        Assert.Equal(1100f, camera.FarPlane);
    }

    [Fact]
    public void ATrackWithoutADepthRange_LeavesTheDepthRangeOfTheCamera()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        camera.NearPlane = 3f;
        camera.FarPlane = 500f;
        var track = CameraTrackTestRig.Track(entity);

        track.Play();
        entity.Update(0.11f);

        Assert.Equal(3f, camera.NearPlane);
        Assert.Equal(500f, camera.FarPlane);
    }

    // ---- Failures ----

    [Fact]
    public void AnAbsentClock_IsReportedOnceByPlay_WithItsContext_AndNothingIsLoggedByTheFrames()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera("No Such Film");
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var home = camera.LocalPosition;
        var logger = new CapturingLogger();

        Logs.AddLogger(logger);
        try
        {
            track.Play();
            for (var i = 0; i < 10; i++)
            {
                entity.Update(0.1f);
            }
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        var error = Assert.Single(logger.Errors);
        Assert.Contains("No Such Film", error);
        Assert.Contains("Camera", error);
        Assert.False(track.IsPlaying);
        Assert.True(track.IsEnded);
        Assert.False(track.HasPose);
        Assert.Equal(home, camera.LocalPosition);
    }

    [Fact]
    public void AClockThatIsNotAFilm_IsReportedOnce()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0 }));
        var other = new Entity { Name = "Other", RootComponent = new TransformComponent() };
        rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = other }, other);
        var entity = rig.AddCamera("Other");
        var track = CameraTrackTestRig.Track(entity);
        var logger = new CapturingLogger();

        Logs.AddLogger(logger);
        try
        {
            track.Play();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        var error = Assert.Single(logger.Errors);
        Assert.Contains("Other", error);
        Assert.True(track.IsEnded);
    }

    [Fact]
    public void AnEntityWithoutAPerspectiveCamera_IsReportedOnce()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0 }));
        var entity = new Entity { Name = "Bare", RootComponent = new TransformComponent() };
        var track = new CameraTrackComponent { Track = CameraTrackTestRig.TrackName };
        entity.AddComponent(track);
        rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
        var logger = new CapturingLogger();

        Logs.AddLogger(logger);
        try
        {
            track.Play();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        var error = Assert.Single(logger.Errors);
        Assert.Contains("Bare", error);
        Assert.True(track.IsEnded);
        Assert.False(track.IsPlaying);
    }

    [Fact]
    public void Play_WithoutAWorld_Throws()
    {
        var track = new CameraTrackComponent { Track = CameraTrackTestRig.TrackName };

        Assert.Throws<InvalidOperationException>(() => track.Play());
    }

    [Theory]
    [InlineData("missing-track", "not in the asset catalog")]
    [InlineData(CameraTrackTestRig.FilmName, "not a camera track")]
    public void InitializeWithWorld_WithAnInvalidTrack_ThrowsWithItsContext(string track, string expected)
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0 }));
        var entity = new Entity { Name = "Camera", RootComponent = new PerspectiveCameraComponent() };
        entity.AddComponent(new CameraTrackComponent { Track = track });

        var exception = Assert.Throws<InvalidDataException>(
            () => rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity));

        Assert.Contains(nameof(CameraTrackComponent), exception.Message);
        Assert.Contains(expected, exception.Message);
    }

    // ---- A track given to a play (ADR-0353) ----

    // The own track: 3 keys at 10 frames per second. The given track: 10 keys at 1 frame per second, so that the two tell apart
    // by the key they show after a few seconds.
    private static string GivenTrackJson() => CameraTrackTestRig.TrackJson(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }, rateNumerator: 1);

    private static AssetHandle<CameraTrackAsset> Give(CameraTrackTestRig rig, Guid id) => rig.Harness.Manager.Acquire<CameraTrackAsset>(id);

    private sealed class FixedSource : ICameraTrackFollowSource
    {
        public Vector3 Position { get; set; }

        public string Description => "a fixed point";

        public bool TryGetWorldPosition(out Vector3 position)
        {
            position = Position;
            return true;
        }
    }

    [Fact]
    public void InitializeWithWorld_WithABlankTrack_IsAccepted_AndAPlayWithNoTrackFails()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0 }));
        var entity = rig.AddCamera(null, track: string.Empty);
        var track = CameraTrackTestRig.Track(entity);

        Assert.False(track.IsLoaded);
        Assert.Equal(0, rig.HandleCount(CameraTrackTestRig.TrackId));
        var exception = Assert.Throws<InvalidOperationException>(() => track.Play());
        Assert.Contains("no track to play", exception.Message);
        Assert.Contains("blank", exception.Message);
        Assert.False(track.IsPlaying);
        Assert.Equal(0, track.PlayGeneration);
    }

    [Fact]
    public void AGivenTrack_PlaysForThatPlayAlone_AndAPlayWithoutOneReplaysTheOwnTrack()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var givenId = rig.AddTrack("given-track", GivenTrackJson());
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        Assert.Equal(1, rig.HandleCount(CameraTrackTestRig.TrackId));

        track.Play(Give(rig, givenId), null);

        Assert.Equal(1, rig.HandleCount(givenId));
        Assert.True(track.IsPlaying);
        entity.Update(3.05f);
        Assert.Equal(new Vector3(40f, 0f, 0f), camera.LocalPosition); // key 3 of the given track at 1 frame per second
        Assert.True(track.IsPlaying);

        track.Play();

        Assert.Equal(0, rig.HandleCount(givenId));
        Assert.Equal(new Vector3(10f, 0f, 0f), camera.LocalPosition);
        entity.Update(0.5f);
        Assert.Equal(new Vector3(30f, 0f, 0f), camera.LocalPosition); // the own track, at 10 frames per second: it ended
        Assert.True(track.IsEnded);
        Assert.Equal(1, rig.HandleCount(CameraTrackTestRig.TrackId));
    }

    [Fact]
    public void ACameraWithoutAnOwnTrack_PlaysAGivenTrack_AndHasNothingToPlayAfterwards()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0 }));
        var givenId = rig.AddTrack("given-track", GivenTrackJson());
        var entity = rig.AddCamera(null, track: string.Empty);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);

        track.Play(Give(rig, givenId), null);
        entity.Update(2.05f);

        Assert.Equal(new Vector3(30f, 0f, 0f), camera.LocalPosition);
        Assert.Equal(1, rig.HandleCount(givenId));

        track.Stop();

        Assert.Equal(0, rig.HandleCount(givenId));
        Assert.False(track.IsPlaying);
        Assert.Throws<InvalidOperationException>(() => track.Play());
        entity.Update(1f); // a stopped track does not read the track it gave back
        Assert.Equal(new Vector3(30f, 0f, 0f), camera.LocalPosition);
    }

    [Theory]
    [InlineData("next play with another given track")]
    [InlineData("next play without a given track")]
    [InlineData("stop")]
    [InlineData("a disabled entity")]
    [InlineData("detach")]
    [InlineData("dispose")]
    public void AGivenTrack_IsGivenBack_InEveryCase(string how)
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var givenId = rig.AddTrack("given-track", GivenTrackJson());
        var otherId = rig.AddTrack("other-track", GivenTrackJson());
        var entity = rig.AddCamera(null);
        var track = CameraTrackTestRig.Track(entity);
        track.Play(Give(rig, givenId), null);
        Assert.Equal(1, rig.HandleCount(givenId));

        switch (how)
        {
            case "next play with another given track":
                track.Play(Give(rig, otherId), null);
                Assert.Equal(1, rig.HandleCount(otherId));
                break;
            case "next play without a given track":
                track.Play();
                break;
            case "stop":
                track.Stop();
                break;
            case "a disabled entity":
                entity.IsEnabled = false;
                break;
            case "detach":
                track.Detach();
                break;
            case "dispose":
                track.Dispose();
                break;
            default:
                throw new ArgumentException(how);
        }

        Assert.Equal(0, rig.HandleCount(givenId));
        var ownHolds = how is "detach" or "dispose" ? 0 : 1;
        Assert.Equal(ownHolds, rig.HandleCount(CameraTrackTestRig.TrackId));

        // Giving back twice counts once.
        track.Dispose();
        Assert.Equal(0, rig.HandleCount(givenId));
        Assert.Equal(0, rig.HandleCount(CameraTrackTestRig.TrackId));
        Assert.Equal(0, rig.HandleCount(otherId));
    }

    [Fact]
    public void AGivenTrack_ThatIsTheOwnTrackToo_IsHeldTwice_AndGivenBackOnce()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var track = CameraTrackTestRig.Track(entity);

        track.Play(Give(rig, CameraTrackTestRig.TrackId), null);
        Assert.Equal(2, rig.HandleCount(CameraTrackTestRig.TrackId));

        track.Stop();
        Assert.Equal(1, rig.HandleCount(CameraTrackTestRig.TrackId));
    }

    [Fact]
    public void AGivenTrack_OfAPlayThatCannotStart_IsStillHeldByTheComponent_AndGivenBackAtStop()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0 }));
        var givenId = rig.AddTrack("given-track", GivenTrackJson());
        var entity = rig.AddCamera("No such clock");
        var track = CameraTrackTestRig.Track(entity);
        var logger = new CapturingLogger();

        Logs.AddLogger(logger);
        try
        {
            track.Play(Give(rig, givenId), null);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Single(logger.Errors);
        Assert.True(track.IsEnded);
        Assert.Equal(1, rig.HandleCount(givenId));

        track.Stop();

        Assert.Equal(0, rig.HandleCount(givenId));
    }

    [Fact]
    public void ANewerPlay_TakesTheTrackOver_AndTheOlderGivenTrackIsGivenBack()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var firstId = rig.AddTrack("first-track", GivenTrackJson());
        var secondId = rig.AddTrack("second-track", GivenTrackJson());
        var entity = rig.AddCamera(null);
        var track = CameraTrackTestRig.Track(entity);

        track.Play(Give(rig, firstId), null);
        var first = track.PlayGeneration;
        track.Play(Give(rig, secondId), null);

        Assert.Equal(first + 1, track.PlayGeneration);
        Assert.True(track.IsPlaying);
        Assert.Equal(0, rig.HandleCount(firstId));
        Assert.Equal(1, rig.HandleCount(secondId));
    }

    [Fact]
    public void AGivenTrack_IsFollowedLikeTheOwnTrack_AndTheFollowEndsWithThePlay()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var givenId = rig.AddTrack("given-track", GivenTrackJson());
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var source = new FixedSource { Position = new Vector3(0f, 100f, 0f) };

        track.Play(Give(rig, givenId), source);

        Assert.Equal(new Vector3(10f, 100f, 0f), camera.LocalPosition);
        source.Position = new Vector3(0f, 200f, 0f);
        entity.Update(1.05f); // key 1 of the given track
        Assert.Equal(new Vector3(20f, 200f, 0f), camera.LocalPosition);

        track.Stop();
        source.Position = new Vector3(0f, 300f, 0f);
        track.Play(Give(rig, givenId), null);

        Assert.Equal(new Vector3(10f, 0f, 0f), camera.LocalPosition);
    }

    [Fact]
    public void Detach_GivesTheAssetBack_AndThePlayStops()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1 }));
        var entity = rig.AddCamera(null);
        var track = CameraTrackTestRig.Track(entity);
        track.Play();

        track.Detach();

        Assert.False(track.IsPlaying);
        Assert.False(track.HasPose);
        Assert.Throws<InvalidOperationException>(() => track.Play());
    }

    // ---- Data ----

    [Fact]
    public void SaveThenLoad_RoundTripsTheTrackAndTheClock_AndCloneKeepsThem()
    {
        var entity = new Entity { Name = "Camera", RootComponent = new PerspectiveCameraComponent() };
        entity.AddComponent(new CameraTrackComponent { Track = "intro-track", Clock = "Film" });
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);

        var loaded = new Entity();
        loaded.Load(node);

        var track = Assert.IsType<CameraTrackComponent>(loaded.GetComponent<CameraTrackComponent>());
        Assert.Equal("intro-track", track.Track);
        Assert.Equal("Film", track.Clock);
        var clone = track.Clone();
        Assert.Equal("intro-track", clone.Track);
        Assert.Equal("Film", clone.Clock);
        Assert.NotSame(track, clone);
    }
}
